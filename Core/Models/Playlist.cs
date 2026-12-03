using System;

namespace AuraAudio.Core.Models;

/// <summary>
/// Representasi Playlist musik kustom lokal yang tersimpan di SQLite atau hasil impor M3U/M3U8.
/// </summary>
public record Playlist(
    long Id,
    string Name,
    int TrackCount,
    DateTime CreatedAt
)
{
    public string SummaryText
    {
        get
        {
            var lang = AuraAudio.UI.Helpers.LocalizationManager.CurrentLanguage;
            var culture = AuraAudio.UI.Helpers.LocalizationManager.ActiveCulture;
            bool isEn = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase);
            string dateStr = CreatedAt.ToLocalTime().ToString("dd MMM yyyy", culture);
            return isEn
                ? $"{TrackCount} {(TrackCount == 1 ? "track" : "tracks")} • Created {dateStr}"
                : $"{TrackCount} lagu • Dibuat {dateStr}";
        }
    }
}
