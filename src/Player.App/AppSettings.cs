using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Media.Imaging;
using Player.Enhancement;

namespace Player.App;

public sealed class AppSettings
{
    /// <summary>Bump when a field is renamed or changes meaning, and add the step to <see cref="Migrate"/>.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Version of the file this instance was read from; 0 = written before versioning existed.
    /// <see cref="Save"/> always writes <see cref="CurrentSchemaVersion"/>.</summary>
    public int SchemaVersion { get; set; }

    // Genel
    public string Language { get; set; } = "auto"; // "auto" (Windows display language) | "tr" | "en"
    public string Accent { get; set; } = "#6D5AE6";
    public bool DynamicAccent { get; set; }
    public bool AlwaysOnTop { get; set; }
    public bool CheckUpdates { get; set; } = true;
    public bool SmartSeek { get; set; } = true;
    public bool HideTopBar { get; set; }
    public string WheelAction { get; set; } = "volume"; // "volume" | "seek" | "speed"
    // Oynatma
    public bool Resume { get; set; } = true;
    public bool AutoNext { get; set; } = true;
    public bool StartFullscreen { get; set; }
    public bool PlayInFullscreen { get; set; }
    public bool FitWindowToVideo { get; set; } = true;
    public string LoopMode { get; set; } = "off"; // "off" | "file" | "playlist"
    public int SeekStepSeconds { get; set; } = 10;
    public string ScreenshotDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) is { Length: > 0 } p
            ? p
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures"), "Nuvora Player");
    // Video & FPS
    public bool HardwareDecoding { get; set; } = true;
    public string HwdecMode { get; set; } = "auto-safe"; // "auto-safe" | "d3d11va" | "nvdec" | "dxva2" | "auto-copy"
    public string VideoOutput { get; set; } = "gpu-next";
    public bool Deinterlace { get; set; } = true;
    public string DeinterlaceMode { get; set; } = "auto"; // "auto" | "yes" | "no"
    public bool AutoInterlaceDetection { get; set; } = true;
    public bool Motion2Uhd4K { get; set; } = true;
    public bool SmoothMotionByDefault { get; set; }
    public int TargetFps { get; set; } // 0 = Kaynak, -1 = Ekran Hz, 60 / 90 / 120 = Hedef FPS
    public string MotionScaler { get; set; } = "oversample"; // "oversample" | "mitchell" | "sphinx" | "catmull_rom"
    public string ToneMapping { get; set; } = "auto"; // "auto" | "bt.2446a" | "spline" | "hable" | "mobius"
    public string DefaultPreset { get; set; } = "balanced";
    public bool ShaderUpscaling { get; set; } = true; // GPU shader layer (FSRCNNX / ArtCNN / Anime4K) on top of the presets
    public bool AutoFallback { get; set; } = true; // step down the shader chain when frames drop
    public bool DriverUpscaling { get; set; } = true; // layer 1: RTX / Intel VSR before the shader layer
    public bool RtxVideoHdr { get; set; } // set from the "Görüntü" panel
    public List<UserPreset> UserPresets { get; set; } = []; // saved from the "Görüntü" panel
    public string ScreenshotFormat { get; set; } = "png";
    public string ScreenFormat { get; set; } = "16:9"; // "auto" | "16:9" | "16:10" | "21:9" | "4:3"
    public string DisplayFormat43 { get; set; } = "normal"; // "normal" | "stretch" | "zoom"
    public string DisplayFormat169 { get; set; } = "normal"; // "normal" | "stretch" | "zoom"
    public string DisplayFormatCinematic { get; set; } = "normal"; // "normal" | "zoom" | "half-zoom"
    // Ses
    public string AudioOutputMode { get; set; } = "stereo"; // "stereo" | "stereo-surround" | "5.1" | "7.1" | "spdif" | "hdmi"
    public string AudioLanguages { get; set; } = "tur,eng,jpn";
    public string AudioDevice { get; set; } = "auto";
    public string SpdifDevice { get; set; } = "auto";
    public string HdmiDevice { get; set; } = "auto";
    public bool AudioExclusive { get; set; }
    public int LipsyncMs { get; set; } // -500 .. +500 ms
    public bool NormalizeByDefault { get; set; }
    public bool BoostByDefault { get; set; }
    public int VolumeStep { get; set; } = 5;
    public double Volume { get; set; } = 100;
    // Altyazı
    public string SubtitleLanguages { get; set; } = "tur,eng";
    public double SubtitleScale { get; set; } = 1;
    public int SubtitlePosition { get; set; } = 100; // 50..105 (mpv sub-pos)
    public bool AutoLoadSubtitles { get; set; } = true;
    public string SubtitleColor { get; set; } = "#FFFFFFFF";
    public bool SubtitleBackground { get; set; }
    public bool OverrideAssStyles { get; set; }
    public string OpenSubtitlesApiKey { get; set; } = ""; // empty = the old key-less search service
    // Dışa Aktar (Export)
    public bool ExportHwDecode { get; set; } = true;
    public bool ExportHwEncode { get; set; } = true;
    public string ExportEncoder { get; set; } = "nvenc"; // "nvenc" | "amf" | "qsv" | "cpu"; if missing, this card's own encoder and then the CPU
    public string ExportDeinterlace { get; set; } = "auto"; // "auto" | "disabled"
    public string ExportDirectory { get; set; } =
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) is { Length: > 0 } v
            ? v
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos");
    // Kısayollar: action id → key binding ("Space", "Ctrl+O", "."); missing ids use Shortcuts.Defaults.
    public Dictionary<string, string> Shortcuts { get; set; } = [];

    public List<RecentItem> Recent { get; set; } = [];

    /// <summary>Working data folder inside the app's own directory: <c>&lt;exe&gt;\portable</c> if present,
    /// <c>&lt;install-root&gt;\data</c> for Velopack installs (sibling of <c>current\</c> so updates preserve it),
    /// otherwise <c>&lt;exe&gt;\data</c>. Falls back to <c>%AppData%\Nuvora Player</c> only if the app directory is
    /// not writable.</summary>
    public static string ConfigDir { get; } = ResolveConfigDir();

    const string SettingsFileName = "settings.json";
    static string FilePath => Path.Combine(ConfigDir, SettingsFileName);
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    static string BackupPath => FilePath + ".bak";

    public static AppSettings Load()
    {
        // A corrupt main file (crash mid-write before Save became atomic, disk error) falls back to the
        // backup Save keeps, so the user does not silently lose shortcuts and history.
        foreach (var path in new[] { FilePath, BackupPath })
        {
            try
            {
                if (File.Exists(path)) return Migrate(JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new());
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                AppLog.Warn($"settings unreadable, trying next copy: {path}: {e.Message}");
            }
        }
        return new();
    }

    /// <summary>Writes to a temp file, then swaps it in with <see cref="File.Replace(string, string, string?)"/>,
    /// which keeps the previous file as settings.json.bak. A crash mid-write leaves the old file intact.</summary>
    public void Save()
    {
        SchemaVersion = CurrentSchemaVersion;
        var tmp = FilePath + ".tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                JsonSerializer.Serialize(fs, this, Json);
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, BackupPath, ignoreMetadataErrors: true);
            else File.Move(tmp, FilePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Settings are not worth crashing playback for; the next Save retries.
            AppLog.Warn($"settings not saved: {e.Message}");
        }
    }

    public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, Json))!;

    /// <summary>Takes every user-editable value from <paramref name="draft"/>; history, volume and what the
    /// player panel saves while the draft is open stay as they are.</summary>
    public void CopyFrom(AppSettings draft)
    {
        foreach (var p in typeof(AppSettings).GetProperties())
            if (p.CanWrite && p.Name is not (nameof(Recent) or nameof(Volume) or nameof(SchemaVersion) or nameof(RtxVideoHdr) or nameof(UserPresets)))
                p.SetValue(this, p.GetValue(draft));
        // Collections are copied, not shared: later edits to the draft must not leak into live settings.
        Shortcuts = new Dictionary<string, string>(draft.Shortcuts);
    }

    /// <summary>Upgrades a file written by an older version. Version 1 introduced the field itself, so
    /// there is nothing to convert yet; future steps go here as <c>if (s.SchemaVersion &lt; 2) { ... }</c>.</summary>
    public static AppSettings Migrate(AppSettings s)
    {
        if (s.SchemaVersion > CurrentSchemaVersion)
            AppLog.Warn($"settings written by a newer version (schema {s.SchemaVersion}); unknown fields are ignored");
        s.SchemaVersion = CurrentSchemaVersion;
        return s;
    }

    public void Remember(RecentItem item)
    {
        Recent.RemoveAll(r => string.Equals(r.Path, item.Path, StringComparison.OrdinalIgnoreCase));
        Recent.Insert(0, item);
        if (Recent.Count > 12) Recent.RemoveRange(12, Recent.Count - 12);
    }

    public void ClearRecent()
    {
        Recent.Clear();
        Save();
        PruneThumbs();
    }

    /// <summary>Deletes saved frames that no history entry uses any more: the list keeps 12 files, and clearing the
    /// history must not leave pictures of what was watched on disk.</summary>
    public void PruneThumbs(string? configDir = null)
    {
        var dir = Path.Combine(configDir ?? ConfigDir, "thumbs");
        if (!Directory.Exists(dir)) return;
        var used = Recent.Select(r => Path.GetFileName(r.Thumb.Replace('\\', Path.DirectorySeparatorChar))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*.jpg"))
            {
                var name = Path.GetFileName(file);
                if (used.Contains(name) || name.StartsWith("seek-preview-", StringComparison.OrdinalIgnoreCase)) continue; // the latter belongs to MpvThumbnailer
                File.Delete(file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn($"old thumbnails not removed: {e.Message}"); // the next start tries again
        }
    }

    static string ResolveConfigDir()
    {
        var legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nuvora Player");
        var isApp = string.Equals(
            System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name,
            "NuvoraPlayer",
            StringComparison.OrdinalIgnoreCase);
        return ResolveConfigDir(AppContext.BaseDirectory, legacy, allowMigration: isApp);
    }

    /// <summary>Resolves the working data directory for <paramref name="baseDir"/>, falling back to
    /// <paramref name="legacyDir"/> only if the app directory is not writable. Exposed for unit tests.</summary>
    public static string ResolveConfigDir(string baseDir, string legacyDir, bool allowMigration = false)
    {
        var trimmedBase = Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDir));
        var portable = Path.Combine(trimmedBase, "portable");
        if (Directory.Exists(portable)) return portable;

        // Velopack installs binaries in <root>\current\ and replaces current\ on every update; keeping data\ as a
        // sibling of current\ (beside Update.exe) stays inside the install folder and survives updates.
        var parent = Directory.GetParent(trimmedBase)?.FullName;
        var isVelopack = parent is not null && File.Exists(Path.Combine(parent, "Update.exe"));
        var preferred = isVelopack ? Path.Combine(parent!, "data") : Path.Combine(trimmedBase, "data");

        if (TryEnsureWritable(preferred))
        {
            if (allowMigration && isVelopack) MigrateLegacyConfigDir(legacyDir, preferred);
            return preferred;
        }

        Directory.CreateDirectory(legacyDir);
        return legacyDir;
    }

    static bool TryEnsureWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".write-test-{Environment.ProcessId}-{Guid.NewGuid():N}");
            using (File.Create(probe)) { }
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>One-time move from pre-self-contained %AppData%\Nuvora Player into the install folder's data\.</summary>
    static void MigrateLegacyConfigDir(string legacyDir, string targetDir)
    {
        if (string.IsNullOrWhiteSpace(legacyDir) || !Directory.Exists(legacyDir)) return;
        var pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var fullLegacy = Path.TrimEndingDirectorySeparator(Path.GetFullPath(legacyDir));
        var fullTarget = Path.TrimEndingDirectorySeparator(Path.GetFullPath(targetDir));
        if (string.Equals(fullLegacy, fullTarget, pathComparison)) return;

        // Already initialized or migrated: never overwrite existing data.
        var targetSettings = Path.Combine(fullTarget, SettingsFileName);
        if (File.Exists(targetSettings) || File.Exists(targetSettings + ".bak"))
            return;

        try
        {
            if (!Directory.EnumerateFileSystemEntries(fullLegacy).Any()) return;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var hadLegacySettings = File.Exists(Path.Combine(fullLegacy, SettingsFileName));
        var allCopied = CopyDirectoryContents(fullLegacy, fullTarget);
        if (allCopied && (!hadLegacySettings || File.Exists(targetSettings)))
        {
            try { Directory.Delete(fullLegacy, recursive: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    static bool CopyDirectoryContents(string sourceDir, string destDir)
    {
        var allCopied = true;
        try
        {
            Directory.CreateDirectory(destDir);
            foreach (var file in Directory.EnumerateFiles(sourceDir))
            {
                var dest = Path.Combine(destDir, Path.GetFileName(file));
                if (File.Exists(dest)) continue;
                try { File.Copy(file, dest, overwrite: false); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { allCopied = false; }
            }
            foreach (var sub in Directory.EnumerateDirectories(sourceDir))
            {
                var destSub = Path.Combine(destDir, Path.GetFileName(sub));
                if (!CopyDirectoryContents(sub, destSub)) allCopied = false;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            allCopied = false;
        }
        return allCopied;
    }
}

/// <summary>A "Son oynatılanlar" entry, saved when leaving a file.</summary>
public sealed class RecentItem
{
    public string Path { get; set; } = "";
    public string Title { get; set; } = "";
    public string Chapter { get; set; } = "";
    public string Info { get; set; } = "";
    public string Thumb { get; set; } = "";
    public double Position { get; set; }
    public double Duration { get; set; }

    [JsonIgnore] public double Progress => Duration > 0 ? Math.Clamp(Position / Duration, 0, 1) : 0;

    [JsonIgnore]
    public string Remaining
    {
        get
        {
            var left = TimeSpan.FromSeconds(Math.Max(0, Duration - Position));
            return left.TotalHours >= 1 ? Loc.F("recent.leftHours", (int)left.TotalHours, left.Minutes) : Loc.F("recent.leftMinutes", Math.Max(1, left.Minutes));
        }
    }

    [JsonIgnore] public string Subtitle => Info.Length > 0 ? $"{Remaining} · {Info}" : Remaining;
    [JsonIgnore] public string HeroSubtitle => Chapter.Length > 0 ? $"{Chapter} — {Remaining}" : Remaining;

    Bitmap? _thumbnail;
    [JsonIgnore] public Bitmap? Thumbnail => _thumbnail ??= LoadThumbnail();
    [JsonIgnore] public bool HasThumbnail => Thumbnail is not null;

    /// <summary>Resolves a stored thumbnail path: direct path if present, otherwise looks up the filename inside
    /// <c>ConfigDir/thumbs</c> so thumbnails survive folder moves and legacy %AppData% migration.</summary>
    public static string? ResolveThumbPath(string? thumb, string? configDir = null)
    {
        if (string.IsNullOrWhiteSpace(thumb)) return null;
        if (File.Exists(thumb)) return thumb;
        var fileName = System.IO.Path.GetFileName(thumb.Replace('\\', System.IO.Path.DirectorySeparatorChar));
        if (string.IsNullOrEmpty(fileName)) return null;
        var local = System.IO.Path.Combine(configDir ?? AppSettings.ConfigDir, "thumbs", fileName);
        return File.Exists(local) ? local : null;
    }

    Bitmap? LoadThumbnail()
    {
        var path = ResolveThumbPath(Thumb);
        if (path is null) return null;
        try
        {
            var bytes = File.ReadAllBytes(path);
            try
            {
                using var ms = new MemoryStream(bytes);
                return WriteableBitmap.Decode(ms);
            }
            catch
            {
                using var ms = new MemoryStream(bytes);
                return new Bitmap(ms);
            }
        }
        catch { return null; }
    }
}
