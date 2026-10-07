Glassfall M23 Background Restore + Polish Patch

What was wrong in the supplied ZIP:
1. FoggedWindowWorldLoop.mp4 was missing from Assets/Glassfall/Art/Backgrounds.
   Only the .meta file existed.
   Result: Setup 23 could not reliably bind a VideoClip, and the main world background disappeared.
2. Setup 23 / FoggedWindowWorldBackground had video playback disabled.
   Result: even when the system existed, the animated world layer was effectively removed.
3. Background tuning overcorrected toward static overlays.
   Result: the blur/glass layers remained, but the world itself was too weak or absent.

What this patch does:
- Restores FoggedWindowWorldLoop.mp4 into the project.
- Re-enables video playback in FoggedWindowWorldBackground.
- Re-enables VideoPlayer in Setup 23.
- Tunes M23 background values so the world is visible again, while still keeping blur/fog/streak readability.

Apply:
1. Extract this patch into the authoritative project root.
2. Open Unity and let import finish.
3. Open Prototype.unity.
4. Run Tools > Glassfall > Gameplay V1 > 23 - Setup First World Background V1.
5. Save scene and test in Play Mode.
