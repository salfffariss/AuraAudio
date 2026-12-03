using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Markup;

namespace AuraAudio.UI.Helpers;

/// <summary>
/// Pengelola Lokalisasi Bahasa Dinamis (Dynamic Multi-Language Manager).
/// Mendukung pergantian bahasa instan (ID / EN) secara real-time tanpa me-restart aplikasi.
/// </summary>
public static class LocalizationManager
{
    private static readonly CultureInfo EnUsCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo IdIdCulture = CultureInfo.GetCultureInfo("id-ID");

    private static string _currentLanguage = "id";
    public static string CurrentLanguage => _currentLanguage;
    public static CultureInfo ActiveCulture =>
        string.Equals(_currentLanguage, "en", StringComparison.OrdinalIgnoreCase) ? EnUsCulture : IdIdCulture;

    public static event Action? LanguageChanged;

    /// <summary>
    /// Formats a total duration into concise localized summary text (e.g. "1 hr 12 min", "8 min", "42 sec").
    /// </summary>
    public static string FormatDurationSummary(TimeSpan duration)
    {
        bool isEn = string.Equals(_currentLanguage, "en", StringComparison.OrdinalIgnoreCase);
        if (duration.TotalSeconds < 1.0)
        {
            return isEn ? "0 min" : "0 menit";
        }

        int totalHours = (int)duration.TotalHours;
        if (totalHours >= 1)
        {
            return isEn
                ? string.Create(ActiveCulture, $"{totalHours} hr {duration.Minutes} min")
                : string.Create(ActiveCulture, $"{totalHours} jam {duration.Minutes} mnt");
        }

        int totalMinutes = (int)Math.Round(duration.TotalMinutes);
        if (totalMinutes >= 1)
        {
            return isEn
                ? string.Create(ActiveCulture, $"{totalMinutes} min")
                : string.Create(ActiveCulture, $"{totalMinutes} menit");
        }

        int secs = Math.Max(1, (int)Math.Round(duration.TotalSeconds));
        return isEn
            ? string.Create(ActiveCulture, $"{secs} sec")
            : string.Create(ActiveCulture, $"{secs} detik");
    }

    /// <summary>
    /// Mengganti bahasa aplikasi saat runtime dengan menukar ResourceDictionary teks.
    /// </summary>
    /// <param name="langCode">Kode bahasa ('id' atau 'en')</param>
    public static void SetLanguage(string langCode)
    {
        if (string.IsNullOrWhiteSpace(langCode)) langCode = "id";
        langCode = langCode.Trim().ToLowerInvariant();
        if (langCode != "id" && langCode != "en") langCode = "id";

        _currentLanguage = langCode;

        try
        {
            var app = Application.Current;
            if (app != null)
            {
                var mergedDicts = app.Resources.MergedDictionaries;

                // Cari kamus bahasa yang sedang aktif
                var existingDict = mergedDicts.FirstOrDefault(d =>
                    d.Source != null && d.Source.OriginalString.Contains("/UI/Resources/Strings."));

                var newDict = new ResourceDictionary
                {
                    Source = new Uri($"/AuraAudio;component/UI/Resources/Strings.{langCode}.xaml", UriKind.Relative)
                };

                if (existingDict != null)
                {
                    int idx = mergedDicts.IndexOf(existingDict);
                    mergedDicts[idx] = newDict;
                }
                else
                {
                    mergedDicts.Add(newDict);
                }

                var xmlLang = XmlLanguage.GetLanguage(ActiveCulture.IetfLanguageTag);
                foreach (Window w in app.Windows)
                {
                    w.Language = xmlLang;
                }
            }

            var handlers = LanguageChanged;
            if (handlers != null)
            {
                foreach (Delegate del in handlers.GetInvocationList())
                {
                    try
                    {
                        ((Action)del)();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[LocalizationManager Warning] Listener error: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LocalizationManager Error] Gagal mengganti bahasa ke {langCode}: {ex.Message}");
        }
    }

    /// <summary>
    /// Mengambil nilai string terjemahan dari ResourceDictionary berdasarkan kuncinya.
    /// </summary>
    public static string GetString(string key, string fallback = "")
    {
        try
        {
            if (Application.Current != null && Application.Current.TryFindResource(key) is string val)
            {
                return val;
            }
        }
        catch
        {
            // fallback
        }
        return string.IsNullOrEmpty(fallback) ? key : fallback;
    }
}
