using Microsoft.ML.OnnxRuntime;
using Muted.Audio.Windows.Speech;
using Muted.Core.Speech;

namespace Muted.Audio.Windows.Meeting;

/// <summary>
/// VoxLock by Arbaz Siddiqui on ONNX Runtime. Three files: one turns the voice sample into
/// features, one works out everything that depends only on that voice, and the big one runs
/// on every chunk. See native/voxlock for how they are made.
/// </summary>
internal sealed class VoxLock : IVoiceIsolator
{
    private const int Hop = 128;
    private const int Window = 512;
    private const int FramesPerChunk = IVoiceIsolator.ChunkOutput / Hop;
    private const int StateSize = 6 * 32 * 256;

    // Four overlapping Hann windows, applied twice, add up to 1.5. The model's own output
    // gain is -0.5, and 0.933 (-0.6 dB) brings the voice back to the level it went in at.
    private const float OutputGain = -0.5f / 1.5f * 0.933f;

    private static readonly long[] StateShape = [6, 32, 256];
    private static readonly string[] OutputNames = ["frames", "h_out", "c_out"];

    private readonly InferenceSession _learn;
    private readonly InferenceSession _voice;
    private readonly InferenceSession _chunk;
    private readonly RunOptions _runOptions = new();
    private readonly string[] _inputNames;
    private readonly OrtValue[] _inputs;
    private readonly float[] _sound = new float[IVoiceIsolator.ChunkInput];
    private readonly float[] _frames = new float[FramesPerChunk * Window];
    private readonly float[] _overlap = new float[IVoiceIsolator.ChunkOutput + Window];
    private readonly OrtValue _soundValue;
    private readonly OrtValue _framesValue;

    // Two copies of the model's memory: one is read while the other is written.
    private readonly float[][] _memory = [new float[StateSize], new float[StateSize], new float[StateSize], new float[StateSize]];
    private readonly OrtValue[] _memoryValues;
    private readonly List<IDisposable> _learned = [];
    private int _current;

    public VoxLock()
    {
        // One thread does it on a fast processor; the second keeps a slower one on time.
        var threads = Environment.ProcessorCount >= 4 ? 2 : 1;
        _learn = SpeechModels.Open(SpeechModels.VoxLockLearnFileName, 1);
        _voice = SpeechModels.Open(SpeechModels.VoxLockVoiceFileName, 1);
        _chunk = SpeechModels.Open(SpeechModels.VoxLockChunkFileName, threads);
        _soundValue = OrtValue.CreateTensorValueFromMemory(_sound, [1, _sound.Length]);
        _framesValue = OrtValue.CreateTensorValueFromMemory(_frames, [1, FramesPerChunk, Window]);
        _memoryValues = _memory.Select(memory => OrtValue.CreateTensorValueFromMemory(memory, StateShape)).ToArray();
        _inputNames = ["wav", "h", "c", .. _chunk.InputNames.Except(["wav", "h", "c"])];
        _inputs = new OrtValue[_inputNames.Length];
        _inputs[0] = _soundValue;
    }

    public void Learn(ReadOnlySpan<float> sample16k)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(sample16k.Length, VoiceSample.Length);
        ForgetVoice();
        using var sample = OrtValue.CreateTensorValueFromMemory(sample16k.ToArray(), [1, sample16k.Length]);
        var features = _learn.Run(_runOptions, ["enroll"], [sample], _learn.OutputNames);
        _learned.Add(features);
        var byName = _learn.OutputNames.Zip(features).ToDictionary(pair => pair.First, pair => pair.Second);
        var voice = _voice.Run(_runOptions, _voice.InputNames, _voice.InputNames.Select(name => byName[name]).ToArray(), _voice.OutputNames);
        _learned.Add(voice);
        foreach (var (name, value) in _voice.OutputNames.Zip(voice))
        {
            byName[name] = value;
        }

        for (var index = 3; index < _inputNames.Length; index++)
        {
            _inputs[index] = byName[_inputNames[index]];
        }

        Restart();
    }

    public void Restart()
    {
        foreach (var memory in _memory)
        {
            Array.Clear(memory);
        }

        Array.Clear(_overlap);
        _current = 0;
    }

    public void Process(ReadOnlySpan<float> input, Span<float> output)
    {
        if (_learned.Count == 0)
        {
            throw new InvalidOperationException("VoxLock has not learned a voice yet.");
        }

        input.CopyTo(_sound);
        var next = 1 - _current;
        _inputs[1] = _memoryValues[_current];
        _inputs[2] = _memoryValues[2 + _current];
        _chunk.Run(_runOptions, _inputNames, _inputs, OutputNames, [_framesValue, _memoryValues[next], _memoryValues[2 + next]]);
        _current = next;
        for (var frame = 0; frame < FramesPerChunk; frame++)
        {
            for (var index = 0; index < Window; index++)
            {
                _overlap[(frame * Hop) + index] += _frames[(frame * Window) + index];
            }
        }

        for (var index = 0; index < IVoiceIsolator.ChunkOutput; index++)
        {
            output[index] = _overlap[index] * OutputGain;
        }

        _overlap.AsSpan(IVoiceIsolator.ChunkOutput).CopyTo(_overlap);
        _overlap.AsSpan(Window).Clear();
    }

    private void ForgetVoice()
    {
        foreach (var value in _learned)
        {
            value.Dispose();
        }

        _learned.Clear();
    }

    public void Dispose()
    {
        ForgetVoice();
        _soundValue.Dispose();
        _framesValue.Dispose();
        foreach (var value in _memoryValues)
        {
            value.Dispose();
        }

        _chunk.Dispose();
        _voice.Dispose();
        _learn.Dispose();
        _runOptions.Dispose();
    }
}
