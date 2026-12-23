using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Muted.Audio.Windows.Devices;

/// <summary>
/// Finds out which apps record from the virtual cable, so the app can say who hears you.
/// Call it from a background thread: Windows answers slowly for some drivers.
/// </summary>
public static class CableListeners
{
    /// <summary>
    /// The apps that are recording from the other side of <paramref name="cableOutputId"/>,
    /// or null when that side cannot be found.
    /// </summary>
    public static IReadOnlyList<string>? Find(string cableOutputId)
    {
        using var enumerator = new MMDeviceEnumerator();
        string driver;
        using (var output = enumerator.GetDevice(cableOutputId))
        {
            driver = output.DeviceFriendlyName;
        }

        var recording = new List<(string Id, string Interface)>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            using (device)
            {
                recording.Add((device.ID, device.DeviceFriendlyName));
            }
        }

        var sides = RecordingSides(driver, recording);
        if (sides.Count == 0)
        {
            return null;
        }

        var apps = new List<string>();
        foreach (var id in sides)
        {
            using var device = enumerator.GetDevice(id);
            var sessions = device.AudioSessionManager.Sessions;
            for (var index = 0; index < sessions.Count; index++)
            {
                using var session = sessions[index];
                if (session.State != AudioSessionState.AudioSessionStateActive || session.GetProcessID is 0)
                {
                    continue;
                }

                if (session.GetProcessID != Environment.ProcessId)
                {
                    apps.Add(NameOf((int)session.GetProcessID));
                }
            }
        }

        return Names(apps);
    }

    /// <summary>Both sides of a cable belong to one driver, and that name is the only thing they share.</summary>
    internal static IReadOnlyList<string> RecordingSides(string driver, IEnumerable<(string Id, string Interface)> recording) =>
        string.IsNullOrWhiteSpace(driver)
            ? []
            : recording
                .Where(side => string.Equals(side.Interface, driver, StringComparison.OrdinalIgnoreCase))
                .Select(side => side.Id)
                .ToArray();

    internal static IReadOnlyList<string> Names(IEnumerable<string> apps) => apps
        .Where(name => name.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    internal static string AppName(string? description, string processName)
    {
        var name = description?.Trim() ?? "";
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        return name.Length > 0 ? name : processName;
    }

    private static string NameOf(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            try
            {
                return AppName(process.MainModule?.FileVersionInfo.FileDescription, process.ProcessName);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // An app that runs as administrator keeps its file to itself; the process name is public.
                return process.ProcessName;
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            // It closed in the meantime.
            return "";
        }
    }
}
