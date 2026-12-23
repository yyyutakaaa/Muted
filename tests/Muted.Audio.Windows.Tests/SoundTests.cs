using System.Globalization;
using System.IO;
using System.Text.Json;
using Muted.Audio.Windows.Dsp;
using Muted.Audio.Windows.Engine;
using Muted.Core.Audio;
using Muted.Core.Dsp;
using Muted.Core.Speech;

namespace Muted.Audio.Windows.Tests;

/// <summary>What a setting scored on the sound test.</summary>
/// <param name="Intelligibility">Average ESTOI over the noisy clips.</param>
/// <param name="LostSpeech">Percentage of speech that disappeared, over the noisy clips.</param>
/// <param name="LostWhisper">The same for whispering.</param>
/// <param name="Faithfulness">How untouched clean speech comes through, in dB.</param>
/// <param name="NoiseRemoved">How much quieter noise alone gets, in dB.</param>
internal sealed record SoundVerdict(double Intelligibility, double LostSpeech, double LostWhisper, double Faithfulness, double NoiseRemoved);

/// <summary>This work fills every core, and the tests that measure time would then measure that.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RunsAlone
{
    public const string Name = "Runs alone";
}

/// <summary>
/// How each cleaning setting sounds to the other side, on 32 short recordings. It replaced a
/// test on one sentence whose verdict could flip with inaudible changes. Averages are held
/// against the numbers in <c>fixtures/quality/expected.json</c>: a change that costs words
/// fails. When a change is meant to move them, copy the numbers from the report (set
/// MUTED_QUALITY_REPORT to a file name) into that file in the same commit.
/// </summary>
[Collection(RunsAlone.Name)]
public sealed class SoundTests
{
    private const int Frame = 480;

    // The same model computed in another way moves these averages by far less; one step
    // down in quality, from Maximum to Balanced, moves them by more.
    private const double IntelligibilityMargin = 0.006;
    private const double LostSpeechMargin = 1.0;
    private const double MostLostWhisper = 15;
    private const double LeastFaithfulness = 20;

    private static readonly Lazy<IReadOnlyList<SoundClip>> Clips = new(SoundTestSet.Build);

    internal static readonly IReadOnlyDictionary<string, SuppressionOptions> Settings = new Dictionary<string, SuppressionOptions>
    {
        ["standard"] = new(VoiceGateEnabled: false),
        ["balanced"] = new(VoiceGateEnabled: false, StudioVoice: true, StudioModel: StudioModel.DpdfNet2, StudioAutoStepDown: false),
        ["maximum"] = new(VoiceGateEnabled: false, StudioVoice: true, StudioModel: StudioModel.DpdfNet8, StudioAutoStepDown: false)
    };

    /// <summary>What comes out of the cleaning for one clip, lined up with what went in.</summary>
    internal static float[] Clean(float[] microphone, SuppressionOptions options)
    {
        using var rnnoise = new RnnoiseProcessor();
        using var studio = new StudioVoiceHost();
        var cleaner = new VoiceCleaner(rnnoise, studio);
        if (options.StudioVoice)
        {
            // Load the model first, on silence, and then start it fresh.
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (studio.ActiveModel != options.StudioModel || studio.IsSwitching)
            {
                Assert.True(DateTime.UtcNow < deadline, studio.Error);
                cleaner.Process(new float[Frame], options, 0f, false);
                Thread.Sleep(studio.IsSwitching ? 0 : 1);
            }

            studio.Reset();
        }

        // Run on past the end, so the delayed last samples come out too.
        var output = new float[microphone.Length + (Frame * 40)];
        var frame = new float[Frame];
        for (var start = 0; start < output.Length; start += Frame)
        {
            frame.AsSpan().Clear();
            if (start < microphone.Length)
            {
                microphone.AsSpan(start, Frame).CopyTo(frame);
            }

            cleaner.Process(frame, options, 0f, false);
            cleaner.Mix(options, output.AsSpan(start, Frame));
        }

        return output.AsSpan(cleaner.LatencySamples, microphone.Length).ToArray();
    }

    internal static SoundVerdict Judge(Func<SoundClip, float[]> process, List<string>? report = null, string name = "")
    {
        var results = Clips.Value.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Min(4, Environment.ProcessorCount)).Select(clip =>
        {
            var output = process(clip);
            var speech = clip.Speech.AsSpan(SoundTestSet.LeadIn).ToArray();
            var heard = output.AsSpan(SoundTestSet.LeadIn).ToArray();
            return (
                Clip: clip,
                Intelligibility: clip.Kind == ClipKind.NoiseOnly ? double.NaN : SoundScores.Intelligibility(speech, heard),
                Lost: clip.Kind == ClipKind.NoiseOnly ? double.NaN : SoundScores.LostSpeech(speech, heard),
                Faithfulness: clip.Kind == ClipKind.Clean ? SoundScores.Faithfulness(speech, heard) : double.NaN,
                Removed: clip.Kind == ClipKind.NoiseOnly
                    ? SoundScores.LevelDb(clip.Microphone.AsSpan(SoundTestSet.LeadIn)) - SoundScores.LevelDb(heard)
                    : double.NaN);
        }).ToArray();
        report?.AddRange(results.Select(result => string.Create(
            CultureInfo.InvariantCulture,
            $"{name},{result.Clip.Name},{result.Intelligibility:0.0000},{result.Lost:0.00},{result.Faithfulness:0.00},{result.Removed:0.00}")));
        return new SoundVerdict(
            Math.Round(results.Where(result => result.Clip.Kind == ClipKind.Noisy).Average(result => result.Intelligibility), 4),
            Math.Round(results.Where(result => result.Clip.Kind == ClipKind.Noisy).Average(result => result.Lost), 2),
            Math.Round(results.Where(result => result.Clip.Kind == ClipKind.Whispered).Average(result => result.Lost), 2),
            Math.Round(results.Where(result => result.Clip.Kind == ClipKind.Clean).Average(result => result.Faithfulness), 2),
            Math.Round(results.Where(result => result.Clip.Kind == ClipKind.NoiseOnly).Average(result => result.Removed), 2));
    }

    private static Dictionary<string, SoundVerdict> Expected() =>
        JsonSerializer.Deserialize<Dictionary<string, SoundVerdict>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "quality", "expected.json")))!;

    [Fact]
    public void NoSettingLosesMoreOfYourVoiceThanBefore()
    {
        var details = new List<string>();
        var measured = Settings
            .Where(setting => DenoiserFactory.Supported(setting.Value.StudioModel) == setting.Value.StudioModel)
            .ToDictionary(setting => setting.Key, setting => Judge(clip => Clean(clip.Microphone, setting.Value), details, setting.Key));
        var untouched = Judge(clip => clip.Microphone, details, "microphone");
        if (Environment.GetEnvironmentVariable("MUTED_QUALITY_REPORT") is { Length: > 0 } report)
        {
            File.WriteAllLines(report, ["setting,clip,intelligibility,lost speech %,faithfulness dB,noise removed dB", .. details]);
            File.WriteAllText(
                Path.ChangeExtension(report, ".json"),
                JsonSerializer.Serialize(measured.Append(new("microphone", untouched)).ToDictionary(), new JsonSerializerOptions { WriteIndented = true }));
        }

        var expected = Expected();
        Assert.All(measured, setting =>
        {
            var (name, now) = setting;
            var before = expected[name];
            Assert.True(now.Intelligibility >= before.Intelligibility - IntelligibilityMargin, $"{name}: harder to understand, {now.Intelligibility:0.000} was {before.Intelligibility:0.000}.");
            Assert.True(now.LostSpeech <= before.LostSpeech + LostSpeechMargin, $"{name}: {now.LostSpeech:0.0} % of the speech is lost, was {before.LostSpeech:0.0} %.");
            Assert.True(now.NoiseRemoved >= before.NoiseRemoved - 2, $"{name}: removes {now.NoiseRemoved:0.0} dB of noise, was {before.NoiseRemoved:0.0} dB.");
            if (name != "standard")
            {
                Assert.True(now.LostWhisper <= MostLostWhisper, $"{name}: {now.LostWhisper:0.0} % of whispering is lost.");
                Assert.True(now.Faithfulness >= LeastFaithfulness, $"{name}: clean speech comes through at only {now.Faithfulness:0.0} dB.");
                Assert.True(now.Intelligibility > untouched.Intelligibility, $"{name}: harder to understand than the microphone itself.");
            }
        });
    }

    /// <summary>Would the test notice? A model that is one step lighter must fail the numbers of the heavier one.</summary>
    [Fact]
    public void AStepDownInQualityIsNoticed()
    {
        var expected = Expected();
        Assert.True(
            expected["balanced"].Intelligibility < expected["maximum"].Intelligibility - IntelligibilityMargin ||
            expected["balanced"].LostSpeech > expected["maximum"].LostSpeech + LostSpeechMargin);
        Assert.True(expected["standard"].Intelligibility < expected["balanced"].Intelligibility - IntelligibilityMargin);
    }

    [Theory]
    [InlineData("standard", RnnoiseProcessor.AlgorithmicDelaySamples)]
    [InlineData("balanced", IDenoiser.LatencySamples)]
    [InlineData("maximum", IDenoiser.LatencySamples)]
    public void TheCleanedVoiceIsExactlyAsLateAsMutedThinks(string name, int latency)
    {
        var options = Settings[name];
        if (DenoiserFactory.Supported(options.StudioModel) != options.StudioModel)
        {
            return;
        }

        var speech = Clips.Value.First(clip => clip.Kind == ClipKind.Clean).Microphone;
        var output = Clean(speech, options);
        double Match(int shift)
        {
            var sum = 0.0;
            for (var index = 1_000; index < speech.Length - 1_000; index++)
            {
                sum += speech[index] * output[index + shift];
            }

            return sum;
        }

        Assert.True(latency > 0);
        Assert.Equal(0, Enumerable.Range(-480, 961).MaxBy(Match));
    }
}
