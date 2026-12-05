# Runs the M0 load steps under WSL2: starts the dedicated server, adds bots up to each step, lets them settle, holds
# the step, and stops at the first step that fails.
#
#   npm run load-test:steps
#   npm run load-test:steps -- -Steps 50,100,150,200 -SettleMinutes 2 -StepMinutes 10
#   npm run load-test:steps -- -ServerCores 0-3 -BotCores 4-11 -NetemDelayMilliseconds 75
#   npm run load-test:steps -- -Steps 150 -SettleMinutes 10 -StepMinutes 50
#
# scripts/load-test/README.md is the run guide: build LinuxServer and LinuxBotClient and start Alloy first. A step
# fails when more than 5% of its bots are not connected, when the server stops, or when less than 10% of the
# distribution's memory is available. Each step prints its windows in UTC, to read the Grafana dashboard over, and
# what this script reads itself from the server's /metrics and from /proc. -ServerCores and -BotCores pin the server
# and the bots to CPU lists of the distribution (taskset -c). -NetemDelayMilliseconds delays every packet on the
# distribution's loopback as root, so the round trip between bots and server grows by twice the value. The bots, the
# server and the delay are removed at the end; the output is kept in Logs/load-test/load-steps.log.
# Exits 0 when every step passes, 1 when a step fails or the run cannot start.

[CmdletBinding()]
param(
    # A text list, such as 50,100,150,200: pwsh -File reads 50,100 given to an [int[]] as the number 50100.
    [string]$Steps = '50,100,150,200',

    [ValidateRange(0, 1440)]
    [double]$SettleMinutes = 2,

    [ValidateRange(0.1, 1440)]
    [double]$StepMinutes = 10,

    [string]$ServerCores = '',

    [string]$BotCores = '',

    [ValidateRange(0, 5000)]
    [int]$NetemDelayMilliseconds = 0,

    [string]$ConfigPath = '',

    [ValidateRange(1, 65535)]
    [int]$MetricsPort = 9464,

    [string]$Distribution = ''
)

. "$PSScriptRoot/_lib.ps1"

# The server's longest-tick gauge covers a 5-second window (Metrics.MaxWindowSeconds), so a sample every 5 seconds
# reads most windows.
$PollSeconds = 5
$ProgressSeconds = 60
$MetricsTimeoutSeconds = 60
$MaximumLostRatio = 0.05
$MinimumAvailableMemoryRatio = 0.10
# netem holds 1000 delayed packets by default and drops the rest. 200 bots and the server exchange about 12,000
# packets a second over lo, about 900 of them in flight at 75 ms, so the queue gets room for bursts.
$NetemPacketLimit = 100000
$Invariant = [Globalization.CultureInfo]::InvariantCulture
$SampleScript = Join-Path $PSScriptRoot '_read-load-sample.sh'
$TranscriptFile = Join-Path $script:LogFolder 'load-steps.log'

# The bot counts in -Steps: whole numbers from 1 to 1000, each above the one before.
function ConvertTo-StepList {
    param([string]$Text)

    $counts = @($Text -split '[,\s]+' | Where-Object { $_ })
    $previous = 0
    foreach ($count in $counts) {
        if ($count -notmatch '^\d{1,4}$' -or [int]$count -gt 1000 -or [int]$count -le $previous) {
            throw "-Steps takes bot counts from 1 to 1000, each above the one before, such as 50,100,150,200 (got '$Text')."
        }
        $previous = [int]$count
    }

    if ($counts.Count -eq 0) {
        throw '-Steps needs at least one bot count, such as 50,100,150,200.'
    }

    return [int[]]$counts
}

# A number in the invariant culture, or n/a when it could not be measured.
function Format-Number {
    param($Value, [int]$Decimals = 1)

    if ($null -eq $Value -or [double]::IsNaN($Value) -or [double]::IsInfinity($Value)) {
        return 'n/a'
    }

    return ([double]$Value).ToString("F$Decimals", $Invariant)
}

# A Unix time in seconds as UTC, the form Grafana's absolute time range takes with the dashboard set to UTC.
function Format-UtcTime {
    param($UnixSeconds)

    if ($null -eq $UnixSeconds) {
        return 'n/a'
    }

    $time = [DateTimeOffset]::FromUnixTimeMilliseconds([long]($UnixSeconds * 1000)).UtcDateTime
    return $time.ToString('yyyy-MM-dd HH:mm:ss', $Invariant) + ' UTC'
}

# One sample: the time, memory and server metrics from the sample script, each metric summed over its labels, and the
# connected bots. A value that could not be read is $null: no server memory means the server no longer runs, no ticks
# means its metrics endpoint did not answer.
function Read-LoadSample {
    $serverIds = @(Read-ProcessIdFile $script:ServerPidFile)
    $serverId = if ($serverIds.Count -gt 0) { $serverIds[0] } else { 0 }
    $lines = & wsl.exe -d $Distribution --exec bash $script:SampleScriptPath "$MetricsPort" "$serverId" $script:ServerExecutableName

    $values = @{}
    foreach ($line in @($lines)) {
        $number = 0.0
        if ($line -match '^([A-Za-z_:][A-Za-z0-9_:]*)(\{[^}]*\})?\s+(\S+)$' -and
            [double]::TryParse($Matches[3], [Globalization.NumberStyles]::Float, $Invariant, [ref]$number)) {
            $values[$Matches[1]] = $number + ($values[$Matches[1]] ?? 0.0)
        }
    }

    $hasMetrics = $values.ContainsKey('project_s_ticks_total')
    $bots = Get-BotStatus $Distribution
    return [pscustomobject]@{
        Time              = $values['load_test_time_seconds']
        HostTotalKib      = $values['load_test_host_memory_total_kibibytes']
        HostAvailableKib  = $values['load_test_host_memory_available_kibibytes']
        ServerResidentKib = $values['load_test_server_resident_kibibytes']
        Players           = $values['project_s_players']
        Ticks             = $values['project_s_ticks_total']
        TickRateHertz     = $values['project_s_tick_rate_configured_hertz']
        TickSecondsSum    = $values['project_s_tick_duration_seconds_sum']
        TickSecondsMax    = $values['project_s_tick_duration_seconds_max']
        Rejections        = if ($hasMetrics) { $values['project_s_request_rejections_total'] ?? 0.0 } else { $null }
        SentBytes         = $values['project_s_network_sent_bytes_total']
        ReceivedBytes     = $values['project_s_network_received_bytes_total']
        BotsConnected     = $bots.Connected
    }
}

# The share of the distribution's memory still available, or $null when /proc/meminfo could not be read.
function Get-AvailableMemoryRatio {
    param($Sample)

    if (-not $Sample.HostTotalKib -or $null -eq $Sample.HostAvailableKib) {
        return $null
    }

    return $Sample.HostAvailableKib / $Sample.HostTotalKib
}

# Why the step fails at this sample, or '' while it holds.
function Test-StepFailure {
    param($Sample, [int]$Target)

    if ($null -eq $Sample.Time) {
        return "$Distribution did not answer: wsl.exe returned no sample."
    }

    if ($null -eq $Sample.ServerResidentKib) {
        return "the server no longer runs. Read $script:ServerLogFile."
    }

    $available = Get-AvailableMemoryRatio $Sample
    if ($null -ne $available -and $available -lt $MinimumAvailableMemoryRatio) {
        return "only $(Format-Number (100 * $available))% of the distribution's memory is available, under 10%."
    }

    $lost = $Target - $Sample.BotsConnected
    if ($lost -gt $Target * $MaximumLostRatio) {
        return "$lost of $Target bots are not connected, more than 5%. Read the bot logs in $script:LogFolder."
    }

    return ''
}

# Real ticks per second between two samples with metrics.
function Get-TickRate {
    param($From, $To)
    return ($To.Ticks - $From.Ticks) / ($To.Time - $From.Time)
}

# Samples every $PollSeconds for $Seconds, the first sample at once, adding each to $Samples and printing progress
# every minute. Returns why the step failed, or '' when it held.
function Watch-Step {
    param([int]$Target, [double]$Seconds, [Collections.Generic.List[object]]$Samples)

    $clock = [Diagnostics.Stopwatch]::StartNew()
    $nextProgress = 0
    $previous = $null
    while ($true) {
        $sample = Read-LoadSample
        $Samples.Add($sample)
        $failure = Test-StepFailure $sample $Target
        if ($failure) {
            return $failure
        }

        if ($clock.Elapsed.TotalSeconds -ge $nextProgress) {
            $tickRate = if ($null -ne $previous -and $null -ne $sample.Ticks) { Get-TickRate $previous $sample } else { $null }
            $available = Get-AvailableMemoryRatio $sample
            $availablePercent = if ($null -ne $available) { 100 * $available } else { $null }
            Write-Host ("      {0}  {1} of {2} bots connected, {3} players, {4} ticks/s, {5}% memory available" -f
                (Format-UtcTime $sample.Time), $sample.BotsConnected, $Target, (Format-Number $sample.Players 0),
                (Format-Number $tickRate), (Format-Number $availablePercent 0))
            $nextProgress += $ProgressSeconds
        }

        if ($null -ne $sample.Ticks) {
            $previous = $sample
        }

        $remaining = $Seconds - $clock.Elapsed.TotalSeconds
        if ($remaining -le 0) {
            return ''
        }

        Start-Sleep -Milliseconds ([int](1000 * [Math]::Min($PollSeconds, $remaining)))
    }
}

# Prints the step's windows and numbers and returns its row of the results table. The steady numbers come from the
# hold's samples with metrics: rates from the counter deltas between its first and last sample, the tick rate minimum
# over each 5-second interval, the longest tick from the sampled windows.
function Measure-Step {
    param([int]$Number, [int]$Target, [double]$StartTime, [object[]]$StepSamples, [object[]]$HoldSamples, [string]$Failure)

    $last = $StepSamples[-1]
    $hold = @($HoldSamples | Where-Object { $null -ne $_.Ticks -and $null -ne $_.Time })
    $players = $tickRateMin = $tickRateAverage = $tickAverage = $tickMax = $rejections = $sent = $received = $null
    $residentStart = $residentEnd = $growth = $null
    if ($hold.Count -ge 2) {
        $first = $hold[0]
        $end = $hold[-1]
        $seconds = $end.Time - $first.Time
        $ticks = $end.Ticks - $first.Ticks
        $players = ($hold | Measure-Object -Property Players -Average).Average
        $tickRateMin = (@(for ($i = 1; $i -lt $hold.Count; $i++) { Get-TickRate $hold[$i - 1] $hold[$i] }) | Measure-Object -Minimum).Minimum
        $tickRateAverage = $ticks / $seconds
        $tickAverage = if ($ticks -gt 0) { 1000 * ($end.TickSecondsSum - $first.TickSecondsSum) / $ticks } else { $null }
        $tickMax = 1000 * ($hold | Measure-Object -Property TickSecondsMax -Maximum).Maximum
        $rejections = $end.Rejections - $first.Rejections
        if ($players -gt 0) {
            $sent = ($end.SentBytes - $first.SentBytes) / $seconds / $players
            $received = ($end.ReceivedBytes - $first.ReceivedBytes) / $seconds / $players
        }
    }

    $resident = @($HoldSamples | Where-Object { $null -ne $_.ServerResidentKib })
    if ($resident.Count -ge 1) {
        $residentStart = $resident[0].ServerResidentKib / 1024
        $residentEnd = $resident[-1].ServerResidentKib / 1024
        $growth = if ($residentStart -gt 0) { 100 * ($residentEnd - $residentStart) / $residentStart } else { $null }
    }

    $availableRatios = @($StepSamples | ForEach-Object { Get-AvailableMemoryRatio $_ } | Where-Object { $null -ne $_ })
    $availableMin = if ($availableRatios.Count -gt 0) { 100 * ($availableRatios | Measure-Object -Minimum).Minimum } else { $null }
    $hostUsed = if ($last.HostTotalKib) { ($last.HostTotalKib - $last.HostAvailableKib) / 1024 } else { $null }
    $configured = $last.TickRateHertz ?? $script:ConfiguredTickRate
    $halfInterval = if ($configured) { 500 / $configured } else { $null }
    $holdStart = if ($HoldSamples.Count -gt 0) { Format-UtcTime $HoldSamples[0].Time } else { 'not reached' }
    $holdEnd = if ($HoldSamples.Count -gt 0) { Format-UtcTime $HoldSamples[-1].Time } else { 'not reached' }
    $lost = [int]($Target - $last.BotsConnected)

    Write-Host "      step window    $(Format-UtcTime $StartTime) to $(Format-UtcTime $last.Time), from the first bot added"
    Write-Host "      hold window    $holdStart to $holdEnd, the steady part to read the dashboard over"
    Write-Host "      bots           $($last.BotsConnected) of $Target connected, $lost lost; $(Format-Number $last.Players 0) players on the server"
    Write-Host "      tick rate      min $(Format-Number $tickRateMin) / avg $(Format-Number $tickRateAverage) per second (configured $(Format-Number $configured 0))"
    Write-Host "      tick duration  avg $(Format-Number $tickAverage 2) / max $(Format-Number $tickMax 2) ms (half the tick interval is $(Format-Number $halfInterval 2) ms)"
    Write-Host "      rejections     $(Format-Number $rejections 0) in the hold, $(Format-Number $last.Rejections 0) since the server started"
    Write-Host "      bandwidth      $(Format-Number $sent 0) B/s sent, $(Format-Number $received 0) B/s received per player"
    Write-Host "      server memory  $(Format-Number $residentStart 0) MB resident at the hold start, $(Format-Number $residentEnd 0) MB at its end ($(Format-Number $growth)% change)"
    Write-Host "      host memory    $(Format-Number $hostUsed 0) MB used at the end, $(Format-Number $availableMin 0)% available at the lowest"
    if ($Failure) {
        Write-Host "FAIL  step $Number ($Target bots): $Failure" -ForegroundColor Red
    }
    else {
        Write-Host "OK    step $Number held $Target bots." -ForegroundColor Green
    }

    return [pscustomobject]@{
        'Bots'            = $Target
        'Lost'            = $lost
        'Players'         = Format-Number $players 0
        'Tick/s min'      = Format-Number $tickRateMin
        'Tick/s avg'      = Format-Number $tickRateAverage
        'Tick ms avg'     = Format-Number $tickAverage 2
        'Tick ms max'     = Format-Number $tickMax 2
        'Rejections'      = Format-Number $rejections 0
        'Sent B/s/player' = Format-Number $sent 0
        'Recv B/s/player' = Format-Number $received 0
        'Server MB'       = Format-Number $residentEnd 0
        'Host used MB'    = Format-Number $hostUsed 0
        'Hold start'      = $holdStart
        'Hold end'        = $holdEnd
        'Result'          = if ($Failure) { 'FAIL' } else { 'OK' }
    }
}

# Runs tc in the distribution as root (wsl --user root, so no sudo password is asked), printing the command first.
function Invoke-LoopbackQdisc {
    param([string[]]$Arguments)

    Write-Host "      wsl -d $Distribution --user root --exec tc $($Arguments -join ' ')"
    $answer = & wsl.exe -d $Distribution --user root --exec tc @Arguments 2>&1
    return [pscustomobject]@{ Succeeded = $LASTEXITCODE -eq 0; Answer = "$answer".Trim() }
}

# True when a command is on the distribution's PATH.
function Test-WslCommand {
    param([string]$Name)

    & wsl.exe -d $Distribution --exec sh -c "command -v $Name" | Out-Null
    return $LASTEXITCODE -eq 0
}

# Prints what the results record about the run: commit, machine, distribution, core assignment, latency and steps.
function Write-RunRecord {
    param($Sample)

    $commit = & git -C $script:ProjectRoot rev-parse HEAD
    $changes = @(& git -C $script:ProjectRoot status --porcelain)
    $processor = Get-CimInstance Win32_Processor | Select-Object -First 1
    $system = Get-CimInstance Win32_OperatingSystem
    $cpus = & wsl.exe -d $Distribution --exec nproc
    $latency = if ($NetemDelayMilliseconds -gt 0) {
        "netem delays every packet on lo by $NetemDelayMilliseconds ms: $(2 * $NetemDelayMilliseconds) ms round trip"
    }
    else {
        'none added by this script (a release server build has no FishNet latency simulator)'
    }

    Write-LoadTestHeader 'load test -- run record'
    Write-Host "      commit         $commit$(if ($changes.Count -gt 0) { ', with uncommitted changes' })"
    Write-Host "      machine        $($processor.Name.Trim()), $($processor.NumberOfCores) cores, $($processor.NumberOfLogicalProcessors) threads, $(Format-Number ($system.TotalVisibleMemorySize / 1MB)) GB; $($system.Caption) $($system.Version)"
    Write-Host "      WSL            ${Distribution}: $cpus CPUs, $(Format-Number ($Sample.HostTotalKib / 1024) 0) MB"
    Write-Host "      server cores   $(if ($ServerCores) { $ServerCores } else { 'not pinned' })"
    Write-Host "      bot cores      $(if ($BotCores) { $BotCores } else { 'not pinned' })"
    Write-Host "      latency        $latency"
    Write-Host "      steps          $($script:StepCounts -join ', ') bots; settle $SettleMinutes min, hold $StepMinutes min each"
}

# Checks that nothing from an earlier run is left and that the distribution has what the run needs. Returns the
# reason the run cannot start, or ''.
function Test-RunPrerequisite {
    $server = @(Get-RunningPlayerIds $Distribution @(Read-ProcessIdFile $script:ServerPidFile) $script:ServerExecutableName)
    $bots = @(Get-RunningPlayerIds $Distribution @(Read-ProcessIdFile $script:BotPidFile) $script:BotExecutableName)
    if ($server.Count -gt 0 -or $bots.Count -gt 0) {
        return 'a server or bots from an earlier run still run. Stop them first: npm run load-test:stop'
    }

    foreach ($cpuList in @($ServerCores, $BotCores) | Where-Object { $_ }) {
        $problem = Test-CpuList $Distribution $cpuList
        if ($problem) {
            return $problem
        }
    }

    if (-not (Test-WslCommand 'curl')) {
        return "curl is not installed in $Distribution, and the script reads the server's metrics with it: sudo apt-get install curl"
    }

    $hasTc = Test-WslCommand 'tc'
    if ($NetemDelayMilliseconds -gt 0 -and -not $hasTc) {
        return "tc is not installed in $Distribution, and -NetemDelayMilliseconds needs it: sudo apt-get install iproute2"
    }

    if ($hasTc -and $NetemDelayMilliseconds -eq 0 -and "$(& wsl.exe -d $Distribution --exec tc qdisc show dev lo)" -match 'netem') {
        return "lo still has a netem delay from an earlier run. Remove it first: wsl -d $Distribution --user root --exec tc qdisc del dev lo root"
    }

    return ''
}

$script:StepCounts = @(ConvertTo-StepList $Steps)
$script:ConfiguredTickRate = $null
$Distribution = Resolve-WslDistribution $Distribution
$script:SampleScriptPath = ConvertTo-WslPath $Distribution $SampleScript

New-Item -ItemType Directory -Force -Path $script:LogFolder | Out-Null
Start-Transcript -LiteralPath $TranscriptFile -UseMinimalHeader | Out-Null

$serverStarted = $false
$botsStarted = $false
$delayAdded = $false
$exitCode = 1
try {
    Write-LoadTestHeader "load test -- steps of $($script:StepCounts -join ', ') bots"

    $problem = Test-RunPrerequisite
    if ($problem) {
        Write-Host "FAIL  $problem" -ForegroundColor Red
        exit 1
    }

    Write-RunRecord (Read-LoadSample)

    if ($NetemDelayMilliseconds -gt 0) {
        Write-LoadTestHeader "load test -- delay the loopback by $NetemDelayMilliseconds ms"
        $delay = Invoke-LoopbackQdisc @('qdisc', 'replace', 'dev', 'lo', 'root', 'netem', 'delay', "${NetemDelayMilliseconds}ms", 'limit', "$NetemPacketLimit")
        if (-not $delay.Succeeded) {
            Write-Host "FAIL  tc refused the delay: $($delay.Answer)" -ForegroundColor Red
            Write-Host '      "Specified qdisc kind is unknown" means the WSL kernel has no netem: use a development server build'
            Write-Host '      instead (scripts/load-test/README.md, Latency).'
            exit 1
        }
        $delayAdded = $true
        Write-Host "OK    every packet on lo waits $NetemDelayMilliseconds ms." -ForegroundColor Green
    }

    $serverStarted = $true
    & "$PSScriptRoot/start-server.ps1" -ConfigPath $ConfigPath -Cores $ServerCores -Distribution $Distribution
    if ($LASTEXITCODE -ne 0) {
        exit 1
    }

    $deadline = (Get-Date).AddSeconds($MetricsTimeoutSeconds)
    do {
        Start-Sleep -Seconds 1
        $sample = Read-LoadSample
    } until ($null -ne $sample.Ticks -or $null -eq $sample.ServerResidentKib -or (Get-Date) -ge $deadline)

    if ($null -eq $sample.Ticks) {
        Write-Host "FAIL  the server's metrics did not answer on 127.0.0.1:$MetricsPort within $MetricsTimeoutSeconds s. Check Metrics.IsEnabled and Metrics.Port in its ServerConfig.json, and $script:ServerLogFile." -ForegroundColor Red
        exit 1
    }
    $script:ConfiguredTickRate = $sample.TickRateHertz
    Write-Host "OK    the server publishes its metrics; its configured tick rate is $(Format-Number $sample.TickRateHertz 0) per second." -ForegroundColor Green

    $records = [Collections.Generic.List[object]]::new()
    $failure = ''
    for ($index = 0; $index -lt $script:StepCounts.Count -and -not $failure; $index++) {
        $target = $script:StepCounts[$index]
        Write-LoadTestHeader "load test -- step $($index + 1) of $($script:StepCounts.Count): $target bots"
        $startTime = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() / 1000.0

        # Bots lost in an earlier step are replaced, so each step starts with its full count.
        $botsStarted = $true
        $toAdd = $target - (Get-BotStatus $Distribution).Connected
        & "$PSScriptRoot/start-bots.ps1" -Count $toAdd -Append:($index -gt 0) -Cores $BotCores -Distribution $Distribution

        $stepSamples = [Collections.Generic.List[object]]::new()
        $holdSamples = [Collections.Generic.List[object]]::new()
        Write-Host "      settling for $SettleMinutes min"
        $failure = Watch-Step $target ($SettleMinutes * 60) $stepSamples
        if (-not $failure) {
            Write-Host "      holding for $StepMinutes min"
            $failure = Watch-Step $target ($StepMinutes * 60) $holdSamples
            $stepSamples.AddRange($holdSamples)
        }

        $records.Add((Measure-Step ($index + 1) $target $startTime $stepSamples.ToArray() $holdSamples.ToArray() $failure))
    }

    Write-LoadTestHeader 'load test -- results'
    Write-Host ($records | Format-Table -Property * -AutoSize | Out-String -Width 250).TrimEnd()
    if ($failure) {
        $stopped = $records[-1]
        Write-Host "FAIL  stopped at step $($records.Count) of $($script:StepCounts.Count), $($stopped.Bots) bots: $failure" -ForegroundColor Red
    }
    else {
        Write-Host "OK    every step held, up to $($script:StepCounts[-1]) bots." -ForegroundColor Green
        $exitCode = 0
    }
}
finally {
    if ($botsStarted) {
        try { & "$PSScriptRoot/stop-bots.ps1" -Distribution $Distribution }
        catch { Write-Host "WARN  the bots may still run ($_): npm run load-test:stop" -ForegroundColor Yellow }
    }

    if ($serverStarted) {
        try { & "$PSScriptRoot/stop-server.ps1" -Distribution $Distribution }
        catch { Write-Host "WARN  the server may still run ($_): npm run load-test:stop" -ForegroundColor Yellow }
    }

    if ($delayAdded) {
        Write-LoadTestHeader 'load test -- remove the loopback delay'
        $removal = Invoke-LoopbackQdisc @('qdisc', 'del', 'dev', 'lo', 'root')
        if ($removal.Succeeded) {
            Write-Host 'OK    lo has no delay.' -ForegroundColor Green
        }
        else {
            Write-Host "WARN  lo may still delay every packet ($($removal.Answer)): run the command above by hand." -ForegroundColor Yellow
        }
    }

    Write-Host "      This output is in $TranscriptFile."
    Stop-Transcript | Out-Null
}

exit $exitCode
