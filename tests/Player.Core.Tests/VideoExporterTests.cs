using System.Buffers.Binary;
using System.Text;

namespace Player.Core.Tests;

public sealed class VideoExporterTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("nuvora-export-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    static ExportJob Job(params string[] encoders) => new("in.mkv", "out.mp4", encoders) { Width = 1920, Height = 1080 };

    static string[] Names(ExportJob job) => [.. VideoExporter.Codecs(job).Select(c => c.Name)];

    [Fact]
    public void Codecs_TryTheChosenEncoder_ThenTheCpu()
    {
        Assert.Equal(["h264_amf", "h264_nvenc", "h264_mf", "libsvtav1"], Names(Job("amf", "nvenc")));
        Assert.Equal(["h264_nvenc", "h264_mf", "libsvtav1"], Names(Job("nvenc", "nvenc")));
        Assert.Equal(["h264_mf", "libsvtav1"], Names(Job()));
        Assert.All(VideoExporter.Codecs(Job("qsv")), c => Assert.Equal("yuv420p", c.PixelFormat)); // 10-bit sources too
    }

    [Theory]
    [InlineData("pq", "color_trc=smpte2084")]
    [InlineData("hlg", "color_trc=arib-std-b67")]
    public void Codecs_KeepHdr(string gamma, string transfer)
    {
        var codecs = VideoExporter.Codecs(Job("nvenc") with { Gamma = gamma });

        Assert.Equal([("hevc_nvenc", "p010"), ("libsvtav1", "yuv420p10")], codecs.Select(c => (c.Name, c.PixelFormat)));
        Assert.All(codecs, c => Assert.EndsWith("," + transfer, c.Options));
    }

    [Fact]
    public void Codecs_AvoidH264_Above4096Pixels()
    {
        Assert.Equal(["hevc_nvenc", "libsvtav1"], Names(Job("nvenc") with { Width = 7680, Height = 4320 }));
        Assert.Equal("h264_nvenc", Names(Job("nvenc") with { Width = 3840, Height = 2160 })[0]);
    }

    [Fact]
    public void IsComplete_NeedsTheIndexInFrontOfTheMedia()
    {
        Assert.True(VideoExporter.IsComplete(Boxes("ftyp", "moov", "mdat")));
        Assert.True(VideoExporter.IsComplete(Boxes("ftyp", "free", "moov", "mdat")));
        Assert.False(VideoExporter.IsComplete(Boxes("ftyp", "free", "mdat")));
        Assert.False(VideoExporter.IsComplete(Boxes("ftyp")));
        Assert.False(VideoExporter.IsComplete(Boxes()));
        Assert.False(VideoExporter.IsComplete(Path.Combine(_dir, "missing.mp4")));
    }

    string Boxes(params string[] types)
    {
        var path = Path.Combine(_dir, "boxes.mp4");
        using var file = File.Create(path);
        foreach (var type in types)
        {
            var box = new byte[24];
            BinaryPrimitives.WriteUInt32BigEndian(box, 24);
            Encoding.ASCII.GetBytes(type).CopyTo(box, 4);
            file.Write(box);
        }
        return path;
    }

    // The real libmpv encodes a generated clip on the CPU. Windows' H.264 encoder may be absent (N editions, some
    // servers); then this also covers the step down to SVT-AV1.
    ExportJob Clip(int seconds, double? start = null, double? end = null) =>
        new($"av://lavfi:testsrc2=duration={seconds}:size=321x181:rate=30[out0];sine=duration={seconds}[out1]", Path.Combine(_dir, "çıktı.mp4"), [])
        {
            Width = 321, Height = 181, Duration = seconds, HwDecode = false, Start = start, End = end,
        };

    [MpvFact]
    public async Task Run_WritesACompleteFile_AndReportsProgress()
    {
        var progress = new Recorder();
        var job = Clip(4, start: 1, end: 3);

        var codec = await VideoExporter.RunAsync(job, progress, ct: TestContext.Current.CancellationToken);

        Assert.Contains(codec, new[] { "h264_mf", "libsvtav1" });
        Assert.True(VideoExporter.IsComplete(job.Target));
        Assert.Equal([job.Target], Directory.GetFiles(_dir)); // no .part left
        Assert.True(progress.Values.Count > 2 && progress.Values[^1] > 0.8);
        Assert.Equal(progress.Values.Order(), progress.Values);
    }

    [MpvFact]
    public async Task Run_Cancelled_LeavesNoFile()
    {
        using var cancel = new CancellationTokenSource();
        var progress = new Recorder(_ => cancel.Cancel());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => VideoExporter.RunAsync(Clip(3600), progress, ct: cancel.Token));

        Assert.Empty(Directory.GetFiles(_dir));
    }

    [MpvFact]
    public async Task Run_UnreadableSource_FailsAndLeavesNoFile()
    {
        var job = Clip(1) with { Source = Path.Combine(_dir, "missing.mkv") };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            VideoExporter.RunAsync(job, ct: TestContext.Current.CancellationToken));

        Assert.NotEmpty(error.Message);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    /// <summary>Unlike Progress&lt;T&gt;, records in order on the exporter's own thread.</summary>
    sealed class Recorder(Action<double>? then = null) : IProgress<double>
    {
        public List<double> Values { get; } = [];
        public void Report(double value)
        {
            Values.Add(value);
            then?.Invoke(value);
        }
    }
}
