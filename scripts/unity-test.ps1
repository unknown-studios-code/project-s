# Runs the EditMode or PlayMode suite.
#
#   npm run unity:test:editmode                          -- the whole EditMode suite
#   npm run unity:test:playmode                          -- the whole PlayMode suite
#   npm run unity:test:editmode -- TestConventionTests   -- only tests whose name contains the filter
#
# With the project open in an Editor, the tests run inside it after a compile gate. With no Editor open,
# `unity test` starts a batch Editor and writes an NUnit report to Logs/. Exits 0 only when tests ran and
# none failed, was skipped or was inconclusive.

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('EditMode', 'PlayMode')]
    [string]$Mode,

    [Parameter(Position = 0)]
    [string]$Filter = ''
)

. "$PSScriptRoot/_unity-lib.ps1"

$PollSeconds = 3
$TimeoutSeconds = 600
$maxPolls = [Math]::Ceiling($TimeoutSeconds / $PollSeconds)

$scope = if ($Filter) { "$Mode -- filter '$Filter'" } else { $Mode }

if (-not (Test-UnityEditorOpen)) {
    Write-UnityHeader "unity test -- $scope (batch Editor)"

    $report = Join-Path $script:ProjectRoot "Logs/TestResults-$Mode.xml"
    $testArgs = @($script:ProjectRoot, '--mode', $Mode, '--output', $report, '--no-banner')
    if ($Filter) { $testArgs += @('--filter', $Filter) }

    & unity test @testArgs
    exit $LASTEXITCODE
}

if (-not (Invoke-UnityRecompileGate)) {
    Write-Host "FAIL  refusing to run $Mode tests against a project that does not compile." -ForegroundColor Red
    exit 1
}

Write-UnityHeader "unity test run -- $scope (open Editor)"

$pipelineMode = if ($Mode -eq 'EditMode') { 'editor' } else { 'playmode' }
$filterArgs = if ($Filter) { @('--filter', $Filter, '--filter-type', 'TestName') }
else { @('--filter', "ProjectS.Tests.$Mode", '--filter-type', 'Assembly') }

# test status keeps the previous run's result, so remember it and ignore it until this run shows up.
$baseline = Invoke-UnityPipeline -Command @('test', 'status') -Arguments @('--detail', 'failures') | ConvertTo-Json -Depth 20 -Compress

# An async dispatch prints nothing; its exit code is the only answer.
$runArgs = @('command', 'test', 'run', '--caller', 'script', '--project-path', $script:ProjectRoot, '--mode', $pipelineMode, '--async-tests', 'true') + $filterArgs + @('--no-banner')
& unity @runArgs *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host "FAIL  the Editor did not accept the $Mode run. Check 'unity status'." -ForegroundColor Red
    exit 1
}

$sw = [Diagnostics.Stopwatch]::StartNew()
$final = $null
$runObserved = $false

for ($i = 1; $i -le $maxPolls; $i++) {
    Start-Sleep -Seconds $PollSeconds

    # The Editor goes silent across the domain reload that entering Play Mode triggers.
    $status = Invoke-UnityPipeline -Command @('test', 'status') -Arguments @('--detail', 'failures')
    if ($null -eq $status) { continue }

    $raw = $status | ConvertTo-Json -Depth 20 -Compress
    if (-not $runObserved -and $raw -eq $baseline) { continue }
    $runObserved = $true

    $state = if ($status.PSObject.Properties['status']) { $status.status } else { '<none>' }
    Write-Host ("      [{0,6:N1}s] {1}" -f $sw.Elapsed.TotalSeconds, $state) -ForegroundColor DarkGray

    if ($state -eq 'completed') { $final = $status; break }
}

if ($null -eq $final) {
    Write-Host "FAIL  the $Mode run did not complete within $TimeoutSeconds seconds." -ForegroundColor Red
    Write-Host "      Check 'unity status' and whether the Editor is stuck in Play Mode."
    exit 1
}

$summary = $final.summary

if ($summary.total -le 0) {
    if ($Filter) { Write-Host "FAIL  no test matched '$Filter'." -ForegroundColor Red }
    else { Write-Host "FAIL  the $Mode suite reported 0 tests -- it did not run." -ForegroundColor Red }
    exit 1
}

Write-Host ("      total={0} passed={1} failed={2} skipped={3} inconclusive={4}" -f `
        $summary.total, $summary.passed, $summary.failed, $summary.skipped, $summary.inconclusive)

if ($summary.failed -gt 0 -or $summary.inconclusive -gt 0 -or $summary.skipped -gt 0) {
    Write-Host ''
    foreach ($t in @($final.results)) {
        Write-Host "FAIL  $($t.fullName)" -ForegroundColor Red
        if ($t.message) { Write-Host "      $($t.message)" -ForegroundColor DarkGray }
    }
    Write-Host ("FAIL  $scope`: {0} failed, {1} skipped, {2} inconclusive of {3}." -f $summary.failed, $summary.skipped, $summary.inconclusive, $summary.total) -ForegroundColor Red
    exit 1
}

Write-Host ("OK    $scope`: {0}/{1} passed." -f $summary.passed, $summary.total) -ForegroundColor Green
exit 0
