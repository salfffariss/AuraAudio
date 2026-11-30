using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AuraAudio.Core.Models;
using AuraAudio.UI.Controls;
using AuraAudio.UI.Helpers;
using AuraAudio.UI.ViewModels;
using AuraAudio.UI.Views;
using AuraAudio.UI.Windows;
using Xunit;
using Track = AuraAudio.Core.Models.Track;

namespace AuraAudio.Tests;

[Collection("WpfSta")]
public class UiUxAuditVerificationTests
{
    private static readonly string ScreenshotDir =
        @"C:\Users\VICTUS\.gemini\antigravity\brain\c6385abe-3ba0-4bf0-9cda-ab55c7613ee9\v211_ui_audit";

    private static void RunInSta(Action action) => WpfStaTestRunner.Run(action);

    private static void FlushDispatcher(DispatcherObject target)
    {
        target.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        target.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
    }

    private static List<T> FindVisualDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        var results = new List<T>();
        var visited = new HashSet<DependencyObject>();
        CollectVisualAndLogicalDescendants(root, visited, results);
        return results;
    }

    private static void CollectVisualAndLogicalDescendants<T>(
        DependencyObject parent,
        HashSet<DependencyObject> visited,
        List<T> results) where T : DependencyObject
    {
        if (!visited.Add(parent)) return;

        if (parent is Visual || parent is System.Windows.Media.Media3D.Visual3D)
        {
            int visualCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < visualCount; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typed && !results.Contains(typed))
                {
                    results.Add(typed);
                }
                CollectVisualAndLogicalDescendants(child, visited, results);
            }
        }

        foreach (object logicalChild in LogicalTreeHelper.GetChildren(parent))
        {
            if (logicalChild is DependencyObject depChild)
            {
                if (depChild is T typed && !results.Contains(typed))
                {
                    results.Add(typed);
                }
                CollectVisualAndLogicalDescendants(depChild, visited, results);
            }
        }
    }

    private static T? FindByName<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        foreach (T el in FindVisualDescendants<T>(root))
        {
            if (string.Equals(el.Name, name, StringComparison.Ordinal))
            {
                return el;
            }
        }
        return null;
    }

    private static T? FindByAutomationId<T>(DependencyObject root, string automationId) where T : DependencyObject
    {
        foreach (T el in FindVisualDescendants<T>(root))
        {
            if (string.Equals(AutomationProperties.GetAutomationId(el), automationId, StringComparison.Ordinal))
            {
                return el;
            }
        }
        return null;
    }

    private static string GetUiaName(UIElement element)
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(element)
                   ?? new FrameworkElementAutomationPeer((FrameworkElement)element);
        return peer.GetName() ?? string.Empty;
    }

    private static string GetNonEmptyToolTip(FrameworkElement element)
    {
        return element.ToolTip switch
        {
            string s => s,
            TextBlock tb => tb.Text,
            null => string.Empty,
            var other => other.ToString() ?? string.Empty
        };
    }

    private static MainWindow CreateOffScreenMainWindow(double width = 1280, double height = 800) =>
        new()
        {
            ShowInTaskbar = false,
            Left = -20000,
            Top = -20000,
            Width = width,
            Height = height
        };

    private static Track CreateSyntheticTrack(long id, string title, string artist, string album) =>
        new(
            id: id,
            filePath: $@"C:\Synthetic\{id}_{title}.flac",
            title: title,
            artist: artist,
            sortArtist: artist,
            album: album,
            albumArtist: artist,
            year: 2024,
            trackNumber: 1,
            discNumber: 1,
            duration: TimeSpan.FromMinutes(3.5),
            streamSpec: AudioStreamSpec.StudioMaster96k(AudioCodec.FLAC),
            fileSizeBytes: 24_000_000,
            dateAdded: DateTime.UtcNow,
            hasEmbeddedCover: false,
            coverArtCacheKey: null);

    private static void SaveAuditPngIfEnabled(FrameworkElement visual, string fileName)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("AURA_CAPTURE_V211_UI_AUDIT"), "1", StringComparison.Ordinal))
        {
            return;
        }

        Directory.CreateDirectory(ScreenshotDir);
        visual.UpdateLayout();
        int pxW = Math.Max(1, (int)Math.Ceiling(visual.ActualWidth));
        int pxH = Math.Max(1, (int)Math.Ceiling(visual.ActualHeight));

        var rtb = new RenderTargetBitmap(pxW, pxH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        string outPath = Path.Combine(ScreenshotDir, fileName);
        using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(fs);
    }

    [Fact]
    public void ReducedMotion_StopsSpinnersAndDisablesPopupAnimations()
    {
        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            bool? origRm = SpringAnimator.ForceReducedMotionOverride;
            bool origExt = SpringAnimator.UseExternalClockForTest;

            MainWindow? win = null;
            Window? spinnerHost = null;

            try
            {
                SpringAnimator.ForceReducedMotionOverride = false;
                win = CreateOffScreenMainWindow();
                win.Show();
                win.UpdateLayout();
                FlushDispatcher(win);

                var vm = Assert.IsType<MainViewModel>(win.DataContext);
                vm.NavigateCommand.Execute("Settings");
                win.UpdateLayout();
                FlushDispatcher(win);

                var searchPopup = Assert.IsType<Popup>(win.FindName("SearchHintsPopup"));
                var signalPopup = Assert.IsType<Popup>(win.FindName("SignalPathPopup"));
                var volumePopup = Assert.IsType<Popup>(win.FindName("VolumePopup"));
                var comboBox = FindVisualDescendants<ComboBox>(win).FirstOrDefault();
                Assert.NotNull(comboBox);
                comboBox!.ApplyTemplate();
                var comboPopup = Assert.IsType<Popup>(comboBox.Template.FindName("Popup", comboBox));

                Assert.Equal(PopupAnimation.Fade, searchPopup.PopupAnimation);
                Assert.Equal(PopupAnimation.Fade, signalPopup.PopupAnimation);
                Assert.Equal(PopupAnimation.Fade, volumePopup.PopupAnimation);
                Assert.Equal(PopupAnimation.Fade, comboPopup.PopupAnimation);

                // Toggle Reduced Motion -> ON and verify all 4 popups immediately switch to PopupAnimation.None
                SpringAnimator.ForceReducedMotionOverride = true;
                signalPopup.IsOpen = true;
                volumePopup.IsOpen = true;
                searchPopup.IsOpen = true;
                comboBox.IsDropDownOpen = true;
                FlushDispatcher(win);

                Assert.Equal(PopupAnimation.None, searchPopup.PopupAnimation);
                Assert.Equal(PopupAnimation.None, signalPopup.PopupAnimation);
                Assert.Equal(PopupAnimation.None, volumePopup.PopupAnimation);
                Assert.Equal(PopupAnimation.None, comboPopup.PopupAnimation);

                comboBox.IsDropDownOpen = false;
                searchPopup.IsOpen = false;
                signalPopup.IsOpen = false;
                volumePopup.IsOpen = false;
                FlushDispatcher(win);

                // Toggle Reduced Motion -> OFF and verify live restoration
                SpringAnimator.ForceReducedMotionOverride = false;
                FlushDispatcher(win);
                Assert.Equal(PopupAnimation.Fade, searchPopup.PopupAnimation);
                Assert.Equal(PopupAnimation.Fade, signalPopup.PopupAnimation);
                Assert.Equal(PopupAnimation.Fade, volumePopup.PopupAnimation);
                Assert.Equal(PopupAnimation.Fade, comboPopup.PopupAnimation);

                // Test LyricsLoadingSpinner and InspectorAnalyzeSpinner with live bindings
                var lyricsStub = new StubLyricsHost();
                var inspectorStub = new StubInspectorHost();

                var lyricsView = new LyricsView { DataContext = lyricsStub };
                var inspectorView = new InspectorView { DataContext = inspectorStub };

                var hostPanel = new Grid();
                hostPanel.Children.Add(lyricsView);
                hostPanel.Children.Add(inspectorView);

                spinnerHost = new Window
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000,
                    Width = 900,
                    Height = 640,
                    Content = hostPanel
                };
                spinnerHost.Show();
                spinnerHost.UpdateLayout();
                FlushDispatcher(spinnerHost);

                var lyricsSpinner = Assert.IsType<Grid>(lyricsView.FindName("LyricsLoadingSpinner"));
                var inspectorSpinner = Assert.IsType<Grid>(inspectorView.FindName("InspectorAnalyzeSpinner"));

                Assert.True(FluidBehaviors.IsSpinningForTest(lyricsSpinner), "Lyrics spinner should spin when visible and Reduced Motion is OFF.");
                Assert.True(FluidBehaviors.IsSpinningForTest(inspectorSpinner), "Inspector spinner should spin when visible and Reduced Motion is OFF.");

                // Enable Reduced Motion -> both spinners stop and reset Angle = 0
                SpringAnimator.ForceReducedMotionOverride = true;
                FlushDispatcher(spinnerHost);

                Assert.False(FluidBehaviors.IsSpinningForTest(lyricsSpinner));
                Assert.False(FluidBehaviors.IsSpinningForTest(inspectorSpinner));
                Assert.Equal(0.0, ((RotateTransform)lyricsSpinner.RenderTransform).Angle, 3);
                Assert.Equal(0.0, ((RotateTransform)inspectorSpinner.RenderTransform).Angle, 3);

                // Restore Reduced Motion -> spinners resume
                SpringAnimator.ForceReducedMotionOverride = false;
                FlushDispatcher(spinnerHost);
                Assert.True(FluidBehaviors.IsSpinningForTest(lyricsSpinner));
                Assert.True(FluidBehaviors.IsSpinningForTest(inspectorSpinner));

                // Collapse via ViewModel state -> spinners stop cleanly
                lyricsStub.Lyrics.IsLoading = false;
                inspectorStub.IsAnalyzing = false;
                spinnerHost.UpdateLayout();
                FlushDispatcher(spinnerHost);

                Assert.False(FluidBehaviors.IsSpinningForTest(lyricsSpinner));
                Assert.False(FluidBehaviors.IsSpinningForTest(inspectorSpinner));
            }
            finally
            {
                spinnerHost?.Close();
                win?.Close();
                SpringAnimator.ForceReducedMotionOverride = origRm;
                SpringAnimator.UseExternalClockForTest = origExt;
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    [Fact]
    public void TransportAndUtilityButtons_HaveDynamicLocalizedUiaNamesAndTooltips()
    {
        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            MainWindow? win = null;
            MiniPlayerWindow? mini = null;
            Window? carouselHost = null;

            try
            {
                win = CreateOffScreenMainWindow();
                win.Show();
                LocalizationManager.SetLanguage("en");
                win.UpdateLayout();
                FlushDispatcher(win);

                var vm = Assert.IsType<MainViewModel>(win.DataContext);

                // Ensure FullScreen overlay has loaded cleanly once so child Visual/Logical controls materialize
                var dockFsBtn = FindByAutomationId<Button>(win, "Aura.Dock.FullScreen");
                Assert.NotNull(dockFsBtn);
                dockFsBtn!.Command?.Execute(null);
                win.UpdateLayout();
                FlushDispatcher(win);

                mini = new MiniPlayerWindow(vm)
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000
                };
                mini.Show();
                mini.UpdateLayout();
                FlushDispatcher(mini);

                var dockIds = new[]
                {
                    "Aura.TopBar.RailToggle",
                    "Aura.TopBar.Back",
                    "Aura.TopBar.Forward",
                    "Aura.TopBar.Minimize",
                    "Aura.TopBar.Maximize",
                    "Aura.TopBar.Close",
                    "Aura.Dock.Previous",
                    "Aura.Dock.PlayPause",
                    "Aura.Dock.Next",
                    "Aura.Dock.Shuffle",
                    "Aura.Dock.Repeat",
                    "Aura.Dock.Info",
                    "Aura.Dock.Lyrics",
                    "Aura.Dock.Queue",
                    "Aura.Dock.Volume",
                    "Aura.Dock.MiniPlayer",
                    "Aura.Dock.FullScreen",
                    "Aura.FullScreen.PlayPause"
                };

                foreach (string id in dockIds)
                {
                    var btn = FindByAutomationId<ButtonBase>(win, id);
                    Assert.NotNull(btn);
                    Assert.False(string.IsNullOrWhiteSpace(GetUiaName(btn!)), $"Expected UIA Name on {id}");
                    Assert.False(string.IsNullOrWhiteSpace(GetNonEmptyToolTip(btn!)), $"Expected ToolTip on {id}");
                }

                // Volume popup internal mute button
                var volumePopup = Assert.IsType<Popup>(win.FindName("VolumePopup"));
                volumePopup.IsOpen = true;
                FlushDispatcher(win);
                var volRoot = Assert.IsAssignableFrom<FrameworkElement>(volumePopup.Child);
                var volMuteBtn = FindVisualDescendants<Button>(volRoot).FirstOrDefault();
                Assert.NotNull(volMuteBtn);
                Assert.False(string.IsNullOrWhiteSpace(GetUiaName(volMuteBtn!)));
                Assert.False(string.IsNullOrWhiteSpace(GetNonEmptyToolTip(volMuteBtn!)));
                volumePopup.IsOpen = false;

                // MiniPlayer PlayPause buttons (Compact + Album view)
                var miniPlay = FindByAutomationId<Button>(mini, "Aura.MiniPlayer.PlayPause");
                var miniAlbumPlay = FindByAutomationId<Button>(mini, "Aura.MiniPlayer.AlbumPlayPause");
                Assert.NotNull(miniPlay);
                Assert.NotNull(miniAlbumPlay);

                // Dynamic Play <-> Pause state in EN
                var dockPlay = FindByAutomationId<Button>(win, "Aura.Dock.PlayPause")!;
                var fsPlay = FindByAutomationId<Button>(win, "Aura.FullScreen.PlayPause")!;
                vm.IsPlaying = false;
                win.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                Assert.Equal("Play", GetUiaName(dockPlay));
                Assert.Equal("Play", GetUiaName(fsPlay));
                Assert.Equal("Play", GetUiaName(miniPlay!));
                Assert.Equal("Play", GetUiaName(miniAlbumPlay!));

                vm.IsPlaying = true;
                win.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                Assert.Equal("Pause", GetUiaName(dockPlay));
                Assert.Equal("Pause", GetUiaName(fsPlay));
                Assert.Equal("Pause", GetUiaName(miniPlay!));
                Assert.Equal("Pause", GetUiaName(miniAlbumPlay!));

                // Dynamic Mute <-> Unmute in EN & ID
                vm.Volume = 0.5f;
                vm.IsMuted = false;
                win.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                Assert.Equal("Mute", GetUiaName(volMuteBtn!));

                vm.IsMuted = true;
                win.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                Assert.Equal("Unmute", GetUiaName(volMuteBtn!));

                // Switch language -> Indonesian (set IsPlaying/IsMuted explicitly so playback polling timer does not race)
                LocalizationManager.SetLanguage("id");
                vm.IsPlaying = true;
                vm.IsMuted = true;
                win.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                Assert.Equal("Jeda", GetUiaName(dockPlay));
                Assert.Equal("Jeda", GetUiaName(fsPlay));
                Assert.Equal("Jeda", GetUiaName(miniPlay!));
                Assert.Equal("Bunyikan", GetUiaName(volMuteBtn!));

                vm.IsPlaying = false;
                vm.IsMuted = false;
                win.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                Assert.Equal("Putar", GetUiaName(dockPlay));
                Assert.Equal("Bisukan", GetUiaName(volMuteBtn!));

                // ShelfCarousel Left/Right arrow labels in EN and ID
                var carousel = new ShelfCarousel();
                carouselHost = new Window
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000,
                    Width = 600,
                    Height = 260,
                    Content = carousel
                };
                carouselHost.Show();
                carouselHost.UpdateLayout();
                FlushDispatcher(carouselHost);

                var leftBtn = Assert.IsType<Button>(carousel.FindName("LeftArrowBtn"));
                var rightBtn = Assert.IsType<Button>(carousel.FindName("RightArrowBtn"));
                Assert.False(string.IsNullOrWhiteSpace(GetUiaName(leftBtn)));
                Assert.False(string.IsNullOrWhiteSpace(GetUiaName(rightBtn)));
                string idLeftName = GetUiaName(leftBtn);

                LocalizationManager.SetLanguage("en");
                FlushDispatcher(carouselHost);
                Assert.NotEqual(idLeftName, GetUiaName(leftBtn));
                Assert.Equal("Scroll left", GetUiaName(leftBtn));
                Assert.Equal("Scroll right", GetUiaName(rightBtn));
            }
            finally
            {
                carouselHost?.Close();
                mini?.Close();
                win?.Close();
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    [Fact]
    public void ArtistsView_DiscographyRowsAndAlbumArt_SupportKeyboardAndAnchoredMenu()
    {
        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            MainWindow? win = null;

            try
            {
                win = CreateOffScreenMainWindow(1280, 800);
                win.Show();
                LocalizationManager.SetLanguage("en");
                win.UpdateLayout();

                var vm = Assert.IsType<MainViewModel>(win.DataContext);
                vm.NavigateCommand.Execute("Artists");
                FlushDispatcher(win);

                var synthArtist = new Artist("Audit Quartet", 2, 1);
                var synthAlbum = new Album(9991, "Monochrome Sessions", "Audit Quartet", 2024, 2, TimeSpan.FromMinutes(7));
                var synthTrack = CreateSyntheticTrack(99901, "Signal Path Study", "Audit Quartet", "Monochrome Sessions");
                var synthTrack2 = CreateSyntheticTrack(99902, "Phase Linear Waltz", "Audit Quartet", "Monochrome Sessions");

                vm.SelectedArtist = synthArtist;
                vm.ArtistAlbumGroups.ReplaceAll(new[] { new ArtistAlbumGroup(synthAlbum, new[] { synthTrack, synthTrack2 }) });
                win.UpdateLayout();
                FlushDispatcher(win);

                var artistsView = FindVisualDescendants<ArtistsView>(win).FirstOrDefault();
                Assert.NotNull(artistsView);

                // Album cover container is the 120x120 focusable Grid with AutomationProperties.Name="{Binding Album.Title}"
                var albumArt = FindVisualDescendants<Grid>(artistsView!)
                    .FirstOrDefault(g => g.Focusable &&
                                         Math.Abs(g.Width - 120.0) < 0.1 &&
                                         Math.Abs(g.Height - 120.0) < 0.1);
                var trackRow = FindByName<Border>(artistsView!, "TrackRowBd");
                Assert.NotNull(albumArt);
                Assert.NotNull(trackRow);

                Assert.True(albumArt!.Focusable, "Album cover tile must be keyboard-focusable.");
                Assert.Equal(synthAlbum.Title, AutomationProperties.GetName(albumArt));
                Assert.True(trackRow!.Focusable, "TrackRowBd must be keyboard-focusable.");
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(trackRow)), "TrackRowBd needs AutomationProperties.Name.");

                // Row buttons reveal on keyboard focus within row
                var moreBtn = FindByName<Button>(trackRow, "RowMoreBtn");
                var hoverPlayBtn = FindByName<Button>(trackRow, "HoverPlayBtn");
                Assert.NotNull(moreBtn);
                Assert.NotNull(hoverPlayBtn);

                trackRow.Focus();
                win.UpdateLayout();
                FlushDispatcher(win);
                Assert.True(trackRow.IsKeyboardFocusWithin);
                Assert.Equal(Visibility.Visible, moreBtn!.Visibility);
                Assert.Equal(Visibility.Visible, hoverPlayBtn!.Visibility);

                // Capture visual audit frame while track row is keyboard-focused
                SaveAuditPngIfEnabled((FrameworkElement)win.Content, "artists_focus.png");

                // ContextMenu headers localize dynamically between EN & ID (evaluate ID when opened into visual source)
                Assert.NotNull(trackRow.ContextMenu);
                var enHeaders = trackRow.ContextMenu!.Items.OfType<MenuItem>().Select(m => m.Header?.ToString() ?? "").ToList();
                Assert.Contains("Play", enHeaders);

                LocalizationManager.SetLanguage("id");
                FlushDispatcher(win);

                // RowMoreBtn opens ContextMenu anchored via PlacementMode.Bottom on RowMoreBtn
                moreBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                FlushDispatcher(win);
                Assert.True(trackRow.ContextMenu.IsOpen);
                Assert.Equal(PlacementMode.Bottom, trackRow.ContextMenu.Placement);
                Assert.Same(moreBtn, trackRow.ContextMenu.PlacementTarget);
                var idHeaders = trackRow.ContextMenu!.Items.OfType<MenuItem>().Select(m => m.Header?.ToString() ?? "").ToList();
                Assert.Contains("Putar", idHeaders);
                trackRow.ContextMenu.IsOpen = false;
                FlushDispatcher(win);

                // Apps key on TrackRowBd opens ContextMenu anchored via PlacementMode.Bottom on TrackRowBd
                var src = PresentationSource.FromVisual(win)!;
                trackRow.Focus();
                var appsKey = new KeyEventArgs(Keyboard.PrimaryDevice, src, 0, Key.Apps)
                {
                    RoutedEvent = UIElement.KeyDownEvent,
                    Source = trackRow
                };
                trackRow.RaiseEvent(appsKey);
                FlushDispatcher(win);
                Assert.True(appsKey.Handled);
                Assert.True(trackRow.ContextMenu.IsOpen);
                Assert.Equal(PlacementMode.Bottom, trackRow.ContextMenu.Placement);
                Assert.Same(trackRow, trackRow.ContextMenu.PlacementTarget);
                trackRow.ContextMenu.IsOpen = false;
            }
            finally
            {
                win?.Close();
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    [Fact]
    public void QueuePaneView_LocalizedAndKeyboardAccessibleWithAnchoredMenu()
    {
        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            MainWindow? win = null;
            Window? queueHost = null;

            try
            {
                win = CreateOffScreenMainWindow(1280, 800);
                win.Show();
                // Apply Indonesian language AFTER MainWindow loads persisted settings
                LocalizationManager.SetLanguage("id");
                FlushDispatcher(win);

                var vm = Assert.IsType<MainViewModel>(win.DataContext);

                var qTrack1 = CreateSyntheticTrack(88101, "Neutral Token Drift", "Mono Ensemble", "Grid Studies");
                var hTrack1 = CreateSyntheticTrack(88102, "Elastic Scrubber Etude", "Mono Ensemble", "Grid Studies");
                vm.QueueTracks.ReplaceAll(new[] { new QueueTrackItem(1, qTrack1, isCurrentlyPlaying: true) });
                vm.PlayHistoryTracks.ReplaceAll(new[] { hTrack1 });
                vm.Presentation.IsPlayingNextTab = true;

                var queuePane = new QueuePaneView
                {
                    DataContext = vm,
                    ShowHeaderTabs = true,
                    Width = 360,
                    Height = 600
                };

                queueHost = new Window
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000,
                    Width = 380,
                    Height = 620,
                    Background = (Brush)Application.Current.FindResource("Brush.Canvas"),
                    Content = queuePane
                };
                queueHost.Show();
                queueHost.UpdateLayout();
                FlushDispatcher(queueHost);

                // Verify Indonesian tab labels and absence of hardcoded English subheaders
                var radioButtons = FindVisualDescendants<RadioButton>(queuePane);
                Assert.Contains(radioButtons, rb => string.Equals(rb.Content?.ToString(), "Putar Berikutnya", StringComparison.Ordinal));
                Assert.Contains(radioButtons, rb => string.Equals(rb.Content?.ToString(), "Riwayat", StringComparison.Ordinal));

                var allTexts = FindVisualDescendants<TextBlock>(queuePane).Select(t => t.Text).ToList();
                Assert.DoesNotContain("PLAYING NEXT", allTexts);
                Assert.DoesNotContain("RECENTLY PLAYED", allTexts);

                SaveAuditPngIfEnabled(queuePane, "queue_pane_id.png");

                // Focus the first queue row so keyboard-revealed HoverActions & More button become Visible
                var queueListBox = Assert.IsType<ListBox>(queuePane.FindName("QueueListBox"));
                var queueRowItem = Assert.IsType<ListBoxItem>(queueListBox.ItemContainerGenerator.ContainerFromIndex(0));
                queueRowItem.Focus();
                queueHost.UpdateLayout();
                FlushDispatcher(queueHost);

                var hoverActions = FindByName<StackPanel>(queueRowItem, "HoverActions");
                Assert.NotNull(hoverActions);
                Assert.Equal(Visibility.Visible, hoverActions!.Visibility);
                var queueMoreBtn = FindVisualDescendants<Button>(hoverActions).FirstOrDefault();
                Assert.NotNull(queueMoreBtn);

                // Click QueueMoreButton -> RowGrid ContextMenu opens anchored via PlacementMode.Bottom (NOT MousePoint)
                queueMoreBtn!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                FlushDispatcher(queueHost);

                var rowGrid = Assert.IsType<Grid>(FindByName<Grid>(queueRowItem, "RowGrid"));
                Assert.NotNull(rowGrid.ContextMenu);
                Assert.True(rowGrid.ContextMenu!.IsOpen);
                Assert.Equal(PlacementMode.Bottom, rowGrid.ContextMenu.Placement);
                Assert.Same(queueMoreBtn, rowGrid.ContextMenu.PlacementTarget);
                var qIdHeaders = rowGrid.ContextMenu.Items.OfType<MenuItem>().Select(m => m.Header?.ToString() ?? "").ToList();
                Assert.Contains("Putar Sekarang", qIdHeaders);
                rowGrid.ContextMenu.IsOpen = false;

                // Switch to EN and verify Menu headers + History tab keyboard Apps menu
                LocalizationManager.SetLanguage("en");
                vm.Presentation.IsHistoryTab = true;
                queueHost.UpdateLayout();
                FlushDispatcher(queueHost);

                var historyList = Assert.IsType<ListBox>(queuePane.FindName("HistoryListBox"));
                historyList.SelectedIndex = 0;
                queueHost.UpdateLayout();
                var histItem = Assert.IsType<ListBoxItem>(historyList.ItemContainerGenerator.ContainerFromIndex(0));
                histItem.Focus();
                FlushDispatcher(queueHost);

                var src = PresentationSource.FromVisual(queueHost)!;
                var appsKey = new KeyEventArgs(Keyboard.PrimaryDevice, src, 0, Key.Apps)
                {
                    RoutedEvent = UIElement.PreviewKeyDownEvent,
                    Source = histItem
                };
                historyList.RaiseEvent(appsKey);
                FlushDispatcher(queueHost);

                Assert.True(appsKey.Handled);
                var histMenuOwner = FindVisualDescendants<FrameworkElement>(histItem)
                    .FirstOrDefault(el => el.ContextMenu != null);
                Assert.NotNull(histMenuOwner);
                var histMenu = histMenuOwner!.ContextMenu!;
                Assert.True(histMenu.IsOpen);
                Assert.Equal(PlacementMode.Bottom, histMenu.Placement);
                Assert.Same(histMenuOwner, histMenu.PlacementTarget);
                var hEnHeaders = histMenu.Items.OfType<MenuItem>().Select(m => m.Header?.ToString() ?? "").ToList();
                Assert.Contains("Play", hEnHeaders);
                histMenu.IsOpen = false;
            }
            finally
            {
                queueHost?.Close();
                win?.Close();
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    [Fact]
    public void EscapeKey_ClosesPopupsAndModalSheetsAndRestoresFocus()
    {
        RunInSta(() =>
        {
            MainWindow? win = null;

            try
            {
                win = CreateOffScreenMainWindow();
                win.Show();
                win.UpdateLayout();
                FlushDispatcher(win);

                var vm = Assert.IsType<MainViewModel>(win.DataContext);
                var src = PresentationSource.FromVisual(win);
                Assert.NotNull(src);

                void SendEsc()
                {
                    IInputElement target = Keyboard.FocusedElement ?? win;
                    var esc = new KeyEventArgs(Keyboard.PrimaryDevice, src!, 0, Key.Escape)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent,
                        Source = target
                    };
                    ((UIElement)target).RaiseEvent(esc);
                    FlushDispatcher(win);
                }

                // 1. VolumePopup Esc closes and returns focus to VolumeToggleBtn
                var volumeBtn = Assert.IsType<ToggleButton>(win.FindName("VolumeToggleBtn"));
                volumeBtn.Focus();
                volumeBtn.IsChecked = true;
                FlushDispatcher(win);
                SendEsc();
                Assert.False(volumeBtn.IsChecked ?? true);
                Assert.Same(volumeBtn, Keyboard.FocusedElement);

                // 2. SignalPathPopup Esc closes and returns focus to DockAudioBadgeButton
                var badgeBtn = Assert.IsType<Button>(win.FindName("DockAudioBadgeButton"));
                badgeBtn.Focus();
                vm.Presentation.IsSignalPathFlyoutOpen = true;
                FlushDispatcher(win);
                SendEsc();
                Assert.False(vm.Presentation.IsSignalPathFlyoutOpen);
                Assert.Same(badgeBtn, Keyboard.FocusedElement);

                // 3. InfoInspectorSheet Esc closes and returns focus to triggering Dock Info button
                var infoBtn = FindByAutomationId<Button>(win, "Aura.Dock.Info");
                Assert.NotNull(infoBtn);
                infoBtn!.Focus();
                FlushDispatcher(win);
                Assert.Same(infoBtn, Keyboard.FocusedElement);

                vm.Presentation.IsInfoSheetOpen = true;
                FlushDispatcher(win);
                win.UpdateLayout();

                SendEsc();
                Assert.False(vm.Presentation.IsInfoSheetOpen);
                Assert.Same(infoBtn, Keyboard.FocusedElement);
            }
            finally
            {
                win?.Close();
            }
        });
    }

    [Fact]
    public void ResponsiveLayout_960x640_DpiScales_AndCoreStates_RenderWithoutClippingOrCrash()
    {
        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            MainWindow? win = null;

            try
            {
                win = CreateOffScreenMainWindow(960, 640);
                win.Show();
                LocalizationManager.SetLanguage("en");
                win.UpdateLayout();
                FlushDispatcher(win);

                Assert.True(win.ActualWidth >= 960.0);
                Assert.True(win.ActualHeight >= 640.0);

                var dockPlay = FindByAutomationId<Button>(win, "Aura.Dock.PlayPause");
                Assert.NotNull(dockPlay);
                Assert.Equal(Visibility.Visible, dockPlay!.Visibility);
                Assert.True(dockPlay.ActualWidth > 0 && dockPlay.ActualHeight > 0);

                var shellRoot = Assert.IsType<Grid>(win.FindName("ShellRoot"));
                SaveAuditPngIfEnabled(shellRoot, "shell_960x640_en.png");

                // Validate Inspector Error & Empty states cleanly inside 1280x800 Indonesian view
                LocalizationManager.SetLanguage("id");
                win.Width = 1280;
                win.Height = 800;
                var vm = Assert.IsType<MainViewModel>(win.DataContext);
                vm.NavigateCommand.Execute("Inspector");
                win.UpdateLayout();
                FlushDispatcher(win);

                vm.Inspector.AnalysisErrorMessage = "Sample diagnostic error state check.";
                win.UpdateLayout();
                FlushDispatcher(win);
                Assert.True(vm.Inspector.HasAnalysisError);
                SaveAuditPngIfEnabled(shellRoot, "inspector_error_id.png");

                vm.Inspector.AnalysisErrorMessage = string.Empty;
                win.UpdateLayout();
                FlushDispatcher(win);
                Assert.True(vm.Inspector.IsInspectorEmpty);
                SaveAuditPngIfEnabled(shellRoot, "shell_1280x800_id.png");

                // Verify DPI LayoutTransforms (1.0, 1.25, 1.5) do not throw or collapse dock controls
                foreach (double dpiScale in new[] { 1.0, 1.25, 1.5 })
                {
                    shellRoot.LayoutTransform = new ScaleTransform(dpiScale, dpiScale);
                    win.UpdateLayout();
                    FlushDispatcher(win);
                    Assert.True(dockPlay.ActualWidth > 0, $"Dock Play button collapsed at DPI scale {dpiScale}");
                }
                shellRoot.LayoutTransform = Transform.Identity;
            }
            finally
            {
                win?.Close();
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    [Fact]
    public void CaptureBorderlessBeforeAfterAuditScreenshots()
    {
        string? phase = Environment.GetEnvironmentVariable("AURA_CAPTURE_BORDERLESS_PHASE")?.Trim().ToLowerInvariant();
        if (phase is not ("before" or "after"))
        {
            return;
        }

        string dir = Path.Combine(
            @"C:\Users\VICTUS\.gemini\antigravity\brain\c6385abe-3ba0-4bf0-9cda-ab55c7613ee9\v211_borderless_audit",
            phase);
        Directory.CreateDirectory(dir);

        static void SaveVisual(FrameworkElement fe, string path)
        {
            fe.UpdateLayout();
            int w = Math.Max(1, (int)Math.Ceiling(fe.ActualWidth));
            int h = Math.Max(1, (int)Math.Ceiling(fe.ActualHeight));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(fe);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            enc.Save(fs);
        }

        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            bool? origRm = SpringAnimator.ForceReducedMotionOverride;
            MainWindow? win = null;
            MiniPlayerWindow? mini = null;
            Window? popupHost = null;

            try
            {
                SpringAnimator.ForceReducedMotionOverride = true;
                win = CreateOffScreenMainWindow(1280, 800);
                win.Show();
                LocalizationManager.SetLanguage("en");
                win.UpdateLayout();
                FlushDispatcher(win);

                var vm = Assert.IsType<MainViewModel>(win.DataContext);
                Track sampleTrack = vm.DisplayedTracks.FirstOrDefault()
                    ?? CreateSyntheticTrack(77001, "100 Meter Conbini", "JKT48", "Single Collection");
                if (vm.CurrentTrack == null)
                {
                    vm.CurrentTrack = sampleTrack;
                }

                var shellRoot = Assert.IsType<Grid>(win.FindName("ShellRoot"));

                // 01. Home (with Dock active)
                vm.NavigateCommand.Execute("Home");
                win.UpdateLayout();
                FlushDispatcher(win);
                SaveVisual(shellRoot, Path.Combine(dir, "01_home.png"));

                // 02. Albums
                vm.NavigateCommand.Execute("Albums");
                win.UpdateLayout();
                FlushDispatcher(win);
                SaveVisual(shellRoot, Path.Combine(dir, "02_albums.png"));

                // 03. Settings > Playback & DAC
                vm.NavigateCommand.Execute("Settings");
                vm.Settings.ActiveCategory = "Playback";
                win.UpdateLayout();
                FlushDispatcher(win);
                SaveVisual(shellRoot, Path.Combine(dir, "03_settings_playback.png"));

                static void SettleModalSheetOpacity(UserControl sheet)
                {
                    if (sheet.FindName("SheetScrim") is UIElement scrim)
                    {
                        SpringAnimator.Cancel(scrim, "opacity");
                        scrim.Opacity = 1.0;
                    }
                    if (sheet.FindName("SheetCard") is UIElement card)
                    {
                        SpringAnimator.Cancel(card, "opacity");
                        SpringAnimator.Cancel(card, "scale");
                        SpringAnimator.Cancel(card, "translateY");
                        card.Opacity = 1.0;
                    }
                }

                // 04. Dialog: AddToPlaylistSheet
                vm.AddToPlaylistCommand.Execute(sampleTrack);
                win.UpdateLayout();
                FlushDispatcher(win);
                SettleModalSheetOpacity(Assert.IsType<AddToPlaylistSheet>(win.FindName("AddToPlaylistSheetOverlay")));
                win.UpdateLayout();
                FlushDispatcher(win);
                SaveVisual(shellRoot, Path.Combine(dir, "04_dialog_add_to_playlist.png"));
                vm.CloseAddToPlaylistSheetCommand.Execute(null);
                win.UpdateLayout();
                FlushDispatcher(win);

                // 05. Dialog: InfoInspectorSheet
                vm.OpenInfoForTrackCommand.Execute(sampleTrack);
                win.UpdateLayout();
                FlushDispatcher(win);
                SettleModalSheetOpacity(Assert.IsType<InfoInspectorSheet>(win.FindName("InfoInspectorSheetOverlay")));
                win.UpdateLayout();
                FlushDispatcher(win);
                SaveVisual(shellRoot, Path.Combine(dir, "05_dialog_info_sheet.png"));
                vm.Presentation.IsInfoSheetOpen = false;
                win.UpdateLayout();
                FlushDispatcher(win);

                // 06. Popups: SignalPathFlyout + VolumePopup card on Brush.Canvas
                var volumePopup = Assert.IsType<Popup>(win.FindName("VolumePopup"));
                volumePopup.IsOpen = true;
                FlushDispatcher(win);
                var volChild = Assert.IsType<Border>(volumePopup.Child);
                volChild.UpdateLayout();
                var volRtb = new RenderTargetBitmap(
                    Math.Max(1, (int)Math.Ceiling(volChild.ActualWidth)),
                    Math.Max(1, (int)Math.Ceiling(volChild.ActualHeight)),
                    96, 96, PixelFormats.Pbgra32);
                volRtb.Render(volChild);
                volumePopup.IsOpen = false;

                var signalFlyout = new SignalPathFlyout { DataContext = vm };
                var popupCanvas = new StackPanel
                {
                    Background = (Brush)Application.Current.FindResource("Brush.Canvas"),
                    Margin = new Thickness(0),
                    Orientation = Orientation.Vertical
                };
                var flyoutWrap = new Border { Margin = new Thickness(24, 24, 24, 16), Child = signalFlyout };
                var volImage = new Image
                {
                    Source = volRtb,
                    Stretch = Stretch.None,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(24, 0, 24, 24)
                };
                popupCanvas.Children.Add(flyoutWrap);
                popupCanvas.Children.Add(volImage);
                popupHost = new Window
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000,
                    Width = 400,
                    Height = 520,
                    Background = (Brush)Application.Current.FindResource("Brush.Canvas"),
                    Content = popupCanvas
                };
                popupHost.Show();
                popupHost.UpdateLayout();
                FlushDispatcher(popupHost);
                SaveVisual(popupCanvas, Path.Combine(dir, "06_popup_signal_path.png"));
                popupHost.Close();
                popupHost = null;

                // 07 & 08. MiniPlayer Compact + Album View
                mini = new MiniPlayerWindow(vm)
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000
                };
                mini.Show();
                vm.Presentation.IsMiniPlayerAlbumView = false;
                mini.UpdateLayout();
                FlushDispatcher(mini);
                SaveVisual((FrameworkElement)mini.Content, Path.Combine(dir, "07_miniplayer_compact.png"));

                vm.Presentation.IsMiniPlayerAlbumView = true;
                mini.UpdateLayout();
                FlushDispatcher(mini);
                SaveVisual((FrameworkElement)mini.Content, Path.Combine(dir, "08_miniplayer_album.png"));
                mini.Close();
                mini = null;

                // 09. Keyboard focus indicator (SearchPillBorder + Style.FocusVisual.Monochrome on Settings Apply)
                vm.NavigateCommand.Execute("Home");
                var searchBox = Assert.IsType<TextBox>(win.FindName("GlobalSearchBox"));
                searchBox.Focus();
                win.UpdateLayout();
                FlushDispatcher(win);
                SaveVisual(shellRoot, Path.Combine(dir, "09_keyboard_focus_search.png"));
            }
            finally
            {
                popupHost?.Close();
                mini?.Close();
                win?.Close();
                SpringAnimator.ForceReducedMotionOverride = origRm;
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    [Fact]
    public void BorderlessTonalSurface_FocusIndicators_AndComboBoxDisplay_AreEnforced()
    {
        RunInSta(() =>
        {
            string origLang = LocalizationManager.CurrentLanguage;
            MainWindow? win = null;
            MiniPlayerWindow? mini = null;

            try
            {
                win = CreateOffScreenMainWindow(1280, 800);
                win.Show();
                LocalizationManager.SetLanguage("en");
                win.UpdateLayout();
                FlushDispatcher(win);

                var vm = Assert.IsType<MainViewModel>(win.DataContext);
                Track sampleTrack = vm.DisplayedTracks.FirstOrDefault()
                    ?? CreateSyntheticTrack(77002, "Sample Track", "Sample Artist", "Sample Album");
                if (vm.CurrentTrack == null)
                {
                    vm.CurrentTrack = sampleTrack;
                    win.UpdateLayout();
                    FlushDispatcher(win);
                }

                static void AssertNoOutline(Border border, string name)
                {
                    bool hasZeroThickness = border.BorderThickness == new Thickness(0);
                    bool isTransparentBrush = border.BorderBrush == null
                        || (border.BorderBrush is SolidColorBrush scb && scb.Color.A == 0);
                    Assert.True(hasZeroThickness || isTransparentBrush,
                        $"{name} still has visible outline: Brush={border.BorderBrush}, Thickness={border.BorderThickness}");
                }

                // 1. MainWindow shell & dock containers are borderless
                var shellRoot = Assert.IsType<Grid>(win.FindName("ShellRoot"));
                var topBar = FindVisualDescendants<Border>(shellRoot).First(b => Grid.GetRow(b) == 0);
                AssertNoOutline(topBar, "MainWindow TopBar");
                AssertNoOutline(Assert.IsType<Border>(win.FindName("LeftRailBorder")), "LeftRailBorder");
                AssertNoOutline(Assert.IsType<Border>(win.FindName("RightSplitPaneBorder")), "RightSplitPaneBorder");
                AssertNoOutline(Assert.IsType<Border>(win.FindName("FloatingDockCapsule")), "FloatingDockCapsule");

                var dockCapsule = Assert.IsType<Border>(win.FindName("FloatingDockCapsule"));
                var lcdCapsule = FindVisualDescendants<Border>(dockCapsule)
                    .First(b => Grid.GetColumn(b) == 1 && b.Height == 60);
                AssertNoOutline(lcdCapsule, "LCD Capsule");

                var badgeBtn = Assert.IsType<Button>(win.FindName("DockAudioBadgeButton"));
                AssertNoOutline(Assert.IsType<Border>(FindByName<Border>(badgeBtn, "BadgeBd")!), "DockAudioBadgeButton BadgeBd");

                var searchPill = Assert.IsType<Border>(win.FindName("SearchPillBorder"));
                AssertNoOutline(searchPill, "Unfocused SearchPillBorder");

                var volumePopup = Assert.IsType<Popup>(win.FindName("VolumePopup"));
                AssertNoOutline(Assert.IsType<Border>(volumePopup.Child), "VolumePopup Child");

                var hintsPopup = Assert.IsType<Popup>(win.FindName("SearchHintsPopup"));
                AssertNoOutline(Assert.IsType<Border>(hintsPopup.Child), "SearchHintsPopup Child");

                // 2. Shared styles: Secondary button, TextBox, ComboBox, ToolTip, ContextMenu
                Assert.NotNull(Application.Current.TryFindResource("Style.FocusVisual.Monochrome"));

                var secBtn = new Button { Style = (Style)Application.Current.FindResource("Style.Button.Secondary"), Content = "Action" };
                Assert.Equal(new Thickness(0), secBtn.BorderThickness);

                var box = new TextBox { Style = (Style)Application.Current.FindResource(typeof(TextBox)), Text = "hello" };
                Assert.Equal(Brushes.Transparent, box.BorderBrush);
                Assert.Equal(new Thickness(1.5), box.BorderThickness);

                var combo = new ComboBox { Style = (Style)Application.Current.FindResource(typeof(ComboBox)) };
                Assert.Equal(new Thickness(0), combo.BorderThickness);

                var tip = new ToolTip { Style = (Style)Application.Current.FindResource(typeof(ToolTip)), Content = "tip" };
                Assert.Equal(new Thickness(0), tip.BorderThickness);

                var ctxMenu = new ContextMenu { Style = (Style)Application.Current.FindResource(typeof(ContextMenu)) };
                Assert.Equal(new Thickness(0), ctxMenu.BorderThickness);

                // 3. Keyboard focus indicator remains visible on SearchPillBorder & TextBox
                var searchBox = Assert.IsType<TextBox>(win.FindName("GlobalSearchBox"));
                var focusOuter = Assert.IsType<SolidColorBrush>(Application.Current.FindResource("Brush.Focus.Outer"));
                searchBox.Focus();
                FlushDispatcher(win);
                Assert.Same(focusOuter, searchPill.BorderBrush);

                badgeBtn.Focus();
                FlushDispatcher(win);
                Assert.Same(Brushes.Transparent, searchPill.BorderBrush);

                // Verify TextBox focus border inside visual host
                var hostWin = new Window
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000,
                    Width = 300,
                    Height = 120,
                    Content = box
                };
                try
                {
                    hostWin.Show();
                    hostWin.UpdateLayout();
                    box.Focus();
                    FlushDispatcher(hostWin);
                    var bd = FindByName<Border>(box, "Bd");
                    Assert.NotNull(bd);
                    Assert.IsType<SolidColorBrush>(bd!.BorderBrush);
                    Assert.Equal(focusOuter.Color, ((SolidColorBrush)bd.BorderBrush!).Color);
                }
                finally
                {
                    hostWin.Close();
                }

                // 4. MiniPlayerWindow root & modal SheetCards are borderless
                mini = new MiniPlayerWindow(vm)
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000
                };
                mini.Show();
                mini.UpdateLayout();
                FlushDispatcher(mini);
                AssertNoOutline(Assert.IsType<Border>(mini.Content), "MiniPlayerWindow Root Border");
                mini.Close();
                mini = null;

                var addSheet = Assert.IsType<AddToPlaylistSheet>(win.FindName("AddToPlaylistSheetOverlay"));
                AssertNoOutline(Assert.IsType<Border>(addSheet.FindName("SheetCard")), "AddToPlaylistSheet SheetCard");

                var renameSheet = Assert.IsType<RenamePlaylistSheet>(win.FindName("RenamePlaylistSheetOverlay"));
                AssertNoOutline(Assert.IsType<Border>(renameSheet.FindName("SheetCard")), "RenamePlaylistSheet SheetCard");

                var infoSheet = Assert.IsType<InfoInspectorSheet>(win.FindName("InfoInspectorSheetOverlay"));
                AssertNoOutline(Assert.IsType<Border>(infoSheet.FindName("SheetCard")), "InfoInspectorSheet SheetCard");

                // 5. HomeView Jump Back In cards & HI-RES badge are borderless
                vm.NavigateCommand.Execute("Home");
                win.UpdateLayout();
                FlushDispatcher(win);
                var homeView = FindVisualDescendants<HomeView>(shellRoot).FirstOrDefault();
                Assert.NotNull(homeView);
                foreach (Border b in FindVisualDescendants<Border>(homeView!))
                {
                    if (b.Name is "TrackCardBd" or "ArtFrame")
                    {
                        AssertNoOutline(b, $"HomeView.{b.Name}");
                    }
                }
                foreach (TextBlock tb in FindVisualDescendants<TextBlock>(homeView!))
                {
                    if (string.Equals(tb.Text, "HI-RES", StringComparison.Ordinal) && tb.Parent is Border hiResBadge)
                    {
                        AssertNoOutline(hiResBadge, "HomeView HI-RES badge");
                    }
                }

                // 6. Settings > Playback & DAC: cards/containers borderless & Audio Output Endpoint ComboBox renders Name (never AudioDevice { ... })
                vm.NavigateCommand.Execute("Settings");
                vm.Settings.ActiveCategory = "Playback";
                win.UpdateLayout();
                FlushDispatcher(win);

                var settingsView = FindVisualDescendants<SettingsView>(shellRoot).FirstOrDefault();
                Assert.NotNull(settingsView);

                var cardStyle = Assert.IsType<Style>(settingsView!.TryFindResource("Style.SettingsCategoryCard"));
                var catBtn = new Button { Style = cardStyle };
                catBtn.ApplyTemplate();
                var cardBd = FindByName<Border>(catBtn, "CardBd");
                if (cardBd != null)
                {
                    AssertNoOutline(cardBd, "Settings Category CardBd");
                }

                foreach (Border b in FindVisualDescendants<Border>(settingsView))
                {
                    if (b.Child is TextBlock tb && tb.Text.Contains("RECOMMENDED", StringComparison.OrdinalIgnoreCase))
                    {
                        AssertNoOutline(b, "Settings Recommended Latency Badge");
                    }
                }

                if (vm.Settings.HardwareConfig.SelectedDevice == null)
                {
                    var fallbackDevice = new AudioDevice(
                        "test-device-id",
                        "Speaker (Realtek(R) Audio)",
                        AudioDriverType.WASAPI_Exclusive,
                        new uint[] { 44100, 48000, 96000 },
                        BitDepth.Bit24,
                        isDefault: true);
                    vm.Settings.HardwareConfig.AvailableDevices.Add(fallbackDevice);
                    vm.Settings.HardwareConfig.SelectedDevice = fallbackDevice;
                    win.UpdateLayout();
                    FlushDispatcher(win);
                }

                var endpointCombo = FindVisualDescendants<ComboBox>(settingsView)
                    .FirstOrDefault(c => string.Equals(c.DisplayMemberPath, "Name", StringComparison.Ordinal));
                Assert.NotNull(endpointCombo);
                var contentSite = FindByName<ContentPresenter>(endpointCombo!, "ContentSite");
                Assert.NotNull(contentSite);
                var renderedTextBlock = FindVisualDescendants<TextBlock>(contentSite!).FirstOrDefault();
                Assert.NotNull(renderedTextBlock);
                string displayedEndpoint = renderedTextBlock!.Text;
                Assert.DoesNotContain("AudioDevice {", displayedEndpoint, StringComparison.Ordinal);
                Assert.Equal(vm.Settings.HardwareConfig.SelectedDevice!.Name, displayedEndpoint);
            }
            finally
            {
                mini?.Close();
                win?.Close();
                LocalizationManager.SetLanguage(origLang);
            }
        });
    }

    private abstract class NotifyBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private sealed class StubLyricsHost : NotifyBase
    {
        public StubLyricsInner Lyrics { get; } = new();
    }

    private sealed class StubLyricsInner : NotifyBase
    {
        private bool _isLoading = true;

        public bool IsNoSong => false;

        public bool IsLoading
        {
            get => _isLoading;
            set
            {
                if (_isLoading != value)
                {
                    _isLoading = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsNoLyrics => false;
        public bool IsStaticLoaded => false;
        public bool IsTimeBasedLoaded => false;
        public bool HasLyrics => false;
        public IReadOnlyList<LyricsLineItem> Lines => Array.Empty<LyricsLineItem>();
        public bool HasSourceLabel => false;
        public string SourceLabel => string.Empty;
        public string PlainLyricsText => string.Empty;
        public string WritersText => string.Empty;
    }

    private sealed class StubInspectorHost : NotifyBase
    {
        private bool _isAnalyzing = true;

        public bool IsAnalyzing
        {
            get => _isAnalyzing;
            set
            {
                if (_isAnalyzing != value)
                {
                    _isAnalyzing = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool HasAnalysisError => false;
        public bool HasActiveIntegrityReport => false;
        public bool IsInspectorEmpty => !_isAnalyzing;
        public object? InspectedTrack => null;
        public string? AnalysisErrorMessage => null;
        public object? CurrentIntegrityReport => null;
    }
}
