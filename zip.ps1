$ProjectRoot = "C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype"
$OutputZip = "$env:USERPROFILE\Desktop\Glassfall-split-momentum-context.zip"
$TempRoot = Join-Path $env:TEMP "Glassfall-split-momentum-context"

Write-Host "Glassfall code package hazırlanıyor..." -ForegroundColor Cyan

# Eski temp/output varsa temizle
if (Test-Path $TempRoot) {
    Remove-Item $TempRoot -Recurse -Force
}

if (Test-Path $OutputZip) {
    Remove-Item $OutputZip -Force
}

New-Item -ItemType Directory -Path $TempRoot -Force | Out-Null

# ------------------------------------------------------------
# 1. Assets/Glassfall altındaki tüm C# dosyalarını relative
#    klasör yapısını koruyarak kopyala
# ------------------------------------------------------------

$GlassfallRoot = Join-Path $ProjectRoot "Assets\Glassfall"

Get-ChildItem $GlassfallRoot -Recurse -File -Filter "*.cs" | ForEach-Object {
    $RelativePath = $_.FullName.Substring($ProjectRoot.Length).TrimStart('\')
    $Destination = Join-Path $TempRoot $RelativePath
    $DestinationDir = Split-Path $Destination -Parent

    New-Item -ItemType Directory -Path $DestinationDir -Force | Out-Null
    Copy-Item $_.FullName $Destination -Force
}

# ------------------------------------------------------------
# 2. Unity sürüm bilgisini ekle
# ------------------------------------------------------------

$ProjectVersion = Join-Path $ProjectRoot "ProjectSettings\ProjectVersion.txt"

if (Test-Path $ProjectVersion) {
    $Destination = Join-Path $TempRoot "ProjectSettings\ProjectVersion.txt"
    New-Item -ItemType Directory -Path (Split-Path $Destination -Parent) -Force | Out-Null
    Copy-Item $ProjectVersion $Destination -Force
}

# ------------------------------------------------------------
# 3. Git durumunu text olarak ekle
# ------------------------------------------------------------

Push-Location $ProjectRoot

$GitInfoPath = Join-Path $TempRoot "git-context.txt"

@(
    "=== BRANCH ==="
    (git branch --show-current 2>&1)
    ""
    "=== HEAD ==="
    (git rev-parse HEAD 2>&1)
    ""
    "=== STATUS ==="
    (git status --short 2>&1)
    ""
    "=== LAST 10 COMMITS ==="
    (git log --oneline -10 2>&1)
    ""
    "=== DIFF STAT ==="
    (git diff --stat 2>&1)
) | Set-Content $GitInfoPath -Encoding UTF8

Pop-Location

# ------------------------------------------------------------
# 4. Manifest oluştur
# ------------------------------------------------------------

$ManifestPath = Join-Path $TempRoot "manifest.txt"

@(
    "Glassfall Split Momentum Bugfix Context"
    "Project root: $ProjectRoot"
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    ""
    "Included:"
    "- Assets/Glassfall/**/*.cs"
    "- ProjectSettings/ProjectVersion.txt"
    "- git-context.txt"
    ""
    "Purpose:"
    "- Split initial momentum mirroring bugfix"
    "- Parent velocity V"
    "- Primary initial velocity V"
    "- Mirror initial velocity -V"
    "- Preserve existing split/remerge/wetness/surface/trail behavior"
) | Set-Content $ManifestPath -Encoding UTF8

# ------------------------------------------------------------
# 5. ZIP oluştur
# ------------------------------------------------------------

Compress-Archive `
    -Path (Join-Path $TempRoot "*") `
    -DestinationPath $OutputZip `
    -CompressionLevel Optimal

# Temp temizle
Remove-Item $TempRoot -Recurse -Force

Write-Host ""
Write-Host "Hazır:" -ForegroundColor Green
Write-Host $OutputZip -ForegroundColor Yellow