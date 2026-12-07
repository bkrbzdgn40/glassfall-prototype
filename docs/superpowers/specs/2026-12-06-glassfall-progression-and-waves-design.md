# Glassfall — Continuous Waves, Mini-Bosses & Permanent Skill Tree Design

**Date:** 2026-12-06  
**Scope:** Phase 1 of a 4-Phase Feature Expansion Roadmap  
**Target Branch:** `prototype/core-gameplay-tuning-v1` (published cleanly to `main` after verification)

---

## 1. Intent & Why

Glassfall currently has tight core droplet combat, 3 atmospheric worlds (`FOGGED_WINDOW`, `NEON_WINDOW`, `STORM_WINDOW`), and a 3-part World Boss experience, but runs feel short and repetitive for two structural reasons:

1. **Short linear encounters:** Non-boss encounters spawn 2–5 static support enemies plus a single `ArcHunter` and end quickly, leaving little room for build scaling, XP farming, or sustained action.
2. **No persistent progression:** Only `BestScore` persists across runs. Defeating enemies, mini-bosses, and World Bosses does not build toward permanent unlocks or new build expression.

This design establishes **Phase 1** as the gameplay and progression foundation for the full 4-phase roadmap: transforming non-boss encounters into escalating **continuous enemy waves culminating in an Arc Hunter Mini-Boss**, and introducing a **permanent Meta Level & Skill Tree** that rewards every run and provides the unlock backbone for Phases 2–4.

---

## 2. Four-Phase Roadmap

| Phase | Feature | Core Dependency |
| :--- | :--- | :--- |
| **Phase 1 (This Spec)** | **Continuous Wave + Arc Hunter Mini-Boss Loop & Permanent Meta Level / Skill Tree** | Foundation: persistent save profile, XP/Level pipeline, wave spawner, Mini-Boss tier |
| **Phase 2** | **Liquid Forms / Playable Droplet Skins** (`Saf Su`, `Cıva`, `Sıvı Nitrojen`, `Neon Plazma`) with distinct shaders, physics, and passive/split twists | Uses Phase 1's `MetaProgressionProfile` & Skill Tree / Boss milestones for unlocking & selection |
| **Phase 3** | **Active Relic & Item Satchel (`Q`/`E`) + Equippable Boss Core Relics** | Uses longer Phase 1 wave encounters + Boss Victory drops for meaningful cooldown/charge usage |
| **Phase 4** | **Branching Glass Route / Room Selection** (`Elit Av`, `Buğulu Sığınak`, `Yağmur Fırtınası` mini-event) between encounters | Slots cleanly between Phase 1's Wave+Mini-Boss encounters and rewards Phase 3 Relics + Phase 1 XP |

Each phase will be designed, planned, implemented, and verified independently in order.

---

## 3. Goals, Non-Goals & Anti-Goals

### Goals
- Extend a full 3-world run from ~3 minutes to a rich, rhythmic **10–15 minute action-roguelike loop** while keeping 100% compatibility with all 3 existing World Bosses.
- Turn non-boss encounters (Encounters 1, 2, 4, 5, 7, 8) into **Continuous Wave Survival → Arc Hunter Mini-Boss Climax** sequences.
- Give players immediate, gratifying **permanent XP & Level-Ups** from every enemy, Mini-Boss, and World Boss defeated — even on failed runs.
- Provide a **12-node, 3-branch Permanent Skill Tree** with free respec, clear Turkish UI, and tangible gameplay impact from Level 2 onward.
- Preserve **100% pass rate across all existing 201 EditMode and 5 core PlayMode tests** (`BossEntrancePlayModeTests`, `BossFairFightPlayModeTests`, `BossFinalePlayModeTests`, `MultiWorldSmokeTests`), and update the 2 `LivePlaytestCaptureTests` playtest-capture tests to exercise the new `WaveAssault` → `MiniBossClimax` flow.

### Non-Goals (Deferred to Phases 2–4)
- Playable Liquid Form skins/physics (Phase 2 — we only reserve a `SelectedLiquidFormId` field in the save schema).
- Active `Q`/`E` inventory items or equippable Boss Core Relics (Phase 3).
- Branching room selection UI / shrines / bonus mini-events (Phase 4).
- Cloud saves or Steam/external backend integration (local `PlayerPrefs` JSON persistence only).

### Anti-Goals (Failure Conditions)
- **Cluttering World Boss fights:** World Bosses (Encounters 3, 6, 9) must remain pure 1v1 precision duels with zero continuous support waves.
- **Unfair wave spam / off-screen instant hits:** Newly spawned wave enemies must never pop directly on top of the player (minimum safe distance + spawn grace period + telegraph entrance).
- **Time-scale or Pause regressions:** Opening the Skill Tree or Level-Up UI must strictly respect `TimeScaleArbiter` and never conflict with `PauseMenuOverlay`, `MidRunRewardOverlay`, or `RunSummaryOverlay`.
- **Mandatory grind wall:** A fresh Level 1 account with 0 skill points must still be able to beat World 1–3 fairly; the Skill Tree empowers, expands comfort/synergy, and accelerates power fantasy without turning unupgraded play into a slog.

---

## 4. Constraints

- **Unity Version & Pipeline:** Unity `6000.6.1f1`, URP 2D, New Input System.
- **Art Constraint:** Keep all existing 32-bit pixel-art Boss and Enemy PNGs untouched.
- **Language:** All player-facing UI text in **Turkish**, matching Glassfall's frosted-glass `GlassUiTheme` visual language.
- **Performance:** Zero per-frame GC allocations in wave spawning and HUD updates; reuse existing enemy pools/prefabless runtime construction (`SparkMite`, `HeatDryer`) with strict alive caps.
- **Test Compatibility:** Existing reflection-based tests (`MicroRunTests`, `SeededEncounterPlanTests`, `UiCleanupAndDamageFeedbackTests`, `MultiWorldSmokeTests`, `Boss*Tests`) must continue to pass without weakening any assertions.

---

## 5. Approaches Considered

### Encounter & Pacing Architecture
- **Approach 1 — Wave + Mini-Boss Encounters *(Selected)*:** Keep the 3-world × 3-encounter backbone (`MicroRunController`), upgrading each non-boss encounter into a two-stage sequence (`WaveAssault` → `MiniBossClimax`) while World Bosses stay encounters 3, 6, and 9.
  - *Trade-off:* Slightly segmented between encounters rather than one seamless 4-minute timer, but integrates natively with `MidRunRewardController`, Phase 4 Room Selection, and all 206 existing tests.
- **Approach 2 — Continuous Survivor Timer *(Rejected)*:** Replace encounters with a single 3–4 minute timer per world with timed Mini-Boss spawns.
  - *Trade-off:* High continuous intensity, but breaks the existing encounter/reward/recovery state machine and conflicts with Phase 4 branching rooms.

### Progression & Skill Tree Scope
- **Permanent Meta Level & Skill Tree *(Selected)*:** XP earned from kills and bosses persists across runs in a local profile; leveling up grants permanent Skill Points spent in Main Menu or Run Summary.
  - *Trade-off:* Less mid-run stat micromanagement (already served by the 13 mid-run prism upgrade cards), in exchange for a strong cross-run "one more run" progression hook and clean unlock spine for Phase 2 Liquid Forms.
- **In-Run Only / Hybrid *(Rejected)*:** Duplicates the mid-run card decision space and clutters mid-fight pacing with a second modal overlay.

---

## 6. Phase 1 Detailed Design

### Part A — Continuous Wave Assault & Arc Hunter Mini-Boss Loop

#### 1. Encounter Sub-States (Non-Boss Encounters Only)
For non-boss encounters (Encounters 1, 2, 4, 5, 7, 8), `MicroRunPhase.Encounter` (once the player arrives at the encounter beacon) progresses through two sub-phases:

1. **`WaveAssault` (Continuous Enemy Waves):**
   - `ArcHunter` remains hidden/inactive during this stage.
   - `EncounterSupportDirector` enters continuous wave mode driven by a per-encounter wave profile:
     - **Immediate opening pack** spawns at safe distance (`>= 3.6u` from player, clamped to `playableBounds`) on activation so combat starts immediately with zero dead air. *(Also guarantees burst-damage smoke tests have an active target on activation.)*
     - **Continuous reinforcement trickle:** Every `SpawnIntervalSeconds` while `ActiveAliveCount < MaxConcurrentAlive` and `WaveKills < WaveKillTarget`, spawns a fresh `SparkMite` or `HeatDryer` around the arena perimeter (`4.5u–7.5u` from player) with `CombatVfxDirector.PlayEntranceBuildUp` telegraphing.
     - **Wave completion condition:** `WaveKills >= WaveKillTarget` **OR** `WaveElapsed >= WaveMaxDurationSeconds` (safety fallback so players can never stall).
   - **Per-World Wave Profiles:**
     | Encounter | World | Kill Target | Max Duration | Max Alive | Spawn Interval | Enemy Mix (Mite : Dryer) |
     | :--- | :--- | :---: | :---: | :---: | :---: | :---: |
     | E1 | World 1 (Buğu) | `10` | `40s` | `5` | `2.4s` | `100% Mite` (first 6), then `80% : 20%` |
     | E2 | World 1 (Buğu) | `14` | `48s` | `6` | `2.1s` | `75% : 25%` |
     | E4 | World 2 (Neon) | `16` | `52s` | `7` | `1.9s` | `70% : 30%` |
     | E5 | World 2 (Neon) | `18` | `55s` | `8` | `1.75s` | `65% : 35%` |
     | E7 | World 3 (Fırtına) | `20` | `58s` | `9` | `1.6s` | `60% : 40%` |
     | E8 | World 3 (Fırtına) | `22` | `60s` | `10` | `1.45s` | `60% : 40%` |

2. **`MiniBossClimax` (Dashing Arc Hunter Mini-Boss):**
   - Triggered automatically when `WaveAssault` completes.
   - **Dramatic Arrival:** Brief `1.0s` top-center alert (`⚠ MİNİ-BOSS BELİRDİ!`), camera impulse, audio sting, and `ArcHunter` spawns at a safe offset (`>= 4.5u` from player) configured as **Mini-Boss tier**:
     - `IsMiniBoss = true` (distinct from `IsWorldBoss = false` so it uses the fast dashing `ArcHunter` AI with enhanced presence, NOT the 8-stage World Boss cutscene).
     - Scaled HP by world: World 1 `1.35x`, World 2 `1.70x`, World 3 `2.10x` base hunter HP, and `1.18x` visual scale.
     - While Mini-Boss is active, `EncounterSupportDirector` drops to a light trickle cap (`MaxAlive = 2` mites, `SpawnInterval = 6.0s`) so the Mini-Boss dashes stay completely readable.
   - **Completion:** Defeating the `ArcHunter` Mini-Boss clears all remaining support enemies (`ClearSupport`), grants Mini-Boss bonus XP, and completes the encounter into `RewardChoice` as normal.

3. **World Boss Encounters (E3, E6, E9):**
   - Skip `WaveAssault` entirely and launch the existing 8-stage `BossEncounterDirector` entrance and 1v1 World Boss duel unchanged.

4. **HUD During Wave & Mini-Boss:**
   - During `WaveAssault`: Top-center frosted-glass bar showing `DALGA BASKISI · {kills} / {target}` with smooth fill bar.
   - During `MiniBossClimax`: `ArcHunterVisual` displays `★ MİNİ-BOSS · ARK AVCISI · {mod}` with an amber-crimson accent pill.

5. **Unit-Test & PlayMode Compatibility Rule *(Builder Call)*:**
   - `MicroRunController` exposes `bool UseWavePreludeForNonBossEncounters` (default `true` in normal PlayMode; when a unit test calls `BeginCurrentEncounter()` in EditMode without `Application.isPlaying`, or disables wave prelude explicitly, `ArcHunter` activates immediately so all legacy EditMode tests keep their exact contracts).
   - Even when `WaveAssault` is active in PlayMode, `SplitLinkCombat.SetEncounterActive(true)` is active from frame 1 so `SparkMite`/`HeatDryer` targets can take link & burst damage immediately.
   - `LivePlaytestCaptureTests.cs` will be updated to drive and verify the new `WaveAssault` → `MiniBossClimax` sequence rather than asserting `ArcHunter` is active 0.25s into Encounter 1.

---

### Part B — Permanent Meta Level & Skill Tree

#### 1. Data Model & Persistence (`MetaProgressionProfile` & `MetaProgressionStore`)
- **Pure C# Rules Layer (`Glassfall.Gameplay.Meta`):**
  - `MetaSkillNodeId` enum (12 nodes across 3 branches).
  - `MetaSkillNodeSpec` readonly struct: `Id`, `Branch`, `Tier` (`1..4`), `MaxRank`, `PrerequisiteNode` (optional for Tier 4 Capstones), `DisplayNameTr`, `EffectSummaryTr`, `DetailTr`.
  - `MetaProgressionProfile` (serializable DTO):
    - `int Version = 1`
    - `int TotalXp`
    - `int Level` (derived/validated from `TotalXp`, starts at `1`)
    - `int[] NodeRanks` (fixed length `12`)
    - `int BossesDefeatedMask` (bitmask for W1/W2/W3 kills — ready for Phase 2 Liquid Form unlocks)
    - `string SelectedLiquidFormId = "pure_water"` (reserved for Phase 2)
  - **Derived Properties:**
    - `TotalSkillPoints = Mathf.Max(0, Level - 1)` (1 Skill Point per level gained above Level 1).
    - `SpentSkillPoints = sum(NodeRanks)`
    - `AvailableSkillPoints = Mathf.Max(0, TotalSkillPoints - SpentSkillPoints)`
  - **Storage (`MetaProgressionStore`):**
    - Persists JSON under `PlayerPrefs` key `"Glassfall_MetaProfile_V1"`.
    - Supports in-memory injection/override for isolated EditMode unit tests (never pollutes the user's real save during tests).
    - Resets static cache on `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.

#### 2. XP Sources & Level Curve
- **XP Formula *(Builder Call)*:**
  - XP needed to advance from `level` to `level + 1`: `XpRequiredForLevel(level) = 100 + (level - 1) * 65`
    - L1→L2: `100 XP` (~8 mites or 1 wave)
    - L2→L3: `165 XP`
    - L3→L4: `230 XP`
    - L4→L5: `295 XP`
  - **Hard cap at `Level 30` (`29` total Skill Points):** Exactly equals the `29` total ranks across all 12 Phase 1 nodes (`10 + 10 + 9 = 29`). Once Level 30 is reached, XP stops advancing and the XP bar displays `MAKSİMUM SEVİYE (30)` so unspendable `★ N PUAN` badges can never appear. (Phase 2 can cleanly raise the cap when Liquid Form unlock nodes are added.)
- **XP Awards (multiplied by `Bilgelik Çiyi` XP bonus):**
  - `SparkMite` defeated: `+12 XP`
  - `HeatDryer` defeated: `+28 XP`
  - `ArcHunter` Mini-Boss defeated: `+85 XP`
  - World Boss defeated: World 1 `+250 XP`, World 2 `+375 XP`, World 3 `+550 XP`
  - Full Run Victory bonus: `+300 XP`
- **Banking Timing:** XP is tracked per run (`RunXpEarned`, `RunLevelsGained`) and immediately committed to `MetaProgressionStore` on every kill/milestone (flushed to disk via `PlayerPrefs.Save()` on encounter completion, boss defeat, and run end/defeat) so crashing or dying mid-run never loses earned XP.

#### 3. The 12-Node Skill Tree (3 Branches × 4 Tiers)

| Tier | Dal 1: **AKIŞ & KÜTLE** *(Hayatta Kalma)* | Dal 2: **ARK & REZONANS** *(Saldırı)* | Dal 3: **CAM HAKİMİYETİ** *(Fayda & Meta)* |
| :---: | :--- | :--- | :--- |
| **T1** | **Başlangıç Kütlesi** *(0/3)*<br>`+1.5` başlangıç kütlesi / seviye | **Keskin Bağ** *(0/3)*<br>`+%6` temel bağ hasarı / seviye | **Bilgelik Çiyi** *(0/3)*<br>`+%12` tüm XP kazancı / seviye |
| **T2** | **Yüzey Hızı** *(0/3)*<br>`+%5` hareket hızı / seviye | **Verimli Hücre** *(0/3)*<br>`-%10` bölünme kütle maliyeti / seviye | **Geniş Çekim** *(0/3)*<br>`+%10` birleşik çekim & toplama verimi / seviye |
| **T3** | **Arınmış Zar** *(0/3)*<br>`-%6` kirlilik hasarı azaltma / seviye | **Çekirdek Kırıcı** *(0/3)*<br>`+%8` Boss Çekirdek kritik & sersemletme / seviye | **Çifte Şans** *(0/2)*<br>Koşu başına `+1` ücretsiz ödül kartı yenileme (`Reroll`) / seviye |
| **T4** *(Capstone)* | **Çığ Başlangıcı** *(0/1, T3≥1)*<br>Her dünya başında `%60` Çığ şarjı + `+0.75s` Çığ süresi | **Şok Dalga Ustası** *(0/1, T3≥1)*<br>Snap-Merge patlaması `+%30` hasar & `+%25` alan | **Sıvı Simyası** *(0/1, T3≥1)*<br>Koşuya 1 ücretsiz rastgele pasif yükseltme ile başla |

- **Unlock Rules:**
  - Tier 1 nodes are immediately unlockable when `AvailableSkillPoints >= 1`.
  - Tier 2 requires at least `1` point in that branch's Tier 1 node.
  - Tier 3 requires at least `1` point in that branch's Tier 2 node.
  - Tier 4 (Capstone) requires at least `1` point in that branch's Tier 3 node.
- **Free Respec:** `PUANLARI SIFIRLA` clears all `NodeRanks` back to `0` and refunds 100% of Skill Points immediately (no currency penalty).
- **Stat Application & Checkpoint Retry Policy *(Builder Call)*:** `MetaSkillModifiers` is computed as an immutable struct (`MetaSkillTreeRules.EvaluateModifiers(profile)`) and snapshotted once at run start (`PrepareChooseBuildState` / `BeginPreparationPhase`) onto `DropletController`, `DropletSplitSystem`, `SplitLinkCombat`, `SnapMergeBurstSystem`, `MergedFormIdentity`, `ContaminationSystem`, `AvalancheRushSystem`, `ArcHunter` (Boss crit/stagger bonus), and `MidRunRewardController` (free Reroll charges + `Sıvı Simyası` starter reward).
  - On `RunSummaryOverlay`, the `YETENEK AĞACI` modal is always editable so players can immediately spend newly earned points, **but if the player clicks World Boss Checkpoint Retry (`KONTROL NOKTASINDAN DEVAM ET` / `BOSS'U TEKRAR DENE`), the active run keeps its run-start modifier snapshot** (preventing mid-boss respec cheese or duplicate `Sıvı Simyası` starter rewards). The Skill Tree footer clearly notes `"Değişiklikler bir sonraki yeni koşuda geçerli olur"` whenever opened from a Boss Checkpoint Retry screen.

#### 4. UI Touchpoints (100% Turkish, Frosted-Glass Theme)
1. **Skill Tree Modal (`MetaSkillTreeOverlay`):**
   - Full-screen dimmed frosted-glass panel (`GUI.depth = -135`) using `GlassUiTheme`.
   - **Header:** `YETENEK AĞACI`, current `SEVİYE {Level}`, XP bar (`{currentInLevel} / {needed} XP`), and glowing `KULLANILABİLİR PUAN: {Available}` pill.
   - **Body:** 3 vertical branch columns with connecting lines between Tier 1 → Tier 2 → Tier 3 → Tier 4 nodes. Each node shows title, rank badge (`1/3`), state color (Locked grey / Available cyan / Invested emerald / Maxed gold), and click-to-upgrade when editable.
   - **Bottom Info Bar & Actions:** Hover detail description + `PUANLARI SIFIRLA` (free respec) + `KAPAT [ESC]` button.
2. **Entry Points:**
   - **Main Menu (`MainMenuCanvasController` / `MainMenuOverlay`):** Add a crisp `YETENEK AĞACI` button (with golden badge `★ {N} PUAN` when unspent points exist). Opening it temporarily hides/blocks menu play input until closed.
   - **Run Summary (`RunSummaryOverlay`):** Show a compact **XP & Level Progress strip** (`+{RunXp} XP` + progress bar + `★ SEVİYE ATLADIN! (+{N} PUAN)` badge when leveled up) and a `YETENEK AĞACI` button so players can immediately spend points before clicking `TEKRAR DENE`.
   - **Pause Menu (`PauseMenuOverlay`):** Add a read-only `YETENEK AĞACI (GÖRÜNTÜLE)` button showing active meta bonuses, with a clear note `"Yetenek puanları Ana Menü veya Koşu Sonunda harcanır"` so players cannot mid-fight respec.
3. **Mid-Run Reward Reroll Button (`MidRunRewardOverlay`):**
   - When `Çifte Şans` grants remaining rerolls (`RemainingRerolls > 0`), display a clean `↻ KARTLARI YENİLE ({remaining}) [R]` pill below the 3 prism cards that draws a fresh 3-card offer without repeating the current trio when alternatives exist.
4. **Subtle In-Run Level-Up Toast:**
   - When a kill pushes the player across a level threshold mid-run, show a non-blocking, 2.4-second golden toast pill (`★ SEVİYE {Level}!  +1 YETENEK PUANI`) near top-right/bottom-above-avalanche without pausing combat.

---

## 7. What's Left to the Builder

- Exact particle/spark effects and procedural SFX pitch choices for Wave Clear, Mini-Boss Alert, Node Upgrade, Respec, and Level-Up toast.
- Exact perimeter spawn angle math and anti-clustering jitter in `EncounterSupportDirector`.
- Exact pixel geometry & layout constants in `MetaSkillTreeOverlay` (must clamp safely on 1280×720 and 1920×1080).
- Internal helper decomposition and unit/PlayMode test structure (must add comprehensive EditMode tests for Wave/Mini-Boss rules, XP/Level curve, Skill Tree prerequisites/respec/modifiers, Reroll logic, and a PlayMode verification test).
