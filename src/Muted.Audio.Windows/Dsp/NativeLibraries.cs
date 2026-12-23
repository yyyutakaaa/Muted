using System.Reflection;
using System.Runtime.InteropServices;

namespace Muted.Audio.Windows.Dsp;

/// <summary>Finds the native DLLs Muted ships, next to the app and nowhere else first.</summary>
internal static class NativeLibraries
{
    private static readonly Lazy<bool> Registration = new(() =>
    {
        NativeLibrary.SetDllImportResolver(typeof(NativeLibraries).Assembly, Resolve);
        return true;
    });

    /// <summary>Call before the first native function; an assembly can have one resolver only.</summary>
    public static void Register() => _ = Registration.Value;

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (libraryName is not (RnnoiseNative.LibraryName or DpdfNetNative.LibraryName))
        {
            return IntPtr.Zero;
        }

        var fileName = libraryName + ".dll";
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, fileName),
            Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", fileName),
            Path.Combine(Path.GetDirectoryName(assembly.Location) ?? AppContext.BaseDirectory, fileName)
        ];

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out var handle))
            {
                return handle;
            }
        }

        // Windows looks in its own places next and names the file when it is not there.
        return IntPtr.Zero;
    }
}
