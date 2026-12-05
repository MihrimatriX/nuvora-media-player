using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Player.App.Tests;

public class UiPolishTests
{
    static WriteableBitmap SolidThumb(byte r, byte g, byte b)
    {
        const int w = 64, h = 36;
        var wb = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using var fb = wb.Lock();
        var buf = new byte[fb.RowBytes * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * fb.RowBytes + x * 4;
                buf[i + 0] = b;
                buf[i + 1] = g;
                buf[i + 2] = r;
                buf[i + 3] = 255;
            }
        Marshal.Copy(buf, 0, fb.Address, buf.Length);
        return wb;
    }

    [AvaloniaFact]
    public void ApplyTheme_UpdatesAmbientAlways_AndUpdatesAccentOnlyWhenDynamicAccentEnabled()
    {
        try
        {
            using var tealThumb = SolidThumb(20, 175, 168);
            var settings = new AppSettings { Accent = "#6D5AE6", DynamicAccent = false };

            App.ApplyTheme(settings, tealThumb);
            var manualAccent = ((ISolidColorBrush)Application.Current!.Resources["Accent"]!).Color;
            Assert.Equal(Color.Parse("#6D5AE6"), manualAccent);
            var ambient = Assert.IsType<LinearGradientBrush>(Application.Current.Resources["AmbientBg"]);
            Assert.NotEqual(AdaptivePalette.Default.WarmBand, ambient.GradientStops[3].Color);

            settings.DynamicAccent = true;
            App.ApplyTheme(settings, tealThumb);
            var dynamicAccent = ((ISolidColorBrush)Application.Current.Resources["Accent"]!).Color;
            Assert.NotEqual(Color.Parse("#6D5AE6"), dynamicAccent);
            Assert.True(dynamicAccent.G > dynamicAccent.R && dynamicAccent.B > dynamicAccent.R);
        }
        finally
        {
            App.SetAccent("#6D5AE6");
            App.SetAmbient(AdaptivePalette.Default);
        }
    }

    [AvaloniaFact]
    public void OsdToast_DisplaysMatchingIconAndText()
    {
        var vm = new PlayerViewModel(new FakePlayer(), new AppSettings()) { IsIdle = false };
        var overlay = new OverlayWindow(vm) { Width = 1280, Height = 760 };
        overlay.Show();

        vm.ShowOsd("Ses %75", OsdIcon.Volume);
        Dispatcher.UIThread.RunJobs();

        var pill = overlay.FindControl<Border>("OsdPill")!;
        var text = overlay.FindControl<TextBlock>("OsdText")!;
        var icon = overlay.FindControl<Avalonia.Controls.Shapes.Path>("OsdIconPath")!;
        Assert.True(pill.IsVisible);
        Assert.Equal("Ses %75", text.Text);
        Assert.True(Application.Current!.TryFindResource("IcoSpeaker", out var speakerIcon));
        Assert.Same(speakerIcon, icon.Data);

        vm.ShowOsd("Altyazı boyutu", OsdIcon.Subtitle);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Application.Current!.TryFindResource("IcoSubs", out var subsIcon));
        Assert.Same(subsIcon, icon.Data);

        overlay.Close();
    }

    [AvaloniaFact]
    public void FileChip_IsHiddenWhenEmpty_AndErrorBannerCanBeDismissed()
    {
        var vm = new PlayerViewModel(new FakePlayer(), new AppSettings())
        {
            IsIdle = false,
            IsPlaylistOpen = true,
            ErrorText = "Missing file",
        };
        Assert.False(vm.ShowFileChip);

        vm.DismissErrorCommand.Execute(null);
        Assert.Null(vm.ErrorText);
    }
}
