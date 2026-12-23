namespace Muted.Core.Audio;

/// <summary>What you use Muted for. That decides how hard it may work on your sound.</summary>
public enum SoundMode
{
    /// <summary>The lighter model, so a game keeps the processor.</summary>
    Game = 1,

    /// <summary>The best model for one voice and everything that is not a voice.</summary>
    Everyday = 2,

    /// <summary>Everyday plus a model that takes out one other person in the room. Not for next to a game.</summary>
    Meeting = 3
}

public static class SoundModes
{
    public static StudioModel Model(this SoundMode mode) =>
        mode == SoundMode.Game ? StudioModel.DpdfNet2 : StudioModel.DpdfNet8;

    /// <summary>The same mode, or Everyday for a number this version does not know.</summary>
    public static SoundMode OrEveryday(this SoundMode mode) =>
        Enum.IsDefined(mode) ? mode : SoundMode.Everyday;
}
