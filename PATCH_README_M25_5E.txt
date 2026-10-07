GLASSFALL — M25.5E RUNTIME EVIDENCE CHECKPOINT
================================================

AUTHORITATIVE INPUT
- Built from the current Glassfall-handoff-context.zip supplied for M25.5E.
- This is a narrow patch, not a full project snapshot.
- Prototype.unity is NOT edited by hand and is NOT included.
- No gameplay tuning is changed.
- No optimization is performed without profiler evidence.

WHAT THIS PATCH ADDS
1) RuntimeEvidenceProbe
   - Development/editor-only diagnostic controls.
   - Rolling frame average + p95 frame time.
   - Main Thread and GC Allocated In Frame ProfilerRecorder sampling when those Unity markers are available.
   - Unity Profiler memory counters.
   - Run/world/encounter transition snapshots.
   - CSV + metadata output under:
       Application.persistentDataPath/M25_5E_Evidence/<capture-id>/
   - In standalone Development Build it also requests a binary Unity profiler .raw log.
   - Overlay is OFF by default so the overlay itself does not contaminate clean measurements.

2) Same-process repeat-run check
   - F10 in Editor/Development Build reloads the active scene without ending the process.
   - Each reload produces run_01, run_02, run_03... evidence.
   - Compare initial/final allocated/mono memory across runs.
   - This is developer tooling only; it is not release gameplay.

3) Focused custom Profiler markers
   - Glassfall.WetnessGrid.Decay
   - Glassfall.WetnessVisual.TextureUpdate
   - Glassfall.Merged.AttractionPhysicsQuery
   - Glassfall.FoggedBackground.CPU
   These markers change no gameplay behavior.

4) Development Build helper
   - Builds enabled Build Settings scenes.
   - Uses BuildOptions.Development + BuildOptions.ConnectWithProfiler.
   - Output for Windows:
       Builds/M25_5E/Windows/Glassfall_M25_5E.exe
   - Linux/macOS standalone targets are also handled.

APPLY
1. Extract this ZIP over:
   C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype
2. Let Unity compile.
3. Open Assets/Glassfall/Scenes/Prototype.unity.
4. Run:
   Tools > Glassfall > Gameplay V1
   > 25.5E - Apply Runtime Evidence Checkpoint
5. Ctrl+S.
6. Run all EditMode tests.

BUILD / PROFILE
1. Keep Prototype.unity saved.
2. Run:
   Tools > Glassfall > Gameplay V1
   > 25.5E - Build Development Player
3. Keep Unity Editor open if you want the player to connect to the Profiler.
4. Run the standalone build.
5. Play one normal full World 1 run with the diagnostic overlay OFF.
6. In a second pass, use F8 only if you want the human-readable diagnostic overlay.
7. Use F10 after the run to reload the scene in the SAME player process.
8. Complete 2-3 runs when checking memory/resource growth.
9. F9 can capture a manual evidence snapshot around a suspicious moment.
10. After a run:
    Tools > Glassfall > Gameplay V1
    > 25.5E - Open Evidence Folder

WHAT TO INSPECT IN UNITY PROFILER
CPU:
- Main Thread frame time.
- Glassfall.WetnessGrid.Decay
- Glassfall.WetnessVisual.TextureUpdate
- Glassfall.Merged.AttractionPhysicsQuery
- Glassfall.FoggedBackground.CPU
- Physics2D.Simulate and related Physics2D work.

MEMORY / GC:
- GC.Alloc/frame.
- Allocation spikes while MERGED attraction is active.
- Allocation spikes around encounter/reward transitions.
- run_01 -> run_02 -> run_03 total/mono memory trend.
- Runtime Texture/Material/Mesh counts if using Memory Profiler.

GPU:
- VideoBackgroundBlur.shader cost.
- WetnessTrail.shader cost.
- Transparent overdraw.
- Compare representative fogged background + wet trail + combat frames.
Custom CPU markers do NOT prove shader/GPU cost; use GPU Profiler/Frame Debugger for that.

PASS CRITERIA FOR M25.5E
This patch deliberately does not invent fixed FPS/GC budgets before hardware evidence exists.
M25.5E can be considered captured when:
- EditMode tests pass.
- Standalone Development Build succeeds.
- One full World 1 standalone run completes without regression.
- Profiler capture contains the four Glassfall markers.
- CSV/metadata evidence is produced.
- GC.Alloc/frame and the Merged attraction query have been observed, not guessed.
- A representative GPU frame has been checked for video blur / wetness overdraw.
- At least two same-process runs are compared for obvious monotonic memory growth.
- Any optimization is deferred until the evidence shows a meaningful problem.

SHORTCUTS
F8  diagnostic overlay on/off
F9  manual evidence snapshot
F10 same-process scene reload

IMPORTANT
- Overlay is intentionally OFF by default. Measuring a diagnostics UI while judging GC would be a very human way to manufacture the problem being measured.
- Binary profiler logging has overhead. Use it to locate/compare costs, not as a final shipping-performance number.
- No M26/Neon content is included.
