# Combat Variety, Mini-Boss Mutations & Dynamic Glass Events Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Expand Glassfall's non-boss combat with 3 counter-play enemy archetypes (`FrostShell`, `PrismSniper`, `SplitLeech`), 3 `ArcHunter` Mini-Boss mutations (`Armored`, `TwinDash`, `ThermalWake`), and 4 dynamic mid-wave glass events (`GoldenDownpour`, `PressureFracture`, `GridSurge`, `CryoGale`), backed by bespoke 32-bit pixel-art sprites, ElevenLabs SFX, and full EditMode regression tests.

**Architecture:** Extend existing pure-C# rules (`WaveEncounterRules`, new `DynamicGlassEventRules`) alongside scoped combat hooks on `SplitLinkCombat` (`IsHeavyBurstActive`, link disruption, event damage surge) and `DropletController` (frost slow, wind tailwind boost). All 3 new enemies implement `ISplitLinkTarget`, reuse `PixelEnemySpriteVisual`'s shared unlit material for 2D SRP batching, and are managed by `EncounterSupportDirector`; `DynamicGlassEventDirector` mounts under `GlassEnvironmentDirector` so wave events flow cleanly into `AvalancheRushSystem`, `CombatVfxDirector`, and `GlassfallAudioDirector`.

**Tech Stack:** Unity `6000.6.1f1`, C#, URP 2D, NUnit EditMode Tests, `image-generator` subagent (32-bit RGBA PNG), ElevenLabs MCP (`text_to_sound_effects`).

**Spec:** `docs/superpowers/specs/2026-12-07-combat-variety-and-glass-events-design.md`

## Global Constraints
- Unity `6000.6.1f1`, URP 2D, New Input System, Direct3D 12 verification (`-batchmode` without `-nographics`) required at completion.
- All player-facing UI copy must be concise Turkish using **Option B (`GlassUiTheme`)** styling with zero guide/tutorial clutter.
- All 10 new SFX must be generated via **ElevenLabs MCP** and synced into `Assets/Glassfall/Resources/GlassfallAudioBank.asset`.
- All 3 new enemy sprites must be 32-bit RGBA PNGs under `Assets/Glassfall/Resources/Enemies/` rendered via shared `PixelEnemySpriteVisual` material.
- Every new MonoBehaviour must guard `Update()` against `PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f`, and every static cache must include `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
- Preserve 100% compatibility with all 238 existing EditMode tests (keep 7-arg `WaveEncounterProfile`, 3-arg `ArcHunter.ConfigureMiniBossTier`, and `Action<bool> EncounterSupportDirector.SupportEnemyDefeated`).
- World Boss encounters (E3, E6, E9) and Encounter 1 (onboarding) must remain free of Dynamic Glass Events; Mini-Boss trickle reinforcements remain `SparkMite`-only.

## Review Focus
1. **Ambient burst vs heavy burst collision:** `RaindropEventDirector` (`0.85f`) and `WindowWiperWave` (`0.57f`) call `ApplyBurstInRadius`/`ApplyLineBeamBurst`; they must NOT shatter `FrostShell`/`Armored` Mini-Boss armor or grant `SplitLeech` `TEMİZ İMHA!`, whereas `AvalancheRushSystem` (`1.15f` with falloff) MUST shatter armor and cleanly vaporize `SplitLeech` even at outer burst radius. *(Pinned in Tasks 1 & 3)*
2. **`SplitLeech` cap & wave-kill accounting:** Killing a `SplitLeech` parent via continuous link while at `MaxConcurrentAlive` must clamp child spawns so `ActiveAliveCount` never exceeds `MaxConcurrentAlive`, children must grant `0` XP and never increment `WaveKills`, and children must never split again. *(Pinned in Task 3)*
3. **`GridSurge` vs `BranchRoomType.PrismSurge` multiplier clobbering:** Ending `GridSurge` (`1.40x`) must NOT overwrite an active `PrismSurge` room buff (`1.15x`) back to `1.0f` on `SplitLinkCombat`. *(Pinned in Tasks 1 & 5)*
4. **`PrismSniper` off-screen & pause safety:** `PrismSniper` must never fire while outside playable bounds or while paused, and must respect `ContaminationSystem.IsInDodgeSafeFrames` / `IsShielded` on both beam hit and link disruption. *(Pinned in Task 3)*
5. **Event teardown on World Boss / Reward / Defeat transition:** Starting a World Boss or entering `RewardChoice`/`Failed` while a Dynamic Glass Event is active must immediately clear all fracture lines, golden droplets, `GridSurge` damage/speed multipliers, and `CryoGale` wind drift/tailwind hooks. *(Pinned in Task 5)*

---

## File Structure

- **Create:**
  - `Assets/Glassfall/Gameplay/Combat/FrostShell.cs` — armored enemy with `-60%` link resistance, heavy-burst shatter + wet puddle + stagger, and `-22%` chilly slow aura.
  - `Assets/Glassfall/Gameplay/Combat/PrismSniper.cs` — standoff ranged enemy with `1.25s` aim→lock laser telegraph, knockback beam, and `0.65s` split-link disruption.
  - `Assets/Glassfall/Gameplay/Combat/SplitLeech.cs` — fast mass-stealing chaser that splits into up to 2 non-splitting children on link-kill or vaporizes cleanly (`TEMİZ İMHA!`) on heavy burst.
  - `Assets/Glassfall/Gameplay/Surface/DynamicGlassEventRules.cs` — pure C# enum, specs, deterministic non-repeating picker, and E1/Boss eligibility rules.
  - `Assets/Glassfall/Gameplay/Surface/DynamicGlassEventDirector.cs` — runtime controller for `GoldenDownpour`, `PressureFracture`, `GridSurge`, `CryoGale` + Option B Prism announcement HUD.
  - `Assets/Glassfall/Resources/Enemies/Enemy_FrostShell.png`, `Enemy_PrismSniper.png`, `Enemy_SplitLeech.png` — 32-bit pixel-art enemy sprites.
  - `Assets/Glassfall/Audio/Enemies/` (6 new `.mp3` clips) & `Assets/Glassfall/Audio/Events/` (4 new `.mp3` clips).
  - `Assets/Glassfall/Tests/Editor/CombatVarietyEnemyTests.cs` — unit tests for rules, 3 enemies, and Mini-Boss mutations.
  - `Assets/Glassfall/Tests/Editor/DynamicGlassEventTests.cs` — unit tests for event rules, multipliers, fracture detonation, downpour, and wind drift.
- **Modify:**
  - `Assets/Glassfall/Gameplay/Combat/SplitLinkCombat.cs` — `IsHeavyBurstActive` scoped context, `isHeavyBurst` parameter on burst methods, separate `_eventDamageMultiplier`, and `TriggerLinkDisruption(float seconds)`.
  - `Assets/Glassfall/Gameplay/Droplet/DropletController.cs` — temporary external slow (`ApplyExternalSlow`) and wind tailwind (`SetExternalWindBoost`) multipliers.
  - `Assets/Glassfall/Gameplay/Surface/RaindropEventDirector.cs` & `WindowWiperWave.cs` — pass `isHeavyBurst: false` for ambient ticks.
  - `Assets/Glassfall/Gameplay/Combat/WaveEncounterRules.cs` — `MiniBossMutation` enum, extended `WaveEncounterProfile`, `PickWaveEnemyArchetype`, and `PickMiniBossMutation`.
  - `Assets/Glassfall/Gameplay/Combat/EncounterSupportDirector.cs` — 5-archetype spawning, `SplitLeech` child cap/non-wave-kill tracking, speed/wind event multipliers, richer defeat callback.
  - `Assets/Glassfall/Gameplay/Combat/ArcHunter.cs` — `MiniBossMutation` (`Armored`, `TwinDash`, `ThermalWake`) + 4-arg `ConfigureMiniBossTier` overload + wind drift hook.
  - `Assets/Glassfall/Gameplay/Run/MicroRunController.cs` — Mini-Boss mutation wiring & new enemy XP awards.
  - `Assets/Glassfall/Gameplay/Surface/GlassEnvironmentDirector.cs` — install, configure, and reset `DynamicGlassEventDirector`.
  - `Assets/Glassfall/Presentation/PixelEnemySpriteVisual.cs` — add `FrostShell`, `PrismSniper`, `SplitLeech` archetypes & sprite paths.
  - `Assets/Glassfall/Presentation/GlassfallAudioBank.cs`, `Assets/Glassfall/Editor/GlassfallAudioBankBuilder.cs`, `Assets/Glassfall/Presentation/GlassfallAudioDirector.cs` — wire 10 new ElevenLabs SFX clips & playback APIs.
  - `Assets/Glassfall/Presentation/ArcHunterVisual.cs` & `Assets/Glassfall/Presentation/MicroRunOverlay.cs` — display Mini-Boss mutation tag/aura and arrival alert.

---

### Task 1: Core Combat Hooks & Wave/Mutation Rules

**Files:**
- Modify: `Assets/Glassfall/Gameplay/Combat/SplitLinkCombat.cs`
- Modify: `Assets/Glassfall/Gameplay/Droplet/DropletController.cs`
- Modify: `Assets/Glassfall/Gameplay/Surface/RaindropEventDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Surface/WindowWiperWave.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/WaveEncounterRules.cs`
- Test: `Assets/Glassfall/Tests/Editor/CombatVarietyEnemyTests.cs`

**Interfaces:**
- Produces on `SplitLinkCombat`:
  - `public static bool IsHeavyBurstActive { get; private set; }` (with `SubsystemRegistration` reset)
  - `public int ApplyBurstInRadius(Vector2 center, float radius, float baseDamage, float pushDistance = 0.85f, bool isHeavyBurst = true)`
  - `public int ApplyLineBeamBurst(Vector2 start, Vector2 end, float halfWidth, float baseDamage, float pushDistance = 0.85f, bool isHeavyBurst = true)`
  - `public void SetEventDamageMultiplier(float multiplier)` (stacks multiplicatively with `_encounterTemporaryDamageMultiplier`, never clobbers `PrismSurge`)
  - `public void TriggerLinkDisruption(float durationSeconds)` & `public bool IsLinkDisrupted { get; }`
- Produces on `DropletController`:
  - `public void ApplyExternalSlow(float multiplier, float durationSeconds)` & `public float ExternalSlowMultiplier { get; }`
  - `public void SetExternalWindBoost(float multiplier)` & `public float ExternalWindBoostMultiplier { get; }`
- Produces on `WaveEncounterRules`:
  - `public enum MiniBossMutation { None = 0, Armored = 1, TwinDash = 2, ThermalWake = 3 }`
  - `public static PixelEnemyArchetype PickWaveEnemyArchetype(WaveEncounterProfile profile, int killsSoFar, float roll01)`
  - `public static MiniBossMutation PickMiniBossMutation(int runSeed, int encounterIndex, MiniBossMutation previousMutation)`

- [ ] **Step 1: Write failing tests for wave archetype rolls, Mini-Boss mutation rules, non-clobbering event damage multiplier, and link disruption**
  - Create `Assets/Glassfall/Tests/Editor/CombatVarietyEnemyTests.cs` asserting:
    - `WaveEncounterRules.GetProfileForEncounter(1)` produces only `SparkMite` for `killsSoFar < 6` and zero `FrostShell`/`PrismSniper`/`SplitLeech`.
    - `GetProfileForEncounter(2)` can roll `FrostShell` & `SplitLeech` (`0%` `PrismSniper`); `GetProfileForEncounter(4)` & `7` roll all 5 archetypes.
    - `PickMiniBossMutation(seed, 1, None) == None`; for `encounterIndex >= 2`, returns non-`None` and never repeats `previousMutation`.
    - `SplitLinkCombat`: `SetEncounterTemporaryDamageMultiplier(1.15f)` + `SetEventDamageMultiplier(1.40f)` → combined `1.61f`; clearing `SetEventDamageMultiplier(1f)` preserves `1.15f`.
    - `SplitLinkCombat`: `TriggerLinkDisruption(0.65f)` sets `IsLinkDisrupted == true` and suppresses link DPS until elapsed.
- [ ] **Step 2: Implement hooks in `SplitLinkCombat.cs`, `DropletController.cs`, `RaindropEventDirector.cs`, `WindowWiperWave.cs`, and `WaveEncounterRules.cs`**
  - In `SplitLinkCombat`: wrap burst loop in `try { IsHeavyBurstActive = isHeavyBurst; ... } finally { IsHeavyBurstActive = false; }`, multiply link & burst damage by `_eventDamageMultiplier`, decay `_linkDisruptionRemaining` in `Update()` (skipped while paused), and skip link damage when `_linkDisruptionRemaining > 0f`.
  - In `RaindropEventDirector.cs` and `WindowWiperWave.cs`: pass `isHeavyBurst: false` on their ambient burst calls.
  - In `DropletController.cs`: decay `_externalSlowRemaining` in `FixedUpdate()`, include `ExternalSlowMultiplier * ExternalWindBoostMultiplier` in `speedMult`.
  - In `WaveEncounterRules.cs`: add `MiniBossMutation`, keep existing 7-arg `WaveEncounterProfile` constructor, add 10-arg constructor with `FrostShellWeight`, `PrismSniperWeight`, `SplitLeechWeight`, and implement `PickWaveEnemyArchetype` + `PickMiniBossMutation`.
- [ ] **Step 3: Verify via Unity EditMode tests**
  - Confirm `CombatVarietyEnemyTests` rules tests compile and pass alongside all 238 existing tests.

---

### Task 2: Pixel-Art Enemy Sprites + ElevenLabs SFX + Visual/Audio Bank Wiring

**Files:**
- Create: `Assets/Glassfall/Resources/Enemies/Enemy_FrostShell.png`, `Enemy_PrismSniper.png`, `Enemy_SplitLeech.png`
- Create: `Assets/Glassfall/Audio/Enemies/` (`frost_shell_deflect.mp3`, `frost_shell_crack.mp3`, `prism_sniper_charge.mp3`, `prism_sniper_fire.mp3`, `split_leech_divide.mp3`, `split_leech_vaporize.mp3`)
- Create: `Assets/Glassfall/Audio/Events/` (`event_golden_downpour.mp3`, `event_pressure_fracture.mp3`, `event_grid_surge.mp3`, `event_cryo_gale.mp3`)
- Modify: `Assets/Glassfall/Presentation/PixelEnemySpriteVisual.cs`
- Modify: `Assets/Glassfall/Presentation/GlassfallAudioBank.cs`
- Modify: `Assets/Glassfall/Editor/GlassfallAudioBankBuilder.cs`
- Modify: `Assets/Glassfall/Presentation/GlassfallAudioDirector.cs`

**Interfaces:**
- Produces on `PixelEnemyArchetype`: `FrostShell = 3`, `PrismSniper = 4`, `SplitLeech = 5`
- Produces on `GlassfallAudioDirector`:
  - `PlayFrostShellDeflect()`, `PlayFrostShellCrack()`
  - `PlayPrismSniperCharge()`, `PlayPrismSniperFire()`
  - `PlaySplitLeechDivide()`, `PlaySplitLeechVaporize()`
  - `PlayDynamicGlassEvent(DynamicGlassEventType eventType)` (or dedicated 4 methods: `PlayEventGoldenDownpour()`, `PlayEventPressureFracture()`, `PlayEventGridSurge()`, `PlayEventCryoGale()`)

- [ ] **Step 1: Generate 3 matching 32-bit pixel-art enemy sprites via `image-generator`**
  - Generate `Enemy_FrostShell.png`, `Enemy_PrismSniper.png`, and `Enemy_SplitLeech.png` matching the crisp top-down 32-bit pixel-art silhouette & lighting of `Enemy_SparkMite.png` and `Enemy_HeatDryer.png`, with clean alpha transparency (post-process flood-fill dark/white backdrop to alpha=0 if needed so no opaque square ever appears in game).
- [ ] **Step 2: Generate all 10 bespoke SFX via ElevenLabs MCP (`text_to_sound_effects`)**
  - Save the 6 enemy SFX to `Assets/Glassfall/Audio/Enemies/` and 4 event SFX to `Assets/Glassfall/Audio/Events/`.
- [ ] **Step 3: Wire `PixelEnemySpriteVisual.cs`, `GlassfallAudioBank.cs`, `GlassfallAudioBankBuilder.cs`, and `GlassfallAudioDirector.cs`**
  - Add animation styles for `FrostShell` (steady crystalline hum + wobble), `PrismSniper` (smooth target-tracking pivot), and `SplitLeech` (rapid slithering squash-stretch) in `PixelEnemySpriteVisual.cs`.
  - Add the 10 `AudioClip` fields to `GlassfallAudioBank.cs`, auto-assign in `GlassfallAudioBankBuilder.SyncAudioBank()`, and expose throttled playback methods in `GlassfallAudioDirector.cs` (using the 12-source idle-preferred pool).

---

### Task 3: Three New Enemy Archetypes & 5-Archetype Wave Spawner

**Files:**
- Create: `Assets/Glassfall/Gameplay/Combat/FrostShell.cs`
- Create: `Assets/Glassfall/Gameplay/Combat/PrismSniper.cs`
- Create: `Assets/Glassfall/Gameplay/Combat/SplitLeech.cs`
- Modify: `Assets/Glassfall/Gameplay/Combat/EncounterSupportDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Run/MicroRunController.cs`
- Test: `Assets/Glassfall/Tests/Editor/CombatVarietyEnemyTests.cs`

**Interfaces:**
- Consumes: Task 1 (`SplitLinkCombat.IsHeavyBurstActive`, `TriggerLinkDisruption`, `DropletController.ApplyExternalSlow`, `WaveEncounterRules.PickWaveEnemyArchetype`) & Task 2 (`PixelEnemyArchetype`, `GlassfallAudioDirector` SFX methods)
- Produces on `EncounterSupportDirector`:
  - `public event Action<PixelEnemyArchetype, int> ArchetypeEnemyDefeated;` (passes exact XP reward; preserves existing `SupportEnemyDefeated`)
  - `public void SetEventSpeedMultiplier(float multiplier)` (used by `GridSurge`)
  - `public void SetEventWindVelocity(Vector2 velocity)` (used by `CryoGale`)
  - `public void RegisterSplitLeechChild(SplitLeech child)` (tracks child under `MaxConcurrentAlive` without incrementing `_waveKills`)

- [ ] **Step 1: Add failing EditMode tests for `FrostShell`, `PrismSniper`, `SplitLeech`, and `EncounterSupportDirector` cap/wave-kill behavior**
  - Test `FrostShell`: link damage reduced by `60%` while armored; ambient burst (`isHeavyBurst = false`) does NOT shatter armor; heavy burst (`isHeavyBurst = true`, even `1.0f` post-falloff) shatters armor, sets `IsStaggered == true`, applies `1.75x` damage vulnerability, and deposits wet puddle into `WetnessField`.
  - Test `PrismSniper`: stays idle while off-screen; after entering bounds, telegraphs `1.25s`, locks angle, fires beam dealing `0.09f` contamination (blocked when `ContaminationSystem.IsInDodgeSafeFrames == true`), and triggers `0.65s` link disruption when crossing active split link midpoint.
  - Test `SplitLeech`: link-kill spawns up to 2 children with `IsSplitChild == true` (clamped by `MaxConcurrentAlive`), children do NOT increment `WaveKills` and grant `0` XP and never split again; heavy burst-kill (`IsHeavyBurstActive == true`) spawns `0` children and triggers clean-vaporize bonus (`+12` XP, `+0.5` mass).
- [ ] **Step 2: Implement `FrostShell.cs`, `PrismSniper.cs`, and `SplitLeech.cs`**
  - Each implements `ISplitLinkTarget`, pause guard (`PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f`), pooled `CombatVfxDirector` death shatter, `StepCombatForTest(float dt)`, and `SetExternalSpeedAndWind(float speedMult, Vector2 windVel)`.
- [ ] **Step 3: Wire into `EncounterSupportDirector.cs` and `MicroRunController.cs`**
  - Update `EncounterSupportDirector.SpawnWaveEnemy()` to pick archetype via `WaveEncounterRules.PickWaveEnemyArchetype`, keep `MiniBossTrickle` strictly `SparkMite`-only, forward `SetEventSpeedMultiplier`/`SetEventWindVelocity` to all active enemies, and subscribe `MicroRunController` to `ArchetypeEnemyDefeated` for accurate Meta XP awards.
- [ ] **Step 4: Run `CombatVarietyEnemyTests`**
  - Verify all new enemy unit tests pass.

---

### Task 4: Mini-Boss Mutation System

**Files:**
- Modify: `Assets/Glassfall/Gameplay/Combat/ArcHunter.cs`
- Modify: `Assets/Glassfall/Gameplay/Run/MicroRunController.cs`
- Modify: `Assets/Glassfall/Presentation/ArcHunterVisual.cs`
- Modify: `Assets/Glassfall/Presentation/MicroRunOverlay.cs`
- Test: `Assets/Glassfall/Tests/Editor/CombatVarietyEnemyTests.cs`

**Interfaces:**
- Consumes: Task 1 (`MiniBossMutation`, `WaveEncounterRules.PickMiniBossMutation`, `SplitLinkCombat.IsHeavyBurstActive`)
- Produces on `ArcHunter`:
  - `public MiniBossMutation ActiveMiniBossMutation { get; }`
  - `public bool IsMiniBossArmorIntact { get; }`
  - `public void ConfigureMiniBossTier(bool enabled, float healthMultiplier, float scaleMultiplier, MiniBossMutation mutation)` (plus preserved 3-arg overload)
  - `public void SetEventModifiers(float speedMultiplier, Vector2 windDrift)` (for `GridSurge` / `CryoGale` Mini-Boss carryover)

- [ ] **Step 1: Add failing EditMode tests for all 3 Mini-Boss mutations**
  - `Armored`: reduces `ApplyLinkDamage` by `55%` until heavy `ApplyBurstDamage` shatters `_miniBossArmorIntact` and enters `Recover` (`1.2s`).
  - `TwinDash`: first `FinishCommittedAttack()` queues second `Telegraph` (`0.38s`) with `65%` dash distance; second `FinishCommittedAttack()` enters normal `Recover`.
  - `ThermalWake`: moving evaporates `WetnessField` beneath the Mini-Boss.
- [ ] **Step 2: Implement mutations in `ArcHunter.cs`, wire in `MicroRunController.cs`, and surface in `ArcHunterVisual.cs` & `MicroRunOverlay.cs`**
  - `MicroRunController` tracks `_lastMiniBossMutation`, calls `WaveEncounterRules.PickMiniBossMutation(_runSeed, CurrentEncounter, _lastMiniBossMutation)`, and passes it to `ArcHunter.ConfigureMiniBossTier`.
  - `ArcHunterVisual` displays mutation tag (`ZIRHLI` / `İKİZ HÜCUM` / `TERMAL İZ`) on the Mini-Boss bar and draws a crisp colored crystal/ember ring when `IsMiniBossArmorIntact` or mutated.
  - `MicroRunOverlay` arrival alert shows `"⚠ MİNİ-BOSS BELİRDİ · {MUTATION}"` when mutated.

---

### Task 5: 4 Dynamic Wave-Mid Glass Events

**Files:**
- Create: `Assets/Glassfall/Gameplay/Surface/DynamicGlassEventRules.cs`
- Create: `Assets/Glassfall/Gameplay/Surface/DynamicGlassEventDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Surface/GlassEnvironmentDirector.cs`
- Modify: `Assets/Glassfall/Gameplay/Run/MicroRunController.cs`
- Test: `Assets/Glassfall/Tests/Editor/DynamicGlassEventTests.cs`

**Interfaces:**
- Consumes: Task 1 (`SplitLinkCombat.SetEventDamageMultiplier`, `DropletController.SetExternalWindBoost`), Task 2 (`GlassfallAudioDirector` event SFX), Task 3 (`EncounterSupportDirector.SetEventSpeedMultiplier`, `SetEventWindVelocity`), Task 4 (`ArcHunter.SetEventModifiers`)
- Produces:
  - `public enum DynamicGlassEventType { None = 0, GoldenDownpour = 1, PressureFracture = 2, GridSurge = 3, CryoGale = 4 }`
  - `DynamicGlassEventRules.IsEncounterEligible(int encounterIndex, bool isWorldBoss)` (false for E1 and World Bosses)
  - `DynamicGlassEventRules.PickEventForEncounter(int runSeed, int encounterIndex, DynamicGlassEventType previousEvent)`
  - `DynamicGlassEventDirector.ActiveEvent`, `TriggerEventForTest(DynamicGlassEventType)`, `StepForTest(float dt)`, `ClearActiveEvent()`

- [ ] **Step 1: Write failing EditMode tests in `Assets/Glassfall/Tests/Editor/DynamicGlassEventTests.cs`**
  - Verify `IsEncounterEligible(1, false) == false`, `IsEncounterEligible(3, true) == false`, `IsEncounterEligible(2, false) == true`, and `PickEventForEncounter` never repeats `previousEvent`.
  - Verify `GridSurge` sets `SplitLinkCombat` event multiplier to `1.40f` and enemy speed to `1.25f`, and restores both cleanly on expiration or `ClearActiveEvent()` without clobbering `PrismSurge` (`1.15f`).
  - Verify `PressureFracture` detonates with heavy burst (`4.2f`, `radius = 2.6m`) when an enemy enters `0.95m`, shattering `FrostShell` armor and consuming the fracture once.
  - Verify `GoldenDownpour` droplet pickup grants `+1.8` mass, `+%18` Avalanche charge, and `+15` Meta XP (using `MetaProgressionStore.SetInMemoryProfileForTests`).
  - Verify `CryoGale` pushes enemies laterally (`1.65 m/s`), applies `50%` drift to Mini-Bosses, boosts player tailwind by `1.18f`, and clears cleanly on end.
- [ ] **Step 2: Implement `DynamicGlassEventRules.cs` and `DynamicGlassEventDirector.cs`**
  - Pause-safe `Update()`, clean `OnGUI()` Option B Prism event banner (gated on `EventType.Repaint`, positioned below Wave Progress / Room Buff badges so zero overlap occurs at 1280×720 or 1920×1080), pooled/reusable visuals, graceful carryover into `MiniBossClimax`, and immediate cleanup on `RewardChoice` / `Complete` / `Failed` / World Boss activation.
- [ ] **Step 3: Wire `DynamicGlassEventDirector` into `GlassEnvironmentDirector.cs` and `MicroRunController.cs`**
  - Ensure `GlassEnvironmentDirector.InitializeForRun` installs/configures `DynamicGlassEventDirector` with `run`, `split`, `link`, `combat`, `supportDirector`, `arcHunter`, `avalancheRush`, `playableBounds`, and clears on run reset / world handoff / boss start.

---

### Task 6: Audio Bank Sync & Full Direct3D 12 Verification Gate

**Files:**
- Modify: `Assets/Glassfall/Resources/GlassfallAudioBank.asset` (via `GlassfallAudioBankBuilder.SyncAudioBank`)

- [ ] **Step 1: Sync all 10 new ElevenLabs SFX into `GlassfallAudioBank.asset`**
  - Run `GlassfallAudioBankBuilder.SyncAudioBankFromMenu` via Unity batchmode (`-executeMethod`) or verify automatic sync and check zero missing GUIDs in `GlassfallAudioBank.asset`.
- [ ] **Step 2: Run Full Direct3D 12 Unity EditMode Test Suite**
  - Run Unity `6000.6.1f1` `-batchmode` (no `-nographics`) `-runTests -testPlatform EditMode`.
  - Expected: `EXIT_CODE:0`, **all 238 existing + all new EditMode tests PASS (0 failed, 0 skipped)**, and **0 C#/shader compile errors or DX11 warnings**.
- [ ] **Step 3: Review git diff & clean working state**
  - Verify zero stray scratch files, clean `.meta` files for all new assets/scripts, and clean commit history ready for playtest/PR.
