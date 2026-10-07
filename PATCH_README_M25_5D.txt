GLASSFALL — M25.5D COMBAT AUDIO VOCABULARY PATCH
==================================================

AUTHORITATIVE INPUT
- Built from the Glassfall-handoff-context.zip supplied for M25.5D.
- This is a narrow patch, not a full project snapshot.
- Prototype.unity is NOT edited by hand and is NOT included.

PURPOSE
- Establish the combat/audio vocabulary and real runtime wiring before M26.
- The included WAV files are locally synthesized PROVISIONAL assets.
- They are not intended as final production sound design and contain no third-party source audio.

FILES / BEHAVIOR
- CombatAudioFeedback.cs
  - Reads existing authoritative runtime states; it does not own gameplay.
  - Conduction uses SplitLinkCombat.IsApplyingLinkDamage as the gate.
  - Conduction is ONE looping AudioSource, not per-damage-tick PlayOneShot spam.
  - Conductivity modulates loop volume/pitch.
  - Arc Hunter Telegraph and Commit are triggered only on combat-state transitions.
  - Contamination hit / cleanse use existing presentation pulses with debounce.
  - Reward selection uses MidRunRewardController.SelectedAtUnscaledTime.
  - Encounter clear uses MicroRunController.IsEncounterCompletionBeat.
  - Final WINDOW STABILIZED uses MicroRunController.IsComplete.
  - Final completion suppresses the normal encounter-clear cue for that transition.

- 8 provisional mono 44.1 kHz WAV files:
  link_conduction_loop.wav
  hunter_telegraph.wav
  hunter_commit.wav
  contamination_hit.wav
  cleanse_resonance.wav
  encounter_clear.wav
  reward_select.wav
  window_stabilized.wav

APPLY
1. Extract this ZIP over the Unity project root:
   C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype
2. Let Unity finish compiling/importing.
3. Open Assets/Glassfall/Scenes/Prototype.unity.
4. Run:
   Tools > Glassfall > Gameplay V1 > 25.5D - Apply Combat Audio Vocabulary
5. Ctrl+S.

SMOKE TEST
- Run EditMode tests first.
- Play a full World 1 run.
- Link not touching enemy: conduction loop must be silent.
- Link applying damage: conduction fades in.
- Higher conductivity: conduction should become slightly brighter/louder.
- Contact ends: conduction fades out; it must not click/spam each damage tick.
- Arc Hunter entering Telegraph: one warning cue.
- Arc Hunter entering CommitAttack: one attack cue.
- Contamination gain: one dirty impact cue; no rapid tick spam.
- Actual cleanse: one clean resonance cue.
- Reward chosen while gameplay is frozen: reward-select cue should still play.
- First/second encounter clear: encounter-clear cue.
- Final encounter: WINDOW STABILIZED cue, without stacking the normal encounter-clear cue.
- Existing collect/split/remerge audio must remain unchanged.
- No NullReferenceException / MissingReferenceException / audio-related Console errors.

IMPORTANT
- No M26/Neon code is added.
- No gameplay tuning is changed.
- No AudioMixer/framework is introduced.
- No claim of Play Mode PASS is made by this package.
- Replace provisional WAVs later with production assets while keeping the same clip slots/wiring.
