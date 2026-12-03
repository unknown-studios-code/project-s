# Asset and file-name checks. Run by `npm run check:assets`, `npm run check` and the CI Format Check.
# Each finding prints the path and what to change; any finding exits with code 1.
#   Test-MetaPairing     every file and folder under Assets has its .meta, and no .meta is orphaned
#   Test-LfsStorage      binary files go through Git LFS, and LFS files are real pointers
#   Test-ContentNames    names under Assets/_Project follow .claude/rules/file-naming.md
#   Test-RepositoryNames files and folders outside the Unity folders are kebab-case

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path

$findings = 0

$pascalName = '^[A-Z][A-Za-z0-9]*([._][A-Z0-9][A-Za-z0-9]*)*$'
$allowedFolderNames = @('_Project', 'Build Profiles')
$fixedFileNames = @('csc.rsp', 'link.xml')
$contentPrefixes = @{
    '.mat'         = @('M_')
    '.prefab'      = @('PF_')
    '.anim'        = @('A_')
    '.controller'  = @('AC_')
    '.mask'        = @('AM_')
    '.shader'      = @('SH_')
    '.shadergraph' = @('SG_')
    '.vfx'         = @('VFX_')
    '.fbx'         = @('SM_', 'SK_')
    '.blend'       = @('SM_', 'SK_')
    '.obj'         = @('SM_', 'SK_')
    '.png'         = @('T_', 'UI_', 'ICO_')
    '.tga'         = @('T_', 'UI_', 'ICO_')
    '.psd'         = @('T_', 'UI_', 'ICO_')
    '.jpg'         = @('T_', 'UI_', 'ICO_')
    '.exr'         = @('T_', 'UI_', 'ICO_')
    '.tif'         = @('T_', 'UI_', 'ICO_')
}
$audioExtensions = @('.wav', '.ogg', '.mp3', '.aif', '.aiff', '.flac')
$audioPrefixes = @{ 'Music' = 'MUS_'; 'SFX' = 'SFX_'; 'VO' = 'VO_' }
$textureSuffixes = '_(BaseColor|Normal|Mask|Emission|Ramp)$'
$audioFolder = 'Assets/_Project/Content/Audio/'
$uxmlFolder = 'Assets/_Project/Content/UI/UXML/'
$ussFolder = 'Assets/_Project/Content/UI/USS/'
$uiDebugFolder = 'Assets/_Project/Content/UI/Debug/'
$kebabName = '^[._]?[a-z0-9]+([-.][a-z0-9]+)*$'
$toolFileNames = @('README.md', 'CLAUDE.md', 'AGENTS.md', 'SKILL.md', 'CODEOWNERS', 'LICENSE', 'Directory.Build.props', 'Directory.Build.targets', 'CodeMetricsConfig.txt')
$toolFilePattern = '^BannedSymbols(\.[A-Z][A-Za-z]*)*\.txt$'
$unityFolders = '^(Assets|Packages|ProjectSettings|UserSettings)/'

function Write-Finding([string]$path, [string]$message) {
    Write-Host "${path}: $message"
    $script:findings++
}

# Unity ignores hidden names and names ending in ~, so they have no .meta.
function Test-IgnoredByUnity([string]$path) {
    foreach ($segment in $path.Split('/')) {
        if ($segment.StartsWith('.') -or $segment.EndsWith('~')) {
            return $true
        }
    }
    return $false
}

# Every folder under Assets that holds one of the files.
function Get-AssetFolders([string[]]$files) {
    $folders = [System.Collections.Generic.HashSet[string]]::new()
    foreach ($file in $files) {
        $parent = [IO.Path]::GetDirectoryName($file).Replace('\', '/')
        while ($parent -and $parent -ne 'Assets') {
            [void]$folders.Add($parent)
            $parent = [IO.Path]::GetDirectoryName($parent).Replace('\', '/')
        }
    }
    return , $folders
}

# The folder directly under Content/Audio (Music, SFX or VO), or '' for audio stored anywhere else.
function Get-AudioKind([string]$file) {
    if (-not $file.StartsWith($audioFolder)) {
        return ''
    }
    $relative = $file.Substring($audioFolder.Length)
    $slash = $relative.IndexOf('/')
    return $(if ($slash -gt 0) { $relative.Substring(0, $slash) } else { '' })
}

# Missing and orphaned .meta files.
function Test-MetaPairing([string[]]$files, $fileSet, $folders) {
    foreach ($file in $files) {
        if ($file.EndsWith('.meta') -or (Test-IgnoredByUnity $file)) {
            continue
        }
        if (-not $fileSet.Contains("$file.meta")) {
            Write-Finding $file 'has no .meta. Let the Editor import it (focus the Editor or run npm run unity:recompile), then commit the .meta with it.'
        }
    }

    foreach ($folder in $folders) {
        if (-not (Test-IgnoredByUnity $folder) -and -not $fileSet.Contains("$folder.meta")) {
            Write-Finding $folder 'folder has no .meta. Let the Editor import it, then commit the folder .meta.'
        }
    }

    foreach ($meta in $files | Where-Object { $_.EndsWith('.meta') }) {
        $asset = $meta.Substring(0, $meta.Length - '.meta'.Length)
        if (-not $fileSet.Contains($asset) -and -not $folders.Contains($asset)) {
            Write-Finding $meta 'is orphaned: its asset is gone. Delete the asset through the Editor (AssetDatabase.DeleteAsset), which removes both.'
        }
    }
}

# Binary files outside Git LFS, and broken LFS pointers.
function Test-LfsStorage {
    $binaryInIndex = @(git ls-files --eol -- Assets | Where-Object { $_ -match '^i/-text\s' } | ForEach-Object { ($_ -split "`t", 2)[1] })
    # Paths go in as arguments, in batches: piping them to --stdin on Windows appends a carriage return to each.
    for ($start = 0; $start -lt $binaryInIndex.Count; $start += 100) {
        $batch = $binaryInIndex[$start..([Math]::Min($start + 99, $binaryInIndex.Count - 1))]
        foreach ($line in git check-attr filter -- @batch) {
            $path, $null, $value = $line -split ': '
            if ($value -ne 'lfs') {
                Write-Finding $path 'is binary but not stored through Git LFS. Add its extension to .gitattributes with filter=lfs, then re-add the file.'
            }
        }
    }

    if (Get-Command git-lfs -ErrorAction SilentlyContinue) {
        $fsck = git lfs fsck --pointers 2>&1
        if ($LASTEXITCODE -ne 0) {
            foreach ($line in $fsck) {
                Write-Finding 'git lfs fsck --pointers' "$line"
            }
        }
    }
    else {
        Write-Host 'warning: git-lfs is not installed, so LFS pointers were not checked.'
    }
}

# PascalCase names, content prefixes and suffixes, UI file locations and two-digit variants.
function Test-ContentNames([string[]]$files, $folders) {
    $projectFiles = $files | Where-Object { $_.StartsWith('Assets/_Project/') -and -not $_.EndsWith('.meta') -and -not (Test-IgnoredByUnity $_) }
    $viewNames = [System.Collections.Generic.HashSet[string]]::new(
        [string[]]@($projectFiles | Where-Object { $_.StartsWith($uxmlFolder) -and $_.EndsWith('.uxml') } |
                ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) }))
    $uiHomes = @{ '.uxml' = $uxmlFolder; '.uss' = $ussFolder }

    foreach ($folder in $folders | Where-Object { $_.StartsWith('Assets/_Project/') }) {
        $name = [IO.Path]::GetFileName($folder)
        if ($name -cnotmatch $pascalName -and $allowedFolderNames -notcontains $name) {
            Write-Finding $folder 'folder name is not PascalCase (no spaces or dashes). [.claude/rules/file-naming.md]'
        }
    }

    foreach ($file in $projectFiles) {
        $name = [IO.Path]::GetFileNameWithoutExtension($file)
        $extension = [IO.Path]::GetExtension($file).ToLowerInvariant()

        if ($fixedFileNames -contains [IO.Path]::GetFileName($file)) {
            continue
        }

        if ($name -cnotmatch $pascalName) {
            Write-Finding $file 'file name is not PascalCase parts joined by _ or . (no spaces or dashes). [.claude/rules/file-naming.md]'
            continue
        }

        if ($uiHomes.ContainsKey($extension) -and -not $file.StartsWith($uiHomes[$extension]) -and -not $file.StartsWith($uiDebugFolder)) {
            Write-Finding $file "move it to $($uiHomes[$extension]) (or $uiDebugFolder for test and debug UI). [.claude/rules/unity-ui-toolkit.md Rule 1]"
        }

        if (-not $file.StartsWith('Assets/_Project/Content/')) {
            continue
        }

        if ($contentPrefixes.ContainsKey($extension)) {
            $prefixes = $contentPrefixes[$extension]
            if (-not ($prefixes | Where-Object { $name.StartsWith($_) })) {
                Write-Finding $file "content of this type starts with $($prefixes -join ' or '). [.claude/rules/file-naming.md]"
            }
            elseif ($name.StartsWith('T_') -and $name -cnotmatch $textureSuffixes) {
                Write-Finding $file 'texture names end with the map: _BaseColor, _Normal, _Mask, _Emission or _Ramp. [.claude/rules/file-naming.md]'
            }
        }
        elseif ($audioExtensions -contains $extension) {
            $kind = Get-AudioKind $file
            $prefixes = if ($audioPrefixes.ContainsKey($kind)) { @($audioPrefixes[$kind]) } else { @($audioPrefixes.Values) }
            if (-not ($prefixes | Where-Object { $name.StartsWith($_) })) {
                Write-Finding $file "audio here starts with $($prefixes -join ' or '). [.claude/rules/file-naming.md]"
            }
        }
        elseif ($extension -eq '.uss' -and $file.StartsWith($ussFolder) -and -not $file.StartsWith("${ussFolder}Shared/")) {
            if (-not $viewNames.Contains($name)) {
                Write-Finding $file "has no $name.uxml in $uxmlFolder. Name a view's USS after its UXML, or move a stylesheet shared by several views to ${ussFolder}Shared/. [.claude/rules/unity-ui-toolkit.md Rule 1]"
            }
        }

        if ($name -cmatch '[A-Za-z]\d$') {
            Write-Finding $file 'variants and sequences use two digits (Attack01, not Attack1). [.claude/rules/file-naming.md]'
        }
    }
}

# kebab-case names outside Assets, Packages, ProjectSettings and UserSettings.
function Test-RepositoryNames {
    $repositoryPaths = [System.Collections.Generic.HashSet[string]]::new()
    foreach ($file in git ls-files --cached --others --exclude-standard | Where-Object { $_ -notmatch $unityFolders }) {
        $path = ''
        foreach ($segment in $file.Split('/')) {
            $path = if ($path) { "$path/$segment" } else { $segment }
            [void]$repositoryPaths.Add($path)
        }
    }

    foreach ($path in $repositoryPaths | Sort-Object) {
        $name = [IO.Path]::GetFileName($path)
        if ($name -cnotmatch $kebabName -and $toolFileNames -notcontains $name -and $name -cnotmatch $toolFilePattern) {
            Write-Finding $path 'name is not kebab-case (lowercase words joined by -). Rename it, or add it to the tool names in scripts/checks/assets.ps1 if a tool requires it. [.claude/rules/file-naming.md Rule 6]'
        }
    }
}

Push-Location $projectRoot
try {
    $files = @(git ls-files --cached --others --exclude-standard -- Assets | Sort-Object -Unique)
    $fileSet = [System.Collections.Generic.HashSet[string]]::new([string[]]$files)
    $folders = Get-AssetFolders $files

    Test-MetaPairing $files $fileSet $folders
    Test-LfsStorage
    Test-ContentNames $files $folders
    Test-RepositoryNames
}
finally {
    Pop-Location
}

if ($findings -gt 0) {
    Write-Host ''
    Write-Host "check:assets: $findings finding(s)." -ForegroundColor Red
    exit 1
}

Write-Host 'check:assets: no findings.'
