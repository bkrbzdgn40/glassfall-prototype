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

        private readonly List<GameObject> _spawnedZones = new List<GameObject>(4);
        private readonly List<Material> _runtimeMaterials = new List<Material>(4);
        private RaindropEventDirector _raindropDirector;
        private WindowWiperWave _wiperWave;
        private WindowFogWipeSystem _fogWipe;
        private HeadlightPrismDirector _headlightPrism;
        private AvalancheRushSystem _avalancheRush;
        private StormLightningDirector _stormLightning;

        public AvalancheRushSystem AvalancheRush => _avalancheRush;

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

            RebuildDynamicSurfaceZones(seed, playableBounds, wetness, isNeonWorld);

            if (playHandoffPulse && isNeonWorld && playableBounds != null)
            {
                CombatVfxDirector.GetOrCreate()?.PlayResonanceCompleteWave(playableBounds.bounds.center);
            }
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
            bool isNeonWorld)
        {
            ClearDynamicZones();
            if (playableBounds == null)
                return;

            Bounds b = playableBounds.bounds;
            System.Random rng = new System.Random(unchecked(seed ^ (isNeonWorld ? 0x2B94F1 : 0x51F2A3)));

            if (!isNeonWorld)
            {
                // World 1 (FOGGED_WINDOW): 1 cool ice-blue hydrophobic lane + 1 warm amber patch
                Vector2 lanePos = new Vector2(
                    Mathf.Lerp(b.min.x + 3.5f, b.max.x - 3.5f, (float)rng.NextDouble()),
                    Mathf.Lerp(b.min.y + 2.5f, b.max.y - 2.5f, (float)rng.NextDouble()));
                SpawnZone(
                    "HydrophobicLane_Dynamic",
                    SurfaceType.HydrophobicLane,
                    lanePos,
                    new Vector2(5.2f, 1.55f),
                    new Color(0.45f, 0.92f, 1f, 0.14f),
                    new Color(0.65f, 0.98f, 1f, 0.42f),
                    wetness);

                Vector2 warmPos = new Vector2(
                    b.center.x - (lanePos.x - b.center.x) * 0.7f,
                    b.center.y - (lanePos.y - b.center.y) * 0.7f);
                warmPos = new Vector2(
                    Mathf.Clamp(warmPos.x, b.min.x + 2.6f, b.max.x - 2.6f),
                    Mathf.Clamp(warmPos.y, b.min.y + 2.2f, b.max.y - 2.2f));
                SpawnZone(
                    "WarmGlassPatch_Dynamic",
                    SurfaceType.WarmPatch,
                    warmPos,
                    new Vector2(3.4f, 2.4f),
                    new Color(1f, 0.56f, 0.20f, 0.12f),
                    new Color(1f, 0.68f, 0.30f, 0.36f),
                    wetness);
            }
            else
            {
                // World 2 (NEON_WINDOW): 2 high-speed neon drift lanes (cyan + magenta) + 1 hot neon sign patch
                Vector2 cyanLane = new Vector2(
                    Mathf.Lerp(b.min.x + 4.0f, b.center.x - 1.2f, (float)rng.NextDouble()),
                    Mathf.Lerp(b.center.y + 0.8f, b.max.y - 2.2f, (float)rng.NextDouble()));
                SpawnZone(
                    "NeonHydroLane_Cyan",
                    SurfaceType.HydrophobicLane,
                    cyanLane,
                    new Vector2(5.8f, 1.65f),
                    new Color(0.18f, 0.96f, 1.15f, 0.16f),
                    new Color(0.45f, 1.25f, 1.45f, 0.48f),
                    wetness);

                Vector2 magentaLane = new Vector2(
                    Mathf.Lerp(b.center.x + 1.2f, b.max.x - 4.0f, (float)rng.NextDouble()),
                    Mathf.Lerp(b.min.y + 2.2f, b.center.y - 0.8f, (float)rng.NextDouble()));
                SpawnZone(
                    "NeonHydroLane_Magenta",
                    SurfaceType.HydrophobicLane,
                    magentaLane,
                    new Vector2(5.8f, 1.65f),
                    new Color(1.05f, 0.24f, 0.88f, 0.15f),
                    new Color(1.30f, 0.52f, 1.15f, 0.46f),
                    wetness);

                Vector2 neonHeat = new Vector2(
                    b.center.x + Mathf.Lerp(-2.5f, 2.5f, (float)rng.NextDouble()),
                    b.center.y + Mathf.Lerp(-1.8f, 1.8f, (float)rng.NextDouble()));
                SpawnZone(
                    "NeonWarmSignPatch",
                    SurfaceType.WarmPatch,
                    neonHeat,
                    new Vector2(3.8f, 2.5f),
                    new Color(1.15f, 0.34f, 0.42f, 0.14f),
                    new Color(1.35f, 0.55f, 0.35f, 0.42f),
                    wetness);
            }
        }

        private void SpawnZone(
            string zoneName,
            SurfaceType type,
            Vector2 position,
            Vector2 size,
            Color fillColor,
            Color borderColor,
            WetnessField wetness)
        {
            GameObject obj = new GameObject(zoneName);
            obj.transform.SetParent(transform, false);
            obj.transform.position = new Vector3(position.x, position.y, 0f);

            BoxCollider2D box = obj.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = size;

            SurfaceZone zone = obj.AddComponent<SurfaceZone>();
            zone.ConfigureRuntimeSurface(type, size, wetness);

            // Soft organic procedural glass-surface visual (no hard rectangle outlines)
            GameObject visualObj = new GameObject("SurfaceVisual");
            visualObj.transform.SetParent(obj.transform, false);
            visualObj.transform.localScale = new Vector3(size.x * 1.18f, size.y * 1.18f, 1f);
            SpriteRenderer sr = visualObj.AddComponent<SpriteRenderer>();
            sr.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            sr.sortingOrder = -3;

            Shader shader = Shader.Find(SurfaceZoneShaderName);
            if (shader != null)
            {
                Material mat = new Material(shader) { name = $"{zoneName}_Mat" };
                mat.SetFloat("_ZoneMode", type == SurfaceType.WarmPatch ? 1f : 0f);
                mat.SetColor("_PrimaryColor", new Color(fillColor.r, fillColor.g, fillColor.b, 1f));
                mat.SetColor("_HighlightColor", new Color(borderColor.r, borderColor.g, borderColor.b, 1f));
                mat.SetFloat("_Opacity", type == SurfaceType.WarmPatch ? 0.50f : 0.46f);
                sr.sharedMaterial = mat;
                sr.color = Color.white;
                _runtimeMaterials.Add(mat);
            }
            else
            {
                sr.color = fillColor;
            }

            _spawnedZones.Add(obj);
        }
    }
}
