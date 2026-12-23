using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using Muted.Core.Settings;

namespace Muted.App.Services;

internal sealed class UpdateService
{
    private const string LatestReleaseUrl =
        "https://api.github.com/repos/yyyutakaaa/Muted/releases/latest";
    private const string ReleaseListUrl =
        "https://api.github.com/repos/yyyutakaaa/Muted/releases?per_page=20";
    private static readonly string[] UninstallKeyNames =
    [
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{B3B7E6C1-6E6A-4C6B-9C1E-7B6E7E9A0F3D}}_is1",
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{B3B7E6C1-6E6A-4C6B-9C1E-7B6E7E9A0F3D}_is1"
    ];

    // Only a guard against a runaway download. The installer is about 180 MB; an installed
    // copy that finds a bigger one than this can never update itself again, so leave room.
    private const long MaximumInstallerSize = 500L * 1024 * 1024;

    private static readonly HttpClient HttpClient = CreateHttpClient();
    private readonly FileLog _log;

    public UpdateService(FileLog log)
    {
        _log = log;
    }

    public async Task<UpdateCheckResult> CheckAsync(
        UpdateChannel channel = UpdateChannel.Stable,
        CancellationToken cancellationToken = default)
    {
        var currentVersion = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0);
        var currentSuffix = Infrastructure.AppVersion.Suffix;
        if (!IsInstalledCopy())
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.NotInstalled,
                "Automatic updates are available for installed copies of Muted only.");
        }

        try
        {
            var release = channel == UpdateChannel.Beta
                ? await FetchNewestReleaseAsync(cancellationToken).ConfigureAwait(false)
                : await FetchLatestStableReleaseAsync(cancellationToken).ConfigureAwait(false);

            if (release is null)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Unavailable,
                    "No published Muted release is available yet.");
            }

            if (release.Draft ||
                (release.Prerelease && channel != UpdateChannel.Beta) ||
                !TryParseVersion(release.TagName, out var availableVersion))
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Unavailable,
                    "The latest release information is invalid.");
            }

            // Betas share their numbers with the release they lead up to, so the
            // suffix decides between them: beta1 < beta2 < the release itself.
            var availableSuffix = ReleaseSuffix(release.TagName);
            if (CompareReleases(availableVersion, availableSuffix, currentVersion, currentSuffix) <= 0)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.UpToDate,
                    $"Muted {ReleaseName(currentVersion, currentSuffix)} is up to date.");
            }

            var versionText = availableVersion.ToString(3);
            var releaseName = ReleaseName(availableVersion, availableSuffix);
            var installerName = $"Muted-Setup-{versionText}.exe";
            var installerAsset = FindInstallerAsset(release, installerName);
            var checksumAsset = installerAsset is null
                ? null
                : release.Assets?.FirstOrDefault(asset => asset.Name == installerAsset.Name + ".sha256");
            if (installerAsset is null || checksumAsset is null ||
                installerAsset.Size <= 0 || installerAsset.Size > MaximumInstallerSize ||
                checksumAsset.Size <= 0 || checksumAsset.Size > 4096)
            {
                _log.WriteMessage($"Release {release.TagName} has no valid installer and checksum assets.");
                return new UpdateCheckResult(
                    UpdateCheckStatus.Unavailable,
                    $"Muted {releaseName} is published, but its installer is unavailable.");
            }

            var update = new AvailableUpdate(
                currentVersion,
                availableVersion,
                installerAsset.Name,
                installerAsset.DownloadUrl,
                installerAsset.Size,
                checksumAsset.DownloadUrl,
                release.HtmlUrl,
                release.Prerelease)
            {
                CurrentName = ReleaseName(currentVersion, currentSuffix),
                AvailableName = releaseName
            };
            return new UpdateCheckResult(
                UpdateCheckStatus.UpdateAvailable,
                $"Muted {releaseName} is available.",
                update);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Check for updates");
            return new UpdateCheckResult(
                UpdateCheckStatus.Unavailable,
                "Muted could not check for updates. Check your internet connection and try again.");
        }
    }

    private async Task<GitHubRelease?> FetchLatestStableReleaseAsync(CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync(LatestReleaseUrl, cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        return await JsonSerializer.DeserializeAsync<GitHubRelease>(
                stream,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Highest version across the recent releases, prereleases included.</summary>
    private async Task<GitHubRelease?> FetchNewestReleaseAsync(CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync(ReleaseListUrl, cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        var releases = await JsonSerializer.DeserializeAsync<GitHubRelease[]>(
                stream,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var candidates = (releases ?? [])
            .Where(release => release is { Draft: false })
            .Select(release => (Release: release, Parsed: TryParseVersion(release.TagName, out var version), Version: version, Suffix: ReleaseSuffix(release.TagName)))
            .Where(candidate => candidate.Parsed)
            .ToList();
        candidates.Sort((first, second) => CompareReleases(second.Version, second.Suffix, first.Version, first.Suffix));
        return candidates.Count == 0 ? null : candidates[0].Release;
    }

    private static GitHubAsset? FindInstallerAsset(GitHubRelease release, string preferredName)
    {
        var assets = release.Assets;
        if (assets is null)
        {
            return null;
        }

        var exact = assets.FirstOrDefault(asset => asset.Name == preferredName);
        if (exact is not null)
        {
            return exact;
        }

        // A prerelease tag can carry a suffix the asset name does not. Only accept the
        // fallback when it is unambiguous; picking one of several installers blindly
        // would mean installing something nobody asked for.
        var candidates = assets
            .Where(asset =>
                asset.Name.StartsWith("Muted-Setup-", StringComparison.Ordinal) &&
                asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    public async Task<bool> DownloadAndStartAsync(
        AvailableUpdate update,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var expectedHash = await DownloadChecksumAsync(update.ChecksumUrl, cancellationToken)
                .ConfigureAwait(false);
            var updateDirectory = UpdateDirectory;
            Directory.CreateDirectory(updateDirectory);
            DeleteInstallers(fileName =>
                string.Equals(fileName, update.InstallerName, StringComparison.OrdinalIgnoreCase));
            var installerPath = Path.Combine(updateDirectory, update.InstallerName);
            var temporaryPath = installerPath + ".download";

            try
            {
                var actualHash = await DownloadInstallerAsync(
                        update.InstallerUrl,
                        temporaryPath,
                        update.InstallerSize,
                        progress,
                        cancellationToken)
                    .ConfigureAwait(false);
                if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
                {
                    throw new InvalidDataException(
                        "The downloaded update checksum does not match the release checksum.");
                }

                File.Move(temporaryPath, installerPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }

            var process = Process.Start(new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RESTARTMUTED=1",
                UseShellExecute = true,
                WorkingDirectory = updateDirectory
            });
            if (process is null)
            {
                throw new InvalidOperationException("Windows could not start the update installer.");
            }

            _log.WriteMessage(
                $"Started approved update from {update.CurrentVersion} to {update.AvailableVersion}.");
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Install update");
            return false;
        }
    }

    private static string UpdateDirectory => Path.Combine(AppPaths.DataDirectory, "Updates");

    /// <summary>
    /// Removes installers left behind by earlier updates. Only the installer of the
    /// version that is running now is kept. Runs at startup, so copies that updated
    /// before this cleanup existed lose their old installers too.
    /// </summary>
    public void CleanUpOldInstallers()
    {
        var currentVersion = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0);
        DeleteInstallers(fileName =>
            TryParseInstallerVersion(fileName, out var version) &&
            version.Major == currentVersion.Major &&
            version.Minor == currentVersion.Minor &&
            version.Build == currentVersion.Build);
    }

    private void DeleteInstallers(Func<string, bool> keep)
    {
        string[] files;
        try
        {
            if (!Directory.Exists(UpdateDirectory))
            {
                return;
            }

            files = Directory.GetFiles(UpdateDirectory, "Muted-Setup-*");
        }
        catch (Exception exception)
        {
            _log.Write(exception, "List old update installers");
            return;
        }

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);
            var isInstaller = fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            var isLeftoverDownload = fileName.EndsWith(".exe.download", StringComparison.OrdinalIgnoreCase);
            if ((!isInstaller && !isLeftoverDownload) || (isInstaller && keep(fileName)))
            {
                continue;
            }

            try
            {
                File.Delete(file);
                _log.WriteMessage($"Deleted old update file {fileName}.");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Still in use (for example a running installer); try again next start.
                _log.WriteMessage($"Could not delete old update file {fileName}: {exception.Message}");
            }
        }
    }

    internal static bool TryParseInstallerVersion(string fileName, out Version version)
    {
        const string prefix = "Muted-Setup-";
        version = new Version(0, 0);
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return TryParseVersion(fileName[prefix.Length..^".exe".Length], out version);
    }

    /// <summary>The prerelease part of a tag, such as "beta2" for v0.10.0-beta2; empty for a release.</summary>
    internal static string ReleaseSuffix(string? tagName)
    {
        var value = tagName?.Trim() ?? string.Empty;
        var metadata = value.IndexOf('+');
        if (metadata >= 0)
        {
            value = value[..metadata];
        }

        var dash = value.IndexOf('-');
        return dash > 0 ? value[(dash + 1)..] : string.Empty;
    }

    /// <summary>Such as "0.10.0 beta2", or "0.10.0" for a release.</summary>
    internal static string ReleaseName(Version version, string suffix) =>
        suffix.Length == 0 ? version.ToString(3)
        : IsBetaCode(suffix) ? $"{version.ToString(3)}-{suffix}"
        : $"{version.ToString(3)} {suffix}";

    /// <summary>
    /// A beta code: the beta number followed by the day as MMDD, so 51201 is beta 5 from
    /// 1 December. Only digits, and it replaces the older names like beta4.
    /// </summary>
    internal static bool IsBetaCode(string suffix) =>
        suffix.Length > 0 && suffix.All(char.IsAsciiDigit);

    /// <summary>
    /// Orders releases: by their numbers first; with the same numbers a release comes
    /// after all of its prereleases, and prereleases compare by name with their number
    /// read as a number, so beta2 &lt; beta10 &lt; rc1. Beta codes such as 51201 come after
    /// those names and compare as numbers, so beta4 &lt; 51201 &lt; 61215 &lt; 101203.
    /// </summary>
    internal static int CompareReleases(Version first, string firstSuffix, Version second, string secondSuffix)
    {
        // Only the three numbers count. The running build reports four (0.10.0.0) and a
        // tag parses to three (0.10.0), and Version ranks a missing fourth number below
        // 0, which made every beta of the same numbers look older than the one running.
        var byNumbers = ThreeNumbers(first).CompareTo(ThreeNumbers(second));
        if (byNumbers != 0)
        {
            return byNumbers;
        }

        if (firstSuffix.Length == 0 && secondSuffix.Length == 0)
        {
            return 0;
        }

        if (firstSuffix.Length == 0)
        {
            return 1;
        }

        if (secondSuffix.Length == 0)
        {
            return -1;
        }

        var firstIsCode = IsBetaCode(firstSuffix);
        var secondIsCode = IsBetaCode(secondSuffix);
        if (firstIsCode != secondIsCode)
        {
            return firstIsCode ? 1 : -1;
        }

        var (firstName, firstNumber) = SplitSuffix(firstSuffix);
        var (secondName, secondNumber) = SplitSuffix(secondSuffix);
        var byName = string.Compare(firstName, secondName, StringComparison.OrdinalIgnoreCase);
        return byName != 0 ? byName : firstNumber.CompareTo(secondNumber);
    }

    private static Version ThreeNumbers(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0));

    private static (string Name, long Number) SplitSuffix(string suffix)
    {
        var digits = suffix.Length;
        while (digits > 0 && char.IsAsciiDigit(suffix[digits - 1]))
        {
            digits--;
        }

        var number = digits < suffix.Length && long.TryParse(suffix[digits..], out var parsed) ? parsed : 0;
        return (suffix[..digits].TrimEnd('.', '-'), number);
    }

    internal static bool TryParseVersion(string? tagName, out Version version)
    {
        version = new Version(0, 0);
        var value = tagName?.Trim();
        if (value?.StartsWith('v') == true)
        {
            value = value[1..];
        }

        // Prerelease tags such as v0.3.0-beta1 carry the same three numeric parts.
        var suffixIndex = value?.IndexOf('-') ?? -1;
        if (suffixIndex > 0)
        {
            value = value![..suffixIndex];
        }

        var parts = value?.Split('.');
        if (parts?.Length != 3 || !parts.All(part =>
                int.TryParse(part, out var component) && component >= 0) ||
            !Version.TryParse(value, out var parsedVersion))
        {
            return false;
        }

        version = parsedVersion;
        return true;
    }

    private static bool IsInstalledCopy()
    {
        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                foreach (var uninstallKeyName in UninstallKeyNames)
                {
                    using var uninstallKey = baseKey.OpenSubKey(uninstallKeyName);
                    if (uninstallKey?.GetValue("InstallLocation") is not string installLocation ||
                        string.IsNullOrWhiteSpace(installLocation))
                    {
                        continue;
                    }

                    var installedExecutable = Path.GetFullPath(Path.Combine(installLocation, "Muted.exe"));
                    if (string.Equals(
                            installedExecutable,
                            Path.GetFullPath(executablePath),
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static async Task<byte[]> DownloadChecksumAsync(
        string url,
        CancellationToken cancellationToken)
    {
        var checksum = (await HttpClient.GetStringAsync(url, cancellationToken).ConfigureAwait(false)).Trim();
        var firstField = checksum.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (firstField is null || firstField.Length != 64)
        {
            throw new InvalidDataException("The release checksum has an invalid format.");
        }

        return Convert.FromHexString(firstField);
    }

    private static async Task<byte[]> DownloadInstallerAsync(
        string url,
        string path,
        long expectedSize,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync(
                url,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > MaximumInstallerSize)
        {
            throw new InvalidDataException("The update installer is unexpectedly large.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var destination = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long totalBytes = 0;
        int bytesRead;
        while ((bytesRead = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            totalBytes += bytesRead;
            if (totalBytes > MaximumInstallerSize)
            {
                throw new InvalidDataException("The update installer exceeded the size limit.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken)
                .ConfigureAwait(false);
            hash.AppendData(buffer, 0, bytesRead);
            progress?.Report(Math.Min(1d, (double)totalBytes / expectedSize));
        }

        if (totalBytes != expectedSize)
        {
            throw new InvalidDataException("The downloaded update size does not match the release metadata.");
        }

        return hash.GetHashAndReset();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Muted", "1.0"));
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    private sealed record GitHubRelease(
        [property: System.Text.Json.Serialization.JsonPropertyName("tag_name")] string TagName,
        [property: System.Text.Json.Serialization.JsonPropertyName("draft")] bool Draft,
        [property: System.Text.Json.Serialization.JsonPropertyName("prerelease")] bool Prerelease,
        [property: System.Text.Json.Serialization.JsonPropertyName("html_url")] string? HtmlUrl,
        [property: System.Text.Json.Serialization.JsonPropertyName("assets")] GitHubAsset[]? Assets);

    private sealed record GitHubAsset(
        [property: System.Text.Json.Serialization.JsonPropertyName("name")] string Name,
        [property: System.Text.Json.Serialization.JsonPropertyName("size")] long Size,
        [property: System.Text.Json.Serialization.JsonPropertyName("browser_download_url")] string DownloadUrl);
}

internal enum UpdateCheckStatus
{
    UpdateAvailable,
    UpToDate,
    NotInstalled,
    Unavailable
}

internal sealed record AvailableUpdate(
    Version CurrentVersion,
    Version AvailableVersion,
    string InstallerName,
    string InstallerUrl,
    long InstallerSize,
    string ChecksumUrl,
    string? ReleaseUrl,
    bool IsPrerelease = false)
{
    /// <summary>The installed version as people read it, such as "0.10.0 beta1".</summary>
    public string CurrentName { get; init; } = CurrentVersion.ToString(3);

    /// <summary>The offered version as people read it, such as "0.10.0 beta2".</summary>
    public string AvailableName { get; init; } = AvailableVersion.ToString(3);
}

internal sealed record UpdateCheckResult(
    UpdateCheckStatus Status,
    string Message,
    AvailableUpdate? Update = null);
