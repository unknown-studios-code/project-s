# Shared helpers for the load-test scripts in this folder; dot-sourced, never run directly.
# Needs PowerShell 7 and WSL2 with a Linux distribution that has bash. The distribution comes from -Distribution,
# else from PROJECT_S_WSL_DISTRIBUTION, else Ubuntu; never the WSL default, which Docker Desktop may have taken.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# wsl.exe writes UTF-16 to a pipe unless told otherwise.
$env:WSL_UTF8 = '1'

$script:ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$script:LogFolder = Join-Path $script:ProjectRoot 'Logs/load-test'
$script:ServerLogFile = Join-Path $script:LogFolder 'server.log'
$script:ServerPidFile = Join-Path $script:LogFolder 'server.pid'
$script:BotPidFile = Join-Path $script:LogFolder 'bots.pid'
$script:ServerExecutableName = 'project-s-server'
$script:BotExecutableName = 'project-s-bot'

# ClientBootstrap logs this line once a bot's connection has started.
$script:BotConnectedLine = 'Bot connected to'

# Prints a section header for script output.
function Write-LoadTestHeader {
    param([string]$Text)
    Write-Host ''
    Write-Host "== $Text" -ForegroundColor Cyan
}

# The distribution to run in, after checking WSL has it.
function Resolve-WslDistribution {
    param([string]$Distribution)

    if (-not $Distribution) {
        $Distribution = if ($env:PROJECT_S_WSL_DISTRIBUTION) { $env:PROJECT_S_WSL_DISTRIBUTION } else { 'Ubuntu' }
    }

    if (-not (Get-Command wsl.exe -ErrorAction SilentlyContinue)) {
        throw 'wsl.exe was not found. Install WSL2 and a Linux distribution: wsl --install -d Ubuntu'
    }

    $installed = @(& wsl.exe --list --quiet | ForEach-Object { $_.Trim([char]0, ' ') } | Where-Object { $_ })
    if ($installed -notcontains $Distribution) {
        throw "WSL has no distribution named '$Distribution' (installed: $($installed -join ', ')). Install one with 'wsl --install -d Ubuntu', or pass -Distribution <name> or set PROJECT_S_WSL_DISTRIBUTION."
    }

    return $Distribution
}

# The path a Windows file has inside WSL, such as /mnt/d/... for D:\...
function ConvertTo-WslPath {
    param([string]$Distribution, [string]$Path)

    $linuxPath = & wsl.exe -d $Distribution --exec wslpath -a ($Path.Replace('\', '/')) | Select-Object -First 1
    if ($LASTEXITCODE -ne 0 -or -not $linuxPath) {
        throw "WSL could not translate the path $Path."
    }

    return $linuxPath.Trim()
}

# A path from a parameter, relative to the repository root unless it is absolute.
function Resolve-ProjectPath {
    param([string]$Path)
    return [IO.Path]::GetFullPath($Path, $script:ProjectRoot)
}

# The Linux player in a build folder, named <Name>.x86_64. Unity names a player after the product (project-s.x86_64)
# unless the build path names it, and the metrics agent tells the server from the bots by executable name, so a
# single player under another name is renamed, with its _Data folder, which must keep the executable's name.
function Resolve-PlayerExecutable {
    param([string]$BuildFolder, [string]$Name)

    $expected = Join-Path $BuildFolder "$Name.x86_64"
    if (Test-Path -LiteralPath $expected) {
        return $expected
    }

    $players = @(Get-ChildItem -LiteralPath $BuildFolder -Filter '*.x86_64' -File -ErrorAction SilentlyContinue)
    if ($players.Count -ne 1) {
        throw "No Linux player in ${BuildFolder}: build it there first (expected $Name.x86_64, or one *.x86_64 to rename; found $($players.Count))."
    }

    $player = $players[0]
    Rename-Item -LiteralPath (Join-Path $BuildFolder "$($player.BaseName)_Data") -NewName "${Name}_Data"
    Rename-Item -LiteralPath $player.FullName -NewName "$Name.x86_64"
    Write-Host "Renamed $($player.Name) to $Name.x86_64, and its _Data folder with it."
    return $expected
}

# Starts a command in WSL in its own hidden console. That wsl.exe lives as long as the command does, which keeps the
# distribution up, and closing the terminal that ran this script stops nothing.
function Start-HiddenWslCommand {
    param([string]$Distribution, [string[]]$Command)

    $arguments = foreach ($argument in @('-d', $Distribution, '--exec') + $Command) {
        if ($argument.Contains('"')) {
            throw "A WSL argument may not contain a double quote: $argument"
        }
        "`"$argument`""
    }

    Start-Process -FilePath 'wsl.exe' -ArgumentList ($arguments -join ' ') -WindowStyle Hidden | Out-Null
}

# Why taskset in the distribution refuses a CPU list such as 0-1 or 2-11, or '' when it accepts the list.
function Test-CpuList {
    param([string]$Distribution, [string]$CpuList)

    $answer = & wsl.exe -d $Distribution --exec taskset -c $CpuList true 2>&1
    if ($LASTEXITCODE -eq 0) {
        return ''
    }

    return "taskset in $Distribution refused the CPU list '$CpuList' ($answer). Use CPUs from 0 to nproc - 1, such as 0-1 or 2-11."
}

# The command behind a taskset prefix that pins it, and every process it starts, to a CPU list such as 0-1 or 2-11;
# the command unchanged when the list is empty. The list is checked first, so a wrong one fails here rather than in a
# hidden console.
function Add-CpuAffinity {
    param([string]$Distribution, [string]$CpuList, [string[]]$Command)

    if (-not $CpuList) {
        return $Command
    }

    $problem = Test-CpuList $Distribution $CpuList
    if ($problem) {
        throw $problem
    }

    return @('taskset', '-c', $CpuList) + $Command
}

# The process IDs a pid file lists, one per line, first on the line.
function Read-ProcessIdFile {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        return @()
    }

    return @(Get-Content -LiteralPath $Path | ForEach-Object { ($_ -split '\s+')[0] } | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ })
}

# The IDs among ProcessIds that still run the named executable. The check on the command line keeps a reused ID from
# being taken for a bot or the server; the process name is no help, as Linux cuts it to 15 characters.
function Get-RunningPlayerIds {
    param([string]$Distribution, [int[]]$ProcessIds, [string]$Name)

    if ($ProcessIds.Count -eq 0) {
        return @()
    }

    $lines = & wsl.exe -d $Distribution --exec ps -o 'pid=,args=' -p ($ProcessIds -join ',')
    $running = foreach ($line in @($lines)) {
        $fields = $line.Trim() -split '\s+', 2
        if ($fields.Count -eq 2 -and $fields[1] -like "*/$Name.x86_64*") {
            [int]$fields[0]
        }
    }

    return @($running)
}

# Sends SIGTERM to the processes, then SIGKILL to any still running after the grace period.
function Stop-Players {
    param([string]$Distribution, [int[]]$ProcessIds, [string]$Name, [int]$GraceSeconds = 10)

    $running = @(Get-RunningPlayerIds $Distribution $ProcessIds $Name)
    if ($running.Count -eq 0) {
        return 0
    }

    & wsl.exe -d $Distribution --exec kill -TERM @running | Out-Null
    $deadline = (Get-Date).AddSeconds($GraceSeconds)
    while ((Get-Date) -lt $deadline -and @(Get-RunningPlayerIds $Distribution $running $Name).Count -gt 0) {
        Start-Sleep -Milliseconds 500
    }

    $remaining = @(Get-RunningPlayerIds $Distribution $running $Name)
    if ($remaining.Count -gt 0) {
        & wsl.exe -d $Distribution --exec kill -KILL @remaining | Out-Null
    }

    return $running.Count
}

# How many bots from bots.pid still run and have logged their connection.
function Get-BotStatus {
    param([string]$Distribution)

    $started = @()
    if (Test-Path -LiteralPath $script:BotPidFile) {
        $started = @(Get-Content -LiteralPath $script:BotPidFile | Where-Object { $_ -match '^\d+\s+\d+$' })
    }

    $running = @(Get-RunningPlayerIds $Distribution @(Read-ProcessIdFile $script:BotPidFile) $script:BotExecutableName)
    $connected = 0
    foreach ($line in $started) {
        $processId, $index = [int[]]($line -split '\s+')
        $log = Join-Path $script:LogFolder ('bot-{0:D3}.log' -f $index)
        $isConnected = (Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -SimpleMatch $script:BotConnectedLine -Quiet)
        if ($running -contains $processId -and $isConnected) {
            $connected++
        }
    }

    return [pscustomobject]@{ Started = $started.Count; Running = $running.Count; Connected = $connected }
}
