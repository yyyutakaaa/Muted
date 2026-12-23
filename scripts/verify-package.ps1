[CmdletBinding()]
param(
    [string] $PackagePath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts\Muted-win-x64'),

    # The self-contained package has to run on a PC that never installed anything else.
    [switch] $SelfContained
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$package = (Resolve-Path -LiteralPath $PackagePath).Path
$requiredFiles = @(
    'Muted.exe',
    'Muted.dll',
    'icon.ico',
    'rnnoise.dll',
    'rnnoise.dll.sha256',
    'README.md',
    'LICENSE.txt',
    'THIRD-PARTY-NOTICES.md',
    'licenses\RNNoise.txt',
    'licenses\NAudio.txt',
    'licenses\DPDFNet.txt',
    'licenses\MinGW-w64.txt',
    'licenses\ONNXRuntime.txt',
    'licenses\Whisper.txt',
    'licenses\WeSpeaker.txt',
    'licenses\VoxLock.txt',
    'onnxruntime.dll',
    'dpdfnet.dll',
    'dpdfnet.dll.sha256',
    'models\dpdfnet2_48khz_hr.f32',
    'models\dpdfnet2_48khz_hr.f32.sha256',
    'models\dpdfnet8_48khz_hr.f32',
    'models\dpdfnet8_48khz_hr.f32.sha256',
    'models\dpdfnet2_48khz_hr.onnx',
    'models\dpdfnet2_48khz_hr.onnx.sha256'
)

# Downloaded when somebody first needs them. In the package they only make it bigger.
$downloadedFiles = @(
    'models\whisper-tiny.en-encoder.onnx',
    'models\whisper-tiny.en-decoder.onnx',
    'models\wespeaker-campplus.onnx'
)

if ($SelfContained) {
    # onnxruntime.dll needs the Visual C++ runtime, and a clean Windows does not have it.
    $requiredFiles += @(
        'msvcp140.dll',
        'msvcp140_1.dll',
        'vcruntime140.dll',
        'vcruntime140_1.dll'
    )
}

foreach ($relativePath in $requiredFiles) {
    $candidate = Join-Path $package $relativePath
    if (-not (Test-Path -LiteralPath $candidate -PathType Leaf)) {
        throw "Published package is missing $relativePath."
    }
}

foreach ($relativePath in $downloadedFiles) {
    if (Test-Path -LiteralPath (Join-Path $package $relativePath)) {
        throw "$relativePath is a download and does not belong in the package."
    }
}

# Our own libraries and the models: every file that ships must be the one that was pinned.
foreach ($pinnedFile in @(
        'rnnoise.dll',
        'dpdfnet.dll',
        'models\dpdfnet2_48khz_hr.f32',
        'models\dpdfnet8_48khz_hr.f32',
        'models\dpdfnet2_48khz_hr.onnx')) {
    $pinnedPath = Join-Path $package $pinnedFile
    $checksumLine = (Get-Content -LiteralPath "$pinnedPath.sha256" -TotalCount 1).Trim()
    if ($checksumLine -notmatch '^([0-9a-fA-F]{64})(?:\s|$)') {
        throw "$pinnedFile.sha256 does not contain a valid SHA-256 value."
    }

    $expectedHash = $Matches[1].ToLowerInvariant()
    $actualHash = (Get-FileHash -LiteralPath $pinnedPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne $expectedHash) {
        throw "$pinnedFile hash mismatch. Expected $expectedHash, got $actualHash."
    }

    Write-Host "$pinnedFile SHA-256: $actualHash"
}

Write-Host "Verified package at $package"
