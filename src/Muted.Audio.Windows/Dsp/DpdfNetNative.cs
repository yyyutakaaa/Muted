using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Muted.Core.Audio;

namespace Muted.Audio.Windows.Dsp;

/// <summary>
/// Ceva's own CPU runtime for DPDFNet, built for Windows by native/dpdfnet/build.py. It
/// runs exactly two models and nothing else, which makes it about four times as fast as
/// ONNX Runtime on DPDFNet 8. Needs a processor with AVX2 and FMA.
/// </summary>
internal sealed unsafe class DpdfNetNative : IDpdfNetRuntime
{
    internal const string LibraryName = "dpdfnet";
    private const uint SupportedAbi = 1;

    private static readonly Lazy<bool> Supported = new(() =>
    {
        try
        {
            return dpdfnet_cpu_supported() == 1;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    });

    private readonly int _id;

    // Pinned, so a frame needs no pinning of its own; the runtime updates it in place.
    private readonly float[] _state;
    private nint _model;

    static DpdfNetNative() => NativeLibraries.Register();

    public DpdfNetNative(StudioModel model, string weightsPath)
    {
        if (!IsSupported)
        {
            throw new NotSupportedException("This processor cannot run the fast Studio Voice runtime.");
        }

        _id = model == StudioModel.DpdfNet8 ? 8 : 2;
        var info = dpdfnet_get_model_info(_id);
        if (info is null || info->AbiVersion != SupportedAbi)
        {
            throw new InvalidOperationException("dpdfnet.dll does not fit this version of Muted.");
        }

        if (!File.Exists(weightsPath))
        {
            throw new FileNotFoundException("The Studio Voice model is missing.", weightsPath);
        }

        var weights = File.ReadAllBytes(weightsPath);
        if (!string.Equals(
                Convert.ToHexStringLower(SHA256.HashData(weights)),
                Marshal.PtrToStringUTF8(info->WeightsSha256),
                StringComparison.Ordinal))
        {
            throw new InvalidDataException("The Studio Voice model is damaged. Installing Muted again repairs it.");
        }

        fixed (byte* pointer = weights)
        {
            // The runtime makes its own copy.
            _model = dpdfnet_create(_id, (float*)pointer, (nuint)(weights.Length / sizeof(float)));
        }

        if (_model == 0)
        {
            throw new InvalidOperationException("The Studio Voice model did not start.");
        }

        _state = GC.AllocateArray<float>((int)info->StateFloats, pinned: true);
        Reset();
    }

    /// <summary>False without the DLL, or on a processor without AVX2 and FMA.</summary>
    public static bool IsSupported => Supported.Value;

    public void Process(float[] spectrum, float[] output)
    {
        fixed (float* input = spectrum, cleaned = output, state = _state)
        {
            if (dpdfnet_process(_model, input, state, cleaned, state) != 0)
            {
                throw new InvalidOperationException("The Studio Voice model stopped working.");
            }
        }
    }

    public void Reset()
    {
        fixed (float* state = _state)
        {
            _ = dpdfnet_init_state(_id, state);
        }
    }

    public void Dispose()
    {
        var model = Interlocked.Exchange(ref _model, 0);
        if (model != 0)
        {
            dpdfnet_destroy(model);
        }
    }

    [DllImport(LibraryName, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern int dpdfnet_cpu_supported();

    [DllImport(LibraryName, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern ModelInfo* dpdfnet_get_model_info(int id);

    [DllImport(LibraryName, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern nint dpdfnet_create(int id, float* weights, nuint count);

    [DllImport(LibraryName, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern int dpdfnet_init_state(int id, float* state);

    [DllImport(LibraryName, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern int dpdfnet_process(nint model, float* spectrum, float* state, float* output, float* nextState);

    [DllImport(LibraryName, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern void dpdfnet_destroy(nint model);

    [StructLayout(LayoutKind.Sequential)]
    private struct ModelInfo
    {
        public uint AbiVersion;
        public nint Name;
        public nint WeightsSha256;
        public uint SampleRate;
        public uint HopSamples;
        public nuint SpectrumFloats;
        public nuint StateFloats;
        public nuint WeightFloats;
    }
}
