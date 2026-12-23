namespace Muted.Core.Audio;

public enum AudioDeviceKind
{
    Input,
    Output
}

/// <param name="IsHeadphones">
/// Sound from this output stays at your ears, so the microphone does not pick it up again.
/// </param>
public sealed record AudioDeviceInfo(
    string Id,
    string Name,
    AudioDeviceKind Kind,
    bool IsDefault = false,
    bool IsHeadphones = false)
{
    public string DisplayName => IsDefault ? $"{Name}  (default)" : Name;
}
