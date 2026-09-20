$ErrorActionPreference = "Stop"

# ============================================================
# GLASSFALL HAND-OFF PACKAGE
# ============================================================

$ProjectRoot = "C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype"
$OutputZip = "$env:USERPROFILE\Desktop\Glassfall-handoff-context.zip"
$TempRoot = Join-Path $env:TEMP "Glassfall-handoff-context"

# Runtime binary asset başına maksimum boyut.
# Büyük kaynak dosyaların hand-off ZIP'ini şişirmesini engeller.
$MaxBinaryAssetMB = 5
$MaxBinaryAssetBytes = $MaxBinaryAssetMB * 1MB

# Bu iki alan proje ilerledikçe gerektiğinde güncellenebilir.
$CurrentConceptualStage = @"
Core Feel Polish V1 is essentially complete.

Validated / integrated:
- core movement and native Physics2D collision
- mass and neutral droplet collection
- random neutral droplet spawning
- inverse split / re-merge
- CPU-authoritative wetness
- production wet trail visuals
- DirtyGlass gameplay and presentation
- collect / split / re-merge visual feedback
- minimum audio feedback
- subtle camera feedback
"@

$NextRecommendedMilestone = @"
External blind playtest build.

Do not add combat/cards/new core mechanics before validating whether
new players can understand and enjoy the current movement, mass,
wetness and inverse-split loop without developer explanation.
"@

Write-Host ""
Write-Host "Glassfall hand-off paketi hazirlaniyor..." -ForegroundColor Cyan
Write-Host "Project: $ProjectRoot"
Write-Host ""

if (-not (Test-Path $ProjectRoot -PathType Container)) {
    throw "Project root bulunamadi: $ProjectRoot"
}

# ------------------------------------------------------------
# Eski temp/output temizliği
# ------------------------------------------------------------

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
    $resolvedFile = (Resolve-Path $FullPath).Path

    if (-not $resolvedFile.StartsWith(
        $resolvedRoot,
        [System.StringComparison]::OrdinalIgnoreCase
    )) {
        throw "Project disindaki dosyaya erisilmeye calisildi: $resolvedFile"
    }

    return $resolvedFile.Substring($resolvedRoot.Length).TrimStart('\')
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
            $message = @(
                "Git command failed."
                "Command: git $($Arguments -join ' ')"
                "Exit code: $($process.ExitCode)"
                ""
                "STDERR:"
                ($stderr -join [Environment]::NewLine)
            ) -join [Environment]::NewLine

            throw $message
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


# ============================================================
# ASSET COPY REPORT
# ============================================================

$IncludedBinaryAssets = New-Object System.Collections.Generic.List[string]
$ExcludedLargeAssets = New-Object System.Collections.Generic.List[string]


# ============================================================
# 1. Assets/Glassfall
# ============================================================

$GlassfallRoot = Join-Path $ProjectRoot "Assets\Glassfall"

# Bunlar source / Unity text-config asset'leri.
# Boyut limiti uygulanmadan dahil edilir.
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
    ".yml"
)

# Gerçek runtime art/audio asset'leri.
# Bunlar dosya başına size cap ile dahil edilir.
$RuntimeBinaryExtensions = @(
    ".wav",
    ".ogg",
    ".mp3",
    ".aif",
    ".aiff",

    ".png",
    ".jpg",
    ".jpeg",
    ".tga",
    ".bmp",
    ".gif",

    ".ase",
    ".aseprite",
    ".psd"
)

if (Test-Path $GlassfallRoot) {

    Get-ChildItem $GlassfallRoot -Recurse -File | ForEach-Object {

        $file = $_
        $extension = $file.Extension

        if ($AlwaysIncludeExtensions -contains $extension) {

            Copy-RelativeFile $file.FullName | Out-Null
            return
        }

        if ($RuntimeBinaryExtensions -contains $extension) {

            $relative = Get-RelativeProjectPath $file.FullName

            if ($file.Length -le $MaxBinaryAssetBytes) {

                Copy-RelativeFile $file.FullName | Out-Null

                $IncludedBinaryAssets.Add(
                    ("{0} | {1:N2} MB" -f $relative, ($file.Length / 1MB))
                )

            }
            else {

                $ExcludedLargeAssets.Add(
                    ("{0} | {1:N2} MB | limit {2} MB" -f `
                        $relative,
                        ($file.Length / 1MB),
                        $MaxBinaryAssetMB)
                )
            }
        }
    }
}


# ============================================================
# 2. zip.ps1 KENDISI
# ============================================================

Copy-RelativeFile (Join-Path $ProjectRoot "zip.ps1") | Out-Null


# ============================================================
# 3. ROOT DOCS / CONFIG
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
#
# ProjectSettings küçük ve Unity davranışını anlamak için değerlidir.
# Library/UserSettings gibi generated/local klasörler alınmaz.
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

Copy-RelativeFile `
    (Join-Path $ProjectRoot "Packages\manifest.json") |
    Out-Null

Copy-RelativeFile `
    (Join-Path $ProjectRoot "Packages\packages-lock.json") |
    Out-Null


# ============================================================
# 6. Git context
# ============================================================

$GitContextPath = Join-Path $TempRoot "git-context.txt"

$gitBranch      = Invoke-GitCapture @("branch", "--show-current")
$gitHead        = Invoke-GitCapture @("rev-parse", "HEAD")
$gitShortHead   = Invoke-GitCapture @("rev-parse", "--short", "HEAD")
$gitStatus      = Invoke-GitCapture @("status")
$gitStatusShort = Invoke-GitCapture @("status", "--short")
$gitLog         = Invoke-GitCapture @("log", "--oneline", "--decorate", "-25")
$gitDiffStat    = Invoke-GitCapture @("diff", "--stat")
$gitCachedStat  = Invoke-GitCapture @("diff", "--cached", "--stat")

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
    ""

    "=== GIT WARNINGS ==="

    $gitBranch.StdErr
    $gitHead.StdErr
    $gitShortHead.StdErr
    $gitStatus.StdErr
    $gitStatusShort.StdErr
    $gitLog.StdErr
    $gitDiffStat.StdErr
    $gitCachedStat.StdErr

) | Set-Content $GitContextPath -Encoding UTF8


# ------------------------------------------------------------
# Full working-tree diff
# ------------------------------------------------------------

$gitWorkingDiff = Invoke-GitCapture @("diff")

$gitWorkingDiff.StdOut |
    Set-Content `
        (Join-Path $TempRoot "git-working-tree.diff") `
        -Encoding UTF8


# ------------------------------------------------------------
# Full staged diff
# ------------------------------------------------------------

$gitStagedDiff = Invoke-GitCapture @("diff", "--cached")

$gitStagedDiff.StdOut |
    Set-Content `
        (Join-Path $TempRoot "git-staged.diff") `
        -Encoding UTF8


# ------------------------------------------------------------
# Untracked files
# ------------------------------------------------------------

$gitUntracked = Invoke-GitCapture @(
    "ls-files",
    "--others",
    "--exclude-standard"
)

$gitUntracked.StdOut |
    Set-Content `
        (Join-Path $TempRoot "git-untracked-files.txt") `
        -Encoding UTF8


# ------------------------------------------------------------
# Git warnings
#
# LF/CRLF gibi stderr warning'leri diff dosyasını kirletmeden
# ayrı bir dosyada tutulur.
# ------------------------------------------------------------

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
    "(none)" |
        Set-Content $GitWarningsPath -Encoding UTF8
}
else {
    $allGitWarnings |
        Select-Object -Unique |
        Set-Content $GitWarningsPath -Encoding UTF8
}

# ============================================================
# 7. Project tree
#
# Bu gerçek project tree'dir.
# ZIP'e dahil edilmeyen büyük asset'ler burada yine görünür.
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

if (Test-Path $GlassfallRoot) {

    Get-ChildItem `
        $GlassfallRoot `
        -Recurse `
        -File `
        -Filter "*.cs" |
        ForEach-Object {
            $_.FullName.Substring($ProjectRoot.Length).TrimStart('\')
        } |
        Sort-Object |
        Set-Content $SourceManifest -Encoding UTF8
}


# ============================================================
# 9. Runtime asset report
# ============================================================

$AssetReportPath = Join-Path $TempRoot "runtime-asset-report.txt"

@(
    "GLASSFALL RUNTIME ASSET COPY REPORT"
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    ""
    "Binary file size limit:"
    "$MaxBinaryAssetMB MB per file"
    ""
    "=== INCLUDED BINARY ASSETS ==="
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
"=== EXCLUDED LARGE BINARY ASSETS ===" |
    Add-Content $AssetReportPath -Encoding UTF8

if ($ExcludedLargeAssets.Count -eq 0) {
    "(none)" | Add-Content $AssetReportPath -Encoding UTF8
}
else {
    $ExcludedLargeAssets |
        Sort-Object |
        Add-Content $AssetReportPath -Encoding UTF8
}


# Eski isimle de ayrı kısa liste bırak.
$ExcludedLargeAssetsPath = Join-Path $TempRoot "excluded-large-assets.txt"

if ($ExcludedLargeAssets.Count -eq 0) {
    "(none)" |
        Set-Content $ExcludedLargeAssetsPath -Encoding UTF8
}
else {
    $ExcludedLargeAssets |
        Sort-Object |
        Set-Content $ExcludedLargeAssetsPath -Encoding UTF8
}


# ============================================================
# 10. HAND-OFF README
# ============================================================

$ManifestPath = Join-Path $TempRoot "HANDOFF-README.txt"

@"
GLASSFALL HAND-OFF CONTEXT PACKAGE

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
CURRENT CORE IDENTITY
============================================================

Glassfall is a 2D top-down action-roguelike prototype built around
controllable water-droplet behavior.

Core identity:

- momentum / flow
- mass
- neutral droplet collection
- split / re-merge
- full inverse Primary/Mirror control
- self-created wet trails
- surface interaction

The project does NOT attempt real fluid simulation.

Design philosophy:

FLUID SIMULATION değil.
FLUID ILLUSION.


============================================================
IMPORTANT VALIDATED SYSTEMS
============================================================

- Custom arcade momentum movement
- Unity native Physics2D collision resolution
- Mass-dependent radius and movement
- Neutral droplet consumption
- Weighted random neutral droplet spawning
- CPU-authoritative WetnessGrid
- Distance-based wet trail deposition
- Wetness speed/drag modifiers
- Production wet trail presentation
- DirtyGlass gameplay modifiers
- DirtyGlass production presentation
- Full inverse Primary/Mirror controls
- Permanent split mass cost
- Safe split spawning
- Independent split-child physics
- Independent child wetness/surface/trails
- Automatic re-merge
- Momentum-weighted re-merge
- Mirrored initial split momentum
- Collect / split / re-merge visual feedback
- Minimum collect / split / re-merge audio
- Subtle camera feedback


============================================================
IMPORTANT ARCHITECTURAL RULES
============================================================

Wetness gameplay truth stays CPU-side.

Rendering/shaders are presentation-only.

Gameplay systems must not depend on:

- shaders
- audio
- camera feedback
- presentation pulses

Movement collision resolution stays on Unity native Physics2D.

The deprecated custom CollisionMotor2D architecture must not return.


============================================================
DEPRECATED DESIGN
============================================================

The old passive-child / 65-35 split concept is NOT authoritative.

Current design:

- split has a permanent cost
- remaining mass is split equally
- Primary receives input V
- Mirror receives input -V
- each child owns its own world/physics state
- automatic re-merge


============================================================
PACKAGE CONTENTS
============================================================

Included:

- Assets/Glassfall source files
- Unity scenes and prefabs
- shaders/material/config assets
- small runtime audio/art assets
- all .meta files
- ProjectSettings
- Packages manifest/lock
- zip.ps1
- Git branch/HEAD/status/log
- working-tree diff
- staged diff
- untracked-file list
- project tree
- C# source manifest
- runtime asset report


Runtime binary asset rule:

Files with supported runtime binary extensions are included only when
their individual size is <= $MaxBinaryAssetMB MB.

Large omitted runtime assets are listed in:

excluded-large-assets.txt

and:

runtime-asset-report.txt


============================================================
INTENTIONALLY EXCLUDED
============================================================

- Library
- Temp
- Logs
- Obj
- Build
- Builds
- UserSettings
- Unity cache/generated files
- runtime binary assets larger than $MaxBinaryAssetMB MB


============================================================
START HERE
============================================================

Before proposing code changes inspect:

1. HANDOFF-README.txt
2. git-context.txt
3. git-working-tree.diff
4. git-staged.diff
5. git-untracked-files.txt
6. source-manifest.txt
7. project-tree.txt
8. runtime-asset-report.txt
9. actual C# / scene / prefab files

If documentation and implementation disagree, the actual current
implementation and tested runtime behavior take priority.

Do not reset, clean, overwrite or discard the user's uncommitted work.

"@ | Set-Content $ManifestPath -Encoding UTF8


# ============================================================
# 11. ZIP
# ============================================================

Compress-Archive `
    -Path (Join-Path $TempRoot "*") `
    -DestinationPath $OutputZip `
    -CompressionLevel Optimal


# ============================================================
# 12. SUMMARY
# ============================================================

$ZipInfo = Get-Item $OutputZip

Write-Host ""
Write-Host "HAND-OFF ZIP HAZIR" -ForegroundColor Green
Write-Host ""

Write-Host "Path:" -ForegroundColor Cyan
Write-Host $OutputZip -ForegroundColor Yellow
Write-Host ""

Write-Host "ZIP size:" -ForegroundColor Cyan
Write-Host ("{0:N2} MB" -f ($ZipInfo.Length / 1MB))
Write-Host ""

Write-Host "Included runtime binary assets:" -ForegroundColor Cyan
Write-Host $IncludedBinaryAssets.Count
Write-Host ""

Write-Host "Excluded large runtime assets:" -ForegroundColor Cyan
Write-Host $ExcludedLargeAssets.Count
Write-Host ""

if ($ExcludedLargeAssets.Count -gt 0) {
    Write-Host "Buyuk asset listesi:" -ForegroundColor Yellow
    Write-Host "excluded-large-assets.txt"
    Write-Host ""
}

Write-Host "Package includes:" -ForegroundColor Cyan
Write-Host "- Assets/Glassfall source + Unity assets"
Write-Host "- small runtime art/audio assets"
Write-Host "- all .meta files"
Write-Host "- scenes / prefabs / shaders"
Write-Host "- ProjectSettings"
Write-Host "- Packages manifest/lock"
Write-Host "- zip.ps1"
Write-Host "- Git context / diffs / untracked list"
Write-Host "- project tree / source manifest"
Write-Host "- runtime asset report"
Write-Host "- hand-off README"
Write-Host ""

Write-Host "Temp klasoru temizleniyor..."

Remove-Item $TempRoot -Recurse -Force

Write-Host ""
Write-Host "Tamam." -ForegroundColor Green