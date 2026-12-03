# Reads the open Editor's console.
#
#   npm run unity:console:mark     -- remember where the console is now
#   npm run unity:console          -- show what was logged since that mark
#   npm run unity:console -- error -- errors only
#   npm run unity:console -- log   -- everything, including plain logs
#   npm run unity:console -- error 200
#
# Arguments: level (log|warn|error, default warn), then tail count (default 25). Exits 1 when the entries
# read hold an error, exception or assert. Without a mark it reads the whole buffer, older entries included.

[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('log', 'warn', 'error')]
    [string]$Level = 'warn',

    [Parameter(Position = 1)]
    [ValidateRange(1, 1000)]
    [int]$Tail = 25,

    [switch]$Mark
)

. "$PSScriptRoot/_unity-lib.ps1"

$CursorFile = Join-Path ([IO.Path]::GetTempPath()) 'project-s-unity-console.cursor'

if (-not (Test-UnityEditorOpen)) {
    Write-Host 'FAIL  no Editor has this project open. Open it first with `unity open .`.' -ForegroundColor Red
    exit 1
}

if ($Mark) {
    Write-UnityHeader 'unity console -- mark'

    $status = Invoke-UnityPipeline -Command @('console', 'status')
    if ($null -eq $status) {
        Write-Host 'FAIL  could not read the console position.' -ForegroundColor Red
        exit 1
    }

    Set-Content -Path $CursorFile -Value "$($status.session) $($status.cursor)" -Encoding ascii
    Write-Host "OK    marked at seq $($status.cursor)." -ForegroundColor Green
    Write-Host '      Everything logged from here on is what `npm run unity:console` will show.'
    exit 0
}

$readArgs = @('--level', $Level, '--tail', "$Tail")
$scope = "last $Tail entries"
$hasMark = $false

if (Test-Path $CursorFile) {
    $parts = (Get-Content $CursorFile -Raw).Trim() -split ' '
    if ($parts.Count -eq 2 -and $parts[1] -match '^\d+$') {
        $readArgs += @('--since', $parts[1], '--since-session', $parts[0])
        $scope = "since seq $($parts[1])"
        $hasMark = $true
    }
}

Write-UnityHeader "unity console -- level '$Level', $scope"

$result = Invoke-UnityPipeline -Command @('console', 'get') -Arguments $readArgs
if ($null -eq $result -and $hasMark) {
    Write-Host '      The mark belongs to an earlier Editor session; reading the whole buffer instead.' -ForegroundColor DarkGray
    Remove-Item $CursorFile -ErrorAction SilentlyContinue
    $scope = "last $Tail entries"
    $hasMark = $false
    $result = Invoke-UnityPipeline -Command @('console', 'get') -Arguments @('--level', $Level, '--tail', "$Tail")
}

if ($null -eq $result) {
    Write-Host 'FAIL  could not read the console.' -ForegroundColor Red
    exit 1
}

if (-not $hasMark) {
    Write-Host '      No mark set, so this is the whole buffer, not your change.' -ForegroundColor DarkGray
    Write-Host '      Run `npm run unity:console:mark` first for an exit code you can trust.' -ForegroundColor DarkGray
}

$entries = @($result.entries)

if ($entries.Count -eq 0) {
    Write-Host "OK    nothing at level '$Level' $scope." -ForegroundColor Green
    exit 0
}

$errorCount = 0
$warnCount = 0

foreach ($e in $entries) {
    $lvl = "$($e.level)".ToLowerInvariant()
    $head = ("$($e.message)" -split "`n")[0]

    if ($lvl -match 'error|exception|assert') {
        $errorCount++
        Write-Host "ERROR $head" -ForegroundColor Red
        if ($e.PSObject.Properties['stackTrace'] -and $e.stackTrace) {
            $frame = (($e.stackTrace -split "`n") | Where-Object { $_.Trim() } | Select-Object -First 1)
            if ($frame) { Write-Host "      $($frame.Trim())" -ForegroundColor DarkGray }
        }
    }
    elseif ($lvl -match 'warn') {
        $warnCount++
        Write-Host "WARN  $head" -ForegroundColor Yellow
    }
    else {
        Write-Host "      $head" -ForegroundColor DarkGray
    }
}

Write-Host ''

if ($errorCount -gt 0) {
    Write-Host ("FAIL  {0} error(s), {1} warning(s) {2}." -f $errorCount, $warnCount, $scope) -ForegroundColor Red
    exit 1
}

Write-Host ("OK    no errors; {0} warning(s) {1}." -f $warnCount, $scope) -ForegroundColor Green
exit 0
