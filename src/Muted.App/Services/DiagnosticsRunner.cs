using System.IO;
using System.Reflection;
using System.Text;
using Muted.App.ViewModels;
using Muted.Audio.Windows.Devices;
using Muted.Core.Audio;

namespace Muted.App.Services;

/// <summary>
/// Builds the individual setup checks. The view model owns starting and stopping the
/// engine for the live signal test; everything that is just an observation lives here.
/// </summary>
internal sealed class DiagnosticsRunner(WasapiDeviceCatalog deviceCatalog)
{
    private readonly WasapiDeviceCatalog _deviceCatalog = deviceCatalog;

    public IEnumerable<DiagnosticCheck> CheckDevices(
        AudioDeviceInfo? input,
        AudioDeviceInfo? output,
        bool isRoutingReady)
    {
        yield return input is null
            ? new DiagnosticCheck("Microphone", "No input device is selected.", DiagnosticSeverity.Failed)
            : new DiagnosticCheck("Microphone", input.Name, DiagnosticSeverity.Passed);

        yield return output is null
            ? new DiagnosticCheck("Virtual cable", "No output device is selected.", DiagnosticSeverity.Failed)
            : isRoutingReady
                ? new DiagnosticCheck("Virtual cable", output.Name, DiagnosticSeverity.Passed)
                : new DiagnosticCheck(
                    "Virtual cable",
                    $"{output.Name} does not look like a virtual cable. If it is one, turn on \"This is my virtual cable\" under Settings, Devices.",
                    DiagnosticSeverity.Failed);

        if (input is not null)
        {
            yield return CheckFormat("Microphone format", input);
        }

        if (output is not null)
        {
            yield return CheckFormat("Cable format", output);
        }
    }

    public DiagnosticCheck CheckFormat(string title, AudioDeviceInfo device)
    {
        try
        {
            var format = _deviceCatalog.GetMixFormat(device.Id);
            return format.SampleRate == 48_000
                ? new DiagnosticCheck(title, format.DisplayName, DiagnosticSeverity.Passed)
                : new DiagnosticCheck(
                    title,
                    $"Windows uses {format.DisplayName}. Set the device's default format to 48 kHz.",
                    DiagnosticSeverity.Warning);
        }
        catch (Exception exception)
        {
            return new DiagnosticCheck(title, exception.Message, DiagnosticSeverity.Failed);
        }
    }

    /// <summary>
    /// Echo cancellation reads the reference through loopback, which only works at the
    /// device's own rate, and the canceller runs at 48 kHz.
    /// </summary>
    public DiagnosticCheck CheckEchoReference(AudioDeviceInfo? reference, bool enabled)
    {
        if (!enabled)
        {
            return new DiagnosticCheck(
                "Echo",
                "Off. Turn it on under Adjust sound if the other side hears themselves.",
                DiagnosticSeverity.Passed);
        }

        if (reference is null)
        {
            return new DiagnosticCheck(
                "Echo",
                "Muted does not know which speakers you use. Choose them under Adjust sound.",
                DiagnosticSeverity.Failed);
        }

        if (WasapiDeviceCatalog.IsLikelyVirtualCable(reference.Name))
        {
            return new DiagnosticCheck(
                "Echo",
                $"{reference.Name} is a virtual cable, not something you hear. Choose your speakers.",
                DiagnosticSeverity.Warning);
        }

        try
        {
            var format = _deviceCatalog.GetMixFormat(reference.Id);
            return format.SampleRate == 48_000
                ? new DiagnosticCheck(
                    "Echo",
                    $"Listening to {reference.Name} ({format.DisplayName}).",
                    DiagnosticSeverity.Passed)
                : new DiagnosticCheck(
                    "Echo",
                    $"{reference.Name} runs at {format.DisplayName}. Set it to 48 kHz.",
                    DiagnosticSeverity.Failed);
        }
        catch (Exception exception)
        {
            return new DiagnosticCheck("Echo", exception.Message, DiagnosticSeverity.Failed);
        }
    }

    public DiagnosticCheck CheckRuntime()
    {
        var rnnoisePath = Path.Combine(AppContext.BaseDirectory, "rnnoise.dll");
        return File.Exists(rnnoisePath)
            ? new DiagnosticCheck("Noise removal", "Its files are here.", DiagnosticSeverity.Passed)
            : new DiagnosticCheck(
                "Noise removal",
                "rnnoise.dll is missing. Repair or reinstall Muted.",
                DiagnosticSeverity.Failed);
    }

    public IEnumerable<DiagnosticCheck> CheckSignal(float peak, float processingLoad, long underruns)
    {
        yield return peak > 0.005f
            ? new DiagnosticCheck(
                "Microphone signal",
                $"Signal received ({20 * Math.Log10(peak):0.0} dB peak).",
                DiagnosticSeverity.Passed)
            : new DiagnosticCheck(
                "Microphone signal",
                "Muted heard nothing. Say something while the check runs.",
                DiagnosticSeverity.Warning);

        yield return processingLoad < 0.85f
            ? new DiagnosticCheck(
                "Speed",
                $"Cleaning your voice takes at most {processingLoad * 100:0}% of the time there is for it.",
                DiagnosticSeverity.Passed)
            : new DiagnosticCheck(
                "Speed",
                $"Cleaning your voice takes up to {processingLoad * 100:0}% of the time there is for it, so it can stutter. Choose Game on the home screen.",
                DiagnosticSeverity.Warning);

        yield return underruns == 0
            ? new DiagnosticCheck(
                "Dropouts",
                "None.",
                DiagnosticSeverity.Passed)
            : new DiagnosticCheck(
                "Dropouts",
                $"{underruns} samples did not arrive in time. Try a longer delay under Adjust sound, Expert.",
                DiagnosticSeverity.Warning);
    }

    public static string Summarize(IReadOnlyCollection<DiagnosticCheck> checks)
    {
        var failures = checks.Count(check => check.Severity == DiagnosticSeverity.Failed);
        var warnings = checks.Count(check => check.Severity == DiagnosticSeverity.Warning);
        return failures > 0
            ? failures == 1 ? "One thing does not work." : $"{failures} things do not work."
            : warnings > 0
                ? warnings == 1 ? "It works, with one remark." : $"It works, with {warnings} remarks."
                : "Everything works.";
    }

    /// <summary>A plain-text version of the report, for pasting into a bug report.</summary>
    public static string BuildReport(
        IEnumerable<DiagnosticCheck> checks,
        AudioDeviceInfo? input,
        AudioDeviceInfo? output,
        AudioMetrics metrics,
        SoundMode mode,
        bool isMinimal,
        (int Skips, int WorstMilliseconds) speakersLate)
    {
        var version = Infrastructure.AppVersion.Display;
        var builder = new StringBuilder();
        builder.AppendLine("Muted setup check");
        builder.AppendLine($"Version: {version}");
        builder.AppendLine($"Windows: {Environment.OSVersion.VersionString} ({Environment.ProcessorCount} cores)");
        builder.AppendLine($"Microphone: {input?.Name ?? "none"}");
        builder.AppendLine($"Output: {output?.Name ?? "none"}");
        builder.AppendLine(
            $"Buffer: {metrics.BufferedMilliseconds:0.0} ms, load {metrics.ProcessingLoad * 100:0}%, " +
            $"underruns {metrics.OutputUnderrunSamples}");
        builder.AppendLine($"Mode: {mode}{(isMinimal ? ", Minimal mode" : string.Empty)}");
        builder.AppendLine($"Speakers late for echo: {speakersLate.Skips} times, at most {speakersLate.WorstMilliseconds} ms");
        builder.AppendLine();

        foreach (var check in checks)
        {
            builder.AppendLine($"[{check.Severity}] {check.Title}: {check.Detail}");
        }

        return builder.ToString();
    }
}
