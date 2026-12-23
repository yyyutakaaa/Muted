using Microsoft.ML.OnnxRuntime;

namespace Muted.Audio.Windows.Dsp;

/// <summary>The one place that opens an AI model with ONNX Runtime.</summary>
internal static class OnnxModel
{
    static OnnxModel()
    {
        // Microsoft's Windows build of ONNX Runtime reports usage through Windows telemetry
        // unless it is told not to. Muted promises that nothing leaves your PC, so this has
        // to come before the first model.
        OrtEnv.Instance().DisableTelemetryEvents();
    }

    public static InferenceSession Open(string path, SessionOptions options) => new(path, options);
}
