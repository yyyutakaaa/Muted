#!/usr/bin/env python3
"""Builds dpdfnet.dll, Ceva's own DPDFNet runtime, for Windows x64.

Works on Windows and on Linux x64, needs only Python 3.9+ and git. Everything that is
downloaded is pinned by SHA-256 in pins.json.

    python native/dpdfnet/build.py             build, check and install the DLL and weights
    python native/dpdfnet/build.py --repin     the same, and write the new DLL hash to pins.json
    python native/dpdfnet/build.py --linux DIR build libdpdfnet.so in DIR, for testing on Linux
"""
import argparse
import hashlib
import json
import os
import platform
import shutil
import subprocess
import tarfile
import urllib.request
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
WORK = HERE / ".build"
DOWNLOADS = HERE / ".downloads"
AUDIO = REPO / "src" / "Muted.Audio.Windows"

# An intrinsics loop the assembler must not let straddle a 32-byte line (Intel's JCC erratum).
ALIGN = "-mbranches-within-32B-boundaries"
WARNINGS = ["-Wall", "-Wextra", "-Werror", "-ffp-contract=off"]


def sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for block in iter(lambda: stream.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def download(url, expected, name):
    DOWNLOADS.mkdir(exist_ok=True)
    target = DOWNLOADS / name
    if not (target.exists() and sha256(target) == expected):
        print(f"Downloading {name}")
        partial = target.with_suffix(".partial")
        with urllib.request.urlopen(url) as response, open(partial, "wb") as stream:
            shutil.copyfileobj(response, stream)
        actual = sha256(partial)
        if actual != expected:
            partial.unlink()
            raise SystemExit(f"{name} has SHA-256 {actual}, expected {expected}.")
        partial.replace(target)
    return target


def prepare(pins):
    """Unpacks and patches the pinned source, and unpacks the pinned compiler."""
    shutil.rmtree(WORK, ignore_errors=True)
    WORK.mkdir()
    upstream = pins["upstream"]
    archive = download(upstream["sourceArchiveUrl"], upstream["sourceArchiveSha256"], "dpdfnet.tar.gz")
    prefix = f"DPDFNet-{upstream['commit']}/{upstream['folder']}/"
    source = WORK / "source"
    with tarfile.open(archive) as tar:
        for member in tar:
            if member.isfile() and member.name.startswith(prefix):
                target = source / member.name[len(prefix):]
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(tar.extractfile(member).read())
    subprocess.run(["git", "init", "--quiet"], cwd=source, check=True)
    subprocess.run(["git", "-c", "core.autocrlf=false", "apply", str(HERE / "windows-x64.patch")],
                   cwd=source, check=True)

    compiler = pins["compiler"]
    wheel = compiler["wheels"][platform.system()]
    archive = download(wheel["url"], wheel["sha256"], f"ziglang-{compiler['version']}.whl")
    with zipfile.ZipFile(archive) as wheel_file:
        wheel_file.extractall(WORK / "compiler")
    zig = WORK / "compiler" / "ziglang" / ("zig.exe" if platform.system() == "Windows" else "zig")
    zig.chmod(0o755)
    return source, zig


def compile_library(source, zig, output, windows):
    objects_folder = WORK / "objects"
    objects_folder.mkdir()
    environment = dict(os.environ, SOURCE_DATE_EPOCH="1700000000",
                       ZIG_GLOBAL_CACHE_DIR=str(WORK / "cache"), ZIG_LOCAL_CACHE_DIR=str(WORK / "cache"))
    target = "x86_64-windows-gnu" if windows else "x86_64-linux-gnu.2.36"
    compiler = [str(zig), "cc", "-target", target]
    base = compiler + ["-std=c11", "-O3", "-DNDEBUG", "-mcpu=x86_64", "-Iinclude", "-Isrc", "-Isrc/private"]
    base += ["-DDPDFNET_BUILD"] if windows else ["-fPIC", "-fvisibility=hidden"]
    objects = []

    def build(path, name, *flags):
        target_file = objects_folder / f"{name}_{Path(path).name.replace('.', '_')}.o"
        subprocess.run([*base, *flags, "-c", path, "-o", str(target_file)],
                       cwd=source, env=environment, check=True)
        objects.append(str(target_file))

    for size in (2, 8):
        model = f"src/models/dpdfnet{size}_48khz_hr"
        name = f"m{size}"
        flags = [f"-DDPDF_MODEL_SIZE={size}", "-DDPDF_X86_DISPATCH", "-DDPDF_QASM64", "-DDPDF_QFUSED64",
                 "-DDPDF_QPAIR_FIXED", "-DDPDF_HAS_AVX_VNNI", "-include", f"src/private/namespace{size}.h"]
        assembly = ["src/common/qdot64_fixed_avx2.S", "src/common/qdot4pair_fixed_avx2.S",
                    f"{model}/qaffine64_fused_avx2.S", "src/common/qdot64_fixed_vnni.S",
                    "src/common/qdot4pair_fixed_vnni.S", f"{model}/qaffine64_fused_vnni.S",
                    "src/models/dpdfnet2_48khz_hr/qaffine4pair64_fused_avx2.S"]
        align = []
        if size == 2:
            flags += ["-DDPDF_QFUSED256", "-DDPDF_QPAIR_FUSED64"]
            assembly += [f"{model}/qaffine256_fused_avx2.S", f"{model}/qaffine256_fused_vnni.S",
                         f"{model}/qaffine4pair64_fused_vnni.S"]
        else:
            flags += ["-DDPDF_QBATCH_FUSED64_AVX2"]
            align = [ALIGN]
        strict = [*flags, *WARNINGS, "-fno-math-errno"]
        for path in ("src/model_backend.c", f"{model}/generated_model.c", "src/common/full_ops.c",
                     "src/common/dpdf_dprnn.c", "src/common/extended_ops.c"):
            build(path, name, *strict, *align)
        for path in ("src/common/avx2.c", "src/common/int8.c"):
            build(path, name, *strict, "-mavx2", "-mfma", *align)
        build("src/common/int8_vnni.c", name, *strict, "-mavx2", "-mfma", "-mavxvnni")
        build("src/common/fp16.c", name, *strict, "-mavx2", "-mfma", "-mf16c", *align)
        for path in assembly:
            extra = ["-mavxvnni"] if path.endswith("_vnni.S") else align
            build(path, name, *flags, "-mavx2", "-mfma", *extra)
    build("src/runtime.c", "runtime", *WARNINGS)

    link = [*compiler, "-shared", "-s", "-o", str(output), *objects]
    if not windows:
        link += [f"-Wl,--version-script={source / 'src' / 'exports.map'}", "-lm"]
    subprocess.run(link, cwd=WORK, env=environment, check=True)


def install(path, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, target)
    target.with_name(target.name + ".sha256").write_text(f"{sha256(target)}  {target.name}\n", newline="\n")
    print(f"{sha256(target)}  {target}")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--repin", action="store_true")
    parser.add_argument("--linux", type=Path, metavar="DIR")
    arguments = parser.parse_args()
    pins_path = HERE / "pins.json"
    pins = json.loads(pins_path.read_text())
    source, zig = prepare(pins)
    if arguments.linux:
        arguments.linux.mkdir(parents=True, exist_ok=True)
        compile_library(source, zig, arguments.linux.resolve() / "libdpdfnet.so", windows=False)
        return

    library = WORK / "dpdfnet.dll"
    compile_library(source, zig, library, windows=True)
    actual = sha256(library)
    if arguments.repin:
        pins["dllSha256"] = actual
        pins_path.write_text(json.dumps(pins, indent=2) + "\n", newline="\n")
    elif actual != pins["dllSha256"]:
        raise SystemExit(f"dpdfnet.dll has SHA-256 {actual}, expected {pins['dllSha256']}. "
                         "After a deliberate change, run again with --repin.")
    for name, expected in pins["weights"].items():
        weights = source / "models" / name / "weights.f32"
        if sha256(weights) != expected:
            raise SystemExit(f"The weights of {name} do not match pins.json.")
        install(weights, AUDIO / "models" / f"{name}.f32")
    install(library, AUDIO / "runtimes" / "win-x64" / "native" / "dpdfnet.dll")


if __name__ == "__main__":
    main()
