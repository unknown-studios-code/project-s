# Starts load-test bots under WSL2, then reports how many connected to the server.
#
#   npm run load-test:bots -- -Count 10
#   npm run load-test:bots -- -Count 50 -Address 127.0.0.1 -Port 7770 -SeedBase 100 -StaggerMilliseconds 250
#   npm run load-test:bots -- -Count 50 -Append -Cores 2-11
#
# Build the LinuxBotClient profile into Build/LinuxBotClient/ first, and start the server (npm run load-test:server).
# Each bot is a headless client (-batchmode -nographics -bot) with its own seed, SeedBase + its number from 1, and its
# own log, Logs/load-test/bot-001.log and on; their process IDs go to Logs/load-test/bots.pid. A bot never
# reconnects: one that loses its connection quits, and get-bot-status.ps1 counts the ones still connected.
# -Append adds the bots to the ones already running, numbered on from the last bot started, as run-load-steps.ps1
# does at each step; without it, bots still running refuse the start. -Cores pins the bots to a CPU list of the
# distribution (taskset -c).
# Exits 0 once every bot has connected, 1 when some have not within the timeout.

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateRange(1, 1000)]
    [int]$Count,

    [string]$Address = '127.0.0.1',

    [ValidateRange(1, 65535)]
    [int]$Port = 7770,

    [ValidateRange(0, 1000000)]
    [int]$SeedBase = 0,

    [ValidateRange(0, 60000)]
    [int]$StaggerMilliseconds = 500,

    [ValidateRange(1, 3600)]
    [int]$ConnectTimeoutSeconds = 60,

    [string]$BuildFolder = 'Build/LinuxBotClient',

    [switch]$Append,

    [string]$Cores = '',

    [string]$Distribution = ''
)

. "$PSScriptRoot/_lib.ps1"

$PollSeconds = 2

Write-LoadTestHeader "load test -- start $Count bots against ${Address}:$Port"

$Distribution = Resolve-WslDistribution $Distribution
$running = @(Get-RunningPlayerIds $Distribution @(Read-ProcessIdFile $script:BotPidFile) $script:BotExecutableName)
if ($running.Count -gt 0 -and -not $Append) {
    Write-Host "FAIL  $($running.Count) bots from the last start still run. Stop them first: npm run load-test:stop" -ForegroundColor Red
    exit 1
}

$executable = Resolve-PlayerExecutable (Resolve-ProjectPath $BuildFolder) $script:BotExecutableName
New-Item -ItemType Directory -Force -Path $script:LogFolder | Out-Null

# The connected count covers every bot in bots.pid, so an appended start waits for the ones already connected too.
$firstBot = 1
$expected = $Count
if ($Append) {
    $before = Get-BotStatus $Distribution
    $firstBot = $before.Started + 1
    $expected = $before.Connected + $Count
}
else {
    $previousRun = @((Join-Path $script:LogFolder 'bot-*.log'), (Join-Path $script:LogFolder 'bots-launcher.log'), $script:BotPidFile)
    Remove-Item -Path $previousRun -ErrorAction SilentlyContinue
}

$command = @(
    'bash',
    (ConvertTo-WslPath $Distribution (Join-Path $PSScriptRoot 'start-bots.sh')),
    (ConvertTo-WslPath $Distribution $executable),
    (ConvertTo-WslPath $Distribution $script:LogFolder),
    (ConvertTo-WslPath $Distribution $script:BotPidFile),
    "$Count",
    $Address,
    "$Port",
    "$SeedBase",
    "$StaggerMilliseconds",
    "$firstBot"
)
Start-HiddenWslCommand $Distribution (Add-CpuAffinity $Distribution $Cores $command)

# Every bot gets the timeout from its own start, so the deadline grows with the stagger.
$deadline = (Get-Date).AddMilliseconds($StaggerMilliseconds * ($Count - 1)).AddSeconds($ConnectTimeoutSeconds)
$status = Get-BotStatus $Distribution
while ($status.Connected -lt $expected -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds $PollSeconds
    $status = Get-BotStatus $Distribution
    Write-Host "      $($status.Connected) of $expected bots connected ($($status.Started) started, $($status.Running) running)"
}

if ($status.Connected -ge $expected) {
    Write-Host "OK    $($status.Connected) of $expected bots connected. Logs: $script:LogFolder" -ForegroundColor Green
    exit 0
}

Write-Host "FAIL  $($status.Connected) of $expected bots connected. Read the bot logs in $script:LogFolder." -ForegroundColor Red
exit 1
