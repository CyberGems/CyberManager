# Desktop end-to-end test for CyberManager
#
# Starts the built app over a throwaway profile and drives its real window
# through UI Automation (FlaUI): it opens Settings, picks the Light theme,
# exercises the Startup and Services tabs, terminates an isolated process tree
# through the app's own context menu, quits through the close dialog, then
# proves the change reached settings.json and survives a relaunch.
#
# The run never touches the user's profile or their real autostart entry: the
# isolated profile makes the app skip its startup autostart repair, and the
# test restores the Run entry if anything did change it.
#
# Usage: pwsh -File scripts/Test-DesktopE2E.ps1 [-Configuration Debug]
# Requires a prior build of src/CyberManager.UI (the script builds it by default).
param(
    [string]$Configuration = 'Debug',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'tests/CyberManager.Desktop.E2E/CyberManager.Desktop.E2E.csproj'

if (-not $SkipBuild) {
    dotnet build (Join-Path $repo 'src/CyberManager.UI/CyberManager.UI.csproj') -c $Configuration -v m
    if ($LASTEXITCODE -ne 0) { throw 'CyberManager build failed.' }
}

dotnet run --project $project -c $Configuration
if ($LASTEXITCODE -ne 0) { throw 'Desktop E2E failed.' }
