using System.Runtime.InteropServices;
using Muted.Core.Audio;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Muted.Audio.Windows.Devices;

public sealed class WasapiDeviceCatalog : IMMNotificationClient, IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private int _disposed;

    public WasapiDeviceCatalog()
    {
        _enumerator.RegisterEndpointNotificationCallback(this);
    }

    public event EventHandler? DevicesChanged;

    public IReadOnlyList<AudioDeviceInfo> GetInputDevices() =>
        Enumerate(DataFlow.Capture, AudioDeviceKind.Input);

    public IReadOnlyList<AudioDeviceInfo> GetOutputDevices() =>
        Enumerate(DataFlow.Render, AudioDeviceKind.Output);

    public AudioDeviceFormatInfo GetMixFormat(string deviceId)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        using var device = _enumerator.GetDevice(deviceId);
        var format = device.AudioClient.MixFormat;
        return new AudioDeviceFormatInfo(format.SampleRate, format.Channels, format.BitsPerSample);
    }

    /// <summary>The same for a background thread, which may not share the catalog's own COM objects.</summary>
    public static AudioDeviceFormatInfo ReadMixFormat(string deviceId)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDevice(deviceId);
        var format = device.AudioClient.MixFormat;
        return new AudioDeviceFormatInfo(format.SampleRate, format.Channels, format.BitsPerSample);
    }

    public static bool IsLikelyVirtualCable(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string[] markers =
        [
            "cable input",
            "vb-audio",
            "voicemeeter input",
            "virtual audio",
            "virtual cable",
            "sonar - microphone",
            "vac input"
        ];

        return markers.Any(marker => name.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The microphone to use: the wanted one when it is there, otherwise the Windows
    /// default or the first one, but never the recording side of a virtual cable.
    /// When the real microphone disappears Windows makes the cable the default, and
    /// a cable as input would feed Muted its own output.
    /// </summary>
    public static AudioDeviceInfo? PickInput(
        IReadOnlyList<AudioDeviceInfo> inputs,
        string? wantedId,
        bool followDefault)
    {
        if (!followDefault && wantedId is not null)
        {
            var wanted = inputs.FirstOrDefault(device => device.Id == wantedId);
            if (wanted is not null)
            {
                return wanted;
            }
        }

        return inputs.FirstOrDefault(device => device.IsDefault && !IsLikelyVirtualCable(device.Name))
            ?? inputs.FirstOrDefault(device => !IsLikelyVirtualCable(device.Name));
    }

    private IReadOnlyList<AudioDeviceInfo> Enumerate(DataFlow flow, AudioDeviceKind kind)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        string? defaultId = null;
        if (_enumerator.HasDefaultAudioEndpoint(flow, Role.Communications))
        {
            using var defaultDevice = _enumerator.GetDefaultAudioEndpoint(flow, Role.Communications);
            defaultId = defaultDevice.ID;
        }
        else if (_enumerator.HasDefaultAudioEndpoint(flow, Role.Console))
        {
            using var defaultDevice = _enumerator.GetDefaultAudioEndpoint(flow, Role.Console);
            defaultId = defaultDevice.ID;
        }

        var devices = new List<AudioDeviceInfo>();
        foreach (var device in _enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
        {
            using (device)
            {
                var name = device.FriendlyName;
                devices.Add(new AudioDeviceInfo(
                    device.ID,
                    name,
                    kind,
                    string.Equals(device.ID, defaultId, StringComparison.Ordinal),
                    kind == AudioDeviceKind.Output && (IsHeadphoneSocket(device) || SpeakerEcho.SoundsLikeHeadphones(name))));
            }
        }

        return devices
            .OrderByDescending(device => device.IsDefault)
            .ThenBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    /// <summary>What Windows says the output physically is, which works in every language.</summary>
    private static bool IsHeadphoneSocket(MMDevice device)
    {
        // EndpointFormFactor in mmdeviceapi.h.
        const uint headphones = 3;
        const uint headset = 5;

        try
        {
            var properties = device.Properties;
            return properties.Contains(PropertyKeys.PKEY_AudioEndpoint_FormFactor) &&
                properties[PropertyKeys.PKEY_AudioEndpoint_FormFactor].Value is uint and (headphones or headset);
        }
        catch (COMException)
        {
            // A driver that does not say leaves the name to decide.
            return false;
        }
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState) => RaiseChanged();

    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) => RaiseChanged();

    void IMMNotificationClient.OnDeviceRemoved(string deviceId) => RaiseChanged();

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) => RaiseChanged();

    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) => RaiseChanged();

    private void RaiseChanged()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _enumerator.UnregisterEndpointNotificationCallback(this);
        _enumerator.Dispose();
    }
}
