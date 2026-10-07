$ErrorActionPreference = 'Stop'

$required = @(
    'Assets/Glassfall/Gameplay/Link/SplitLinkGeometry.cs',
    'Assets/Glassfall/Gameplay/Link/SplitLinkSystem.cs',
    'Assets/Glassfall/Gameplay/Encounter/ResonanceNode.cs',
    'Assets/Glassfall/Gameplay/Combat/ArcHunter.cs',
    'Assets/Glassfall/Gameplay/Combat/SplitLinkCombat.cs',
    'Assets/Glassfall/Presentation/SplitLinkVisual.cs',
    'Assets/Glassfall/Presentation/ResonanceNodeVisual.cs',
    'Assets/Glassfall/Presentation/ArcHunterVisual.cs',
    'Assets/Glassfall/Editor/GlassfallGameplayV1Setup.cs',
    'Assets/Glassfall/Tests/Editor/SplitLinkGeometryTests.cs'
)

$missing = @()
foreach ($path in $required) {
    if (-not (Test-Path -LiteralPath $path)) {
        $missing += $path
    }
}

if ($missing.Count -gt 0) {
    Write-Host 'FAIL: Missing implementation files:' -ForegroundColor Red
    $missing | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    exit 1
}

Write-Host 'PASS: Glassfall Gameplay V1 implementation files are present.' -ForegroundColor Green
Write-Host "Verified $($required.Count) C# files."
Write-Host 'Next: open Unity, wait for compilation, then check Console for red errors.'
