using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Player.Core;
using Player.Enhancement;

namespace Player.App;

/// <summary>Saves the open video, or its A–B range, as MP4 in the background (<see cref="VideoExporter"/>).</summary>
public sealed partial class PlayerViewModel
{
    CancellationTokenSource? _export;
    Task _exportWorker = Task.CompletedTask;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanExportVideo), nameof(ExportButtonText), nameof(ExportMenuText))]
    public partial bool IsExporting { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ExportMenuText))] public partial double ExportProgress { get; set; }
    /// <summary>Progress while exporting, then the result; shown on the export page.</summary>
    [ObservableProperty] public partial string? ExportStatus { get; set; }

    /// <summary>Also true while exporting: the same button cancels.</summary>
    public bool CanExportVideo => IsExporting || (!IsIdle && HasVideo);
    public string ExportButtonText => Loc.T(IsExporting ? "export.cancel" : "export.start");
    public string ExportMenuText => IsExporting ? Loc.F("export.menuCancel", ExportPercent) : Loc.T("export.menuStart");
    string ExportPercent => (ExportProgress * 100).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>Starts an export, or cancels the running one.</summary>
    /// <param name="options">Unsaved settings when started from the settings window.</param>
    public async Task ToggleExportAsync(AppSettings? options = null)
    {
        if (_export is { } running) { running.Cancel(); return; }
        if (!CanExportVideo) return;
        if (!File.Exists(_path)) { ShowOsd(Loc.T("export.localOnly")); return; } // network streams

        var job = CreateExportJob(options ?? _settings, DateTime.Now);
        using var cancel = _export = new CancellationTokenSource();
        ExportProgress = 0;
        IsExporting = true;
        ExportStatus = Loc.F("export.progress", ExportPercent);
        ShowOsd(Loc.T("export.started"), OsdIcon.Camera);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(job.Target)!);
            var progress = new Progress<double>(p =>
            {
                if (!IsExporting) return; // reports are posted, so the last ones may arrive after the end
                ExportProgress = p;
                ExportStatus = Loc.F("export.progress", ExportPercent);
            });
            var worker = VideoExporter.RunAsync(job, progress, AppLog.Warn, cancel.Token);
            _exportWorker = worker;
            var codec = await worker;
            AppLog.Info($"exported with {codec}: {job.Target}");
            ExportStatus = Loc.F("export.done", Path.GetFileName(job.Target));
            ShowOsd(ExportStatus, OsdIcon.Check);
        }
        catch (OperationCanceledException)
        {
            ExportStatus = Loc.T("export.canceled");
            ShowOsd(ExportStatus);
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            AppLog.Warn($"export failed: {e.Message}");
            ErrorText = ExportStatus = Loc.F("export.failed", e.Message);
        }
        finally
        {
            _export = null;
            IsExporting = false;
        }
    }

    public ExportJob CreateExportJob(AppSettings s, DateTime now)
    {
        var name = Path.GetFileNameWithoutExtension(_path ?? "");
        if (name.Length > 120) name = name[..120];
        var (a, b) = (AbLoopASeconds, AbLoopBSeconds);
        var range = a is not null && b is not null && a != b;
        // The chosen encoder may belong to another vendor's card (the default is NVENC), so this card's own one is next.
        string? own = Gpu?.VendorId switch { GpuInfo.Nvidia => "nvenc", GpuInfo.Amd => "amf", GpuInfo.Intel => "qsv", _ => null };
        return new ExportJob(_path ?? "", Path.Combine(s.ExportDirectory, $"{name.TrimEnd('.', ' ')}-{now:yyyyMMdd-HHmmss}.mp4"),
            !s.ExportHwEncode || s.ExportEncoder == "cpu" ? [] : own is null ? [s.ExportEncoder] : [s.ExportEncoder, own])
        {
            HwDecode = s.ExportHwDecode,
            Deinterlace = s.ExportDeinterlace != "disabled",
            Gamma = Raw("video-params/gamma"),
            Width = _width,
            Height = _height,
            Duration = Duration,
            Start = range ? Math.Min(a!.Value, b!.Value) : null,
            End = range ? Math.Max(a!.Value, b!.Value) : null,
            // Tracks from separate files do not exist for the exporter, which opens only the video.
            AudioId = Tracks.FirstOrDefault(t => t is { Type: "audio", Selected: true, External: false })?.Id,
            AudioChannels = _channelCount > 0 ? _channelCount : 2,
        };
    }

    /// <summary>Stops a running export and gives it a moment to delete its unfinished file.</summary>
    void StopExport()
    {
        _export?.Cancel();
        try { _exportWorker.Wait(TimeSpan.FromSeconds(3)); }
        catch (AggregateException) { } // cancelled or failed: reported by ToggleExportAsync
    }
}
