using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using Muted.Audio.Windows.Dsp;
using Muted.Audio.Windows.Speech;
using Muted.Core.Audio;
using Muted.Core.Dsp;
using Muted.Core.Speech;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Muted.Audio.Windows.Engine;

public sealed class RealtimeAudioEngine : IAsyncDisposable
{
    private const int SampleRate = 48_000;
    private const int FrameSize = 480;
    private const int PrebufferFrames = 4;
    private const int OutputCapacitySamples = FrameSize * 16;
    private const int InputCapacitySamples = FrameSize * 16;
    private const int SteadyOutputTargetSamples = FrameSize * 2;

    // Studio Voice's models take longer per frame, and a busy PC delays them more; 20 ms
    // more in reserve rides out a late frame instead of crackling.
    private const int StudioExtraOutputSamples = FrameSize * 2;

    /// <summary>
    /// How loud the untouched signal comes back under Studio Voice with room tone on:
    /// 20 dB down. Measured with DNSMOS after Opus, 20 dB scored best or close to best
    /// for all three models (see RoomToneSweep in the tests).
    /// </summary>
    internal const float StudioRoomToneGain = 0.1f;
    private const int OutputHighWaterSamples = FrameSize * 6;
    private const int MonitorHighWaterSamples = FrameSize * 8;

    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private readonly AutoResetEvent _inputReady = new(false);
    private readonly object _faultTaskSync = new();
    private volatile AudioEngineState _state;
    private AudioEngineOptions? _options;
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _inputDevice;
    private MMDevice? _outputDevice;
    private MMDevice? _monitorDevice;
    private MMDevice? _referenceDevice;

    // Plain copies of the open device IDs. The MMDevice objects are created on a
    // thread-pool (MTA) thread; reading their properties from the UI (STA) thread
    // crosses COM apartments and fails with E_NOINTERFACE.
    private volatile string? _monitorDeviceId;
    private volatile string? _referenceDeviceId;
    private WasapiCapture? _capture;
    private WasapiLoopbackCapture? _referenceCapture;
    private WasapiOut? _render;
    private WasapiOut? _monitorRender;
    private FloatRingBuffer? _inputBuffer;
    private FloatRingBuffer? _referenceBuffer;
    private float[] _referenceScratch = new float[4_096];
    private WaveFormatEncoding _referenceEncoding;
    private int _referenceChannels = 1;
    private int _referenceBytesPerSample = 4;
    private RealtimeFloatWaveProvider? _outputProvider;
    private RealtimeFloatWaveProvider? _monitorProvider;
    private RnnoiseProcessor? _rnnoise;

    // Studio Voice outlives a single start and stop: a model loads once, in the
    // background, the first time it is asked for. The host loads a newly chosen model
    // next to the one that is cleaning and crossfades when it has settled.
    private readonly StudioVoiceHost _studio = new();

    // "Only my voice": the speaker check runs on its own thread, created on first use.
    private SpeakerVerifier? _speaker;
    private int _speakerBlocking;
    private long _studioResets;
    private volatile bool _studioSteppedDown;
    private CancellationTokenSource? _processorCancellation;
    private Thread? _processorThread;
    private Exception? _pendingFault;
    private Task? _faultTask;
    private float _inputPeak;
    private float _outputPeak;
    private float _inputRms;
    private float _outputRms;
    private float _voiceProbability;
    private float _processingLoad;
    private float _noiseReductionDb;
    private float _limiterReductionDb;
    private float _autoGainDb;
    private float _echoReductionDb;
    private float _compressorReductionDb;
    private int _shoutGuardEngaged;
    private long _shoutGuardTriggers;
    private float _trackedSpeechDb = -100f;
    private float _trackedNoiseDb = -100f;
    private float _trackedQuietProbability;
    private long _trackedSpeechFrames;
    private CalibrationRecorder? _calibration;
    private int _faultHandling;
    private long _generation;
    private int _disposed;
    private AudioClipBuffer? _clip;
    private AudioClipBuffer? _rawClip;
    private SessionAccumulator _session = new();
    public SessionStatistics Session => Volatile.Read(ref _session).Snapshot();

    /// <summary>
    /// Records the processed output. With <paramref name="rawClip"/>, also records the same
    /// moments before noise suppression, time-aligned, for a before/after comparison.
    /// </summary>
    public void BeginClip(AudioClipBuffer clip, AudioClipBuffer? rawClip = null)
    {
        if (_state != AudioEngineState.Running) throw new InvalidOperationException("Start audio before recording.");
        Volatile.Write(ref _rawClip, rawClip);
        if (Interlocked.CompareExchange(ref _clip, clip, null) is not null)
        {
            Volatile.Write(ref _rawClip, null);
            throw new InvalidOperationException("A recording is already active.");
        }
    }

    public float[] EndClip() => Interlocked.Exchange(ref _clip, null)?.Finish() ?? [];

    /// <summary>The unprocessed side of the last recording, or empty when none was asked for.</summary>
    public float[] EndRawClip() => Interlocked.Exchange(ref _rawClip, null)?.Finish() ?? [];

    /// <summary>Starts copying the raw microphone and speech probability for a voice calibration.</summary>
    public void BeginCalibration(CalibrationRecorder recorder)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        if (Interlocked.CompareExchange(ref _calibration, recorder, null) is not null)
        {
            throw new InvalidOperationException("A calibration is already running.");
        }
    }

    public CalibrationRecording? EndCalibration() => Interlocked.Exchange(ref _calibration, null)?.Finish();

    /// <summary>Why Studio Voice is unavailable, when it is.</summary>
    public string? StudioVoiceError => _studio.Error;

    /// <summary>How often the model was restarted because it stopped removing noise.</summary>
    public long StudioVoiceResets => Interlocked.Read(ref _studioResets);

    public StudioVoiceStatus StudioVoiceStatus
    {
        get
        {
            var suppression = Volatile.Read(ref _options)?.Suppression;
            if (suppression is not { StudioVoice: true })
            {
                return StudioVoiceStatus.Off;
            }

            if (_studio.ActiveModel is not null)
            {
                return StudioVoiceStatus.Active;
            }

            return _studio.Error is null ? StudioVoiceStatus.Loading : StudioVoiceStatus.Unavailable;
        }
    }

    /// <summary>Whether "Only my voice" is checking, still loading, or cannot run here.</summary>
    public SpeakerCheckStatus OnlyMyVoiceStatus => Volatile.Read(ref _speaker)?.Status ?? SpeakerCheckStatus.Off;

    /// <summary>Why "Only my voice" cannot run, when it cannot.</summary>
    public string? OnlyMyVoiceError => Volatile.Read(ref _speaker)?.Error;

    /// <summary>How much the latest speech sounded like you, -1..1, or NaN when unknown.</summary>
    public float SpeakerSimilarity => Volatile.Read(ref _speaker)?.Similarity ?? float.NaN;

    /// <summary>True while "Only my voice" is holding another voice back.</summary>
    public bool HoldingOtherVoice => Volatile.Read(ref _speakerBlocking) != 0;

    /// <summary>Which model is actually cleaning right now; they are not the same thing.</summary>
    public StudioModel? StudioVoiceActiveModel => _studio.ActiveModel;

    /// <summary>True while Maximum has stepped down to Balanced because the PC is too busy.</summary>
    public bool StudioVoiceSteppedDown => _studioSteppedDown;

    /// <summary>True while a newly chosen model loads or settles next to the active one.</summary>
    public bool StudioVoiceSwitching => _studio.IsSwitching;

    public event EventHandler<AudioEngineState>? StateChanged;

    public event EventHandler<Exception>? Faulted;

    /// <summary>Raised when only the monitor path failed; the main pipeline keeps running.</summary>
    public event EventHandler<Exception>? MonitorFaulted;

    /// <summary>Raised when the echo reference could not be captured; the microphone keeps working.</summary>
    public event EventHandler<Exception>? EchoFaulted;

    /// <summary>Rolling frame peaks for the live waveform in the UI.</summary>
    public WaveformScope Scope { get; } = new(256);

    public AudioMetrics Metrics
    {
        get
        {
            var input = _inputBuffer;
            var output = _outputProvider;
            return new AudioMetrics(
                Volatile.Read(ref _inputPeak),
                Volatile.Read(ref _outputPeak),
                Volatile.Read(ref _voiceProbability),
                Volatile.Read(ref _processingLoad),
                output is null ? 0 : output.BufferedSamples * 1_000d / SampleRate,
                input?.DroppedSamples ?? 0,
                output?.DroppedSamples ?? 0,
                output?.UnderrunSamples ?? 0,
                Volatile.Read(ref _inputRms),
                Volatile.Read(ref _outputRms),
                Volatile.Read(ref _noiseReductionDb),
                Volatile.Read(ref _limiterReductionDb),
                Volatile.Read(ref _autoGainDb),
                Volatile.Read(ref _echoReductionDb),
                Volatile.Read(ref _monitorProvider) is not null,
                Volatile.Read(ref _referenceBuffer) is not null,
                Volatile.Read(ref _compressorReductionDb),
                Volatile.Read(ref _shoutGuardEngaged) != 0,
                Volatile.Read(ref _shoutGuardTriggers),
                Volatile.Read(ref _trackedSpeechDb),
                Volatile.Read(ref _trackedNoiseDb),
                Volatile.Read(ref _trackedQuietProbability),
                Volatile.Read(ref _trackedSpeechFrames));
        }
    }

    public async Task StartAsync(AudioEngineOptions options, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_state is AudioEngineState.Running or AudioEngineState.Starting)
            {
                return;
            }

            if (_state != AudioEngineState.Stopped)
            {
                // Cleanup releases COM objects made on a thread-pool (MTA) thread, so it
                // runs there too rather than on the caller's (often STA) thread.
                var priorCleanupException = await Task.Run(CleanupCore, CancellationToken.None)
                    .ConfigureAwait(false);
                if (priorCleanupException is not null)
                {
                    throw new InvalidOperationException(
                        "The previous audio pipeline could not be fully cleaned up.",
                        priorCleanupException);
                }
            }

            var generation = Interlocked.Increment(ref _generation);
            Interlocked.Exchange(ref _pendingFault, null);
            Interlocked.Exchange(ref _faultHandling, 0);
            Volatile.Write(ref _options, options.Normalize());
            EnsureStudioVoice(options.Suppression);
            EnsureSpeakerCheck(options.Suppression);
            Scope.Clear();
            Volatile.Write(ref _session, new SessionAccumulator());
            SetState(AudioEngineState.Starting);

            await Task.Run(
                    () => StartCore(Volatile.Read(ref _options)!, generation, cancellationToken),
                    cancellationToken)
                .ConfigureAwait(false);
            ThrowIfFaultedDuringStart();
            SetState(AudioEngineState.Running);
        }
        catch (Exception startException)
        {
            var cleanupException = await Task.Run(CleanupCore, CancellationToken.None)
                .ConfigureAwait(false);
            SetState(AudioEngineState.Faulted);
            if (cleanupException is not null)
            {
                throw new AggregateException(
                    "The audio pipeline could not start and could not be fully cleaned up.",
                    startException,
                    cleanupException);
            }

            throw;
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_state == AudioEngineState.Stopped)
            {
                return;
            }

            Interlocked.Increment(ref _generation);
            SetState(AudioEngineState.Stopping);
            var cleanupException = await Task.Run(CleanupCore, CancellationToken.None).ConfigureAwait(false);
            SetState(cleanupException is null ? AudioEngineState.Stopped : AudioEngineState.Faulted);
            if (cleanupException is not null)
            {
                throw cleanupException;
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public void UpdateSuppression(SuppressionOptions suppression)
    {
        var current = Volatile.Read(ref _options);
        if (current is not null)
        {
            Volatile.Write(ref _options, current with { Suppression = suppression.Normalize() });
        }

        EnsureStudioVoice(suppression);
        EnsureSpeakerCheck(suppression);
    }

    /// <summary>
    /// Starts the speaker check the first time "Only my voice" is switched on with a
    /// profile, and keeps its profile in step with the settings afterwards.
    /// </summary>
    private void EnsureSpeakerCheck(SuppressionOptions suppression)
    {
        var wanted = suppression.OnlyMyVoice && suppression.VoiceProfile is not null;
        var speaker = Volatile.Read(ref _speaker);
        if (speaker is null)
        {
            if (!wanted || Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            var created = new SpeakerVerifier();
            speaker = Interlocked.CompareExchange(ref _speaker, created, null) ?? created;
            if (!ReferenceEquals(speaker, created))
            {
                created.Dispose();
            }
        }

        speaker.Configure(wanted, suppression.VoiceProfile);
    }

    /// <summary>
    /// Turns Studio Voice's local signal-to-noise estimate into a speech probability:
    /// -5 dB and below is surely not a voice, +10 dB and above surely is.
    /// </summary>
    internal static float StudioSpeechProbability(float localSnrDb) =>
        float.IsFinite(localSnrDb) ? Math.Clamp((localSnrDb + 5f) / 15f, 0f, 1f) : 0f;

    /// <summary>
    /// Asks for the chosen Studio Voice model. It loads off the audio thread; until it
    /// is ready the current model keeps cleaning, or RNNoise when there is none yet.
    /// </summary>
    private void EnsureStudioVoice(SuppressionOptions suppression)
    {
        if (suppression.StudioVoice)
        {
            // While the PC is too busy for Maximum, Balanced stands in; a settings change
            // must not undo that.
            _studio.Request(_studioSteppedDown && suppression.StudioAutoStepDown && suppression.StudioModel == StudioModel.DpdfNet8
                ? StudioModel.DpdfNet2
                : suppression.StudioModel);
        }
    }

    /// <summary>
    /// Starts, stops, or re-points the monitor output without interrupting the
    /// pipeline that feeds the virtual cable.
    /// </summary>
    public async Task UpdateMonitorAsync(MonitorOptions monitor, CancellationToken cancellationToken = default)
    {
        monitor = monitor.Normalize();
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = Volatile.Read(ref _options);
            if (current is not null)
            {
                Volatile.Write(ref _options, current with { Monitor = monitor });
            }

            if (_state != AudioEngineState.Running)
            {
                return;
            }

            var deviceChanged = !string.Equals(
                _monitorDeviceId,
                monitor.DeviceId,
                StringComparison.Ordinal);
            var isRunning = Volatile.Read(ref _monitorProvider) is not null;
            if (monitor.IsActive && isRunning && !deviceChanged)
            {
                return;
            }

            await Task.Run(
                    () =>
                    {
                        StopMonitorCore();
                        if (monitor.IsActive)
                        {
                            StartMonitorCore(monitor, Volatile.Read(ref _options)!.LatencyMilliseconds);
                        }
                    },
                    CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            StopMonitorCore();
            RaiseMonitorFaulted(exception);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    /// <summary>Starts, stops or re-points the echo reference while the pipeline runs.</summary>
    public async Task UpdateEchoAsync(EchoOptions echo, CancellationToken cancellationToken = default)
    {
        echo = echo.Normalize();
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = Volatile.Read(ref _options);
            if (current is not null)
            {
                Volatile.Write(ref _options, current with { Echo = echo });
            }

            if (_state != AudioEngineState.Running)
            {
                return;
            }

            var deviceChanged = !string.Equals(
                _referenceDeviceId,
                echo.ReferenceDeviceId,
                StringComparison.Ordinal);
            var isRunning = Volatile.Read(ref _referenceBuffer) is not null;
            if (echo.IsActive && isRunning && !deviceChanged)
            {
                return;
            }

            await Task.Run(
                    () =>
                    {
                        StopReferenceCore();
                        if (echo.IsActive)
                        {
                            StartReferenceCore(echo);
                        }
                    },
                    CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            StopReferenceCore();
            Raise(EchoFaulted, exception);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private void StartCore(
        AudioEngineOptions options,
        long generation,
        CancellationToken cancellationToken)
    {
        _enumerator = new MMDeviceEnumerator();
        _inputDevice = ResolveDevice(_enumerator, options.InputDeviceId, DataFlow.Capture);
        _outputDevice = ResolveDevice(_enumerator, options.OutputDeviceId, DataFlow.Render);

        _inputBuffer = new FloatRingBuffer(InputCapacitySamples);
        var startupPrebufferFrames = Math.Max(
            PrebufferFrames,
            (int)Math.Ceiling(options.LatencyMilliseconds / 10d) + 2);
        var startupPrebufferSamples = FrameSize * startupPrebufferFrames;
        _outputProvider = new RealtimeFloatWaveProvider(
            SampleRate,
            OutputCapacitySamples,
            SteadyOutputTargetSamples,
            OutputHighWaterSamples,
            startupPrebufferSamples);
        _rnnoise = new RnnoiseProcessor();

        _capture = new WasapiCapture(_inputDevice, useEventSync: true, options.LatencyMilliseconds)
        {
            ShareMode = AudioClientShareMode.Shared,
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 1)
        };
        _capture.DataAvailable += OnCaptureDataAvailable;
        _capture.RecordingStopped += OnCaptureStopped;

        _render = new WasapiOut(
            _outputDevice,
            AudioClientShareMode.Shared,
            useEventSync: true,
            options.LatencyMilliseconds);
        _render.PlaybackStopped += OnPlaybackStopped;
        _render.Init(_outputProvider);

        var processorCancellation = new CancellationTokenSource();
        _processorCancellation = processorCancellation;
        var processorToken = processorCancellation.Token;
        _processorThread = new Thread(() => ProcessingLoop(generation, processorToken))
        {
            IsBackground = true,
            Name = "Muted RNNoise",
            Priority = ThreadPriority.AboveNormal
        };
        _processorThread.Start();
        _capture.StartRecording();

        var deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        while (_outputProvider.BufferedSamples < startupPrebufferSamples && Stopwatch.GetTimestamp() < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfFaultedDuringStart();
            Thread.Sleep(2);
        }

        ThrowIfFaultedDuringStart();
        if (_outputProvider.BufferedSamples < startupPrebufferSamples)
        {
            throw new TimeoutException("The microphone did not provide enough audio for a clean start.");
        }

        _outputProvider.SetLive(true);
        _render.Play();
        ThrowIfFaultedDuringStart();

        if (options.Monitor?.IsActive == true)
        {
            try
            {
                StartMonitorCore(options.Monitor, options.LatencyMilliseconds);
            }
            catch (Exception exception)
            {
                // Losing the monitor must never keep the microphone off the cable.
                StopMonitorCore();
                RaiseMonitorFaulted(exception);
            }
        }

        if (options.Echo?.IsActive == true)
        {
            try
            {
                StartReferenceCore(options.Echo);
            }
            catch (Exception exception)
            {
                StopReferenceCore();
                Raise(EchoFaulted, exception);
            }
        }
    }

    /// <summary>
    /// Captures what the speakers are playing. Loopback taps the render mix before it
    /// leaves the machine, so the reference always arrives before its own echo does.
    /// </summary>
    private void StartReferenceCore(EchoOptions echo)
    {
        var enumerator = _enumerator;
        if (enumerator is null || string.IsNullOrWhiteSpace(echo.ReferenceDeviceId))
        {
            return;
        }

        _referenceDevice = enumerator.GetDevice(echo.ReferenceDeviceId);
        _referenceDeviceId = echo.ReferenceDeviceId;
        var capture = new WasapiLoopbackCapture(_referenceDevice);
        var format = ResolveFormat(capture.WaveFormat);
        var name = _referenceDevice.FriendlyName;

        if (format is null)
        {
            capture.Dispose();
            throw new NotSupportedException($"Windows did not describe the format of {name}.");
        }

        if (format.SampleRate != SampleRate)
        {
            capture.Dispose();
            throw new NotSupportedException(
                $"Echo cancellation needs a 48 kHz output; {name} runs at " +
                $"{format.SampleRate / 1000d:0.#} kHz.");
        }

        var supported =
            (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32) ||
            (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 16);
        if (!supported)
        {
            capture.Dispose();
            throw new NotSupportedException(
                $"Echo cancellation cannot read {name}: Windows offers it as " +
                $"{format.BitsPerSample}-bit {format.Encoding}.");
        }

        _referenceEncoding = format.Encoding;
        _referenceChannels = Math.Max(1, format.Channels);
        _referenceBytesPerSample = format.BitsPerSample / 8;
        Volatile.Write(ref _referenceBuffer, new FloatRingBuffer(InputCapacitySamples));
        _referenceCapture = capture;
        capture.DataAvailable += OnReferenceDataAvailable;
        capture.RecordingStopped += OnReferenceStopped;
        capture.StartRecording();
    }

    /// <summary>
    /// WASAPI hands out the device mix format, which is almost always extensible: its
    /// encoding reads "Extensible" and the real one hides in the sub-format. Taking it
    /// at face value would reject nearly every sound card there is.
    /// </summary>
    private static WaveFormat? ResolveFormat(WaveFormat format)
    {
        try
        {
            return format is WaveFormatExtensible extensible
                ? extensible.ToStandardWaveFormat()
                : format;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private void StopReferenceCore()
    {
        Volatile.Write(ref _referenceBuffer, null);

        var capture = _referenceCapture;
        _referenceCapture = null;
        if (capture is not null)
        {
            try
            {
                capture.DataAvailable -= OnReferenceDataAvailable;
                capture.RecordingStopped -= OnReferenceStopped;
                capture.StopRecording();
                capture.Dispose();
            }
            catch
            {
                // A reference that will not close cleanly must not stall the pipeline.
            }
        }

        var device = _referenceDevice;
        _referenceDevice = null;
        _referenceDeviceId = null;
        try
        {
            device?.Dispose();
        }
        catch
        {
            // Same reasoning as above.
        }

        Volatile.Write(ref _echoReductionDb, 0f);
    }

    private void StartMonitorCore(MonitorOptions monitor, int latencyMilliseconds)
    {
        var enumerator = _enumerator;
        if (enumerator is null || string.IsNullOrWhiteSpace(monitor.DeviceId))
        {
            return;
        }

        _monitorDevice = enumerator.GetDevice(monitor.DeviceId);
        _monitorDeviceId = monitor.DeviceId;
        var provider = new RealtimeFloatWaveProvider(
            SampleRate,
            OutputCapacitySamples,
            SteadyOutputTargetSamples,
            MonitorHighWaterSamples,
            SteadyOutputTargetSamples);
        _monitorRender = new WasapiOut(
            _monitorDevice,
            AudioClientShareMode.Shared,
            useEventSync: true,
            latencyMilliseconds);
        _monitorRender.PlaybackStopped += OnMonitorPlaybackStopped;
        _monitorRender.Init(provider);
        provider.SetLive(true);
        Volatile.Write(ref _monitorProvider, provider);
        _monitorRender.Play();
    }

    private void StopMonitorCore()
    {
        var provider = Volatile.Read(ref _monitorProvider);
        Volatile.Write(ref _monitorProvider, null);
        provider?.SetLive(false);

        var render = _monitorRender;
        _monitorRender = null;
        if (render is not null)
        {
            try
            {
                render.PlaybackStopped -= OnMonitorPlaybackStopped;
                render.Dispose();
            }
            catch
            {
                // A monitor that refuses to shut down cleanly must not block the pipeline.
            }
        }

        var device = _monitorDevice;
        _monitorDevice = null;
        _monitorDeviceId = null;
        try
        {
            device?.Dispose();
        }
        catch
        {
            // Same reasoning as above.
        }
    }

    private void ProcessingLoop(long generation, CancellationToken cancellationToken)
    {
        var input = new float[FrameSize];
        var delayedDry = new float[FrameSize];
        var wet = new float[FrameSize];
        var mixed = new float[FrameSize];
        var monitorFrame = new float[FrameSize];
        var driftOutput = new float[FrameSize + 1];
        var dryDelay = new SampleDelayLine(RnnoiseProcessor.AlgorithmicDelaySamples);

        // Studio Voice runs later than RNNoise, so the untouched signal gets its own,
        // longer delay. Both lines keep running so switching never misaligns the mix.
        var studioDelayedDry = new float[FrameSize];
        var studioDryDelay = new SampleDelayLine(IDenoiser.LatencySamples);
        var studioWet = new float[FrameSize];
        var studioNeedsReset = true;
        var studioPriority = false;
        var studioWatchdog = new StudioWatchdog();
        var studioGovernor = new StudioLoadGovernor();
        var studioRequested = (StudioModel?)null;
        var lastLoad = 0f;
        var lastUnderruns = 0L;
        var voiceGate = new VoiceGate();
        var speakerGate = new SpeakerGate(SampleRate);
        var echoCanceller = new EchoCanceller();
        var referenceFrame = new float[FrameSize];
        var highPass = new HighPassFilter(SampleRate);
        var limiter = new SoftLimiter(SampleRate);
        var autoGain = new AutoGainControl(SampleRate / (float)FrameSize);
        var character = new VoiceCharacter(SampleRate);
        var tracker = new VoiceTracker(SampleRate / (float)FrameSize);
        var rawFrame = new float[FrameSize];

        // RNNoise and the matching dry delay put the output exactly this far behind the
        // input, so analysing the input gives the shout guard look-ahead for free.
        var shoutGuard = new ShoutGuard(SampleRate, RnnoiseProcessor.AlgorithmicDelaySamples);
        var smoothedLoad = 0f;
        var smoothedReduction = 0f;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var inputBuffer = _inputBuffer;
                var outputProvider = _outputProvider;
                var rnnoise = _rnnoise;
                var suppression = Volatile.Read(ref _options)?.Suppression;
                var monitor = Volatile.Read(ref _options)?.Monitor;
                if (inputBuffer is null || outputProvider is null || rnnoise is null || suppression is null)
                {
                    return;
                }

                if (inputBuffer.Count < FrameSize)
                {
                    _inputReady.WaitOne(10);
                    continue;
                }

                if (inputBuffer.Read(input) != FrameSize)
                {
                    continue;
                }

                var started = Stopwatch.GetTimestamp();

                // Echo first: the reference describes the raw sound in the room, so
                // subtracting it before anything else keeps the filter's job linear.
                var echo = Volatile.Read(ref _options)?.Echo;
                var referenceBuffer = Volatile.Read(ref _referenceBuffer);
                var echoEnabled = echo?.Enabled == true && referenceBuffer is not null;
                if (echoEnabled)
                {
                    // Trim any backlog: a reference that lags behind describes audio
                    // older than the echo it has to cancel, and the filter cannot
                    // reach backwards in time.
                    var backlog = referenceBuffer!.Count;
                    if (backlog > FrameSize * 8)
                    {
                        referenceBuffer.Discard(backlog - (FrameSize * 2));
                    }

                    if (referenceBuffer.Count >= FrameSize)
                    {
                        referenceBuffer.Read(referenceFrame);
                    }
                    else
                    {
                        // Nothing playing means no echo to cancel.
                        referenceFrame.AsSpan().Clear();
                    }
                }

                echoCanceller.Process(input, referenceFrame, echoEnabled, echo?.Strength ?? 0f);

                // Calibration and auto-tuning look at the microphone itself, before the boost
                // they are about to choose.
                input.AsSpan().CopyTo(rawFrame);
                AudioMath.ApplyGainAndClamp(input, suppression.InputGain);
                var inputPeak = AudioMath.Peak(input);
                var inputRms = AudioMath.Rms(input);

                if (suppression.HighPassEnabled)
                {
                    highPass.SetFrequency(suppression.HighPassFrequency);
                    highPass.Process(input);
                }
                else
                {
                    highPass.Reset();
                }

                var shout = suppression.ShoutGuard ?? ShoutGuardOptions.Disabled;
                shoutGuard.Analyze(input, shout.ThresholdDb, shout.Enabled);

                dryDelay.Process(input, delayedDry);
                studioDryDelay.Process(input, studioDelayedDry);

                // RNNoise always runs: its speech probability drives the gate, auto-tuning
                // and the meters, also while Studio Voice does the cleaning.
                var voiceProbability = rnnoise.Process(input, wet);
                var dry = delayedDry;
                var gateProbability = voiceProbability;

                // What keeps the gate open: Studio Voice's own confidence, which lines up
                // with the audio at the gate. RNNoise has heard the same moment 40 to 50 ms
                // earlier, so its probability is what opens the gate before a word arrives.
                var confirmProbability = voiceProbability;
                var earlyProbability = 0f;
                var studioWanted = suppression.StudioVoice && suppression.Enabled;
                var studioActive = false;

                // Judge the last frame: did it take longer than its 10 ms, did the output
                // run dry? Too often with Maximum, and Balanced stands in for a while.
                var underruns = outputProvider.UnderrunSamples;
                var effectiveModel = studioGovernor.Observe(
                    suppression.StudioModel,
                    _studio.ActiveModel,
                    _studio.IsSwitching,
                    lastLoad,
                    underruns > lastUnderruns,
                    studioWanted && suppression.StudioAutoStepDown);
                lastUnderruns = underruns;
                _studioSteppedDown = studioGovernor.SteppedDown;
                if (studioWanted && effectiveModel != studioRequested)
                {
                    _studio.Request(effectiveModel);
                    studioRequested = effectiveModel;
                }
                else if (!studioWanted)
                {
                    studioRequested = null;
                }

                if (studioWanted)
                {
                    if (studioNeedsReset)
                    {
                        _studio.Reset();
                        studioWatchdog.Reset();
                        studioNeedsReset = false;
                    }

                    // Process also picks up a model that just finished loading, so it runs
                    // even before any model is active; it reports whether one cleaned.
                    studioActive = _studio.Process(input, studioWet);
                    if (studioActive)
                    {
                        dry = studioDelayedDry;

                        // Both lines are delayed by the same amount, so this compares a
                        // frame with exactly what the model made of it.
                        if (!_studio.IsSwitching &&
                            studioWatchdog.Observe(AudioMath.Rms(studioDelayedDry), AudioMath.Rms(studioWet), voiceProbability))
                        {
                            // The model stopped cleaning: start it fresh, as switching it off and on does.
                            _studio.Reset();
                            Interlocked.Increment(ref _studioResets);
                        }

                        // RNNoise mistakes about one key click in five for speech; Studio
                        // Voice almost never does. The gate opens only when both hear a
                        // voice, so typing stays silent.
                        gateProbability = MathF.Min(voiceProbability, _studio.SpeechConfidence);
                        confirmProbability = _studio.SpeechConfidence;
                        earlyProbability = voiceProbability;
                    }
                }
                else
                {
                    studioNeedsReset = true;
                }

                if (studioActive != studioPriority)
                {
                    // Studio Voice runs a heavier model; a higher priority keeps its frames
                    // on time, and a deeper output reserve absorbs the ones that are late.
                    Thread.CurrentThread.Priority = studioActive ? ThreadPriority.Highest : ThreadPriority.AboveNormal;
                    outputProvider.SetTargetBufferedSamples(
                        SteadyOutputTargetSamples + (studioActive ? StudioExtraOutputSamples : 0));
                    studioPriority = studioActive;
                }

                tracker.Process(rawFrame, voiceProbability, shoutGuard.IsEngaged);

                // Gentle and Balanced mix some of the untouched signal back in. Studio Voice
                // does all the cleaning; with room tone on, the untouched signal comes back
                // 20 dB down, so the background is a faint room instead of dead silence and
                // the voice keeps the detail full removal shaves off.
                var wetMix = suppression.Enabled ? suppression.WetMix : 0f;
                if (dry == studioDelayedDry)
                {
                    wetMix = suppression.StudioRoomTone ? 1f - StudioRoomToneGain : 1f;
                    studioWet.AsSpan().CopyTo(wet);
                }

                AudioMath.Mix(
                    dry,
                    wet,
                    mixed,
                    wetMix);

                // The cleaned voice, before any gate, is what the calibration learns your
                // voice from and what the speaker check compares with it.
                Volatile.Read(ref _calibration)?.Write(rawFrame, mixed, voiceProbability);
                var speaker = Volatile.Read(ref _speaker);
                var onlyMyVoice = suppression.Enabled && suppression.OnlyMyVoice && speaker is { IsEnabled: true };
                if (onlyMyVoice)
                {
                    speaker!.Push(mixed, gateProbability);
                }
                voiceGate.Process(
                    mixed,
                    earlyProbability,
                    confirmProbability,
                    suppression.VoiceThreshold,
                    suppression.VoiceHoldMilliseconds,
                    suppression.Enabled && suppression.VoiceGateEnabled,
                    studioActive && suppression.StudioRoomTone ? VoiceGate.RoomToneFloorGain : VoiceGate.DefaultFloorGain);
                speakerGate.Process(
                    mixed,
                    onlyMyVoice ? speaker!.Similarity : float.NaN,
                    suppression.SpeakerStrictness,
                    onlyMyVoice);
                Volatile.Write(ref _speakerBlocking, speakerGate.IsBlocking ? 1 : 0);
                var voice = suppression.Character ?? VoiceCharacterOptions.Disabled;
                character.Process(
                    mixed,
                    voice.Warmth,
                    voice.Proximity,
                    voice.Smoothness,
                    voice.Compression,
                    voice.Saturation,
                    voice.Enabled);
                // With Studio Voice the stricter of the two models decides what counts as
                // speech, so room noise can never push the level up.
                autoGain.Process(
                    mixed,
                    gateProbability,
                    suppression.AutoGainTargetDb,
                    suppression.AutoGainEnabled);

                // Nothing in front of the limiter may cut off peaks: the limiter turns them
                // down cleanly. The clamp behind it only matters when the limiter is off.
                AudioMath.ApplyGain(mixed, suppression.OutputGain);
                shoutGuard.Apply(mixed, shout.Mode, shout.Enabled);
                limiter.Process(mixed, suppression.LimiterEnabled);
                AudioMath.Clamp(mixed);
                if (suppression.IsMuted)
                {
                    mixed.AsSpan().Clear();
                }
                Volatile.Read(ref _clip)?.Write(mixed);

                // The "before" side: same moment, same boost, no RNNoise. Mute still means silence.
                Volatile.Read(ref _rawClip)?.Write(suppression.IsMuted ? mixed : dry);

                // How much RNNoise actually removed, measured before and after the model.
                var dryRms = AudioMath.Rms(dry);
                var wetRms = AudioMath.Rms(wet);
                if (dryRms > 0.0015f && suppression.Enabled)
                {
                    var reduction = 20f * MathF.Log10(dryRms / MathF.Max(wetRms, 1e-6f));
                    smoothedReduction = (smoothedReduction * 0.9f) + (Math.Clamp(reduction, 0f, 60f) * 0.1f);
                }
                else
                {
                    smoothedReduction *= 0.9f;
                }

                var monitorProvider = Volatile.Read(ref _monitorProvider);
                if (monitorProvider is not null)
                {
                    var volume = monitor?.Volume ?? 0f;
                    mixed.AsSpan().CopyTo(monitorFrame);
                    if (volume < 0.999f)
                    {
                        AudioMath.ApplyGainAndClamp(monitorFrame, volume);
                    }

                    monitorProvider.Write(monitorFrame);
                }

                var target = outputProvider.TargetBufferedSamples;
                var buffered = outputProvider.BufferedSamples;
                var correction = buffered < target - FrameSize
                    ? 1
                    : buffered > target + FrameSize
                        ? -1
                        : 0;
                var outputLength = DriftCorrector.Process(mixed, driftOutput, correction);
                outputProvider.Write(driftOutput.AsSpan(0, outputLength));

                var outputPeak = AudioMath.Peak(mixed);
                var elapsedSeconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
                var currentLoad = (float)(elapsedSeconds / (FrameSize / (double)SampleRate));
                lastLoad = currentLoad;
                smoothedLoad = (smoothedLoad * 0.95f) + (currentLoad * 0.05f);
                Volatile.Write(ref _inputPeak, inputPeak);
                Volatile.Write(ref _outputPeak, outputPeak);
                Volatile.Write(ref _inputRms, inputRms);
                Volatile.Write(ref _outputRms, AudioMath.Rms(mixed));
                Volatile.Write(ref _voiceProbability, voiceProbability);
                Volatile.Write(ref _processingLoad, smoothedLoad);
                Volatile.Write(ref _noiseReductionDb, smoothedReduction);
                Volatile.Write(ref _limiterReductionDb, limiter.GainReductionDb);
                Volatile.Write(ref _autoGainDb, autoGain.CurrentGainDb);
                Volatile.Write(ref _echoReductionDb, echoCanceller.ErleDb);
                Volatile.Write(ref _compressorReductionDb, character.CompressorReductionDb);
                Volatile.Write(ref _shoutGuardEngaged, shoutGuard.IsEngaged ? 1 : 0);
                Volatile.Write(ref _shoutGuardTriggers, shoutGuard.TriggerCount);
                Volatile.Write(ref _trackedSpeechDb, tracker.SpeechLevelDb);
                Volatile.Write(ref _trackedNoiseDb, tracker.NoiseFloorDb);
                Volatile.Write(ref _trackedQuietProbability, tracker.QuietProbabilityP95);
                Volatile.Write(ref _trackedSpeechFrames, tracker.SpeechFrames);
                _session.Add(voiceProbability, suppression.IsMuted, smoothedReduction, limiter.GainReductionDb, inputPeak);
                Scope.Push(outputPeak);
            }
        }
        catch (Exception exception)
        {
            HandleFault(exception, generation);
        }
    }

    private void OnCaptureDataAvailable(object? sender, WaveInEventArgs eventArgs)
    {
        var generation = Volatile.Read(ref _generation);
        if (!ReferenceEquals(sender, _capture) || generation != Volatile.Read(ref _generation))
        {
            return;
        }

        var buffer = _inputBuffer;
        if (buffer is null || eventArgs.BytesRecorded <= 0)
        {
            return;
        }

        var usableBytes = eventArgs.BytesRecorded - (eventArgs.BytesRecorded % sizeof(float));
        var samples = MemoryMarshal.Cast<byte, float>(eventArgs.Buffer.AsSpan(0, usableBytes));
        buffer.Write(samples);
        _inputReady.Set();
    }

    /// <summary>Downmixes the loopback to the mono 48 kHz the canceller expects.</summary>
    private void OnReferenceDataAvailable(object? sender, WaveInEventArgs eventArgs)
    {
        if (!ReferenceEquals(sender, _referenceCapture))
        {
            return;
        }

        var buffer = Volatile.Read(ref _referenceBuffer);
        if (buffer is null || eventArgs.BytesRecorded <= 0)
        {
            return;
        }

        var channels = _referenceChannels;
        var bytesPerSample = _referenceBytesPerSample;
        var frames = eventArgs.BytesRecorded / (bytesPerSample * channels);
        if (frames <= 0)
        {
            return;
        }

        if (_referenceScratch.Length < frames)
        {
            _referenceScratch = new float[frames * 2];
        }

        var source = eventArgs.Buffer.AsSpan(0, frames * bytesPerSample * channels);
        if (_referenceEncoding == WaveFormatEncoding.IeeeFloat)
        {
            var samples = MemoryMarshal.Cast<byte, float>(source);
            for (var frame = 0; frame < frames; frame++)
            {
                var sum = 0f;
                for (var channel = 0; channel < channels; channel++)
                {
                    sum += samples[(frame * channels) + channel];
                }

                _referenceScratch[frame] = sum / channels;
            }
        }
        else
        {
            var samples = MemoryMarshal.Cast<byte, short>(source);
            for (var frame = 0; frame < frames; frame++)
            {
                var sum = 0f;
                for (var channel = 0; channel < channels; channel++)
                {
                    sum += samples[(frame * channels) + channel] / 32_768f;
                }

                _referenceScratch[frame] = sum / channels;
            }
        }

        buffer.Write(_referenceScratch.AsSpan(0, frames));
    }

    private void OnReferenceStopped(object? sender, StoppedEventArgs eventArgs)
    {
        if (!ReferenceEquals(sender, _referenceCapture))
        {
            return;
        }

        // Losing the reference costs echo cancellation, never the microphone itself.
        Volatile.Write(ref _referenceBuffer, null);
        if (eventArgs.Exception is not null &&
            _state is AudioEngineState.Running or AudioEngineState.Starting)
        {
            Raise(EchoFaulted, eventArgs.Exception);
        }
    }

    private void OnCaptureStopped(object? sender, StoppedEventArgs eventArgs)
    {
        var generation = Volatile.Read(ref _generation);
        if (ReferenceEquals(sender, _capture) &&
            _state is AudioEngineState.Running or AudioEngineState.Starting)
        {
            HandleFault(
                eventArgs.Exception ?? new InvalidOperationException("The microphone stopped unexpectedly."),
                generation);
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs eventArgs)
    {
        var generation = Volatile.Read(ref _generation);
        if (ReferenceEquals(sender, _render) &&
            _state is AudioEngineState.Running or AudioEngineState.Starting)
        {
            HandleFault(
                eventArgs.Exception ?? new InvalidOperationException("The audio output stopped unexpectedly."),
                generation);
        }
    }

    private void OnMonitorPlaybackStopped(object? sender, StoppedEventArgs eventArgs)
    {
        if (!ReferenceEquals(sender, _monitorRender))
        {
            return;
        }

        Volatile.Write(ref _monitorProvider, null);
        if (eventArgs.Exception is not null &&
            _state is AudioEngineState.Running or AudioEngineState.Starting)
        {
            RaiseMonitorFaulted(eventArgs.Exception);
        }
    }

    private void HandleFault(Exception exception, long generation)
    {
        if (generation != Volatile.Read(ref _generation) ||
            _state is not (AudioEngineState.Starting or AudioEngineState.Running) ||
            Volatile.Read(ref _disposed) != 0 ||
            Interlocked.CompareExchange(ref _pendingFault, exception, null) is not null ||
            Interlocked.CompareExchange(ref _faultHandling, 1, 0) != 0)
        {
            return;
        }

        lock (_faultTaskSync)
        {
            if (generation == Volatile.Read(ref _generation) &&
                _state is AudioEngineState.Starting or AudioEngineState.Running &&
                Volatile.Read(ref _disposed) == 0)
            {
                _faultTask = Task.Run(() => ProcessFaultAsync(generation));
            }
        }
    }

    private async Task ProcessFaultAsync(long generation)
    {
        try
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (generation != Volatile.Read(ref _generation) ||
                    _state is not (AudioEngineState.Starting or AudioEngineState.Running))
                {
                    return;
                }

                var original = Volatile.Read(ref _pendingFault)
                    ?? new InvalidOperationException("The realtime audio pipeline stopped unexpectedly.");
                var cleanupException = await Task.Run(CleanupCore).ConfigureAwait(false);
                SetState(AudioEngineState.Faulted);
                RaiseFaulted(cleanupException is null
                    ? original
                    : new AggregateException(
                        "The realtime audio pipeline failed and could not be fully cleaned up.",
                        original,
                        cleanupException));
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }
        catch (ObjectDisposedException)
        {
            // The application is already shutting down.
        }
    }

    private void ThrowIfFaultedDuringStart()
    {
        var fault = Volatile.Read(ref _pendingFault);
        if (fault is not null)
        {
            throw new InvalidOperationException("The audio pipeline failed while starting.", fault);
        }
    }

    private Exception? CleanupCore()
    {
        List<Exception>? errors = null;
        void TryCleanup(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                (errors ??= []).Add(exception);
            }
        }

        var outputProvider = _outputProvider;
        if (outputProvider is not null)
        {
            TryCleanup(() => outputProvider.SetLive(false));
        }

        TryCleanup(StopMonitorCore);
        TryCleanup(StopReferenceCore);

        var capture = _capture;
        _capture = null;
        if (capture is not null)
        {
            TryCleanup(() => capture.DataAvailable -= OnCaptureDataAvailable);
            TryCleanup(() => capture.RecordingStopped -= OnCaptureStopped);
            TryCleanup(capture.Dispose);
        }

        var render = _render;
        _render = null;
        if (render is not null)
        {
            TryCleanup(() => render.PlaybackStopped -= OnPlaybackStopped);
            TryCleanup(render.Dispose);
        }

        var processorCancellation = _processorCancellation;
        if (processorCancellation is not null)
        {
            TryCleanup(processorCancellation.Cancel);
        }

        TryCleanup(() => _inputReady.Set());
        var processorThread = _processorThread;
        var processorStopped = processorThread is null || !processorThread.IsAlive;
        if (!processorStopped)
        {
            if (processorThread == Thread.CurrentThread)
            {
                (errors ??= []).Add(
                    new InvalidOperationException("The RNNoise thread cannot clean up itself."));
            }
            else
            {
                try
                {
                    processorStopped = processorThread!.Join(TimeSpan.FromSeconds(2));
                }
                catch (Exception exception)
                {
                    (errors ??= []).Add(exception);
                }

                if (!processorStopped)
                {
                    (errors ??= []).Add(
                        new TimeoutException("The RNNoise thread did not stop within two seconds."));
                }
            }
        }

        var inputDevice = _inputDevice;
        _inputDevice = null;
        if (inputDevice is not null)
        {
            TryCleanup(inputDevice.Dispose);
        }

        var outputDevice = _outputDevice;
        _outputDevice = null;
        if (outputDevice is not null)
        {
            TryCleanup(outputDevice.Dispose);
        }

        var enumerator = _enumerator;
        _enumerator = null;
        if (enumerator is not null)
        {
            TryCleanup(enumerator.Dispose);
        }

        if (processorStopped)
        {
            _processorThread = null;
            _processorCancellation = null;
            if (processorCancellation is not null)
            {
                TryCleanup(processorCancellation.Dispose);
            }

            var rnnoise = _rnnoise;
            _rnnoise = null;
            if (rnnoise is not null)
            {
                TryCleanup(rnnoise.Dispose);
            }

            _inputBuffer = null;
            _outputProvider = null;
            Volatile.Write(ref _options, null);
        }

        Volatile.Write(ref _inputPeak, 0f);
        Volatile.Write(ref _outputPeak, 0f);
        Volatile.Write(ref _inputRms, 0f);
        Volatile.Write(ref _outputRms, 0f);
        Volatile.Write(ref _voiceProbability, 0f);
        Volatile.Write(ref _processingLoad, 0f);
        Volatile.Write(ref _noiseReductionDb, 0f);
        Volatile.Write(ref _limiterReductionDb, 0f);
        Volatile.Write(ref _autoGainDb, 0f);
        Volatile.Write(ref _echoReductionDb, 0f);
        Volatile.Write(ref _compressorReductionDb, 0f);
        Volatile.Write(ref _shoutGuardEngaged, 0);
        Volatile.Write(ref _shoutGuardTriggers, 0L);
        Volatile.Write(ref _trackedSpeechDb, -100f);
        Volatile.Write(ref _trackedNoiseDb, -100f);
        Volatile.Write(ref _trackedQuietProbability, 0f);
        Volatile.Write(ref _trackedSpeechFrames, 0L);

        return errors switch
        {
            null or { Count: 0 } => null,
            { Count: 1 } => errors[0],
            _ => new AggregateException("Not all audio resources could be cleaned up.", errors)
        };
    }

    private static MMDevice ResolveDevice(MMDeviceEnumerator enumerator, string? id, DataFlow flow)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            return enumerator.GetDevice(id);
        }

        if (enumerator.HasDefaultAudioEndpoint(flow, Role.Communications))
        {
            return enumerator.GetDefaultAudioEndpoint(flow, Role.Communications);
        }

        return enumerator.GetDefaultAudioEndpoint(flow, Role.Console);
    }

    private void SetState(AudioEngineState state)
    {
        _state = state;
        var handlers = StateChanged;
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<AudioEngineState> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, state);
            }
            catch
            {
                // A UI/event subscriber must never take down the audio lifecycle.
            }
        }
    }

    private void RaiseFaulted(Exception exception) => Raise(Faulted, exception);

    private void RaiseMonitorFaulted(Exception exception) => Raise(MonitorFaulted, exception);

    private void Raise(EventHandler<Exception>? handlers, Exception exception)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<Exception> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, exception);
            }
            catch
            {
                // Fault reporting must remain isolated from the realtime engine.
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Exception? disposeException = null;
        try
        {
            await StopAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            disposeException = exception;
        }

        _studio.Dispose();
        Interlocked.Exchange(ref _speaker, null)?.Dispose();

        Task? faultTask;
        lock (_faultTaskSync)
        {
            faultTask = _faultTask;
        }

        if (faultTask is not null)
        {
            try
            {
                await faultTask.ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                disposeException = disposeException is null
                    ? exception
                    : new AggregateException(disposeException, exception);
            }
        }

        if (_processorThread is not { IsAlive: true })
        {
            var finalCleanupException = await Task.Run(CleanupCore, CancellationToken.None)
                .ConfigureAwait(false);
            if (finalCleanupException is not null)
            {
                disposeException = disposeException is null
                    ? finalCleanupException
                    : new AggregateException(disposeException, finalCleanupException);
            }

            _inputReady.Dispose();
            _lifecycleGate.Dispose();
        }
        else
        {
            var processorThread = _processorThread;
            _ = Task.Run(() => FinalizeAfterProcessorExit(processorThread));
        }

        if (disposeException is not null)
        {
            ExceptionDispatchInfo.Capture(disposeException).Throw();
        }
    }

    private void FinalizeAfterProcessorExit(Thread processorThread)
    {
        try
        {
            processorThread.Join();
            _ = CleanupCore();
        }
        catch
        {
            // The process can still terminate; all immediately releasable resources were already cleaned.
        }
        finally
        {
            try
            {
                _inputReady.Dispose();
            }
            catch (ObjectDisposedException)
            {
            }

            try
            {
                _lifecycleGate.Dispose();
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }
}
