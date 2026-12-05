<div align="center">

<img src="Assets/Glassfall/Art/UI/MainMenuKeyArt.jpg" alt="Glassfall Key Art" width="100%" />

# GLASSFALL

**A rain-slicked 2D top-down Unity action-roguelike about surface tension, mirrored split-link combat, and three-part World Boss encounters.**

[![Unity](https://img.shields.io/badge/Unity-6000.6.1f1-000000?style=for-the-badge&logo=unity&logoColor=white)](https://unity.com/)
[![URP 2D](https://img.shields.io/badge/Render%20Pipeline-URP%202D-1E90FF?style=for-the-badge)](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@latest)
[![C#](https://img.shields.io/badge/C%23-.NET-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![Tests](https://img.shields.io/badge/Tests-201%20EditMode%20%C2%B7%205%20PlayMode-22C55E?style=for-the-badge)](#running-tests)
[![UI](https://img.shields.io/badge/UI-T%C3%BCrk%C3%A7e-06B6D4?style=for-the-badge)](#controls)

</div>

---

## Overview

In **Glassfall**, you play as a living water droplet racing across stormy, neon-lit glass panes. Harvest neutral droplets to build **mass**, split into **Primary & Mirror** droplets connected by an electrified **Split Link**, paint conductive wet routes across the glass, surf windshield wiper waves, and unleash **Avalanche Rush** (*Çığ Akışı*) to shatter threats before **Contamination** consumes you.

Every run spans **3 distinct worlds (9 seeded encounters)** culminating in handcrafted **World Boss** encounters featuring an 8-stage cinematic entrance, readable fair-fight tells, weak-point & stagger systems, Phase 2 arena breaks with cover pillars, desperation interrupts, and piece-by-piece destruction.

---

## Worlds & World Bosses

<table>
  <tr>
    <td align="center" width="33%">
      <img src="Assets/Glassfall/Resources/Bosses/Boss1_FogWarden.png" alt="Buğu Koruyucusu" width="150" /><br />
      <strong>World 1 · Buğulu Pencere</strong><br />
      <sub><code>FOGGED_WINDOW</code></sub><br /><br />
      <strong>BUĞU KORUYUCUSU</strong><br />
      <sub>1200 HP · Frost Slam, Crescent Sweep &amp; Ice Shards</sub>
    </td>
    <td align="center" width="33%">
      <img src="Assets/Glassfall/Resources/Bosses/Boss2_NeonSovereign.png" alt="Neon Hükümdarı" width="150" /><br />
      <strong>World 2 · Neon Pencere</strong><br />
      <sub><code>NEON_WINDOW</code></sub><br /><br />
      <strong>NEON HÜKÜMDARI</strong><br />
      <sub>1550 HP · Prism Dash, Cross-Laser Grid &amp; Neon Barrage</sub>
    </td>
    <td align="center" width="33%">
      <img src="Assets/Glassfall/Resources/Bosses/Boss3_StormApex.png" alt="Fırtına Çekirdeği" width="150" /><br />
      <strong>World 3 · Fırtına Penceresi</strong><br />
      <sub><code>STORM_WINDOW</code></sub><br /><br />
      <strong>FIRTINA ÇEKİRDEĞİ</strong><br />
      <sub>1950 HP · Thunder Charge, Singularity Ring &amp; Storm Meteors</sub>
    </td>
  </tr>
</table>

### Three-Part World Boss Design
- **Part 1 — 8-Stage Cinematic Entrance:** Arena Seal (*No Way Back*) → Sub-bass Build-Up & loose dust → Bottom-to-top URP shader reveal → Slamming Name Card → Segmented Boss Bar fill → 44.1 kHz per-world war-drum boss music → Heavy advancing footsteps → Climactic Roar & shockwave. *(Skippable with `Enter` / `Space`.)*
- **Part 2 — Fair Combat Rules:** Distinct limb/crown/core wind-up tells, ground danger rails & converging meteor shadows, **Armor (`0.40x`) vs. Core Crit (`1.50x`) vs. Stagger Crit (`1.85x`)** hit zones, Stagger Break meter, Punish Windows, and Clutch Dodge bonuses.
- **Part 3 — Climactic Finale:** **50% HP Phase 2 Transition** (metallic `BAĞIŞIK` shield, shattering floor cracks, spawning solid **Cover Pillars**, sweeping **Core Beam** blocked by cover, saved **Phase 2 Checkpoint**), **22% HP Desperation Charge** interrupt, last-20% player mercy, slow-mo/hit-freeze **Piece-by-Piece Death** where the core goes out last, and **Core Relic** celebration.

---

## Core Systems & Roster

### Core Resonances & Upgrades
Choose 1 of **3 Core Resonances** at run start and layer **13 mid-run upgrades** (including build synergies and signature behaviors like **Hidro-Çarpışma**, **Ark Sıçraması**, and **Gelgit Tepkimesi**):

| Resonance | Fantasy | Signature Strength |
| :--- | :--- | :--- |
| **İletken Odak** *(Conductive Focus)* | Paint wet routes, melt soaked targets | `2.4x` wet link conductivity & earlier threshold |
| **Geniş Ark** *(Broad Arc)* | Forgiving wide-band crowd control | Expanded cutting halo & `+15%` World Boss burst bonus |
| **Kapasitör** *(Capacitor)* | High-risk sustained split overcharge | Scales up to `1.6x` DPS & discharges on **Snap-Merge** shockwaves |

### Living Window Ecology
- **Wet Trails & Fog Wiping:** Moving deposits a GPU wetness field that boosts conductivity and wipes condensation off the glass.
- **Dynamic Window Events:** Windshield **Wiper Waves** push scoopable beads, **Headlight Prisms** refract beams through your droplet, and **Storm Lightning** strikes soaked zones in World 3.
- **Avalanche Rush (*Çığ Akışı*):** Fill Surface Tension to `100%` to surge as a shielded hydro-comet, plowing through enemies with combo bursts.

### Supporting Enemies

<table>
  <tr>
    <td align="center" width="33%">
      <img src="Assets/Glassfall/Resources/Enemies/Enemy_GlassStalker.png" alt="Glass Stalker" width="76" /><br />
      <strong>Ark Avcısı</strong><br />
      <sub>Chase, Strafe &amp; Wet-Route Pressure</sub>
    </td>
    <td align="center" width="33%">
      <img src="Assets/Glassfall/Resources/Enemies/Enemy_HeatDryer.png" alt="Heat Dryer" width="76" /><br />
      <strong>Isı Kurutucu</strong><br />
      <sub>Evaporates wet trails &amp; creates heat zones</sub>
    </td>
    <td align="center" width="33%">
      <img src="Assets/Glassfall/Resources/Enemies/Enemy_SparkMite.png" alt="Spark Mite" width="76" /><br />
      <strong>Kıvılcım Böceği</strong><br />
      <sub>Fast swarmers cleared via Broad Arc &amp; Snap-Merge</sub>
    </td>
  </tr>
</table>

---

## Controls

| Input | Action |
| :--- | :--- |
| `W A S D` / `Arrow Keys` | Move droplet *(opposite polarity mirrors while split)* |
| `Space` / `Left Click` | **Split** into twin droplets · Press again while split for **Manual Snap-Recall** |
| `Shift` / `Right Click` | Trigger **Avalanche Rush** (*Çığ Akışı*) at `100%` Surface Tension |
| `1` / `2` / `3` or Click | Select Core Resonance & Mid-Run Upgrade prism cards |
| `ESC` | Pause Menu, audio sliders, active build & upgrade showcase |
| `Enter` | Skip World Boss entrance cinematic *(after `0.30s`)* |
| `R` | Quick-restart run *(locked during active World Boss fights)* |

---

## Technical Highlights & Structure

- **Priority `TimeScaleArbiter`:** Layered time-scale arbitration (`Hitstop < BossDeathSlowMo < BossDeathFreeze < ModalReward < RunSummary < Pause`) prevents pause/reward/death soft-locks.
- **Custom URP 2D HLSL Shaders:** `WaterDroplet`, `SplitLinkArc`, `WetnessTrail`, `WindowCondensationFog`, `GlassEntityCore`, `GlassSurfaceZone`, `VideoBackgroundBlur`, and `BossRevealSprite`.
- **Procedural 44.1 kHz Boss Audio & Voice Pool:** Runtime-synthesized boss war-drums, roars, impacts, and stings paired with a 4-channel SFX voice pool so simultaneous pitched effects never clip or detune each other.
- **Performance & Lifecycle Hygiene:** Zero-GC pre-allocated `Physics2D.OverlapCircle` buffers, cached scene lookups & HUD strings, 9-slot 3-world seeded encounter planning with per-world neutral droplet budget replenishment, and `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` static resets.

```text
Assets/Glassfall/
├── Art/            # Looping world video backgrounds, sprites & frosted UI assets
├── Audio/          # Rain ambient loop & combat/UI sound effects
├── Gameplay/
│   ├── Builds/     # Core Resonance choice & build tuning
│   ├── Combat/     # ArcHunter, BossFairFightRules, SplitLinkCombat, SnapMergeBurst, MassShear
│   ├── Droplet/    # DropletController, Split/Merge, MergedFormIdentity, NeutralDropletSpawner
│   ├── Encounter/  # ResonanceNode & support wave directors
│   ├── Link/       # Split link geometry & tension physics
│   ├── Rewards/    # 13 mid-run rewards, synergies & modal controller
│   ├── Run/        # MicroRunController, ContaminationSystem, SeededEncounterPlan, TimeScaleArbiter
│   ├── Surface/    # AvalancheRush, WiperWave, HeadlightPrism, StormLightning, FogWipe
│   └── Wetness/    # Real-time wetness grid & trail deposition
├── Input/          # Unity New Input System adapter
├── Presentation/   # BossEncounterDirector, WorldBossCrownVisual, procedural audio, URP shaders & UI
├── Resources/      # 32-bit pixel-art Boss & Enemy sprites + GlassfallAudioBank
├── Scenes/         # Prototype.unity
└── Tests/
    ├── Editor/     # 201 EditMode unit tests
    └── PlayMode/   # 5 PlayMode integration & smoke tests
```

---

## Getting Started

### Requirements
- **Unity `6000.6.1f1`**
- Universal Render Pipeline (URP 2D)
- Unity Input System package

### Open & Play
1. Clone the repository and add it in **Unity Hub**.
2. Open the project with **Unity `6000.6.1f1`**.
3. Open `Assets/Glassfall/Scenes/Prototype.unity`.
4. Press **Play**.

---

## Running Tests

Run the full automated **EditMode (`201` tests)** and **PlayMode (`5` tests)** suites from the Unity Test Runner window or via CLI:

```powershell
# EditMode Suite (201 tests)
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults editmode-results.xml

# PlayMode Suite (Boss Entrance, Fair Fight, Finale & Multi-World Smoke Tests)
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testFilter "BossEntrancePlayModeTests;BossFairFightPlayModeTests;BossFinalePlayModeTests;MultiWorldSmokeTests" -testResults playmode-results.xml
```

---

## Public Source Scope

This public repository contains the complete Unity source project (`Assets`, `Packages`, `ProjectSettings`, and solution files). Generated Unity folders (`Library`, `Temp`, `Logs`, `Builds`) and local development scratch notes or recovery snapshots are intentionally excluded.
