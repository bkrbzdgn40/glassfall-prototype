Glassfall M23 Wet Trail Calm + Smooth Patch

Purpose:
- Reduce wet trail visual dominance.
- Soften harsh pixel edges on the trail.
- Preserve existing gameplay logic.

Files updated:
- Assets/Glassfall/Presentation/WetnessVisualRenderer.cs
- Assets/Glassfall/Presentation/WetnessTrail.shader
- Assets/Glassfall/Editor/GlassfallGameplayV1Setup.cs

What changed:
1. Trail visual profile is calmer.
   - Lower base opacity.
   - Lower highlight intensity.
   - Lower fresh highlight multiplier.
   - Aging/faded layers sit further back.
2. Trail edges are smoother.
   - Shader now softly blends neighbor texels.
   - Edge alpha is eased to reduce harsh blocky borders.
3. Setup 20 now reapplies the calmer / smoother trail settings.

Apply:
1. Extract into the authoritative project root.
2. Open Unity and let scripts recompile.
3. Open Prototype.unity.
4. Run:
   Tools > Glassfall > Gameplay V1 > 20 - Setup Combat Readability Polish V1
5. Save scene and test in Play Mode.

Expected result:
- Fresh trail still readable.
- Old trail is less loud.
- Trail edges look softer / smoother.
- Combat objects regain visual priority over historical trail marks.
