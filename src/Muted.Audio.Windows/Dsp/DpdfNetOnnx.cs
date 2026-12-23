using System.Globalization;
using Microsoft.ML.OnnxRuntime;

namespace Muted.Audio.Windows.Dsp;

/// <summary>
/// DPDFNet on ONNX Runtime, for processors without AVX2. The streaming graph carries its
/// own state from frame to frame.
/// </summary>
internal sealed class DpdfNetOnnx : IDpdfNetRuntime
{
    private static readonly string[] InputNames = ["spec", "state_in"];
    private static readonly string[] OutputNames = ["spec_e", "state_out"];

    private readonly InferenceSession _session;
    private readonly RunOptions _runOptions = new();
    private readonly float[] _spectrum = new float[FrequencyValues];
    private readonly float[] _output = new float[FrequencyValues];
    private readonly float[][] _states;
    private readonly float[] _initialState;
    private readonly OrtValue[] _stateValues;
    private readonly OrtValue _spectrumValue;
    private readonly OrtValue _outputValue;
    private int _current;

    private const int FrequencyValues = IDpdfNetRuntime.FrequencyBins * 2;

    public DpdfNetOnnx(string modelPath)
    {
        _session = DenoiserSession.Open(modelPath);

        var metadata = _session.ModelMetadata?.CustomMetadataMap
            ?? throw new InvalidOperationException("The Studio Voice model is missing its metadata.");
        var stateSize = ReadInt(metadata, "state_size");
        var erbSize = ReadInt(metadata, "erb_norm_state_size");
        var specSize = ReadInt(metadata, "spec_norm_state_size");
        if (erbSize + specSize > stateSize)
        {
            throw new InvalidOperationException("The Studio Voice model states do not fit its state tensor.");
        }

        // The learned normalisation state is part of the trained model: starting from
        // zeros makes the first seconds sound wrong, so it comes from the metadata.
        _initialState = new float[stateSize];
        ReadFloats(metadata, "erb_norm_init").CopyTo(_initialState, 0);
        ReadFloats(metadata, "spec_norm_init").CopyTo(_initialState, erbSize);

        _states = [new float[stateSize], new float[stateSize]];
        _stateValues =
        [
            OrtValue.CreateTensorValueFromMemory(_states[0], [stateSize]),
            OrtValue.CreateTensorValueFromMemory(_states[1], [stateSize])
        ];
        _spectrumValue = OrtValue.CreateTensorValueFromMemory(_spectrum, [1, 1, IDpdfNetRuntime.FrequencyBins, 2]);
        _outputValue = OrtValue.CreateTensorValueFromMemory(_output, [1, 1, IDpdfNetRuntime.FrequencyBins, 2]);
        Reset();
    }

    public void Process(float[] spectrum, float[] output)
    {
        spectrum.CopyTo(_spectrum, 0);
        var next = 1 - _current;
        _session.Run(
            _runOptions,
            InputNames,
            [_spectrumValue, _stateValues[_current]],
            OutputNames,
            [_outputValue, _stateValues[next]]);
        _current = next;
        _output.CopyTo(output, 0);
    }

    public void Reset()
    {
        _current = 0;
        _initialState.CopyTo(_states[0], 0);
        _initialState.CopyTo(_states[1], 0);
    }

    public void Dispose()
    {
        _stateValues[0].Dispose();
        _stateValues[1].Dispose();
        _spectrumValue.Dispose();
        _outputValue.Dispose();
        _runOptions.Dispose();
        _session.Dispose();
    }

    private static int ReadInt(IDictionary<string, string> metadata, string key) =>
        metadata.TryGetValue(key, out var value) && int.TryParse(value, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"The Studio Voice model is missing metadata '{key}'.");

    private static float[] ReadFloats(IDictionary<string, string> metadata, string key) =>
        metadata.TryGetValue(key, out var value)
            ? value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(part => float.Parse(part, CultureInfo.InvariantCulture))
                .ToArray()
            : throw new InvalidOperationException($"The Studio Voice model is missing metadata '{key}'.");
}
