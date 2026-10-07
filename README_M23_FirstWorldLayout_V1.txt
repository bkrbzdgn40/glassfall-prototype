Glassfall — M23 First World Layout V1 Patch

Changed files:
- Assets/Glassfall/Editor/GlassfallGameplayV1Setup.cs
- Assets/Glassfall/Presentation/FoggedWindowWorldBackground.cs
- Assets/Glassfall/Presentation/MicroRunOverlay.cs
- Assets/Glassfall/Presentation/WorldCameraFollow.cs
- Assets/Glassfall/Presentation/WorldCameraFollow.cs.meta

What this patch adds:
1) New setup menu:
   Tools/Glassfall/Gameplay V1/23B - Setup First World Layout V1

2) World layout pass:
- Expands NeurtalSpawnArea to 42 x 24.
- Spreads the 3 encounter spawns across a larger route.
- Moves the first Resonance objective to the first anchor.
- Adds camera follow with smoothing + world-bounds clamp.
- Fits the fogged window background to the world bounds instead of pinning it to the camera.
- Updates completion messaging to WINDOW STABILIZED.
- Adds route marker helper objects under Arena/FirstWorldRouteV1.

Recommended apply flow:
1. Extract these files into the Unity project root, overwrite when asked.
2. Open Assets/Glassfall/Scenes/Prototype.unity.
3. If your background object is missing or old, run:
   Tools/Glassfall/Gameplay V1/23 - Setup First World Background V1
4. Then run:
   Tools/Glassfall/Gameplay V1/23B - Setup First World Layout V1
5. Save scene and press Play.

Verify:
- Camera follows the droplet and clamps inside the larger world.
- Background fills the expanded world and no longer feels screen-pinned.
- Encounters happen in three separated world locations.
- Completion panel shows WINDOW STABILIZED.
