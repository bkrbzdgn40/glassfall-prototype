GLASSFALL — M25.5C COMBAT FEEDBACK LOCK PATCH
================================================

AUTHORITATIVE INPUT
- Built only from the Glassfall-handoff-context.zip supplied for this turn.
- No scene YAML was manually edited.
- No M26 / Neon content is included.

SCOPE
1) SplitLinkCombat remains the single source of truth for applied link output.
   - Adds IsApplyingLinkDamage.
   - CONDUCTION presentation now gates on this authoritative runtime state.
   - No duplicate DPS/damage formula was added.

2) ArcHunter feedback references are explicitly wired by the M25.5C setup menu.
   - ArcHunterVisual -> MicroBuildChoiceController
   - ArcHunterVisual -> SplitLinkCombat
   Runtime FindAnyObjectByType fallback remains only as a fallback.

3) Subtle enemy health readability.
   - Adds ArcHunterHealthReadability.
   - Uses ArcHunter.Health01 only.
   - Creates a small 270-degree runtime depletion arc outside the existing
     combat-state ring.
   - Hidden at full health and on defeat.
   - Existing body degradation feedback remains.
   - This is presentation only; it does not alter health or damage.

4) Regression tests.
   - Applied output is zero without a real link hit.
   - Applied output reports the authoritative value during a hit.
   - ArcHunter Health01 follows damage and reset.

INSTALL
- Extract this ZIP into the Unity project root, overwriting matching files.
- Open Assets/Glassfall/Scenes/Prototype.unity.
- Wait for Unity compilation to finish.
- Run:
  Tools > Glassfall > Gameplay V1 > 25.5C - Apply Combat Feedback Lock
- Save the scene with Ctrl+S.

TEST
1) Window > General > Test Runner > EditMode > Run All.
2) Play Mode smoke:
   - Start each of Conductive Focus, Broad Arc and Capacitor in separate runs.
   - Link misses enemy: no CONDUCTION label.
   - Link touches enemy: CONDUCTION x.x/s appears, is smoothed, then fades.
   - Wet/conductive contact should visibly raise the displayed output when the
     real combat math raises it.
   - Once Arc Hunter is damaged, a thin secondary health arc appears and shrinks
     as health is removed.
   - Existing telegraph / commit / hit ring readability must remain intact.
   - Encounter clear, rewards and WINDOW STABILIZED must still work.
   - Console should remain free of exceptions.

PASS CLAIM
- This package was statically inspected and packaged here.
- Unity Editor / Play Mode was NOT executed here, so runtime PASS is not claimed.
