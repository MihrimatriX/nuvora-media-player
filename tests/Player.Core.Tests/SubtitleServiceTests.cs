using System.IO.Compression;
using System.Text;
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

    [Fact]
    public void ParseApiResults_ReadsOneItemPerFile()
    {
        const string json = """
            {"total_count":2,"data":[
              {"id":"1","type":"subtitle","attributes":{"language":"pt-BR","download_count":1200,"ratings":8.5,"release":"Film.2024.1080p",
                "files":[{"file_id":11,"cd_number":1,"file_name":"Film.2024.CD1.ass"},{"file_id":12,"cd_number":2,"file_name":"Film.2024.CD2"}]}},
              {"id":"2","type":"subtitle","attributes":{"language":"tr","download_count":null,"ratings":0,"release":null,"files":[{"file_name":"no id"}]}}
            ]}
            """;
        var items = SubtitleService.ParseApiResults(json);

        Assert.Equal([(11L, "ass"), (12L, "srt")], items.Select(i => (i.FileId, i.Format)));
        Assert.Equal(("Film.2024.1080p", "pt", 8.5, 1200), (items[0].DisplayTitle, items[0].LanguageCode, items[0].Rating, items[0].Downloads));
        Assert.Empty(SubtitleService.ParseApiResults("""{"message":"nothing"}"""));
    }

    [Fact]
    public void Unpack_ReadsGzipAndPlainText()
    {
        const string text = "1\n00:00:01,000 --> 00:00:02,000\nMerhaba";
        var plain = new MemoryStream();
        plain.Write(Encoding.UTF8.GetBytes(text));
        var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Compress, leaveOpen: true)) gzip.Write(Encoding.UTF8.GetBytes(text));

        Assert.Equal(text, new StreamReader(SubtitleService.Unpack(plain)).ReadToEnd());
        Assert.Equal(text, new StreamReader(SubtitleService.Unpack(packed)).ReadToEnd());
        Assert.Equal("", new StreamReader(SubtitleService.Unpack(new MemoryStream())).ReadToEnd());
    }
}
