using Muted.Core.Audio;

namespace Muted.Audio.Windows.Dsp;

/// <summary>
/// Owns the Studio Voice models: loads the one asked for in the background, lets it
/// learn the room next to whatever is still cleaning, then crossfades over to it. That is
/// the previous model, or the standard noise removal while there is none, so the
/// microphone never goes silent and never jumps.
/// </summary>
/// <remarks>
/// Any thread may call <see cref="Request"/>. Only the audio thread calls
/// <see cref="Process"/> and <see cref="Reset"/>; it alone touches the model that
/// is cleaning, so models are never swapped out from under a running frame. Replaced
/// models are disposed on the thread pool, because closing an ONNX session can take
/// longer than a frame.
/// </remarks>
public sealed class StudioVoiceHost : IDisposable
{
    /// <summary>How long a new model runs unheard, so its first audible frame is settled.</summary>
    public const int WarmupFrames = 30;

    /// <summary>How long the old and the new model are crossfaded.</summary>
    public const int FadeFrames = 10;

    private const int Frame = 480;
    private const int NothingRequested = -1;

    private readonly Func<StudioModel, IDenoiser> _factory;
    private readonly float[] _incomingOutput = new float[Frame];

    // Shared between the loader and the audio thread. A loaded model and its name
    // travel together, so the audio thread never pairs one with the other's label.
    private Staged? _staged;
    private volatile int _requested = NothingRequested;
    private volatile int _lastLoaded = NothingRequested;
    private volatile int _activeModel = NothingRequested;
    private volatile string? _error;
    private int _loading;
    private long _loads;
    private int _disposed;

    // Audio thread only.
    private IDenoiser? _active;
    private IDenoiser? _warming;
    private volatile int _warmingModel = NothingRequested;
    private int _warmingFrames;
    private bool _leaving;

    public StudioVoiceHost(Func<StudioModel, IDenoiser>? factory = null)
    {
        _factory = factory ?? (model => DenoiserFactory.Create(model));
    }

    /// <summary>The model that is cleaning right now, or null while none has started.</summary>
    public StudioModel? ActiveModel => _activeModel == NothingRequested ? null : (StudioModel)_activeModel;

    /// <summary>Why the last model could not load or run, if it could not.</summary>
    public string? Error => _error;

    /// <summary>How many models were loaded in total; a switch is one load.</summary>
    public long Loads => Interlocked.Read(ref _loads);

    /// <summary>True while a requested model is loading or warming up next to the active one.</summary>
    public bool IsSwitching =>
        Volatile.Read(ref _loading) != 0 ||
        Volatile.Read(ref _staged) is not null ||
        _warmingModel != NothingRequested ||
        (_requested != NothingRequested && _requested != _activeModel && _error is null);

    /// <summary>Speech confidence of the frame just delivered, 0 to 1.</summary>
    public float SpeechConfidence { get; private set; }

    /// <summary>Asks for a model. Loading happens in the background; repeated calls are free.</summary>
    public void Request(StudioModel model)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var wanted = (int)model;
        if (_requested != wanted)
        {
            _requested = wanted;

            // A different model gets a fresh chance even if the last one failed.
            _error = null;
        }

        StartLoading();
    }

    private void StartLoading()
    {
        // The newest loaded model is the one that ends up cleaning, so it is the only
        // thing to compare with. A failed load counts too, so a broken model is not
        // retried in a loop.
        var wanted = _requested;
        if (wanted == NothingRequested || wanted == _lastLoaded)
        {
            return;
        }

        if (Interlocked.Exchange(ref _loading, 1) != 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            try
            {
                var model = (StudioModel)wanted;
                IDenoiser? processor = null;
                try
                {
                    processor = _factory(model);
                }
                catch (Exception exception)
                {
                    _error = exception.Message;
                }

                _lastLoaded = wanted;
                if (processor is null)
                {
                    return;
                }

                Interlocked.Increment(ref _loads);
                if (Volatile.Read(ref _disposed) != 0)
                {
                    processor.Dispose();
                    return;
                }

                // A model still waiting for the audio thread is replaced, not queued.
                DisposeLater(Interlocked.Exchange(ref _staged, new Staged(processor, wanted))?.Denoiser);
            }
            finally
            {
                Volatile.Write(ref _loading, 0);
            }

            // Something else may have been asked for while this one loaded.
            StartLoading();
        });
    }

    /// <summary>
    /// Gives the cleaning back to the standard noise removal, because the active model is
    /// too heavy for this moment. It runs one more frame to fade out and then stops; a new
    /// <see cref="Request"/> brings a model back. Audio thread only.
    /// </summary>
    public void StepAside()
    {
        _requested = NothingRequested;
        _lastLoaded = NothingRequested;
        DisposeLater(Interlocked.Exchange(ref _staged, null)?.Denoiser);
        DropWarming();
        _leaving = _active is not null;
    }

    /// <summary>
    /// Cleans one frame on the audio thread. <paramref name="fallback"/> is the same moment
    /// as the standard noise removal made it, <see cref="IDenoiser.LatencySamples"/> behind
    /// the microphone like every model; it is what you hear while no model cleans. Returns
    /// whether a model is cleaning.
    /// </summary>
    public bool Process(ReadOnlySpan<float> input, ReadOnlySpan<float> fallback, Span<float> output)
    {
        TakeStagedModel();
        try
        {
            SpeechConfidence = 0f;
            if (_active is { } active)
            {
                active.Process(input, output);
                SpeechConfidence = active.SpeechConfidence;
                if (_leaving)
                {
                    Crossfade(output, fallback, 0f, 1f, output);
                    DropActive();
                    SpeechConfidence = 0f;
                    return false;
                }
            }
            else
            {
                fallback.CopyTo(output);
            }

            if (_warming is not { } warming)
            {
                return _active is not null;
            }

            // Everything sees the same input and shares one delay, so the outputs line up
            // sample for sample and a plain linear crossfade is seamless.
            warming.Process(input, _incomingOutput);
            _warmingFrames++;
            var fade = _warmingFrames - WarmupFrames;
            if (fade <= 0)
            {
                return _active is not null;
            }

            var end = Math.Min(1f, fade / (float)FadeFrames);
            Crossfade(output, _incomingOutput, (fade - 1) / (float)FadeFrames, end, output);
            SpeechConfidence = (SpeechConfidence * (1f - end)) + (warming.SpeechConfidence * end);
            if (fade >= FadeFrames)
            {
                // The new model owns the sound from the next frame on.
                DisposeLater(_active);
                _active = warming;
                _activeModel = _warmingModel;
                _warming = null;
                _warmingModel = NothingRequested;
                _warmingFrames = 0;
            }

            return _active is not null;
        }
        catch (Exception exception)
        {
            // A model that fails mid-call stops; the standard noise removal carries on.
            _error = exception.Message;
            DropActive();
            DropWarming();
            SpeechConfidence = 0f;
            fallback.CopyTo(output);
            return false;
        }
    }

    private static void Crossfade(ReadOnlySpan<float> from, ReadOnlySpan<float> to, float start, float end, Span<float> output)
    {
        for (var index = 0; index < Frame; index++)
        {
            var weight = start + ((end - start) * (index + 1) / Frame);
            output[index] = (from[index] * (1f - weight)) + (to[index] * weight);
        }
    }

    private void DropActive()
    {
        DisposeLater(_active);
        _active = null;
        _activeModel = NothingRequested;
        _leaving = false;
    }

    private void DropWarming()
    {
        DisposeLater(_warming);
        _warming = null;
        _warmingModel = NothingRequested;
        _warmingFrames = 0;
    }

    /// <summary>Starts the active model over, as switching it off and on does. Audio thread only.</summary>
    public void Reset()
    {
        _active?.Reset();
        if (_warming is not null)
        {
            _warming.Reset();
            _warmingFrames = 0;
        }

        SpeechConfidence = 0f;
    }

    private void TakeStagedModel()
    {
        if (Volatile.Read(ref _staged) is null)
        {
            return;
        }

        var staged = Interlocked.Exchange(ref _staged, null);
        if (staged is null)
        {
            return;
        }

        var (incoming, model) = (staged.Denoiser, staged.Model);
        DropWarming();
        if (_active is not null && !_leaving && model == _activeModel)
        {
            // Asked for what is already cleaning, for example after switching back.
            DisposeLater(incoming);
            return;
        }

        incoming.Reset();
        _warming = incoming;
        _warmingModel = model;
    }

    private static void DisposeLater(IDenoiser? denoiser)
    {
        if (denoiser is not null)
        {
            _ = Task.Run(denoiser.Dispose);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Interlocked.Exchange(ref _staged, null)?.Denoiser.Dispose();
        _warming?.Dispose();
        _active?.Dispose();
        _warming = null;
        _active = null;
        _activeModel = NothingRequested;
    }

    private sealed record Staged(IDenoiser Denoiser, int Model);
}
