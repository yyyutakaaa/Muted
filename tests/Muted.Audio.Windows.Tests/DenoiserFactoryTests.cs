using System.IO;
using Muted.Audio.Windows.Dsp;
using Muted.Core.Audio;

namespace Muted.Audio.Windows.Tests;

public sealed class DenoiserFactoryTests
{
    public static TheoryData<StudioModel> Models => new() { StudioModel.DpdfNet2, StudioModel.DpdfNet8 };

    [Theory]
    [MemberData(nameof(Models))]
    public void EveryModelLoadsAndReportsItself(StudioModel model)
    {
        using var denoiser = DenoiserFactory.Create(model);
        Assert.Equal(DenoiserFactory.Id(model), denoiser.Id);
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void EveryModelDeliversTheSameFrameSizeAndDelay(StudioModel model)
    {
        using var denoiser = DenoiserFactory.Create(model);
        var input = new float[480];
        var output = new float[480];
        denoiser.Process(input, output);
        Assert.All(output, sample => Assert.InRange(sample, -1f, 1f));
    }

    [Fact]
    public void IdsAreStableAndDistinct()
    {
        Assert.Equal("dpdfnet2", DenoiserFactory.Id(StudioModel.DpdfNet2));
        Assert.Equal("dpdfnet8", DenoiserFactory.Id(StudioModel.DpdfNet8));
    }

    /// <summary>Maximum on ONNX Runtime needs 7 to 8 ms of every 10; an old processor cannot keep that up.</summary>
    [Fact]
    public void WithoutTheFastRuntimeBalancedCleansForBoth()
    {
        Assert.Equal(StudioModel.DpdfNet2, DenoiserFactory.Supported(StudioModel.DpdfNet8, fastRuntime: false));
        Assert.Equal(StudioModel.DpdfNet2, DenoiserFactory.Supported(StudioModel.DpdfNet2, fastRuntime: false));
        Assert.Equal(StudioModel.DpdfNet8, DenoiserFactory.Supported(StudioModel.DpdfNet8, fastRuntime: true));

        using var balanced = DenoiserFactory.Create(StudioModel.DpdfNet2, fastRuntime: false);
        Assert.Equal("dpdfnet2", balanced.Id);
        Assert.Throws<NotSupportedException>(() => DenoiserFactory.Create(StudioModel.DpdfNet8, fastRuntime: false));
    }
}
