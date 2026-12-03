using System;
using System.Globalization;

namespace AuraAudio.Core.Models;

/// <summary>
/// Status vonis keaslian berkas audio berdasarkan analisis spektrum frekuensi dan format biner.
/// </summary>
public enum AuthenticityVerdict
{
    /// <summary>
    /// Berkas terverifikasi Lossless murni sesuai kapasitas sample rate wadahnya.
    /// </summary>
    VerifiedLossless,

    /// <summary>
    /// Rekaman asli studio dengan karakteristik instrumen akustik lembut (vokal, piano, orkestra)
    /// yang melandai alami tanpa filter pemotong buatan.
    /// </summary>
    AcousticNaturalRollOff,

    /// <summary>
    /// Rekaman produksi DAW modern yang memadukan instrumen 44.1 kHz dengan overtone aktif di atas 35 kHz.
    /// </summary>
    HybridMaster,

    /// <summary>
    /// Wadah berlabel 48/96/192 kHz, namun isi suaranya berasal dari master CD 44.1 kHz (terpotong di 22.05 kHz).
    /// </summary>
    UpscaledFromCd,

    /// <summary>
    /// Wadah Hi-Res (mis. 96/192/384 kHz) yang di-upsample dari master ber-sample-rate lebih rendah (mis. 48/88.2/96/192 kHz).
    /// </summary>
    UpscaledHiRes,

    /// <summary>
    /// Berkas berwadah 24-bit yang diisi derau dither 16-bit tanpa detail rekaman 24-bit nyata.
    /// </summary>
    Dithered16BitUpscale,

    /// <summary>
    /// Berkas berwadah 24-bit yang 8 bit paling bawahnya bernilai nol (padding dari 16-bit).
    /// </summary>
    ZeroPadded24Bit,

    /// <summary>
    /// Berkas lossless palsu hasil konversi dari format kompresi lossy (seperti MP3/AAC).
    /// </summary>
    SuspectedUpscaledLossy,

    /// <summary>
    /// Berkas format terkompresi lossy standar sejak awal (MP3, AAC, OGG, Opus).
    /// </summary>
    StandardLossy,

    /// <summary>
    /// Bukti spektral belum meyakinkan (zona transisi atau terindikasi artefak cermin resampler).
    /// </summary>
    Inconclusive,

    /// <summary>
    /// Belum dianalisis oleh modul FFT analyzer.
    /// </summary>
    NotAnalyzed
}

/// <summary>
/// Laporan lengkap integritas, keaslian, dan spesifikasi ramah pengguna yang dihasilkan oleh AuraAudio.
/// </summary>
public record AudioIntegrityReport
{
    public AudioStreamSpec SourceSpec { get; init; }
    public AudioStreamSpec HardwareSpec { get; init; }
    public AuthenticityVerdict Verdict { get; init; }
    public uint DetectedCutoffHz { get; init; }
    public bool IsTrue24Bit { get; init; }
    public bool IsZeroPadded { get; init; }
    public double LsbActivityPercentage { get; init; }
    public double? SpectralSlopeDbPerOctave { get; init; }
    public double? UltrasonicNoiseFloorDbFS { get; init; }
    public bool IsDitherDetected { get; init; }
    public double LsbEntropy { get; init; }
    public TimeSpan AnalysisTimestamp { get; init; }
    public double AnalysisPositionPercentage { get; init; }
    public double? PowerAt22kDbFS { get; init; }
    public double? PowerAtNyquistDbFS { get; init; }
    public double? UltrasonicNoiseStdDevDb { get; init; }
    public bool IsSyntheticSpectrum { get; init; }
    public uint? KneeHz { get; init; }
    public double? KneeSteepnessDbPerOct { get; init; }
    public double? DropAcrossKneeDb { get; init; }
    public double? RelP16kDb { get; init; }
    public double? RelP20kDb { get; init; }
    public double? ImagingCorrelation { get; init; }
    public double? ImagingAttenuationDb { get; init; }
    public double? ImagingUpperMeanDb { get; init; }
    public uint? CliffHz { get; init; }
    public double? CliffDropDb { get; init; }
    public bool HasActiveHardwarePath { get; init; }
    public bool IsHardwareExclusive { get; init; }
    public AudioDriverType ConfiguredDriverType { get; init; }
    public uint? UpperEnvelopeReachHz { get; init; }
    public string? AnalyzedFilePath { get; init; }
    public string AnalyzerVersion { get; init; } = string.Empty;

    public uint NyquistLimitHz => SourceSpec.SampleRateHz / 2;

    public bool IsBitPerfect =>
        HasActiveHardwarePath &&
        IsHardwareExclusive &&
        SourceSpec.SampleRateHz == HardwareSpec.SampleRateHz &&
        SourceSpec.BitDepth == HardwareSpec.BitDepth;

    public string Explanation { get; init; }

    private static bool IsEnglish =>
        string.Equals(AuraAudio.UI.Helpers.LocalizationManager.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);

    private static CultureInfo ActiveCulture => AuraAudio.UI.Helpers.LocalizationManager.ActiveCulture;

    private static string F1(double v) => v.ToString("0.0", ActiveCulture);
    private static string F2(double v) => v.ToString("0.00", ActiveCulture);
    private static string N0(double v) => v.ToString("N0", ActiveCulture);

    public string FormattedNyquistHz => $"{N0(NyquistLimitHz)} Hz";
    public string FormattedCutoffHz => $"{N0(DetectedCutoffHz)} Hz";
    public string FormattedLsbActivity => $"{F1(LsbActivityPercentage)}%";
    public string FormattedLsbEntropy => $"{F2(LsbEntropy)} / 8 bit";

    /// <summary>
    /// Ringkasan hasil dalam bahasa sehari-hari yang mudah dipahami pengguna awam (ID/EN).
    /// </summary>
    public string PlainLanguageSummary
    {
        get
        {
            bool en = IsEnglish;
            return Verdict switch
            {
                AuthenticityVerdict.VerifiedLossless => en
                    ? "Your audio file uses its full frequency range and looks like a genuine lossless release."
                    : "Audio ini mengisi seluruh rentang frekuensinya secara alami dan terlihat seperti rilisan lossless asli.",
                AuthenticityVerdict.AcousticNaturalRollOff => en
                    ? "Natural acoustic instruments fade softly at high frequencies, matching an authentic studio recording."
                    : "Instrumen akustiknya melandai lembut di frekuensi tinggi, sesuai karakter rekaman studio asli.",
                AuthenticityVerdict.HybridMaster => en
                    ? "Studio elements from 44.1 kHz and high-frequency instruments are mixed together on purpose in production."
                    : "Elemen studio 44,1 kHz dan instrumen frekuensi tinggi memang dipadukan sejak proses mixing.",
                AuthenticityVerdict.UpscaledFromCd => en
                    ? "This file is saved in a Hi-Res container, but the actual audio stops at CD quality (22.05 kHz)."
                    : "Berkas ini memakai wadah Hi-Res, tetapi suara aslinya hanya setara kualitas CD (22,05 kHz).",
                AuthenticityVerdict.UpscaledHiRes => en
                    ? "The file claims a higher sample rate, yet real sound ends at a lower studio ceiling."
                    : "Berkas memakai angka sample rate tinggi, namun suara nyatanya berhenti di batas master yang lebih rendah.",
                AuthenticityVerdict.Dithered16BitUpscale => en
                    ? "This 24-bit file only adds 16-bit dither noise floor, so its dynamic detail matches 16-bit audio."
                    : "Berkas 24-bit ini hanya berisi lantai noise dither 16-bit, sehingga detail dinamikanya setara audio 16-bit.",
                AuthenticityVerdict.ZeroPadded24Bit => en
                    ? "The extra 8 bits in this 24-bit file are empty zeros, meaning the audio inside is 16-bit."
                    : "8 bit terbawah di berkas 24-bit ini kosong bernilai nol, jadi isi suaranya adalah 16-bit.",
                AuthenticityVerdict.SuspectedUpscaledLossy => en
                    ? "A sharp high-frequency shelf strongly suggests this lossless file was converted from an MP3 or AAC source."
                    : "Potongan tajam di frekuensi tinggi menandakan berkas lossless ini berasal dari konversi MP3 atau AAC.",
                AuthenticityVerdict.StandardLossy => en
                    ? "Standard compressed audio file optimized for small storage size rather than lossless archival quality."
                    : "Berkas audio terkompresi standar yang dirancang untuk ukuran ringkas, bukan arsip lossless.",
                AuthenticityVerdict.Inconclusive => en
                    ? "Spectral evidence is mixed in the transition band; check the curve visually or inspect another section."
                    : "Bukti spektrum di zona transisi belum seragam; periksa grafik secara visual atau uji lagu pembanding.",
                _ => en
                    ? "Click Analyze Current Track or open a file to check its frequency ceiling and bit depth."
                    : "Klik Analisis Lagu Saat Ini atau buka berkas untuk memeriksa batas frekuensi dan kedalaman bit."
            };
        }
    }

    /// <summary>
    /// Kategori status untuk memilih ikon status dan warna semantik tanpa bergantung warna semata.
    /// </summary>
    public string VerdictCategory => Verdict switch
    {
        AuthenticityVerdict.VerifiedLossless => "Genuine",
        AuthenticityVerdict.AcousticNaturalRollOff => "Genuine",
        AuthenticityVerdict.HybridMaster => "Info",
        AuthenticityVerdict.UpscaledFromCd => "Caution",
        AuthenticityVerdict.UpscaledHiRes => "Caution",
        AuthenticityVerdict.Dithered16BitUpscale => "Caution",
        AuthenticityVerdict.ZeroPadded24Bit => "Caution",
        AuthenticityVerdict.SuspectedUpscaledLossy => "Fake",
        AuthenticityVerdict.StandardLossy => "Neutral",
        _ => "Neutral"
    };

    /// <summary>
    /// Label ringkas hasil deteksi dalam bahasa lugas (ID/EN).
    /// </summary>
    public string VerdictBadge
    {
        get
        {
            bool en = IsEnglish;
            return Verdict switch
            {
                AuthenticityVerdict.VerifiedLossless => SourceSpec.IsHiRes
                    ? (en ? "Genuine Hi-Res Lossless" : "Hi-Res Lossless Asli")
                    : SourceSpec.SampleRateHz < 44_100
                        ? (en ? $"Genuine Lossless ({AudioStreamSpec.FormatSampleRateKhz(SourceSpec.SampleRateHz)})" : $"Lossless Asli ({AudioStreamSpec.FormatSampleRateKhz(SourceSpec.SampleRateHz)})")
                        : (en ? "Genuine Lossless (CD Quality)" : "Lossless Asli (Kualitas CD)"),
                AuthenticityVerdict.AcousticNaturalRollOff => en
                    ? "Genuine Lossless (Soft Acoustic)"
                    : "Lossless Asli (Instrumen Akustik Lembut)",
                AuthenticityVerdict.HybridMaster => en
                    ? "Genuine Hi-Res (Hybrid Studio Mix)"
                    : "Hi-Res Asli (Produksi Studio Campuran)",
                AuthenticityVerdict.UpscaledFromCd => en
                    ? $"Upscaled from CD ({F1(44.1)} kHz)"
                    : $"Upscale dari Kualitas CD ({F1(44.1)} kHz)",
                AuthenticityVerdict.UpscaledHiRes => en
                    ? "Upscaled Hi-Res (Lower Source Rate)"
                    : "Upscale Hi-Res (Rate Sumber Lebih Rendah)",
                AuthenticityVerdict.Dithered16BitUpscale => en
                    ? "Fake 24-Bit (16-Bit with Dither)"
                    : "24-Bit Palsu (Isi 16-Bit + Dither)",
                AuthenticityVerdict.ZeroPadded24Bit => en
                    ? "Fake 24-Bit (Zero-Padded 16-Bit)"
                    : "24-Bit Palsu (Isi Asli 16-Bit)",
                AuthenticityVerdict.SuspectedUpscaledLossy => en
                    ? "Fake Lossless (From MP3/Lossy)"
                    : "Lossless Palsu (Konversi MP3/Lossy)",
                AuthenticityVerdict.StandardLossy => en
                    ? "Compressed Lossy Format"
                    : "Format Kompresi Lossy",
                AuthenticityVerdict.Inconclusive => en
                    ? "Manual Check Needed"
                    : "Perlu Pemeriksaan Manual",
                _ => en ? "Not Analyzed" : "Belum Dianalisis"
            };
        }
    }

    /// <summary>
    /// Deskripsi kedalaman bit yang jelas untuk manusia.
    /// </summary>
    public string BitDepthDescription
    {
        get
        {
            bool en = IsEnglish;
            if (SourceSpec.IsDsd)
            {
                return en ? "1-Bit DSD Stream" : "Aliran DSD 1-Bit";
            }
            if (Verdict == AuthenticityVerdict.SuspectedUpscaledLossy)
            {
                int bits = (int)SourceSpec.BitDepth;
                return en ? $"{bits}-Bit Wrapper (Lossy Source)" : $"Wadah {bits}-Bit (Sumber Lossy)";
            }
            if (SourceSpec.BitDepth == BitDepth.Bit16)
            {
                return en ? "16-Bit Native (CD Standard)" : "16-Bit Asli (Standar CD)";
            }
            if (IsZeroPadded || Verdict == AuthenticityVerdict.ZeroPadded24Bit)
            {
                return en ? "Fake 24-Bit (16-Bit Zero-Padded)" : "24-Bit Palsu (Isi 16-Bit + Nol)";
            }
            if (IsDitherDetected || Verdict == AuthenticityVerdict.Dithered16BitUpscale)
            {
                return en ? "24-Bit from 16-Bit Dither" : "24-Bit dari Master 16-Bit";
            }
            if (SourceSpec.BitDepth == BitDepth.Bit32Float)
            {
                return en ? "32-Bit Floating-Point PCM" : "32-Bit Floating-Point PCM";
            }
            if (IsTrue24Bit)
            {
                return en ? "True 24-Bit Studio Depth" : "24-Bit Asli (Detail Penuh)";
            }
            return en ? "24-Bit (Low Lower-Bit Activity)" : "24-Bit (Aktivitas Bit Bawah Rendah)";
        }
    }

    /// <summary>
    /// Penjelasan hasil analisis dalam bahasa yang mudah dipahami (mengikuti pilihan bahasa UI ID/EN).
    /// </summary>
    public string LocalizedExplanation => IsEnglish
        ? BuildEnglishExplanation()
        : NormalizeExplanationNumbers(Explanation, isEnglish: false);

    private static string NormalizeExplanationNumbers(string text, bool isEnglish)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        // Ensure every decimal separator in technical readouts matches ActiveCulture ('.' for EN, ',' for ID)
        return System.Text.RegularExpressions.Regex.Replace(
            text,
            @"(?<=\d)[.,](?=\d)",
            isEnglish ? "." : ",");
    }

    // 4 Properti Kartu Ringkasan Spesifikasi Ramah Pengguna (2x2 Grid)
    public string SpecContainerValue
    {
        get
        {
            string chText = AudioStreamSpec.FormatChannelLabel(SourceSpec.Channels);
            if (SourceSpec.BitrateKbps > 0)
            {
                return $"{SourceSpec.Codec} • {SourceSpec.FormattedBitrate} • {chText}";
            }
            return $"{SourceSpec.Codec} • {chText}";
        }
    }

    public string SpecContainerMeaning
    {
        get
        {
            bool en = IsEnglish;
            if (SourceSpec.IsDsd)
            {
                return en
                    ? "1-bit Delta-Sigma high-rate SACD bitstream."
                    : "Aliran 1-bit berkecepatan MHz standar SACD tanpa kuantisasi PCM.";
            }
            return SourceSpec.Codec switch
            {
                AudioCodec.FLAC => en
                    ? "Lossless compression: file size is smaller without discarding audio data."
                    : "Kompresi lossless: ukuran berkas ringkas tanpa membuang data suara.",
                AudioCodec.WAV or AudioCodec.AIFF => en
                    ? "Uncompressed PCM audio stored directly in studio master layout."
                    : "Audio PCM tanpa kompresi langsung dalam struktur studio.",
                AudioCodec.ALAC => en
                    ? "Apple Lossless container: preserves exact PCM audio bits."
                    : "Wadah Apple Lossless: menjaga seluruh data PCM tetap utuh.",
                _ => en
                    ? "Lossy perceptual codec: discards high frequencies and quiet details to save space."
                    : "Kompresi lossy: membuang sebagian detail suara agar ukuran berkas kecil."
            };
        }
    }

    public string SpecFrequencyValue
    {
        get
        {
            bool en = IsEnglish;
            if (SourceSpec.IsDsd)
            {
                string mhz = F2(SourceSpec.SampleRateHz / 1_000_000.0);
                return $"{mhz} MHz (1-bit DSD)";
            }
            string srText = AudioStreamSpec.FormatSampleRateKhz(SourceSpec.SampleRateHz);
            string maxKhz = F2(NyquistLimitHz / 1000.0);
            return en
                ? $"{srText} (Max {maxKhz} kHz)"
                : $"{srText} (Maks {maxKhz} kHz)";
        }
    }

    public string SpecFrequencyMeaning
    {
        get
        {
            bool en = IsEnglish;
            if (IsSyntheticSpectrum || SourceSpec.IsDsd)
            {
                return en
                    ? "1-bit DSD ultrasonic profile cannot be measured directly with standard PCM FFT."
                    : "Profil frekuensi DSD 1-bit tidak diukur langsung dengan FFT PCM standar.";
            }

            uint reachHz = UpperEnvelopeReachHz ?? DetectedCutoffHz;
            double reachKhz = reachHz / 1000.0;
            double nyqKhz = NyquistLimitHz / 1000.0;
            double cutKhz = DetectedCutoffHz / 1000.0;
            string srcKhzStr = F1(SourceSpec.SampleRateHz / 1000.0);
            string reachStr = F1(reachKhz);
            string nyqStr = F1(nyqKhz);
            string cutStr = F1(cutKhz);
            string cdStr = F1(44.1);
            string cdNyqStr = F2(22.05);

            return Verdict switch
            {
                AuthenticityVerdict.AcousticNaturalRollOff => en
                    ? $"Harmonics reach ~{reachStr} kHz and taper smoothly with no artificial lowpass brickwall."
                    : $"Harmonik lagu mencapai ~{reachStr} kHz lalu melandai halus secara alami tanpa potongan filter.",
                AuthenticityVerdict.VerifiedLossless => en
                    ? $"Audio energy extends naturally up to ~{nyqStr} kHz across the full file bandwidth."
                    : $"Energi suara terisi penuh dan alami mendekati batas kapasitas file (~{nyqStr} kHz).",
                AuthenticityVerdict.HybridMaster => en
                    ? $"Contains both {cdStr} kHz sample elements and genuine studio overtones above 35 kHz."
                    : $"Gabungan instrumen sample {cdStr} kHz dan detail studio asli yang menembus di atas 35 kHz.",
                AuthenticityVerdict.UpscaledFromCd => en
                    ? $"File claims {srcKhzStr} kHz, but real audio stops at the {cdNyqStr} kHz CD limit."
                    : $"Wadah {srcKhzStr} kHz, tetapi isi suara berhenti di batas CD {cdNyqStr} kHz.",
                AuthenticityVerdict.UpscaledHiRes => en
                    ? $"File claims {srcKhzStr} kHz, but real audio stops at the ~{cutStr} kHz limit of a lower-rate master."
                    : $"Wadah {srcKhzStr} kHz, tetapi isi suara berhenti di batas ~{cutStr} kHz dari master ber-rate lebih rendah.",
                AuthenticityVerdict.SuspectedUpscaledLossy => en
                    ? $"Sharp frequency cutoff at ~{cutStr} kHz (typical MP3/AAC encoding limit)."
                    : $"Suara terpotong tajam di ~{cutStr} kHz (ciri khas hasil kompresi MP3/AAC).",
                AuthenticityVerdict.StandardLossy => en
                    ? $"Audible energy extends up to ~{cutStr} kHz depending on bitrate."
                    : $"Jangkauan suara tersisa hingga ~{cutStr} kHz sesuai bitrate kompresi.",
                _ => en
                    ? $"Measured spectral drop starts around ~{cutStr} kHz (upper reach ~{reachStr} kHz)."
                    : $"Penurunan energi terlihat di ~{cutStr} kHz (jangkauan puncak ~{reachStr} kHz)."
            };
        }
    }

    public string SpecBitDepthValue => BitDepthDescription;

    public string SpecBitDepthMeaning
    {
        get
        {
            bool en = IsEnglish;
            if (SourceSpec.IsDsd)
            {
                return en
                    ? "1-bit modulation stream; integer bit-depth audit does not apply."
                    : "Aliran modulasi 1-bit; tidak memakai lapisan bit PCM 16/24-bit.";
            }
            if (SourceSpec.BitDepth == BitDepth.Bit32Float)
            {
                return en
                    ? "32-bit floating-point format; integer LSB padding checks do not apply."
                    : "Format floating-point 32-bit; pemeriksaan bit integer tidak berlaku.";
            }
            if (Verdict == AuthenticityVerdict.SuspectedUpscaledLossy)
            {
                return en
                    ? "Decoded from a lossy source, so higher bit depth adds no original studio detail."
                    : "Berasal dari file lossy yang di-decode ulang; bit tambahan tidak menambah detail asli.";
            }
            string actStr = F1(LsbActivityPercentage);
            string entStr = F2(LsbEntropy);
            if (IsZeroPadded || Verdict == AuthenticityVerdict.ZeroPadded24Bit)
            {
                return en
                    ? $"Lowest 8 bits are empty ({actStr}% active, {entStr}/8 bit entropy); dynamic range is 16-bit."
                    : $"8 bit terbawah kosong ({actStr}% aktif, entropi {entStr}/8 bit); kualitas dinamika setara 16-bit.";
            }
            if (IsDitherDetected && SourceSpec.BitDepth >= BitDepth.Bit24)
            {
                return en
                    ? "Lower bits contain 16-bit TPDF dither noise (~-131 dBFS floor) rather than 24-bit music signal."
                    : "Bit bawah hanya berisi derau dither 16-bit (~-131 dBFS), bukan sinyal rekaman 24-bit.";
            }
            if (SourceSpec.BitDepth == BitDepth.Bit16)
            {
                return en
                    ? $"16th bit is active {actStr}% (entropy {entStr}/8 bit); standard ~96 dB CD dynamic range."
                    : $"Bit ke-16 aktif {actStr}% (entropi {entStr}/8 bit), rentang dinamis standar CD (~96 dB).";
            }
            if (IsTrue24Bit)
            {
                return en
                    ? $"Lowest 24-bit byte is active {actStr}% (entropy {entStr}/8 bit); up to ~144 dB theoretical range."
                    : $"Bit ke-24 aktif {actStr}% (entropi {entStr}/8 bit), data audio studio utuh.";
            }
            return en
                ? $"Lower-bit activity {actStr}% (entropy {entStr}/8 bit)."
                : $"Aktivitas bit terbawah {actStr}% (entropi {entStr}/8 bit).";
        }
    }

    public string SpecOutputValue
    {
        get
        {
            bool en = IsEnglish;
            if (!HasActiveHardwarePath)
            {
                return en ? "Not Currently Playing" : "Lagu Sedang Tidak Diputar";
            }
            if (IsBitPerfect)
            {
                return en ? "Bit-Perfect Direct" : "Bit-Perfect Langsung ke DAC";
            }
            if (IsHardwareExclusive)
            {
                return en ? "Exclusive Mode (Format Adapted)" : "Exclusive (Format Disesuaikan)";
            }
            return en ? "Shared Mixer / Resampling" : "Lewat Mixer Windows / Resampling";
        }
    }

    public string SpecOutputMeaning
    {
        get
        {
            bool en = IsEnglish;
            string driverLabel = ConfiguredDriverType switch
            {
                AudioDriverType.WASAPI_Exclusive => "WASAPI Exclusive",
                AudioDriverType.WASAPI_Shared => "WASAPI Shared",
                _ => ConfiguredDriverType.ToString()
            };

            if (!HasActiveHardwarePath)
            {
                return en
                    ? $"Configured driver: {driverLabel}. Play this track to lock the active output format."
                    : $"Mode driver terpilih: {driverLabel}. Putar lagu ini untuk melihat jalur perangkat aktif.";
            }

            string hwFmt = $"{(int)HardwareSpec.BitDepth}-bit / {F1(HardwareSpec.SampleRateHz / 1000.0)} kHz";
            if (IsBitPerfect)
            {
                return en
                    ? $"Locked {hwFmt} directly to hardware, bypassing the Windows audio mixer."
                    : $"Terkunci {hwFmt} langsung ke DAC tanpa melalui mixer atau resampling Windows.";
            }

            if (IsHardwareExclusive)
            {
                return en
                    ? $"Direct hardware output at {hwFmt} (adapted from {F1(SourceSpec.SampleRateHz / 1000.0)} kHz source)."
                    : $"Jalur eksklusif di {hwFmt} (menyesuaikan kemampuan perangkat dari sumber {F1(SourceSpec.SampleRateHz / 1000.0)} kHz).";
            }

            return en
                ? $"Audio passes through the Windows mixer at {hwFmt} (shared mode)."
                : $"Suara melewati mixer Windows di {hwFmt} karena mode Shared atau eksklusif ditolak driver.";
        }
    }

    private string BuildEnglishExplanation()
    {
        if (SourceSpec.IsDsd)
        {
            return "1-bit DSD stream cannot be verified directly from PCM spectral bins without multi-stage decimation.";
        }

        const string aacOpusCaveat = " Note: high-bitrate lossy codecs without a hard lowpass (AAC/Opus, MP3 V0, Vorbis q5) cannot be distinguished by spectral analysis alone.";
        uint reachHz = UpperEnvelopeReachHz ?? DetectedCutoffHz;
        double dropVal = DropAcrossKneeDb ?? 0.0;
        double cliffVal = CliffDropDb ?? 0.0;
        string nyqStr = F1(NyquistLimitHz / 1000.0);
        string reachStr = F1(reachHz / 1000.0);
        string srcStr = F1(SourceSpec.SampleRateHz / 1000.0);
        string cutStr = F1(DetectedCutoffHz / 1000.0);
        string cut2Str = F1(DetectedCutoffHz * 2 / 1000.0);
        string cdStr = F1(44.1);
        string cdNyqStr = F2(22.05);

        return Verdict switch
        {
            AuthenticityVerdict.VerifiedLossless =>
                $"No lossy cutoff or CD upsampling artifacts detected for {SourceSpec.FormattedBadge}; measured energy extends up to ~{nyqStr} kHz.{aacOpusCaveat}",
            AuthenticityVerdict.AcousticNaturalRollOff =>
                $"No artificial brickwall filter artifacts detected: harmonics taper smoothly (reach ~{reachStr} kHz), consistent with soft acoustic material.{aacOpusCaveat}",
            AuthenticityVerdict.HybridMaster =>
                $"Spectrum is consistent with a hybrid studio production: {cdStr} kHz band-limited elements combined with active ultrasonic energy above 35 kHz.{aacOpusCaveat}",
            AuthenticityVerdict.UpscaledFromCd =>
                (dropVal < 10.0 && cliffVal < 15.0)
                    ? $"Likely consistent with upsampling from a {cdStr} kHz CD master: container is {srcStr} kHz, with a transition near {cdNyqStr} kHz (drop {F1(dropVal)} dB)."
                    : $"Consistent with upsampling from a {cdStr} kHz CD master: container is {srcStr} kHz, but measured energy drops sharply near {cdNyqStr} kHz.",
            AuthenticityVerdict.UpscaledHiRes =>
                $"Consistent with upsampling from a ~{cut2Str} kHz master: container is {srcStr} kHz, but measured energy drops sharply near the {cutStr} kHz Nyquist boundary with a silent upper band.",
            AuthenticityVerdict.Dithered16BitUpscale =>
                $"Consistent with an export from a 16-bit TPDF-dithered master: container is 24-bit, while upper bands show a flat 16-bit dither floor ({F1(UltrasonicNoiseFloorDbFS ?? -130.7)} dBFS).",
            AuthenticityVerdict.ZeroPadded24Bit =>
                $"Consistent with a zero-padded 16-bit source in a 24-bit container: lowest 8 bits are empty ({F1(LsbActivityPercentage)}% active, {F2(LsbEntropy)}/8 bit entropy).",
            AuthenticityVerdict.SuspectedUpscaledLossy =>
                $"Consistent with a lossy transcode (MP3/AAC) or bandwidth-limited source on {srcStr} kHz container: sharp frequency cutoff detected at ~{cutStr} kHz.",
            AuthenticityVerdict.StandardLossy =>
                $"Standard lossy file ({SourceSpec.Codec}). Measured high-frequency limit is ~{cutStr} kHz from perceptual compression.",
            AuthenticityVerdict.Inconclusive =>
                $"Inconclusive result on {srcStr} kHz file: spectral transition around ~{cutStr} kHz or potential resampler imaging requires manual inspection.",
            _ => NormalizeExplanationNumbers(Explanation, isEnglish: true)
        };
    }

    public double[]? SpectrumDbBins { get; init; }

    public double BinResolutionHz => SpectrumDbBins != null && SpectrumDbBins.Length > 0
        ? (double)SourceSpec.SampleRateHz / (SpectrumDbBins.Length * 2)
        : 0.0;

    public AudioIntegrityReport(
        AudioStreamSpec sourceSpec,
        AudioStreamSpec hardwareSpec,
        AuthenticityVerdict verdict,
        uint detectedCutoffHz,
        string explanation,
        bool isTrue24Bit = true,
        double lsbActivityPercentage = 100.0,
        double[]? spectrumDbBins = null,
        double? spectralSlopeDbPerOctave = -12.0,
        double? ultrasonicNoiseFloorDbFS = -120.0,
        bool isDitherDetected = false,
        double lsbEntropy = 8.0,
        TimeSpan? analysisTimestamp = null,
        double analysisPositionPercentage = 40.0,
        double? powerAt22kDbFS = -120.0,
        double? powerAtNyquistDbFS = -120.0,
        double? ultrasonicNoiseStdDevDb = 0.0,
        bool isZeroPadded = false,
        bool isSyntheticSpectrum = false,
        uint? kneeHz = null,
        double? kneeSteepnessDbPerOct = null,
        double? dropAcrossKneeDb = null,
        double? relP16kDb = null,
        double? relP20kDb = null,
        double? imagingCorrelation = null,
        double? imagingAttenuationDb = null,
        double? imagingUpperMeanDb = null,
        uint? cliffHz = null,
        double? cliffDropDb = null,
        bool hasActiveHardwarePath = false,
        bool isHardwareExclusive = true,
        AudioDriverType configuredDriverType = AudioDriverType.WASAPI_Exclusive,
        uint? upperEnvelopeReachHz = null,
        string? analyzedFilePath = null,
        string? analyzerVersion = null)
    {
        SourceSpec = sourceSpec ?? throw new ArgumentNullException(nameof(sourceSpec));
        HardwareSpec = hardwareSpec ?? throw new ArgumentNullException(nameof(hardwareSpec));
        Verdict = verdict;
        DetectedCutoffHz = detectedCutoffHz;
        Explanation = explanation ?? string.Empty;
        IsTrue24Bit = isTrue24Bit;
        LsbActivityPercentage = lsbActivityPercentage;
        SpectrumDbBins = spectrumDbBins;
        SpectralSlopeDbPerOctave = spectralSlopeDbPerOctave;
        UltrasonicNoiseFloorDbFS = ultrasonicNoiseFloorDbFS;
        IsDitherDetected = isDitherDetected;
        LsbEntropy = lsbEntropy;
        AnalysisTimestamp = analysisTimestamp ?? TimeSpan.Zero;
        AnalysisPositionPercentage = analysisPositionPercentage;
        PowerAt22kDbFS = powerAt22kDbFS;
        PowerAtNyquistDbFS = powerAtNyquistDbFS;
        UltrasonicNoiseStdDevDb = ultrasonicNoiseStdDevDb;
        IsZeroPadded = isZeroPadded;
        IsSyntheticSpectrum = isSyntheticSpectrum;
        KneeHz = kneeHz;
        KneeSteepnessDbPerOct = kneeSteepnessDbPerOct;
        DropAcrossKneeDb = dropAcrossKneeDb;
        RelP16kDb = relP16kDb;
        RelP20kDb = relP20kDb;
        ImagingCorrelation = imagingCorrelation;
        ImagingAttenuationDb = imagingAttenuationDb;
        ImagingUpperMeanDb = imagingUpperMeanDb;
        CliffHz = cliffHz;
        CliffDropDb = cliffDropDb;
        HasActiveHardwarePath = hasActiveHardwarePath;
        IsHardwareExclusive = isHardwareExclusive;
        ConfiguredDriverType = configuredDriverType;
        UpperEnvelopeReachHz = upperEnvelopeReachHz;
        AnalyzedFilePath = analyzedFilePath;
        AnalyzerVersion = analyzerVersion ?? string.Empty;
    }
}
