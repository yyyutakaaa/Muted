using System.Diagnostics;
using Muted.Core.Audio;
using Muted.Core.Dsp;
using Muted.Core.Speech;

namespace Muted.Audio.Windows.Meeting;

/// <summary>
/// The Meeting mode's extra step behind Maximum: takes one other person in the room out of
/// the sound. Everything comes out <see cref="DelaySamples"/> later than it went in, whether
/// the isolation is working or not, so the sound never jumps.
/// </summary>
/// <remarks>
/// The isolation is far too heavy for the audio thread. A worker thread does it, 40 ms of
/// sound at a time, and has 40 ms to do so. A chunk that is late is not waited for: you hear
/// the sound without the isolation until it has caught up, and when that keeps happening the
/// mode gives up and leaves the PC alone. Any thread may call <see cref="Configure"/>; only
/// the audio thread calls <see cref="Restart"/> and <see cref="Process"/>.
/// </remarks>
internal sealed class MeetingVoice : IDisposable
{
    public const int DelayFrames = 10;
    public const int DelaySamples = DelayFrames * Frame;

    private const int Frame = VoiceSplicer.FrameSize;
    private const int Frame16k = Frame / Downsampler.Factor;
    private const int FramesPerChunk = IVoiceIsolator.ChunkOutput / Frame16k;
    private const int Slots = 4;

    // What the isolation hears: Maximum's output with the untouched sound 12 dB lower. That
    // keeps the bits of your voice that Maximum shaved off while someone else was talking.
    private const float CleanedShare = 0.749f;
    private const float UntouchedShare = 0.251f;

    // Sample k of the 16 kHz stream is the sound at 48 kHz position 3k - 29: the filter that
    // makes it is 63 samples long.
    private const int DownsamplerOffset = 29;

    // Chunk c starts at 16 kHz sample 640c - 64. That way its last sample arrives exactly at
    // the end of a frame, and it is first heard four frames later.
    private const int ChunkLead = 64;
    private const int FirstPostFrame = 5;
    private const int FirstHeardFrame = 9;

    // The isolation needs a moment to settle after a start: 400 ms.
    private const int WarmupChunks = 10;
    private const float FadeStep = 1f / (Frame * 10);
    private const int LateFade = 144;
    private const float LateDecay = 0.99f;
    private const float TooManyLate = 8f;

    /// <summary>A chunk that takes longer than this on an idle PC will not keep up in a call.</summary>
    internal const double SlowestChunkMilliseconds = 30;

    private readonly Func<IVoiceIsolator> _factory;
    private readonly bool _inline;
    private readonly object _workerLock = new();
    private Thread? _worker;
    private readonly AutoResetEvent _wake = new(false);
    private readonly CancellationTokenSource _stop = new();

    // Set by any thread, read by the worker.
    private VoiceSample? _sample;
    private volatile bool _enabled;
    private volatile int _request;

    // Set by the worker, read by anyone.
    private volatile bool _ready;
    private volatile bool _tooSlow;
    private volatile string? _error;
    private long _late;

    // Between the audio thread and the worker: numbered chunks in a few fixed slots.
    private readonly float[][] _chunkIn = Enumerable.Range(0, Slots).Select(_ => new float[IVoiceIsolator.ChunkInput]).ToArray();
    private readonly float[][] _chunkOut = Enumerable.Range(0, Slots).Select(_ => new float[IVoiceIsolator.ChunkOutput]).ToArray();
    private readonly bool[] _chunkStarts = new bool[Slots];
    private readonly long[] _chunkDone = new long[Slots];
    private long _posted = -1;

    // Worker only.
    private IVoiceIsolator? _isolator;
    private int _handledRequest;
    private long _next;
    private readonly float[] _job = new float[IVoiceIsolator.ChunkInput];
    private readonly float[] _result = new float[IVoiceIsolator.ChunkOutput];

    // Audio thread only.
    private readonly SecondVoiceSwitch _switch = new();
    private readonly VoiceSplicer _splicer = new();
    private readonly Downsampler _downsampler = new();
    private readonly SampleDelayLine _dryDelay = new(DelaySamples);
    private readonly float[] _mix = new float[Frame];
    private readonly float[] _small = new float[Frame16k + 1];
    private readonly float[] _heard16k = new float[IVoiceIsolator.ChunkInput];
    private readonly float[] _top = new float[DelaySamples + Frame + VoiceSplicer.Reach];
    private readonly float[] _voice = new float[VoiceSplicer.VoiceSamples];
    private readonly float[] _spliced = new float[Frame];
    private long _frame;
    private long _firstChunk;
    private long _startChunk = -1;
    private int _goodChunks;
    private float _weight;
    private float _lateScore;
    private float _topPower;
    private float _splicedPower;
    private volatile bool _removing;

    /// <param name="factory">Makes the model; tests pass their own.</param>
    /// <param name="inline">Does all the work on the calling thread, for tests and offline runs.</param>
    public MeetingVoice(Func<IVoiceIsolator>? factory = null, bool inline = false)
    {
        _factory = factory ?? (() => new VoxLock());
        _inline = inline;
        Array.Fill(_chunkDone, -1);
    }

    /// <summary>True when the audio thread may send its sound through here.</summary>
    public bool IsReady => _ready;

    /// <summary>Why the model could not load, if it could not.</summary>
    public string? Error => _error;

    /// <summary>How many chunks came too late.</summary>
    public long LateChunks => Interlocked.Read(ref _late);

    public MeetingStatus Status =>
        !_enabled ? MeetingStatus.Off
        : Volatile.Read(ref _sample) is null ? MeetingStatus.NeedsVoice
        : _error is not null ? MeetingStatus.Unavailable
        : _tooSlow ? MeetingStatus.TooSlow
        : !_ready ? MeetingStatus.Loading
        : _removing ? MeetingStatus.Removing
        : MeetingStatus.Listening;

    /// <summary>Switches the mode on with a voice sample, or off, which also frees its memory.</summary>
    public void Configure(bool enabled, VoiceSample? sample)
    {
        if (_enabled == enabled && ReferenceEquals(Volatile.Read(ref _sample), sample))
        {
            return;
        }

        // Asking again is also how a PC that was too slow gets another chance.
        _ready = false;
        _tooSlow = false;
        _error = null;
        Volatile.Write(ref _sample, sample);
        _enabled = enabled;
        Interlocked.Increment(ref _request);
        if (_inline)
        {
            Prepare();
            return;
        }

        StartWorker();
        _wake.Set();
    }

    private void StartWorker()
    {
        lock (_workerLock)
        {
            if (_worker is not null || !_enabled || _stop.IsCancellationRequested)
            {
                return;
            }

            _worker = new Thread(Work)
            {
                IsBackground = true,
                Name = "Muted meeting voice",
                Priority = ThreadPriority.AboveNormal
            };
            _worker.Start();
        }
    }

    /// <summary>Starts with an empty history, when the sound begins to come through here.</summary>
    public void Restart()
    {
        _switch.Reset();
        _splicer.Reset();
        _downsampler.Reset();
        _dryDelay.Reset();
        Array.Clear(_heard16k);
        Array.Clear(_top);

        // Chunk numbers only ever go up, so a chunk from before can never pass for a new one.
        _firstChunk = Volatile.Read(ref _posted) + 1;
        _frame = 0;
        _startChunk = -1;
        _goodChunks = 0;
        _weight = 0f;
        _lateScore = 0f;
        _removing = false;
    }

    /// <summary>One 10 ms frame, in and out.</summary>
    /// <param name="dry">The untouched sound.</param>
    /// <param name="wet">The same moment, cleaned by Studio Voice.</param>
    /// <param name="similarity">How much the latest speech sounds like you, or NaN.</param>
    /// <param name="fresh">True on the first frame after a new comparison.</param>
    /// <param name="dryOut">The untouched sound, <see cref="DelaySamples"/> later.</param>
    /// <param name="wetOut">What to send: cleaned, and without the other voice.</param>
    /// <param name="toneOut">The room tone to put under it, which must not bring the other voice back.</param>
    public void Process(float[] dry, float[] wet, float similarity, bool fresh, float[] dryOut, float[] wetOut, float[] toneOut)
    {
        _dryDelay.Process(dry, dryOut);
        _top.AsSpan(Frame).CopyTo(_top);
        wet.CopyTo(_top, _top.Length - Frame);
        for (var index = 0; index < Frame; index++)
        {
            _mix[index] = (wet[index] * CleanedShare) + (dry[index] * UntouchedShare);
        }

        _downsampler.Process(_mix, _small);
        _heard16k.AsSpan(Frame16k).CopyTo(_heard16k);
        _small.AsSpan(0, Frame16k).CopyTo(_heard16k.AsSpan(_heard16k.Length - Frame16k));

        var removedDb = _goodChunks > WarmupChunks ? 10f * MathF.Log10((_topPower + 1e-9f) / (_splicedPower + 1e-9f)) : 0f;
        _switch.Observe(similarity, fresh, removedDb);
        if (_frame >= FirstPostFrame && (_frame - FirstPostFrame) % FramesPerChunk == 0)
        {
            Post(_firstChunk + ((_frame - FirstPostFrame) / FramesPerChunk));
        }

        var chunkIsNew = _frame >= FirstHeardFrame && (_frame - FirstHeardFrame) % FramesPerChunk == 0;
        var late = chunkIsNew && !Receive(_firstChunk + ((_frame - FirstHeardFrame) / FramesPerChunk));
        Mix(late, dryOut, wetOut, toneOut);
        _removing = _weight > 0f;
        _frame++;
    }

    private void Post(long chunk)
    {
        // Between chunks the worker keeps the model's memory; after a pause it starts fresh.
        if (!_switch.IsRunning)
        {
            _startChunk = -1;
            return;
        }

        var starts = _startChunk < 0;
        if (starts)
        {
            _startChunk = chunk;
        }

        var slot = (int)(chunk % Slots);
        _heard16k.CopyTo(_chunkIn[slot], 0);
        _chunkStarts[slot] = starts;
        Volatile.Write(ref _posted, chunk);
        if (_inline)
        {
            RunJobs();
        }
        else
        {
            _wake.Set();
        }
    }

    /// <summary>Checks the chunk this frame needs for the first time; false when it should have been there.</summary>
    private bool Receive(long chunk)
    {
        if (_startChunk < 0 || chunk < _startChunk)
        {
            _goodChunks = 0;
            return true;
        }

        _lateScore *= LateDecay;
        if (Volatile.Read(ref _chunkDone[chunk % Slots]) == chunk)
        {
            _goodChunks++;
            return true;
        }

        _goodChunks = 0;
        Interlocked.Increment(ref _late);
        if (++_lateScore > TooManyLate)
        {
            _tooSlow = true;
            _ready = false;
        }

        return false;
    }

    private void Mix(bool late, float[] dryOut, float[] wetOut, float[] toneOut)
    {
        var top = _top.AsSpan(0, Frame + (2 * VoiceSplicer.Reach));
        var plain = top.Slice(VoiceSplicer.Reach, Frame);
        if (_goodChunks == 0 && _weight <= 0f)
        {
            _splicer.Reset();
            _topPower = 0f;
            _splicedPower = 0f;
            plain.CopyTo(wetOut);
            dryOut.AsSpan().CopyTo(toneOut);
            return;
        }

        // The filters reach 96 samples back from the first sample of this frame. The first
        // 16 kHz sample in reach is one 48 kHz sample after that, every time.
        const int firstInReach = (VoiceSplicer.Reach - DownsamplerOffset) / 3;
        const int firstVoiceSample = VoiceSplicer.Reach - DownsamplerOffset - (firstInReach * 3);
        var position = (((_frame - DelayFrames) * Frame) / 3) - firstInReach;
        for (var index = 0; index < _voice.Length; index++)
        {
            _voice[index] = Isolated(position + index);
        }

        _splicer.Process(top, _voice, firstVoiceSample, _spliced);
        _topPower += (Power(plain) - _topPower) / 75f;
        _splicedPower += (Power(_spliced) - _splicedPower) / 75f;

        var audible = _switch.IsAudible && _goodChunks > WarmupChunks;
        for (var index = 0; index < Frame; index++)
        {
            _weight = late ? Math.Max(0f, _weight - (1f / LateFade))
                : audible ? Math.Min(1f, _weight + FadeStep)
                : Math.Max(0f, _weight - FadeStep);
            wetOut[index] = (plain[index] * (1f - _weight)) + (_spliced[index] * _weight);
            toneOut[index] = (dryOut[index] * (1f - _weight)) + (_spliced[index] * _weight);
        }
    }

    /// <summary>One isolated sample, counted like the 16 kHz stream; silence when it is not there.</summary>
    private float Isolated(long sample)
    {
        var shifted = sample + ChunkLead;
        if (shifted < 0)
        {
            return 0f;
        }

        var chunk = _firstChunk + (shifted / IVoiceIsolator.ChunkOutput);
        var slot = chunk % Slots;
        return Volatile.Read(ref _chunkDone[slot]) == chunk ? _chunkOut[slot][shifted % IVoiceIsolator.ChunkOutput] : 0f;
    }

    private static float Power(ReadOnlySpan<float> samples)
    {
        var rms = AudioMath.Rms(samples);
        return rms * rms;
    }

    private void Work()
    {
        while (!_stop.IsCancellationRequested)
        {
            _wake.WaitOne();
            Prepare();
            RunJobs();
        }
    }

    /// <summary>Loads the model and lets it learn the voice when that was asked for.</summary>
    private void Prepare()
    {
        var request = _request;
        if (request == _handledRequest)
        {
            return;
        }

        _handledRequest = request;
        var sample = Volatile.Read(ref _sample);
        try
        {
            if (!_enabled || sample is null)
            {
                _isolator?.Dispose();
                _isolator = null;
                return;
            }

            _isolator ??= _factory();
            _isolator.Learn(sample.Samples);
            if (!_inline && MillisecondsPerChunk(_isolator, sample.Samples) > SlowestChunkMilliseconds)
            {
                _tooSlow = true;
                return;
            }

            _isolator.Restart();
            _next = Volatile.Read(ref _posted) + 1;
            _ready = _request == request;
        }
        catch (Exception exception)
        {
            _error = exception.Message;
            Trace.TraceError("Meeting voice could not start: {0}", exception);
            _isolator?.Dispose();
            _isolator = null;
        }
    }

    /// <summary>The middle of a dozen runs, after a few to warm up.</summary>
    internal static double MillisecondsPerChunk(IVoiceIsolator isolator, ReadOnlySpan<float> sound)
    {
        var output = new float[IVoiceIsolator.ChunkOutput];
        var times = new double[16];
        for (var run = 0; run < times.Length; run++)
        {
            var started = Stopwatch.GetTimestamp();
            isolator.Process(sound.Slice(run * IVoiceIsolator.ChunkOutput, IVoiceIsolator.ChunkInput), output);
            times[run] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        return times[4..].Order().ElementAt(6);
    }

    private void RunJobs()
    {
        while (_ready && _isolator is { } isolator && !_stop.IsCancellationRequested)
        {
            var posted = Volatile.Read(ref _posted);
            if (_next > posted)
            {
                return;
            }

            var behind = posted - _next >= Slots - 1;
            if (behind)
            {
                _next = posted;
            }

            var chunk = _next++;
            var slot = (int)(chunk % Slots);
            _chunkIn[slot].CopyTo(_job, 0);
            var starts = _chunkStarts[slot];
            if (Volatile.Read(ref _posted) - chunk >= Slots)
            {
                continue;
            }

            try
            {
                if (starts || behind)
                {
                    isolator.Restart();
                }

                isolator.Process(_job, _result);
                _result.CopyTo(_chunkOut[slot], 0);
                Volatile.Write(ref _chunkDone[slot], chunk);
            }
            catch (Exception exception)
            {
                _ready = false;
                _error = exception.Message;
                Trace.TraceError("Meeting voice stopped: {0}", exception);
            }
        }
    }

    public void Dispose()
    {
        if (_stop.IsCancellationRequested)
        {
            return;
        }

        _ready = false;
        Thread? worker;
        lock (_workerLock)
        {
            _stop.Cancel();
            worker = _worker;
        }

        _wake.Set();
        if (worker?.Join(TimeSpan.FromSeconds(3)) ?? true)
        {
            _isolator?.Dispose();
            _wake.Dispose();
        }
    }
}
