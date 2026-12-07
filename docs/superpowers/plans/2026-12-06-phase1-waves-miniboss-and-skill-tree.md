# Glassfall Phase 1 — Continuous Waves, Mini-Bosses & Permanent Skill Tree Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:subagent-driven-development` (recommended) or `superpowers:executing-plans` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Upgrade Glassfall's non-boss encounters into continuous escalating enemy waves culminating in Arc Hunter Mini-Bosses, backed by a persistent Meta Level (1–30) and 12-node 3-branch Turkish Skill Tree.

**Architecture:** Introduce a pure C# meta progression rules/storage module (`Glassfall.Gameplay.Meta`) decoupled from MonoBehaviours, extend `EncounterSupportDirector` into a continuous wave + Mini-Boss trickle spawner orchestrated by `MicroRunController`, apply an immutable run-start `MetaSkillModifiers` snapshot across gameplay systems, and surface the experience through frosted-glass Turkish IMGUI overlays (`MetaSkillTreeOverlay`, wave/mini-boss HUD, reward reroll, and run-summary XP strip).

**Tech Stack:** Unity `6000.6.1f1`, C#, URP 2D, Unity New Input System, `PlayerPrefs` JSON persistence, NUnit (EditMode + PlayMode Test Runner).

**Spec:** `docs/superpowers/specs/2026-12-06-glassfall-progression-and-waves-design.md`

## Global Constraints

- Unity `6000.6.1f1`, URP 2D, New Input System (no legacy `UnityEngine.Input`).
- Keep all existing 32-bit pixel-art Boss and Enemy PNGs untouched (`Assets/Glassfall/Resources/Bosses/*.png`, `Assets/Glassfall/Resources/Enemies/*.png`).
- All player-facing UI copy must be in **Turkish** and match `GlassUiTheme` frosted-glass styling.
- Every modal or time-scale change must use `TimeScaleArbiter` (never write `Time.timeScale` directly) and honor `PauseMenuOverlay.IsPaused`.
- Zero per-frame GC allocations in wave update loops and `OnGUI` Repaint paths.
- All static caches/flags must reset cleanly via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
- World Boss encounters (Encounters 3, 6, 9) must remain pure 1v1 duels with zero continuous support waves.
- Preserve 100% pass rate on all 201 existing EditMode tests and all 5 core PlayMode tests (`BossEntrancePlayModeTests`, `BossFairFightPlayModeTests`, `BossFinalePlayModeTests`, `MultiWorldSmokeTests`).

## Review Focus

1. **Corrupted or partial JSON in `PlayerPrefs`** (`Glassfall_MetaProfile_V1`): must fall back cleanly to a fresh Level 1 profile without throwing exceptions or leaving null `NodeRanks`. *(Pinned in Task 1)*
2. **Level 30 hard cap overflow**: awarding huge XP at or past Level 30 must clamp `Level == 30`, cap `TotalSkillPoints == 29`, and never produce unspendable `AvailableSkillPoints` once all 29 ranks are maxed. *(Pinned in Task 1)*
3. **Wave fallback timer & Boss immunity**: if a player kites without killing enough enemies for `WaveMaxDurationSeconds`, `WaveAssault` must still transition cleanly to `MiniBossClimax`; and World Boss encounters (E3, E6, E9) must never enter `WaveAssault`. *(Pinned in Task 2 & Task 3)*
4. **Boss Checkpoint Retry modifier isolation**: editing or respeccing the Skill Tree from `RunSummaryOverlay` before clicking `TryRetryBossFromCheckpoint()` must NOT mutate the active run's locked modifier snapshot or re-grant `Sıvı Simyası` starter rewards. *(Pinned in Task 3)*
5. **Reward Reroll with small remaining pool**: calling `TryRerollActiveChoices()` when `RemainingRerolls == 0` must fail cleanly without altering choices, and calling it when `<= 3` rewards remain must still return valid unique offers without infinite loops. *(Pinned in Task 3)*

---

## File Structure

- **Create:** `Assets/Glassfall/Gameplay/Meta/MetaSkillTreeRules.cs` — Enums, 12-node catalog, XP/Level curve, prerequisite validation, free respec, and `MetaSkillModifiers` evaluator.
- **Create:** `Assets/Glassfall/Gameplay/Meta/MetaProgressionStore.cs` — `PlayerPrefs` JSON persistence, in-memory test isolation, per-run XP/level tracking, and `LevelUpOccurred` event.
- **Create:** `Assets/Glassfall/Gameplay/Combat/WaveEncounterRules.cs` — Pure C# wave profile table (E1, E2, E4, E5, E7, E8) and Mini-Boss HP/scale rules.
- **Create:** `Assets/Glassfall/Presentation/MetaSkillTreeOverlay.cs` — Frosted-glass 3-branch × 4-tier Turkish Skill Tree modal (editable & read-only modes).
- **Modify:** `Assets/Glassfall/Gameplay/Combat/SparkMite.cs` & `HeatDryer.cs` — Add `Defeated` event on kill.
- **Modify:** `Assets/Glassfall/Gameplay/Combat/EncounterSupportDirector.cs` — Add continuous wave spawner, safe perimeter spawning, kill tracking, fallback timer, and Mini-Boss trickle mode.
- **Modify:** `Assets/Glassfall/Gameplay/Combat/ArcHunter.cs` — Add `ConfigureMiniBossTier(...)` (`IsMiniBoss`) and `SetMetaCritStaggerBonus(...)`.
- **Modify:** `Assets/Glassfall/Gameplay/Run/MicroRunController.cs` — Orchestrate `WaveAssault` → `MiniBossClimax`, award Meta XP, and apply run-start `MetaSkillModifiers` snapshot.
- **Modify:** `DropletController.cs`, `DropletSplitSystem.cs`, `SplitLinkCombat.cs`, `SnapMergeBurstSystem.cs`, `MergedFormIdentity.cs`, `ContaminationSystem.cs`, `AvalancheRushSystem.cs`, `MidRunRewardController.cs` — Narrow additive meta-modifier hooks + reward Reroll & starter reward API.
- **Modify:** `MicroRunOverlay.cs`, `ArcHunterVisual.cs`, `MidRunRewardOverlay.cs`, `MainMenuCanvasController.cs`, `MainMenuOverlay.cs`, `RunSummaryOverlay.cs`, `PauseMenuOverlay.cs` — Wave/Mini-Boss HUD, Level-Up toast, Reroll pill, and Skill Tree entry points.
- **Create Tests:** `Assets/Glassfall/Tests/Editor/MetaProgressionTests.cs`, `WaveEncounterTests.cs`, `MetaRunIntegrationTests.cs`, and `Assets/Glassfall/Tests/PlayMode/WaveAndSkillTreePlayModeTests.cs`.
- **Modify Test:** `Assets/Glassfall/Tests/PlayMode/LivePlaytestCaptureTests.cs`.

---

### Task 1: Meta Progression Core & 12-Node Skill Tree Rules

**Files:**
- Create: `Assets/Glassfall/Gameplay/Meta/MetaSkillTreeRules.cs`
- Create: `Assets/Glassfall/Gameplay/Meta/MetaProgressionStore.cs`
- Test: `Assets/Glassfall/Tests/Editor/MetaProgressionTests.cs`

**Interfaces:**
- Produces in `Glassfall.Gameplay.Meta`:
  - `enum MetaSkillBranch { FlowAndMass = 0, ArcAndResonance = 1, GlassMastery = 2 }`
  - `enum MetaSkillNodeId` (12 values: `StartingMass`, `SurfaceSpeed`, `PurifiedMembrane`, `AvalancheStart`, `KeenLink`, `EfficientCell`, `CoreBreaker`, `ShockwaveMaster`, `WisdomDew`, `WideAttraction`, `DoubleChance`, `LiquidAlchemy`)
  - `readonly struct MetaSkillNodeSpec` (`Id`, `Branch`, `Tier`, `MaxRank`, `Prerequisite`, `DisplayNameTr`, `EffectSummaryTr`, `DetailTr`)
  - `sealed class MetaProgressionProfile` (`Version`, `TotalXp`, `Level`, `NodeRanks[12]`, `BossesDefeatedMask`, `SelectedLiquidFormId`, `TotalSkillPoints`, `SpentSkillPoints`, `AvailableSkillPoints`)
  - `readonly struct MetaSkillModifiers` (`StartingMassBonus`, `MoveSpeedMultiplier`, `ContaminationDamageMultiplier`, `WorldStartAvalancheCharge01`, `AvalancheDurationBonusSeconds`, `LinkDamageMultiplier`, `SplitCostMultiplier`, `BossCoreCritAndStaggerMultiplier`, `SnapMergeDamageMultiplier`, `SnapMergeRadiusMultiplier`, `XpGainMultiplier`, `MergedAttractionAndCollectionMultiplier`, `RewardRerollCharges`, `GrantStarterPassiveReward`)
  - `static class MetaSkillTreeRules`:
    - `public const int MaxLevel = 30;`
    - `public const int NodeCount = 12;`
    - `public static int GetXpRequiredForLevel(int level)` (`100 + (level - 1) * 65`)
    - `public static int ComputeLevelFromTotalXp(int totalXp, out int xpIntoLevel, out int xpForNextLevel)`
    - `public static MetaSkillNodeSpec GetNodeSpec(MetaSkillNodeId id)`
    - `public static MetaSkillNodeSpec[] GetAllNodeSpecs()`
    - `public static bool CanInvestPoint(MetaProgressionProfile profile, MetaSkillNodeId id)`
    - `public static bool TryInvestPoint(MetaProgressionProfile profile, MetaSkillNodeId id)`
    - `public static void RespecAll(MetaProgressionProfile profile)`
    - `public static MetaSkillModifiers EvaluateModifiers(MetaProgressionProfile profile)`
    - `public static int GetXpRewardForEnemy(bool isHeatDryer, bool isMiniBoss, bool isWorldBoss, int worldIndex)`
  - `static class MetaProgressionStore`:
    - `public static event Action<int, int> LevelUpOccurred;` `(newLevel, levelsGained)`
    - `public static MetaProgressionProfile Current { get; }`
    - `public static int RunXpEarned { get; }`
    - `public static int RunLevelsGained { get; }`
    - `public static void ResetRunTracking()`
    - `public static int AwardXp(int baseXp, bool flushToDisk = false)`
    - `public static void RecordWorldBossDefeated(int worldIndex)`
    - `public static bool TryInvestPoint(MetaSkillNodeId id)`
    - `public static void RespecAll()`
    - `public static void Save()`
    - `public static void SetInMemoryProfileForTests(MetaProgressionProfile profile)` / `ClearTestOverride()`

- [ ] **Step 1: Write failing EditMode tests in `Assets/Glassfall/Tests/Editor/MetaProgressionTests.cs`**

Cover:
- `XpCurveAdvancesLevelsAndHardCapsAtLevel30With29SkillPoints` (assert L1→L2 = 100, L2→L3 = 165, total 29 max ranks across all 12 nodes, awarding `999999` XP clamps `Level == 30` and `AvailableSkillPoints == 0` when all 29 ranks are invested).
- `PrerequisitesBlockHigherTiersUntilPreviousTierHasAtLeastOneRank` (assert T2/T3/T4 fail until prior tier rank ≥ 1, succeed once unlocked, and fail at `MaxRank`).
- `RespecRefundsAllSpentPointsCleanly` (invest 5 points across branches → `RespecAll` → `SpentSkillPoints == 0`, `AvailableSkillPoints == TotalSkillPoints`).
- `EvaluateModifiersMatchesExactSpecValuesAtMaxRanks` (verify all 12 node bonuses at max rank: `+4.5` mass, `1.15x` speed, `0.82x` contamination, `0.60` avalanche charge + `0.75s`, `1.18x` link damage, `0.70x` split cost, `1.24x` boss crit/stagger, `1.30x` snap damage / `1.25x` snap radius, `1.36x` XP, `1.30x` attraction/collection, `2` rerolls, `GrantStarterPassiveReward == true`).
- `CorruptedOrPartialJsonFallsBackToFreshLevel1Profile` (feed malformed JSON & truncated `NodeRanks` to deserialization helper → returns valid Level 1 profile with `NodeRanks.Length == 12`, no exception).

- [ ] **Step 2: Run EditMode tests to verify they fail**

Run Unity EditMode test runner with `-testFilter "MetaProgressionTests"`. Expected: compile/fail (types do not exist yet).

- [ ] **Step 3: Implement `MetaSkillTreeRules.cs` and `MetaProgressionStore.cs`**

Implement all exact formulas, Turkish copy from the spec, `[Serializable]` DTO normalization (`EnsureValid()` clamps `Level` to `[1..30]`, resizes `NodeRanks` to `12`, clamps each rank to `[0..MaxRank]`), JSON load/save with `try/catch` fallback, `AwardXp` multiplying by `EvaluateModifiers(profile).XpGainMultiplier`, and `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` static cache reset.

- [ ] **Step 4: Run `MetaProgressionTests` and verify PASS**

Run Unity EditMode test runner with `-testFilter "MetaProgressionTests"`. Expected: all new tests PASS, `EXIT=0`.

- [ ] **Step 5: Commit Task 1**

```powershell
git add Assets/Glassfall/Gameplay/Meta Assets/Glassfall/Tests/Editor/MetaProgressionTests.cs
git commit -m "feat(meta): add permanent level curve, 12-node skill tree rules, and profile store"
```

---

### Task 2: Continuous Enemy Wave Spawner & Arc Hunter Mini-Boss Tier

**Files:**
- Create: `Assets/Glassfall/Gameplay/Combat/WaveEncounterRules.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/SparkMite.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/HeatDryer.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/EncounterSupportDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/ArcHunter.cs`
- Test: `Assets/Glassfall/Tests/Editor/WaveEncounterTests.cs`

**Interfaces:**
- Produces:
  - `readonly struct WaveEncounterProfile` (`KillTarget`, `MaxDurationSeconds`, `MaxConcurrentAlive`, `SpawnIntervalSeconds`, `InitialBurstCount`, `DryerChance01`, `DryerUnlockKillCount`)
  - `static class WaveEncounterRules`:
    - `public static WaveEncounterProfile GetProfileForEncounter(int encounterIndex)` (exact spec table for E1, E2, E4, E5, E7, E8)
    - `public static float GetMiniBossHpMultiplier(int worldIndex)` (`1.35f / 1.70f / 2.10f`)
    - `public static float GetMiniBossScaleMultiplier()` (`1.18f`)
  - `SparkMite.Defeated` (`event Action<SparkMite>`) & `HeatDryer.Defeated` (`event Action<HeatDryer>`)
  - `EncounterSupportDirector`:
    - `public event Action<bool> SupportEnemyDefeated;` `(bool wasHeatDryer)`
    - `public bool IsWaveActive { get; }`
    - `public bool IsWaveComplete { get; }`
    - `public int WaveKills { get; }`
    - `public int WaveKillTarget { get; }`
    - `public float WaveProgress01 { get; }`
    - `public void BeginWaveAssault(int encounterIndex, Vector2 encounterCenter, Func<Vector2> playerPosProvider, SplitLinkCombat combat, SplitLinkSystem linkSystem, WetnessField wetnessField, ContaminationSystem contamination, Collider2D playableBounds)`
    - `public void SwitchToMiniBossTrickle()` (caps alive to 2 mites, spawn interval `6.0s`)
    - `public void StepWaveForTest(float deltaSeconds)` (deterministic EditMode step helper)
  - `ArcHunter`:
    - `public bool IsMiniBoss { get; }`
    - `public void ConfigureMiniBossTier(bool enabled, float hpMultiplier = 1.35f, float scaleMultiplier = 1.18f)`
    - `public void SetMetaCritAndStaggerMultiplier(float multiplier)` (scales `CoreCrit`, `StaggerCrit`, and stagger buildup)

- [ ] **Step 1: Write failing EditMode tests in `Assets/Glassfall/Tests/Editor/WaveEncounterTests.cs`**

Cover:
- `WaveProfilesMatchSpecTableAcrossAllThreeWorlds` (assert exact KillTarget/MaxDuration/MaxAlive/SpawnInterval for E1, E2, E4, E5, E7, E8 and Mini-Boss HP multipliers `1.35 / 1.70 / 2.10`).
- `WaveAssaultSpawnsOpeningPackAndCompletesOnKillTargetOrFallbackTimer` (assert opening pack spawns safely outside player radius, killing enemies increments `WaveKills` & fires `SupportEnemyDefeated`, reaching `KillTarget` sets `IsWaveComplete == true`; separate case verifying `StepWaveForTest(MaxDurationSeconds + 0.5f)` also triggers `IsWaveComplete == true`).
- `ArcHunterMiniBossTierScalesHealthWithoutTriggeringWorldBossStateMachine` (assert `IsMiniBoss == true`, `IsWorldBoss == false`, `EffectiveMaxHealth == baseMaxHealth * 1.70f`, and `ResetHunter()` clears `IsMiniBoss`).

- [ ] **Step 2: Run `WaveEncounterTests` to verify FAIL**

Run Unity EditMode test runner with `-testFilter "WaveEncounterTests"`. Expected: compile/fail.

- [ ] **Step 3: Implement `WaveEncounterRules.cs`, defeat events on `SparkMite`/`HeatDryer`, wave loop in `EncounterSupportDirector.cs`, and Mini-Boss tier on `ArcHunter.cs`**

Keep existing `SpawnSupportForEncounter(...)` intact as a compatibility wrapper if anything calls it; pause-guard `EncounterSupportDirector.Update()` (`if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f) return;`); prune dead GameObjects without allocating lists each frame.

- [ ] **Step 4: Run `WaveEncounterTests` + `BossFairFightTests` + `BossFinaleTests` and verify PASS**

Run Unity EditMode test runner. Expected: PASS, `EXIT=0`.

- [ ] **Step 5: Commit Task 2**

```powershell
git add Assets/Glassfall/Gameplay/Combat Assets/Glassfall/Tests/Editor/WaveEncounterTests.cs
git commit -m "feat(combat): add continuous enemy wave spawner and Arc Hunter Mini-Boss tier"
```

---

### Task 3: Run Orchestration, Meta Modifier Hooks & Reward Reroll

**Files:**
- Modify: `Assets/Glassfall/Gameplay/Droplet/DropletController.cs` (add `SetMetaMoveSpeedMultiplier(float)` + apply starting mass bonus)
- Modify: `Assets/Glassfall/Gameplay/Droplet/DropletSplitSystem.cs` (add `SetMetaSplitCostMultiplier(float)`)
- Modify: `Assets/Glassfall/Gameplay/Combat/SplitLinkCombat.cs` (add `SetMetaDamageMultiplier(float)`)
- Modify: `Assets/Glassfall/Gameplay/Combat/SnapMergeBurstSystem.cs` (add `SetMetaShockwaveModifiers(float dmgMult, float radiusMult)`)
- Modify: `Assets/Glassfall/Gameplay/Droplet/MergedFormIdentity.cs` (add `SetMetaAttractionMultiplier(float)`)
- Modify: `Assets/Glassfall/Gameplay/Droplet/DropletMergeSystem.cs` (add `SetMetaCollectionMultiplier(float)`)
- Modify: `Assets/Glassfall/Gameplay/Run/ContaminationSystem.cs` (add `SetMetaDamageMultiplier(float)`)
- Modify: `Assets/Glassfall/Gameplay/Surface/AvalancheRushSystem.cs` (add `SetMetaAvalancheModifiers(float worldStartCharge01, float extraDurationSeconds)` + `ApplyWorldStartBonus()`)
- Modify: `Assets/Glassfall/Gameplay/Rewards/MidRunRewardController.cs` (add `RemainingRerolls`, `SetMetaRerollCharges(int)`, `TryRerollActiveChoices()`, `TryGrantRandomStarterReward()`)
- Modify: `Assets/Glassfall/Gameplay/Run/MicroRunController.cs` (orchestrate `WaveAssault` → `MiniBossClimax`, bank Meta XP, snapshot & apply `MetaSkillModifiers` at run start only)
- Test: `Assets/Glassfall/Tests/Editor/MetaRunIntegrationTests.cs`

**Interfaces:**
- Consumes: `MetaProgressionStore`, `MetaSkillTreeRules`, `WaveEncounterRules`, `EncounterSupportDirector.BeginWaveAssault`, `ArcHunter.ConfigureMiniBossTier`.
- Produces on `MicroRunController`:
  - `public bool UseWavePreludeForNonBossEncounters { get; set; }` (defaults `true` when `Application.isPlaying`, `false` in EditMode unit tests unless explicitly enabled)
  - `public bool IsWaveAssaultActive { get; }`
  - `public int WaveKills { get; }`
  - `public int WaveKillTarget { get; }`
  - `public float WaveProgress01 { get; }`
  - `public float MiniBossAlertRemaining { get; }`
  - `public MetaSkillModifiers ActiveRunMetaModifiers { get; }`
- Produces on `MidRunRewardController`:
  - `public int RemainingRerolls { get; }`
  - `public bool TryRerollActiveChoices()`
  - `public MidRunReward TryGrantRandomStarterReward()`

- [ ] **Step 1: Write failing EditMode tests in `Assets/Glassfall/Tests/Editor/MetaRunIntegrationTests.cs`**

Cover:
- `RewardRerollConsumesChargeAvoidsIdenticalTrioAndHandlesSmallPool` (assert `RemainingRerolls` decrements `2 → 1 → 0`, fails at `0`, and still returns valid rewards when `<= 3` remain).
- `StarterAlchemyRewardGrantsOnePassiveUpgradeWithoutAdvancingStepCount` (assert `TryGrantRandomStarterReward()` applies a valid non-`None` reward cleanly).
- `RunStartMetaModifiersSnapshotPersistsAcrossBossCheckpointRetry` (invest points → start run → snapshot captured → respec/edit profile mid-run → `TryRetryBossFromCheckpoint()` → `ActiveRunMetaModifiers` remains equal to run-start snapshot and does not re-grant starter reward).
- `WorldBossEncountersSkipWaveAssaultWhileNonBossEncountersRunWaveBeforeMiniBoss` (assert E3/E6/E9 never activate `IsWaveAssaultActive`; non-boss E1 with `UseWavePreludeForNonBossEncounters = true` starts in `IsWaveAssaultActive == true` with `ArcHunter` inactive, then activates Mini-Boss `ArcHunter` when wave completes).

- [ ] **Step 2: Run `MetaRunIntegrationTests` to verify FAIL**

Run Unity EditMode test runner with `-testFilter "MetaRunIntegrationTests"`. Expected: compile/fail.

- [ ] **Step 3: Add narrow meta-modifier setters, reward Reroll/starter reward methods, and wire `MicroRunController` Wave→Mini-Boss + XP banking**

Ensure every setter defaults to `1f` / `0f` so zero-rank profiles behave 100% identically to baseline tests! Award XP through `MetaProgressionStore.AwardXp(...)` on:
- `EncounterSupportDirector.SupportEnemyDefeated`: `+12` (Mite) / `+28` (Dryer)
- Mini-Boss defeat: `+85` (flush to disk)
- World Boss defeat: `+250 / +375 / +550` + `RecordWorldBossDefeated(worldIdx)` (flush to disk)
- Run Complete: `+300` (flush to disk)
- Run Failed: `MetaProgressionStore.Save()`
On `ApplyWorldHandoffIfNeeded()`: call `_avalancheRush?.ApplyWorldStartBonus()` so `Çığ Başlangıcı` charges 60% at each new world!

- [ ] **Step 4: Run ALL EditMode tests and verify 100% PASS**

Run Unity EditMode test runner (full suite). Expected: all existing 201 + all new EditMode tests PASS, `EXIT=0`.

- [ ] **Step 5: Commit Task 3**

```powershell
git add Assets/Glassfall/Gameplay Assets/Glassfall/Tests/Editor/MetaRunIntegrationTests.cs
git commit -m "feat(run): integrate Wave->Mini-Boss orchestration, Meta XP banking, modifiers, and reward reroll"
```

---

### Task 4: Wave Progress HUD, Mini-Boss Header, Level-Up Toast & Reroll UI

**Files:**
- Modify: `Assets/Glassfall/Presentation/MicroRunOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/ArcHunterVisual.cs`
- Modify: `Assets/Glassfall/Presentation/MidRunRewardOverlay.cs`

**Interfaces:**
- Consumes: `MicroRunController.IsWaveAssaultActive`, `WaveKills`, `WaveKillTarget`, `WaveProgress01`, `MiniBossAlertRemaining`; `ArcHunter.IsMiniBoss`; `MetaProgressionStore.LevelUpOccurred`; `MidRunRewardController.RemainingRerolls`, `TryRerollActiveChoices()`.

- [ ] **Step 1: Add Wave Progress Bar, Mini-Boss Alert Banner & Non-Blocking Level-Up Toast to `MicroRunOverlay.cs`**

- Top-center frosted bar during `runController.IsWaveAssaultActive` (Repaint only, cached string): `DALGA BASKISI  ·  {kills} / {target}` with smooth fill bar.
- Brief `1.0s` pulsing amber banner when `runController.MiniBossAlertRemaining > 0.01f`: `⚠ MİNİ-BOSS BELİRDİ!  ·  ARK AVCISI`.
- Subscribe to `MetaProgressionStore.LevelUpOccurred` in `OnEnable`/`OnDisable` to trigger a `2.4s` golden toast (`★ SEVİYE {level}!  +1 YETENEK PUANI`) above the bottom Avalanche bar without blocking gameplay or pausing time.

- [ ] **Step 2: Add Mini-Boss visual badge to `ArcHunterVisual.cs`**

When `!_hunter.IsWorldBoss && _hunter.IsMiniBoss`, render the top bar with a golden-crimson accent and title `★ MİNİ-BOSS  ·  ARK AVCISI  ·  {TAKİP / YAN SÜZÜLME / ISLAK ROTA}` so Mini-Bosses feel unmistakably elevated above regular encounters.

- [ ] **Step 3: Add `↻ KARTLARI YENİLE ({remaining}) [R]` button + `R` hotkey to `MidRunRewardOverlay.cs` / `MidRunRewardController.cs`**

Render a centered frosted pill directly beneath the 3 prism cards whenever `rewardController.RemainingRerolls > 0`; clicking it or pressing `R` while choosing invokes `rewardController.TryRerollActiveChoices()` and plays `GlassfallAudioDirector.PlayCardSelect()`.

- [ ] **Step 4: Run EditMode tests to verify zero compilation/regression issues**

Run Unity EditMode test runner. Expected: 100% PASS, `EXIT=0`.

- [ ] **Step 5: Commit Task 4**

```powershell
git add Assets/Glassfall/Presentation/MicroRunOverlay.cs Assets/Glassfall/Presentation/ArcHunterVisual.cs Assets/Glassfall/Presentation/MidRunRewardOverlay.cs Assets/Glassfall/Gameplay/Rewards/MidRunRewardController.cs
git commit -m "feat(ui): add wave progress HUD, Mini-Boss bar, level-up toast, and reward reroll button"
```

---

### Task 5: Permanent Meta Skill Tree Modal & Menu / Summary / Pause Entry Points

**Files:**
- Create: `Assets/Glassfall/Presentation/MetaSkillTreeOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/MainMenuCanvasController.cs`
- Modify: `Assets/Glassfall/Presentation/MainMenuOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/RunSummaryOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/PauseMenuOverlay.cs`

**Interfaces:**
- Produces on `MetaSkillTreeOverlay`:
  - `public static bool IsOpen { get; }`
  - `public static void Open(bool readOnly, bool showNextRunNotice = false)`
  - `public static void Close()`
  - `public static MetaSkillTreeOverlay EnsureInstalled()`
  - `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` static reset.

- [ ] **Step 1: Create `Assets/Glassfall/Presentation/MetaSkillTreeOverlay.cs`**

Full-screen dimmed frosted-glass modal (`GUI.depth = -135`) using `GlassUiTheme`:
- **Header:** `YETENEK AĞACI`, `SEVİYE {Level}` (or `MAKSİMUM SEVİYE (30)`), XP bar, and `KULLANILABİLİR PUAN: {Available}` glowing badge.
- **3 Branch Columns** (`AKIŞ & KÜTLE`, `ARK & REZONANS`, `CAM HAKİMİYETİ`) × 4 Tier cards with vertical glowing connector lines (`T1 → T2 → T3 → T4`).
- Color-coded node states: Locked (muted slate), Available (bright cyan glow), Invested (emerald), Maxed (gold). Clicking an available node (when `!_readOnly`) calls `MetaProgressionStore.TryInvestPoint(id)` + `PlayCardSelect()`.
- **Footer:** Hovered node full Turkish detail text + contextual notice (`"Yetenek puanları Ana Menü veya Koşu Sonunda harcanır"` when read-only, `"Değişiklikler bir sonraki yeni koşuda geçerli olur"` when opened from Boss Checkpoint Retry) + `PUANLARI SIFIRLA` (when editable and `SpentSkillPoints > 0`) + `KAPAT [ESC]`.
- `ESC` closes the Skill Tree modal cleanly without toggling `PauseMenuOverlay` on the same frame.

- [ ] **Step 2: Wire entry points in Main Menu, Run Summary & Pause Menu**

- **Main Menu (`MainMenuCanvasController` & `MainMenuOverlay`):** Add `YETENEK AĞACI` pill button (rendered cleanly via IMGUI corner/bottom pill when menu is open so it requires zero risky `.unity` scene prefab edits, with golden badge `★ {N} PUAN` when `AvailableSkillPoints > 0`!). While `MetaSkillTreeOverlay.IsOpen`, block Main Menu clicks/start transitions.
- **Run Summary (`RunSummaryOverlay`):** Add compact XP/Level progress row (`+{RunXp} XP · SEVİYE {Level}` + golden `★ +{RunLevelsGained} SEVİYE!` badge when leveled up) and a `YETENEK AĞACI` button (`showNextRunNotice: showBossRetry`). Hide RunSummary behind Skill Tree when `MetaSkillTreeOverlay.IsOpen`.
- **Pause Menu (`PauseMenuOverlay`):** Add `YETENEK AĞACI (GÖRÜNTÜLE)` button opening `MetaSkillTreeOverlay.Open(readOnly: true)`. Ignore `ESC` unpause while `MetaSkillTreeOverlay.IsOpen`.

- [ ] **Step 3: Run EditMode tests to verify zero regressions**

Run Unity EditMode test runner. Expected: 100% PASS, `EXIT=0`.

- [ ] **Step 4: Commit Task 5**

```powershell
git add Assets/Glassfall/Presentation/MetaSkillTreeOverlay.cs Assets/Glassfall/Presentation/MainMenuCanvasController.cs Assets/Glassfall/Presentation/MainMenuOverlay.cs Assets/Glassfall/Presentation/RunSummaryOverlay.cs Assets/Glassfall/Presentation/PauseMenuOverlay.cs
git commit -m "feat(ui): add frosted-glass Skill Tree modal and Main Menu, Summary, and Pause hooks"
```

---

### Task 6: PlayMode End-to-End Verification & `LivePlaytestCaptureTests` Update

**Files:**
- Create: `Assets/Glassfall/Tests/PlayMode/WaveAndSkillTreePlayModeTests.cs`
- Modify: `Assets/Glassfall/Tests/PlayMode/LivePlaytestCaptureTests.cs`

**Interfaces:**
- Verifies end-to-end runtime integration in `Prototype` scene.

- [ ] **Step 1: Add `WaveAndSkillTreePlayModeTests.cs`**

Single cohesive `[UnityTest]` `WaveAssaultTriggersMiniBossBanksXpAndAppliesSkillTreeOnNextRun`:
- Inject isolated in-memory `MetaProgressionProfile` via `MetaProgressionStore.SetInMemoryProfileForTests(...)` (cleaned up in `finally` with `ClearTestOverride()`).
- Load `Prototype`, choose build, advance to Encounter 1.
- Assert `IsWaveAssaultActive == true` and `ArcHunter` is initially inactive.
- Defeat wave enemies until `IsWaveAssaultActive == false`; assert `ArcHunter` activates with `IsMiniBoss == true` and `RunXpEarned > 0`.
- Defeat Mini-Boss; assert `MetaProgressionStore.Current.TotalXp` increased by Mini-Boss XP and leveling up grants `AvailableSkillPoints >= 1`.
- Invest 1 point into `StartingMass` via `MetaProgressionStore.TryInvestPoint(...)`, verify `EvaluateModifiers().StartingMassBonus == 1.5f`.

- [ ] **Step 2: Update `LivePlaytestCaptureTests.cs`**

Update Encounter 1 transition steps to recognize `IsWaveAssaultActive` (either drive wave completion into Mini-Boss or verify Wave combat + Mini-Boss cleanly) without weakening any assertion.

- [ ] **Step 3: Run FULL EditMode + FULL PlayMode verification**

Run:
1. EditMode full suite (`-testPlatform EditMode`) — expect 100% PASS (`0` failed, `EXIT=0`).
2. PlayMode suite (`-testPlatform PlayMode -testFilter "BossEntrancePlayModeTests;BossFairFightPlayModeTests;BossFinalePlayModeTests;MultiWorldSmokeTests;WaveAndSkillTreePlayModeTests"`) — expect `6 / 6` PASS (`0` failed, `EXIT=0`).

- [ ] **Step 4: Commit Task 6**

```powershell
git add Assets/Glassfall/Tests/PlayMode
git commit -m "test(playmode): verify Wave->Mini-Boss loop, Meta XP banking, and Skill Tree integration"
```

---

## Self-Review Check

- **Spec coverage:** Every requirement in `docs/superpowers/specs/2026-12-06-glassfall-progression-and-waves-design.md` (6-encounter wave table, Mini-Boss scaling & trickle, pure 1v1 World Bosses, 12-node 3-branch Skill Tree, Level 30 / 29-point cap, free respec, Boss Checkpoint Retry snapshot isolation, Reroll button, Level-Up toast, Main Menu / Run Summary / Pause entry points, and `LivePlaytestCaptureTests` update) maps directly to Tasks 1–6.
- **Type consistency:** Every method name and property in Tasks 2–6 matches the exact `Interfaces` block produced in earlier tasks.
- **Review Focus:** All 5 high-risk edge cases (corrupted JSON, Level 30 cap overflow, wave fallback timer & World Boss skip, Boss Retry snapshot isolation, small-pool Reroll) have dedicated unit tests pinned in Tasks 1–3.
