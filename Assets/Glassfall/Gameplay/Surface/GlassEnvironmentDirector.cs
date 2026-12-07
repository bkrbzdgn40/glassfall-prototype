using System.Collections.Generic;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    [DisallowMultipleComponent]
    public sealed class GlassEnvironmentDirector : MonoBehaviour
    {
        private const string SurfaceZoneShaderName = "Glassfall/GlassSurfaceZone";

        private readonly List<GameObject> _spawnedZones = new List<GameObject>(8);
        private readonly List<Material> _runtimeMaterials = new List<Material>(8);
        private ContaminationSystem _contamination;
        private RaindropEventDirector _raindropDirector;
        private WindowWiperWave _wiperWave;
        private WindowFogWipeSystem _fogWipe;
        private HeadlightPrismDirector _headlightPrism;
        private AvalancheRushSystem _avalancheRush;
        private StormLightningDirector _stormLightning;
        private DynamicGlassEventDirector _dynamicGlassEvents;

        public AvalancheRushSystem AvalancheRush => _avalancheRush;
        public DynamicGlassEventDirector DynamicGlassEvents => _dynamicGlassEvents;

        public void InitializeForRun(
            int runSeed,
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkSystem link,
            SplitLinkCombat combat,
            WetnessField wetness,
            ContaminationSystem contamination,
            Collider2D playableBounds)
        {
            _contamination = contamination;
            if (_raindropDirector == null)
                _raindropDirector = gameObject.AddComponent<RaindropEventDirector>();
            _raindropDirector.Configure(run, split, link, combat, wetness, contamination, playableBounds);
            _raindropDirector.ClearAll();

            if (_fogWipe == null)
                _fogWipe = gameObject.AddComponent<WindowFogWipeSystem>();
            _fogWipe.Configure(run, split, playableBounds);

            if (_avalancheRush == null)
                _avalancheRush = gameObject.AddComponent<AvalancheRushSystem>();
            _avalancheRush.Configure(run, split, combat, wetness, contamination, _fogWipe);

            if (_wiperWave == null)
                _wiperWave = gameObject.AddComponent<WindowWiperWave>();
            _wiperWave.Configure(run, split, wetness, playableBounds, combat, contamination, _fogWipe);
            _wiperWave.ResetWave();

            if (_headlightPrism == null)
                _headlightPrism = gameObject.AddComponent<HeadlightPrismDirector>();
            _headlightPrism.Configure(run, split, combat, wetness, _fogWipe, playableBounds);
            _headlightPrism.ResetEvent();

            if (_stormLightning == null)
                _stormLightning = gameObject.AddComponent<StormLightningDirector>();
            _stormLightning.Configure(run, split, combat, wetness, contamination, _fogWipe, playableBounds);
            _stormLightning.SetStormWorldActive(false);

            if (_dynamicGlassEvents == null)
                _dynamicGlassEvents = gameObject.AddComponent<DynamicGlassEventDirector>();
            EncounterSupportDirector support = run != null ? run.GetComponent<EncounterSupportDirector>() : GetComponent<EncounterSupportDirector>();
            ArcHunter hunter = run != null ? run.ActiveArcHunter : FindAnyObjectByType<ArcHunter>();
            _dynamicGlassEvents.Configure(run, split, link, combat, support, hunter, _avalancheRush, playableBounds);
            _dynamicGlassEvents.ResetForNewRun();

            WireSynergyEvents();

            ApplyWorldTheme(0, runSeed, playableBounds, wetness, playHandoffPulse: false);
        }

        private void WireSynergyEvents()
        {
            if (_fogWipe != null)
            {
                _fogWipe.FogWiped -= HandleFogWiped;
                _fogWipe.FogWiped += HandleFogWiped;
            }
            if (_wiperWave != null)
            {
                _wiperWave.WaveBeadScooped -= HandleWaveBeadScooped;
                _wiperWave.WaveBeadScooped += HandleWaveBeadScooped;
            }
            if (_headlightPrism != null)
            {
                _headlightPrism.PrismBeamRefracted -= HandlePrismRefracted;
                _headlightPrism.PrismBeamRefracted += HandlePrismRefracted;
            }
            if (_stormLightning != null)
            {
                _stormLightning.LightningStruckEnemies -= HandleStormLightningHit;
                _stormLightning.LightningStruckEnemies += HandleStormLightningHit;
            }
        }

        private void HandleStormLightningHit(int enemiesHit)
        {
            _avalancheRush?.AddCharge(0.22f * enemiesHit);
            RunSummaryOverlay.RecordStormStrike(enemiesHit);
        }

        private void HandleFogWiped(float wipedAmount)
        {
            _avalancheRush?.AddCharge(wipedAmount * 0.0022f);
        }

        private void HandleWaveBeadScooped(Vector2 _)
        {
            _avalancheRush?.AddCharge(0.16f);
            RunSummaryOverlay.RecordWaveBeadScooped();
        }

        private void HandlePrismRefracted(int enemiesHit)
        {
            _avalancheRush?.AddCharge(0.30f + enemiesHit * 0.10f);
            RunSummaryOverlay.RecordPrismRefracted();
        }

        public void ApplyWorldTheme(
            int worldSegmentIndex,
            int seed,
            Collider2D playableBounds,
            WetnessField wetness,
            bool playHandoffPulse = true)
        {
            bool isNeonWorld = worldSegmentIndex >= 1;
            bool isStormWorld = worldSegmentIndex >= 2;
            _raindropDirector?.SetNeonWorldPacing(isNeonWorld);
            _wiperWave?.SetNeonWorldPacing(isNeonWorld);
            _headlightPrism?.SetWorldPacing(isNeonWorld);
            _fogWipe?.SetWorldStyle(isNeonWorld);
            _stormLightning?.SetStormWorldActive(isStormWorld);
            _raindropDirector?.ClearAll();
            _wiperWave?.ResetWave();
            _headlightPrism?.ResetEvent();
            _dynamicGlassEvents?.ResetForNewEncounter();

            RebuildDynamicSurfaceZones(seed, playableBounds, wetness, worldSegmentIndex);

            if (playHandoffPulse && isNeonWorld && playableBounds != null)
            {
                CombatVfxDirector.GetOrCreate()?.PlayResonanceCompleteWave(playableBounds.bounds.center);
            }
        }

        public void SpawnBonusSpeedLane(
            Collider2D playableBounds,
            WetnessField wetness,
            int seed)
        {
            if (playableBounds == null)
                return;

            Bounds b = playableBounds.bounds;
            System.Random rng = new System.Random(unchecked(seed * 265443576 ^ 0x4A91));
            float angleDeg = rng.Next(-28, 29);
            float offsetX = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Max(1.5f, b.extents.x * 0.42f);
            float offsetY = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Max(1.2f, b.extents.y * 0.36f);
            Vector2 pos = new Vector2(b.center.x + offsetX, b.center.y + offsetY);

            SurfaceZoneLayoutSpec spec = new SurfaceZoneLayoutSpec(
                name: $"PrismSurge_SpeedLane_{_spawnedZones.Count}",
                surfaceType: SurfaceType.HydrophobicLane,
                position: pos,
                size: new Vector2(4.4f, 1.55f),
                rotationDegrees: angleDeg,
                shapeVariant: SurfaceShapeVariant.CurvedRibbon,
                shapeSeed: (float)(rng.NextDouble() * 100.0),
                primaryColor: new Color(0.28f, 0.92f, 1f, 1f),
                highlightColor: new Color(0.84f, 0.98f, 1f, 1f));
            SpawnZone(spec, wetness);
        }

        public void ClearDynamicZones()
        {
            for (int i = 0; i < _spawnedZones.Count; i++)
            {
                if (_spawnedZones[i] != null)
                {
                    if (Application.isPlaying)
                        Destroy(_spawnedZones[i]);
                    else
                        DestroyImmediate(_spawnedZones[i]);
                }
            }
            _spawnedZones.Clear();

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                {
                    if (Application.isPlaying)
                        Destroy(_runtimeMaterials[i]);
                    else
                        DestroyImmediate(_runtimeMaterials[i]);
                }
            }
            _runtimeMaterials.Clear();
        }

        private void OnDestroy()
        {
            if (_fogWipe != null)
                _fogWipe.FogWiped -= HandleFogWiped;
            if (_wiperWave != null)
                _wiperWave.WaveBeadScooped -= HandleWaveBeadScooped;
            if (_headlightPrism != null)
                _headlightPrism.PrismBeamRefracted -= HandlePrismRefracted;
            if (_stormLightning != null)
                _stormLightning.LightningStruckEnemies -= HandleStormLightningHit;

            ClearDynamicZones();
        }

        private void RebuildDynamicSurfaceZones(
            int seed,
            Collider2D playableBounds,
            WetnessField wetness,
            int worldSegmentIndex)
        {
            ClearDynamicZones();
            DisableStaticCenterDirtyPatch();

            if (playableBounds == null)
                return;

            SurfaceZoneLayoutSpec[] layout = SurfaceZoneLayoutRules.GenerateWorldLayout(
                seed,
                playableBounds.bounds,
                worldSegmentIndex);

            for (int i = 0; i < layout.Length; i++)
                SpawnZone(layout[i], wetness);
        }

        private void DisableStaticCenterDirtyPatch()
        {
            SurfaceZone[] sceneZones = FindObjectsByType<SurfaceZone>();
            for (int i = 0; i < sceneZones.Length; i++)
            {
                SurfaceZone z = sceneZones[i];
                if (z == null || z.transform.IsChildOf(transform))
                    continue;
                if (z.SurfaceType == SurfaceType.DirtyGlass &&
                    string.Equals(z.gameObject.name, "DirtyPatch", System.StringComparison.Ordinal))
                {
                    z.gameObject.SetActive(false);
                }
            }
        }

        private void SpawnZone(SurfaceZoneLayoutSpec spec, WetnessField wetness)
        {
            GameObject obj = new GameObject(spec.Name);
            obj.transform.SetParent(transform, false);
            obj.transform.position = new Vector3(spec.Position.x, spec.Position.y, 0f);
            obj.transform.rotation = Quaternion.Euler(0f, 0f, spec.RotationDegrees);

            BoxCollider2D box = obj.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = spec.Size;

            SurfaceZone zone = obj.AddComponent<SurfaceZone>();
            zone.ConfigureRuntimeSurface(spec.SurfaceType, spec.Size, wetness);
            zone.BindContaminationSystem(_contamination);

            // Crisp diegetic procedural glass-surface visual (aspect-corrected SDF, varied shapes, zero text labels)
            GameObject visualObj = new GameObject("SurfaceVisual");
            visualObj.transform.SetParent(obj.transform, false);
            visualObj.transform.localScale = new Vector3(spec.Size.x * 1.12f, spec.Size.y * 1.12f, 1f);
            SpriteRenderer sr = visualObj.AddComponent<SpriteRenderer>();
            sr.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            sr.sortingOrder = -3;

            Shader shader = Shader.Find(SurfaceZoneShaderName);
            if (shader != null)
            {
                Material mat = new Material(shader) { name = $"{spec.Name}_Mat" };
                float mode = spec.SurfaceType == SurfaceType.WarmPatch
                    ? 1f
                    : spec.SurfaceType == SurfaceType.DirtyGlass
                        ? 2f
                        : 0f;
                mat.SetFloat("_ZoneMode", mode);
                mat.SetFloat("_ShapeVariant", (float)spec.ShapeVariant);
                mat.SetFloat("_ShapeSeed", spec.ShapeSeed);
                mat.SetFloat("_Aspect", spec.Size.x / Mathf.Max(0.2f, spec.Size.y));
                mat.SetColor("_PrimaryColor", new Color(spec.PrimaryColor.r, spec.PrimaryColor.g, spec.PrimaryColor.b, 1f));
                mat.SetColor("_HighlightColor", new Color(spec.HighlightColor.r, spec.HighlightColor.g, spec.HighlightColor.b, 1f));
                mat.SetFloat("_Opacity", spec.SurfaceType == SurfaceType.DirtyGlass ? 0.88f : 0.84f);
                mat.SetFloat("_ActiveBoost", 0f);
                sr.sharedMaterial = mat;
                sr.color = Color.white;
                zone.BindReactiveMaterial(mat);
                _runtimeMaterials.Add(mat);
            }
            else
            {
                sr.color = spec.PrimaryColor;
            }

            _spawnedZones.Add(obj);
        }
    }
}
