using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Player.App.Tests;

/// <summary>Renders the main screens to PNG for visual review. Runs only when NUVORA_SNAPSHOTS names an output
/// folder, so the normal test run stays fast and writes nothing.</summary>
public class Snapshots
{
    static readonly string? Dir = Environment.GetEnvironmentVariable("NUVORA_SNAPSHOTS");

    static void Pump(int frames = 14)
    {
        // Lets dispatcher posts, transitions and entrance animations settle before the frame is captured.
        for (var i = 0; i < frames; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(35);
        }
    }

    static void Save(OverlayWindow w, string name)
    {
        Pump();
        w.CaptureRenderedFrame()?.Save(Path.Combine(Dir!, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    static string CreateGradientThumb(string path, byte r1, byte g1, byte b1, byte r2, byte g2, byte b2)
    {
        const int w = 320, h = 180;
        var wb = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using (var fb = wb.Lock())
        {
            var buf = new byte[fb.RowBytes * h];
            for (var y = 0; y < h; y++)
            {
                var ty = y / (double)(h - 1);
                for (var x = 0; x < w; x++)
                {
                    var tx = x / (double)(w - 1);
                    var t = Math.Clamp(tx * 0.65 + ty * 0.35, 0, 1);
                    var i = y * fb.RowBytes + x * 4;
                    buf[i + 0] = (byte)(b1 + (b2 - b1) * t);
                    buf[i + 1] = (byte)(g1 + (g2 - g1) * t);
                    buf[i + 2] = (byte)(r1 + (r2 - r1) * t);
                    buf[i + 3] = 255;
                }
            }
            Marshal.Copy(buf, 0, fb.Address, buf.Length);
        }
        wb.Save(path, PngBitmapEncoderOptions.Default);
        return path;
    }

    static (OverlayWindow, PlayerViewModel) Open(AppSettings? settings = null)
    {
        settings ??= new AppSettings();
        var vm = new PlayerViewModel(new FakePlayer(), settings);
        App.ApplyTheme(settings, vm.Hero?.Thumbnail);
        var w = new OverlayWindow(vm) { Width = 1280, Height = 760 };
        w.Show();
        return (w, vm);
    }

    [AvaloniaFact]
    public void Render()
    {
        if (string.IsNullOrEmpty(Dir)) return;
        Directory.CreateDirectory(Dir);
        Loc.SetLanguage("tr");

        // 1. Welcome start screen (no history yet)
        var (w, vm) = Open();
        Save(w, "1-start-welcome");

        // 2. Playback with seek bar + hover preview (with chapter name) + OSD icon toast
        vm.IsIdle = false;
        vm.Title = "Blade Runner 2049";
        vm.Duration = 9840;
        vm.Chapters =
        [
            new Chapter("Prologue · Sapper's Farm", 0),
            new Chapter("LAPD Baseline Test", 1400),
            new Chapter("Wallace Corporation", 4200),
            new Chapter("Sea Wall Finale", 7800),
        ];
        vm.ChapterIndex = 1;
        vm.Position = 3200;
        vm.IsPaused = false;
        vm.ShowOsd("Ses %80", OsdIcon.Volume);
        Save(w, "2-playback-osd");

        // Hover over the seek bar to show SmartSeek card with chapter + skeleton
        var seekHost = w.FindControl<Grid>("SeekHost")!;
        var seekCenter = seekHost.TranslatePoint(new Point(seekHost.Bounds.Width * 0.55, seekHost.Bounds.Height / 2), w)!.Value;
        w.MouseMove(seekCenter);
        Save(w, "3-seek-hover");

        // 3. Playlist empty illustrated state
        vm.IsPlaylistOpen = true;
        Save(w, "4-playlist-empty");
        vm.IsPlaylistOpen = false;

        // 4. AV Panel glass surface
        vm.IsPanelOpen = true;
        Save(w, "5-av-panel");
        vm.IsPanelOpen = false;

        // 5. Subtitle search modal (illustrated empty state)
        vm.IsSubtitleSearchOpen = true;
        Save(w, "6-subtitle-sheet");
        vm.IsSubtitleSearchOpen = false;

        // 6. Settings modal (frosted acrylic over start screen)
        vm.IsIdle = true;
        vm.OpenSettingsCommand.Execute(null);
        Save(w, "7-settings");
        w.Close();

        // 7. Start screen with warm amber/teal hero thumbnail + adaptive palette + dynamic accent + recent cards + error card
        var thumb1 = CreateGradientThumb(Path.Combine(Dir, "_thumb_hero.png"), 225, 118, 38, 22, 138, 162);
        var thumb2 = CreateGradientThumb(Path.Combine(Dir, "_thumb_r2.png"), 42, 92, 198, 138, 52, 180);
        var settings = new AppSettings { DynamicAccent = true };
        settings.Recent.Add(new RecentItem
        {
            Path = "/movies/dune.mkv", Title = "Dune: Part Two", Chapter = "Bölüm 4 · Arrakis",
            Info = "4K HDR10", Position = 4100, Duration = 9960, Thumb = thumb1,
        });
        settings.Recent.Add(new RecentItem
        {
            Path = "/movies/interstellar.mkv", Title = "Interstellar", Info = "4K UHD",
            Position = 5200, Duration = 10140, Thumb = thumb2,
        });
        settings.Recent.Add(new RecentItem
        {
            Path = "/movies/arrival.mkv", Title = "Arrival", Info = "1080p",
            Position = 1200, Duration = 6960, Thumb = "",
        });
        var (w2, vm2) = Open(settings);
        vm2.ErrorText = "“/movies/missing.mkv” bulunamadı veya okunamadı.";
        Save(w2, "8-start-adaptive-hero");
        w2.Close();

        // Clean up temp thumbnails inside Dir
        File.Delete(thumb1);
        File.Delete(thumb2);
        App.SetAccent("#6D5AE6");
        App.SetAmbient(AdaptivePalette.Default);
    }
}
