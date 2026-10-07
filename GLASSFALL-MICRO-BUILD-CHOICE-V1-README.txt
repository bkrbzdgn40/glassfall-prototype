GLASSFALL — MICRO BUILD CHOICE V1

Baseline observed in handoff:
- branch: prototype/core-gameplay-tuning-v1
- HEAD: 4924d26
- wetness-linked conductive combat already committed

This patch deliberately contains only files needed for Micro Build Choice V1.
It also repairs the incomplete Codex attempt found in the working tree:
- fixes the broken/duplicated setup-method declaration
- fixes SplitLinkCombat build namespace integration
- makes Assets/Glassfall/Gameplay/Builds trackable by Git

UNITY SETUP
===========
1. Close Unity before extracting the ZIP into the project root.
2. Re-open the project.
3. Open Assets/Glassfall/Scenes/Prototype.unity.
4. Open Window > General > Console. There must be no red compile error.
5. Use:
   Tools > Glassfall > Gameplay V1 > 4 - Setup Micro Build Choice V1
6. Click Tamam in the dialog.
7. Press Ctrl+S.
8. Press Play.
9. Choose exactly one build:
   1 = Conductive Focus
   2 = Broad Arc
   3 = Capacitor

TEST EACH BUILD IN A SEPARATE PLAY SESSION
==========================================
Conductive Focus:
- wet targets should become conductive earlier
- full conductivity should arrive sooner
- maximum wet link multiplier is stronger (2.4x)

Broad Arc:
- central link should be easier to connect
- base link damage is lower
- endpoint exclusion remains unchanged

Capacitor:
- first ~1.5 s of a valid split pair remains 1.0x
- next ~2.5 s charges toward 1.6x
- remerge / invalid split pair resets charge to 1.0x

AUTOMATED TESTS
===============
Window > General > Test Runner > EditMode > Run All
Look for MicroBuildChoiceTests.

GIT NOTE
========
The project's generic Unity .gitignore ignored every folder named Builds/.
This patch adds a narrow exception only for:
Assets/Glassfall/Gameplay/Builds/
so these runtime scripts are not silently omitted from future commits.
