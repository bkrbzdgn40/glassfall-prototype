# Glassfall — Expansion Pack 2: Link Morphs, Synergy Evolutions, Endless Storm Loop & Storm Pacts

**Date:** 2026-12-08  
**Project:** Glassfall (`Unity 6000.6.1f1`, URP 2D, New Input System, Turkish UI)  
**Selected Approach:** Approach A — *Link Morphs (Unusual Core Physics) + Synergy Evolutions + Endless Storm Loop (Loop 2, 3, ...) + Storm Pacts (Pressure 1–10)*

---

## 1. Intent & The Why

After Expansion Pack 1 (3 new enemies, Mini-Boss mutations, 4 dynamic glass events), combat inside encounters is richer, yet two structural ceilings limit long-term replayability:
1. **Runs feel mechanically similar:** Existing 13 passive cards and 3 starting builds (`ConductiveFocus`, `BroadArc`, `Capacitor`) are mostly numeric scalers (`+15%` / `+25%`), and run seeds mostly shuffle room/event order rather than changing *how* the player manipulates the droplet and split-link.
2. **A full run finishes in ~10 minutes:** Defeating the World 3 Boss transitions `MicroRunProgress` directly to `MicroRunPhase.Complete`, ending the build right as it becomes exciting, with no endless scaling loop or pre-run risk/rule modifier ladder.

**Goal:** Make every single run feel physically distinct from minute 1, reward creative build-breaking combos, and extend replayability from a 10-minute ceiling into 30–60+ minute Endless Loops and a multi-hour Storm Pact mastery ladder.

---

## 2. Goals, Non-Goals & Anti-Goals

### Goals
- **4 Unusual Link Morphs (`Bağ Formları`)** that fundamentally transform split-link and droplet physics (not just stats):
  1. **`ÜÇGEN KAFES` (`TriPrismAnchor`)** — Closed triangular electric cage using a dropped 3rd crystal anchor node.
  2. **`SİMYA İZİ` (`VolatileTrail`)** — Igniting connected wetness trails into chain-detonating shockwave conduits when crossed by the split-link.
  3. **`SAPAN GERİLİMİ` (`SlingshotTether`)** — High-tension Snap-Merge launches the droplet like a pinball projectile that ricochets enemies off glass edges.
  4. **`YANKI AYNA` (`EchoOrbit`)** — Mirror droplet orbits the primary droplet as an accelerating pendulum blade instead of mirrored opposite input.
- **6 Build-Breaking Synergy Evolutions (`Sinerji Evrimleri`)** that unlock automatically mid-run when the player holds a matching `(Link Morph + MidRunReward)` pair (Hades Duo-Boon / Vampire Survivors evolution feel), celebrated with a Prism Evolution banner + SFX.
- **Endless Storm Loop (`Sonsuz Fırtına Döngüsü`, `Loop 1 → 2 → 3 → ...`):** On defeating World 3 Boss (`MicroRunPhase.Complete`), `RunSummaryOverlay` offers **"CAMI PARÇALA · DÖNGÜ {N+1}"** alongside **"TEKRAR DENE / ANA MENÜ"**. Entering `Loop N+1` preserves the player's build, passive cards, relics, and existing Link Morphs, grants an **additional Link Morph choice** (stackable up to 2 active Morphs on Loop 2+, or upgrading/picking another Morph!), resets encounter index back to World 1 with escalating Loop scaling (HP, dual Mini-Boss mutations, faster waves, higher XP/Score multiplier), and tracks persistent `HighestLoopReached`.
- **Storm Pacts (`Fırtına Sözleşmeleri`, Pressure 0–10):** Toggleable pre-run rule modifiers in the Main Menu (`MainMenuCanvasController` Prism button + `StormPactOverlay`, matching `LiquidFormOverlay` / `MetaSkillTreeOverlay` Option B Prism aesthetic). Each Pact adds +1 or +2 **Storm Pressure (`Basınç`)**, bends a real gameplay rule (not just bullet-sponge HP), and multiplies Meta XP and Run Score. Tracks persistent `HighestClearedPressure` and `SelectedPactsMask` in `MetaProgressionProfile`.

### Non-Goals
- No Slay-the-Spire multi-node visual map or narrative text rooms (Approach B — deferred to a later expansion).
- No separate Horde/Survivor arena scene or online leaderboard server (Approach C — deferred).
- No multiplayer/co-op or third player-controlled input device.

### Anti-Goals (Failure Conditions)
- **Breaking existing tests or reflection contracts:** All 253 existing EditMode tests must keep passing without weakening assertions. Do not overload reflection-looked-up methods (`ApplyBurstInRadius`, `ApplyLineBeamBurst`, `ConfigureMiniBossTier`, `DeserializeOrDefault`, etc.).
- **Uncontrollable or unreadable physics:** `EchoOrbit` and `SlingshotTether` must NEVER clip the droplet outside `playableBounds`, break Boss arena seals, or prevent re-merging when the player presses Split/Merge (`Space`/`RMB`).
- **HUD clutter / overlap:** Active Morph badges, Synergy Evolution banners, Loop counter, and Pressure badge must respect existing Option B Prism HUD zones (top-center Wave/Mini-Boss/Event stack, bottom-left Relic HUD, top-left Compact Run Pill).
- **Save corruption:** Extending `MetaProgressionProfile` must remain 100% backward-compatible with existing serialized `PlayerPrefs` JSON (new fields default cleanly to `0`).

---

## 3. Approaches Considered

| Approach | Summary | Trade-offs | Decision |
|---|---|---|---|
| **A — Link Morphs + Synergy Evolutions + Endless Loop + Storm Pacts** | 4 physics-changing Link Morphs + 6 Synergy Evolutions + Endless Loop (Loop 2, 3...) + 6 toggleable Storm Pacts (Pressure 0–10). | Solves both "samey runs" and "10-min ceiling" directly inside the core gameplay loop; builds cleanly on existing `DropletSplitSystem`, `SplitLinkCombat`, `WetnessField`, `MicroRunController`, `RunSummaryOverlay`, and `MetaProgressionStore`. | **Selected by user** |
| **B — Multi-Node Glass Tower Map + Card Alchemy** | 15–20 node Slay-the-Spire map + sacrifice/fuse card forge. | Extends run duration via strategic routing, but heavy UI/event text scope and does not transform moment-to-moment droplet/link physics. | Deferred |
| **C — Multi-Mode Hub (Horde Arena + Daily Seed)** | 15-min single-screen Survivor mode + Daily fixed-seed mutator. | Adds mode variety, but without core physics morphs all modes still share the same moment-to-moment feel. | Deferred |

---

## 4. Detailed Design

### 4.1 System A — 4 Unusual Link Morphs (`Bağ Formları`)

#### Architecture & Selection Flow
- **Data & Rules:** `Assets/Glassfall/Gameplay/Builds/LinkMorphRules.cs`
  - `public enum LinkMorphId { None = 0, TriPrismAnchor = 1, VolatileTrail = 2, SlingshotTether = 3, EchoOrbit = 4 }`
  - `public readonly struct LinkMorphSpec` (`Id`, `DisplayNameTr`, `TaglineTr`, `DetailTr`, `AccentColor`, `KeyHint`).
- **Runtime Controller:** `Assets/Glassfall/Gameplay/Builds/LinkMorphController.cs` (mounted alongside `MicroRunController`, wired into `DropletSplitSystem`, `SplitLinkSystem`, `SplitLinkCombat`, `SnapMergeBurstSystem`, `WetnessField`, `ContaminationSystem`, `Collider2D playableBounds`).
  - Supports **up to 2 active Link Morphs** (`PrimaryMorph` chosen at Run Start, `SecondaryMorph` chosen upon entering **Loop 2**! On Loop 3+, player receives a **Loop Overdrive Choice** upgrading active Morph intensity by `+25%` per loop or swapping `SecondaryMorph`).
  - **Run Start UX (Zero Extra Friction):** Keep existing `MicroBuildChoiceOverlay` (`REZONANSINI SEÇ`: 3 Resonance cards) intact so all existing build-choice tests pass untouched! Right below/integrated as a clean 2nd step or compact 4-card Prism row — **Builder Call:** Add a dedicated `LinkMorphChoiceOverlay` that opens immediately *after* Resonance is chosen (or via `MicroRunController` during `ChooseBuild`? Wait — **CRITICAL TEST INVARIANT**: Existing `MicroRunTests` test `ChooseBuild -> SelectBuild() -> Preparation`! Therefore, `LinkMorphChoiceOverlay` MUST NOT block `MicroRunProgress.SelectBuild()` or change `MicroRunPhase` transitions in automated tests!).
  - **How to keep 100% test compatibility AND clean UX:**
    - In `MicroBuildChoiceOverlay` (when `Application.isPlaying && !Application.isBatchMode`), show a crisp **4-pill `BAĞ FORMU` selector row** right above the 3 Resonance cards (defaulting to a seeded highlight or clickable anytime before picking Resonance, OR selectable via `F1/Q`? Even cleaner: **Row 1 = `BAĞ FORMU` (4 compact Option B prism toggle cards: `ÜÇGEN KAFES`, `SİMYA İZİ`, `SAPAN GERİLİMİ`, `YANKI AYNA`, with 1 pre-selected by run seed or player click)**, **Row 2 = `REZONANSINI SEÇ` (existing 3 Resonance cards)**! Clicking any Resonance card (or pressing `1`/`2`/`3`) locks in BOTH the selected Link Morph and the Resonance in a single smooth click — zero extra modal screen, zero friction, and 100% compatible with every existing `MicroBuildChoiceController.TryChoose(...)` test!).
    - And when entering **Loop 2**, `LinkMorphChoiceOverlay` opens as a crisp modal overlay (`TimeScaleLayer.ModalReward`) letting the player pick a **2nd Link Morph** (showing the remaining 3 Morphs) to stack with their Primary Morph!

#### Exact Mechanics of the 4 Link Morphs

1. **`ÜÇGEN KAFES` (`TriPrismAnchor`)**
   - **Trigger:** When the player splits (`DropletSplitSystem.SplitPerformed`), drops a glowing stationary **Crystal Anchor Node** at the split origin `(primaryPos + mirrorPos) * 0.5f` for the duration of that split (cleared immediately on `ReMergePerformed` or encounter end).
   - **Physics & Combat:** Forms 2 secondary tether edges (`Primary → Anchor` and `Mirror → Anchor`) + the closed triangle interior `(Primary, Mirror, Anchor)` rendered with crisp cyan-violet `LineRenderer` edges and a subtle translucent triangle glow.
   - **Cage Effect:** Every `0.20s` while split (when triangle area `>= 0.35 m²` and `!combat.IsLinkDisrupted`), any active `ISplitLinkTarget` whose position is inside the triangle (point-in-triangle barycentric test with `target.InteractionRadius` tolerance) receives **cage shock ticks** (`baseDps * 0.85f * 0.20f` via `ApplyLinkDamage`) and a slight inward pull (`0.35m/s`) toward the triangle centroid.
   - **Closing Snap Bonus:** Re-merging while enemies are trapped inside the triangle triggers a **Heavy Burst** (`combat.ApplyBurstInRadius(centroid, radius: 2.3f, baseDamage: 3.6f, pushDistance: 0.9f)`) that shatters `FrostShell` / `Armored` Mini-Bosses and cleanly vaporizes `SplitLeech`!

2. **`SİMYA İZİ` (`VolatileTrail`)**
   - **Trigger:** While split and `!combat.IsLinkDisrupted`, samples 5 points along the active split-link segment on `WetnessField`.
   - **Chain Detonation:** Whenever any sample point on the link touches wetness `>= 0.45f` and `_volatileTrailCooldown <= 0f` (`1.35s` internal cooldown), ignites a **chain-reaction wave** along wet cells:
     - Scans up to 4 connected wet pockets in `1.5m` steps around the ignition point where `wetnessField.SampleWorld(pos) >= 0.32f`.
     - Consumes (`EvaporateWorld(pos, 1.35f, 0.70f)`) each ignited wet node and fires a **Heavy Burst** (`combat.ApplyBurstInRadius(pos, radius: 1.95f, baseDamage: 2.6f, pushDistance: 0.75f)`) with sequential teal-gold chain-lightning VFX!
   - **Playstyle:** Encourages painting wet lines around enemies in merged form, then splitting to slice across your own trail and detonate the whole arena like a fuse!

3. **`SAPAN GERİLİMİ` (`SlingshotTether`)**
   - **Trigger:** `DropletSplitSystem` tracks `public float LastPeakSplitSeparation { get; private set; }` (separate property — existing `ReMergeResult` struct & constructors stay 100% unchanged!). Hooks `DropletSplitSystem.ReMergePerformed` and fires ONLY when `LastPeakSplitSeparation >= 2.2f && result.ClosingSpeed >= 1.25f` (`AND`, so tiny-distance accidental merges never trigger false launches).
   - **Snap-Merge Coexistence:** Stacks cleanly with `SnapMergeBurstSystem` damage/VFX, while `SnapMergeBurstSystem` zeros out its radial knockback push (`pushDistance = 0f`) when `SlingshotTether` is active so nearby enemies stay in place to be violently pinball-launched by the Slingshot Dash!
   - **Pinball Launch:** Launches the merged `PrimaryController` forward along the tension vector (`mirrorPos → primaryPos` or held input direction, fallback `primaryVelocity.normalized`) at `13.5 m/s` (`0.42s` Slingshot Dash window) with brief **dodge safe frames** (`0.32s` via `ContaminationSystem.GrantDodgeSafeFrames(0.32f)`).
   - **Pinball Ricochet Combat:** During the `0.42s` Slingshot window:
     - Passing within `0.85m + target.InteractionRadius` of any active enemy deals a **Heavy Burst** (`combat.ApplyBurstInRadius(enemyPos, 1.55f, 3.8f, pushDistance: 2.8f)`) — launching enemies violently across the glass!
     - If the launched droplet reaches within `0.45m` of `playableBounds` edge (or active Boss Arena Seal) during the window, it **bounces cleanly inward** (reflecting velocity vector, never escaping bounds) and refreshes `0.14s` of launch once per sling!
     - Each enemy can only be pinball-struck once per slingshot launch (tracked in a per-launch `HashSet<ISplitLinkTarget>`).

4. **`YANKI AYNA` (`EchoOrbit`)**
   - **Trigger:** While split and `EchoOrbit` is active, overrides mirror movement inside `DropletSplitSystem` (cleanly gated by `bool OrbitMirrorModeEnabled` property on `DropletSplitSystem` — defaults to `false`, preserving 100% of existing mirrored-opposite tests!).
   - **Pendulum Blade Physics:**
     - Mirror orbits around `PrimaryTransform.position` with dynamic radius and angular velocity:
       - When Primary is nearly stationary (`speed < 1.2 m/s`): orbit radius expands smoothly to `3.6m` (`angularSpeed = 2.6 rad/s`) — wide sweeping laser arm!
       - When Primary moves fast (`speed >= 2.5 m/s`): orbit radius tightens to `1.85m` and angular speed accelerates up to `5.6 rad/s` — high-RPM spinning sawblade!
     - Target orbit position is clamped smoothly to `playableBounds` (and Boss arena seal when active) via `Rigidbody2D.MovePosition` / velocity steering so the mirror never clips walls.
     - **Pressing Split/Merge (`Space`/`RMB`)** immediately collapses the mirror into Primary for a guaranteed high-speed Snap-Merge (even while orbiting!).
     - Mirror contact during fast orbit (`angularSpeed >= 4.0 rad/s`) also emits periodic cutting sparks and grants `+20%` link conduction tick rate.

---

### 4.2 System B — 6 Build-Breaking Synergy Evolutions (`Sinerji Evrimleri`)

Defined in `Assets/Glassfall/Gameplay/Builds/SynergyEvolutionRules.cs`:
When the player owns **both** an active `LinkMorphId` AND the required `MidRunReward` (tracked via `MidRunRewardController`), the corresponding Synergy Evolution unlocks automatically (idempotent per run, celebrated with an Option B Prism toast banner `"★ EVRİM AÇILDI: {NAME}"` + audio sting, and displayed in Pause Menu & Run Summary):

| # | Evolution (`SynergyEvolutionId`) | Required Pair (`Morph` + `MidRunReward`) | Build-Breaking Effect |
|---|---|---|---|
| 1 | **`PRİZMA FIRTINASI`** (`PrismTempest`) | `TriPrismAnchor` + `ArcSpill` | Enemies inside the Triangle Cage chain lightning to ALL other enemies within `4.2m` for `65%` damage every cage tick. |
| 2 | **`BUZUL KAFES`** (`CryoPrison`) | `TriPrismAnchor` + `SlowEvaporation` | Triangle Cage continuously deposits a `1.4m` wet field at the centroid and slows trapped enemies by `40%`. |
| 3 | **`ZİNCİRLEME FÜNYE`** (`ChainFuse`) | `VolatileTrail` + `ConductiveResidue` | Chain-detonation jumps up to **7** wet nodes (up from 4), lowers ignition wetness threshold to `0.28f`, and boosts burst radius by `+30%`. |
| 4 | **`BUHAR PATLAMASI`** (`SteamSupernova`) | `VolatileTrail` + `HydroSnap` | Every Volatile Trail ignition leaves a cleansing mist pulse (`-2.5%` contamination per chain, max once per `2.5s`) and `+35%` burst damage. |
| 5 | **`ÇİFTE LANGIRT`** (`HyperRicochet`) | `SlingshotTether` + `DenseCore` | Slingshot allows **2** wall ricochets (up from 1) and increases pinball enemy knockback & burst damage by `+40%`. |
| 6 | **`GİRDAP BIÇAĞI`** (`VortexBlade`) | `EchoOrbit` + `ElasticMembrane` | Orbiting Mirror leaves a vacuum wake that pulls nearby enemies `1.1m/s` toward the spinning link and boosts max angular speed by `+35%`. |

*Note:* If the player stacks 2 Link Morphs on Loop 2+, they can unlock **multiple** Synergy Evolutions in the same run for truly wild late-game builds!

---

### 4.3 System C — Endless Storm Loop (`Sonsuz Fırtına Döngüsü`)

- **Progress & State (`MicroRunProgress.cs` & `MicroRunController.cs`):**
  - Add `public int LoopIndex { get; private set; } = 1;` to `MicroRunProgress` (starts at `1` for normal runs — zero change to existing Loop 1 tests!).
  - Add `public bool BeginNextEndlessLoop()` on `MicroRunProgress`:
    - Valid ONLY when `Phase == MicroRunPhase.Complete`.
    - Increments `LoopIndex++` (`1 → 2 → 3 ...`), resets `CurrentEncounter = 1`, sets `Phase = MicroRunPhase.Encounter`.
  - **Completion Recording (Builder Call):** `MetaProgressionStore.RecordLoopCompleted(_progress.LoopIndex, _activeStormPressure)` fires **immediately upon entering `MicroRunPhase.Complete`** (idempotent per loop), so clearing Loop 1+ and choosing `ANA MENÜ` or `TEKRAR DENE` always persists `HighestLoopReached` and `HighestPressureCleared`.
  - Add `public bool TryEnterNextEndlessLoop()` on `MicroRunController`:
    - Calls `MetaProgressionStore.RecordLoopCompleted(_progress.LoopIndex, _activeStormPressure)` (idempotent guard if called directly in tests).
    - Calls `_progress.BeginNextEndlessLoop()` (keeps `ElapsedSeconds` ticking continuously across loops and accumulates `TotalClearedEncountersAcrossLoops`).
    - Preserves ALL player progress: selected `MicroBuildChoice`, all collected `MidRunReward`s, equipped `ActiveRelic`s, current `PrimaryMorph` + unlocked `SynergyEvolution`s, and current combined mass (clamped to healthy floor `>= 10f` + cleanses `35%` contamination as Loop transition relief!).
    - Uses loop-scoped reward step keys (`LoopIndex * 100 + CurrentEncounter`) in `MidRunRewardController` so Loop 2 encounters keep offering remaining uncollected cards from the 13-card pool (enabling Synergy Evolutions for the newly picked Secondary Morph). Once all 13 `OneTime` cards are owned, `RewardChoice` auto-skips cleanly into `Recovery` with a `"★ TÜM KARTLAR TAMAMLANDI · +2 KÜTLE & +%20 ÇIĞ"` bonus.
    - Re-seeds encounter plan for the new Loop (`_runSeed ^ (LoopIndex * 0x45D9F3B)`), switches World Theme back to World 0 (`ApplyWorldTheme(0, ...)`), and resets `_supportDirector` & `_dynamicGlassEvents`.
    - Opens `LinkMorphChoiceOverlay` (when `Application.isPlaying && !Application.isBatchMode`) so the player picks their **2nd Link Morph** (on Loop 2) or chooses between **Loop Overdrive (`+25%` Morph Damage/Burst Power)** vs. **Swap Secondary Morph** (on Loop 3+).
- **Loop Scaling Rules (`EndlessLoopRules.cs`):**
  - `GetEnemyHealthMultiplier(int loopIndex)`: `1f + (loopIndex - 1) * 0.45f` (Loop 2 = `1.45x`, Loop 3 = `1.90x`, Loop 4 = `2.35x`). Applies to wave enemies, Mini-Bosses, AND World Bosses.
  - `GetEnemySpeedMultiplier(int loopIndex)`: `Mathf.Min(1.45f, 1f + (loopIndex - 1) * 0.12f)`. Applies to wave enemies and Mini-Bosses ONLY (World Boss fair-fight telegraph/punish windows in `BossFairFightRules` stay strictly untouched for readability!).
  - `GetWaveKillTargetBonus(int loopIndex)`: `Mathf.Min(10, (loopIndex - 1) * 3)`.
  - `GetLoopXpAndScoreMultiplier(int loopIndex)`: `1f + (loopIndex - 1) * 0.50f` (Loop 2 = `1.5x`, Loop 3 = `2.0x`, etc.), stacked multiplicatively at `MicroRunController` / `RunSummaryOverlay` call sites (keeping `MetaProgressionStore.AwardXp` untouched for legacy `MetaProgressionTests`).
  - **Boss Checkpoint Retry Policy (Builder Call):** `CanRetryBossFromCheckpoint` remains enabled on `Loop 1 && StormPressure == 0` (preserving onboarding & existing tests), and is **disabled** when `LoopIndex >= 2 || ActiveStormPressure > 0` so Endless Loop and Storm Pact clears are true single-life achievements.
  - **Dual Mini-Boss Mutations on Loop 2+:** Mini-Bosses in `Loop >= 2` receive a primary mutation AND a secondary mutation trait (`ArcHunter.ConfigureMiniBossSecondaryMutation(MiniBossMutation)`), e.g., `ZIRHLI + İKİZ HÜCUM`!
- **Victory & Defeat Summary UX (`RunSummaryOverlay.cs`):**
  - Displays cumulative cleared encounters across all loops (`TotalClearedEncountersAcrossLoops`), active Loop & Pressure badge, and applies both Loop and Storm Pact score multipliers cumulatively.
  - When `victory == true`, displays Loop badge (`DÖNGÜ 1 TAMAMLANDI!` / `DÖNGÜ 2 TAMAMLANDI!`) and a prominent gold-aqua Prism action button:
    - **`⚡ CAMI PARÇALA · DÖNGÜ {LoopIndex + 1}`** → dismisses summary cleanly (`TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary)`) and invokes `runController.TryEnterNextEndlessLoop()`!
    - Existing `TEKRAR DENE` and `ANA MENÜ` buttons remain cleanly below.

---

### 4.4 System D — Storm Pacts (`Fırtına Sözleşmeleri`, Pressure 0–10)

- **Rules (`Assets/Glassfall/Gameplay/Meta/StormPactRules.cs`):**
  - `public enum StormPactId` (bitmask flags `1 << i`, 6 toggleable pacts totaling **10 Pressure**):
    1. **`KISA DEVRE` (`ShortCircuit`, +1 Basınç):** Max split separation distance `-22%`, but active split-link base damage `+20%` (high-risk close-quarters combat!).
    2. **`AŞIRI YAĞIŞ` (`RelentlessEvents`, +2 Basınç):** Dynamic Glass Events trigger on Encounter 1 too, and can trigger **twice** per wave (at `30%` and `72%` progress)!
    3. **`ÇİFTE NÖBETÇİ` (`TwinWardens`, +2 Basınç):** Mini-Boss waves have `+25%` HP and Mini-Boss spawns with **2 simultaneous mutations** starting from Encounter 2!
    4. **`KIRILGAN CAM` (`FragileGlass`, +2 Basınç):** Incoming contamination damage `+30%`, but cleansing & neutral droplet pickup healing `+20%`.
    5. **`HIZLI FIRTINA` (`HyperStorm`, +1 Basınç):** All wave enemies move `+18%` faster and spawn intervals tighten by `-15%`.
    6. **`KURU YÜZEY` (`AridPane`, +2 Basınç):** Wetness evaporation rate `+35%`, forcing aggressive wet-trail painting or `VolatileTrail` timing.
  - **Reward Formula:**
    - `XpMultiplier = 1f + totalPressure * 0.12f` (at Pressure 10 → **2.20× Meta XP**!).
    - `ScoreMultiplier = 1f + totalPressure * 0.15f` (at Pressure 10 → **2.50× Run Score**!).
- **Persistence (`MetaProgressionProfile` & `MetaProgressionStore`):**
  - Add 3 backward-compatible `int` fields to `MetaProgressionProfile` (all default to `0` on legacy JSON):
    - `public int SelectedStormPactsMask;`
    - `public int HighestLoopReached;` (0 = none completed yet, 1 = Loop 1 cleared, 2 = Loop 2 cleared...)
    - `public int HighestPressureCleared;` (highest Storm Pressure `0..10` with which Loop 1+ was cleared)
  - Add helper methods on `MetaProgressionStore`: `ToggleStormPact(StormPactId)`, `SetStormPactsMask(int)`, `RecordLoopCompleted(int loopIndex, int pressure)`.
- **Unlock Policy (Builder Call):** All 6 Storm Pacts are immediately toggleable from Level 1 (showing a gentle recommendation hint when `HighestLoopReached == 0`) so players can immediately experiment with unusual rule-bending runs with zero artificial gating.
- **Main Menu & HUD UI:**
  - `StormPactOverlay.cs` (`Assets/Glassfall/Presentation/StormPactOverlay.cs`): Option B Prism modal matching `LiquidFormOverlay` / `MetaSkillTreeOverlay`, showing all 6 toggleable Pact cards, live **Toplam Basınç (`0..10`)**, live **XP & Skor Çarpanı**, and personal record (`EN YÜKSEK DÖNGÜ · EN YÜKSEK BASINÇ`).
  - `MainMenuCanvasController.cs`: Add a 3rd crisp Prism pill (`⚡ SÖZLEŞMELER · BASINÇ X`) aligned cleanly alongside `YETENEK AĞACI` and `SIVI`.
  - `MicroRunOverlay.cs`: Compact `DÖNGÜ N · BASINÇ P` badge inside the existing top-left compact run pill (zero extra floating bars!).

---

## 5. Audio & Visual Polish

- **New ElevenLabs SFX (6 bespoke clips in `Assets/Glassfall/Audio/Morphs/`):**
  1. `morph_tri_cage_hum.mp3` — crystalline triangular electric lock-in chime/zap
  2. `morph_volatile_ignite.mp3` — sizzling wet-electric chain detonation burst
  3. `morph_slingshot_launch.mp3` — taut liquid elastic snap + high-velocity whoosh
  4. `morph_orbit_spin.mp3` — harmonic rotating glass blade hum
  5. `synergy_evolution_unlock.mp3` — triumphant crystalline prism-chord evolution fanfare
  6. `endless_loop_shatter.mp3` — dramatic glass-pane shatter + storm surge transition for Loop N+1
- Wire all 6 slots into `GlassfallAudioBank`, `GlassfallAudioBankBuilder`, and `GlassfallAudioDirector` (with safe fallbacks so audio never fails silently).
- **Procedural 2D Visuals (Zero Heavy Asset Risk):**
  - `TriPrismAnchor`: Glowing hexagonal anchor node + 2 translucent cyan-violet `LineRenderer` tether edges + pulsing centroid glow when enemies are trapped inside.
  - `VolatileTrail`: Sequenced glowing chain-lightning arcs linking each detonated wet node + steam bursts.
  - `SlingshotTether`: Elastic tension line darkening to white-gold + motion afterimages (`CombatVfxDirector.PlayAfterimageGhost`) during the `0.42s` pinball launch.
  - `EchoOrbit`: Crisp orbit trajectory ring + crescent blade trail behind the orbiting Mirror droplet.

---

## 6. Key Constraints & Builder Notes

1. **Method-Signature Safety:** Keep existing `SplitLinkCombat.ApplyBurstInRadius`, `ApplyLineBeamBurst`, `ArcHunter.ConfigureMiniBossTier`, `EncounterSupportDirector.BeginWaveAssault`, `MicroBuildChoiceController.TryChoose`, and `MetaProgressionStore.DeserializeOrDefault` signatures untouched. Add new explicitly named methods instead.
2. **Pause & TimeScale Safety:** All new `Update()` / `FixedUpdate()` loops in `LinkMorphController` must check `PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f`. All new `OnGUI()` overlays must check `Event.current.type == EventType.Repaint` (for non-interactive HUD) or cleanly block gameplay input when modal (`StormPactOverlay.IsOpen`, `LinkMorphChoiceOverlay.IsOpen`).
3. **EditMode Material Cleanup:** Every runtime `Material` created for `TriPrismAnchor`, `VolatileTrail`, or `EchoOrbit` `LineRenderer`s must branch `if (Application.isPlaying) Destroy(mat); else DestroyImmediate(mat);` in `OnDestroy()`.
4. **Heavy Burst Integration:** `TriPrismAnchor` closing snap, `VolatileTrail` chain detonation, and `SlingshotTether` pinball impact MUST dispatch via `SplitLinkCombat.ApplyBurstInRadius(...)` (so `IsHeavyBurstActive == true`), ensuring natural synergy with `FrostShell` armor crack, `Armored` Mini-Bosses, and `SplitLeech` clean vaporize!
5. **Boss Arena Seal Compatibility:** `EchoOrbit` mirror positioning and `SlingshotTether` ricochet MUST clamp inside `ArcHunter`'s active Boss Arena Seal if one is active, in addition to `playableBounds`.
6. **Deterministic Verification:** Every new subsystem (`LinkMorphRules`, `LinkMorphController`, `SynergyEvolutionRules`, `EndlessLoopRules`, `StormPactRules`, `MicroRunProgress.BeginNextEndlessLoop`) must provide deterministic EditMode test hooks and full NUnit coverage under `Assets/Glassfall/Tests/Editor/`, verified with Unity `6000.6.1f1` Direct3D 12 (no `-nographics`).

---

## 7. Resolved Builder Check Decisions (Builder Calls)

1. **Loop 2+ Rewards & 13-Card Exhaustion:** Reward steps use loop-scoped keys (`LoopIndex * 100 + CurrentEncounter`) so Loop 2 encounters continue offering uncollected cards for Secondary Morph evolutions. Once all 13 `OneTime` cards are owned, `RewardChoice` auto-skips into `Recovery` with a `+2` mass & `+20%` Avalanche bonus (no refactor of the 7 reward consumer systems).
2. **World Boss Loop Scaling & Checkpoint Retry:** World Bosses scale HP with `GetEnemyHealthMultiplier`, while `GetEnemySpeedMultiplier` applies only to wave enemies and Mini-Bosses (never shrinking `BossFairFightRules` telegraph/punish timings). Boss Checkpoint Retry stays enabled for `Loop 1 && StormPressure == 0`, and is disabled on `Loop >= 2` or `StormPressure > 0` for authentic single-life Endless / Pact clears.
3. **Completion Recording, XP Scope & Cumulative Score:** `RecordLoopCompleted` fires immediately upon entering `MicroRunPhase.Complete` (idempotent). Loop & Pact XP multipliers apply multiplicatively at run/combat call sites (leaving `MetaProgressionStore.AwardXp` untouched for legacy tests). Multi-loop runs accumulate cleared encounters and keep `ElapsedSeconds` ticking continuously.
4. **Storm Pact Availability:** All 6 Storm Pacts are immediately toggleable from Level 1 (no unlock lockout).
5. **Loop 3+ Overdrive & `SlingshotTether` Separation:** Loop 3+ Overdrive grants `+25%` Morph Damage/Burst Power (safe physics caps); swapping Secondary Morph forfeits that loop's `+25%` damage bump. `DropletSplitSystem` exposes `LastPeakSplitSeparation` (keeping `ReMergeResult` untouched), `SlingshotTether` triggers on `LastPeakSplitSeparation >= 2.2f && ClosingSpeed >= 1.25f`, and suppresses `SnapMergeBurstSystem` radial knockback push while active so enemies stay positioned for the pinball dash.
