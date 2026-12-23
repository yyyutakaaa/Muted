using Muted.Audio.Windows.Dsp;
using Muted.Core.Audio;
using Muted.Core.Dsp;

namespace Muted.Audio.Windows.Engine;

/// <summary>
/// Takes one microphone frame and gives back the cleaned voice, the untouched sound of the
/// same moment, and how sure the detectors are that it is a voice. RNNoise always runs; with
/// Studio Voice on, one of its models does the cleaning. Belongs to the audio thread.
/// </summary>
/// <remarks>
/// Every way of cleaning runs a fixed time behind the microphone: its timeline. Studio
/// Voice has one timeline for all its models and for the standard noise removal that stands
/// in while none of them runs, so loading, switching and stepping down never move the sound.
/// Only switching Studio Voice itself on or off changes timelines; that is one crossfade.
/// </remarks>
internal sealed class VoiceCleaner(RnnoiseProcessor rnnoise, StudioVoiceHost studio)
{
    /// <summary>
    /// How loud the untouched signal comes back under Studio Voice with room tone on:
    /// 30 dB down. Over 60 noisy recordings that scored better than 20 dB, through DPDFNet 2
    /// as well as DPDFNet 8 (SIGMOS +0.22, PESQ +0.21 and +0.24). The price: 3.1 and 2.2
    /// points more speech frames went quiet. Such scores always favour less background, so
    /// ears may still disagree.
    /// </summary>
    internal const float RoomToneGain = 0.0316f;

    private const int Frame = RnnoiseProcessor.ExpectedFrameSize;

    // RNNoise judges a frame as it goes in. Its own sound comes out two frames later and the
    // gate has always worked with that offset; on Studio Voice's timeline the same offset is
    // this many frames back.
    private const int StudioProbabilityDelay = (IDenoiser.LatencySamples - RnnoiseProcessor.AlgorithmicDelaySamples) / Frame;

    private readonly float[] _standardWet = new float[Frame];
    private readonly float[] _standardDry = new float[Frame];
    private readonly float[] _studioWet = new float[Frame];
    private readonly float[] _studioDry = new float[Frame];
    private readonly float[] _studioFallback = new float[Frame];
    private readonly SampleDelayLine _standardDryDelay = new(RnnoiseProcessor.AlgorithmicDelaySamples);
    private readonly SampleDelayLine _studioDryDelay = new(IDenoiser.LatencySamples);
    private readonly SampleDelayLine _studioFallbackDelay = new(IDenoiser.LatencySamples - RnnoiseProcessor.AlgorithmicDelaySamples);
    private readonly DelayedValue _voice = new(StudioProbabilityDelay);
    private readonly StudioWatchdog _watchdog = new();
    private readonly StudioLoadGovernor _governor = new();
    private StudioModel? _asked;
    private bool _studioNeedsReset = true;

    /// <summary>The untouched sound, lined up with <see cref="Wet"/>.</summary>
    public float[] Dry { get; } = new float[Frame];

    /// <summary>The cleaned sound.</summary>
    public float[] Wet { get; } = new float[Frame];

    /// <summary>How far both are behind the microphone.</summary>
    public int LatencySamples { get; private set; } = RnnoiseProcessor.AlgorithmicDelaySamples;

    /// <summary>True while the sound is on Studio Voice's timeline, whoever cleans it.</summary>
    public bool StudioTimeline { get; private set; }

    /// <summary>True while a Studio Voice model cleans.</summary>
    public bool StudioActive { get; private set; }

    /// <summary>True while something lighter stands in for the model you chose.</summary>
    public bool SteppedDown => _governor.SteppedDown;

    /// <summary>How often the model was restarted because it stopped removing noise.</summary>
    public long StudioResets { get; private set; }

    /// <summary>RNNoise's speech probability of the frame that just went in.</summary>
    public float VoiceProbability { get; private set; }

    /// <summary>The strictest detector: what may count as your voice for levels and the speaker check.</summary>
    public float StrictProbability { get; private set; }

    /// <summary>Lines up with <see cref="Wet"/>: what keeps the gate open.</summary>
    public float ConfirmProbability { get; private set; }

    /// <summary>
    /// Runs ahead of <see cref="Wet"/>, so the gate opens before a word arrives; 0 when
    /// nothing could overrule a false one.
    /// </summary>
    public float EarlyProbability { get; private set; }

    /// <param name="input">480 samples from the microphone.</param>
    /// <param name="options">What to clean with.</param>
    /// <param name="lastLoad">How long the previous frame took, as a share of its 10 ms.</param>
    /// <param name="underrun">True when the output ran dry since the previous frame.</param>
    public void Process(ReadOnlySpan<float> input, SuppressionOptions options, float lastLoad, bool underrun)
    {
        // Every delay line keeps running, so switching never misaligns the mix.
        _standardDryDelay.Process(input, _standardDry);
        _studioDryDelay.Process(input, _studioDry);
        VoiceProbability = rnnoise.Process(input, _standardWet);
        _studioFallbackDelay.Process(_standardWet, _studioFallback);
        _voice.Push(VoiceProbability);

        var wanted = options is { StudioVoice: true, Enabled: true };
        ChooseModel(options, wanted, lastLoad, underrun);

        // One frame more after switching off, to fade away from.
        var wasStudio = StudioTimeline;
        if (wanted || wasStudio)
        {
            RunStudio(input);
        }
        else
        {
            StudioActive = false;
            _studioNeedsReset = true;
        }

        StudioTimeline = wanted;
        if (wanted)
        {
            LatencySamples = IDenoiser.LatencySamples;
            Deliver(_studioDry, _studioWet, _standardDry, _standardWet, fade: !wasStudio);

            // RNNoise mistakes about one key click in five for speech; Studio Voice almost
            // never does. RNNoise's head start opens the gate before a word arrives, and
            // Studio Voice decides whether it stays open, so typing stays silent.
            EarlyProbability = VoiceProbability;
            ConfirmProbability = StudioActive ? studio.SpeechConfidence : _voice.Ago(StudioProbabilityDelay);
            StrictProbability = StudioActive
                ? MathF.Min(_voice.Ago(StudioProbabilityDelay), studio.SpeechConfidence)
                : ConfirmProbability;
        }
        else
        {
            LatencySamples = RnnoiseProcessor.AlgorithmicDelaySamples;
            Deliver(_standardDry, _standardWet, _studioDry, _studioWet, fade: wasStudio);
            StudioActive = false;
            EarlyProbability = 0f;
            ConfirmProbability = VoiceProbability;
            StrictProbability = VoiceProbability;
        }
    }

    /// <summary>
    /// Mixes some of the untouched sound back in. Without Studio Voice that is what Gentle
    /// and Balanced do. Studio Voice does all the cleaning; with room tone on, the untouched
    /// sound comes back 30 dB down, so the background is a faint room instead of dead
    /// silence and the voice keeps the detail full removal shaves off.
    /// </summary>
    public void Mix(SuppressionOptions options, Span<float> output)
    {
        var wet = !options.Enabled ? 0f
            : !StudioTimeline ? options.WetMix
            : options.StudioRoomTone ? 1f - RoomToneGain
            : 1f;
        AudioMath.Mix(Dry, Wet, output, wet);
    }

    /// <summary>
    /// Judges the last frame: did it take longer than its 10 ms, did the output run dry?
    /// Too often, and something lighter takes over until the PC has room again.
    /// </summary>
    private void ChooseModel(SuppressionOptions options, bool wanted, float lastLoad, bool underrun)
    {
        var stepDowns = _governor.StepDowns;
        var model = _governor.Observe(
            DenoiserFactory.Supported(options.StudioModel),
            studio.ActiveModel,
            studio.IsSwitching,
            lastLoad,
            underrun,
            wanted && options.StudioAutoStepDown);
        if (!wanted)
        {
            _asked = null;
            return;
        }

        var steppedDown = _governor.StepDowns != stepDowns;
        if (steppedDown)
        {
            // Loading and settling the lighter model next to the heavy one would cost more
            // than the PC has left, so the heavy one stops first.
            studio.StepAside();
        }

        if (model is { } next && (steppedDown || next != _asked))
        {
            studio.Request(next);
        }

        _asked = model;
    }

    private void RunStudio(ReadOnlySpan<float> input)
    {
        if (_studioNeedsReset)
        {
            studio.Reset();
            _watchdog.Reset();
            _studioNeedsReset = false;
        }

        // This also picks up a model that just finished loading, so it runs even before
        // any model is active; it reports whether one cleaned.
        StudioActive = studio.Process(input, _studioFallback, _studioWet);
        if (StudioActive &&
            !studio.IsSwitching &&
            _watchdog.Observe(AudioMath.Rms(_studioDry), AudioMath.Rms(_studioWet), VoiceProbability))
        {
            // The model stopped cleaning: start it fresh, as switching it off and on does.
            studio.Reset();
            StudioResets++;
        }
    }

    private void Deliver(float[] dry, float[] wet, float[] previousDry, float[] previousWet, bool fade)
    {
        if (fade)
        {
            Crossfade(previousDry, dry, Dry);
            Crossfade(previousWet, wet, Wet);
        }
        else
        {
            dry.AsSpan().CopyTo(Dry);
            wet.AsSpan().CopyTo(Wet);
        }
    }

    private static void Crossfade(float[] from, float[] to, float[] output)
    {
        for (var index = 0; index < Frame; index++)
        {
            var weight = (index + 1f) / Frame;
            output[index] = (from[index] * (1f - weight)) + (to[index] * weight);
        }
    }
}
