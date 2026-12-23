# DPDFNet for Windows x64

Studio Voice runs DPDFNet-2 (Balanced) and DPDFNet-8 (Maximum). `dpdfnet.dll` is the C
runtime that the makers of DPDFNet, Ceva, wrote for exactly these two networks. It does the
same sums as the ONNX model in a fraction of the time.

`build.py` makes the DLL from pinned source, with a pinned compiler:

```powershell
python native\dpdfnet\build.py
```

It needs Python 3.9 or newer, git and an internet connection the first time. It also runs on
Linux and makes the same DLL there, byte for byte. What it writes:

```text
src/Muted.Audio.Windows/runtimes/win-x64/native/dpdfnet.dll
src/Muted.Audio.Windows/models/dpdfnet2_48khz_hr.f32
src/Muted.Audio.Windows/models/dpdfnet8_48khz_hr.f32
```

each with a `.sha256` next to it. The script stops when a download, the DLL or the weights are
not what `pins.json` says.

## What is changed

Upstream has no Windows build and makes one library per network. `windows-x64.patch`

- puts both networks in one DLL, each in its own namespace;
- adapts the assembly kernels to the Windows calling convention and assembler;
- looks at the processor when it starts, and uses AVX-VNNI where there is one.

The arithmetic is untouched. `DpdfNetProcessorTests` compares the DLL with the ONNX model on
the same audio.

The DLL needs AVX2 and FMA. `DpdfNetNative.IsSupported` checks that, and Muted falls back to
ONNX Runtime with the Balanced network on a processor without them.

## Licence

DPDFNet is Apache-2.0: `licenses/DPDFNet.txt`. The DLL also contains small parts of the
mingw-w64 C runtime: `licenses/MinGW-w64.txt`.
