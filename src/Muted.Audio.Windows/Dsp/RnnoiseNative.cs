using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Muted.Audio.Windows.Dsp;

internal static class RnnoiseNative
{
    internal const string LibraryName = "rnnoise";

    static RnnoiseNative() => NativeLibraries.Register();

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int rnnoise_get_frame_size();

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern SafeRnnoiseHandle rnnoise_create(IntPtr model);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void rnnoise_destroy(IntPtr state);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    internal static extern unsafe float rnnoise_process_frame(
        SafeRnnoiseHandle state,
        float* output,
        float* input);
}

internal sealed class SafeRnnoiseHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private SafeRnnoiseHandle()
        : base(true)
    {
    }

    protected override bool ReleaseHandle()
    {
        RnnoiseNative.rnnoise_destroy(handle);
        return true;
    }
}
