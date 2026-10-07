Glassfall M23 — Dirty Glass Visual Polish

Scope: presentation only. Gameplay/collision/spawn/AI logic is untouched.

Changes:
- Added DirtyGlassPatchSoft.png derived from the existing DirtyGlassPatch.
- Strongly desaturated and cooled the landmark art.
- Softened RGB/alpha edges and forces Bilinear filtering for this landmark-only asset.
- Reduced authored landmark opacity from roughly 0.15–0.22 to 0.075–0.12.
- Slightly enlarged the landmark silhouettes so they read as surface smears rather than pickup-sized objects.
- Moved landmark sorting order from -4 to -12 so player/enemy/link/trail remain clearly above them.
- Existing DirtyGlassPatch.png remains unchanged for the older SurfaceZone/gameplay presentation.
- Setup 23B stays deterministic/idempotent and now uses DirtyGlassPatchSoft.png for FirstWorldSurfaceV1/DirtyGlassLandmarks.

Apply:
1. Extract this ZIP over the authoritative Unity project root.
2. Open Prototype.unity and wait for import/compile.
3. Run: Tools > Glassfall > Gameplay V1 > 23B - Setup First World Layout V1
4. Save the scene.
5. Verify in Play Mode.

Expected visual result:
- Dirty glass should feel like faint residue/smears on the window.
- No landmark should read like a collectible, fragment, objective or solid object.
- Player, Arc Hunter, link and wet trail remain visually dominant.

Runtime Play Mode was not executed in this environment.
