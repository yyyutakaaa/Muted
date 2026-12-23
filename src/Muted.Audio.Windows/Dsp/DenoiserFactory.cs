using Muted.Core.Audio;

namespace Muted.Audio.Windows.Dsp;

/// <summary>
/// Builds the denoiser for a Studio Voice model. One place knows the file names and how
/// each model is constructed, so the engine and the tests agree.
/// </summary>
public static class DenoiserFactory
{
    /// <summary>Where the installer and the build put the models, next to Muted.exe.</summary>
    public static string ModelsDirectory => Path.Combine(AppContext.BaseDirectory, "models");

    /// <summary>True when this PC runs both models on the fast runtime.</summary>
    public static bool FastRuntime => DpdfNetNative.IsSupported;

    /// <summary>The name logs and diagnostics use.</summary>
    public static string Id(StudioModel model) => model == StudioModel.DpdfNet8 ? "dpdfnet8" : "dpdfnet2";

    /// <summary>
    /// The model this PC can run for the one you asked for. Without the fast runtime
    /// DPDFNet 8 takes 7 to 8 ms of every 10, so DPDFNet 2 stands in.
    /// </summary>
    public static StudioModel Supported(StudioModel model) => Supported(model, FastRuntime);

    internal static StudioModel Supported(StudioModel model, bool fastRuntime) =>
        fastRuntime ? model : StudioModel.DpdfNet2;

    public static IDenoiser Create(StudioModel model) => Create(model, FastRuntime);

    internal static IDenoiser Create(StudioModel model, bool fastRuntime)
    {
        if (Supported(model, fastRuntime) != model)
        {
            throw new NotSupportedException("This processor is too old for this Studio Voice model.");
        }

        var file = Path.Combine(ModelsDirectory, model == StudioModel.DpdfNet8 ? "dpdfnet8_48khz_hr" : "dpdfnet2_48khz_hr");
        return new DpdfNetProcessor(
            fastRuntime ? new DpdfNetNative(model, file + ".f32") : new DpdfNetOnnx(file + ".onnx"),
            Id(model));
    }
}
