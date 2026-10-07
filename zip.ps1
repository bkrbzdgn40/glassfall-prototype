$ErrorActionPreference = "Stop"

# ============================================================
# GLASSFALL HAND-OFF PACKAGE V2
# ============================================================
# Goal:
# - produce a reliable code + scene + runtime-asset handoff
# - never silently drop a new asset type because its extension is unknown
# - include runtime videos (the old script omitted .mp4)
# - report every intentional size-based exclusion
# - generate hashes + validation information for auditing
# ============================================================

$ProjectRoot = "C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype"
$OutputZip = "$env:USERPROFILE\Desktop\Glassfall-handoff-context.zip"
$TempRoot = Join-Path $env:TEMP "Glassfall-handoff-context"

# General binary/authoring asset cap.
$MaxBinaryAssetMB = 50
$MaxBinaryAssetBytes = $MaxBinaryAssetMB * 1MB

# Video is part of the runtime presentation and may legitimately be larger.
$MaxVideoAssetMB = 250
$MaxVideoAssetBytes = $MaxVideoAssetMB * 1MB

$CurrentConceptualStage = @"
M25 Reward Pool Expansion V1 is integrated and runtime-randomized.

Current vertical slice includes:
- merged/split movement identity
- inverse Primary/Mirror control
- CPU-authoritative wetness and conductive link combat
- Arc Hunter telegraph/commit/recovery combat loop
- run-level contamination/failure state
- large first-world navigation and encounter pacing
- off-screen enemy/objective/self indicators
- randomized categorized mid-run reward pool
- fogged-window world presentation

The project is in pre-content-expansion / vertical-slice-lock state.
"@

$NextRecommendedMilestone = @"
M25.5 - Vertical Slice Lock before M26.

Priority:
- verify merged 0.90 movement tuning is serialized/runtime-authoritative
- make one-time reward eligibility persistent for the full run
- add thematic link/conduction output feedback
- improve enemy health/contact readability
- add minimum combat audio language
- remove VideoPlayer first-frame startup pop
- run a standalone Development Build + profiler smoke test

After that, begin M26 Neon Window World V1 without bloating the existing setup/run monoliths.
"@

Write-Host ""
Write-Host "Glassfall hand-off paketi V2 hazirlaniyor..." -ForegroundColor Cyan
Write-Host "Project: $ProjectRoot"
Write-Host ""

if (-not (Test-Path $ProjectRoot -PathType Container)) {
    throw "Project root bulunamadi: $ProjectRoot"
}

if (Test-Path $TempRoot) {
    Remove-Item $TempRoot -Recurse -Force
}

if (Test-Path $OutputZip) {
    Remove-Item $OutputZip -Force
}

New-Item -ItemType Directory -Path $TempRoot -Force | Out-Null


# ============================================================
# HELPERS
# ============================================================

function Get-RelativeProjectPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$FullPath
    )

    $resolvedRoot = (Resolve-Path $ProjectRoot).Path.TrimEnd('\')
    $resolvedPath = (Resolve-Path $FullPath).Path

    if (-not $resolvedPath.StartsWith(
        $resolvedRoot,
        [System.StringComparison]::OrdinalIgnoreCase
    )) {
        throw "Project disindaki path'e erisilmeye calisildi: $resolvedPath"
    }

    return $resolvedPath.Substring($resolvedRoot.Length).TrimStart('\')
}


function Copy-RelativeFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Source
    )

    if (-not (Test-Path $Source -PathType Leaf)) {
        return $false
    }

    $relative = Get-RelativeProjectPath $Source
    $destination = Join-Path $TempRoot $relative
    $destinationDir = Split-Path $destination -Parent

    New-Item -ItemType Directory -Path $destinationDir -Force | Out-Null
    Copy-Item $Source $destination -Force

    return $true
}



function Write-CaptureTextFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [Parameter(Mandatory = $false)]
        [object[]]$Lines,

        [Parameter(Mandatory = $false)]
        [string]$EmptyText = "(none)"
    )

    $normalized = @()

    if ($null -ne $Lines) {
        $normalized = @($Lines)
    }

    $hasMeaningfulContent = $false

    foreach ($line in $normalized) {
        if (-not [string]::IsNullOrWhiteSpace([string]$line)) {
            $hasMeaningfulContent = $true
            break
        }
    }

    if ($hasMeaningfulContent) {
        $normalized | Set-Content -Path $Path -Encoding UTF8
    }
    else {
        $EmptyText | Set-Content -Path $Path -Encoding UTF8
    }
}


function Invoke-GitCapture {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    $stdoutFile = Join-Path $env:TEMP ("glassfall-git-stdout-" + [guid]::NewGuid().ToString() + ".txt")
    $stderrFile = Join-Path $env:TEMP ("glassfall-git-stderr-" + [guid]::NewGuid().ToString() + ".txt")

    try {
        $process = Start-Process `
            -FilePath "git" `
            -ArgumentList $Arguments `
            -WorkingDirectory $ProjectRoot `
            -NoNewWindow `
            -Wait `
            -PassThru `
            -RedirectStandardOutput $stdoutFile `
            -RedirectStandardError $stderrFile

        $stdout = @()
        $stderr = @()

        if (Test-Path $stdoutFile) {
            $stdout = @(Get-Content $stdoutFile)
        }

        if (Test-Path $stderrFile) {
            $stderr = @(Get-Content $stderrFile)
        }

        if ($process.ExitCode -ne 0) {
            throw @(
                "Git command failed."
                "Command: git $($Arguments -join ' ')"
                "Exit code: $($process.ExitCode)"
                ""
                "STDERR:"
                ($stderr -join [Environment]::NewLine)
            ) -join [Environment]::NewLine
        }

        return [PSCustomObject]@{
            StdOut = $stdout
            StdErr = $stderr
        }
    }
    finally {
        Remove-Item $stdoutFile -Force -ErrorAction SilentlyContinue
        Remove-Item $stderrFile -Force -ErrorAction SilentlyContinue
    }
}


function Add-PackageManifestRow {
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourcePath,

        [Parameter(Mandatory = $true)]
        [string]$Classification
    )

    if (-not (Test-Path $SourcePath -PathType Leaf)) {
        return
    }

    $file = Get-Item $SourcePath
    $relative = Get-RelativeProjectPath $SourcePath
    $hash = (Get-FileHash -Path $SourcePath -Algorithm SHA256).Hash.ToLowerInvariant()

    $PackageManifestRows.Add([PSCustomObject]@{
        Path           = $relative
        SizeBytes      = $file.Length
        SizeMB         = [Math]::Round(($file.Length / 1MB), 3)
        Extension      = $file.Extension.ToLowerInvariant()
        Classification = $Classification
        SHA256         = $hash
    })
}


# ============================================================
# REPORT STATE
# ============================================================

$IncludedBinaryAssets = New-Object System.Collections.Generic.List[string]
$IncludedUnclassifiedAssets = New-Object System.Collections.Generic.List[string]
$ExcludedLargeAssets = New-Object System.Collections.Generic.List[string]
$MissingPairedAssets = New-Object System.Collections.Generic.List[string]
$PackageManifestRows = New-Object System.Collections.Generic.List[object]


# ============================================================
# 1. Assets/Glassfall
# ============================================================

$GlassfallRoot = Join-Path $ProjectRoot "Assets\Glassfall"

# These are source/text/config and are always included.
$AlwaysIncludeExtensions = @(
    ".cs",
    ".meta",
    ".unity",
    ".prefab",
    ".asmdef",
    ".asmref",
    ".asset",
    ".inputactions",
    ".mat",
    ".shader",
    ".shadergraph",
    ".compute",
    ".hlsl",
    ".cginc",
    ".physicsMaterial2D",
    ".anim",
    ".controller",
    ".overrideController",
    ".mask",
    ".spriteatlas",
    ".spriteatlasv2",
    ".mixer",
    ".uss",
    ".uxml",
    ".txt",
    ".md",
    ".json",
    ".yaml",
    ".yml",
    ".xml",
    ".csv",
    ".bytes"
)

# Known binary types are used for reporting only.
# IMPORTANT: unknown extensions are still included by default under the size cap.
$KnownBinaryExtensions = @(
    ".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac",
    ".png", ".jpg", ".jpeg", ".tga", ".bmp", ".gif", ".webp",
    ".ase", ".aseprite", ".psd", ".kra",
    ".mp4", ".m4v", ".mov", ".webm", ".ogv",
    ".fbx", ".obj", ".blend", ".dae",
    ".ttf", ".otf", ".woff", ".woff2"
)

$VideoExtensions = @(
    ".mp4", ".m4v", ".mov", ".webm", ".ogv"
)

if (Test-Path $GlassfallRoot) {

    Get-ChildItem $GlassfallRoot -Recurse -File | ForEach-Object {

        $file = $_
        $extension = $file.Extension.ToLowerInvariant()
        $relative = Get-RelativeProjectPath $file.FullName

        if ($AlwaysIncludeExtensions -contains $extension) {
            Copy-RelativeFile $file.FullName | Out-Null
            Add-PackageManifestRow $file.FullName "text/source/config"
            return
        }

        $isVideo = $VideoExtensions -contains $extension
        $limitBytes = if ($isVideo) { $MaxVideoAssetBytes } else { $MaxBinaryAssetBytes }
        $limitMB = if ($isVideo) { $MaxVideoAssetMB } else { $MaxBinaryAssetMB }

        if ($file.Length -le $limitBytes) {

            Copy-RelativeFile $file.FullName | Out-Null

            $classification = if ($isVideo) {
                "runtime/video"
            }
            elseif ($KnownBinaryExtensions -contains $extension) {
                "runtime/binary"
            }
            else {
                "unclassified/binary"
            }

            $IncludedBinaryAssets.Add(
                ("{0} | {1:N2} MB | {2}" -f $relative, ($file.Length / 1MB), $classification)
            )

            if ($classification -eq "unclassified/binary") {
                $IncludedUnclassifiedAssets.Add(
                    ("{0} | {1:N2} MB | ext '{2}'" -f $relative, ($file.Length / 1MB), $extension)
                )
            }

            Add-PackageManifestRow $file.FullName $classification
        }
        else {
            $ExcludedLargeAssets.Add(
                ("{0} | {1:N2} MB | limit {2} MB | ext '{3}'" -f `
                    $relative,
                    ($file.Length / 1MB),
                    $limitMB,
                    $extension)
            )
        }
    }

    # Detect the exact class of bug the old script had:
    # .meta exists but the corresponding source asset is absent from the package.
    Get-ChildItem $GlassfallRoot -Recurse -File -Filter "*.meta" | ForEach-Object {

        $sourceMeta = $_.FullName
        $sourceAsset = $sourceMeta.Substring(0, $sourceMeta.Length - 5)

        if (Test-Path $sourceAsset -PathType Leaf) {
            $relativeAsset = Get-RelativeProjectPath $sourceAsset
            $packagedAsset = Join-Path $TempRoot $relativeAsset

            if (-not (Test-Path $packagedAsset -PathType Leaf)) {
                $MissingPairedAssets.Add($relativeAsset)
            }
        }
    }
}


# ============================================================
# 2. zip.ps1 itself
# ============================================================

Copy-RelativeFile (Join-Path $ProjectRoot "zip.ps1") | Out-Null


# ============================================================
# 3. Root docs/config
# ============================================================

$RootFiles = @(
    ".gitignore",
    "README.md",
    "README.txt",
    "DESIGN.md",
    "GDD.md"
)

foreach ($relativePath in $RootFiles) {
    Copy-RelativeFile (Join-Path $ProjectRoot $relativePath) | Out-Null
}


# ============================================================
# 4. ProjectSettings
# ============================================================

$ProjectSettingsRoot = Join-Path $ProjectRoot "ProjectSettings"

if (Test-Path $ProjectSettingsRoot) {
    Get-ChildItem $ProjectSettingsRoot -Recurse -File | ForEach-Object {
        Copy-RelativeFile $_.FullName | Out-Null
    }
}


# ============================================================
# 5. Packages
# ============================================================

Copy-RelativeFile (Join-Path $ProjectRoot "Packages\manifest.json") | Out-Null
Copy-RelativeFile (Join-Path $ProjectRoot "Packages\packages-lock.json") | Out-Null


# ============================================================
# 6. Git context
# ============================================================

$gitBranch      = Invoke-GitCapture @("branch", "--show-current")
$gitHead        = Invoke-GitCapture @("rev-parse", "HEAD")
$gitShortHead   = Invoke-GitCapture @("rev-parse", "--short", "HEAD")
$gitStatus      = Invoke-GitCapture @("status")
$gitStatusShort = Invoke-GitCapture @("status", "--short")
$gitLog         = Invoke-GitCapture @("log", "--oneline", "--decorate", "-25")
$gitDiffStat    = Invoke-GitCapture @("diff", "--stat")
$gitCachedStat  = Invoke-GitCapture @("diff", "--cached", "--stat")
$gitWorkingDiff = Invoke-GitCapture @("diff")
$gitStagedDiff  = Invoke-GitCapture @("diff", "--cached")
$gitUntracked   = Invoke-GitCapture @("ls-files", "--others", "--exclude-standard")

$GitContextPath = Join-Path $TempRoot "git-context.txt"

@(
    "GLASSFALL GIT CONTEXT"
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    ""
    "=== PROJECT ROOT ==="
    $ProjectRoot
    ""
    "=== BRANCH ==="
    $gitBranch.StdOut
    ""
    "=== HEAD ==="
    $gitHead.StdOut
    ""
    "=== SHORT HEAD ==="
    $gitShortHead.StdOut
    ""
    "=== STATUS ==="
    $gitStatus.StdOut
    ""
    "=== STATUS SHORT ==="
    $gitStatusShort.StdOut
    ""
    "=== LAST 25 COMMITS ==="
    $gitLog.StdOut
    ""
    "=== WORKING TREE DIFF STAT ==="
    $gitDiffStat.StdOut
    ""
    "=== STAGED DIFF STAT ==="
    $gitCachedStat.StdOut
) | Set-Content $GitContextPath -Encoding UTF8

Write-CaptureTextFile `
    -Path (Join-Path $TempRoot "git-working-tree.diff") `
    -Lines @($gitWorkingDiff.StdOut)

Write-CaptureTextFile `
    -Path (Join-Path $TempRoot "git-staged.diff") `
    -Lines @($gitStagedDiff.StdOut)

Write-CaptureTextFile `
    -Path (Join-Path $TempRoot "git-untracked-files.txt") `
    -Lines @($gitUntracked.StdOut)

$GitWarningsPath = Join-Path $TempRoot "git-warnings.txt"

$allGitWarnings = @(
    $gitBranch.StdErr
    $gitHead.StdErr
    $gitShortHead.StdErr
    $gitStatus.StdErr
    $gitStatusShort.StdErr
    $gitLog.StdErr
    $gitDiffStat.StdErr
    $gitCachedStat.StdErr
    $gitWorkingDiff.StdErr
    $gitStagedDiff.StdErr
    $gitUntracked.StdErr
) | Where-Object {
    -not [string]::IsNullOrWhiteSpace($_)
}

if ($allGitWarnings.Count -eq 0) {
    "(none)" | Set-Content $GitWarningsPath -Encoding UTF8
}
else {
    $allGitWarnings |
        Select-Object -Unique |
        Set-Content $GitWarningsPath -Encoding UTF8
}


# ============================================================
# 7. Project tree
# ============================================================

$TreePath = Join-Path $TempRoot "project-tree.txt"

@(
    "GLASSFALL PROJECT TREE"
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    ""
) | Set-Content $TreePath -Encoding UTF8

if (Test-Path $GlassfallRoot) {
    Get-ChildItem $GlassfallRoot -Recurse |
        ForEach-Object {
            $_.FullName.Substring($ProjectRoot.Length).TrimStart('\')
        } |
        Add-Content $TreePath -Encoding UTF8
}


# ============================================================
# 8. C# source manifest
# ============================================================

$SourceManifest = Join-Path $TempRoot "source-manifest.txt"

$sourceManifestLines = @()

if (Test-Path $GlassfallRoot) {
    $sourceManifestLines = @(
        Get-ChildItem $GlassfallRoot -Recurse -File -Filter "*.cs" |
            ForEach-Object {
                $_.FullName.Substring($ProjectRoot.Length).TrimStart('\')
            } |
            Sort-Object
    )
}

Write-CaptureTextFile `
    -Path $SourceManifest `
    -Lines $sourceManifestLines


# ============================================================
# 9. Runtime / binary asset report + hash manifest
# ============================================================

$AssetReportPath = Join-Path $TempRoot "runtime-asset-report.txt"

@(
    "GLASSFALL RUNTIME / BINARY ASSET COPY REPORT"
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    ""
    "Packaging rule:"
    "- text/source/config: always included"
    "- video: included by default when <= $MaxVideoAssetMB MB"
    "- every other non-text asset: included by default when <= $MaxBinaryAssetMB MB"
    "- unknown extensions are NOT silently discarded"
    ""
    "=== INCLUDED BINARY / AUTHORING ASSETS ==="
) | Set-Content $AssetReportPath -Encoding UTF8

if ($IncludedBinaryAssets.Count -eq 0) {
    "(none)" | Add-Content $AssetReportPath -Encoding UTF8
}
else {
    $IncludedBinaryAssets |
        Sort-Object |
        Add-Content $AssetReportPath -Encoding UTF8
}

"" | Add-Content $AssetReportPath -Encoding UTF8
"=== INCLUDED UNCLASSIFIED EXTENSIONS ===" | Add-Content $AssetReportPath -Encoding UTF8

if ($IncludedUnclassifiedAssets.Count -eq 0) {
    "(none)" | Add-Content $AssetReportPath -Encoding UTF8
}
else {
    $IncludedUnclassifiedAssets |
        Sort-Object |
        Add-Content $AssetReportPath -Encoding UTF8
}

"" | Add-Content $AssetReportPath -Encoding UTF8
"=== EXCLUDED LARGE ASSETS ===" | Add-Content $AssetReportPath -Encoding UTF8

if ($ExcludedLargeAssets.Count -eq 0) {
    "(none)" | Add-Content $AssetReportPath -Encoding UTF8
}
else {
    $ExcludedLargeAssets |
        Sort-Object |
        Add-Content $AssetReportPath -Encoding UTF8
}

"" | Add-Content $AssetReportPath -Encoding UTF8
"=== META EXISTS BUT SOURCE ASSET IS NOT PACKAGED ===" | Add-Content $AssetReportPath -Encoding UTF8

if ($MissingPairedAssets.Count -eq 0) {
    "(none)" | Add-Content $AssetReportPath -Encoding UTF8
}
else {
    $MissingPairedAssets |
        Sort-Object -Unique |
        Add-Content $AssetReportPath -Encoding UTF8
}

$ExcludedLargeAssetsPath = Join-Path $TempRoot "excluded-large-assets.txt"

if ($ExcludedLargeAssets.Count -eq 0) {
    "(none)" | Set-Content $ExcludedLargeAssetsPath -Encoding UTF8
}
else {
    $ExcludedLargeAssets |
        Sort-Object |
        Set-Content $ExcludedLargeAssetsPath -Encoding UTF8
}

$PackageFileManifestPath = Join-Path $TempRoot "package-file-manifest.csv"

$PackageManifestRows |
    Sort-Object Path |
    Export-Csv `
        -Path $PackageFileManifestPath `
        -NoTypeInformation `
        -Encoding UTF8


# ============================================================
# 10. HAND-OFF README
# ============================================================

$ManifestPath = Join-Path $TempRoot "HANDOFF-README.txt"

@"
GLASSFALL HAND-OFF CONTEXT PACKAGE V2

Generated:
$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')

Project root:
$ProjectRoot

============================================================
CURRENT STAGE
============================================================

$CurrentConceptualStage

============================================================
NEXT RECOMMENDED MILESTONE
============================================================

$NextRecommendedMilestone

============================================================
PACKAGING GUARANTEES
============================================================

- Assets/Glassfall text/source/config files are always included.
- Video files such as .mp4 are included up to $MaxVideoAssetMB MB per file.
- Other binary/authoring files are included up to $MaxBinaryAssetMB MB per file.
- Unknown future asset extensions are included by default under the binary cap.
- No extension whitelist can silently drop a runtime asset.
- Every size-based exclusion is reported.
- .meta-without-source mismatches are reported.
- Included Assets/Glassfall files get SHA-256 entries in package-file-manifest.csv.

============================================================
INTENTIONALLY EXCLUDED
============================================================

- Library
- Temp
- Logs
- Obj
- Build / Builds
- UserSettings
- Unity generated/cache files
- individual video files larger than $MaxVideoAssetMB MB
- individual other binary/authoring files larger than $MaxBinaryAssetMB MB

============================================================
START HERE
============================================================

1. HANDOFF-README.txt
2. package-validation.txt
3. git-context.txt
4. git-working-tree.diff
5. git-staged.diff
6. git-untracked-files.txt
7. source-manifest.txt
8. project-tree.txt
9. runtime-asset-report.txt
10. package-file-manifest.csv
11. actual source / scene / prefab / runtime asset files

If documentation and implementation disagree, actual implementation and tested runtime behavior take priority.

Do not reset, clean, overwrite or discard the user's uncommitted work.
"@ | Set-Content $ManifestPath -Encoding UTF8


# ============================================================
# 11. PACKAGE VALIDATION
# ============================================================

$PackageValidationPath = Join-Path $TempRoot "package-validation.txt"
$ValidationErrors = New-Object System.Collections.Generic.List[string]
$ValidationWarnings = New-Object System.Collections.Generic.List[string]

$RequiredPackageFiles = @(
    "HANDOFF-README.txt",
    "git-context.txt",
    "git-working-tree.diff",
    "git-staged.diff",
    "git-untracked-files.txt",
    "source-manifest.txt",
    "project-tree.txt",
    "runtime-asset-report.txt",
    "package-file-manifest.csv"
)

foreach ($required in $RequiredPackageFiles) {
    if (-not (Test-Path (Join-Path $TempRoot $required) -PathType Leaf)) {
        $ValidationErrors.Add("Missing package context file: $required")
    }
}

if ($ExcludedLargeAssets.Count -gt 0) {
    $ValidationWarnings.Add(
        "$($ExcludedLargeAssets.Count) asset(s) exceeded the configured per-file cap. See excluded-large-assets.txt."
    )
}

if ($MissingPairedAssets.Count -gt 0) {
    foreach ($missingAsset in ($MissingPairedAssets | Sort-Object -Unique)) {
        $ValidationWarnings.Add("Meta exists but source asset is not packaged: $missingAsset")
    }
}

# Explicit regression guard for the asset that exposed the old script bug.
$FoggedWorldVideo = Join-Path $GlassfallRoot "Art\Backgrounds\FoggedWindowWorldLoop.mp4"

if (Test-Path $FoggedWorldVideo -PathType Leaf) {
    $relativeVideo = Get-RelativeProjectPath $FoggedWorldVideo
    $packagedVideo = Join-Path $TempRoot $relativeVideo

    if (-not (Test-Path $packagedVideo -PathType Leaf)) {
        $ValidationErrors.Add(
            "Fogged world runtime video exists in project but is missing from package: $relativeVideo"
        )
    }
}

@(
    "GLASSFALL PACKAGE VALIDATION"
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    ""
    "Errors: $($ValidationErrors.Count)"
    "Warnings: $($ValidationWarnings.Count)"
    "Note: empty Git diff/untracked outputs are valid and are written as (none)."
    ""
    "=== ERRORS ==="
) | Set-Content $PackageValidationPath -Encoding UTF8

if ($ValidationErrors.Count -eq 0) {
    "(none)" | Add-Content $PackageValidationPath -Encoding UTF8
}
else {
    $ValidationErrors | Add-Content $PackageValidationPath -Encoding UTF8
}

"" | Add-Content $PackageValidationPath -Encoding UTF8
"=== WARNINGS ===" | Add-Content $PackageValidationPath -Encoding UTF8

if ($ValidationWarnings.Count -eq 0) {
    "(none)" | Add-Content $PackageValidationPath -Encoding UTF8
}
else {
    $ValidationWarnings | Add-Content $PackageValidationPath -Encoding UTF8
}

if ($ValidationErrors.Count -gt 0) {
    throw @(
        "Hand-off package validation FAILED."
        "See: $PackageValidationPath"
        ""
        ($ValidationErrors -join [Environment]::NewLine)
    ) -join [Environment]::NewLine
}


# ============================================================
# 12. ZIP
# ============================================================

Compress-Archive `
    -Path (Join-Path $TempRoot "*") `
    -DestinationPath $OutputZip `
    -CompressionLevel Optimal

if (-not (Test-Path $OutputZip -PathType Leaf)) {
    throw "ZIP olusturulamadi: $OutputZip"
}

$ZipInfo = Get-Item $OutputZip
$ZipHash = (Get-FileHash -Path $OutputZip -Algorithm SHA256).Hash.ToLowerInvariant()


# ============================================================
# 13. SUMMARY
# ============================================================

Write-Host ""
Write-Host "HAND-OFF ZIP HAZIR" -ForegroundColor Green
Write-Host ""

Write-Host "Path:" -ForegroundColor Cyan
Write-Host $OutputZip -ForegroundColor Yellow
Write-Host ""

Write-Host "ZIP size:" -ForegroundColor Cyan
Write-Host ("{0:N2} MB" -f ($ZipInfo.Length / 1MB))
Write-Host ""

Write-Host "ZIP SHA-256:" -ForegroundColor Cyan
Write-Host $ZipHash
Write-Host ""

Write-Host "Included binary / authoring assets:" -ForegroundColor Cyan
Write-Host $IncludedBinaryAssets.Count
Write-Host ""

Write-Host "Included unclassified binary extensions:" -ForegroundColor Cyan
Write-Host $IncludedUnclassifiedAssets.Count
Write-Host ""

Write-Host "Excluded large assets:" -ForegroundColor Cyan
Write-Host $ExcludedLargeAssets.Count
Write-Host ""

Write-Host "Meta/source package mismatches:" -ForegroundColor Cyan
Write-Host $MissingPairedAssets.Count
Write-Host ""

if ($ExcludedLargeAssets.Count -gt 0) {
    Write-Host "Boyut nedeniyle dislanan asset listesi ZIP icinde:" -ForegroundColor Yellow
    Write-Host "excluded-large-assets.txt"
    Write-Host ""
}

if ($MissingPairedAssets.Count -gt 0) {
    Write-Host "UYARI: .meta dosyasi bulunan fakat package'a alinmayan source asset var." -ForegroundColor Yellow
    Write-Host "runtime-asset-report.txt dosyasini kontrol et."
    Write-Host ""
}

Write-Host "Package includes:" -ForegroundColor Cyan
Write-Host "- Assets/Glassfall source + Unity assets"
Write-Host "- runtime art/audio/video + unknown future binary types under caps"
Write-Host "- all .meta files"
Write-Host "- ProjectSettings"
Write-Host "- Packages manifest/lock"
Write-Host "- zip.ps1"
Write-Host "- Git context / diffs / untracked list"
Write-Host "- project tree / source manifest"
Write-Host "- runtime asset report"
Write-Host "- SHA-256 package file manifest"
Write-Host "- package validation report"
Write-Host "- hand-off README"
Write-Host ""

Write-Host "Temp klasoru temizleniyor..."
Remove-Item $TempRoot -Recurse -Force

Write-Host ""
Write-Host "Tamam." -ForegroundColor Green
