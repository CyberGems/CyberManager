#Requires -Version 5.1
param(
    [string[]]$Langs = @('en', 'es'),
    [string]$OutDir = 'C:\CyberGems\_AgentsTemp\captures\CyberManager\raw',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $PSScriptRoot 'capture-shots\CyberManagerCapture.csproj'
$exe = Join-Path $PSScriptRoot 'capture-shots\bin\Debug\net10.0-windows\cybermanager-capture.exe'

$langList = @($Langs | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
if (-not $langList.Count) {
    throw 'At least one language is required (-Langs en,es).'
}

if (-not $SkipBuild) {
    Write-Host 'Building CyberManager capture host...'
    dotnet build $csproj -c Debug --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Capture host build failed with exit code $LASTEXITCODE"
    }
}

if (-not (Test-Path $exe)) {
    throw "Capture host executable not found: $exe"
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Write-Host "Capturing CyberManager ($($langList -join ',')) -> $OutDir"
& $exe --langs ($langList -join ',') --out $OutDir
if ($LASTEXITCODE -ne 0) {
    throw "Capture host exited with code $LASTEXITCODE"
}

$views = @('main', 'main-light', 'main-gray', 'compact', 'widget', 'alerts', 'performance', 'disks', 'startup', 'services', 'settings', 'shortcuts', 'tray')
$missing = @()
foreach ($lang in $langList) {
    foreach ($view in $views) {
        $file = Join-Path $OutDir "$view-$lang.png"
        if (-not (Test-Path $file) -or (Get-Item $file).Length -eq 0) {
            $missing += "$view-$lang.png"
        }
    }
}

if ($missing.Count -gt 0) {
    throw "Missing or empty captures: $($missing -join ', ')"
}

Write-Host "Captured $($langList.Count * $views.Count) PNGs successfully."
