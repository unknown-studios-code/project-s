# Stops the load-test server listed in Logs/load-test/server.pid. Succeeds when none runs.
#
#   pwsh -NoProfile -File scripts/load-test/stop-server.ps1
#
# npm run load-test:stop runs this after stop-bots.ps1.
# The server gets SIGTERM, then SIGKILL if it still runs after a grace period. Only a process that still runs the
# project-s-server executable is stopped, so a process ID the system has reused is left alone.

[CmdletBinding()]
param(
    [string]$Distribution = ''
)

. "$PSScriptRoot/_lib.ps1"

Write-LoadTestHeader 'load test -- stop the server'

$Distribution = Resolve-WslDistribution $Distribution
$stopped = Stop-Players $Distribution @(Read-ProcessIdFile $script:ServerPidFile) $script:ServerExecutableName
Remove-Item -LiteralPath $script:ServerPidFile -ErrorAction SilentlyContinue

$message = if ($stopped -gt 0) { 'stopped the server.' } else { 'no server was running.' }
Write-Host "OK    $message" -ForegroundColor Green
