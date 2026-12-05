using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CombatVfxDirector : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int RingSegments = 36;

        private static CombatVfxDirector _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        private readonly List<ShardParticle> _shards = new List<ShardParticle>(48);
        private readonly List<RingPulse> _rings = new List<RingPulse>(12);
        private readonly List<ConvergeMote> _convergeMotes = new List<ConvergeMote>(24);
        private readonly List<MassOrb> _massOrbs = new List<MassOrb>(24);
        private readonly List<GhostTrail> _ghosts = new List<GhostTrail>(16);

        private Material _ringMaterial;
        private CameraFeedbackTarget _cameraFeedback;

        private float _hitstopRemaining;
        private float _preHitstopTimeScale = 1f;
        private bool _hitstopActive;

        private sealed class ShardParticle
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public float SpinSpeed;
            public float Elapsed;
            public float Duration;
            public Vector3 StartScale;
            public Color BaseColor;
            public float Drag;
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

        public void PlayEnemyShatter(
            Vector2 position,
            Color primaryColor,
            Color accentColor,
            float scale = 1f,
            bool isBoss = false)
        {
            GlassfallAudioDirector.PlayEnemyShatter(isBoss);
            int shardCount = isBoss ? 14 : 8;
            for (int i = 0; i < shardCount; i++)
            {
                float baseAngle = (i / (float)shardCount) * Mathf.PI * 2f;
                float angle = baseAngle + Random.Range(-0.22f, 0.22f);
                float speed = Random.Range(1.9f, isBoss ? 4.8f : 3.6f) * Mathf.Max(0.6f, scale);
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;

                float len = Random.Range(0.20f, isBoss ? 0.44f : 0.30f) * scale;
                float thick = Random.Range(0.065f, isBoss ? 0.145f : 0.10f) * scale;
                Color c = (i % 3 == 0) ? accentColor : primaryColor;

                SpawnShard(
                    position + vel.normalized * (0.12f * scale),
                    vel,
                    new Vector3(len, thick, 1f),
                    angle * Mathf.Rad2Deg,
                    Random.Range(-260f, 260f),
                    Random.Range(isBoss ? 0.85f : 0.68f, isBoss ? 1.20f : 0.92f),
                    c,
                    drag: 2.1f);
            }

            // Primary expanding shatter ring
            SpawnRing(
                position,
                0.22f * scale,
                (isBoss ? 3.4f : 1.75f) * scale,
                isBoss ? 0.19f : 0.11f,
                0.015f,
                isBoss ? 0.78f : 0.56f,
                primaryColor);

            if (isBoss)
            {
                // Secondary bright inner flash ring for boss defeat weight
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
                PlayCameraKick(0.35f);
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

            // Inward-spiraling energy motes
            const int moteCount = 9;
            for (int i = 0; i < moteCount; i++)
            {
                float angle = (i / (float)moteCount) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float dist = Random.Range(1.8f, 2.7f);
                GameObject obj = new GameObject("EntranceConvergeMote");
                obj.transform.SetParent(transform, false);
                SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
                sr.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
                ApplySorting(sr, 2);

                _convergeMotes.Add(new ConvergeMote
                {
                    Transform = obj.transform,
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
            GameObject obj = new GameObject("DashAfterimageGhost");
            obj.transform.SetParent(transform, false);
            obj.transform.position = new Vector3(position.x, position.y, 0f);
            obj.transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
            obj.transform.localScale = scale;

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            sr.color = color;
            ApplySorting(sr, 0);

            _ghosts.Add(new GhostTrail
            {
                Transform = obj.transform,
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

            for (int i = 0; i < safeCount; i++)
            {
                GameObject obj = new GameObject("FlyingMassOrb");
                obj.transform.SetParent(transform, false);
                obj.transform.position = new Vector3(origin.x, origin.y, 0f);

                SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
                sr.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
                sr.color = c;
                ApplySorting(sr, 3);

                float side = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.75f, 1.75f);
                Vector2 mid = Vector2.Lerp(origin, targetPos, 0.35f) + perp * side + Random.insideUnitCircle * 0.45f;

                _massOrbs.Add(new MassOrb
                {
                    Transform = obj.transform,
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
            GameObject obj = new GameObject("CombatShard");
            obj.transform.SetParent(transform, false);
            obj.transform.position = new Vector3(position.x, position.y, 0f);
            obj.transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
            obj.transform.localScale = startScale;

            EnsureRingMaterial();
            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            if (_ringMaterial != null)
                sr.sharedMaterial = _ringMaterial;
            sr.color = color;
            ApplySorting(sr, 3);

            _shards.Add(new ShardParticle
            {
                Transform = obj.transform,
                Renderer = sr,
                Velocity = velocity,
                SpinSpeed = spinSpeed,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartScale = startScale,
                BaseColor = color,
                Drag = drag
            });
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
            EnsureRingMaterial();
            GameObject obj = new GameObject("CombatRingPulse");
            obj.transform.SetParent(transform, false);
            LineRenderer lr = obj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = RingSegments;
            lr.numCornerVertices = 2;
            if (_ringMaterial != null)
                lr.sharedMaterial = _ringMaterial;

            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                lr.sortingLayerName = DropletsSortingLayerName;
                lr.sortingOrder = 2;
            }
            else
            {
                lr.sortingOrder = 7;
            }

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
                    if (s.Transform != null)
                        Destroy(s.Transform.gameObject);
                    _shards.RemoveAt(i);
                    continue;
                }

                s.Velocity *= Mathf.Exp(-s.Drag * dt);
                Vector3 pos = s.Transform.position;
                pos.x += s.Velocity.x * dt;
                pos.y += s.Velocity.y * dt;
                s.Transform.position = pos;
                s.Transform.Rotate(0f, 0f, s.SpinSpeed * dt);

                float scaleT = 1f - t * t;
                s.Transform.localScale = s.StartScale * Mathf.Max(0.05f, scaleT);
                Color c = s.BaseColor;
                c.a = (1f - t) * (1f - t);
                s.Renderer.color = c;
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
                    if (r.Line != null)
                        Destroy(r.Line.gameObject);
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
                    float a = s * Mathf.PI * 2f / RingSegments;
                    r.Line.SetPosition(
                        s,
                        new Vector3(
                            r.Center.x + Mathf.Cos(a) * radius,
                            r.Center.y + Mathf.Sin(a) * radius,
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
                    if (m.Transform != null)
                        Destroy(m.Transform.gameObject);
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
                    if (orb.Transform != null)
                        Destroy(orb.Transform.gameObject);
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
                    if (g.Transform != null)
                        Destroy(g.Transform.gameObject);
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
