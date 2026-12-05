# Reports how many load-test bots are still connected: running, with their connection in their log.
#
#   pwsh -NoProfile -File scripts/load-test/get-bot-status.ps1
#
# A bot that loses its connection quits, so a bot that has dropped out no longer counts. Exits 0 when every started
# bot is connected, 1 otherwise.

[CmdletBinding()]
param(
    [string]$Distribution = ''
)

. "$PSScriptRoot/_lib.ps1"

$Distribution = Resolve-WslDistribution $Distribution
$status = Get-BotStatus $Distribution

if ($status.Started -gt 0 -and $status.Connected -eq $status.Started) {
    Write-Host "OK    $($status.Connected) of $($status.Started) bots connected." -ForegroundColor Green
    exit 0
}

Write-Host "FAIL  $($status.Connected) of $($status.Started) bots connected ($($status.Running) running)." -ForegroundColor Red
exit 1
