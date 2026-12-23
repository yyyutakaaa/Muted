using System.Runtime.InteropServices;

namespace Muted.Audio.Windows.Engine;

/// <summary>
/// Puts an audio thread under the care of Windows' Multimedia Class Scheduler, which gives
/// it the processor before games and other programs whenever sound is due. Windows undoes
/// it by itself when the thread ends.
/// </summary>
internal static partial class AudioThreadPriority
{
    private const string TaskName = "Pro Audio";

    private static int _registrations;

    [ThreadStatic]
    private static bool _asked;

    [ThreadStatic]
    private static bool _raised;

    /// <summary>How many threads were registered, for tests.</summary>
    internal static int Registrations => Volatile.Read(ref _registrations);

    /// <summary>
    /// Registers the calling thread, once. NAudio owns the capture and playback threads, so
    /// they ask from inside their first callback. False when Windows refuses, which costs
    /// the priority and nothing else.
    /// </summary>
    public static bool Raise()
    {
        if (_asked)
        {
            return _raised;
        }

        _asked = true;
        try
        {
            var task = 0u;
            _raised = AvSetMmThreadCharacteristics(TaskName, ref task) != 0;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Windows N editions come without the multimedia parts.
            _raised = false;
        }

        if (_raised)
        {
            Interlocked.Increment(ref _registrations);
        }

        return _raised;
    }

    [LibraryImport("avrt.dll", EntryPoint = "AvSetMmThreadCharacteristicsW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint AvSetMmThreadCharacteristics(string taskName, ref uint taskIndex);
}
