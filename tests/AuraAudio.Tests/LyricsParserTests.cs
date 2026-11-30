using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AuraAudio.Metadata;
using AuraAudio.UI.ViewModels;
using Xunit;

namespace AuraAudio.Tests;

public class LyricsParserTests
{
    [Fact]
    public void ParseLrcContent_ParsesStandardAndVariantTimestampFormats()
    {
        const string lrc = """
            [ti:Sample Track]
            [ar:Sample Artist]
            [au:Hoshimachi Composer]
            [00:05]Exact second line
            [00:08.5]Tenths precision line
            [00:11.42]Hundredths precision line
            [00:14.125]Milliseconds precision line
            [00:17:60]Colon fraction line
            """;

        var result = LyricsParser.ParseLrcContent(lrc, LyricsSourceKind.SidecarLrc);

        Assert.True(result.IsSynced);
        Assert.Equal(LyricsSourceKind.SidecarLrc, result.Source);
        Assert.Equal("Hoshimachi Composer", result.Writers);
        Assert.Equal(5, result.Lines.Count);

        Assert.Equal(TimeSpan.FromSeconds(5), result.Lines[0].Timestamp);
        Assert.Equal("Exact second line", result.Lines[0].Text);

        Assert.Equal(TimeSpan.FromMilliseconds(8500), result.Lines[1].Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(11420), result.Lines[2].Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(14125), result.Lines[3].Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(17600), result.Lines[4].Timestamp);
        Assert.All(result.Lines, l => Assert.False(l.IsInstrumentalGap));
    }

    [Fact]
    public void ParseLrcContent_ExpandsMultiTimestampLinesChronologically()
    {
        const string lrc = """
            [00:02.00]Verse one
            [00:06.00][00:14.00]Repeated chorus line
            [00:10.00]Verse two
            """;

        var result = LyricsParser.ParseLrcContent(lrc, LyricsSourceKind.SidecarLrc);

        Assert.True(result.IsSynced);
        Assert.Equal(4, result.Lines.Count);

        Assert.Equal("Verse one", result.Lines[0].Text);
        Assert.Equal(TimeSpan.FromSeconds(2), result.Lines[0].Timestamp);

        Assert.Equal("Repeated chorus line", result.Lines[1].Text);
        Assert.Equal(TimeSpan.FromSeconds(6), result.Lines[1].Timestamp);

        Assert.Equal("Verse two", result.Lines[2].Text);
        Assert.Equal(TimeSpan.FromSeconds(10), result.Lines[2].Timestamp);

        Assert.Equal("Repeated chorus line", result.Lines[3].Text);
        Assert.Equal(TimeSpan.FromSeconds(14), result.Lines[3].Timestamp);
    }

    [Fact]
    public void ParseLrcContent_PositiveOffsetShiftsEarlierAndClampsAtZero()
    {
        const string lrc = """
            [offset:+500]
            [00:00.20]Opening line clamped
            [00:03.50]Second line shifted
            """;

        var result = LyricsParser.ParseLrcContent(lrc);

        Assert.True(result.IsSynced);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(TimeSpan.Zero, result.Lines[0].Timestamp);
        Assert.Equal(TimeSpan.FromSeconds(3.0), result.Lines[1].Timestamp);
    }

    [Fact]
    public void ParseLrcContent_NegativeOffsetDelaysTimestamps()
    {
        const string lrc = """
            [offset:-750]
            [00:01.00]First line delayed
            [00:04.25]Second line delayed
            """;

        var result = LyricsParser.ParseLrcContent(lrc);

        Assert.True(result.IsSynced);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(1750), result.Lines[0].Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(5000), result.Lines[1].Timestamp);
    }

    [Fact]
    public void ParseLrcContent_DoesNotFabricateInstrumentalGapOnLongPlainVocalGap()
    {
        const string lrc = """
            [00:02.00]Line A
            [00:06.90]aoi, aoi, sono hitomi ni boku wa mada utsuranai
            [00:15.00]kimi wa kyou mo itsumo no kimi no mama
            """;

        var result = LyricsParser.ParseLrcContent(lrc);

        Assert.Equal(3, result.Lines.Count);
        Assert.All(result.Lines, l => Assert.False(l.IsInstrumentalGap));
        Assert.Equal("Line A", result.Lines[0].Text);
        Assert.Equal("aoi, aoi, sono hitomi ni boku wa mada utsuranai", result.Lines[1].Text);
        Assert.Equal("kimi wa kyou mo itsumo no kimi no mama", result.Lines[2].Text);
    }

    [Fact]
    public void ParseLrcContent_RespectsExplicitBlankBreakTimestamp()
    {
        const string lrc = """
            [00:10.00]Verse ends
            [00:13.50]
            [00:22.00]Bridge begins
            """;

        var result = LyricsParser.ParseLrcContent(lrc);

        Assert.Equal(3, result.Lines.Count);
        Assert.True(result.Lines[1].IsInstrumentalGap);
        Assert.Equal(LyricsParser.InstrumentalBreakGlyph, result.Lines[1].Text);
        Assert.Equal(TimeSpan.FromSeconds(13.5), result.Lines[1].Timestamp);
    }

    [Fact]
    public void ParseLrcContent_IgnoresShortExplicitBlankGapBelowThreeSeconds()
    {
        const string lrc = """
            [00:10.00]Verse ends
            [00:13.00]
            [00:15.50]Next vocal after 2.5s breath
            """;

        var result = LyricsParser.ParseLrcContent(lrc);

        Assert.Equal(2, result.Lines.Count);
        Assert.All(result.Lines, l => Assert.False(l.IsInstrumentalGap));
    }

    [Fact]
    public void ParseLrcContent_ConvertsExplicitLiteralBreakMarkersToInterludeDotsWithoutDestroyingWords()
    {
        const string lrc = """
            [00:05.00]Entah...
            [00:09.00]. . .
            [00:18.00]...
            [00:20.00]Bisa kah?
            [00:24.00]…
            [00:30.00]• • •
            [00:36.00]···
            [00:42.00]•••
            [00:48.00]Finale
            """;

        var result = LyricsParser.ParseLrcContent(lrc);

        Assert.False(result.Lines[0].IsInstrumentalGap);
        Assert.Equal("Entah...", result.Lines[0].Text);

        // Adjacent literal markers collapse cleanly so duplicate dot rows are never emitted back-to-back
        Assert.True(result.Lines[1].IsInstrumentalGap);
        Assert.Equal(LyricsParser.InstrumentalBreakGlyph, result.Lines[1].Text);
        Assert.Equal(TimeSpan.FromSeconds(9.0), result.Lines[1].Timestamp);

        Assert.False(result.Lines[2].IsInstrumentalGap);
        Assert.Equal("Bisa kah?", result.Lines[2].Text);

        Assert.True(result.Lines[3].IsInstrumentalGap);
        Assert.Equal(TimeSpan.FromSeconds(24.0), result.Lines[3].Timestamp);

        Assert.False(result.Lines[4].IsInstrumentalGap);
        Assert.Equal("Finale", result.Lines[4].Text);
    }

    [Fact]
    public void ParseText_UntimestampedLyricsFallsBackToPlainText()
    {
        const string raw = "First unsynced line\r\nSecond unsynced line\r\nThird line";

        var result = LyricsParser.ParseText(raw, LyricsSourceKind.EmbeddedLrc, "Test Writer");

        Assert.False(result.IsSynced);
        Assert.Equal(LyricsSourceKind.PlainText, result.Source);
        Assert.Empty(result.Lines);
        Assert.Equal("First unsynced line\nSecond unsynced line\nThird line", result.PlainText);
        Assert.Equal("Test Writer", result.Writers);
    }

    [Fact]
    public void LoadForFile_ResolvesUtf8BomSidecarLrcFirst()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "AuraAudio_LrcTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string fakeAudioPath = Path.Combine(tempDir, "01 - Track.flac");
            string lrcPath = Path.Combine(tempDir, "01 - Track.lrc");
            File.WriteAllText(
                lrcPath,
                "[au:Yuki Kajiura]\n[00:01.00]Sidecar line one\n[00:04.00]Sidecar line two\n",
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            var result = LyricsParser.LoadForFile(fakeAudioPath);

            Assert.True(result.IsSynced);
            Assert.Equal(LyricsSourceKind.SidecarLrc, result.Source);
            Assert.Equal(2, result.Lines.Count);
            Assert.Equal("Sidecar line one", result.Lines[0].Text);
            Assert.Equal("Yuki Kajiura", result.Writers);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void LyricsViewModel_SyncedTracksActiveLineTiersAndSeekCommand()
    {
        double? seekedSeconds = null;
        var vm = new LyricsViewModel(sec => seekedSeconds = sec);

        var parsed = LyricsParser.ParseLrcContent("""
            [au:Composer A]
            [00:02.00]Line zero
            [00:05.00]Line one
            [00:07.00]
            [00:12.00]Line two after break
            """, LyricsSourceKind.SidecarLrc);

        vm.ApplyParsedResult(parsed);

        Assert.Equal(LyricsViewState.TimeBasedLyricsLoaded, vm.State);
        Assert.True(vm.IsSynced);
        Assert.Equal("Synced · LRC", vm.SourceLabel);
        Assert.Equal("Written by: Composer A", vm.WritersText);
        Assert.Equal(4, vm.Lines.Count); // Line 0, Line 1, • • •, Line 2

        // Advance to 5.5s -> index 1 ("Line one") is Current
        vm.UpdatePlaybackPosition(TimeSpan.FromSeconds(5.5));
        Assert.Equal(1, vm.ActiveLineIndex);
        Assert.Equal(LyricsLineTier.Past, vm.Lines[0].Tier);
        Assert.Equal(LyricsLineTier.Current, vm.Lines[1].Tier);
        Assert.Equal(LyricsLineTier.Future1, vm.Lines[2].Tier);
        Assert.Equal(LyricsLineTier.FutureN, vm.Lines[3].Tier);

        // Instrumental gap cannot be seeked
        Assert.False(vm.SeekToLineCommand.CanExecute(vm.Lines[2]));

        // Normal synced line CAN be seeked and updates active index immediately
        Assert.True(vm.SeekToLineCommand.CanExecute(vm.Lines[3]));
        vm.SeekToLineCommand.Execute(vm.Lines[3]);
        Assert.Equal(12.0, seekedSeconds);
        Assert.Equal(3, vm.ActiveLineIndex);
        Assert.Equal(LyricsLineTier.Current, vm.Lines[3].Tier);
    }

    [Fact]
    public void LyricsViewModel_PlainTextFallbackDisablesSeekingAndHighlighting()
    {
        double? seekedSeconds = null;
        var vm = new LyricsViewModel(sec => seekedSeconds = sec);

        var parsed = LyricsParser.ParseText("Plain prose line 1\nPlain prose line 2");
        vm.ApplyParsedResult(parsed);

        Assert.Equal(LyricsViewState.StaticLyricsLoaded, vm.State);
        Assert.False(vm.IsSynced);
        Assert.Equal("Unsynced Lyrics", vm.SourceLabel);
        Assert.Equal("Plain prose line 1\nPlain prose line 2", vm.PlainLyricsText);
        Assert.Empty(vm.Lines);
        Assert.Equal(-1, vm.ActiveLineIndex);
        Assert.False(vm.SeekToLineCommand.CanExecute(null));

        vm.UpdatePlaybackPosition(TimeSpan.FromSeconds(30));
        Assert.Equal(-1, vm.ActiveLineIndex);
        Assert.Null(seekedSeconds);
    }

    [Fact]
    public async Task LyricsViewModel_NullTrackResetsToNoSongState()
    {
        var vm = new LyricsViewModel();
        vm.ApplyParsedResult(LyricsParser.ParseText("Temporary lyrics"));
        Assert.Equal(LyricsViewState.StaticLyricsLoaded, vm.State);

        await vm.LoadForTrackAsync(null);
        Assert.Equal(LyricsViewState.NoSong, vm.State);
        Assert.False(vm.IsSynced);
        Assert.Equal(string.Empty, vm.PlainLyricsText);
    }

    [Fact]
    public void ParseLrcContent_ParsesEnhancedLrcSyllablesWithLeadingUntaggedSpacePreservationOffsetAndClamping()
    {
        // Includes [offset:+200] (-200 ms shift), colon ms variant (<00:13:91>), untagged leading "Mem",
        // spaces preserved before next tag, and open trailing syllable before an 8s gap.
        const string lrc = """
            [offset:+200]
            [00:13.20]Mem<00:13.65>bu<00:13:91>ka <00:14.14>lem<00:14.41>bar<00:14.63>an <00:15.02>yang <00:15.59>ba<00:16.07>ru?
            [00:24.27]Ti<00:24.87>dur<00:25.27>lah
            """;

        var result = LyricsParser.ParseLrcContent(lrc, LyricsSourceKind.SidecarLrc);

        Assert.True(result.IsSynced);
        Assert.Equal(2, result.Lines.Count);
        Assert.All(result.Lines, l => Assert.False(l.IsInstrumentalGap));

        var line0 = result.Lines[0];
        Assert.Equal("Membuka lembaran yang baru?", line0.Text);
        Assert.DoesNotContain("<", result.PlainText);
        Assert.Contains("Membuka lembaran yang baru?", result.PlainText);
        Assert.NotNull(line0.Syllables);
        Assert.Equal(9, line0.Syllables!.Count);

        // Concatenated syllable Run strings equal clean line Text identically
        Assert.Equal(line0.Text, string.Concat(line0.Syllables.Select(s => s.Text)));
        Assert.Equal("Mem", line0.Syllables[0].Text);
        Assert.Equal(TimeSpan.FromSeconds(13.00), line0.Syllables[0].Start); // 13.20 - 0.20 offset
        Assert.Equal("ka ", line0.Syllables[2].Text);
        Assert.Equal(TimeSpan.FromSeconds(13.71), line0.Syllables[2].Start); // 13.91 - 0.20 (colon variant)

        // Open last syllable "ru?" before 8s gap must be clamped to <= MaxOpenLastSyllableDuration (1.5 s)
        var lastSylLine0 = line0.Syllables[^1];
        Assert.Equal("ru?", lastSylLine0.Text);
        Assert.Equal(TimeSpan.FromSeconds(15.87), lastSylLine0.Start); // 16.07 - 0.20
        Assert.True((lastSylLine0.End - lastSylLine0.Start) <= LyricsParser.MaxOpenLastSyllableDuration + TimeSpan.FromMilliseconds(1));

        // Final line open trailing syllable falls back cleanly to DefaultFinalLineLastSyllableDuration (0.8 s)
        var line1Last = result.Lines[1].Syllables![^1];
        Assert.Equal("lah", line1Last.Text);
        Assert.Equal(LyricsParser.DefaultFinalLineLastSyllableDuration, line1Last.End - line1Last.Start);
    }

    [Fact]
    public void ParseLrcContent_RespectsExplicitTrailingEndTagOnEnhancedLrcLine()
    {
        const string lrc = """
            [00:10.00]<00:10.00>Bi<00:10.50>sa <00:11.00>kah?<00:13.20>
            [00:20.00]Next
            """;

        var result = LyricsParser.ParseLrcContent(lrc, LyricsSourceKind.SidecarLrc);

        Assert.Equal(2, result.Lines.Count);
        var syllables = result.Lines[0].Syllables!;
        Assert.Equal(3, syllables.Count);
        Assert.Equal("Bisa kah?", result.Lines[0].Text);
        Assert.Equal(TimeSpan.FromSeconds(11.00), syllables[2].Start);
        Assert.Equal(TimeSpan.FromSeconds(13.20), syllables[2].End);
    }
}
