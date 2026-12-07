# Glassfall — Combat Variety, Mini-Boss Mutations & Dynamic Glass Events Design

**Date:** 2026-12-07  
**Scope:** Expansion Pack 1 ("Savaş Çeşitliliği & Dinamik Cam Olayları" — Combined A+B+C Scope)  
**Target Branch:** `feat/combat-variety-and-events` (branched cleanly from `main`)

---

## 1. Intent & Why

Glassfall's core split-link droplet loop, 5 Liquid Forms, Skill Tree, Active Relics, and 3 World Bosses are now solid and verified (238/238 EditMode tests passing). However, non-boss encounters across Worlds 1–3 feel repetitive too quickly because:

1. **Narrow enemy roster:** Waves only spawn 2 support archetypes (`SparkMite` chaser + `HeatDryer` thermal aura) and a single unvaried `ArcHunter` Mini-Boss pattern.
2. **Predictable arena rhythm:** Surface zones and world hazards follow fixed timers without surprise wave-mid shift events that force sudden tactical pivots.

This expansion deepens every combat minute across all 3 worlds by introducing **3 counter-play-driven enemy archetypes**, **3 Mini-Boss mutations**, and **4 dynamic wave-mid glass events** — all integrated cleanly into existing `ISplitLinkTarget`, `WaveEncounterRules`, `EncounterSupportDirector`, `ArcHunter`, `GlassEnvironmentDirector`, `CombatVfxDirector`, and `GlassfallAudioDirector` (with bespoke 32-bit pixel-art sprites and ElevenLabs SFX).

---

## 2. Approaches Considered

| Approach | Summary | Trade-off | Decision |
| :--- | :--- | :--- | :--- |
| **A — Balanced (2 Enemies + 3 Events)** | `FrostShell`, `PrismSniper` + 3 dynamic wave events | Moderate scope, misses enemy-splitting & Mini-Boss twists | Superseded |
| **B — Enemy & Mini-Boss Focus** | 3 enemies + Mini-Boss mutations, no new events | Deep tactical enemy roster, but arena feels static | Superseded |
| **C — Event Chaos Focus** | 5 environmental events + 1 enemy | High spectacle, enemy roster remains narrow | Superseded |
| **Combined A+B+C *(Selected by User)*** | **3 new enemy archetypes + 3 Mini-Boss mutations + 4 dynamic glass events** | Larger scope, delivered cleanly in modular slices with full unit/regression coverage | **Selected** |

---

## 3. Goals, Non-Goals & Anti-Goals

### Goals
- Expand regular wave enemy archetypes from 2 → **5** (`SparkMite`, `HeatDryer`, `FrostShell`, `PrismSniper`, `SplitLeech`), each requiring a distinct response from Glassfall's core mechanics (split-link, Snap-Merge burst, Avalanche Rush, positioning, active relics).
- Give every `ArcHunter` Mini-Boss (Encounters 1, 2, 4, 5, 7, 8) a readable, world-appropriate **Mini-Boss Mutation** (`ZIRHLI`, `İKİZ HÜCUM`, `TERMAL İZ`) displayed on its boss bar & arrival alert.
- Introduce **4 Dynamic Glass Events** (`ALTIN SAĞANAK`, `BASINÇ ÇATLAĞI`, `AŞIRI AKIM`, `BUZUL RÜZGÂRI`) that trigger mid-wave during regular encounters with crisp Turkish Prism UI banners, world-space visuals, and bespoke ElevenLabs SFX.
- Produce **3 new 32-bit pixel-art enemy sprites** (`Enemy_FrostShell.png`, `Enemy_PrismSniper.png`, `Enemy_SplitLeech.png` + cracked/charged variants where helpful) matching existing `Resources/Enemies/` aesthetic, plus **ElevenLabs SFX** synced into `GlassfallAudioBank.asset`.
- Preserve **100% pass rate on all 238 existing EditMode tests** and add dedicated EditMode tests for all new pure rules, enemy counter-play mechanics, Mini-Boss mutations, and dynamic glass events.

### Non-Goals (Explicitly Deferred to Subsequent Packs)
- Post-World-3 Endless Loop / Ascension mode and Boss Rush mode (Expansion Pack 2).
- Lore fragments / narrative world-transition journals (Expansion Pack 3).
- Modifying any of the 3 World Boss 1v1 duel patterns or 8-stage entrances.

### Anti-Goals (Failure Conditions)
- **World Boss pollution:** Neither the 3 new regular enemies (outside existing boss mechanics) nor Dynamic Glass Events may trigger during World Boss encounters (Encounters 3, 6, 9) or during Boss Intros.
- **Unfair instant off-screen sniping:** `PrismSniper` must enter visible playable bounds and draw a clear, readable telegraph beam (`>= 1.15s`) before firing; it must never fire from off-screen or hit during `PauseMenuOverlay.IsPaused` / `Time.timeScale <= 0.001f`.
- **Infinite splitter lag:** `SplitLeech` children (`IsSplitChild == true`) must **never** split again on death and must count toward a strict alive cap so waves cannot snowball FPS or exceed caps.
- **UI clutter / guide text:** Event banners and mutation badges use crisp Option B Prism styling (`GlassUiTheme`) with short game-language Turkish titles only (no tutorial paragraphs).

---

## 4. Constraints

- **Unity Version & Pipeline:** Unity `6000.6.1f1`, URP 2D, New Input System, Direct3D 12 shader verification required.
- **Audio:** All new SFX must be generated via **ElevenLabs MCP** (`text_to_sound_effects`), stored under `Assets/Glassfall/Audio/Enemies/` and `Assets/Glassfall/Audio/Events/`, and wired through `GlassfallAudioBank` + `GlassfallAudioBankBuilder`.
- **Art:** New enemy sprites generated via `image-generator` subagent on transparent/clean backgrounds, normalized to 32-bit RGBA PNG under `Assets/Glassfall/Resources/Enemies/`, using the shared `PixelEnemySpriteVisual` material (preserving 2D SRP batching).
- **Pause & Domain Reload Safety:** Every new MonoBehaviour must guard `Update()` against `PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f`, and every static cache must include `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` with proper cleanup.
- **Performance:** All new VFX/telegraphs must reuse `CombatVfxDirector` pools or bounded `LineRenderer`s; zero per-frame `FindAnyObjectByType` or unpooled `GameObject` spam.

---

## 5. Detailed Design

### Part A — 3 New Enemy Archetypes (`Glassfall.Gameplay.Combat`)

All three implement `ISplitLinkTarget` (integrating seamlessly with `SplitLinkCombat`, `SnapMergeBurstSystem`, `AvalancheRushSystem`, `ActiveRelicController`, and `EncounterSupportDirector`) and expose `event Action<T> Defeated`, `Vector2 Position`, `float InteractionRadius`, `bool IsDefeated`, plus `StepCombatForTest(float dt)` for deterministic EditMode testing.

#### 1. `FrostShell` — Kırağı Kabuğu (Armored Counter-Play)
- **World Availability:** Unlocks from **Encounter 2** (late World 1) onward across Worlds 1–3.
- **Stats & Behavior:**
  - `maxHealth = 4.2f`, `moveSpeed = 1.05f`, `interactionRadius = 0.36f`, `massReward = 1.15f`, `xpReward = 30`.
  - Starts with `HasFrostArmor = true` (visualized by an icy hexagonal crystal ring + pale glacial tint on `PixelEnemySpriteVisual`).
  - **Armor Rule:** While `HasFrostArmor == true`, continuous `ApplyLinkDamage(amount)` is reduced by **60%** (`amount * 0.40f`) and produces crisp ice-deflect clinks/sparks.
  - **Armor Shatter Counter-Play *(Builder Call)*:** Instead of a brittle raw damage threshold (which `AvalancheRush` `1.15f` with falloff could miss while ambient raindrop bursts could accidentally hit), `SplitLinkCombat` marks player/event heavy bursts via a scoped `IsHeavyBurstActive` flag (true for Snap-Merge, Avalanche Rush, Active Relics, Storm Lightning, and Pressure Fracture; false for ambient `RaindropEventDirector` and `WindowWiperWave` ticks). Any `ApplyBurstDamage` while `IsHeavyBurstActive` is true (or direct `amount >= 1.2f` in isolated unit tests) **shatters the frost shell immediately** (`HasFrostArmor = false`):
    - Staggers enemy for `1.8s` (`speed = 0f`),
    - Amplifies all incoming damage to **1.75x** while staggered,
    - Deposits a wet puddle (`radius = 1.6m`, `wetness = 0.85f`) into `WetnessField` so conductive link builds immediately punish it!
    - Plays ElevenLabs `frost_shell_crack` SFX + crystal shard burst VFX.
  - **Threat *(Builder Call)*:** Slowly advances toward the nearest player droplet, projecting a `1.45m` chilly aura that applies a **-22% movement speed slow** via a clean temporary slow hook on `DropletController` (immediately lifted when armor shatters or enemy dies); on contact (after `1.0s` grace), applies `0.07f` contamination + icy pushback and bounces back (`1.15m`).

#### 2. `PrismSniper` — Prizma Nişancısı (Ranged Zone Pressure)
- **World Availability:** Unlocks in **World 2 (Encounter 4+)** and World 3 (Encounters 7–8).
- **Stats & Behavior:**
  - `maxHealth = 2.6f`, `moveSpeed = 1.65f`, `interactionRadius = 0.30f`, `massReward = 0.90f`, `xpReward = 34`.
  - **Positioning AI:** Enters playable bounds first (`_enteredPlayableBounds`), then maintains a preferred standoff band (`4.2m – 6.2m` from the nearest player droplet), strafing gently along the perimeter.
  - **Telegraphed Prism Beam Attack:**
    - Cooldown: `3.4s` between shots.
    - **Aim & Lock (`1.25s` telegraph):** Draws a thin pulsing magenta-amber targeting laser (`LineRenderer`) tracking the target for the first `0.85s`, then **locks angle** for the final `0.40s` (white-hot flicker + ElevenLabs `prism_sniper_charge` SFX) so a skilled player can always dodge cleanly.
    - **Fire (`0.18s` beam flash) *(Builder Call)*:** Fires a `9.5m` ray (`halfWidth = 0.28f`) along the locked angle (ElevenLabs `prism_sniper_fire` SFX). Respects `ContaminationSystem.IsInDodgeSafeFrames` / `IsShielded`; on hit, deals `0.09f` contamination + moderate knockback impulse (`5.5f`). If the beam intersects the midpoint of an active split link while unshielded, it triggers a brief **0.65s link disruption** on `SplitLinkCombat` (suppressing link DPS + crisp spark flash) so players are actively rewarded for flanking snipers or rotating their split angle.

#### 3. `SplitLeech` — Cıva Paraziti (Anti-Lazy-Kill Splitter)
- **World Availability:** Unlocks from **Encounter 2** (low rate) and ramps up in Worlds 2–3.
- **Stats & Behavior:**
  - **Parent (`IsSplitChild == false`) *(Builder Call)*:** `maxHealth = 2.4f`, `moveSpeed = 2.15f`, `interactionRadius = 0.28f`, `massReward = 0.55f`, `xpReward = 26`. Weaves aggressively toward the nearest droplet; on contact applies `0.055f` contamination + steals `0.45f` droplet mass (using per-droplet `SafeMassFloor = 2.6f` matching `HeatDryer` so it remains active while split) and bounces away.
  - **Split-on-Death Rule *(Builder Call)*:**
    - Track `_killedByHeavyBurst` (true when lethal damage came from a heavy `ApplyBurstDamage`, false for continuous link damage or ambient ticks).
    - If `!IsSplitChild && !_killedByHeavyBurst`, on death it spawns up to **2 `SplitLeech` children** (clamped so total alive never exceeds `MaxConcurrentAlive` — i.e., `Mathf.Min(2, MaxConcurrentAlive - ActiveAliveCount)` after parent removal). Children have `IsSplitChild = true`, `maxHealth = 1.0f`, `moveSpeed = 2.55f`, `scale = 0.68x`, `massReward = 0.20f`, `xpReward = 0`, `0.55s` spawn grace, lighter contact (`0.035f` contamination, no mass steal), and **do NOT increment `WaveKills`** (pure penalty adds so lazy kills never accelerate wave clear or yield extra XP).
    - **Skillful Counter-Play:** Killing the parent with a heavy burst (Snap-Merge, Avalanche Rush, Active Relic, Storm Lightning, or Pressure Fracture) **vaporizes it completely with ZERO child spawns** + awards `+12` bonus XP, `+0.5` bonus mass, and a crisp flash popup (`TEMİZ İMHA!`)!
    - Children NEVER split again (`IsSplitChild == true`) and are registered with `EncounterSupportDirector` so they cleanly clear on wave/encounter end.

#### 4. Updated Wave Mix Rules (`WaveEncounterRules.cs`)
Extend `WaveEncounterProfile` (keeping the existing 7-arg constructor overload intact so zero existing EditMode tests break!) with archetype weight fields (`FrostShellWeight`, `PrismSniperWeight`, `SplitLeechWeight`) and pure helper `PickWaveEnemyArchetype(WaveEncounterProfile, int worldIndex, int killsSoFar, float roll01)`:
- **E1 (World 1 opening):** Pure `SparkMite` (first 6 kills), then `SparkMite` + `HeatDryer` (clean onboarding, unchanged!).
- **E2 (World 1 climax):** Introduces `FrostShell` (18%) and `SplitLeech` (14%) alongside `SparkMite` (48%) and `HeatDryer` (20%).
- **E4–E5 (World 2 Neon):** Introduces `PrismSniper` (18–22%), `FrostShell` (20%), `SplitLeech` (18%), `HeatDryer` (20%), `SparkMite` (20–24%).
- **E7–E8 (World 3 Storm):** Full 5-archetype mix (`PrismSniper` 22%, `FrostShell` 22%, `SplitLeech` 20%, `HeatDryer` 20%, `SparkMite` 16%).
- **Mini-Boss Trickle Reinforcements *(Builder Call)*:** During `MiniBossClimax`, `EncounterSupportDirector`'s light trickle (`MaxAlive = 2`, `6.0s` interval) remains **`SparkMite`-only** so mutated Mini-Boss dashes stay 100% readable without off-screen sniper crossfire.

---

### Part B — Mini-Boss Mutation System (`MiniBossMutation`)

When `MicroRunController` triggers `MiniBossClimax` on non-boss encounters (E1, E2, E4, E5, E7, E8), `WaveEncounterRules.PickMiniBossMutation(int runSeed, int encounterIndex, int worldIndex)` deterministically selects 1 mutation (E1 stays `None` for clean onboarding, E2+ always gets a mutation, avoiding back-to-back repeats within the same run):

```csharp
public enum MiniBossMutation
{
    None = 0,
    Armored = 1,     // ZIRHLI — starts with breakable frost shield (reduces link damage 55% until 1 burst breaks it)
    TwinDash = 2,    // İKİZ HÜCUM — chains a 2nd shorter follow-up dash (65% distance, 0.35s windup) after each CommitAttack
    ThermalWake = 3  // TERMAL İZ — evaporates wet trails beneath it and drops 2 brief ember rings during dash/reposition
}
```

- **Implementation in `ArcHunter.cs`:**
  - `ConfigureMiniBossTier(bool enabled, float healthMultiplier, float scaleMultiplier, MiniBossMutation mutation = MiniBossMutation.None)` (default parameter preserves 100% existing call/test compatibility!).
  - **`Armored`:** `_miniBossArmorIntact = true` → reduces `ApplyLinkDamage` by 55%; any heavy `ApplyBurstDamage` (Snap-Merge, Avalanche Rush, Active Relic, Storm Lightning, or Pressure Fracture) shatters it with crystal VFX + ElevenLabs crack SFX + `1.2s` stun (`Recover`).
  - **Reflection & Test Compatibility *(Builder Call)*:** Keep the existing 3-parameter `ConfigureMiniBossTier(bool, float, float)` signature as an overload forwarding to the 4-parameter method, and preserve `EncounterSupportDirector.SupportEnemyDefeated` (`Action<bool>`) alongside a richer archetype defeat event so zero existing reflection tests break.
  - **`TwinDash`:** Tracks `_twinDashChainPending`; in `FinishCommittedAttack()`, if `IsMiniBoss && Mutation == TwinDash && !_twinDashChainPending`, sets `_twinDashChainPending = true` and enters a crisp `0.38s` `Telegraph` toward current player position for a 65%-distance follow-up dash before normal `Recover`!
  - **`ThermalWake`:** While moving/dashing in `Update()`, evaporates `WetnessField` (`radius = 1.0f`, `rate = 0.65f * dt`) and drops a brief scorch ring every `1.1s` (visualized via `CombatVfxDirector` + minor `0.05f` contamination if player steps in while unshielded).
- **HUD & Visuals:**
  - `MicroRunOverlay` arrival alert shows `"⚠ MİNİ-BOSS BELİRDİ · ZIRHLI"` (or `İKİZ HÜCUM` / `TERMAL İZ`).
  - `ArcHunterVisual` Mini-Boss bar displays the mutation tag + color-coded subtle aura ring around the Mini-Boss.

---

### Part C — 4 Dynamic Wave-Mid Glass Events (`DynamicGlassEventDirector`)

Orchestrated by a new `DynamicGlassEventDirector` attached by `GlassEnvironmentDirector` (alongside `RaindropEventDirector`, `WindowWiperWave`, etc.).

#### Trigger Rules (`DynamicGlassEventRules` — Pure C#)
- **Eligible Phase *(Builder Call)*:**
  - **Encounter 1 is exempt** (clean onboarding, matching Parts A & B).
  - On non-boss Encounters `2, 4, 5, 7, 8`, an event **starts** only during `MicroRunPhase.Encounter` when `runController.IsWaveAssaultActive == true` and `!BossEncounterDirector.IsBossFightOrIntroActive`.
  - **Graceful Mini-Boss Carryover:** Once started, an active event is allowed to **finish its remaining 8–12s timer cleanly into the Mini-Boss Climax** (so `PressureFracture` can shatter an `Armored` Mini-Boss shield and `GridSurge`/`CryoGale` never snap off mid-effect; `CryoGale` applies 50% lateral drift to Mini-Bosses so dashes remain fair). All events immediately clear on RewardChoice / Victory / Defeat / World Boss start.
- **Cadence:** Triggers **once per eligible Wave Assault** once `WaveProgress01 >= 0.35f` (or `WaveElapsed >= 10s`), deterministically rolled from `(runSeed, encounterIndex)` via `DynamicGlassEventRules.PickEventForEncounter(...)` so players never see the same event twice in a row.
- **Announcement:** Brief `1.8s` top-center Option B Prism banner (`GlassUiTheme.DrawGlassPill` with gold/accent filigree + icon glyph, stacked cleanly below the Wave Progress bar so it never collides with Room Buff badges) + dedicated ElevenLabs event cue SFX.

#### The 4 Events
1. **`GoldenDownpour` — ALTIN SAĞANAK (`8.0s`):**
   - Spawns 6–8 shimmering golden droplets inside playable bounds over `8.0s` (pulsing gold rings + sparkling core).
   - Touching a golden drop with either Primary or Mirror droplet grants `+1.8` mass, `+%18` Avalanche Rush charge, `+15` Meta XP, and bright golden chime/splash VFX.
2. **`PressureFracture` — BASINÇ ÇATLAĞI (`12.0s`):**
   - Spawns 2 luminous glass-fracture fault lines (`2.8m` segments rendered via pooled `LineRenderer`s with electric shimmer) in the arena.
   - Pushing/luring any enemy within `0.95m` of an armed fracture **or** cutting across it with an active split link triggers a **Fracture Detonation**: `4.2` burst damage (`radius = 2.6m`, strong pushback, shatters `FrostShell`/`Armored` Mini-Boss shields, vaporizes `SplitLeech` cleanly!), camera kick, and ElevenLabs glass-crack boom SFX! Each fracture detonates once then fades.
3. **`GridSurge` — AŞIRI AKIM (`10.0s`):**
   - High-voltage tint across the arena perimeter + electric hum cue.
   - For `10.0s`: `SplitLinkCombat` receives a temporary **+40% link & burst damage surge multiplier** (`1.40f`) and `EncounterSupportDirector` applies a **+25% enemy speed multiplier** (`1.25f`) to active wave enemies. Pure risk-reward adrenaline!
4. **`CryoGale` — BUZUL RÜZGÂRI (`8.0s`):**
   - Sweeping lateral wind direction (`+X` or `-X`) with animated diagonal frost wind streaks across the glass (`LineRenderer` / sprite streaks) + ElevenLabs wind-howl cue.
   - Applies a gentle, readable lateral drift force (`+1.65 m/s` along wind axis) to active enemies and boosts player speed by `+18%` when moving *with* the gale (without fighting player controls harshly), creating thrilling cross-glass sweeping momentum!

---

## 6. Assets & Audio Plan

### New 32-Bit Pixel-Art Sprites (`Assets/Glassfall/Resources/Enemies/`)
Generated via `image-generator` subagent matching the dark-glass crystalline/industrial palette of `Enemy_SparkMite.png` and `Enemy_HeatDryer.png`:
1. `Enemy_FrostShell.png` (faceted glacial turtle/beetle armored prism)
2. `Enemy_PrismSniper.png` (sleek angular crystal sniper drone with glowing lens)
3. `Enemy_SplitLeech.png` (liquid-mercury segmented twin-core parasite)

### New ElevenLabs SFX (`Assets/Glassfall/Audio/Enemies/` & `Assets/Glassfall/Audio/Events/`)
Generated via `elevenlabs` MCP (`text_to_sound_effects`) and registered in `GlassfallAudioBank` + `GlassfallAudioBankBuilder`:
- `frost_shell_deflect.mp3`, `frost_shell_crack.mp3`
- `prism_sniper_charge.mp3`, `prism_sniper_fire.mp3`
- `split_leech_divide.mp3`, `split_leech_vaporize.mp3`
- `event_golden_downpour.mp3`, `event_pressure_fracture.mp3`, `event_grid_surge.mp3`, `event_cryo_gale.mp3`

---

## 7. Verification & Testing Strategy

1. **New EditMode Test Suites (`Assets/Glassfall/Tests/Editor/`):**
   - `CombatVarietyEnemyTests.cs`: verifies `FrostShell` 60% link-damage reduction & burst shatter + wet puddle + stagger vulnerability; `PrismSniper` telegraph→lock→fire timing & dodge i-frame respect; `SplitLeech` link-kill spawns 2 non-splitting children vs burst-kill clean vaporization; `WaveEncounterRules` archetype distribution per encounter & Mini-Boss mutation selection.
   - `DynamicGlassEventTests.cs`: verifies `DynamicGlassEventRules` deterministic non-repeating selection, World Boss suppression, `GridSurge` damage/speed multipliers, `PressureFracture` enemy detonation & burst armor-shatter synergy, `GoldenDownpour` mass/charge/XP awards, and `CryoGale` wind vector behavior.
2. **Full Regression Gate:** Unity 6000.6.1f1 Direct3D 12 batchmode EditMode suite (all 238 existing tests + all new tests passing, 0 C#/shader errors).

---

## 8. What's Left to the Builder

- Exact particle counts, color HDR intensities, and camera-kick amplitudes for each enemy shatter and event trigger.
- Exact HUD banner vertical offset calculation relative to `MicroRunOverlay` wave progress & room buff badges (must guarantee zero overlap at 1280×720 and 1920×1080).
- Exact sprite import settings via `GlassfallSpriteImportEnforcer` (RGBA32, bilinear/point matching existing `Resources/Enemies/`).
- Exact pure-C# helper decomposition and serialization layout in `GlassfallAudioBank`.
