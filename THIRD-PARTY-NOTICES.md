# Third-party notices

Muted distributes or references the following third-party components.

## RNNoise

- Project: Xiph.Org RNNoise
- Source: https://github.com/xiph/rnnoise
- Pinned commit: `70f1d256acd4b34a572f999a05c87bf00b67730d`
- License: BSD-3-Clause
- Full notice: `licenses/RNNoise.txt` in a published build, sourced from
  `native/rnnoise/LICENSE.txt`

The embedded full-model provenance and verified hashes are recorded in
`native/rnnoise/pins.json`.

## NAudio

- Project: NAudio
- Source: https://github.com/naudio/NAudio
- Version: 2.3.0
- License: MIT
- Full notice: `licenses/NAudio.txt`

## DPDFNet (Game, Everyday and Meeting)

- Project: DPDFNet by Daniel Rika, Nino Sapir and Ido Gus (CEVA)
- Source: https://github.com/ceva-ip/DPDFNet
- Paper: https://arxiv.org/abs/2512.16420
- Files: `dpdfnet.dll`, built from the C runtime in that repository, the weights
  `models/dpdfnet2_48khz_hr.f32` and `models/dpdfnet8_48khz_hr.f32`, and
  `models/dpdfnet2_48khz_hr.onnx` for processors without AVX2. Each has its SHA-256 in
  the matching `.sha256` file.
- Modified: `native/dpdfnet/windows-x64.patch` puts both networks in one DLL and adapts
  the assembly to Windows. The pinned source and compiler are in `native/dpdfnet/pins.json`.
- License: Apache-2.0
- Full notice: `licenses/DPDFNet.txt`

## MinGW-w64 runtime

- Project: MinGW-w64, as shipped with Zig
- Source: https://www.mingw-w64.org
- Used in: `dpdfnet.dll`, which is compiled with Zig and links a small part of this runtime
- Full notice: `licenses/MinGW-w64.txt`

## VoxLock (Meeting)

- Project: VoxLock
- Source: https://github.com/arbazsiddiqui/voxlock
- Files: `voxlock-learn.onnx`, `voxlock-voice.onnx` and `voxlock-chunk.onnx`, downloaded
  when you choose Meeting, not in the installer
- Modified: `native/voxlock/split.py` cuts the published model into a part that runs once
  and a part that runs for every piece of sound. The hashes are in
  `native/voxlock/pins.json`.
- License: Apache-2.0
- Full notice: `licenses/VoxLock.txt`

## Whisper tiny.en (Tune to my voice)

- Project: Whisper by OpenAI
- Source: https://github.com/openai/whisper
- ONNX export: sherpa-onnx by k2-fsa (Apache-2.0),
  https://huggingface.co/csukuangfj/sherpa-onnx-whisper-tiny.en
- Files: `models/whisper-tiny.en-encoder.onnx` (the int8 encoder as published),
  `models/whisper-tiny.en-decoder.onnx` and `models/whisper-tiny.en-tokens.txt`,
  each with its SHA-256 in the matching `.sha256` file. They are downloaded when you use
  Tune to my voice, and are not in the installer.
- Modified: in the decoder, the token embedding table is stored as 16-bit floats
  and converted back when the model loads, which makes the file 40 MB smaller.
  The rest of the int8 decoder is unchanged.
- License: MIT
- Full notice: `licenses/Whisper.txt`

## WeSpeaker CAM++ (Only my voice and Meeting)

- Project: WeSpeaker, CAM++ trained on VoxCeleb
- Source: https://github.com/wenet-e2e/wespeaker
- ONNX file: `wespeaker_en_voxceleb_CAM++.onnx` from the sherpa-onnx speaker
  recognition models, https://github.com/k2-fsa/sherpa-onnx/releases/tag/speaker-recongition-models
- File: `models/wespeaker-campplus.onnx`, SHA-256 in `models/wespeaker-campplus.onnx.sha256`.
  It comes with the download for Meeting or Tune to my voice.
- License: Apache-2.0
- Full notice: `licenses/WeSpeaker.txt`

## ONNX Runtime

- Project: Microsoft ONNX Runtime
- Source: https://github.com/microsoft/onnxruntime
- Version: 1.20.1
- License: MIT
- Full notice: `licenses/ONNXRuntime.txt`

## Inter

- Project: Inter by Rasmus Andersson and the Inter project authors
- Source: https://github.com/rsms/inter
- Version: 4.1, the Regular and Medium files, unmodified, inside `Muted.dll`
- License: SIL Open Font License 1.1
- Full notice: `licenses/Inter.txt`

## Montserrat

- Project: Montserrat by Julieta Ulanovsky and the Montserrat project authors
- Source: https://github.com/JulietaUla/Montserrat
- File: the SemiBold weight, made from the variable font, inside `Muted.dll`
- License: SIL Open Font License 1.1
- Full notice: `licenses/Montserrat.txt`

## Microsoft Visual C++ runtime

- Project: Microsoft Visual C++ Redistributable
- Source: https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist
- Files: `msvcp140.dll`, `msvcp140_1.dll`, `vcruntime140.dll` and
  `vcruntime140_1.dll`, unmodified, only in the installer and the self-contained
  package. ONNX Runtime needs them.
- License: distributed under the Microsoft Visual Studio license terms, which list
  these files as distributable code

## Virtual audio cables

Muted does not bundle VB-CABLE, Virtual Audio Cable, Voicemeeter or another
virtual audio driver. Muted can open the website of VB-CABLE and start the setup that you
downloaded there, unchanged. Any cable is installed and licensed separately by the user
under its vendor's terms.
