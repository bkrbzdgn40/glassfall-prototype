GLASSFALL - SUBTLE CAMERA FEEDBACK V1 PATCH

Target project root:
C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype

Base snapshot reviewed:
branch: prototype/core-gameplay-tuning-v1
HEAD: c7404ef

PURPOSE
-------
Completes the partially-created Subtle Camera Feedback V1 implementation.
The patch is presentation-only. It does not change movement, mass, split,
re-merge, wetness, surfaces, audio, or scene YAML.

FILES
-----
Assets/Glassfall/Presentation/CameraFeedbackTarget.cs
Assets/Glassfall/Presentation/CameraFeedbackTarget.cs.meta
Assets/Glassfall/Presentation/DropletCameraFeedback.cs
Assets/Glassfall/Presentation/DropletCameraFeedback.cs.meta
Assets/Glassfall/Tests/Editor/CameraFeedbackTests.cs
Assets/Glassfall/Tests/Editor/CameraFeedbackTests.cs.meta

SAFE INSTALL
------------
1. Close Play Mode in Unity.
2. Extract this ZIP directly over:
   C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype
3. Allow file overwrite for the two camera .cs/.meta files if Windows asks.
   They are the unfinished camera files already present in the supplied snapshot.
4. This patch does NOT contain Prototype.unity or zip.ps1, so those user changes
   are not overwritten.
5. Return to Unity and wait for script import/compile.

UNITY WIRING
------------
A) Main Camera
1. In Hierarchy select: Main Camera
2. Add Component -> Camera Feedback Target
3. Keep initial values:
   Collect Amplitude: 0.025
   Collect Duration:  0.08
   Split Amplitude:   0.045
   Split Duration:    0.13
   Remerge Amplitude: 0.060
   Remerge Duration:  0.16
   Max Combined Amplitude: 0.075

B) Droplet root
1. Select the ROOT Droplet GameObject, not VisualRoot.
2. Add Component -> Droplet Camera Feedback
3. Drag Main Camera into the Target field.
   Leaving it empty also allows Camera.main auto-resolution, but explicit wiring
   is easier to inspect and safer for the prototype scene.
4. Do NOT add Droplet Camera Feedback manually to the runtime mirror.

BEHAVIOR
--------
- Neutral collect: very small impulse, slightly stronger for larger consumed mass.
- Successful split: one stronger short impulse.
- Failed split: no event, therefore no camera impulse.
- Re-merge: one slightly stronger/tok impulse.
- Mirror collect works because the cloned Droplet listens to its own merge event.
- Split/re-merge do not duplicate because only the primary split system emits
  those logical events.
- Camera randomness uses local System.Random; gameplay RNG is untouched.
- Only one camera feedback state exists. New events restart the bounded state,
  so coroutine stacks and unbounded accumulation are avoided.
- LateUpdate removes only the previously-applied presentation offset before
  adding the next one. This prevents permanent camera drift and remains friendly
  to a future camera-follow system that moves the camera earlier in the frame.
- Disable/destroy restores the camera's canonical position.

TESTS ADDED
-----------
CameraFeedbackTests verifies:
- impulse envelope starts at zero and ends at zero,
- envelope remains bounded,
- larger collect mass produces stronger but capped feedback,
- negative/oversized amplitudes are clamped safely.

MANUAL RUNTIME TEST
-------------------
1. Collect a small neutral: micro response should be visible but subtle.
2. Collect a large neutral: slightly stronger than a small collect.
3. Collect many droplets quickly: no growing/drifting shake.
4. Successful split: exactly one short response.
5. Try a split where safe spawn fails: no response.
6. Re-merge: exactly one response, stronger than collect.
7. While split, collect with the Mirror: collect response should still work.
8. Play for 1-2 minutes: Main Camera should return to its original position.
9. Window -> General -> Test Runner -> EditMode -> Run All.

PASS TARGET
-----------
Feedback should be felt more than consciously noticed. If it looks like screen
shake, reduce amplitudes rather than increasing duration.

NOT INCLUDED
------------
- Cinemachine dependency
- zoom/FOV pulse
- camera rotation
- hitstop / Time.timeScale
- movement shake
- scene YAML changes
- any gameplay changes
