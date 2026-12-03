# Shared helpers for the unity-* scripts in this folder; dot-sourced, never run directly.
# Needs PowerShell 7 and the Unity CLI (`unity`) on PATH.

Set-StrictMode -Version Latest

$script:ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

# Prints a section header for script output.
function Write-UnityHeader {
    param([string]$Text)
    Write-Host ''
    Write-Host "== $Text" -ForegroundColor Cyan
}

# Runs a `unity command` against the open Editor and returns its JSON output as an object, or $null.
function Invoke-UnityPipeline {
    param(
        [Parameter(Mandatory)][string[]]$Command,
        [string[]]$Arguments = @()
    )

    $argv = @('command') + $Command + @('--caller', 'script', '--project-path', $script:ProjectRoot) + $Arguments + @('--format', 'json', '--no-banner')
    $raw = & unity @argv 2>$null | Out-String

    try {
        return $raw | ConvertFrom-Json
    }
    catch {
        return $null
    }
}

# True when an Editor has this project open and is ready for commands.
function Test-UnityEditorOpen {
    $raw = & unity status --project-path $script:ProjectRoot --format json --no-banner 2>$null | Out-String

    try {
        $status = $raw | ConvertFrom-Json
    }
    catch {
        return $false
    }

    if (-not $status.success -or $null -eq $status.data) { return $false }

    $instances = @($status.data.instances)
    return ($instances.Count -gt 0 -and $instances[0].state -eq 'ready')
}

# A test run against a broken compile would execute the previously built assemblies, so every
# test run passes this gate first.
function Invoke-UnityRecompileGate {
    Write-UnityHeader 'unity recompile'

    & unity recompile $script:ProjectRoot --no-banner
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'FAIL  the project does not compile.' -ForegroundColor Red
        return $false
    }

    return $true
}
