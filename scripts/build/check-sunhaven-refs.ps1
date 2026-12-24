<#
.SYNOPSIS
    Verifies required Sun Haven reference DLLs exist at SUNHAVEN_PATH.

.DESCRIPTION
    This script is intended for local/self-hosted CI preflight checks.
    It does not modify files and exits non-zero when references are missing.

    Game assemblies are under Sun Haven_Data\Managed.
    BepInEx.dll and 0Harmony.dll live under BepInEx\core (same layout as Directory.Build.props).
#>

param(
    [Parameter(Mandatory = $false)]
    [string]$SunHavenPath = $env:SUNHAVEN_PATH
)

$ErrorActionPreference = "Stop"

if (-not $SunHavenPath) {
    Write-Error "SUNHAVEN_PATH is not set. Pass -SunHavenPath or set env var."
    exit 1
}

$managedPath = Join-Path $SunHavenPath "Sun Haven_Data\Managed"
if (-not (Test-Path $managedPath)) {
    Write-Error "Managed path not found: $managedPath"
    exit 1
}

$bepInExCorePath = Join-Path $SunHavenPath "BepInEx\core"
if (-not (Test-Path $bepInExCorePath)) {
    Write-Error "BepInEx core path not found: $bepInExCorePath"
    exit 1
}

# Game assemblies under Sun Haven_Data\Managed (Directory.Build.props ManagedPath).
$requiredManagedDlls = @(
    "Assembly-CSharp.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.dll",
    "Unity.TextMeshPro.dll",
    "mscorlib.dll",
    "System.dll",
    "System.Core.dll"
)

# BepInEx / Harmony live under BepInEx\core, not Managed.
$requiredBepInExDlls = @(
    "BepInEx.dll",
    "0Harmony.dll"
)

$missing = @()
foreach ($dll in $requiredManagedDlls) {
    $dllPath = Join-Path $managedPath $dll
    if (-not (Test-Path $dllPath)) {
        $missing += $dllPath
    }
}
foreach ($dll in $requiredBepInExDlls) {
    $dllPath = Join-Path $bepInExCorePath $dll
    if (-not (Test-Path $dllPath)) {
        $missing += $dllPath
    }
}

if ($missing.Count -gt 0) {
    Write-Host "Missing required references:" -ForegroundColor Red
    $missing | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

Write-Host "Reference preflight passed: Managed DLLs in $managedPath; BepInEx/Harmony in $bepInExCorePath" -ForegroundColor Green
