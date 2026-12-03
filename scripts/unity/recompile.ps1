# Recompiles through the open Editor so the generated .csproj files list every script before
# `dotnet format` reads them. With no Editor open there is nothing to refresh: it says so and
# succeeds, because the .csproj files only change when the Editor compiles.
#
#   npm run unity:recompile

. "$PSScriptRoot/_lib.ps1"

if (-not (Test-UnityEditorOpen)) {
    Write-Host 'SKIP  no Editor has the project open; the .csproj files are as fresh as the last compile.' -ForegroundColor Yellow
    exit 0
}

if (-not (Invoke-UnityRecompileGate)) {
    exit 1
}
