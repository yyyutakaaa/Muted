namespace Muted.Audio.Windows.Dsp;

/// <summary>What computes DPDFNet: one spectrum in, one cleaned spectrum out.</summary>
public interface IDpdfNetRuntime : IDisposable
{
    /// <summary>Frequency bins of a 960-sample window.</summary>
    const int FrequencyBins = 481;

    /// <summary>Both arrays hold <see cref="FrequencyBins"/> pairs of real and imaginary.</summary>
    void Process(float[] spectrum, float[] output);

    /// <summary>Back to the state the model was trained to start from.</summary>
    void Reset();
}
