using Player.App;

namespace Player.Core.Tests;

public class AdaptivePaletteTests
{
    static byte[] FillBgra(int w, int h, byte r, byte g, byte b, byte a = 255)
    {
        var buf = new byte[w * h * 4];
        for (var i = 0; i < buf.Length; i += 4)
        {
            buf[i + 0] = b;
            buf[i + 1] = g;
            buf[i + 2] = r;
            buf[i + 3] = a;
        }
        return buf;
    }

    [Fact]
    public void EmptyOrMonochromeFrame_FallsBackToDefaultPalette()
    {
        Assert.True(AdaptivePalette.FromPixels([], 0, 0, 0).IsDefault);

        var grey = FillBgra(48, 32, 110, 110, 110);
        var palette = AdaptivePalette.FromPixels(grey, 48, 32, 48 * 4);
        Assert.Equal(AdaptivePalette.Default, palette);
    }

    [Fact]
    public void VibrantWarmFrame_ExtractsWarmAccentAndDarkAmbientTop()
    {
        var amber = FillBgra(64, 48, 224, 118, 36);
        var palette = AdaptivePalette.FromPixels(amber, 64, 48, 64 * 4);

        Assert.False(palette.IsDefault);
        Assert.True(palette.Accent.R > palette.Accent.G && palette.Accent.G > palette.Accent.B,
            $"Expected warm amber accent, got {palette.AccentHex}");
        // Ambient top must stay dark so the title bar and cards remain legible.
        Assert.True(palette.Top.R < 40 && palette.Top.G < 40 && palette.Top.B < 40);
        Assert.Matches("^#[0-9A-F]{6}$", palette.AccentHex);
    }

    [Fact]
    public void TwoToneFrame_PicksDistinctSecondaryGlowColor()
    {
        const int w = 64, h = 48;
        var buf = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = (y * w + x) * 4;
                // 65 % crimson primary, 35 % cyan secondary
                var isPrimary = x < w * 65 / 100;
                buf[i + 0] = (byte)(isPrimary ? 50 : 210);
                buf[i + 1] = (byte)(isPrimary ? 30 : 185);
                buf[i + 2] = (byte)(isPrimary ? 215 : 25);
                buf[i + 3] = 255;
            }

        var palette = AdaptivePalette.FromPixels(buf, w, h, w * 4);
        Assert.False(palette.IsDefault);
        Assert.True(palette.Accent.R > palette.Accent.B, $"Expected red primary accent, got {palette.AccentHex}");
        Assert.True(palette.Glow.B > palette.Glow.R, $"Expected cool cyan secondary glow, got {palette.Glow}");
    }
}
