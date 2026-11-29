# PB116: what the installer puts beside Revelei.exe and revelei-cli.exe, put beside a source build
# too. publish.cmd stages the generation engine and the bundled photo models into the publish folder
# alone, so a `dotnet build` left bin\...\win-x64 with neither: every generation was refused with "No
# generation engine", and a large size lost its Real-ESRGAN pass (PB117). A script using a source
# build unpacked the engine by hand and passed --engine on every call.
#
# Run after Build by build\StageBeside.targets, which the app and the CLI import. It reuses
# stage-engine.ps1 (the pinned release, downloaded once into .cache\engine and checked against its
# SHA-256) and stage-models.ps1 (the bundled set, from .cache\models). Each half is skipped when what
# is staged already matches, and nothing here fails the build: a missing cache or no network leaves a
# line saying what is missing and how to get it. /p:ReveleiStageBeside=false turns it off.
#
#   powershell -NoProfile -File build\stage-beside.ps1 -Out src\Revelei.Cli\bin\Debug\net10.0-windows10.0.19041.0\win-x64

param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Cache = ''
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if (-not $Cache) { $Cache = Join-Path $PSScriptRoot '..\.cache' }
$Out = $Out.TrimEnd('\', '/')
if (-not [IO.Path]::IsPathRooted($Out)) { $Out = Join-Path (Get-Location).Path $Out }
$Out = [IO.Path]::GetFullPath($Out)

# The engine: the release stage-engine.ps1 pins, recorded beside the DLLs so a new pin restages it.
$engine = Join-Path $Out 'engine'
$stamp = Join-Path $engine 'release.txt'
$release = ([regex]::Match((Get-Content -Raw (Join-Path $PSScriptRoot 'stage-engine.ps1')), "\`$release = '([^']+)'")).Groups[1].Value
$current = if (Test-Path $stamp) { (Get-Content -Raw $stamp).Trim() } else { '' }
if ($current -eq $release -and (Test-Path (Join-Path $engine 'stable-diffusion.dll'))) {
    Write-Host "stage-beside: engine $release already beside $Out"
} else {
    try {
        & (Join-Path $PSScriptRoot 'stage-engine.ps1') -Out $engine -Licenses (Join-Path $Out 'licenses') -Cache (Join-Path $Cache 'engine') | Out-Null
        [IO.File]::WriteAllText($stamp, $release) # Set-Content -NoNewline wrote nothing here, and said nothing
        Write-Host "stage-beside: engine $release staged beside $Out"
    } catch {
        Write-Host "stage-beside: no engine staged ($($_.Exception.Message)); pass --engine <folder>, or build again once the download can run"
    }
}

# The bundled models: copied when .cache\models holds them, and only when a meta.json differs.
$models = Join-Path $Out 'models'
$source = Join-Path $Cache 'models'
$required = @(& (Join-Path $PSScriptRoot 'stage-models.ps1') -List)
$missing = @($required | Where-Object { -not (Test-Path (Join-Path $source "$_\meta.json")) })
function Test-Stale([string]$name) {
    $staged = Join-Path $models "$name\meta.json"
    $cached = Join-Path $source "$name\meta.json"
    if (-not (Test-Path $staged)) { return $true }
    if (-not (Test-Path $cached)) { return $false }
    return (Get-FileHash $staged).Hash -ne (Get-FileHash $cached).Hash
}
$stale = @($required | Where-Object { Test-Stale $_ })
if ($stale.Count -eq 0) {
    Write-Host "stage-beside: bundled models already beside $Out"
} elseif ($missing.Count -gt 0) {
    Write-Host ("stage-beside: no bundled models staged; .cache\models lacks {0}. revelei-cli models download {1} fetches one into the models folder" -f ($missing -join ', '), $missing[0])
} else {
    try {
        & (Join-Path $PSScriptRoot 'stage-models.ps1') -Out $models -Models $source | Out-Null
        Write-Host "stage-beside: bundled models staged beside $Out"
    } catch {
        Write-Host "stage-beside: no bundled models staged ($($_.Exception.Message))"
    }
}
