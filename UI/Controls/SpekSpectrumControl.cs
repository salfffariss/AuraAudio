using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using AuraAudio.Core.Models;
using AuraAudio.UI.Helpers;

namespace AuraAudio.UI.Controls;

/// <summary>
/// v2.0.0 Pure-Monochrome Hardware-Accelerated FFT Nyquist Spectrum Control (03_design_spec.md Part D.3).
/// All brushes are resolved from NeutralTokens.xaml (strictly R = G = B, zero hue).
/// Reference markers are distinguished by dash geometry, stroke weight, luminance tier, and typography.
/// </summary>
public class SpekSpectrumControl : FrameworkElement
{
    public static readonly DependencyProperty ReportProperty =
        DependencyProperty.Register(
            nameof(Report),
            typeof(AudioIntegrityReport),
            typeof(SpekSpectrumControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public AudioIntegrityReport? Report
    {
        get => (AudioIntegrityReport?)GetValue(ReportProperty);
        set => SetValue(ReportProperty, value);
    }

    private static readonly Typeface AxisTypeface = new("Cascadia Mono, Consolas, Courier New");
    private static readonly Typeface LabelTypeface = new("Segoe UI Variable Text, Segoe UI");
    private static readonly Typeface BoldLabelTypeface = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private static readonly DashStyle GridDash = new(new[] { 3.0, 3.0 }, 0);
    private static readonly DashStyle CdLimitDash = new(new[] { 3.0, 3.0 }, 0);
    private static readonly DashStyle CutoffDash = new(new[] { 8.0, 3.0 }, 0);
    private static readonly DashStyle DitherDash = new(new[] { 6.0, 2.0, 2.0, 2.0 }, 0);

    static SpekSpectrumControl()
    {
        GridDash.Freeze();
        CdLimitDash.Freeze();
        CutoffDash.Freeze();
        DitherDash.Freeze();
    }

    private Point? _hoverPoint;

    public SpekSpectrumControl()
    {
        Loaded += (_, _) => LocalizationManager.LanguageChanged += OnLanguageChanged;
        Unloaded += (_, _) => LocalizationManager.LanguageChanged -= OnLanguageChanged;
    }

    internal void SetHoverPointForTest(Point? point)
    {
        _hoverPoint = point;
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverPoint = e.GetPosition(this);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverPoint.HasValue)
        {
            _hoverPoint = null;
            InvalidateVisual();
        }
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters)
    {
        return new Rect(RenderSize).Contains(hitTestParameters.HitPoint)
            ? new PointHitTestResult(this, hitTestParameters.HitPoint)
            : base.HitTestCore(hitTestParameters);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SpekSpectrumAutomationPeer(this);

    private sealed class SpekSpectrumAutomationPeer : FrameworkElementAutomationPeer
    {
        public SpekSpectrumAutomationPeer(SpekSpectrumControl owner) : base(owner) { }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
        protected override string GetClassNameCore() => nameof(SpekSpectrumControl);
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
    }

    private void OnLanguageChanged() => Dispatcher.BeginInvoke(InvalidateVisual);

    private static ResourceDictionary? _fallbackTokens;

    private static ResourceDictionary? GetFallbackTokens()
    {
        if (_fallbackTokens != null) return _fallbackTokens;
        try
        {
            _fallbackTokens = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/AuraAudio;component/UI/Tokens/NeutralTokens.xaml", UriKind.Absolute)
            };
        }
        catch
        {
            // Headless unit test without WPF pack URI application registered
        }
        return _fallbackTokens;
    }

    private Brush ResolveBrush(string resourceKey)
    {
        if (TryFindResource(resourceKey) is Brush localBrush)
        {
            return localBrush;
        }
        if (GetFallbackTokens() is ResourceDictionary tokens && tokens[resourceKey] is Brush tokenBrush)
        {
            return tokenBrush;
        }
        return Brushes.Transparent;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 80 || height < 60) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var culture = LocalizationManager.ActiveCulture;
        bool isEn = string.Equals(LocalizationManager.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);

        Brush bgBrush = ResolveBrush("Brush.SpectrumCanvas");
        Brush gridBrush = ResolveBrush("Brush.Spectrum.GridLine");
        Brush axisTextBrush = ResolveBrush("Brush.Text.Tertiary");
        Brush cdMarkerBrush = ResolveBrush("Brush.Neutral.65");
        Brush ditherMarkerBrush = ResolveBrush("Brush.Neutral.80");
        Brush peakBrush = ResolveBrush("Brush.Neutral.100");
        Brush fillBrush = ResolveBrush("Brush.Spectrum.Fill");
        Brush badgeBgBrush = ResolveBrush("Brush.Overlay.ArtworkBadgeBg");
        if (badgeBgBrush == Brushes.Transparent) badgeBgBrush = bgBrush;

        var gridPen = new Pen(gridBrush, 0.8) { DashStyle = GridDash };
        var cdPen = new Pen(cdMarkerBrush, 1.2) { DashStyle = CdLimitDash };
        var cutoffPen = new Pen(peakBrush, 1.6) { DashStyle = CutoffDash };
        var ditherPen = new Pen(ditherMarkerBrush, 1.2) { DashStyle = DitherDash };
        var curvePen = new Pen(peakBrush, 2.0);
        var crosshairPen = new Pen(cdMarkerBrush, 1.0) { DashStyle = CdLimitDash };

        double leftMargin = 54.0;
        double rightMargin = 20.0;
        double topMargin = 20.0;
        double bottomMargin = 28.0;

        double plotWidth = Math.Max(10.0, width - leftMargin - rightMargin);
        double plotHeight = Math.Max(10.0, height - topMargin - bottomMargin);
        Rect plotRect = new(leftMargin, topMargin, plotWidth, plotHeight);

        dc.DrawRoundedRectangle(bgBrush, null, plotRect, 8, 8);

        if (Report?.SpectrumDbBins == null || Report.SpectrumDbBins.Length == 0)
        {
            string emptyMsg = isEn
                ? "Select a track or open an audio file to inspect its Nyquist frequency spectrum."
                : "Pilih lagu atau buka berkas audio untuk melihat grafik spektrum frekuensi Nyquist.";
            var promptText = new FormattedText(
                emptyMsg,
                culture,
                FlowDirection.LeftToRight,
                LabelTypeface,
                12,
                axisTextBrush,
                dpi);

            dc.DrawText(promptText, new Point(
                leftMargin + (plotWidth - promptText.Width) / 2,
                topMargin + (plotHeight - promptText.Height) / 2));
            return;
        }

        double maxFreqHz = Math.Max(24_000.0, Report.NyquistLimitHz);
        if (maxFreqHz > 96_000.0) maxFreqHz = 96_000.0;

        const double maxDb = 0.0;
        const double minDb = -145.0;
        const double dbRange = maxDb - minDb;

        // Horizontal dBFS grid lines every 20 dB
        for (double db = 0; db >= -140; db -= 20)
        {
            double y = topMargin + ((maxDb - db) / dbRange) * plotHeight;
            dc.DrawLine(gridPen, new Point(leftMargin, y), new Point(leftMargin + plotWidth, y));

            var dbLabel = new FormattedText(
                string.Create(culture, $"{db:F0} dB"),
                culture,
                FlowDirection.LeftToRight,
                AxisTypeface,
                10.5,
                axisTextBrush,
                dpi);

            dc.DrawText(dbLabel, new Point(leftMargin - dbLabel.Width - 8, y - dbLabel.Height / 2));
        }

        // Vertical frequency grid lines
        double freqStep = maxFreqHz > 50_000 ? 20_000.0 : (maxFreqHz > 25_000 ? 10_000.0 : 5_000.0);
        for (double f = freqStep; f < maxFreqHz; f += freqStep)
        {
            double x = leftMargin + (f / maxFreqHz) * plotWidth;
            dc.DrawLine(gridPen, new Point(x, topMargin), new Point(x, topMargin + plotHeight));

            var fLabel = new FormattedText(
                string.Create(culture, $"{f / 1000.0:F0} kHz"),
                culture,
                FlowDirection.LeftToRight,
                AxisTypeface,
                10.5,
                axisTextBrush,
                dpi);

            dc.DrawText(fLabel, new Point(x - fLabel.Width / 2, topMargin + plotHeight + 6));
        }

        // Reference Marker 1: CD Limit (22.05 kHz) — Neutral.65, 1.2px, short dash {3, 3}
        double? cdMarkerX = null;
        if (maxFreqHz > 22_050.0)
        {
            double cdX = leftMargin + (22_050.0 / maxFreqHz) * plotWidth;
            cdMarkerX = cdX;
            dc.DrawLine(cdPen, new Point(cdX, topMargin), new Point(cdX, topMargin + plotHeight));

            string cdNum = (22.05).ToString("F2", culture);
            string cdText = isEn ? $"CD Limit ({cdNum} kHz)" : $"Batas CD ({cdNum} kHz)";
            var cdLabel = new FormattedText(
                cdText,
                culture,
                FlowDirection.LeftToRight,
                LabelTypeface,
                10.5,
                cdMarkerBrush,
                dpi);

            dc.DrawText(cdLabel, new Point(Math.Min(cdX + 6, width - rightMargin - cdLabel.Width - 6), topMargin + 6));
        }

        // Reference Marker 2: Measured Cutoff — Neutral.100, 1.6px, long dash {8, 3} + Bold label (staggered to avoid CD Limit collision)
        if (Report.DetectedCutoffHz > 0 &&
            Report.DetectedCutoffHz < Report.NyquistLimitHz - 250 &&
            Report.DetectedCutoffHz <= maxFreqHz)
        {
            double cutoffX = leftMargin + (Report.DetectedCutoffHz / maxFreqHz) * plotWidth;
            bool closeToCd = cdMarkerX.HasValue && Math.Abs(cutoffX - cdMarkerX.Value) < 130.0;
            double labelY = closeToCd ? topMargin + 30.0 : topMargin + 16.0;
            dc.DrawLine(cutoffPen, new Point(cutoffX, labelY), new Point(cutoffX, topMargin + plotHeight));

            string cutPrefix = isEn ? "Cutoff" : "Titik Potong";
            string cutKhz = (Report.DetectedCutoffHz / 1000.0).ToString("F1", culture);
            var cutoffLabel = new FormattedText(
                $"{cutPrefix}: {cutKhz} kHz",
                culture,
                FlowDirection.LeftToRight,
                BoldLabelTypeface,
                10.5,
                peakBrush,
                dpi);

            double labelX = cutoffX - cutoffLabel.Width - 6;
            if (labelX < leftMargin + 4) labelX = cutoffX + 6;
            dc.DrawText(cutoffLabel, new Point(labelX, labelY));
        }

        // Reference Marker 3: 16-Bit Dither Floor — Neutral.80, 1.2px, dash-dot {6, 2, 2, 2}
        if (Report.IsDitherDetected)
        {
            double ditherDb = Math.Clamp(Report.UltrasonicNoiseFloorDbFS ?? -130.7, minDb + 4.0, maxDb - 10.0);
            double yDither = topMargin + ((maxDb - ditherDb) / dbRange) * plotHeight;
            dc.DrawLine(ditherPen, new Point(leftMargin, yDither), new Point(leftMargin + plotWidth, yDither));

            string ditherNum = ditherDb.ToString("F1", culture);
            string ditherText = isEn
                ? $"16-Bit Dither Floor ({ditherNum} dBFS)"
                : $"Lantai Dither 16-Bit ({ditherNum} dBFS)";
            var ditherLabel = new FormattedText(
                ditherText,
                culture,
                FlowDirection.LeftToRight,
                LabelTypeface,
                10.5,
                ditherMarkerBrush,
                dpi);

            dc.DrawText(ditherLabel, new Point(leftMargin + plotWidth - ditherLabel.Width - 8, yDither - ditherLabel.Height - 4));
        }

        // FFT Power Curve (2.0px Neutral.100 stroke + vertical monochrome luminance fill gradient)
        var bins = Report.SpectrumDbBins;
        int binCount = bins.Length;
        double binResHz = Report.BinResolutionHz > 0 ? Report.BinResolutionHz : (maxFreqHz / binCount);

        var streamGeometry = new StreamGeometry();
        using (var ctx = streamGeometry.Open())
        {
            double startX = leftMargin;
            double startY = topMargin + plotHeight;
            ctx.BeginFigure(new Point(startX, startY), isFilled: true, isClosed: true);

            double lastX = leftMargin;
            int step = Math.Max(1, binCount / 400);

            for (int i = 0; i < binCount; i += step)
            {
                double freq = i * binResHz;
                if (freq > maxFreqHz) break;

                double db = Math.Clamp(bins[i], minDb, maxDb);
                double x = leftMargin + (freq / maxFreqHz) * plotWidth;
                double y = topMargin + ((maxDb - db) / dbRange) * plotHeight;

                ctx.LineTo(new Point(x, y), isStroked: true, isSmoothJoin: true);
                lastX = x;
            }

            ctx.LineTo(new Point(lastX, topMargin + plotHeight), isStroked: false, isSmoothJoin: false);
            ctx.LineTo(new Point(leftMargin, topMargin + plotHeight), isStroked: false, isSmoothJoin: false);
        }

        streamGeometry.Freeze();

        dc.PushClip(new RectangleGeometry(plotRect, 8, 8));
        dc.DrawGeometry(fillBrush, curvePen, streamGeometry);

        // Hover crosshair + sampled kHz · dBFS readout pill
        if (_hoverPoint.HasValue && plotRect.Contains(_hoverPoint.Value))
        {
            double hoverX = Math.Clamp(_hoverPoint.Value.X, leftMargin, leftMargin + plotWidth);
            double freqHz = ((hoverX - leftMargin) / plotWidth) * maxFreqHz;
            int binIdx = Math.Clamp((int)Math.Round(freqHz / binResHz), 0, binCount - 1);
            double sampledDb = Math.Clamp(bins[binIdx], minDb, maxDb);
            double curveY = topMargin + ((maxDb - sampledDb) / dbRange) * plotHeight;

            dc.DrawLine(crosshairPen, new Point(hoverX, topMargin), new Point(hoverX, topMargin + plotHeight));
            dc.DrawLine(crosshairPen, new Point(leftMargin, curveY), new Point(leftMargin + plotWidth, curveY));
            dc.DrawEllipse(peakBrush, new Pen(bgBrush, 1.5), new Point(hoverX, curveY), 4.0, 4.0);

            string readoutTextStr = $"{(freqHz / 1000.0).ToString("F1", culture)} kHz · {sampledDb.ToString("F1", culture)} dBFS";
            var readout = new FormattedText(
                readoutTextStr,
                culture,
                FlowDirection.LeftToRight,
                AxisTypeface,
                10.5,
                peakBrush,
                dpi);

            double pillW = readout.Width + 14.0;
            double pillH = readout.Height + 8.0;
            double pillX = hoverX + 10.0;
            if (pillX + pillW > plotRect.Right - 6.0)
            {
                pillX = hoverX - pillW - 10.0;
            }
            pillX = Math.Clamp(pillX, plotRect.Left + 6.0, plotRect.Right - pillW - 6.0);
            double pillY = Math.Clamp(curveY - pillH - 8.0, plotRect.Top + 6.0, plotRect.Bottom - pillH - 6.0);

            dc.DrawRoundedRectangle(badgeBgBrush, null, new Rect(pillX, pillY, pillW, pillH), 4.0, 4.0);
            dc.DrawText(readout, new Point(pillX + 7.0, pillY + 4.0));
        }

        dc.Pop();
    }
}
