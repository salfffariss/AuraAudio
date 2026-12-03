using System;
using System.Collections.Generic;
using System.ComponentModel;
using AuraAudio.UI.Helpers;

namespace AuraAudio.Core.Models;

/// <summary>
/// Kelompok album beserta seluruh lagunya untuk tampilan diskografi artis gaya Apple Music.
/// </summary>
public class ArtistAlbumGroup : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Album Album { get; set; }
    public IReadOnlyList<Track> Tracks { get; set; }

    public int TrackCount => Tracks.Count;

    public TimeSpan TotalDuration
    {
        get
        {
            long totalMs = 0;
            for (int i = 0; i < Tracks.Count; i++)
            {
                totalMs += (long)Tracks[i].Duration.TotalMilliseconds;
            }
            return TimeSpan.FromMilliseconds(totalMs);
        }
    }

    public string SummaryText
    {
        get
        {
            bool isEn = string.Equals(LocalizationManager.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);
            string yearStr = Album.Year.HasValue && Album.Year.Value > 0 ? $"{Album.Year.Value} • " : "";
            string trackWord = isEn ? (Tracks.Count == 1 ? "track" : "tracks") : "lagu";
            string durStr = LocalizationManager.FormatDurationSummary(TotalDuration);
            return $"{yearStr}{Tracks.Count} {trackWord} • {durStr}";
        }
    }

    public ArtistAlbumGroup(Album album, IReadOnlyList<Track> tracks)
    {
        Album = album;
        Tracks = tracks;
    }

    public void NotifySummaryChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SummaryText)));
    }
}
