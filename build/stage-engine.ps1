# PB83: the generation engine the installer carries, so a fresh install generates as soon as a
# model is downloaded. It is stable-diffusion.cpp's Windows Vulkan build, the one backend that runs
# on any GPU (spike/diffusion/README.md): 30 MB zipped, 85 MB unpacked. CUDA, 12 times faster at
# 1024 px on NVIDIA but 914 MB with its runtime, is too large for every installer and arrives like
# a model instead.
#
# The release is pinned to the one the P/Invoke structs were laid out for (Native.EngineRelease in
# src\Revelei.Generation.Host\Native.cs): the C header changes from build to build, so another
# release would load and then misread every struct. The zip is downloaded once into .cache\engine,
# its size and SHA-256 checked against the ones GitHub published for the asset, and its DLLs
# unpacked into <out>, which the app reads as its bundled engine (AppOptions.BundledEngine). The
# engine's MIT license goes beside the other notices.
#
#   powershell -NoProfile -File build\stage-engine.ps1 -Out artifacts\publish\engine -Licenses artifacts\publish\licenses

param(
    [Parameter(Mandatory = $true)][string]$Out,
    [Parameter(Mandatory = $true)][string]$Licenses,
    [string]$Cache = ''
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if (-not $Cache) { $Cache = Join-Path $PSScriptRoot '..\.cache\engine' }

$release = 'master-1024-77b72a2'
$asset = 'sd-master-77b72a2-bin-win-vulkan-x64.zip'
$bytes = 29747358
$sha256 = '854cd219814e90ffd0a804a19bda60cdc04a7f89a6c52aa7e3b959227b495072'
$base = "https://github.com/leejet/stable-diffusion.cpp/releases/download/$release"
$license = "https://raw.githubusercontent.com/leejet/stable-diffusion.cpp/$release/LICENSE"

New-Item -ItemType Directory -Force $Cache | Out-Null
$zip = Join-Path $Cache $asset
function Test-Engine([string]$path) {
    (Test-Path $path) -and (Get-Item $path).Length -eq $bytes -and
        (Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant() -eq $sha256
}

if (-not (Test-Engine $zip)) {
    Write-Host "Downloading $asset ($([math]::Round($bytes / 1MB)) MB)"
    # PB116: a partial of its own, since the app's and the CLI's builds may stage at once.
    $partial = "$zip.$PID.partial"
    Invoke-WebRequest -UseBasicParsing -Uri "$base/$asset" -OutFile $partial
    Move-Item -Force $partial $zip
    if (-not (Test-Engine $zip)) {
        Remove-Item -Force $zip
        throw "$asset differs from the size and SHA-256 its release published; nothing was staged"
    }
}

if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
$unpacked = Join-Path $Cache "unpacked-$PID"
if (Test-Path $unpacked) { Remove-Item -Recurse -Force $unpacked }
Expand-Archive -Path $zip -DestinationPath $unpacked
$dlls = Get-ChildItem $unpacked -Recurse -File -Filter *.dll
if (-not ($dlls | Where-Object Name -eq 'stable-diffusion.dll')) {
    throw "$asset holds no stable-diffusion.dll"
}
$dlls | Copy-Item -Destination $Out
Remove-Item -Recurse -Force $unpacked

$notice = Join-Path $Licenses 'stable-diffusion.cpp'
New-Item -ItemType Directory -Force $notice | Out-Null
Invoke-WebRequest -UseBasicParsing -Uri $license -OutFile (Join-Path $notice 'LICENSE')
Add-Content -Encoding UTF8 (Join-Path $Licenses 'README.txt') @(
    '',
    "stable-diffusion.cpp $release (MIT), the generation engine in the engine folder, with ggml (MIT): stable-diffusion.cpp\LICENSE"
)

$size = ($dlls | Measure-Object Length -Sum).Sum
Write-Host ('engine: {0} DLLs, {1:N0} MB -> {2}' -f $dlls.Count, ($size / 1MB), $Out)
