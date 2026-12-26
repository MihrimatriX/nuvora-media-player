using Player.Core;

namespace Player.Core.Tests;

public class SubtitleServiceTests
{
    static SubtitleItem Item(string fileName, string format = "srt", string id = "42", string url = "https://dl.opensubtitles.org/x.gz") =>
        new(id, "Release", fileName, "Turkish", "tr", format, 9, 100, url);

    [Theory]
    [InlineData("Film.2024.srt", "srt", "Film.2024.srt")]
    [InlineData("Film.2024", "ass", "Film.2024.ass")]
    [InlineData("", "srt", "subtitle_42.srt")]
    [InlineData("CON.srt", "srt", "_CON.srt")]
    [InlineData("Film.srt", "exe", "Film.srt")] // unknown formats never become the extension
    public void SafeFileName_KeepsNormalNames_AndFixesOddOnes(string fileName, string format, string expected) =>
        Assert.Equal(expected, SubtitleService.SafeFileName(Item(fileName, format)));

    [Theory]
    [InlineData(@"..\..\evil", "srt", "42")]
    [InlineData("../../evil", "srt", "42")]
    [InlineData(@"C:\Windows\evil", "srt", "42")]
    [InlineData("film", @"x\..\..\..\Startup\evil.bat", "42")]
    [InlineData("film", "x/../../../evil.bat", "42")]
    [InlineData("", "srt", @"..\..\evil")]
    [InlineData("..", "srt", "42")]
    public void SafeFileName_StaysInsideTheTargetFolder(string fileName, string format, string id)
    {
        var root = Path.Combine(Path.GetTempPath(), "subs");
        var name = SubtitleService.SafeFileName(Item(fileName, format, id));

        Assert.Equal(Path.GetFullPath(root), Path.GetDirectoryName(Path.GetFullPath(Path.Combine(root, name))));
        Assert.Equal(name, Path.GetFileName(name));
        Assert.EndsWith(".srt", name);
    }

    [Fact]
    public void SafeFileName_LimitsLength() =>
        Assert.True(SubtitleService.SafeFileName(Item(new string('a', 500))).Length <= 124);

    [Theory]
    [InlineData("https://dl.opensubtitles.org/en/download/1.gz", "https://dl.opensubtitles.org/en/download/1.gz")]
    [InlineData("http://dl.opensubtitles.org/en/download/1.gz", "https://dl.opensubtitles.org/en/download/1.gz")]
    [InlineData("https://evil.example/1.gz", null)]
    [InlineData("https://opensubtitles.org.evil.example/1.gz", null)]
    [InlineData("https://notopensubtitles.org/1.gz", null)]
    [InlineData("https://dl.opensubtitles.org:8443/1.gz", null)]
    [InlineData("file:///C:/Windows/win.ini", null)]
    [InlineData("", null)]
    public void DownloadUri_AllowsOnlyOpenSubtitlesOverHttps(string url, string? expected) =>
        Assert.Equal(expected, SubtitleService.DownloadUri(url)?.AbsoluteUri);

    [Fact]
    public async Task CopyLimited_RejectsLongerSources()
    {
        var ct = TestContext.Current.CancellationToken;
        using var exact = new MemoryStream();
        await SubtitleService.CopyLimitedAsync(new MemoryStream(new byte[1000]), exact, 1000, ct);
        Assert.Equal(1000, exact.Length);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            SubtitleService.CopyLimitedAsync(new MemoryStream(new byte[1001]), new MemoryStream(), 1000, ct));
    }
}
