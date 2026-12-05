# Runs Grafana Alloy under WSL2 with ops/grafana/alloy/config.alloy, in the foreground; Ctrl+C stops it.
#
#   npm run ops:alloy
#   npm run ops:alloy -- -Distribution Ubuntu-24.04
#   npm run ops:alloy -- -ServerLog Logs/load-test/server.log
#
# Alloy scrapes the dedicated server's /metrics, the host and the server and bot processes, tails the server log and
# pushes everything to Grafana Cloud. Install Alloy in the distribution first (ops/grafana/README.md). The Grafana
# Cloud URLs, users and token are read from the Windows environment variables below and handed to WSL for this run
# only, through WSLENV; this script never prints or writes them. Alloy keeps its state in /var/tmp/project-s-alloy.

[CmdletBinding()]
param(
    [string]$Distribution = '',

    [string]$ServerLog = 'Logs/load-test/server.log'
)

. "$PSScriptRoot/_lib.ps1"

$ConfigPath = 'ops/grafana/alloy/config.alloy'
$StoragePath = '/var/tmp/project-s-alloy'
$RequiredVariables = @(
    'GRAFANA_CLOUD_PROMETHEUS_URL',
    'GRAFANA_CLOUD_PROMETHEUS_USER',
    'GRAFANA_CLOUD_LOKI_URL',
    'GRAFANA_CLOUD_LOKI_USER',
    'GRAFANA_CLOUD_API_TOKEN'
)
$OptionalVariables = @('PROJECT_S_HOST', 'PROJECT_S_ENVIRONMENT')

Write-LoadTestHeader 'ops -- run Grafana Alloy'

$missing = @($RequiredVariables | Where-Object { -not [Environment]::GetEnvironmentVariable($_) })
if ($missing.Count -gt 0) {
    Write-Host "FAIL  set these environment variables first (ops/grafana/README.md): $($missing -join ', ')." -ForegroundColor Red
    exit 1
}

$Distribution = Resolve-WslDistribution $Distribution
& wsl.exe -d $Distribution --exec sh -c 'command -v alloy' | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host "FAIL  alloy is not installed in $Distribution. Install it as ops/grafana/README.md says." -ForegroundColor Red
    exit 1
}

$env:PROJECT_S_SERVER_LOG = ConvertTo-WslPath $Distribution (Resolve-ProjectPath $ServerLog)
$forwarded = @($RequiredVariables + $OptionalVariables + 'PROJECT_S_SERVER_LOG' |
        Where-Object { [Environment]::GetEnvironmentVariable($_) } |
        ForEach-Object { "$_/u" })
$env:WSLENV = (@($env:WSLENV) + $forwarded | Where-Object { $_ }) -join ':'

$projectFolder = ConvertTo-WslPath $Distribution $script:ProjectRoot
$config = ConvertTo-WslPath $Distribution (Resolve-ProjectPath $ConfigPath)
Write-Host "Alloy runs in $Distribution; its UI is http://127.0.0.1:12345. The server log is $env:PROJECT_S_SERVER_LOG."

& wsl.exe -d $Distribution --cd $projectFolder --exec alloy run $config "--storage.path=$StoragePath"
exit $LASTEXITCODE
