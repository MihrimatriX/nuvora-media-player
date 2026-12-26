using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Player.App;

/// <summary>Derives an atmospheric start-screen palette (ambient backdrop, glow, hero wash and an optional accent)
/// from a video thumbnail. Falls back to the default Nuvora dusk palette when there is no thumbnail or the frame
/// is monochrome.</summary>
public sealed record AdaptivePalette(
    Color Top,
    Color UpperMid,
    Color LowerMid,
    Color WarmBand,
    Color Bottom,
    Color Glow,
    Color Accent,
    bool IsDefault)
{
    public static readonly AdaptivePalette Default = new(
        Top: Color.Parse("#090B16"),
        UpperMid: Color.Parse("#171930"),
        LowerMid: Color.Parse("#352536"),
        WarmBand: Color.Parse("#523A33"),
        Bottom: Color.Parse("#1E1A2A"),
        Glow: Color.Parse("#4DB98F66"),
        Accent: Color.Parse("#6D5AE6"),
        IsDefault: true);

    public string AccentHex => $"#{Accent.R:X2}{Accent.G:X2}{Accent.B:X2}";

    public LinearGradientBrush CreateAmbientBackground() => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Top, 0.0),
            new GradientStop(UpperMid, 0.38),
            new GradientStop(LowerMid, 0.62),
            new GradientStop(WarmBand, 0.80),
            new GradientStop(Bottom, 1.0),
        },
    };

    public RadialGradientBrush CreateAmbientGlow() => new()
    {
        Center = new RelativePoint(0.70, 0.62, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.70, 0.62, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.42, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.52, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Glow, 0.0),
            new GradientStop(Color.FromArgb(0, Glow.R, Glow.G, Glow.B), 1.0),
        },
    };

    public LinearGradientBrush CreateHeroBackdrop() => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(UpperMid, 0.0),
            new GradientStop(Blend(LowerMid, Accent, 0.35), 0.48),
            new GradientStop(Blend(WarmBand, Glow, 0.35), 0.74),
            new GradientStop(Bottom, 1.0),
        },
    };

    /// <summary>Extracts a palette from an Avalonia bitmap. Accepts a <see cref="WriteableBitmap"/> directly (fast
    /// path used by <see cref="RecentItem"/>) and decodes other bitmaps in memory if needed.</summary>
    public static AdaptivePalette FromBitmap(Bitmap? bitmap)
    {
        if (bitmap is null) return Default;
        try
        {
            if (bitmap is WriteableBitmap wb) return FromWriteable(wb);
            using var ms = new MemoryStream();
            bitmap.Save(ms, PngBitmapEncoderOptions.Default);
            ms.Position = 0;
            using var decoded = WriteableBitmap.Decode(ms);
            return FromWriteable(decoded);
        }
        catch { return Default; }
    }

    static AdaptivePalette FromWriteable(WriteableBitmap wb)
    {
        using var fb = wb.Lock();
        if (fb.Size.Width <= 0 || fb.Size.Height <= 0 || fb.RowBytes <= 0) return Default;
        var rgba = fb.Format == PixelFormat.Rgba8888;
        if (!rgba && fb.Format != PixelFormat.Bgra8888) return Default;
        var total = fb.RowBytes * fb.Size.Height;
        var buffer = new byte[total];
        Marshal.Copy(fb.Address, buffer, 0, total);
        return FromPixels(buffer, fb.Size.Width, fb.Size.Height, fb.RowBytes, isRgba: rgba);
    }

    /// <summary>Samples a 24x16 grid into 12 hue buckets weighted by vibrancy and balanced lightness.</summary>
    public static AdaptivePalette FromPixels(ReadOnlySpan<byte> pixels, int width, int height, int stride, bool isRgba = false)
    {
        if (width <= 0 || height <= 0 || stride < width * 4 || pixels.Length < stride * height)
            return Default;

        const int bins = 12;
        Span<double> weight = stackalloc double[bins];
        Span<double> sinH = stackalloc double[bins];
        Span<double> cosH = stackalloc double[bins];
        Span<double> sumS = stackalloc double[bins];
        Span<double> sumL = stackalloc double[bins];

        var stepX = Math.Max(1, width / 24);
        var stepY = Math.Max(1, height / 16);
        var totalWeight = 0.0;

        for (var y = stepY / 2; y < height; y += stepY)
        {
            var row = y * stride;
            for (var x = stepX / 2; x < width; x += stepX)
            {
                var i = row + x * 4;
                if (pixels[i + 3] < 128) continue;
                var r = pixels[i + (isRgba ? 0 : 2)];
                var g = pixels[i + 1];
                var b = pixels[i + (isRgba ? 2 : 0)];

                RgbToHsl(r, g, b, out var h, out var s, out var l);
                // Skip shadows, blown highlights and near-greys so black bars or subtitles never win.
                if (l < 0.09 || l > 0.90 || s < 0.14) continue;

                var vibrancy = s * (1.0 - Math.Abs(l - 0.50) * 1.45);
                if (vibrancy <= 0.01) continue;

                var bin = (int)(h / 30.0) % bins;
                var rad = h * Math.PI / 180.0;
                weight[bin] += vibrancy;
                sinH[bin] += Math.Sin(rad) * vibrancy;
                cosH[bin] += Math.Cos(rad) * vibrancy;
                sumS[bin] += s * vibrancy;
                sumL[bin] += l * vibrancy;
                totalWeight += vibrancy;
            }
        }

        if (totalWeight < 0.5) return Default;

        var primaryBin = 0;
        for (var b = 1; b < bins; b++)
            if (weight[b] > weight[primaryBin]) primaryBin = b;

        var primaryHue = MeanHue(sinH[primaryBin], cosH[primaryBin], primaryBin * 30.0 + 15.0);
        var primarySat = sumS[primaryBin] / weight[primaryBin];

        // Look for a distinct secondary hue (>= 50 deg away) with enough presence to colour the ambient glow.
        var secondaryBin = -1;
        var bestSecond = weight[primaryBin] * 0.22;
        for (var b = 0; b < bins; b++)
        {
            if (weight[b] <= bestSecond) continue;
            var h = MeanHue(sinH[b], cosH[b], b * 30.0 + 15.0);
            if (HueDistance(primaryHue, h) < 50.0) continue;
            bestSecond = weight[b];
            secondaryBin = b;
        }

        var secondaryHue = secondaryBin >= 0
            ? MeanHue(sinH[secondaryBin], cosH[secondaryBin], secondaryBin * 30.0 + 15.0)
            : (primaryHue + 34.0) % 360.0;
        var secondarySat = secondaryBin >= 0
            ? sumS[secondaryBin] / weight[secondaryBin]
            : Math.Clamp(primarySat * 0.85, 0.30, 0.65);

        var top = HslToColor(primaryHue, Math.Clamp(primarySat * 0.55, 0.22, 0.45), 0.06);
        var upper = HslToColor(primaryHue, Math.Clamp(primarySat * 0.62, 0.24, 0.50), 0.13);
        var lower = HslToColor(LerpHue(primaryHue, secondaryHue, 0.45), Math.Clamp(primarySat * 0.50, 0.20, 0.46), 0.18);
        var warm = HslToColor(secondaryHue, Math.Clamp(secondarySat * 0.55, 0.22, 0.48), 0.23);
        var bottom = HslToColor(primaryHue, Math.Clamp(primarySat * 0.40, 0.16, 0.36), 0.10);
        var glowRgb = HslToColor(secondaryHue, Math.Clamp(secondarySat * 0.80, 0.38, 0.68), 0.54);
        var glow = Color.FromArgb(0x4D, glowRgb.R, glowRgb.G, glowRgb.B);
        var accent = HslToColor(primaryHue, Math.Clamp(primarySat, 0.56, 0.78), 0.54);

        return new AdaptivePalette(top, upper, lower, warm, bottom, glow, accent, IsDefault: false);
    }

    static double MeanHue(double sinSum, double cosSum, double fallback)
    {
        if (Math.Abs(sinSum) < 1e-6 && Math.Abs(cosSum) < 1e-6) return fallback;
        var deg = Math.Atan2(sinSum, cosSum) * 180.0 / Math.PI;
        return deg < 0 ? deg + 360.0 : deg;
    }

    static double HueDistance(double a, double b)
    {
        var d = Math.Abs(a - b) % 360.0;
        return d > 180.0 ? 360.0 - d : d;
    }

    static double LerpHue(double a, double b, double t)
    {
        var diff = ((b - a + 540.0) % 360.0) - 180.0;
        return (a + diff * t + 360.0) % 360.0;
    }

    static Color Blend(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));

    static void RgbToHsl(byte r8, byte g8, byte b8, out double h, out double s, out double l)
    {
        var r = r8 / 255.0;
        var g = g8 / 255.0;
        var b = b8 / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var d = max - min;
        l = (max + min) / 2.0;

        if (d < 1e-6) { h = 0; s = 0; return; }

        s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
        h = max == r ? ((g - b) / d + (g < b ? 6.0 : 0.0)) * 60.0
          : max == g ? ((b - r) / d + 2.0) * 60.0
          : ((r - g) / d + 4.0) * 60.0;
    }

    static Color HslToColor(double h, double s, double l)
    {
        var c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
        var x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        var m = l - c / 2.0;
        var (r, g, b) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        return Color.FromRgb(
            (byte)Math.Clamp(Math.Round((r + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((g + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((b + m) * 255.0), 0, 255));
    }
}
