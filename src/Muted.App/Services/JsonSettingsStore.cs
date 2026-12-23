using System.Text.Json;
using System.IO;
using Muted.Core.Settings;

namespace Muted.App.Services;

internal sealed class JsonSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly string _directory;
    private readonly string _path;
    private readonly string _backupPath;
    private readonly string _damagedPath;

    public JsonSettingsStore()
        : this(AppPaths.DataDirectory)
    {
    }

    internal JsonSettingsStore(string directory)
    {
        _directory = directory;
        _path = Path.Combine(_directory, "settings.json");
        _backupPath = Path.Combine(_directory, "settings.backup.json");
        _damagedPath = Path.Combine(_directory, "settings.damaged.json");
    }

    /// <summary>Where another file of the same user belongs, next to the settings.</summary>
    public string PathOf(string fileName)
    {
        Directory.CreateDirectory(_directory);
        return Path.Combine(_directory, fileName);
    }

    /// <summary>
    /// Set by <see cref="LoadAsync"/> when settings.json could not be read, so the app
    /// can say what happened instead of quietly starting from scratch.
    /// </summary>
    public string? LoadNotice { get; private set; }

    /// <summary>
    /// Reads settings.json. A file that loads is copied to settings.backup.json; a file
    /// that does not is kept as settings.damaged.json and the backup is used instead,
    /// so one bad write never costs the profiles, shortcuts and voice profile.
    /// </summary>
    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        LoadNotice = null;
        if (!File.Exists(_path))
        {
            // Nothing to read is a first start, unless an earlier copy is still around.
            return await TryReadAsync(_backupPath, cancellationToken) ?? new AppSettings();
        }

        var settings = await TryReadAsync(_path, cancellationToken);
        if (settings is not null)
        {
            TryCopy(_path, _backupPath);
            return settings;
        }

        TryCopy(_path, _damagedPath);
        var restored = await TryReadAsync(_backupPath, cancellationToken);
        if (restored is not null)
        {
            LoadNotice = "Your settings file was damaged. Muted went back to the last copy that worked.";
            return restored;
        }

        LoadNotice = "Your settings file was damaged, so Muted started with its defaults. " +
            "The damaged file is kept as settings.damaged.json.";
        return new AppSettings();
    }

    private static async Task<AppSettings?> TryReadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            await using var stream = File.OpenRead(path);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(
                stream,
                SerializerOptions,
                cancellationToken);
            return settings?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void TryCopy(string source, string destination)
    {
        try
        {
            File.Copy(source, destination, overwrite: true);
        }
        catch (IOException)
        {
            // A copy that fails must not stop Muted from starting.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            var temporaryPath = _path + ".tmp";
            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.Create,
                             FileAccess.Write,
                             FileShare.None,
                             16 * 1024,
                             FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    settings.Normalize(),
                    SerializerOptions,
                    cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, _path, overwrite: true);
        }
        finally
        {
            _writeGate.Release();
        }
    }
}
