using Muted.Core.Audio;

namespace Muted.App.ViewModels;

/// <summary>How loud you are for the others: one level, set by Muted or by you.</summary>
internal sealed partial class MainViewModel
{
    /// <summary>What the bar aims for while you set the level yourself.</summary>
    private const double OrdinaryLoudnessDb = -18;

    private double _sentLevelDb = double.NaN;

    /// <summary>The level of your speech as it is sent, or NaN before you spoke.</summary>
    public double SentLevelDb
    {
        get => _sentLevelDb;
        private set
        {
            if (SetProperty(ref _sentLevelDb, value))
            {
                OnPropertyChanged(nameof(LoudnessWord));
            }
        }
    }

    public double LoudnessGoalDb => AutoGainEnabled ? AutoGainTargetDb : OrdinaryLoudnessDb;

    /// <summary>Quiet, Good or Loud.</summary>
    public string LoudnessWord => Loudness.Word((float)SentLevelDb, (float)LoudnessGoalDb);

    /// <summary>The level of your voice while Muted does not set it, in dB more or less.</summary>
    public double VoiceLevelDb
    {
        get => 20 * Math.Log10(OutputGain);
        set => OutputGain = Math.Pow(10, value / 20);
    }

    public string VoiceLevelText => $"{VoiceLevelDb:+0;-0;0} dB";

    private void RaiseLoudnessChanged()
    {
        OnPropertyChanged(nameof(LoudnessGoalDb));
        OnPropertyChanged(nameof(LoudnessWord));
    }
}
