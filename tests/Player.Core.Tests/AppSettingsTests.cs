using Player.App;

namespace Player.Core.Tests;

public class AppSettingsTests
{
    [Fact]
    public void CopyFrom_DoesNotShareShortcutsWithDraft()
    {
        var live = new AppSettings();
        var draft = live.Clone();
        draft.Shortcuts["open"] = "Ctrl+O";

        live.CopyFrom(draft);
        draft.Shortcuts["open"] = "Ctrl+P";

        Assert.Equal("Ctrl+O", live.Shortcuts["open"]);
    }

    [Fact]
    public void CopyFrom_KeepsHistoryVolumeAndSchemaVersion()
    {
        var live = new AppSettings { Volume = 40, SchemaVersion = AppSettings.CurrentSchemaVersion };
        live.Recent.Add(new RecentItem { Path = "a.mkv" });
        var draft = new AppSettings { Volume = 90, SchemaVersion = 0, SeekStepSeconds = 30 };

        live.CopyFrom(draft);

        Assert.Equal(30, live.SeekStepSeconds);
        Assert.Equal(40, live.Volume);
        Assert.Single(live.Recent);
        Assert.Equal(AppSettings.CurrentSchemaVersion, live.SchemaVersion);
    }

    [Fact]
    public void UnversionedFile_IsMigratedToCurrentSchema()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("""{"SeekStepSeconds":5}""")!;
        Assert.Equal(0, old.SchemaVersion);
        Assert.Equal(AppSettings.CurrentSchemaVersion, AppSettings.Migrate(old).SchemaVersion);
        Assert.Equal(5, old.SeekStepSeconds);
    }

    [Fact]
    public void ResolveConfigDir_UsesPortableFolderWhenPresent()
    {
        using var dir = new TempDir();
        var appDir = Path.Combine(dir.Root, "app");
        var portable = Path.Combine(appDir, "portable");
        var legacy = Path.Combine(dir.Root, "legacy");
        Directory.CreateDirectory(portable);
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "settings.json"), """{"SeekStepSeconds":15}""");

        var resolved = AppSettings.ResolveConfigDir(appDir, legacy, allowMigration: true);

        Assert.Equal(portable, resolved);
        // Portable installs stay isolated and must not move or delete legacy %AppData%.
        Assert.True(File.Exists(Path.Combine(legacy, "settings.json")));
    }

    [Fact]
    public void ResolveConfigDir_UsesSiblingDataDirForVelopackInstallAndMigratesLegacy()
    {
        using var dir = new TempDir();
        var installRoot = Path.Combine(dir.Root, "NuvoraPlayer");
        var current = Path.Combine(installRoot, "current");
        var legacy = Path.Combine(dir.Root, "AppData", "Nuvora Player");
        Directory.CreateDirectory(current);
        File.WriteAllText(Path.Combine(installRoot, "Update.exe"), "stub");
        Directory.CreateDirectory(Path.Combine(legacy, "watch_later"));
        Directory.CreateDirectory(Path.Combine(legacy, "thumbs"));
        File.WriteAllText(Path.Combine(legacy, "settings.json"), """{"SeekStepSeconds":25}""");
        File.WriteAllText(Path.Combine(legacy, "watch_later", "entry"), "start=42");
        File.WriteAllText(Path.Combine(legacy, "thumbs", "abc.jpg"), "img");

        var resolved = AppSettings.ResolveConfigDir(current, legacy, allowMigration: true);
        var expected = Path.Combine(installRoot, "data");

        Assert.Equal(expected, resolved);
        Assert.True(File.Exists(Path.Combine(expected, "settings.json")));
        Assert.Equal("start=42", File.ReadAllText(Path.Combine(expected, "watch_later", "entry")));
        Assert.True(File.Exists(Path.Combine(expected, "thumbs", "abc.jpg")));
        Assert.False(Directory.Exists(legacy));
    }

    [Fact]
    public void ResolveConfigDir_DoesNotOverwriteExistingVelopackDataDuringMigration()
    {
        using var dir = new TempDir();
        var installRoot = Path.Combine(dir.Root, "NuvoraPlayer");
        var current = Path.Combine(installRoot, "current");
        var data = Path.Combine(installRoot, "data");
        var legacy = Path.Combine(dir.Root, "AppData", "Nuvora Player");
        Directory.CreateDirectory(current);
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(installRoot, "Update.exe"), "stub");
        File.WriteAllText(Path.Combine(data, "settings.json"), """{"SeekStepSeconds":30}""");
        File.WriteAllText(Path.Combine(legacy, "settings.json"), """{"SeekStepSeconds":5}""");

        var resolved = AppSettings.ResolveConfigDir(current, legacy, allowMigration: true);

        Assert.Equal(data, resolved);
        Assert.Contains("30", File.ReadAllText(Path.Combine(data, "settings.json")));
        Assert.True(File.Exists(Path.Combine(legacy, "settings.json")));
    }

    [Fact]
    public void ResolveConfigDir_UsesLocalDataDirForStandaloneInstall()
    {
        using var dir = new TempDir();
        var appDir = Path.Combine(dir.Root, "NuvoraPlayer");
        var legacy = Path.Combine(dir.Root, "AppData", "Nuvora Player");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "settings.json"), """{"SeekStepSeconds":12}""");

        var resolved = AppSettings.ResolveConfigDir(appDir, legacy, allowMigration: true);

        Assert.Equal(Path.Combine(appDir, "data"), resolved);
        Assert.True(Directory.Exists(resolved));
        // Standalone runs do not touch host %AppData%.
        Assert.True(File.Exists(Path.Combine(legacy, "settings.json")));
    }

    [Fact]
    public void ResolveConfigDir_FallsBackToLegacyWhenLocalDataCannotBeCreated()
    {
        using var dir = new TempDir();
        var appDir = Path.Combine(dir.Root, "ReadOnlyApp");
        var legacy = Path.Combine(dir.Root, "AppData", "Nuvora Player");
        Directory.CreateDirectory(appDir);
        // A regular file named "data" blocks creating the local data directory on all platforms.
        File.WriteAllText(Path.Combine(appDir, "data"), "blocker");

        var resolved = AppSettings.ResolveConfigDir(appDir, legacy, allowMigration: true);

        Assert.Equal(legacy, resolved);
        Assert.True(Directory.Exists(legacy));
    }

    [Fact]
    public void ResolveThumbPath_ResolvesFilenameAndMigratedAbsolutePath()
    {
        using var dir = new TempDir();
        var thumbs = Path.Combine(dir.Root, "thumbs");
        Directory.CreateDirectory(thumbs);
        var thumbFile = Path.Combine(thumbs, "A1B2C3D4.jpg");
        File.WriteAllBytes(thumbFile, [1, 2, 3]);

        Assert.Equal(thumbFile, RecentItem.ResolveThumbPath("A1B2C3D4.jpg", dir.Root));
        Assert.Equal(thumbFile, RecentItem.ResolveThumbPath(@"C:\Users\Old\AppData\Roaming\Nuvora Player\thumbs\A1B2C3D4.jpg", dir.Root));
        Assert.Equal(thumbFile, RecentItem.ResolveThumbPath(thumbFile, dir.Root));
        Assert.Null(RecentItem.ResolveThumbPath("missing.jpg", dir.Root));
    }

    [Fact]
    public void PruneThumbs_DeletesOnlyFramesOutsideTheHistory()
    {
        using var dir = new TempDir();
        var thumbs = Path.Combine(dir.Root, "thumbs");
        Directory.CreateDirectory(thumbs);
        foreach (var name in new[] { "KEEP.jpg", "MIGRATED.jpg", "OLD.jpg", "seek-preview-1.jpg", "note.txt" })
            File.WriteAllText(Path.Combine(thumbs, name), "x");
        var settings = new AppSettings();
        settings.Recent.Add(new RecentItem { Path = "a.mkv", Thumb = "KEEP.jpg" });
        settings.Recent.Add(new RecentItem { Path = "b.mkv", Thumb = @"C:\Old\thumbs\MIGRATED.jpg" });

        settings.PruneThumbs(dir.Root);

        Assert.Equal(["KEEP.jpg", "MIGRATED.jpg", "note.txt", "seek-preview-1.jpg"],
            Directory.GetFiles(thumbs).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    sealed class TempDir : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), $"nuvora-test-{Guid.NewGuid():N}");
        public TempDir() => Directory.CreateDirectory(Root);
        public void Dispose() { try { Directory.Delete(Root, recursive: true); } catch { } }
    }
}
