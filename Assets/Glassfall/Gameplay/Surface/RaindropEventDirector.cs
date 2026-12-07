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
    public sealed class RaindropEventDirector : MonoBehaviour
    {
        private const int RingSegments = 32;
        private const string DropletsSortingLayerName = "Droplets";

        [Header("Timing")]
        [Min(1f)] [SerializeField] private float spawnIntervalSeconds = 6.8f;
        [Min(0.4f)] [SerializeField] private float telegraphSeconds = 1.45f;

        [Header("Impact")]
        [Min(0.5f)] [SerializeField] private float catchRadius = 1.35f;
        [Min(0.5f)] [SerializeField] private float splashWetnessRadius = 2.15f;
        [Range(0.1f, 1f)] [SerializeField] private float splashWetnessAmount = 0.85f;
        [Min(0f)] [SerializeField] private float catchMassReward = 1.15f;

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private SplitLinkSystem _linkSystem;
        private SplitLinkCombat _combat;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;

        private float _nextDropAt;
        private Material _ringMaterial;
        private readonly List<PendingDrop> _drops = new List<PendingDrop>(4);

        private sealed class PendingDrop
        {
            public Vector2 Position;
            public float Elapsed;
            public bool Landed;
            public bool Caught;
            public LineRenderer Ring;
        }

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkSystem link,
            SplitLinkCombat combat,
            WetnessField wetness,
            ContaminationSystem contamination,
            Collider2D bounds)
        {
            _runController = run;
            _splitSystem = split;
            _linkSystem = link;
            _combat = combat;
            _wetnessField = wetness;
            _contamination = contamination;
            _playableBounds = bounds;
            _nextDropAt = Time.time + 3.5f;
        }

        public void SetNeonWorldPacing(bool isNeonWorld)
        {
            spawnIntervalSeconds = isNeonWorld ? 5.2f : 6.8f;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _drops.Count; i++)
            {
                if (_drops[i].Ring != null)
                    Destroy(_drops[i].Ring.gameObject);
            }
            _drops.Clear();
        }

        private void OnDestroy()
        {
            ClearAll();
            if (_ringMaterial != null)
            {
                Destroy(_ringMaterial);
                _ringMaterial = null;
            }
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f)
                return;

            if (!IsActiveGameplayPhase())
            {
                if (_drops.Count > 0)
                    ClearAll();
                return;
            }

            if (Time.time >= _nextDropAt && _drops.Count < 2)
            {
                SpawnRaindropTelegraph();
                _nextDropAt = Time.time + spawnIntervalSeconds;
            }

            UpdateDrops(Time.deltaTime);
        }

        private bool IsActiveGameplayPhase()
        {
            if (_runController == null || BossEncounterDirector.IsBossIntroActive)
                return false;

            MicroRunPhase phase = _runController.Phase;
            return phase == MicroRunPhase.Preparation ||
                   phase == MicroRunPhase.ArmResonance ||
                   phase == MicroRunPhase.Encounter ||
                   phase == MicroRunPhase.Recovery;
        }

        private void SpawnRaindropTelegraph()
        {
            if (_playableBounds == null)
                return;

            Bounds b = _playableBounds.bounds;
            const float margin = 1.4f;
            float minX = b.min.x + margin;
            float maxX = b.max.x - margin;
            float minY = b.min.y + margin;
            float maxY = b.max.y - margin;
            if (minX >= maxX || minY >= maxY)
                return;

            Vector2 playerPos = GetPlayerFocus();
            Vector2 chosen = b.center;
            BossEncounterDirector bossDirector = BossEncounterDirector.Instance;
            bool inSealedArena = bossDirector != null && bossDirector.IsSealActive;
            if (inSealedArena)
            {
                Vector2 arenaCenter = bossDirector.ArenaCenter;
                float safeRadius = Mathf.Max(1.5f, bossDirector.ArenaRadius - 1.25f);
                chosen = arenaCenter;
                for (int i = 0; i < 12; i++)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float distFromCenter = Mathf.Sqrt(Random.Range(0.08f, 1f)) * safeRadius;
                    Vector2 candidate = arenaCenter + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * distFromCenter;
                    candidate.x = Mathf.Clamp(candidate.x, minX, maxX);
                    candidate.y = Mathf.Clamp(candidate.y, minY, maxY);
                    float d = Vector2.Distance(candidate, playerPos);
                    if (d >= 1.8f && d <= 5.8f)
                    {
                        chosen = candidate;
                        break;
                    }
                    chosen = candidate;
                }
            }
            else
            {
                for (int i = 0; i < 12; i++)
                {
                    Vector2 candidate = new Vector2(
                        Random.Range(minX, maxX),
                        Random.Range(minY, maxY));
                    float d = Vector2.Distance(candidate, playerPos);
                    if (d >= 2.2f && d <= 7.2f)
                    {
                        chosen = candidate;
                        break;
                    }
                    chosen = candidate;
                }
            }

            EnsureMaterial();
            GameObject obj = new GameObject("RaindropTelegraphRing");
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
                lr.sortingOrder = 0;
            }
            else
            {
                lr.sortingOrder = 3;
            }

            _drops.Add(new PendingDrop
            {
                Position = chosen,
                Elapsed = 0f,
                Landed = false,
                Caught = false,
                Ring = lr
            });
        }

        private void UpdateDrops(float dt)
        {
            const float splashDuration = 0.32f;

            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                PendingDrop drop = _drops[i];
                drop.Elapsed += dt;

                if (!drop.Landed)
                {
                    float t = Mathf.Clamp01(drop.Elapsed / Mathf.Max(telegraphSeconds, 0.1f));
                    float radius = Mathf.Lerp(catchRadius * 1.35f, 0.18f, t);
                    Color c = Color.Lerp(
                        new Color(0.45f, 0.90f, 1.25f, 0.28f),
                        new Color(0.75f, 1.45f, 1.65f, 0.92f),
                        t);
                    UpdateRingGeometry(drop.Ring, drop.Position, radius, Mathf.Lerp(0.035f, 0.085f, t), c);

                    if (t >= 1f)
                    {
                        LandRaindrop(drop);
                        drop.Landed = true;
                        drop.Elapsed = 0f;
                    }
                }
                else
                {
                    float t = Mathf.Clamp01(drop.Elapsed / splashDuration);
                    if (t >= 1f || drop.Ring == null)
                    {
                        if (drop.Ring != null)
                            Destroy(drop.Ring.gameObject);
                        _drops.RemoveAt(i);
                        continue;
                    }

                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    float radius = Mathf.Lerp(0.25f, splashWetnessRadius, eased);
                    Color c = drop.Caught
                        ? new Color(0.45f, 1.65f, 1.25f, (1f - t) * 0.95f)
                        : new Color(0.55f, 1.25f, 1.55f, (1f - t) * 0.75f);
                    UpdateRingGeometry(drop.Ring, drop.Position, radius, Mathf.Lerp(0.11f, 0.02f, t), c);
                }
            }
        }

        private void LandRaindrop(PendingDrop drop)
        {
            _wetnessField?.DepositWorld(drop.Position, splashWetnessRadius, splashWetnessAmount);

            bool playerCaught = IsPlayerInside(drop.Position, catchRadius);
            drop.Caught = playerCaught;
            CombatVfxDirector.GetOrCreate()?.PlayWaterSplashDroplets(
                drop.Position,
                playerCaught ? 9 : 6,
                playerCaught ? 1.15f : 0.95f);
            if (playerCaught)
            {
                if (_linkSystem != null)
                    _linkSystem.TryAddCombinedMassReward(catchMassReward);
                else if (_splitSystem != null && _splitSystem.PrimaryController != null)
                    _splitSystem.PrimaryController.SetMass(_splitSystem.PrimaryController.CurrentMass + catchMassReward);

                _contamination?.ApplyNeutralCleanse();
            }

            _combat?.ApplyAmbientBurstInRadius(drop.Position, catchRadius, 0.85f, 0.55f);
        }

        private bool IsPlayerInside(Vector2 center, float radius)
        {
            if (_splitSystem == null)
                return false;

            if (_splitSystem.PrimaryController != null &&
                Vector2.Distance(_splitSystem.PrimaryController.transform.position, center) <=
                radius + _splitSystem.PrimaryController.CurrentRadius)
            {
                return true;
            }

            if (_splitSystem.IsSplit &&
                _splitSystem.MirrorController != null &&
                Vector2.Distance(_splitSystem.MirrorController.transform.position, center) <=
                radius + _splitSystem.MirrorController.CurrentRadius)
            {
                return true;
            }

            return false;
        }

        private Vector2 GetPlayerFocus()
        {
            if (_splitSystem == null || _splitSystem.PrimaryTransform == null)
                return Vector2.zero;

            Vector2 pos = _splitSystem.PrimaryTransform.position;
            if (_splitSystem.IsSplit && _splitSystem.MirrorTransform != null)
                pos = Vector2.Lerp(pos, _splitSystem.MirrorTransform.position, 0.5f);
            return pos;
        }

        private static void UpdateRingGeometry(
            LineRenderer lr,
            Vector2 center,
            float radius,
            float width,
            Color color)
        {
            if (lr == null)
                return;

            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                lr.SetPosition(
                    i,
                    new Vector3(
                        center.x + Mathf.Cos(a) * radius,
                        center.y + Mathf.Sin(a) * radius,
                        0f));
            }
        }

        private void EnsureMaterial()
        {
            if (_ringMaterial != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _ringMaterial = new Material(shader) { name = "RaindropEvent_RingMat" };
        }
    }
}
