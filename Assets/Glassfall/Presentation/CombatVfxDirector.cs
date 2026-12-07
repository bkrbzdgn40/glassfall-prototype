using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CombatVfxDirector : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int RingSegments = 36;
        private const int MaxActiveShards = 96;
        private const int MaxActivePuffs = 48;

        private static CombatVfxDirector _instance;
        private static Sprite _softPuffSprite;
        private static Sprite _glassShardSprite;
        private static Sprite _starGlintSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        private readonly List<ShardParticle> _shards = new List<ShardParticle>(64);
        private readonly List<RingPulse> _rings = new List<RingPulse>(12);
        private readonly List<ConvergeMote> _convergeMotes = new List<ConvergeMote>(24);
        private readonly List<MassOrb> _massOrbs = new List<MassOrb>(24);
        private readonly List<GhostTrail> _ghosts = new List<GhostTrail>(16);
        private readonly List<VaporPuff> _puffs = new List<VaporPuff>(32);
        private readonly List<ElectricArc> _arcs = new List<ElectricArc>(12);
        private readonly Stack<SpriteRenderer> _spritePool = new Stack<SpriteRenderer>(64);
        private readonly Stack<LineRenderer> _linePool = new Stack<LineRenderer>(24);
        private static readonly Vector2[] RingUnitCircle = BuildRingUnitCircle();

        private static Vector2[] BuildRingUnitCircle()
        {
            Vector2[] pts = new Vector2[RingSegments];
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return pts;
        }

        private Material _ringMaterial;
        private CameraFeedbackTarget _cameraFeedback;

        private float _hitstopRemaining;
        private bool _hitstopActive;

        private sealed class ShardParticle
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public Vector2 Gravity;
            public float SpinSpeed;
            public float Elapsed;
            public float Duration;
            public Vector3 StartScale;
            public Color BaseColor;
            public Color FlashColor;
            public float FlashPortion;
            public float Drag;
            public bool Pooled;
        }

        private sealed class VaporPuff
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public float SpinSpeed;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color BaseColor;
            public float Drag;
        }

        private sealed class ElectricArc
        {
            public LineRenderer Line;
            public float Elapsed;
            public float Duration;
            public float StartWidth;
            public Color BaseColor;
        }

        private sealed class RingPulse
        {
            public LineRenderer Line;
            public Vector2 Center;
            public float StartRadius;
            public float EndRadius;
            public float StartWidth;
            public float EndWidth;
            public float Elapsed;
            public float Duration;
            public Color BaseColor;
        }

        private sealed class ConvergeMote
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector2 TargetCenter;
            public float StartAngle;
            public float StartDistance;
            public float Elapsed;
            public float Duration;
            public Color BaseColor;
            public float BaseScale;
        }

        private sealed class MassOrb
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Transform Target;
            public Vector2 StartPos;
            public Vector2 ControlPos;
            public Vector2 LastTargetPos;
            public float Elapsed;
            public float Duration;
            public float BaseScale;
            public Color BaseColor;
        }

        private sealed class GhostTrail
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public float Elapsed;
            public float Duration;
            public Vector3 StartScale;
            public Color BaseColor;
        }

        public static CombatVfxDirector GetOrCreate()
        {
            if (_instance != null)
                return _instance;

            _instance = FindAnyObjectByType<CombatVfxDirector>();
            if (_instance != null)
                return _instance;

            if (!Application.isPlaying)
                return null;

            GameObject obj = new GameObject("Glassfall_CombatVfxDirector");
            _instance = obj.AddComponent<CombatVfxDirector>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void OnDestroy()
        {
            EndHitstopIfActive();
            if (_instance == this)
                _instance = null;

            if (_ringMaterial != null)
            {
                Destroy(_ringMaterial);
                _ringMaterial = null;
            }
        }

        private void Update()
        {
            UpdateHitstop(Time.unscaledDeltaTime);
            float dt = Time.unscaledDeltaTime;
            UpdateShards(dt);
            UpdatePuffs(dt);
            UpdateArcs(dt);
            UpdateRings(dt);
            UpdateConvergeMotes(dt);
            UpdateMassOrbs(dt);
            UpdateGhosts(dt);
        }

        public void PlayHitSparks(
            Vector2 position,
            Color sparkColor,
            int count = 3,
            float speedScale = 1f)
        {
            int safeCount = Mathf.Clamp(count, 1, 10);
            for (int i = 0; i < safeCount; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(2.4f, 5.2f) * speedScale;
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                SpawnShard(
                    position,
                    vel,
                    new Vector3(Random.Range(0.14f, 0.24f), Random.Range(0.035f, 0.06f), 1f),
                    angle * Mathf.Rad2Deg,
                    Random.Range(-180f, 180f),
                    Random.Range(0.16f, 0.26f),
                    sparkColor,
                    drag: 5.5f);
            }
        }

        public void PlayEnemyDeathBurst(
            Vector2 position,
            PixelEnemySpriteVisual enemyVisual,
            Color primaryColor,
            Color accentColor,
            float scale = 1f,
            bool isBoss = false)
        {
            PixelEnemyArchetype archetype = enemyVisual != null
                ? enemyVisual.Archetype
                : PixelEnemyArchetype.GlassStalker;

            GlassfallAudioDirector.PlayEnemyShatterByArchetype(archetype, isBoss);

            float safeScale = Mathf.Max(0.55f, scale);
            Sprite sourceSprite = enemyVisual != null ? enemyVisual.CurrentSprite : null;
            float worldSize = enemyVisual != null ? enemyVisual.EffectiveWorldSize : safeScale;
            float facingAngle = enemyVisual != null ? enemyVisual.CurrentFacingAngle : 0f;

            // 1. Brief hot-white pop silhouette of the enemy's actual sprite so it never vanishes dryly on frame 0
            if (sourceSprite != null)
            {
                SpawnSpriteFlashPop(
                    position,
                    sourceSprite,
                    facingAngle,
                    worldSize,
                    Color.Lerp(accentColor, Color.white, 0.72f),
                    duration: isBoss ? 0.14f : 0.085f);

                // 2. Real 4-quadrant body fracture pieces cut directly from the enemy's pixel-art texture
                Sprite[] chunks = PixelEnemySpriteVisual.GetShatterChunkSprites(sourceSprite);
                if (chunks != null && chunks.Length == 4)
                {
                    Vector2[] quadOffsets =
                    {
                        new Vector2(-0.24f,  0.24f),
                        new Vector2( 0.24f,  0.24f),
                        new Vector2(-0.24f, -0.24f),
                        new Vector2( 0.24f, -0.24f)
                    };

                    float rad = facingAngle * Mathf.Deg2Rad;
                    float cos = Mathf.Cos(rad);
                    float sin = Mathf.Sin(rad);
                    Color coolTint = archetype == PixelEnemyArchetype.HeatDryer
                        ? new Color(0.58f, 0.36f, 0.26f, 1f)
                        : archetype == PixelEnemyArchetype.SparkMite
                            ? new Color(0.75f, 0.65f, 0.92f, 1f)
                            : new Color(0.76f, 0.90f, 1f, 1f);

                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 localOff = quadOffsets[i] * worldSize;
                        Vector2 rotOff = new Vector2(
                            localOff.x * cos - localOff.y * sin,
                            localOff.x * sin + localOff.y * cos);
                        Vector2 dir = (rotOff.sqrMagnitude > 0.0001f ? rotOff.normalized : Random.insideUnitCircle.normalized);
                        dir = (dir + Random.insideUnitCircle * 0.28f).normalized;

                        float spd = Random.Range(2.1f, isBoss ? 4.4f : 3.3f) * Mathf.Sqrt(safeScale);
                        SpawnPooledShard(
                            position + rotOff * 0.55f,
                            dir * spd,
                            new Vector2(0f, -1.65f),
                            new Vector3(worldSize, worldSize, 1f),
                            facingAngle + Random.Range(-14f, 14f),
                            Random.Range(-340f, 340f),
                            Random.Range(isBoss ? 0.52f : 0.36f, isBoss ? 0.78f : 0.56f),
                            coolTint,
                            flashColor: Color.Lerp(accentColor, Color.white, 0.65f),
                            flashPortion: 0.30f,
                            drag: 2.8f,
                            sprite: chunks[i],
                            sortingOrderOffset: 4);
                    }
                }
            }

            // 3. Sharp impact star glint at the fracture core (replaces boring flat expanding ring!)
            SpawnVaporPuff(
                position,
                Vector2.zero,
                startScale: 0.45f * safeScale,
                endScale: (isBoss ? 2.65f : 1.55f) * safeScale,
                spinSpeed: Random.Range(-90f, 90f),
                duration: isBoss ? 0.24f : 0.16f,
                color: new Color(
                    Mathf.Min(1.7f, accentColor.r * 1.15f + 0.35f),
                    Mathf.Min(1.7f, accentColor.g * 1.15f + 0.35f),
                    Mathf.Min(1.7f, accentColor.b * 1.15f + 0.35f),
                    0.95f),
                drag: 1f,
                sprite: GetStarGlintSprite(),
                sortingOrderOffset: 5);

            // 4. Archetype-specific organic secondary reaction (smoke/steam puffs, jagged arcs, faceted splinters)
            switch (archetype)
            {
                case PixelEnemyArchetype.SparkMite:
                {
                    // Snappy short-circuit electric arcs + tiny ion smoke puffs + faceted violet splinters
                    for (int a = 0; a < 3; a++)
                    {
                        float ang = (a / 3f) * Mathf.PI * 2f + Random.Range(-0.45f, 0.45f);
                        Vector2 end = position + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (Random.Range(0.75f, 1.35f) * safeScale);
                        SpawnElectricArc(position, end, accentColor, 0.065f * safeScale, Random.Range(0.14f, 0.24f));
                    }

                    for (int p = 0; p < 3; p++)
                    {
                        Vector2 drift = Random.insideUnitCircle * (1.25f * safeScale) + Vector2.up * 0.35f;
                        SpawnVaporPuff(
                            position + Random.insideUnitCircle * (0.14f * safeScale),
                            drift,
                            0.24f * safeScale,
                            0.78f * safeScale,
                            Random.Range(-70f, 70f),
                            Random.Range(0.28f, 0.44f),
                            new Color(primaryColor.r * 0.55f, primaryColor.g * 0.45f, primaryColor.b * 0.72f, 0.46f),
                            drag: 3.4f,
                            sprite: GetSoftPuffSprite(),
                            sortingOrderOffset: 2);
                    }

                    SpawnFacetedSplinters(position, primaryColor, accentColor, 5, safeScale * 0.85f);
                    break;
                }

                case PixelEnemyArchetype.HeatDryer:
                {
                    // Billowing pressurized steam clouds + glowing ember sparks (feels like a popped brass boiler!)
                    for (int p = 0; p < 5; p++)
                    {
                        float ang = (p / 5f) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                        Vector2 vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(0.85f, 2.0f) + Vector2.up * Random.Range(0.45f, 1.15f);
                        bool hotCloud = p % 2 == 0;
                        Color puffCol = hotCloud
                            ? new Color(1.35f, 0.52f, 0.16f, 0.54f)
                            : new Color(0.86f, 0.84f, 0.82f, 0.48f);
                        SpawnVaporPuff(
                            position + Random.insideUnitCircle * (0.18f * safeScale),
                            vel,
                            0.30f * safeScale,
                            Random.Range(0.95f, 1.45f) * safeScale,
                            Random.Range(-55f, 55f),
                            Random.Range(0.40f, 0.66f),
                            puffCol,
                            drag: 2.5f,
                            sprite: GetSoftPuffSprite(),
                            sortingOrderOffset: hotCloud ? 3 : 2);
                    }

                    SpawnFacetedSplinters(position, primaryColor, accentColor, 7, safeScale * 0.95f);
                    break;
                }

                default:
                {
                    // GlassStalker / Crystal hunter: crisp glass splinters + cold mist puffs
                    for (int p = 0; p < 4; p++)
                    {
                        Vector2 vel = Random.insideUnitCircle * (1.7f * safeScale);
                        SpawnVaporPuff(
                            position + Random.insideUnitCircle * (0.16f * safeScale),
                            vel,
                            0.28f * safeScale,
                            0.95f * safeScale,
                            Random.Range(-65f, 65f),
                            Random.Range(0.32f, 0.52f),
                            new Color(accentColor.r * 0.65f, accentColor.g * 0.72f, accentColor.b * 0.82f, 0.42f),
                            drag: 3.1f,
                            sprite: GetSoftPuffSprite(),
                            sortingOrderOffset: 2);
                    }

                    SpawnFacetedSplinters(position, primaryColor, accentColor, isBoss ? 12 : 7, safeScale);
                    break;
                }
            }

            if (isBoss)
            {
                SpawnRing(position, 0.20f * safeScale, 3.2f * safeScale, 0.19f, 0.015f, 0.72f, primaryColor);
                SpawnRing(position, 0.12f, 2.2f, 0.22f, 0.02f, 0.48f, accentColor);
                TriggerHitstop(0.085f);
                PlayCameraKick(1f);
            }
            else
            {
                PlayCameraKick(archetype == PixelEnemyArchetype.HeatDryer ? 0.34f : 0.22f);
            }
        }

        public void PlayHeatPulseBurst(Vector2 center, float radius)
        {
            float safeR = Mathf.Max(0.8f, radius);
            // Hot core glint + expanding scorching ember cloud + radial embers
            SpawnVaporPuff(
                center,
                Vector2.zero,
                0.35f,
                safeR * 1.45f,
                35f,
                0.34f,
                new Color(1.55f, 0.56f, 0.14f, 0.48f),
                drag: 1f,
                sprite: GetSoftPuffSprite(),
                sortingOrderOffset: 2);

            SpawnVaporPuff(
                center,
                Vector2.zero,
                0.22f,
                safeR * 1.15f,
                -60f,
                0.20f,
                new Color(1.75f, 1.18f, 0.42f, 0.78f),
                drag: 1f,
                sprite: GetStarGlintSprite(),
                sortingOrderOffset: 4);

            for (int i = 0; i < 10; i++)
            {
                float a = (i / 10f) * Mathf.PI * 2f + Random.Range(-0.18f, 0.18f);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float spd = Random.Range(2.4f, 4.8f);
                SpawnPooledShard(
                    center + dir * 0.22f,
                    dir * spd,
                    Vector2.up * 0.4f,
                    new Vector3(Random.Range(0.18f, 0.32f), Random.Range(0.07f, 0.12f), 1f),
                    a * Mathf.Rad2Deg,
                    Random.Range(-200f, 200f),
                    Random.Range(0.28f, 0.46f),
                    (i % 2 == 0) ? new Color(1.65f, 0.62f, 0.16f, 1f) : new Color(1.75f, 1.25f, 0.40f, 1f),
                    flashColor: Color.white,
                    flashPortion: 0.18f,
                    drag: 3.4f,
                    sprite: GetGlassShardSprite(),
                    sortingOrderOffset: 4);
            }

            PlayCameraKick(0.32f);
        }

        public void PlayBarrierContactSparks(
            Vector2 contactPos,
            Vector2 inwardNormal,
            Color primaryColor,
            Color accentColor)
        {
            Vector2 normal = inwardNormal.sqrMagnitude > 0.0001f ? inwardNormal.normalized : Vector2.up;
            Vector2 tangent = new Vector2(-normal.y, normal.x);

            SpawnVaporPuff(
                contactPos,
                normal * 0.65f,
                0.22f,
                0.88f,
                Random.Range(-80f, 80f),
                0.26f,
                new Color(accentColor.r, accentColor.g, accentColor.b, 0.78f),
                drag: 3.2f,
                sprite: GetStarGlintSprite(),
                sortingOrderOffset: 5);

            for (int i = 0; i < 6; i++)
            {
                float spread = Random.Range(-1.1f, 1.1f);
                Vector2 dir = (normal * Random.Range(0.75f, 1.45f) + tangent * spread).normalized;
                float spd = Random.Range(2.2f, 5.1f);
                SpawnPooledShard(
                    contactPos + tangent * Random.Range(-0.18f, 0.18f),
                    dir * spd,
                    Vector2.zero,
                    new Vector3(Random.Range(0.16f, 0.28f), Random.Range(0.06f, 0.11f), 1f),
                    Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg,
                    Random.Range(-260f, 260f),
                    Random.Range(0.22f, 0.40f),
                    i % 2 == 0 ? primaryColor : accentColor,
                    flashColor: Color.white,
                    flashPortion: 0.25f,
                    drag: 4.5f,
                    sprite: GetGlassShardSprite(),
                    sortingOrderOffset: 4);
            }
        }

        public void PlayEnemyShatter(
            Vector2 position,
            Color primaryColor,
            Color accentColor,
            float scale = 1f,
            bool isBoss = false)
        {
            GlassfallAudioDirector.PlayEnemyShatter(isBoss);
            float safeScale = Mathf.Max(0.6f, scale);

            SpawnVaporPuff(
                position,
                Vector2.zero,
                0.35f * safeScale,
                (isBoss ? 2.5f : 1.35f) * safeScale,
                Random.Range(-65f, 65f),
                isBoss ? 0.26f : 0.18f,
                new Color(accentColor.r, accentColor.g, accentColor.b, 0.88f),
                drag: 1f,
                sprite: GetStarGlintSprite(),
                sortingOrderOffset: 5);

            int puffCount = isBoss ? 6 : 3;
            for (int p = 0; p < puffCount; p++)
            {
                Vector2 drift = Random.insideUnitCircle * (1.8f * safeScale);
                SpawnVaporPuff(
                    position + Random.insideUnitCircle * (0.16f * safeScale),
                    drift,
                    0.26f * safeScale,
                    Random.Range(0.85f, 1.35f) * safeScale,
                    Random.Range(-60f, 60f),
                    Random.Range(0.32f, 0.56f),
                    new Color(primaryColor.r * 0.65f, primaryColor.g * 0.65f, primaryColor.b * 0.72f, 0.45f),
                    drag: 2.8f,
                    sprite: GetSoftPuffSprite(),
                    sortingOrderOffset: 2);
            }

            SpawnFacetedSplinters(position, primaryColor, accentColor, isBoss ? 14 : 7, safeScale);

            if (isBoss)
            {
                SpawnRing(
                    position,
                    0.22f * safeScale,
                    3.4f * safeScale,
                    0.19f,
                    0.015f,
                    0.78f,
                    primaryColor);
                SpawnRing(
                    position,
                    0.12f,
                    2.3f,
                    0.22f,
                    0.02f,
                    0.52f,
                    accentColor);
                TriggerHitstop(0.085f);
                PlayCameraKick(1f);
            }
            else
            {
                PlayCameraKick(0.30f);
            }
        }

        public void PlayEntranceBuildUp(
            Vector2 position,
            Color primaryColor,
            Color accentColor,
            float duration = 0.55f)
        {
            float safeDur = Mathf.Max(0.18f, duration);

            // Contracting focus ring (build-up)
            SpawnRing(
                position,
                2.4f,
                0.22f,
                0.04f,
                0.13f,
                safeDur,
                primaryColor);

            // Inward-spiraling energy motes (pooled)
            const int moteCount = 9;
            Sprite quad = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            for (int i = 0; i < moteCount; i++)
            {
                float angle = (i / (float)moteCount) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float dist = Random.Range(1.8f, 2.7f);
                SpriteRenderer sr = AcquirePooledSprite(quad, 2);

                _convergeMotes.Add(new ConvergeMote
                {
                    Transform = sr.transform,
                    Renderer = sr,
                    TargetCenter = position,
                    StartAngle = angle,
                    StartDistance = dist,
                    Elapsed = 0f,
                    Duration = safeDur * Random.Range(0.82f, 1.0f),
                    BaseColor = (i % 2 == 0) ? primaryColor : accentColor,
                    BaseScale = Random.Range(0.12f, 0.20f)
                });
            }
        }

        public void PlayEntranceRevealBurst(
            Vector2 position,
            Color primaryColor,
            Color accentColor)
        {
            SpawnRing(position, 0.25f, 3.1f, 0.16f, 0.02f, 0.36f, primaryColor);
            SpawnRing(position, 0.15f, 1.8f, 0.12f, 0.02f, 0.24f, accentColor);
            PlayHitSparks(position, accentColor, 8, 1.25f);
            PlayCameraKick(0.75f);
        }

        public void PlayResonanceCompleteWave(Vector2 position)
        {
            SpawnRing(position, 0.35f, 4.2f, 0.16f, 0.015f, 0.65f, new Color(0.45f, 1.55f, 1.35f, 1f));
            SpawnRing(position, 0.20f, 2.5f, 0.12f, 0.015f, 0.45f, new Color(0.85f, 1.65f, 1.70f, 1f));
            PlayWaterSplashDroplets(position, 8, 1.15f);
            PlayCameraKick(0.55f);
        }

        public void PlayBossSealCrumble(
            Vector2 arenaCenter,
            float arenaRadius,
            Color primaryColor,
            int count = 18)
        {
            int safeCount = Mathf.Clamp(count, 4, 32);
            for (int i = 0; i < safeCount; i++)
            {
                float a = (i / (float)safeCount) * Mathf.PI * 2f + Random.Range(-0.12f, 0.12f);
                Vector2 edgePos = arenaCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * arenaRadius;
                Vector2 outward = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 vel = outward * Random.Range(0.9f, 2.8f) + Vector2.down * Random.Range(0.6f, 1.9f);
                SpawnShard(
                    edgePos,
                    vel,
                    new Vector3(Random.Range(0.18f, 0.34f), Random.Range(0.08f, 0.16f), 1f),
                    a * Mathf.Rad2Deg,
                    Random.Range(-220f, 220f),
                    Random.Range(0.55f, 0.95f),
                    primaryColor,
                    drag: 1.9f);
            }

            SpawnRing(arenaCenter, arenaRadius * 1.14f, arenaRadius, 0.22f, 0.06f, 0.42f, primaryColor);
        }

        public void PlayBossArenaLooseDust(
            Vector2 arenaCenter,
            float arenaRadius,
            Color dustColor,
            int count = 5)
        {
            int safeCount = Mathf.Clamp(count, 1, 14);
            for (int i = 0; i < safeCount; i++)
            {
                Vector2 offset = Random.insideUnitCircle * (arenaRadius * 0.88f);
                Vector2 pos = arenaCenter + offset;
                Vector2 vel = new Vector2(Random.Range(-0.55f, 0.55f), Random.Range(0.45f, 1.45f));
                float sz = Random.Range(0.06f, 0.14f);
                SpawnShard(
                    pos,
                    vel,
                    new Vector3(sz, sz, 1f),
                    Random.Range(0f, 360f),
                    Random.Range(-140f, 140f),
                    Random.Range(0.45f, 0.88f),
                    dustColor,
                    drag: 1.4f);
            }
        }

        public void PlayBossFootstepRipple(
            Vector2 footPos,
            Color accentColor,
            float scale = 1f)
        {
            float s = Mathf.Max(0.5f, scale);
            SpawnRing(footPos, 0.28f * s, 1.85f * s, 0.12f * s, 0.015f, 0.34f, accentColor);

            const int dustCount = 7;
            for (int i = 0; i < dustCount; i++)
            {
                float a = (i / (float)dustCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float spd = Random.Range(1.6f, 3.8f) * s;
                SpawnShard(
                    footPos + dir * (0.35f * s),
                    dir * spd,
                    new Vector3(Random.Range(0.12f, 0.22f) * s, Random.Range(0.07f, 0.13f) * s, 1f),
                    a * Mathf.Rad2Deg,
                    Random.Range(-190f, 190f),
                    Random.Range(0.28f, 0.52f),
                    accentColor,
                    drag: 4.2f);
            }
        }

        public void PlayBossRoarBlast(
            Vector2 origin,
            Color primaryColor,
            Color accentColor,
            float arenaRadius = 7.2f)
        {
            float blastR = Mathf.Max(4.5f, arenaRadius * 1.12f);
            // Triple concentric shockwave blast across the entire arena!
            SpawnRing(origin, 0.45f, blastR, 0.34f, 0.025f, 0.62f, primaryColor);
            SpawnRing(origin, 0.25f, blastR * 0.84f, 0.24f, 0.02f, 0.48f, accentColor);
            SpawnRing(origin, 0.60f, blastR * 1.05f, 0.16f, 0.015f, 0.78f, new Color(1f, 0.96f, 0.90f, 0.92f));

            // 28 outward-blasting dust & shard streaks sweeping the arena
            const int blastCount = 28;
            for (int i = 0; i < blastCount; i++)
            {
                float a = (i / (float)blastCount) * Mathf.PI * 2f + Random.Range(-0.10f, 0.10f);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float spd = Random.Range(5.8f, 11.8f);
                Color col = (i % 3 == 0) ? Color.white : (i % 2 == 0 ? primaryColor : accentColor);
                SpawnShard(
                    origin + dir * Random.Range(0.35f, 0.95f),
                    dir * spd,
                    new Vector3(Random.Range(0.34f, 0.68f), Random.Range(0.06f, 0.14f), 1f),
                    a * Mathf.Rad2Deg,
                    Random.Range(-110f, 110f),
                    Random.Range(0.45f, 0.85f),
                    col,
                    drag: 2.2f);
            }
        }

        public void PlayPlayerDamageImpact(Vector2 position, bool isCritical = false)
        {
            Color crimson = new Color(1.55f, 0.22f, 0.24f, 1f);
            Color hotWhite = new Color(1.75f, 0.88f, 0.72f, 1f);
            Color amber = new Color(1.55f, 0.56f, 0.18f, 1f);

            // Sharp double impact ring around the player droplet
            SpawnRing(position, 0.22f, isCritical ? 2.85f : 2.15f, 0.22f, 0.02f, 0.36f, crimson);
            SpawnRing(position, 0.14f, isCritical ? 1.75f : 1.35f, 0.15f, 0.015f, 0.22f, hotWhite);

            // Outward crimson-amber splatter shards
            int shardCount = isCritical ? 16 : 12;
            for (int i = 0; i < shardCount; i++)
            {
                float a = (i / (float)shardCount) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float speed = Random.Range(2.8f, isCritical ? 6.8f : 5.4f);
                Color col = (i % 3 == 0) ? hotWhite : (i % 2 == 0 ? crimson : amber);
                SpawnShard(
                    position + dir * 0.18f,
                    dir * speed,
                    new Vector3(Random.Range(0.16f, 0.34f), Random.Range(0.06f, 0.12f), 1f),
                    a * Mathf.Rad2Deg,
                    Random.Range(-280f, 280f),
                    Random.Range(0.28f, 0.52f),
                    col,
                    drag: 3.4f);
            }

            TriggerHitstop(isCritical ? 0.055f : 0.038f);
        }

        public void PlayCriticalWarningSpark(Vector2 position)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            SpawnShard(
                position + dir * Random.Range(0.22f, 0.42f),
                dir * Random.Range(0.85f, 1.85f) + Vector2.up * 0.45f,
                new Vector3(Random.Range(0.09f, 0.16f), Random.Range(0.05f, 0.09f), 1f),
                a * Mathf.Rad2Deg,
                Random.Range(-180f, 180f),
                Random.Range(0.26f, 0.44f),
                new Color(1.45f, 0.18f, 0.22f, 0.92f),
                drag: 2.6f);
        }

        public void PlayAfterimageGhost(
            Vector2 position,
            float rotationDeg,
            Vector3 scale,
            Color color,
            float duration = 0.26f)
        {
            SpriteRenderer sr = AcquirePooledSprite(DropletPixelArtPresentation.GetOrCreateSharedQuadSprite(), 0);
            Transform tr = sr.transform;
            tr.position = new Vector3(position.x, position.y, 0f);
            tr.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
            tr.localScale = scale;
            sr.color = color;

            _ghosts.Add(new GhostTrail
            {
                Transform = tr,
                Renderer = sr,
                Elapsed = 0f,
                Duration = Mathf.Max(0.06f, duration),
                StartScale = scale,
                BaseColor = color
            });
        }

        public void PlayMassOrbsToTarget(
            Vector2 origin,
            Transform target,
            int count = 4,
            Color? orbColor = null)
        {
            if (target == null)
                return;

            Color c = orbColor ?? new Color(0.55f, 1.45f, 1.65f, 1f);
            int safeCount = Mathf.Clamp(count, 1, 8);
            Vector2 targetPos = target.position;
            Vector2 toTarget = targetPos - origin;
            Vector2 perp = toTarget.sqrMagnitude > 0.001f
                ? new Vector2(-toTarget.y, toTarget.x).normalized
                : Vector2.up;
            Sprite quad = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();

            for (int i = 0; i < safeCount; i++)
            {
                SpriteRenderer sr = AcquirePooledSprite(quad, 3);
                Transform tr = sr.transform;
                tr.position = new Vector3(origin.x, origin.y, 0f);
                tr.rotation = Quaternion.identity;
                sr.color = c;

                float side = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.75f, 1.75f);
                Vector2 mid = Vector2.Lerp(origin, targetPos, 0.35f) + perp * side + Random.insideUnitCircle * 0.45f;

                _massOrbs.Add(new MassOrb
                {
                    Transform = tr,
                    Renderer = sr,
                    Target = target,
                    StartPos = origin + Random.insideUnitCircle * 0.18f,
                    ControlPos = mid,
                    LastTargetPos = targetPos,
                    Elapsed = 0f,
                    Duration = Random.Range(0.42f, 0.68f),
                    BaseScale = Random.Range(0.11f, 0.17f),
                    BaseColor = c
                });
            }
        }

        public void PlayWaterSplashDroplets(
            Vector2 position,
            int count = 6,
            float speedScale = 1f)
        {
            int safeCount = Mathf.Clamp(count, 1, 12);
            for (int i = 0; i < safeCount; i++)
            {
                float angle = (i / (float)safeCount) * Mathf.PI * 2f + Random.Range(-0.28f, 0.28f);
                float speed = Random.Range(1.8f, 4.1f) * speedScale;
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                float size = Random.Range(0.07f, 0.14f);
                Color beadCol = Color.Lerp(
                    new Color(0.55f, 1.25f, 1.55f, 0.92f),
                    new Color(0.95f, 1.50f, 1.65f, 0.95f),
                    Random.value);

                SpawnShard(
                    position + vel.normalized * 0.12f,
                    vel,
                    new Vector3(size * 1.35f, size * 0.95f, 1f),
                    angle * Mathf.Rad2Deg,
                    Random.Range(-120f, 120f),
                    Random.Range(0.32f, 0.56f),
                    beadCol,
                    drag: 3.8f);
            }
        }

        public void TriggerHitstop(float unscaledSeconds)
        {
            if (unscaledSeconds <= 0f || Time.timeScale <= 0.001f)
                return;

            _hitstopActive = true;
            _hitstopRemaining = Mathf.Max(_hitstopRemaining, unscaledSeconds);
            Glassfall.Gameplay.Run.TimeScaleArbiter.SetLayer(
                Glassfall.Gameplay.Run.TimeScaleLayer.Hitstop,
                0.08f);
        }

        private void UpdateHitstop(float unscaledDt)
        {
            if (!_hitstopActive || PauseMenuOverlay.IsPaused)
                return;

            _hitstopRemaining -= Mathf.Max(0f, unscaledDt);
            if (_hitstopRemaining <= 0f)
                EndHitstopIfActive();
        }

        private void EndHitstopIfActive()
        {
            if (!_hitstopActive)
                return;

            _hitstopActive = false;
            _hitstopRemaining = 0f;
            Glassfall.Gameplay.Run.TimeScaleArbiter.ClearLayer(
                Glassfall.Gameplay.Run.TimeScaleLayer.Hitstop);
        }

        private void PlayCameraKick(float intensity01)
        {
            if (_cameraFeedback == null && Camera.main != null)
                _cameraFeedback = Camera.main.GetComponent<CameraFeedbackTarget>();
            _cameraFeedback?.PlayCombatImpact(intensity01);
        }

        private void SpawnShard(
            Vector2 position,
            Vector2 velocity,
            Vector3 startScale,
            float rotationDeg,
            float spinSpeed,
            float duration,
            Color color,
            float drag)
        {
            SpawnPooledShard(
                position,
                velocity,
                Vector2.zero,
                startScale,
                rotationDeg,
                spinSpeed,
                duration,
                color,
                color,
                0f,
                drag,
                GetGlassShardSprite(),
                3);
        }

        private void SpawnFacetedSplinters(
            Vector2 position,
            Color primaryColor,
            Color accentColor,
            int count,
            float scale)
        {
            int safeCount = Mathf.Clamp(count, 1, 16);
            Sprite shardSprite = GetGlassShardSprite();
            for (int i = 0; i < safeCount; i++)
            {
                float baseAngle = (i / (float)safeCount) * Mathf.PI * 2f;
                float angle = baseAngle + Random.Range(-0.28f, 0.28f);
                float speed = Random.Range(2.1f, 4.4f) * scale;
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                float len = Random.Range(0.20f, 0.36f) * scale;
                float thick = Random.Range(0.08f, 0.15f) * scale;
                Color c = (i % 3 == 0) ? accentColor : primaryColor;

                SpawnPooledShard(
                    position + vel.normalized * (0.10f * scale),
                    vel,
                    new Vector2(0f, -1.1f),
                    new Vector3(len, thick, 1f),
                    angle * Mathf.Rad2Deg,
                    Random.Range(-320f, 320f),
                    Random.Range(0.36f, 0.62f),
                    c,
                    Color.Lerp(c, Color.white, 0.55f),
                    0.22f,
                    drag: 3.1f,
                    sprite: shardSprite,
                    sortingOrderOffset: 3);
            }
        }

        private void SpawnSpriteFlashPop(
            Vector2 position,
            Sprite sprite,
            float rotationDeg,
            float worldSize,
            Color flashColor,
            float duration)
        {
            if (sprite == null)
                return;

            SpawnVaporPuff(
                position,
                Vector2.zero,
                startScale: worldSize * 0.96f,
                endScale: worldSize * 1.26f,
                spinSpeed: 0f,
                duration: Mathf.Max(0.05f, duration),
                color: flashColor,
                drag: 1f,
                sprite: sprite,
                sortingOrderOffset: 5,
                initialRotationDeg: rotationDeg);
        }

        private void SpawnPooledShard(
            Vector2 position,
            Vector2 velocity,
            Vector2 gravity,
            Vector3 startScale,
            float rotationDeg,
            float spinSpeed,
            float duration,
            Color color,
            Color flashColor,
            float flashPortion,
            float drag,
            Sprite sprite,
            int sortingOrderOffset)
        {
            if (_shards.Count >= MaxActiveShards)
            {
                ShardParticle oldest = _shards[0];
                ReleasePooledSprite(oldest.Renderer);
                _shards.RemoveAt(0);
            }

            SpriteRenderer sr = AcquirePooledSprite(
                sprite != null ? sprite : GetGlassShardSprite(),
                sortingOrderOffset);
            Transform tr = sr.transform;
            tr.position = new Vector3(position.x, position.y, 0f);
            tr.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
            tr.localScale = startScale;
            sr.color = flashPortion > 0.001f ? flashColor : color;

            _shards.Add(new ShardParticle
            {
                Transform = tr,
                Renderer = sr,
                Velocity = velocity,
                Gravity = gravity,
                SpinSpeed = spinSpeed,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartScale = startScale,
                BaseColor = color,
                FlashColor = flashColor,
                FlashPortion = Mathf.Clamp01(flashPortion),
                Drag = drag,
                Pooled = true
            });
        }

        private void SpawnVaporPuff(
            Vector2 position,
            Vector2 velocity,
            float startScale,
            float endScale,
            float spinSpeed,
            float duration,
            Color color,
            float drag,
            Sprite sprite,
            int sortingOrderOffset,
            float? initialRotationDeg = null)
        {
            if (_puffs.Count >= MaxActivePuffs)
            {
                VaporPuff oldest = _puffs[0];
                ReleasePooledSprite(oldest.Renderer);
                _puffs.RemoveAt(0);
            }

            SpriteRenderer sr = AcquirePooledSprite(
                sprite != null ? sprite : GetSoftPuffSprite(),
                sortingOrderOffset);
            Transform tr = sr.transform;
            tr.position = new Vector3(position.x, position.y, 0f);
            tr.rotation = Quaternion.Euler(0f, 0f, initialRotationDeg ?? Random.Range(0f, 360f));
            tr.localScale = Vector3.one * startScale;
            sr.color = color;

            _puffs.Add(new VaporPuff
            {
                Transform = tr,
                Renderer = sr,
                Velocity = velocity,
                SpinSpeed = spinSpeed,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartScale = startScale,
                EndScale = endScale,
                BaseColor = color,
                Drag = drag
            });
        }

        private void SpawnElectricArc(
            Vector2 start,
            Vector2 end,
            Color color,
            float width,
            float duration)
        {
            const int pts = 5;
            LineRenderer lr = AcquirePooledLine(loop: false, pointCount: pts, sortingOrderOffset: 5);
            lr.startWidth = width;
            lr.endWidth = width * 0.25f;
            lr.startColor = Color.Lerp(color, Color.white, 0.5f);
            lr.endColor = color;

            Vector2 delta = end - start;
            Vector2 perp = delta.sqrMagnitude > 0.0001f
                ? new Vector2(-delta.y, delta.x).normalized
                : Vector2.up;
            float jaggedAmp = delta.magnitude * 0.22f;

            for (int i = 0; i < pts; i++)
            {
                float u = i / (float)(pts - 1);
                Vector2 p = Vector2.Lerp(start, end, u);
                if (i > 0 && i < pts - 1)
                    p += perp * Random.Range(-jaggedAmp, jaggedAmp);
                lr.SetPosition(i, new Vector3(p.x, p.y, -0.02f));
            }

            _arcs.Add(new ElectricArc
            {
                Line = lr,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartWidth = width,
                BaseColor = color
            });
        }

        private LineRenderer AcquirePooledLine(bool loop, int pointCount, int sortingOrderOffset)
        {
            EnsureRingMaterial();
            LineRenderer lr = null;
            while (_linePool.Count > 0 && lr == null)
                lr = _linePool.Pop();

            if (lr == null)
            {
                GameObject obj = new GameObject("CombatVfxLine");
                obj.transform.SetParent(transform, false);
                lr = obj.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
            }
            else
            {
                lr.gameObject.SetActive(true);
            }

            lr.loop = loop;
            lr.positionCount = pointCount;
            lr.numCornerVertices = loop ? 2 : 0;
            if (_ringMaterial != null)
                lr.sharedMaterial = _ringMaterial;

            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                lr.sortingLayerName = DropletsSortingLayerName;
                lr.sortingOrder = sortingOrderOffset;
            }
            else
            {
                lr.sortingOrder = 5 + sortingOrderOffset;
            }

            return lr;
        }

        private void ReleasePooledLine(LineRenderer lr)
        {
            if (lr == null)
                return;

            if (_linePool.Count < 48)
            {
                lr.gameObject.SetActive(false);
                _linePool.Push(lr);
            }
            else
            {
                Destroy(lr.gameObject);
            }
        }

        private SpriteRenderer AcquirePooledSprite(Sprite sprite, int sortingOrderOffset)
        {
            EnsureRingMaterial();
            SpriteRenderer sr = null;
            while (_spritePool.Count > 0 && sr == null)
                sr = _spritePool.Pop();

            if (sr == null)
            {
                GameObject obj = new GameObject("CombatVfxSprite");
                obj.transform.SetParent(transform, false);
                sr = obj.AddComponent<SpriteRenderer>();
            }
            else
            {
                sr.gameObject.SetActive(true);
            }

            sr.sprite = sprite;
            if (_ringMaterial != null)
                sr.sharedMaterial = _ringMaterial;
            ApplySorting(sr, sortingOrderOffset);
            return sr;
        }

        private void ReleasePooledSprite(SpriteRenderer sr)
        {
            if (sr == null)
                return;

            if (_spritePool.Count < 140)
            {
                sr.gameObject.SetActive(false);
                _spritePool.Push(sr);
            }
            else
            {
                Destroy(sr.gameObject);
            }
        }

        public static Sprite GetSoftPuffSprite()
        {
            if (_softPuffSprite != null)
                return _softPuffSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_VfxSoftPuff",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float ang = Mathf.Atan2(ny, nx);
                    float wobble = 0.84f
                        + 0.10f * Mathf.Sin(ang * 3f + 0.6f)
                        + 0.06f * Mathf.Cos(ang * 5f - 1.1f);
                    float d = Mathf.Sqrt(nx * nx + ny * ny) / wobble;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _softPuffSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            _softPuffSprite.hideFlags = HideFlags.HideAndDontSave;
            return _softPuffSprite;
        }

        public static Sprite GetGlassShardSprite()
        {
            if (_glassShardSprite != null)
                return _glassShardSprite;

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_VfxGlassShard",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    // Asymmetric sharp crystalline shard diamond
                    float rx = nx >= 0f ? nx * 1.02f : -nx * 1.55f;
                    float ry = Mathf.Abs(ny) * 1.65f;
                    float edge = rx + ry;
                    float a = Mathf.Clamp01((1.0f - edge) * 5.5f);
                    float facet = 0.80f + 0.20f * Mathf.Clamp01(ny * 0.7f + 0.5f);
                    byte lum = (byte)Mathf.RoundToInt(facet * 255f);
                    byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(lum, lum, lum, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _glassShardSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            _glassShardSprite.hideFlags = HideFlags.HideAndDontSave;
            return _glassShardSprite;
        }

        public static Sprite GetStarGlintSprite()
        {
            if (_starGlintSprite != null)
                return _starGlintSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_VfxStarGlint",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x - half) / half);
                    float ny = Mathf.Abs((y - half) / half);
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float core = Mathf.Exp(-d * 4.4f);
                    float crossX = Mathf.Exp(-ny * 12f) * Mathf.Clamp01(1f - nx);
                    float crossY = Mathf.Exp(-nx * 12f) * Mathf.Clamp01(1f - ny);
                    float a = Mathf.Clamp01(core + (crossX + crossY) * 0.85f);
                    a *= Mathf.Clamp01((1f - d) * 3.5f);
                    byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _starGlintSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            _starGlintSprite.hideFlags = HideFlags.HideAndDontSave;
            return _starGlintSprite;
        }

        private void SpawnRing(
            Vector2 center,
            float startRadius,
            float endRadius,
            float startWidth,
            float endWidth,
            float duration,
            Color color)
        {
            LineRenderer lr = AcquirePooledLine(loop: true, pointCount: RingSegments, sortingOrderOffset: 2);

            _rings.Add(new RingPulse
            {
                Line = lr,
                Center = center,
                StartRadius = startRadius,
                EndRadius = endRadius,
                StartWidth = startWidth,
                EndWidth = endWidth,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                BaseColor = color
            });
        }

        private void UpdateShards(float dt)
        {
            for (int i = _shards.Count - 1; i >= 0; i--)
            {
                ShardParticle s = _shards[i];
                s.Elapsed += dt;
                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                if (t >= 1f || s.Transform == null)
                {
                    if (s.Pooled)
                        ReleasePooledSprite(s.Renderer);
                    else if (s.Transform != null)
                        Destroy(s.Transform.gameObject);
                    _shards.RemoveAt(i);
                    continue;
                }

                s.Velocity += s.Gravity * dt;
                s.Velocity *= Mathf.Exp(-s.Drag * dt);
                Vector3 pos = s.Transform.position;
                pos.x += s.Velocity.x * dt;
                pos.y += s.Velocity.y * dt;
                s.Transform.position = pos;
                s.Transform.Rotate(0f, 0f, s.SpinSpeed * dt);

                float scaleT = 1f - t * t * 0.72f;
                s.Transform.localScale = s.StartScale * Mathf.Max(0.10f, scaleT);
                Color c = s.FlashPortion > 0.001f && t < s.FlashPortion
                    ? Color.Lerp(s.FlashColor, s.BaseColor, t / s.FlashPortion)
                    : s.BaseColor;
                c.a = (1f - t) * (1f - t);
                s.Renderer.color = c;
            }
        }

        private void UpdatePuffs(float dt)
        {
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                VaporPuff p = _puffs[i];
                p.Elapsed += dt;
                float t = Mathf.Clamp01(p.Elapsed / p.Duration);
                if (t >= 1f || p.Transform == null)
                {
                    ReleasePooledSprite(p.Renderer);
                    _puffs.RemoveAt(i);
                    continue;
                }

                p.Velocity *= Mathf.Exp(-p.Drag * dt);
                Vector3 pos = p.Transform.position;
                pos.x += p.Velocity.x * dt;
                pos.y += p.Velocity.y * dt;
                p.Transform.position = pos;
                if (Mathf.Abs(p.SpinSpeed) > 0.01f)
                    p.Transform.Rotate(0f, 0f, p.SpinSpeed * dt);

                float eased = 1f - Mathf.Pow(1f - t, 2.2f);
                float scale = Mathf.Lerp(p.StartScale, p.EndScale, eased);
                p.Transform.localScale = Vector3.one * scale;
                Color c = p.BaseColor;
                c.a = p.BaseColor.a * (1f - t) * (1f - t);
                p.Renderer.color = c;
            }
        }

        private void UpdateArcs(float dt)
        {
            for (int i = _arcs.Count - 1; i >= 0; i--)
            {
                ElectricArc arc = _arcs[i];
                arc.Elapsed += dt;
                float t = Mathf.Clamp01(arc.Elapsed / arc.Duration);
                if (t >= 1f || arc.Line == null)
                {
                    ReleasePooledLine(arc.Line);
                    _arcs.RemoveAt(i);
                    continue;
                }

                float w = Mathf.Lerp(arc.StartWidth, 0.006f, t);
                arc.Line.startWidth = w;
                arc.Line.endWidth = w * 0.25f;
                Color c = arc.BaseColor;
                c.a = (1f - t) * (1f - t);
                arc.Line.startColor = Color.Lerp(c, new Color(1f, 1f, 1f, c.a), 0.45f);
                arc.Line.endColor = c;
            }
        }

        private void UpdateRings(float dt)
        {
            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                RingPulse r = _rings[i];
                r.Elapsed += dt;
                float t = Mathf.Clamp01(r.Elapsed / r.Duration);
                if (t >= 1f || r.Line == null)
                {
                    ReleasePooledLine(r.Line);
                    _rings.RemoveAt(i);
                    continue;
                }

                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float radius = Mathf.Lerp(r.StartRadius, r.EndRadius, eased);
                float width = Mathf.Lerp(r.StartWidth, r.EndWidth, t);
                Color c = r.BaseColor;
                c.a = (r.EndRadius > r.StartRadius)
                    ? (1f - t) * (1f - t)
                    : Mathf.Sin(t * Mathf.PI);

                r.Line.startWidth = width;
                r.Line.endWidth = width;
                r.Line.startColor = c;
                r.Line.endColor = c;

                for (int s = 0; s < RingSegments; s++)
                {
                    Vector2 u = RingUnitCircle[s];
                    r.Line.SetPosition(
                        s,
                        new Vector3(
                            r.Center.x + u.x * radius,
                            r.Center.y + u.y * radius,
                            0f));
                }
            }
        }

        private void UpdateConvergeMotes(float dt)
        {
            for (int i = _convergeMotes.Count - 1; i >= 0; i--)
            {
                ConvergeMote m = _convergeMotes[i];
                m.Elapsed += dt;
                float t = Mathf.Clamp01(m.Elapsed / m.Duration);
                if (t >= 1f || m.Transform == null)
                {
                    ReleasePooledSprite(m.Renderer);
                    _convergeMotes.RemoveAt(i);
                    continue;
                }

                float easeIn = t * t;
                float dist = Mathf.Lerp(m.StartDistance, 0.05f, easeIn);
                float angle = m.StartAngle + t * 1.9f;
                Vector2 pos = m.TargetCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                m.Transform.position = new Vector3(pos.x, pos.y, 0f);
                m.Transform.rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);

                float scale = m.BaseScale * Mathf.Lerp(0.6f, 1.3f, t);
                m.Transform.localScale = new Vector3(scale * 1.6f, scale * 0.55f, 1f);

                Color c = m.BaseColor;
                c.a = Mathf.Sin(t * Mathf.PI);
                m.Renderer.color = c;
            }
        }

        private void UpdateMassOrbs(float dt)
        {
            for (int i = _massOrbs.Count - 1; i >= 0; i--)
            {
                MassOrb orb = _massOrbs[i];
                orb.Elapsed += dt;
                float t = Mathf.Clamp01(orb.Elapsed / orb.Duration);
                if (t >= 1f || orb.Transform == null)
                {
                    ReleasePooledSprite(orb.Renderer);
                    _massOrbs.RemoveAt(i);
                    continue;
                }

                if (orb.Target != null)
                    orb.LastTargetPos = orb.Target.position;

                // Quadratic Bezier arc with smooth ease-in-out acceleration into player droplet
                float s = t * t * (3f - 2f * t);
                float inv = 1f - s;
                Vector2 pos = inv * inv * orb.StartPos +
                              2f * inv * s * orb.ControlPos +
                              s * s * orb.LastTargetPos;
                orb.Transform.position = new Vector3(pos.x, pos.y, 0f);
                orb.Transform.Rotate(0f, 0f, 220f * dt);

                float scale = orb.BaseScale * Mathf.Lerp(1.1f, 0.35f, s * s);
                orb.Transform.localScale = new Vector3(scale, scale, 1f);
                Color c = orb.BaseColor;
                c.a = Mathf.Clamp01(Mathf.Sin(t * Mathf.PI) * 1.4f);
                orb.Renderer.color = c;
            }
        }

        private void UpdateGhosts(float dt)
        {
            for (int i = _ghosts.Count - 1; i >= 0; i--)
            {
                GhostTrail g = _ghosts[i];
                g.Elapsed += dt;
                float t = Mathf.Clamp01(g.Elapsed / g.Duration);
                if (t >= 1f || g.Transform == null)
                {
                    ReleasePooledSprite(g.Renderer);
                    _ghosts.RemoveAt(i);
                    continue;
                }

                g.Transform.localScale = g.StartScale * Mathf.Lerp(1f, 0.55f, t);
                Color c = g.BaseColor;
                c.a = g.BaseColor.a * (1f - t) * (1f - t);
                g.Renderer.color = c;
            }
        }

        private void EnsureRingMaterial()
        {
            if (_ringMaterial != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _ringMaterial = new Material(shader) { name = "CombatVfx_RingMat" };
        }

        private static void ApplySorting(SpriteRenderer sr, int order)
        {
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                sr.sortingLayerName = DropletsSortingLayerName;
                sr.sortingOrder = order;
            }
            else
            {
                sr.sortingOrder = 7 + order;
            }
        }
    }
}
