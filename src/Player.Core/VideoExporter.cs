using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using static Player.Core.MpvNative;

namespace Player.Core;

/// <summary>What to export. <paramref name="Encoders"/> ("nvenc", "amf", "qsv") are tried in order; the CPU is always
/// the last resort.</summary>
public sealed record ExportJob(string Source, string Target, IReadOnlyList<string> Encoders)
{
    public bool HwDecode { get; init; } = true;
    public bool Deinterlace { get; init; } = true;
    /// <summary>mpv's video-params/gamma. "pq" and "hlg" stay HDR in the exported file.</summary>
    public string? Gamma { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public double Duration { get; init; }
    /// <summary>Range in seconds; null exports from the start / to the end.</summary>
    public double? Start { get; init; }
    public double? End { get; init; }
    /// <summary>mpv audio track id; null leaves the choice to mpv.</summary>
    public long? AudioId { get; init; }
    public int AudioChannels { get; init; } = 2;
}

/// <summary>One encoder attempt: FFmpeg codec name, its options and the pixel format it is fed.</summary>
public sealed record ExportCodec(string Name, string Options, string PixelFormat);

/// <summary>Writes a video to MP4 with a separate, windowless libmpv instance in encoding mode, so playback goes on
/// undisturbed. The LGPL build has no x264/x265: the CPU path is Windows' own H.264 encoder, then SVT-AV1.</summary>
public static class VideoExporter
{
    const int EndFileReasonEof = 0;

    /// <summary>H.264 for compatibility; HEVC or AV1 where H.264 falls short (HDR needs 10 bits, and hardware H.264
    /// encoders stop at 4096 pixels).</summary>
    public static IReadOnlyList<ExportCodec> Codecs(ExportJob job)
    {
        // mpv passes primaries and matrix on to the encoder but not the transfer curve; without it HDR plays washed out.
        var transfer = job.Gamma switch { "pq" => ",color_trc=smpte2084", "hlg" => ",color_trc=arib-std-b67", _ => "" };
        var hdr = transfer.Length > 0;
        var modern = hdr || Math.Max(job.Width, job.Height) > 4096;
        var family = modern ? "hevc" : "h264";
        var hwFormat = hdr ? "p010" : "yuv420p";

        var list = new List<ExportCodec>();
        foreach (var encoder in job.Encoders.Distinct())
        {
            var options = encoder switch
            {
                "nvenc" => "preset=p5,rc=vbr,cq=21,b=0",
                "amf" => "quality=quality,rc=cqp,qp_i=20,qp_p=22",
                "qsv" => "preset=medium,global_quality=22",
                _ => null,
            };
            if (options is not null) list.Add(new($"{family}_{encoder}", options + transfer, hwFormat));
        }
        if (!modern) list.Add(new("h264_mf", "rate_control=quality,quality=70", "yuv420p"));
        list.Add(new("libsvtav1", "preset=8,crf=28" + transfer, hdr ? "yuv420p10" : "yuv420p"));
        return list;
    }

    /// <summary>Exports on a background thread and returns the codec that did it. A cancelled or failed export leaves
    /// no file behind. Throws <see cref="OperationCanceledException"/> or <see cref="InvalidOperationException"/>.</summary>
    /// <param name="progress">0..1, reported from the background thread.</param>
    public static Task<string> RunAsync(ExportJob job, IProgress<double>? progress = null, Action<string>? log = null, CancellationToken ct = default) =>
        Task.Factory.StartNew(() => Run(job, progress, log, ct), ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    static string Run(ExportJob job, IProgress<double>? progress, Action<string>? log, CancellationToken ct)
    {
        var partial = job.Target + ".part";
        var error = "";
        try
        {
            foreach (var codec in Codecs(job))
            {
                var started = Encode(job, codec, partial, progress, out var failure, ct);
                ct.ThrowIfCancellationRequested();
                if (failure is null)
                {
                    File.Move(partial, job.Target);
                    return codec.Name;
                }
                error = failure;
                log?.Invoke($"export with {codec.Name} failed: {failure}");
                if (started) break; // the encoder worked, so the source or the disk failed: another encoder would too
            }
            throw new InvalidOperationException(error);
        }
        finally
        {
            try { File.Delete(partial); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>One attempt. <paramref name="failure"/> is null on success; returns whether encoding got going at all.</summary>
    static bool Encode(ExportJob job, ExportCodec codec, string output, IProgress<double>? progress, out string? failure, CancellationToken ct)
    {
        var ctx = mpv_create();
        if (ctx == 0) { failure = "mpv_create failed."; return false; }

        var from = job.Start ?? 0;
        var length = (job.End ?? job.Duration) - from;
        double encoded = 0, reported = 0;
        bool finished = false, quitting = false;
        string? error = null; // the first one until encoding is under way (later ones are follow-ups), then the latest
        try
        {
            foreach (var (name, value) in Options(job, codec, output))
            {
                var err = mpv_set_option_string(ctx, name, value);
                if (err < 0) { failure = $"{name}={value}: {ErrorString(err)}"; return false; }
            }
            mpv_request_log_messages(ctx, "error");
            var init = mpv_initialize(ctx);
            if (init < 0) { failure = $"mpv_initialize: {ErrorString(init)}"; return false; }
            mpv_observe_property(ctx, 0, "time-pos", PropertyKind.Double);
            Command(ctx, "loadfile", job.Source);

            // idle=no: mpv shuts down by itself after the file, whether it was encoded or failed.
            for (var running = true; running;)
            {
                if (ct.IsCancellationRequested && !quitting)
                {
                    quitting = true;
                    Command(ctx, "quit");
                }
                var ev = Marshal.PtrToStructure<MpvEvent>(mpv_wait_event(ctx, 0.2));
                switch (ev.EventId)
                {
                    case EventShutdown:
                        running = false;
                        break;
                    case EventLogMessage:
                        var m = Marshal.PtrToStructure<MpvEventLogMessage>(ev.Data);
                        if (error is null || encoded > 1) error = Marshal.PtrToStringUTF8(m.Text)?.Trim();
                        break;
                    case EventEndFile:
                        var end = Marshal.PtrToStructure<MpvEventEndFile>(ev.Data);
                        finished = end.Reason == EndFileReasonEof;
                        if (end.Reason == EndFileReasonError) error ??= ErrorString(end.Error);
                        break;
                    case EventPropertyChange:
                        var p = Marshal.PtrToStructure<MpvEventProperty>(ev.Data);
                        if (p.Data == 0 || p.Format != PropertyKind.Double) break;
                        encoded = Math.Max(encoded, Marshal.PtrToStructure<double>(p.Data) - from);
                        var fraction = length > 0 ? Math.Clamp(encoded / length, 0, 1) : 0;
                        if (fraction - reported < 0.002) break;
                        reported = fraction;
                        progress?.Report(fraction);
                        break;
                }
            }
        }
        finally
        {
            mpv_terminate_destroy(ctx); // flushes the encoder and writes the index
        }
        failure = finished && IsComplete(output) ? null : error ?? "The exported file is incomplete.";
        return encoded > 1;
    }

    static IEnumerable<(string Name, string Value)> Options(ExportJob job, ExportCodec codec, string output)
    {
        yield return ("config", "no");
        yield return ("load-scripts", "no");
        yield return ("ytdl", "no");
        yield return ("idle", "no");
        yield return ("autocreate-playlist", "no");
        yield return ("resume-playback", "no");
        yield return ("audio-file-auto", "no");
        yield return ("sub-auto", "no");
        yield return ("sid", "no"); // a selected subtitle would be burned into the picture
        yield return ("aid", job.AudioId?.ToString(CultureInfo.InvariantCulture) ?? "auto");
        yield return ("hwdec", job.HwDecode ? "auto-copy-safe" : "no"); // the encoder takes frames from system memory
        yield return ("deinterlace", job.Deinterlace ? "auto" : "no");
        // "crop" without arguments trims an odd width or height, which 4:2:0 encoders reject.
        yield return ("vf", $"lavfi=[crop],format={codec.PixelFormat}");
        if (job.Start is { } start) yield return ("start", start.ToString("0.###", CultureInfo.InvariantCulture));
        if (job.End is { } end) yield return ("end", end.ToString("0.###", CultureInfo.InvariantCulture));
        yield return ("o", output);
        yield return ("of", "mp4");
        yield return ("ofopts", "movflags=+faststart");
        yield return ("ovc", codec.Name);
        yield return ("ovcopts", codec.Options);
        yield return ("oac", "aac");
        yield return ("oacopts", job.AudioChannels switch { <= 1 => "b=128k", 2 => "b=256k", _ => "b=448k" });
    }

    /// <summary>True when the MP4 has its index ("moov") in front of the media data. It is written last, so a disk that
    /// filled up on the way leaves a file without it.</summary>
    public static bool IsComplete(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            var header = new byte[8];
            while (file.ReadAtLeast(header, 8, throwOnEndOfStream: false) == 8)
            {
                var type = header.AsSpan(4);
                if (type.SequenceEqual("moov"u8)) return true;
                var size = BinaryPrimitives.ReadUInt32BigEndian(header);
                if (size < 8 || !(type.SequenceEqual("ftyp"u8) || type.SequenceEqual("free"u8))) return false;
                file.Seek(size - 8, SeekOrigin.Current);
            }
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
