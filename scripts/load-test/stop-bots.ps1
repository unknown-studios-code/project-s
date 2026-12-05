# Stops the load-test bots listed in Logs/load-test/bots.pid. Succeeds when none run.
#
#   pwsh -NoProfile -File scripts/load-test/stop-bots.ps1
#
# npm run load-test:stop runs this, then stop-server.ps1.
# Each bot gets SIGTERM, then SIGKILL if it still runs after a grace period. Only a process that still runs the
# project-s-bot executable is stopped, so a process ID the system has reused is left alone.

[CmdletBinding()]
param(
    [string]$Distribution = ''
)

. "$PSScriptRoot/_lib.ps1"

Write-LoadTestHeader 'load test -- stop the bots'

$Distribution = Resolve-WslDistribution $Distribution
$stopped = Stop-Players $Distribution @(Read-ProcessIdFile $script:BotPidFile) $script:BotExecutableName
Remove-Item -LiteralPath $script:BotPidFile -ErrorAction SilentlyContinue

Write-Host "OK    stopped $stopped bots." -ForegroundColor Green
