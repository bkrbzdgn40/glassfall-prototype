# Link Morphs, Synergy Evolutions, Endless Storm Loop & Storm Pacts Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver 4 physics-changing Link Morphs (`Bağ Formları`), 6 automatic Synergy Evolutions (`Sinerji Evrimleri`), an Endless Storm Loop (`Loop 2, 3, ...`) with cumulative scoring and dual-mutation Mini-Bosses, and 6 toggleable Storm Pacts (`Basınç 0–10`) with bespoke ElevenLabs SFX and full Direct3D 12 EditMode test coverage.

**Architecture:** Pure deterministic rule modules (`LinkMorphRules`, `SynergyEvolutionRules`, `EndlessLoopRules`, `StormPactRules`) drive a dedicated runtime `LinkMorphController` alongside `MicroRunController`, extending `DropletSplitSystem`, `SplitLinkCombat`, `ArcHunter`, `EncounterSupportDirector`, `MidRunRewardController`, `DynamicGlassEventDirector`, `RunSummaryOverlay`, and `MainMenuCanvasController` strictly through additive, reflection-safe methods so all 253 existing tests stay green.

**Tech Stack:** Unity `6000.6.1f1`, URP 2D, C#, New Input System, ElevenLabs MCP SFX, NUnit EditMode Tests (`Glassfall.EditorTests.asmdef` reflection pattern), Direct3D 12 batchmode verification.

**Spec:** `docs/superpowers/specs/2026-12-08-link-morphs-endless-loop-and-pacts-design.md`

## Global Constraints

- Preserve all 253 existing EditMode tests without weakening assertions.
- Never overload or add optional parameters to reflection-looked-up methods: `SplitLinkCombat.ApplyBurstInRadius`, `SplitLinkCombat.ApplyLineBeamBurst`, `ArcHunter.ConfigureMiniBossTier`, `MetaProgressionStore.DeserializeOrDefault`, `MicroBuildChoiceController.TryChoose`, `EncounterSupportDirector.BeginWaveAssault`, `ReMergeResult` constructors.
- All new `Update()`/`FixedUpdate()` loops must guard against `PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f`.
- All new runtime `Material` objects must clean up via `if (Application.isPlaying) Destroy(mat); else DestroyImmediate(mat);` in `OnDestroy()`.
- All new static state must reset under `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
- All UI copy is crisp, non-tutorial Turkish matching Option B (`GlassUiTheme` Prism Cut & Liquid Meniscus), with `EventType.Repaint` guard on non-interactive HUD overlays.
- `MetaProgressionProfile` extensions must remain backward-compatible with existing `PlayerPrefs` JSON (new `int` fields default cleanly to `0`).
- Verify final build with Unity `6000.6.1f1` Direct3D 12 (never `-nographics`), `0` C#/shader/EditMode Destroy warnings.

## Review Focus

1. **`SlingshotTether` false-trigger & Snap-Merge knockback conflict:** A tiny accidental merge (`LastPeakSplitSeparation < 2.2m`) must NOT trigger a Slingshot launch; a wide snap-merge (`LastPeakSplitSeparation >= 2.2m && ClosingSpeed >= 1.25f`) MUST suppress `SnapMergeBurstSystem`'s radial push while keeping burst damage/VFX, launch Primary cleanly inside `playableBounds` + Boss Arena Seal, and hit each enemy at most once per launch via Heavy Burst (`IsHeavyBurstActive == true`).
2. **`EchoOrbit` wall/seal containment & clean re-merge:** Orbiting Mirror must expand to `3.6m` when Primary is stationary, tighten to `1.85m` / `5.6 rad/s` when moving fast, clamp strictly inside `playableBounds` and active Boss Arena Seal, and collapse cleanly on Split/Merge (`Space`/`RMB`) without leaving `OrbitMirrorModeEnabled` stuck across runs.
3. **Loop 2+ Mid-Run Reward exhaustion & cumulative progress:** Loop 2 must offer remaining uncollected cards via loop-scoped step keys (`LoopIndex * 100 + CurrentEncounter`); once all 13 cards are owned, `RewardChoice` must auto-skip into `Recovery` with `+2` mass & `+20%` Avalanche (never soft-locking). Clearing Loop 1+ must persist `HighestLoopReached` & `HighestPressureCleared` immediately on `MicroRunPhase.Complete`, and Boss Checkpoint Retry must be disabled whenever `LoopIndex >= 2 || ActiveStormPressure > 0`.
4. **Storm Pact rule isolation & cleanup:** All 6 Storm Pacts (`ShortCircuit`, `RelentlessEvents`, `TwinWardens`, `FragileGlass`, `HyperStorm`, `AridPane`) must apply cleanly at run start, never corrupt `MetaProgressionStore.AwardXp` legacy tests, and reset cleanly when starting a new run with Pressure `0`.
5. **Dual Link Morph stacking & Synergy Evolution idempotency:** Holding Primary + Secondary Morph on Loop 2+ must allow multiple independent Synergy Evolutions to unlock at most once per run without duplicate toasts/bonuses, and `TriPrismAnchor` / `VolatileTrail` / `SlingshotTether` heavy bursts must reliably shatter `FrostShell` & `Armored` Mini-Boss shields.

---

### Task 1: Core Data Rules & Backward-Compatible Meta Persistence

**Files:**
- Create: `Assets/Glassfall/Gameplay/Builds/LinkMorphRules.cs`
- Create: `Assets/Glassfall/Gameplay/Builds/SynergyEvolutionRules.cs`
- Create: `Assets/Glassfall/Gameplay/Run/EndlessLoopRules.cs`
- Create: `Assets/Glassfall/Gameplay/Meta/StormPactRules.cs`
- Modify: `Assets/Glassfall/Gameplay/Meta/MetaSkillTreeRules.cs` (extend `MetaProgressionProfile` with 3 `int` fields)
- Modify: `Assets/Glassfall/Gameplay/Meta/MetaProgressionStore.cs` (add `ToggleStormPact`, `SetStormPactsMask`, `RecordLoopCompleted`)

**Interfaces:**
- Produces:
  - `LinkMorphId` (`None, TriPrismAnchor, VolatileTrail, SlingshotTether, EchoOrbit`), `LinkMorphSpec`, `LinkMorphRules.GetSpec(LinkMorphId)`, `LinkMorphRules.GetAllSpecs()`, `LinkMorphRules.PickDefaultForSeed(int seed)`.
  - `SynergyEvolutionId` (`None, PrismTempest, CryoPrison, ChainFuse, SteamSupernova, HyperRicochet, VortexBlade`), `SynergyEvolutionSpec`, `SynergyEvolutionRules.GetSpec(SynergyEvolutionId)`, `SynergyEvolutionRules.EvaluateUnlockedMask(LinkMorphId primary, LinkMorphId secondary, IReadOnlyList<MidRunReward> rewards)`.
  - `EndlessLoopRules.GetEnemyHealthMultiplier(int loop)`, `GetEnemySpeedMultiplier(int loop)`, `GetWaveKillTargetBonus(int loop)`, `GetLoopXpAndScoreMultiplier(int loop)`, `GetMorphOverdriveMultiplier(int overdriveStacks)`.
  - `StormPactId` (`ShortCircuit, RelentlessEvents, TwinWardens, FragileGlass, HyperStorm, AridPane`), `StormPactSpec`, `StormPactModifiers`, `StormPactRules.GetAllSpecs()`, `GetSpec(StormPactId)`, `GetMaskBit(StormPactId)`, `HasPact(int mask, StormPactId)`, `ComputeTotalPressure(int mask)`, `EvaluateModifiers(int mask)`.
  - `MetaProgressionProfile.SelectedStormPactsMask`, `HighestLoopReached`, `HighestPressureCleared`.
  - `MetaProgressionStore.ToggleStormPact(StormPactId)`, `SetStormPactsMask(int)`, `RecordLoopCompleted(int loopIndex, int pressure)`.

- [ ] **Step 1:** Create `LinkMorphRules.cs` and `SynergyEvolutionRules.cs` with exact Turkish copy, accent colors, and all 6 `(LinkMorphId, MidRunReward)` evolution pairs from Spec §4.1–§4.2.
- [ ] **Step 2:** Create `EndlessLoopRules.cs` and `StormPactRules.cs` with exact scaling curves, 6 pact specs totaling `10` Pressure, XP (`1 + pressure * 0.12f`) and Score (`1 + pressure * 0.15f`) formulas from Spec §4.3–§4.4.
- [ ] **Step 3:** Extend `MetaProgressionProfile` (`SelectedStormPactsMask`, `HighestLoopReached`, `HighestPressureCleared`, clamped in `EnsureValid()`) and add `ToggleStormPact`, `SetStormPactsMask`, and `RecordLoopCompleted` (idempotent max-update + save) in `MetaProgressionStore.cs`.

---

### Task 2: ElevenLabs Morph/Loop SFX, Audio Bank & Combat/Physics Support Hooks

**Files:**
- Create: `Assets/Glassfall/Audio/Morphs/` (`morph_tri_cage_hum.mp3`, `morph_volatile_ignite.mp3`, `morph_slingshot_launch.mp3`, `morph_orbit_spin.mp3`, `synergy_evolution_unlock.mp3`, `endless_loop_shatter.mp3`)
- Modify: `Assets/Glassfall/Presentation/GlassfallAudioBank.cs`
- Modify: `Assets/Glassfall/Editor/GlassfallAudioBankBuilder.cs`
- Modify: `Assets/Glassfall/Presentation/GlassfallAudioDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Droplet/DropletSplitSystem.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/SnapMergeBurstSystem.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/SplitLinkCombat.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/ArcHunter.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/SparkMite.cs`, `HeatDryer.cs`, `FrostShell.cs`, `PrismSniper.cs`, `SplitLeech.cs`, `EncounterSupportDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Surface/DynamicGlassEventDirector.cs`

**Interfaces:**
- Consumes: `StormPactModifiers`, `EndlessLoopRules` (from Task 1)
- Produces:
  - `GlassfallAudioDirector.PlayMorphTriCageHum()`, `PlayMorphVolatileIgnite()`, `PlayMorphSlingshotLaunch()`, `PlayMorphOrbitSpin()`, `PlaySynergyEvolutionUnlock()`, `PlayEndlessLoopShatter()`.
  - `DropletSplitSystem.LastPeakSplitSeparation`, `OrbitMirrorModeEnabled`, `SetMirrorOrbitExternalVelocity(Vector2)`, `SetPactSeparationMultiplier(float)`, `ClampWorldPointToArena(Vector2)`.
  - `SnapMergeBurstSystem.SuppressKnockbackPush { get; set; }`.
  - `SplitLinkCombat.SetPactDamageMultiplier(float)`, `SetMorphTickRateMultiplier(float)`, `CopyActiveTargets(List<ISplitLinkTarget>)`.
  - `ArcHunter.SecondaryMiniBossMutation`, `ConfigureMiniBossSecondaryMutation(MiniBossMutation)`, `ApplyLoopHealthMultiplier(float)`, `TryGetActiveBossArenaSeal(out Vector2 center, out float radius)`.
  - `EncounterSupportDirector.SetLoopAndPactScaling(float hpMult, float speedMult, int extraKills, float spawnIntervalMult)`.
  - `DynamicGlassEventDirector.SetRelentlessEventsEnabled(bool)`.

- [ ] **Step 1:** Generate all 6 ElevenLabs SFX into `Assets/Glassfall/Audio/Morphs/` and wire them into `GlassfallAudioBank`, `GlassfallAudioBankBuilder`, and `GlassfallAudioDirector`.
- [ ] **Step 2:** Add `LastPeakSplitSeparation`, `OrbitMirrorModeEnabled` (suppressing opposite-input mirror velocity when active so `LinkMorphController` steers mirror orbit cleanly via `Rigidbody2D`), `SetPactSeparationMultiplier(float)`, and `SnapMergeBurstSystem.SuppressKnockbackPush`.
- [ ] **Step 3:** Add `SetPactDamageMultiplier`, `SetMorphTickRateMultiplier`, and `CopyActiveTargets(List<ISplitLinkTarget>)` to `SplitLinkCombat.cs`.
- [ ] **Step 4:** Add `ConfigureMiniBossSecondaryMutation(MiniBossMutation)` (supporting dual mutations: e.g. `Armored` + `TwinDash` or `ThermalWake` simultaneously!), `ApplyLoopHealthMultiplier(float)`, and `TryGetActiveBossArenaSeal(out Vector2, out float)` to `ArcHunter.cs`.
- [ ] **Step 5:** Add `ApplyHealthScale(float)` to all 5 wave enemy scripts (`SparkMite`, `HeatDryer`, `FrostShell`, `PrismSniper`, `SplitLeech`), wire `SetLoopAndPactScaling` in `EncounterSupportDirector.cs`, and add `SetRelentlessEventsEnabled(bool)` to `DynamicGlassEventDirector.cs` (allowing Encounter 1 trigger + 2nd event at `WaveProgress01 >= 0.72f`).

---

### Task 3: `LinkMorphController` — All 4 Unusual Link Morphs & 6 Synergy Evolutions

**Files:**
- Create: `Assets/Glassfall/Gameplay/Builds/LinkMorphController.cs`

**Interfaces:**
- Consumes: `LinkMorphRules`, `SynergyEvolutionRules`, `DropletSplitSystem`, `SplitLinkSystem`, `SplitLinkCombat`, `SnapMergeBurstSystem`, `WetnessField`, `ContaminationSystem`, `MidRunRewardController`, `ArcHunter`, `Collider2D`
- Produces:
  - `LinkMorphController`: `PrimaryMorph`, `SecondaryMorph`, `MorphOverdriveStacks`, `MorphPowerMultiplier`, `UnlockedEvolutionsMask`, `HasMorph(LinkMorphId)`, `HasEvolution(SynergyEvolutionId)`, `IsTriAnchorActive`, `TriAnchorPosition`, `IsSlingshotActive`, `SelectPrimaryMorph(LinkMorphId)`, `SelectSecondaryMorph(LinkMorphId)`, `AddLoopOverdriveStack()`, `ResetForNewRun()`, `RefreshSynergyEvolutions()`, `StepForTest(float dt)`, `TriggerSlingshotForTest(Vector2 dir)` (test hook).

- [ ] **Step 1:** Implement `LinkMorphController.cs` lifecycle, dual-morph tracking, Loop 3+ Overdrive multiplier (`+25%` damage/burst per stack), pause guard, EditMode-safe `DestroyImmediate` material cleanup, and `OnGUI` (`EventType.Repaint`) Synergy Evolution unlock toast banner (`"★ EVRİM AÇILDI · {NAME}"`).
- [ ] **Step 2:** Implement **`TriPrismAnchor` (`ÜÇGEN KAFES`)**: drop stationary anchor on `SplitPerformed`, clear on `ReMergePerformed` / encounter end, render triangle edges, run `0.20s` barycentric point-in-triangle shock ticks + centroid pull, Heavy Burst closing snap on re-merge when enemies are inside, plus `PrismTempest` (`ArcSpill` 4.2m chain lightning) and `CryoPrison` (`SlowEvaporation` wet centroid + 40% slow).
- [ ] **Step 3:** Implement **`VolatileTrail` (`SİMYA İZİ`)**: sample 5 points along active split-link on `WetnessField`, ignite chain-reaction across up to 4 wet nodes (`7` with `ChainFuse` + `0.28f` threshold + `+30%` radius), evaporate ignited wet cells and fire Heavy Bursts (`+35%` damage + `-2.5%` cleanse mist with `SteamSupernova`, `2.5s` cleanse cooldown), render glowing chain-lightning arcs.
- [ ] **Step 4:** Implement **`SlingshotTether` (`SAPAN GERİLİMİ`)**: toggle `SnapMergeBurstSystem.SuppressKnockbackPush`, trigger on `ReMergePerformed` when `LastPeakSplitSeparation >= 2.2f && result.ClosingSpeed >= 1.25f`, launch Primary at `13.5 m/s` (`0.42s` dash + `0.32s` dodge safe frames), per-launch `HashSet<ISplitLinkTarget>` Heavy Burst pinball impacts (`3.8` dmg, `2.8` push), wall & Boss Arena Seal inward ricochet (`1` bounce, `2` bounces + `+40%` damage/push with `HyperRicochet`).
- [ ] **Step 5:** Implement **`EchoOrbit` (`YANKI AYNA`)**: enable `DropletSplitSystem.OrbitMirrorModeEnabled`, dynamically interpolate orbit radius (`3.6m` stationary ↔ `1.85m` moving) and angular speed (`2.6 ↔ 5.6 rad/s`, `+35%` with `VortexBlade`), steer mirror smoothly clamped inside `playableBounds` and Boss Arena Seal, apply `+20%` morph tick rate during fast orbit, pull nearby enemies inward `1.1 m/s` with `VortexBlade`, and render crisp orbit ring visual.

---

### Task 4: Endless Storm Loop & Storm Pacts Runtime Integration

**Files:**
- Modify: `Assets/Glassfall/Gameplay/Run/MicroRunProgress.cs`
- Modify: `Assets/Glassfall/Gameplay/Rewards/MidRunRewardController.cs`
- Modify: `Assets/Glassfall/Gameplay/Run/MicroRunController.cs`
- Modify: `Assets/Glassfall/Presentation/RunSummaryOverlay.cs`

**Interfaces:**
- Consumes: `EndlessLoopRules`, `StormPactRules`, `LinkMorphController`, `MetaProgressionStore.RecordLoopCompleted`
- Produces:
  - `MicroRunProgress.LoopIndex`, `MicroRunProgress.BeginNextEndlessLoop()`.
  - `MidRunRewardController.SetActiveLoopIndex(int)`, `MidRunRewardController.HasExhaustedAllRewards`.
  - `MicroRunController.CurrentLoopIndex`, `ActiveStormPactsMask`, `ActiveStormPressure`, `TotalClearedEncountersAcrossLoops`, `LinkMorphController`, `PendingLoopMorphSelection`, `TryEnterNextEndlessLoop()`.

- [ ] **Step 1:** Update `MicroRunProgress.cs` with `LoopIndex` (default `1`) and `BeginNextEndlessLoop()` (valid only when `Phase == MicroRunPhase.Complete`).
- [ ] **Step 2:** Update `MidRunRewardController.cs` to use loop-scoped completed-step keys (`LoopIndex * 100 + rewardStep`), expose `HasExhaustedAllRewards`, and notify `LinkMorphController.RefreshSynergyEvolutions()` whenever a reward is chosen.
- [ ] **Step 3:** Update `MicroRunController.cs`:
  - Mount/configure `LinkMorphController` inside `EnsurePhase2CombatSystems()`.
  - Apply active `StormPactsMask` at run start (`ShortCircuit`, `RelentlessEvents`, `TwinWardens`, `FragileGlass`, `HyperStorm`, `AridPane`), and reset cleanly on run restart.
  - Record `MetaProgressionStore.RecordLoopCompleted(_progress.LoopIndex, _activeStormPressure)` immediately upon entering `MicroRunPhase.Complete`.
  - Disable `CanRetryBossFromCheckpoint` when `CurrentLoopIndex >= 2 || ActiveStormPressure > 0`.
  - Track `_totalClearedEncountersAcrossLoops` and keep `ElapsedSeconds` continuous across loops.
  - Implement `TryEnterNextEndlessLoop()` preserving build/rewards/relics/morphs, clamping mass `>= 10f`, cleansing `35%` contamination, re-seeding encounters, resetting World 0 theme, applying Loop HP/speed/dual-mutation scaling, and opening `LinkMorphChoiceOverlay` on Loop 2+.
  - Auto-skip `RewardChoice` into `Recovery` with `+2` mass & `+20%` Avalanche when `MidRunRewardController.HasExhaustedAllRewards` is true.
  - Apply Loop & Storm Pact XP multipliers multiplicatively at combat/victory XP award call sites (keeping `MetaProgressionStore.AwardXp` signature & behavior untouched).
- [ ] **Step 4:** Update `RunSummaryOverlay.cs`: show cumulative encounters across loops, Loop & Pressure badges, apply Loop & Storm Pact score multipliers, and display `"⚡ CAMI PARÇALA · DÖNGÜ {N+1}"` on Victory!

---

### Task 5: Link Morph, Loop Overdrive, Storm Pact & HUD UI Overlays

**Files:**
- Create: `Assets/Glassfall/Presentation/LinkMorphChoiceOverlay.cs`
- Create: `Assets/Glassfall/Presentation/StormPactOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/MicroBuildChoiceOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/MainMenuCanvasController.cs`
- Modify: `Assets/Glassfall/Presentation/MicroRunOverlay.cs`
- Modify: `Assets/Glassfall/Presentation/ArcHunterVisual.cs`

**Interfaces:**
- Consumes: `LinkMorphController`, `LinkMorphRules`, `StormPactRules`, `MetaProgressionStore`, `MicroRunController`
- Produces:
  - `LinkMorphChoiceOverlay.IsOpen`, `LinkMorphChoiceOverlay.OpenForLoopTransition(LinkMorphController, int loopIndex)`.
  - `StormPactOverlay.IsOpen`, `StormPactOverlay.Open()`.

- [ ] **Step 1:** Update `MicroBuildChoiceOverlay.cs` to render a crisp 4-pill `BAĞ FORMU` selector row cleanly above the 3 Resonance cards (pre-selecting a seeded default or user click; choosing any Resonance card commits both!). Guard `MicroBuildChoiceController.Update()` against `StormPactOverlay.IsOpen` and `LinkMorphChoiceOverlay.IsOpen`.
- [ ] **Step 2:** Create `LinkMorphChoiceOverlay.cs` (Option B Prism modal, `TimeScaleLayer.ModalReward`): on Loop 2 presents the remaining 3 Link Morphs as a stackable Secondary Morph; on Loop 3+ presents `⚡ EVRİM AŞIRI YÜKÜ (+%25 BAĞ FORMU GÜCÜ)` vs swapping Secondary Morph.
- [ ] **Step 3:** Create `StormPactOverlay.cs` (Option B Prism modal matching `LiquidFormOverlay` / `MetaSkillTreeOverlay`): 6 toggleable Pact cards, live `BASINÇ X / 10`, live `XP` & `SKOR` multiplier preview, `EN YÜKSEK DÖNGÜ` & `EN YÜKSEK BASINÇ` record pill, and `"TÜMÜNÜ TEMİZLE"` button.
- [ ] **Step 4:** Update `MainMenuCanvasController.cs` to add the 3rd Prism pill (`⚡ SÖZLEŞMELER · BASINÇ X`) aligned cleanly alongside `YETENEK AĞACI` and `SIVI`, hiding menu buttons while `StormPactOverlay.IsOpen`.
- [ ] **Step 5:** Update `MicroRunOverlay.cs` (compact `DÖNGÜ N · BASINÇ P` badge inside top-left run pill) and `ArcHunterVisual.cs` (render dual mutation label `ZIRHLI + İKİZ HÜCUM` when `SecondaryMiniBossMutation != None`).

---

### Task 6: Comprehensive EditMode Tests, Audio Bank Sync & Direct3D 12 Verification

**Files:**
- Create: `Assets/Glassfall/Tests/Editor/LinkMorphAndSynergyTests.cs`
- Create: `Assets/Glassfall/Tests/Editor/EndlessLoopAndStormPactTests.cs`

- [ ] **Step 1:** Write `LinkMorphAndSynergyTests.cs` (reflection-based matching `Glassfall.EditorTests.asmdef`):
  - `LinkMorphRules_All4MorphsHaveTurkishCopyAndDeterministicDefault`
  - `TriPrismAnchor_DropsAnchorOnSplit_DamagesInsideTriangle_AndClosingSnapCracksFrostArmor`
  - `VolatileTrail_IgnitesWetPathIntoHeavyBursts_AndChainFuseExpandsChain`
  - `SlingshotTether_RequiresPeakSeparationAndClosingSpeed_SuppressesSnapPush_AndPinballHitsOncePerEnemy`
  - `EchoOrbit_ExpandsWhenStationary_TightensWhenMoving_AndClampsToBoundsAndSeal`
  - `SynergyEvolutions_UnlockIdempotentlyWhenPairOwned_AndSupportDualMorphStacking`
- [ ] **Step 2:** Write `EndlessLoopAndStormPactTests.cs` (reflection-based):
  - `EndlessLoopProgress_TransitionsCompleteToLoop2_AndPreservesBuildRewardsAndMorphs`
  - `EndlessLoop_RewardPoolUsesLoopScopedKeys_AndAutoSkipsAfterAll13CardsExhausted`
  - `EndlessLoop_CheckpointRetryDisabledOnLoop2OrActiveStormPacts`
  - `StormPactRules_All6PactsTotalPressure10_MultipliersAndBackwardCompatibleJsonDeserialize`
  - `MetaProgressionStore_RecordLoopCompleted_SavesHighestLoopAndPressureIdempotently`
  - `ArcHunter_DualMiniBossMutations_ApplyArmoredAndThermalWakeSimultaneously`
  - `DynamicGlassEventDirector_RelentlessEventsPact_AllowsEncounter1AndSecondTrigger`
- [ ] **Step 3:** Run Unity `6000.6.1f1` `-batchmode` Audio Bank Sync (`Glassfall.Editor.GlassfallAudioBankBuilder.SyncAudioBankFromMenu`) and verify all 6 new ElevenLabs clips bind into `GlassfallAudioBank.asset`.
- [ ] **Step 4:** Run full Unity `6000.6.1f1` Direct3D 12 EditMode test suite (no `-nographics`). Confirm **100% pass rate (253 existing + all new tests, 0 failures, 0 C#/shader/EditMode Destroy warnings)**.
- [ ] **Step 5:** Dispatch one fresh whole-branch code reviewer subagent checking against the spec, plan, and Review Focus; fix any Critical/Important findings and re-run full DX12 EditMode suite.
