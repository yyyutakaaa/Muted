using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Muted.Audio.Windows.Speech;

/// <summary>
/// Fetches a <see cref="ModelPack"/>. A file only gets its real name once it is complete and
/// its SHA-256 matches, so a broken download can never be loaded.
/// </summary>
public sealed class ModelDownloader(HttpClient client, string? folder = null)
{
    private readonly string _folder = folder ?? SpeechModels.DownloadDirectory;

    /// <summary>A client that says it is Muted and nothing else.</summary>
    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Muted", null));
        return client;
    }

    /// <param name="files">What to fetch, usually <see cref="ModelPack.Missing"/>.</param>
    /// <param name="progress">Told how much of the whole is in, 0 to 1.</param>
    /// <param name="cancellationToken">Stops and leaves nothing half done behind.</param>
    public async Task DownloadAsync(IReadOnlyList<ModelFile> files, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_folder);
        var total = Math.Max(1, files.Sum(file => file.Bytes));
        var before = 0L;
        foreach (var file in files)
        {
            var offset = before;
            await DownloadAsync(file, bytes => progress?.Report((offset + bytes) / (double)total), cancellationToken).ConfigureAwait(false);
            before += file.Bytes;
        }
    }

    private async Task DownloadAsync(ModelFile file, Action<long> report, CancellationToken cancellationToken)
    {
        var target = Path.Combine(_folder, file.Name);
        var partial = target + ".part";
        try
        {
            using var response = await client
                .GetAsync(ModelPack.AddressOf(file), HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[1 << 17];
                var written = 0L;
                while (true)
                {
                    // A connection that goes quiet would otherwise wait for ever.
                    using var quiet = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    quiet.CancelAfter(TimeSpan.FromSeconds(30));
                    int read;
                    try
                    {
                        read = await source.ReadAsync(buffer, quiet.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        throw new IOException("The download stopped responding.");
                    }

                    if (read == 0)
                    {
                        break;
                    }

                    written += read;
                    if (written > file.Bytes)
                    {
                        throw new InvalidDataException($"{file.Name} is bigger than expected.");
                    }

                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    report(written);
                }
            }

            if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"{file.Name} did not arrive intact.");
            }

            File.Move(partial, target, overwrite: true);
        }
        finally
        {
            File.Delete(partial);
        }
    }
}
