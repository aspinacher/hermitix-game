# Dev command temp-dir guard (C-drive temp forbidden) - PowerShell edition
# Usage 1 (subcommand): powershell -File tools\dev_env.ps1 dotnet build ...
# Usage 2 (dot-source): . .\tools\dev_env.ps1 ; then $env:TEMP points to workspace .tmp
#
# Rationale: point TEMP/TMP/TMPDIR to the workspace D-drive temp area (.tmp,
# excluded via .gitignore) so toolchain-internal temp files (MSBuild/NuGet/roslyn)
# never land on C: %TEMP%. Works even when C-drive temp is inaccessible.
# NOTE: ASCII-only on purpose - PowerShell 5.1 reads BOM-less scripts as ANSI.

$ErrorActionPreference = "Stop"

# --- Resolve workspace root (script lives in <root>\tools\) ---
$Root = Split-Path -Parent (Split-Path -Parent $PSCommandPath)
$TmpD = Join-Path $Root ".tmp"

function Ensure-TmpDir {
    $candidates = @($TmpD, "${TmpD}-fallback", (Join-Path (Get-Location) ".devtmp"))
    foreach ($c in $candidates) {
        try {
            New-Item -ItemType Directory -Force -Path $c -ErrorAction Stop | Out-Null
            $probe = Join-Path $c ".probe"
            Set-Content -Path $probe -Value "ok" -ErrorAction Stop
            Remove-Item $probe -Force -ErrorAction SilentlyContinue
            return $c
        } catch { continue }
    }
    throw "[dev_env] cannot create any writable temp dir; aborting (avoid falling back to C: TEMP)"
}

$Resolved = Ensure-TmpDir
$env:TEMP = $Resolved
$env:TMP  = $Resolved
$env:TMPDIR = $Resolved
$env:GODOT_DISABLE_CRASH_HANDLER = "1"

if ($args.Count -gt 0) {
    # subcommand mode: dev_env.ps1 <command> [args...]
    & $args[0] @($args | Select-Object -Skip 1)
    exit $LASTEXITCODE
}
# dot-source mode: exports only
Write-Host "[dev_env] TEMP/TMP/TMPDIR -> $Resolved"
