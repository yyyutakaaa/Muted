using System.IO;
using Muted.App.Services;
using Muted.Core.Settings;

namespace Muted.Audio.Windows.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "Muted.Tests." + Guid.NewGuid().ToString("N"));

    public SettingsStoreTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string PathOf(string name) => Path.Combine(_directory, name);

    [Fact]
    public async Task FirstStartHasNothingToReport()
    {
        var store = new JsonSettingsStore(_directory);

        var settings = await store.LoadAsync();

        Assert.Null(store.LoadNotice);
        Assert.Equal(new AppSettings().StartMuted, settings.StartMuted);
        Assert.False(File.Exists(PathOf("settings.damaged.json")));
    }

    [Fact]
    public async Task AFileThatLoadsIsKeptAsTheBackup()
    {
        var store = new JsonSettingsStore(_directory);
        await store.SaveAsync(new AppSettings { StartMuted = true });

        var settings = await store.LoadAsync();

        Assert.True(settings.StartMuted);
        Assert.Null(store.LoadNotice);
        Assert.True(File.Exists(PathOf("settings.backup.json")));
    }

    [Fact]
    public async Task ADamagedFileFallsBackToTheLastCopyThatWorked()
    {
        var store = new JsonSettingsStore(_directory);
        await store.SaveAsync(new AppSettings { StartMuted = true });
        await store.LoadAsync();
        await File.WriteAllTextAsync(PathOf("settings.json"), "{ \"StartMuted\": tr");

        var settings = await store.LoadAsync();

        Assert.True(settings.StartMuted);
        Assert.NotNull(store.LoadNotice);
        Assert.Equal("{ \"StartMuted\": tr", await File.ReadAllTextAsync(PathOf("settings.damaged.json")));
    }

    [Fact]
    public async Task ADamagedFileWithoutBackupStartsFromDefaultsAndKeepsTheFile()
    {
        await File.WriteAllTextAsync(PathOf("settings.json"), "not json at all");
        var store = new JsonSettingsStore(_directory);

        var settings = await store.LoadAsync();

        Assert.False(settings.StartMuted);
        Assert.NotNull(store.LoadNotice);
        Assert.Equal("not json at all", await File.ReadAllTextAsync(PathOf("settings.damaged.json")));
    }

    [Fact]
    public async Task ADamagedFileNeverReplacesAGoodBackup()
    {
        var store = new JsonSettingsStore(_directory);
        await store.SaveAsync(new AppSettings { StartMuted = true });
        await store.LoadAsync();
        var backup = await File.ReadAllTextAsync(PathOf("settings.backup.json"));
        await File.WriteAllTextAsync(PathOf("settings.json"), "][");

        await store.LoadAsync();

        Assert.Equal(backup, await File.ReadAllTextAsync(PathOf("settings.backup.json")));
    }
}
