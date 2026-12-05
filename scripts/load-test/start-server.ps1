# Starts the Linux dedicated server build under WSL2 for a load test, in the background.
#
#   npm run load-test:server
#   npm run load-test:server -- -Distribution Ubuntu-24.04
#   npm run load-test:server -- -BuildFolder Build/LinuxServer -ConfigPath Assets/_Project/Data/Server/ServerConfig.json
#
# Build the LinuxServer profile into Build/LinuxServer/ first. The server runs headless and reads the
# ServerConfig.json the build step copied next to it, or -ConfigPath. Its log goes to Logs/load-test/server.log, the
# file the metrics agent tails, and its process ID to Logs/load-test/server.pid; npm run load-test:stop stops it.
# Exits 0 once the server process has started, or when one already runs.

[CmdletBinding()]
param(
    [string]$BuildFolder = 'Build/LinuxServer',

    [string]$ConfigPath = '',

    [string]$Distribution = ''
)

. "$PSScriptRoot/_lib.ps1"

$StartTimeoutSeconds = 15

Write-LoadTestHeader 'load test -- start the server'

$Distribution = Resolve-WslDistribution $Distribution
$running = @(Get-RunningPlayerIds $Distribution @(Read-ProcessIdFile $script:ServerPidFile) $script:ServerExecutableName)
if ($running.Count -gt 0) {
    Write-Host "OK    the server already runs (process $($running[0]))." -ForegroundColor Green
    exit 0
}

$executable = Resolve-PlayerExecutable (Resolve-ProjectPath $BuildFolder) $script:ServerExecutableName
New-Item -ItemType Directory -Force -Path $script:LogFolder | Out-Null
Remove-Item -LiteralPath $script:ServerPidFile -ErrorAction SilentlyContinue

$command = @(
    'bash',
    (ConvertTo-WslPath $Distribution (Join-Path $PSScriptRoot '_run-with-pid-file.sh')),
    (ConvertTo-WslPath $Distribution $script:ServerPidFile),
    (ConvertTo-WslPath $Distribution $executable),
    '-batchmode',
    '-nographics',
    '-logFile',
    (ConvertTo-WslPath $Distribution $script:ServerLogFile)
)
if ($ConfigPath) {
    $command += @('-serverConfig', (ConvertTo-WslPath $Distribution (Resolve-ProjectPath $ConfigPath)))
}

Start-HiddenWslCommand $Distribution $command

$deadline = (Get-Date).AddSeconds($StartTimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    $started = @(Get-RunningPlayerIds $Distribution @(Read-ProcessIdFile $script:ServerPidFile) $script:ServerExecutableName)
    if ($started.Count -gt 0) {
        Write-Host "OK    the server runs in $Distribution (process $($started[0])); its log is $script:ServerLogFile." -ForegroundColor Green
        exit 0
    }

    Start-Sleep -Milliseconds 500
}

Write-Host "FAIL  the server did not start within $StartTimeoutSeconds s. Read $script:ServerLogFile." -ForegroundColor Red
exit 1
