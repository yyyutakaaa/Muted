[CmdletBinding()]
param(
    [switch] $SelfContained,
    [switch] $SkipTests,
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version = '0.1.0',

    # The full release name, such as 0.10.0-beta1. The app shows "Beta" for a suffix.
    [ValidatePattern('^(\d+\.\d+\.\d+(-[0-9A-Za-z][0-9A-Za-z.]*)?)?$')]
    [string] $InformationalVersion = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$solution = Join-Path $repoRoot 'Muted.sln'
$project = Join-Path $repoRoot 'src\Muted.App\Muted.App.csproj'
$artifactRoot = Join-Path $repoRoot 'artifacts'
$output = Join-Path $artifactRoot 'Muted-win-x64'
$archive = Join-Path $artifactRoot 'Muted-win-x64.zip'
$verifyScript = Join-Path $PSScriptRoot 'verify-package.ps1'

function Invoke-DotNet {
    param([Parameter(Mandatory = $true)][string[]] $Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Find-VisualCppRuntime {
    # Visual Studio ships the redistributable DLLs in a folder that is meant for copying
    # next to an app. vswhere comes with every Visual Studio and Build Tools installer.
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswhere)) {
        return $null
    }

    return & $vswhere -products '*' -property installationPath |
        ForEach-Object { Join-Path $_ 'VC\Redist\MSVC\*\x64\Microsoft.VC*.CRT' } |
        Where-Object { Test-Path -Path $_ } |
        ForEach-Object { Get-Item -Path $_ } |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'vcruntime140_1.dll') } |
        Sort-Object { [version] (Get-Item -LiteralPath (Join-Path $_.FullName 'msvcp140.dll')).VersionInfo.FileVersionRaw } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}

New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null
if (Test-Path -LiteralPath $output) {
    $resolvedArtifactRoot = [IO.Path]::GetFullPath($artifactRoot).TrimEnd('\') + '\'
    $resolvedOutput = (Resolve-Path -LiteralPath $output).Path
    if (-not $resolvedOutput.StartsWith($resolvedArtifactRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean output outside the artifact directory: $resolvedOutput"
    }

    Remove-Item -LiteralPath $resolvedOutput -Recurse -Force
}

if ([string]::IsNullOrEmpty($InformationalVersion)) {
    $InformationalVersion = $Version
}

Invoke-DotNet -Arguments @('restore', $solution)
Invoke-DotNet -Arguments @(
    'build', $solution,
    '--configuration', 'Release',
    '--no-restore',
    "-p:Version=$Version",
    "-p:AssemblyVersion=$Version.0",
    "-p:FileVersion=$Version.0",
    "-p:InformationalVersion=$InformationalVersion"
)
if (-not $SkipTests) {
    Invoke-DotNet -Arguments @('test', $solution, '--configuration', 'Release', '--no-build')
}

$selfContainedValue = if ($SelfContained) { 'true' } else { 'false' }
Invoke-DotNet -Arguments @(
    'publish', $project,
    '--configuration', 'Release',
    '--runtime', 'win-x64',
    '--self-contained', $selfContainedValue,
    '--output', $output,
    "-p:Version=$Version",
    "-p:AssemblyVersion=$Version.0",
    "-p:FileVersion=$Version.0",
    "-p:InformationalVersion=$InformationalVersion",
    '-p:DebugSymbols=false',
    '-p:DebugType=None'
)

$executable = Join-Path $output 'Muted.exe'
$rnnoise = Join-Path $output 'rnnoise.dll'
if (-not (Test-Path -LiteralPath $executable -PathType Leaf) -or
    -not (Test-Path -LiteralPath $rnnoise -PathType Leaf)) {
    throw 'Publish completed without Muted.exe or rnnoise.dll.'
}

# onnxruntime.dll needs the Visual C++ runtime, which a clean Windows does not have. Without
# it Studio Voice cannot start, so the self-contained package brings its own copy.
$runtimeFiles = @()
if ($SelfContained) {
    $runtimeFolder = Find-VisualCppRuntime
    if (-not $runtimeFolder) {
        throw ('The self-contained package needs the Visual C++ runtime from Visual Studio or its Build Tools. ' +
            'Install the "Desktop development with C++" workload, or publish without -SelfContained.')
    }

    $runtimeFiles = @('msvcp140.dll', 'msvcp140_1.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')
    foreach ($runtimeFile in $runtimeFiles) {
        Copy-Item -LiteralPath (Join-Path $runtimeFolder $runtimeFile) -Destination $output
    }

    Write-Host "Visual C++ runtime: $runtimeFolder"
}

& $verifyScript -PackagePath $output -SelfContained:$SelfContained

$hashEntries = foreach ($relativePath in @(
        'Muted.exe',
        'Muted.dll',
        'rnnoise.dll',
        'dpdfnet.dll',
        'onnxruntime.dll',
        'models\dpdfnet2_48khz_hr.f32',
        'models\dpdfnet8_48khz_hr.f32',
        'models\dpdfnet2_48khz_hr.onnx') + $runtimeFiles) {
    $hash = (Get-FileHash -LiteralPath (Join-Path $output $relativePath) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $relativePath"
}
[IO.File]::WriteAllLines((Join-Path $output 'SHA256SUMS.txt'), $hashEntries)

if (Test-Path -LiteralPath $archive) {
    Remove-Item -LiteralPath $archive -Force
}
Compress-Archive -Path (Join-Path $output '*') -DestinationPath $archive -CompressionLevel Optimal

Write-Host "Published Muted to $output"
Write-Host "Archive: $archive"
Write-Host ("Mode: " + $(if ($SelfContained) { 'self-contained' } else { 'framework-dependent (.NET 10 Desktop Runtime)' }))
