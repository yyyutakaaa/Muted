using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Muted.Audio.Windows.Dsp;
using Muted.Audio.Windows.Speech;

namespace Muted.Audio.Windows.Tests;

public sealed class ModelPackTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "muted-models-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private sealed class Server(Func<Uri, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!);
            return Task.FromResult(answer(request.RequestUri!));
        }
    }

    private sealed class Reports : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    private static ModelFile FileOf(string name, byte[] contents) =>
        new(name, contents.Length, Convert.ToHexString(SHA256.HashData(contents)));

    private static HttpResponseMessage Ok(byte[] contents) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(contents) };

    [Fact]
    public async Task FetchesEveryFileAndTellsHowFarItIs()
    {
        var contents = new Dictionary<string, byte[]> { ["a.onnx"] = RandomNumberGenerator.GetBytes(300_000), ["b.onnx"] = RandomNumberGenerator.GetBytes(100_000) };
        var server = new Server(address => Ok(contents[Path.GetFileName(address.LocalPath)]));
        var reports = new Reports();
        await new ModelDownloader(new HttpClient(server), _folder)
            .DownloadAsync(contents.Select(pair => FileOf(pair.Key, pair.Value)).ToArray(), reports);

        Assert.Equal(contents["a.onnx"], File.ReadAllBytes(Path.Combine(_folder, "a.onnx")));
        Assert.Equal(contents["b.onnx"], File.ReadAllBytes(Path.Combine(_folder, "b.onnx")));
        Assert.All(server.Asked, address => Assert.StartsWith("https://github.com/yyyutakaaa/Muted/releases/download/models-1/", address.ToString()));
        Assert.Equal(reports.Values.Order(), reports.Values);
        Assert.Equal(1, reports.Values[^1], 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ADamagedDownloadIsNeverKept(bool tooLong)
    {
        var expected = RandomNumberGenerator.GetBytes(10_000);
        var sent = tooLong ? [.. expected, 1] : expected.Reverse().ToArray();
        var downloader = new ModelDownloader(new HttpClient(new Server(_ => Ok(sent))), _folder);
        await Assert.ThrowsAsync<InvalidDataException>(() => downloader.DownloadAsync([FileOf("a.onnx", expected)]));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task AMissingFileOrACancelLeavesNothingBehind()
    {
        var file = FileOf("a.onnx", RandomNumberGenerator.GetBytes(10));
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new ModelDownloader(new HttpClient(new Server(_ => new HttpResponseMessage(HttpStatusCode.NotFound))), _folder).DownloadAsync([file]));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new ModelDownloader(new HttpClient(new Server(_ => Ok(new byte[10]))), _folder).DownloadAsync([file], null, cancelled.Token));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    /// <summary>What the app expects has to be what the release page gets.</summary>
    [Fact]
    public void ThePinsMatchTheFilesThatAreReleased()
    {
        foreach (var file in ModelPack.Tuning.Files)
        {
            var path = Path.Combine(DenoiserFactory.ModelsDirectory, file.Name);
            Assert.Equal(file.Bytes, new FileInfo(path).Length);
            Assert.StartsWith(file.Sha256, File.ReadAllText(path + ".sha256"));
        }

        using var pins = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "voxlock-pins.json")));
        foreach (var file in ModelPack.Meeting.Files.Where(file => file.Name.StartsWith("voxlock", StringComparison.Ordinal)))
        {
            Assert.Equal(pins.RootElement.GetProperty("muted").GetProperty(file.Name).GetString(), file.Sha256);
        }
    }

    [Fact]
    public void KnowsWhatIsStillMissing()
    {
        var before = SpeechModels.DownloadDirectory;
        SpeechModels.DownloadDirectory = _folder;
        try
        {
            // The tuning files are next to the tests; Meeting's own files are not in the repository.
            Assert.True(ModelPack.Tuning.IsInstalled);
            Assert.False(ModelPack.Meeting.IsInstalled);
            Assert.Equal(79, ModelPack.Meeting.MissingMegabytes);
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, SpeechModels.VoxLockChunkFileName), "");
            Assert.Equal(21, ModelPack.Meeting.MissingMegabytes);
            Assert.StartsWith(_folder, SpeechModels.PathOf(SpeechModels.VoxLockChunkFileName));
        }
        finally
        {
            SpeechModels.DownloadDirectory = before;
        }
    }
}
