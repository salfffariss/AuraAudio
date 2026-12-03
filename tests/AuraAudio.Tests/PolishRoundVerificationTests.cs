using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AuraAudio.Core.Models;
using AuraAudio.Database;
using AuraAudio.Metadata;
using AuraAudio.UI.Controls;
using AuraAudio.UI.Helpers;
using AuraAudio.UI.ViewModels;
using AuraAudio.UI.Views;
using AuraAudio.UI.Windows;
using Microsoft.Data.Sqlite;
using Xunit;
using Track = AuraAudio.Core.Models.Track;

namespace AuraAudio.Tests;

[Collection("WpfSta")]
public class PolishRoundVerificationTests
{
    private static void RunInSta(Action action) => WpfStaTestRunner.Run(action);

    private static void FlushDispatcher(DispatcherObject target)
    {
        target.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        target.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
    }

    private static List<T> FindVisualDescendants<T>(DependencyObject parent) where T : DependencyObject
    {
        var results = new List<T>();
        CollectVisualAndLogicalDescendants(parent, new HashSet<DependencyObject>(), results);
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
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typed && !results.Contains(typed))
                {
                    results.Add(typed);
                }
                CollectVisualAndLogicalDescendants(child, visited, results);
            }
        }

        foreach (object logicalChild in LogicalTreeHelper.GetChildren(parent))
        {
            if (logicalChild is DependencyObject dep)
            {
                if (dep is T typed && !results.Contains(typed))
                {
                    results.Add(typed);
                }
                CollectVisualAndLogicalDescendants(dep, visited, results);
            }
        }
    }

    private static T? FindByName<T>(DependencyObject root, string name) where T : FrameworkElement =>
        FindVisualDescendants<T>(root).FirstOrDefault(el => string.Equals(el.Name, name, StringComparison.Ordinal));

    private static T? FindByAutomationId<T>(DependencyObject root, string automationId) where T : DependencyObject =>
        FindVisualDescendants<T>(root).FirstOrDefault(el => string.Equals(AutomationProperties.GetAutomationId(el), automationId, StringComparison.Ordinal));

    private static (string TempDir, DatabaseManager Db) CreateIsolatedDb()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "AuraAudio_PolishTests_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "test_library.db");
        var db = new DatabaseManager(dbPath);
        db.Initialize();
        return (tempDir, db);
    }

    private static void CleanupIsolatedDb(string tempDir, DatabaseManager db)
    {
        db.Dispose();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(tempDir, recursive: true); } catch { }
    }

    private static Track MakeTrack(
        long id,
        string title,
        string artist,
        string album,
        int trackNumber,
        string? coverKey = null,
        AudioStreamSpec? spec = null) =>
        new(
            id: id,
            filePath: $@"C:\Synthetic\{id}_{title}.flac",
            title: title,
            artist: artist,
            sortArtist: artist,
            album: album,
            albumArtist: artist,
            year: 2025,
            trackNumber: trackNumber,
            discNumber: 1,
            duration: TimeSpan.FromMinutes(3.5),
            streamSpec: spec ?? AudioStreamSpec.StudioMaster96k(AudioCodec.FLAC),
            fileSizeBytes: 24_000_000,
            dateAdded: DateTime.UtcNow,
            hasEmbeddedCover: !string.IsNullOrEmpty(coverKey),
            coverArtCacheKey: coverKey);

    private static MainWindow CreateOffScreenMainWindow(MainViewModel vm, double width = 1280, double height = 800) =>
        new(vm)
        {
            ShowInTaskbar = false,
            Left = -20000,
            Top = -20000,
            Width = width,
            Height = height
        };

    [Fact]
    public void DockCapsuleHighlight_SongsDynamicRowIndex_AndFormatBadgeAtMinWidth_AreEnforced()
    {
        RunInSta(() =>
        {
            string prevLang = LocalizationManager.CurrentLanguage;
            LocalizationManager.SetLanguage("en");
            var (tempDir, db) = CreateIsolatedDb();
            MainWindow? win = null;

            try
            {
                db.InsertOrUpdateTrack(MakeTrack(1, "Zulu Song", "Artist A", "Album 1", trackNumber: 12,
                    spec: new AudioStreamSpec(AudioCodec.FLAC, 44_100, BitDepth.Bit16, 2, 950)));
                db.InsertOrUpdateTrack(MakeTrack(2, "Alpha Song", "Artist B", "Album 2", trackNumber: 7,
                    spec: new AudioStreamSpec(AudioCodec.DSD_DSF, 2_822_400, BitDepth.DSD1Bit, 2, 5_645)));
                db.InsertOrUpdateTrack(MakeTrack(3, "Beta Song", "Artist C", "Album 3", trackNumber: 4,
                    spec: AudioStreamSpec.StudioMaster96k(AudioCodec.ALAC)));

                using var vm = new MainViewModel(db: db);
                win = CreateOffScreenMainWindow(vm, width: 960, height: 640);
                win.Show();
                FlushDispatcher(win);

                // Stage 1: FloatingDockCapsule keeps BorderThickness(0) externally and has 1px white top-edge inset border
                var dockCapsule = Assert.IsType<Border>(win.FindName("FloatingDockCapsule"));
                Assert.Equal(new Thickness(0), dockCapsule.BorderThickness);
                var highlightBorder = FindVisualDescendants<Border>(dockCapsule)
                    .FirstOrDefault(b => b.BorderThickness == new Thickness(0, 1, 0, 0));
                Assert.NotNull(highlightBorder);

                // Stage 2: SongsView at minimum 960px width: dynamic 1..N "#" column & non-truncating format badge
                vm.NavigateCommand.Execute("Songs");
                win.UpdateLayout();
                FlushDispatcher(win);

                var songsView = FindVisualDescendants<SongsView>(win).FirstOrDefault();
                Assert.NotNull(songsView);
                var grid = FindByName<DataGrid>(songsView!, "SongsDataGrid");
                Assert.NotNull(grid);

                // Format column never truncates even at 960px minimum width
                var colFormat = grid!.Columns.First(c => Equals(c.Header, "FORMAT"));
                Assert.True(colFormat.ActualWidth >= 140.0, $"Expected Format column >= 140px at 960px window, got {colFormat.ActualWidth:F1}");

                var formatTextBlocks = FindVisualDescendants<TextBlock>(grid)
                    .Where(tb => tb.Name == "FormatText" && tb.IsVisible)
                    .ToList();
                Assert.NotEmpty(formatTextBlocks);
                Assert.All(formatTextBlocks, tb =>
                {
                    Assert.Equal(TextTrimming.None, tb.TextTrimming);
                    Assert.Equal(TextWrapping.NoWrap, tb.TextWrapping);
                });

                // Verify initial 1-based row indices (not metadata TrackNumber 12, 7, 4)
                var row0 = (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(0);
                var row1 = (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(1);
                var row2 = (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(2);
                Assert.NotNull(row0);
                Assert.NotNull(row1);
                Assert.NotNull(row2);
                Assert.Equal("1", FluidBehaviors.GetDisplayRowIndex(row0));
                Assert.Equal("2", FluidBehaviors.GetDisplayRowIndex(row1));
                Assert.Equal("3", FluidBehaviors.GetDisplayRowIndex(row2));

                // Sort ascending by Title -> rows reorder, DisplayRowIndex still 1, 2, 3!
                grid.Items.SortDescriptions.Clear();
                grid.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription(nameof(Track.Title), System.ComponentModel.ListSortDirection.Ascending));
                grid.Items.Refresh();
                FlushDispatcher(grid);

                var sortedRow0 = (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(0);
                Assert.Equal("Alpha Song", ((Track)sortedRow0.Item).Title);
                Assert.Equal("1", FluidBehaviors.GetDisplayRowIndex(sortedRow0));

                // AlbumDetailView preserves original metadata TrackNumber
                var album = vm.DisplayedAlbums.First(a => a.Title == "Album 1");
                vm.OpenAlbumDetailCommand.Execute(album);
                win.UpdateLayout();
                FlushDispatcher(win);
                var albumDetail = FindVisualDescendants<AlbumDetailView>(win).FirstOrDefault();
                Assert.NotNull(albumDetail);
                Assert.Contains(FindVisualDescendants<TextBlock>(albumDetail!), tb => tb.Text == "12");
            }
            finally
            {
                win?.Close();
                CleanupIsolatedDb(tempDir, db);
                LocalizationManager.SetLanguage(prevLang);
            }
        });
    }

    [Fact]
    public void AlbumsCornerBadgeContrast_ArtistsWidthAndButton_AndPlaylistMosaicSeparation_Hold()
    {
        RunInSta(() =>
        {
            string prevLang = LocalizationManager.CurrentLanguage;
            LocalizationManager.SetLanguage("en");
            var (tempDir, db) = CreateIsolatedDb();
            MainWindow? win = null;

            try
            {
                // 4 distinct tracks/covers for playlist mosaic + a small 1-track artist
                for (int i = 1; i <= 4; i++)
                {
                    db.InsertOrUpdateTrack(MakeTrack(
                        i,
                        $"Track {i}",
                        i == 1 ? "Solo Small Artist" : $"Artist {i}",
                        $"Album {i}",
                        trackNumber: i,
                        coverKey: $"cover_key_{i}",
                        spec: i == 1 ? AudioStreamSpec.StudioMaster96k(AudioCodec.FLAC) : AudioStreamSpec.StandardCd(AudioCodec.FLAC)));
                }

                long mosaicPlaylistId = db.CreatePlaylist("Mosaic Mix", new long[] { 1, 2, 3, 4 });
                long smallPlaylistId = db.CreatePlaylist("Mini Mix", new long[] { 1 });

                using var vm = new MainViewModel(db: db);
                win = CreateOffScreenMainWindow(vm, width: 1360, height: 840);
                win.Show();
                FlushDispatcher(win);

                // 1. Albums: corner HI-RES pill contrast (>11:1) & keyboard focus reveals HoverOverlay
                vm.NavigateCommand.Execute("Albums");
                win.UpdateLayout();
                FlushDispatcher(win);

                var badgeBrush = Assert.IsType<SolidColorBrush>(Application.Current.FindResource("Brush.Overlay.ArtworkBadgeBg"));
                var peakBrush = Assert.IsType<SolidColorBrush>(Application.Current.FindResource("Brush.Text.Peak"));
                double lumBadge = RelativeLuminanceCompositeOnWhite(badgeBrush.Color);
                double lumPeak = RelativeLuminance(peakBrush.Color.R, peakBrush.Color.G, peakBrush.Color.B);
                double contrastOnWhiteCover = (lumPeak + 0.05) / (lumBadge + 0.05);
                Assert.True(contrastOnWhiteCover > 11.0, $"Corner HI-RES badge contrast must exceed 11:1 on pure white art, got {contrastOnWhiteCover:F2}:1");

                var albumsView = FindVisualDescendants<AlbumsView>(win).FirstOrDefault();
                Assert.NotNull(albumsView);
                var hiResCorner = FindVisualDescendants<Border>(albumsView!)
                    .FirstOrDefault(b => b.Name == "HiResCornerBadge" && b.Visibility == Visibility.Visible);
                Assert.NotNull(hiResCorner);

                var firstAlbumTile = FindVisualDescendants<Grid>(albumsView!)
                    .FirstOrDefault(g => g.Focusable && g.DataContext is Album);
                Assert.NotNull(firstAlbumTile);
                firstAlbumTile!.Focus();
                FlushDispatcher(firstAlbumTile);
                var hoverOverlay = FindByName<Border>(firstAlbumTile, "HoverOverlay");
                Assert.NotNull(hoverOverlay);
                Assert.Equal(Visibility.Visible, hoverOverlay!.Visibility);

                // 2. Artists: small artist content capped <= 920px & obvious Open Artist Page secondary button
                vm.NavigateCommand.Execute("Artists");
                var smallArtist = vm.DisplayedArtists.First(a => a.Name == "Solo Small Artist");
                vm.ViewArtistDetail(smallArtist);
                win.UpdateLayout();
                FlushDispatcher(win);

                var artistsView = FindVisualDescendants<ArtistsView>(win).FirstOrDefault();
                Assert.NotNull(artistsView);
                var openArtistBtn = FindByAutomationId<Button>(artistsView!, "Aura.Artists.OpenFullPage");
                Assert.NotNull(openArtistBtn);
                Assert.True(openArtistBtn!.IsVisible);
                var rightGrid = FindVisualDescendants<ScrollViewer>(artistsView!)
                    .Select(sv => sv.Content as FrameworkElement)
                    .FirstOrDefault(fe => fe is Grid g && g.MaxWidth <= 920);
                Assert.NotNull(rightGrid);

                // 3. PlaylistsOverview & PlaylistDetail: 4-cover mosaic vs <4 fallback + Created label + Delete separated
                vm.NavigateCommand.Execute("Playlists");
                win.UpdateLayout();
                FlushDispatcher(win);

                var mosaicItem = vm.SavedPlaylistCards.First(c => c.Playlist.Id == mosaicPlaylistId);
                var smallItem = vm.SavedPlaylistCards.First(c => c.Playlist.Id == smallPlaylistId);
                Assert.True(mosaicItem.HasFourArtworkMosaic);
                Assert.False(smallItem.HasFourArtworkMosaic);
                Assert.StartsWith("Created ", mosaicItem.CreatedDateLabel);

                vm.OpenPlaylistCommand.Execute(mosaicItem);
                win.UpdateLayout();
                FlushDispatcher(win);

                var detailView = FindVisualDescendants<PlaylistDetailView>(win).FirstOrDefault();
                Assert.NotNull(detailView);
                Assert.True(vm.HasSelectedPlaylistMosaic);
                Assert.StartsWith("Created ", vm.SelectedPlaylistCreatedLabel);

                var deleteBtn = FindByAutomationId<Button>(detailView!, "Aura.PlaylistDetail.Delete");
                Assert.NotNull(deleteBtn);
                Assert.True(deleteBtn!.IsVisible);

                var listBox = FindByName<ListBox>(detailView, "PlaylistTracksList");
                Assert.NotNull(listBox);
                var lbi0 = (ListBoxItem)listBox!.ItemContainerGenerator.ContainerFromIndex(0);
                var lbi1 = (ListBoxItem)listBox.ItemContainerGenerator.ContainerFromIndex(1);
                Assert.Equal("1", FluidBehaviors.GetDisplayRowIndex(lbi0));
                Assert.Equal("2", FluidBehaviors.GetDisplayRowIndex(lbi1));
            }
            finally
            {
                win?.Close();
                CleanupIsolatedDb(tempDir, db);
                LocalizationManager.SetLanguage(prevLang);
            }
        });
    }

    [Fact]
    public void LocalizationNumbers_PlainSummary_InfoSheet_MiniPlayerTargets_AndScrollReversal_Hold()
    {
        RunInSta(() =>
        {
            string prevLang = LocalizationManager.CurrentLanguage;
            var (tempDir, db) = CreateIsolatedDb();
            MainWindow? win = null;
            MiniPlayerWindow? mini = null;

            try
            {
                var track = MakeTrack(1, "Test Audio", "Tester", "Test Album", 1,
                    spec: new AudioStreamSpec(AudioCodec.FLAC, 88_200, BitDepth.Bit24, 2, 2_822));
                db.InsertOrUpdateTrack(track);

                var report = new AudioIntegrityReport(
                    sourceSpec: track.StreamSpec,
                    hardwareSpec: AudioStreamSpec.StudioMaster96k(AudioCodec.FLAC),
                    verdict: AuthenticityVerdict.VerifiedLossless,
                    detectedCutoffHz: 38_400,
                    explanation: "Verified lossless spectral ceiling.",
                    isTrue24Bit: true,
                    lsbActivityPercentage: 99.6,
                    spectrumDbBins: new double[] { -10.0, -15.0, -20.0, -45.0, -90.0 },
                    lsbEntropy: 7.98);

                // Check EN dot decimals & ID comma decimals across models & Inspector
                LocalizationManager.SetLanguage("en");
                Assert.Contains("99.6%", report.FormattedLsbActivity);
                Assert.Contains("7.98", report.FormattedLsbEntropy);
                Assert.False(string.IsNullOrWhiteSpace(report.PlainLanguageSummary));
                Assert.Contains("88.2", track.StreamSpec.FormattedResolution);

                LocalizationManager.SetLanguage("id");
                Assert.Contains("99,6%", report.FormattedLsbActivity);
                Assert.Contains("7,98", report.FormattedLsbEntropy);
                Assert.False(string.IsNullOrWhiteSpace(report.PlainLanguageSummary));
                Assert.Contains("88,2", track.StreamSpec.FormattedResolution);

                LocalizationManager.SetLanguage("en");
                using var vm = new MainViewModel(db: db);
                vm.CurrentTrack = track;
                vm.CurrentIntegrityReport = report;
                win = CreateOffScreenMainWindow(vm, width: 1280, height: 800);
                win.Show();
                FlushDispatcher(win);

                // Mouse-triggered Get Info Esc focus restoration & rapid open/close stability
                var infoBtn = FindByAutomationId<Button>(win, "Aura.Dock.Info");
                Assert.NotNull(infoBtn);
                infoBtn!.Focus();
                FlushDispatcher(infoBtn);

                for (int cycle = 0; cycle < 3; cycle++)
                {
                    vm.Presentation.IsInfoSheetOpen = true;
                    FlushDispatcher(win);
                    vm.Presentation.IsInfoSheetOpen = false;
                    FlushDispatcher(win);
                }

                vm.Presentation.IsInfoSheetOpen = true;
                FlushDispatcher(win);
                Assert.True(vm.Presentation.IsInfoSheetOpen);

                var src = PresentationSource.FromVisual(win);
                Assert.NotNull(src);
                var esc = new KeyEventArgs(Keyboard.PrimaryDevice, src!, 0, Key.Escape)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent,
                    Source = Keyboard.FocusedElement ?? win
                };
                ((UIElement)(Keyboard.FocusedElement ?? win)).RaiseEvent(esc);
                FlushDispatcher(win);
                Assert.False(vm.Presentation.IsInfoSheetOpen);
                Assert.Same(infoBtn, Keyboard.FocusedElement);

                // MiniPlayer 32x32 button touch targets
                mini = new MiniPlayerWindow(vm)
                {
                    ShowInTaskbar = false,
                    Left = -20000,
                    Top = -20000
                };
                mini.Show();
                mini.UpdateLayout();
                FlushDispatcher(mini);

                foreach (string autoId in new[]
                {
                    "Aura.MiniPlayer.LyricsTray",
                    "Aura.MiniPlayer.QueueTray",
                    "Aura.MiniPlayer.ToggleMode",
                    "Aura.MiniPlayer.Return"
                })
                {
                    var ctrl = FindByAutomationId<FrameworkElement>(mini, autoId);
                    Assert.NotNull(ctrl);
                    Assert.True(ctrl!.Width >= 32.0, $"{autoId} width must be >= 32 DIP, got {ctrl.Width}");
                    Assert.True(ctrl.Height >= 32.0, $"{autoId} height must be >= 32 DIP, got {ctrl.Height}");
                }

                // SpekSpectrumControl renders cleanly with hover crosshair point
                var spek = new SpekSpectrumControl
                {
                    Width = 600,
                    Height = 260,
                    Report = report
                };
                spek.Measure(new Size(600, 260));
                spek.Arrange(new Rect(0, 0, 600, 260));
                spek.SetHoverPointForTest(new Point(320, 120));

                // Full-Screen wide (1536x860) stretched split-lyrics column & SyncedLyricsViewport edge-reverse damping
                win.Width = 1536;
                win.Height = 860;
                vm.Lyrics.ApplyParsedResult(LyricsParser.ParseLrcContent(
                    string.Join("\n", Enumerable.Range(1, 40).Select(i => $"[{i / 60:D2}:{i % 60:D2}.00] Line number {i} for scroll test"))));
                vm.Presentation.IsFullScreenLyricsOpen = true;
                vm.Presentation.IsFullScreenOpen = true;
                win.UpdateLayout();
                FlushDispatcher(win);

                var lyricsStageHost = FindByName<Border>(win, "LyricsStageHost");
                Assert.NotNull(lyricsStageHost);
                Assert.True(lyricsStageHost!.ActualWidth >= 560.0,
                    $"LyricsStageHost must stretch across ColLyrics (expected >= 560px, got {lyricsStageHost.ActualWidth:F1}px)");

                var viewport = FindVisualDescendants<SyncedLyricsViewport>(lyricsStageHost)
                    .FirstOrDefault(v => v.IsVisible && v.LogicalRowCount > 0)
                    ?? FindVisualDescendants<SyncedLyricsViewport>(lyricsStageHost).FirstOrDefault();
                Assert.NotNull(viewport);
                Assert.True(viewport!.ActualWidth >= 540.0,
                    $"SyncedLyricsViewport must not shrink-to-fit collapsed width (got {viewport.ActualWidth:F1}px)");

                var velocityField = typeof(SyncedLyricsViewport).GetField("_scrollVelocity", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(velocityField);
                velocityField!.SetValue(viewport!, 500.0);

                var wheelMethod = typeof(SyncedLyricsViewport).GetMethod(
                    "OnPreviewMouseWheel",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                    binder: null,
                    types: new[] { typeof(object), typeof(MouseWheelEventArgs) },
                    modifiers: null);
                Assert.NotNull(wheelMethod);
                var wheelUp = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120)
                {
                    RoutedEvent = UIElement.PreviewMouseWheelEvent,
                    Source = viewport
                };
                wheelMethod!.Invoke(viewport!, new object[] { viewport!, wheelUp });
                double postVelocity = (double)velocityField.GetValue(viewport!)!;
                Assert.Equal(0.0, postVelocity);
                vm.Presentation.ExitFullScreenCommand.Execute(null);
            }
            finally
            {
                mini?.Close();
                win?.Close();
                CleanupIsolatedDb(tempDir, db);
                LocalizationManager.SetLanguage(prevLang);
            }
        });
    }

    private static double RelativeLuminanceCompositeOnWhite(Color c)
    {
        double a = c.A / 255.0;
        byte r = (byte)Math.Round(c.R * a + 255.0 * (1.0 - a));
        byte g = (byte)Math.Round(c.G * a + 255.0 * (1.0 - a));
        byte b = (byte)Math.Round(c.B * a + 255.0 * (1.0 - a));
        return RelativeLuminance(r, g, b);
    }

    private static double RelativeLuminance(byte r, byte g, byte b)
    {
        static double Channel(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
    }
}
