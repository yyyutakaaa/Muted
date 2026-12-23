namespace Muted.Core.Audio;

public static class MicrophoneQuality
{
    /// <summary>
    /// What to say about a microphone that cannot sound good whatever Muted does, or null.
    /// Windows opens a Bluetooth headset at 8 or 16 kHz as soon as its microphone is used.
    /// </summary>
    public static string? Warning(AudioDeviceFormatInfo? format) => format is { SampleRate: > 0 and <= 16_000 }
        ? $"This microphone only sends {format.SampleRate / 1000d:0.#} kHz, which is phone quality. " +
          "Bluetooth headsets do that while their microphone is on. A cable or a USB microphone sounds much better."
        : null;
}
