# Source checks that no analyzer covers, over Assets/_Project/Scripts (C#) and Assets/_Project (UXML).
# Run by `npm run check:source`, `npm run check` and the CI Format Check. Each finding prints the file, the
# line and what to change; findings exit with code 1, and the file-length warning only prints.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$scriptsRoot = Join-Path $projectRoot 'Assets/_Project/Scripts'
$contentRoot = Join-Path $projectRoot 'Assets/_Project'

# Files longer than this print a warning.
$maximumFileLines = 300

# Line patterns in C#: TODO without a task ID, FIXME/HACK/XXX, comment banners, #pragma without a reason,
# commented-out code.
$csharpChecks = @(
    @{
        Pattern = '//\s*TODO(?!\s\(PJS[EST]-\d+\):\s\S)'
        Message = 'TODO without a task ID. Write "// TODO (PJST-12): what is left", or delete it.'
    },
    @{
        Pattern = '//\s*(FIXME|HACK|XXX)\b'
        Message = 'Use "// TODO (PJST-12): ..." for unfinished work, or "// WORKAROUND: ..." to explain a deliberate one.'
    },
    @{
        Pattern = '^\s*(//\s*[-=*#/~+]{4,}|/\*{2,}\s*[-=*#~+]{3,})'
        Message = 'Decorative comment banner. Delete it; split the file or the type if it needs sections.'
    },
    @{
        Pattern = '^\s*#pragma\s+warning\s+disable\b(?!.*//\s*\S)'
        Message = 'State the reason on the same line: #pragma warning disable ID // why the rule does not apply here. Ask the user first. [.claude/rules/build-and-tooling.md Rule 4]'
    },
    @{
        Pattern = '^\s*//(?!/).*[;{}]\s*$'
        Message = 'Commented-out code. Delete it; git keeps the history. [.claude/rules/unity-code-style.md Rule 10]'
    }
)

# A lambda or anonymous method subscribed to an event, RegisterCallback or AddListener.
$lambdaSubscription = '\+=\s*((async|static)\s+)*(\([^)]*\)|\w+)\s*=>|\+=\s*delegate\b|\b(RegisterCallback(<[^>]+>)?|RegisterValueChangedCallback|AddListener)\(\s*((async|static)\s+)*(\([^)]*\)|\w+)\s*=>'

# A class name passed to AddToClassList, RemoveFromClassList, EnableInClassList or ToggleInClassList.
$classListCall = '\b(AddToClassList|RemoveFromClassList|EnableInClassList|ToggleInClassList)\(\s*"([^"]*)"'

# Class names in UXML class attributes, in BEM kebab-case like the USS selectors stylelint checks.
$uxmlChecks = @(
    @{
        Pattern = 'class="([^"]*)"'
        Message = 'UXML class names are BEM in kebab-case: block__element--modifier.'
        ClassPattern = '^[a-z][a-z0-9]*(-[a-z0-9]+)*(__[a-z0-9]+(-[a-z0-9]+)*)?(--[a-z0-9]+(-[a-z0-9]+)*)?$'
    }
)

$findings = 0
$warnings = 0

function Get-RelativePath([string]$path) {
    return [IO.Path]::GetRelativePath($projectRoot, $path).Replace('\', '/')
}

# One C# line after Get-CodeOnly: the code without strings and comments, whether a block comment is still
# open, and whether a // comment follows code.
function New-CodeLine([string]$code, [bool]$inBlockComment, [bool]$hasTrailingComment) {
    return [pscustomobject]@{ Code = $code; InBlockComment = $inBlockComment; HasTrailingComment = $hasTrailingComment }
}

function Get-CodeOnly([string]$line, [bool]$inBlockComment) {
    $code = ''
    $rest = $line

    while ($rest.Length -gt 0) {
        if ($inBlockComment) {
            $end = $rest.IndexOf('*/')
            if ($end -lt 0) { return New-CodeLine $code $true $false }
            $rest = $rest.Substring($end + 2)
            $inBlockComment = $false
            continue
        }

        $match = [regex]::Match($rest, '//|/\*|@?\$?"(?:\\.|""|[^"\\])*"|''(?:\\.|[^''\\])''')
        if (-not $match.Success) {
            $code += $rest
            break
        }

        $code += $rest.Substring(0, $match.Index)
        if ($match.Value -eq '//') { return New-CodeLine $code $inBlockComment ($code.Trim().Length -gt 0) }
        if ($match.Value -eq '/*') { $inBlockComment = $true }
        $rest = $rest.Substring($match.Index + $match.Length)
    }

    return New-CodeLine $code $inBlockComment $false
}

# Joins a line to the previous one when that line ends in += or (, as CSharpier wraps long subscriptions.
function Join-WrappedSubscription([string]$previousCode, [string]$code) {
    if ($previousCode -match '(\+=|\()\s*$') {
        return "$previousCode $code"
    }
    return $code
}

foreach ($file in Get-ChildItem -Path $scriptsRoot -Recurse -File -Filter '*.cs') {
    $relative = Get-RelativePath $file.FullName
    $lineNumber = 0
    $inBlockComment = $false
    $previousCode = ''

    foreach ($line in [IO.File]::ReadLines($file.FullName)) {
        $lineNumber++

        foreach ($check in $csharpChecks) {
            if ($line -cmatch $check.Pattern) {
                Write-Host "${relative}:${lineNumber}: $($check.Message)"
                $findings++
            }
        }

        $codeLine = Get-CodeOnly $line $inBlockComment
        $code = $codeLine.Code
        $inBlockComment = $codeLine.InBlockComment
        if ($code -match '[^\x00-\x7F]') {
            Write-Host "${relative}:${lineNumber}: Non-ASCII character outside strings and comments. Use ASCII letters and digits in identifiers."
            $findings++
        }

        if ((Join-WrappedSubscription $previousCode $code) -match $lambdaSubscription) {
            Write-Host "${relative}:${lineNumber}: Subscribe a named method, so the matching -=, UnregisterCallback or RemoveListener can remove it. [.claude/rules/unity-architecture.md Rule 10]"
            $findings++
        }
        $previousCode = $code

        $isPreprocessorLine = $code.TrimStart().StartsWith('#')
        if ($codeLine.HasTrailingComment -and -not $isPreprocessorLine) {
            Write-Host "${relative}:${lineNumber}: Comment after code. Put it on its own line above the code it explains. [.claude/rules/unity-code-style.md Rule 10]"
            $findings++
        }

        foreach ($match in [regex]::Matches($line, $classListCall)) {
            $invalid = $match.Groups[2].Value -split '\s+' | Where-Object { $_ -and $_ -cnotmatch $uxmlChecks[0].ClassPattern }
            foreach ($className in $invalid) {
                Write-Host "${relative}:${lineNumber}: '$className': class names are BEM in kebab-case: block__element--modifier. [.claude/rules/unity-ui-toolkit.md Rule 2]"
                $findings++
            }
        }
    }

    if ($lineNumber -gt $maximumFileLines) {
        Write-Host "warning: ${relative} has $lineNumber lines (over $maximumFileLines). Consider splitting the type."
        $warnings++
    }
}

foreach ($file in Get-ChildItem -Path $contentRoot -Recurse -File -Filter '*.uxml') {
    $relative = Get-RelativePath $file.FullName
    $lineNumber = 0

    foreach ($line in [IO.File]::ReadLines($file.FullName)) {
        $lineNumber++

        foreach ($check in $uxmlChecks) {
            foreach ($match in [regex]::Matches($line, $check.Pattern)) {
                $invalid = $match.Groups[1].Value -split '\s+' |
                    Where-Object { $_ -and $_ -cnotmatch $check.ClassPattern }

                foreach ($className in $invalid) {
                    Write-Host "${relative}:${lineNumber}: '$className': $($check.Message)"
                    $findings++
                }
            }
        }
    }
}

if ($findings -gt 0) {
    Write-Host ''
    Write-Host "check-source: $findings finding(s), $warnings warning(s)." -ForegroundColor Red
    exit 1
}

Write-Host "check-source: no findings, $warnings warning(s)."
