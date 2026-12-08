using System.Collections.Generic;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    [DisallowMultipleComponent]
    public sealed class DynamicGlassEventDirector : MonoBehaviour
    {
        private const int GoldenDropletCount = 7;
        private const float GoldenDropletMassReward = 1.8f;
        private const float GoldenDropletAvalancheCharge = 0.18f;
        private const int GoldenDropletXpReward = 15;
        private const float GoldenDropletPickupRadius = 0.62f;

        private const int FaultLineCount = 2;
        private const float FaultLineHalfLength = 1.45f;
        private const float FaultEnemyTriggerDistance = 0.95f;
        private const float FaultLinkTriggerDistance = 0.55f;
        private const float FaultBurstRadius = 2.60f;
        private const float FaultBurstDamage = 4.20f;
        private const float FaultBurstKnockback = 1.45f;

        private const float GridSurgeLinkDamageMultiplier = 1.40f;
        private const float GridSurgeEnemySpeedMultiplier = 1.25f;

        private const float CryoGaleEnemyWindSpeed = 1.65f;
        private const float CryoGaleTailwindMultiplier = 1.18f;

        private struct GoldenDropletNode
        {
            public Vector2 Position;
            public bool Collected;
            public GameObject Visual;
        }

        private struct FaultLineNode
        {
            public Vector2 Start;
            public Vector2 End;
            public bool Detonated;
            public GameObject Visual;
        }

        private readonly List<GoldenDropletNode> _goldenDroplets = new List<GoldenDropletNode>(8);
        private readonly List<FaultLineNode> _faultLines = new List<FaultLineNode>(2);
        private readonly List<GameObject> _windStreakVisuals = new List<GameObject>(8);
        private readonly List<Vector2> _enemyPosScratch = new List<Vector2>(12);

        private MicroRunController _run;
        private DropletSplitSystem _split;
        private SplitLinkSystem _link;
        private SplitLinkCombat _combat;
        private EncounterSupportDirector _support;
        private ArcHunter _arcHunter;
        private AvalancheRushSystem _avalanche;
        private Collider2D _playableBounds;
        private Material _sharedLineMaterial;

        private DynamicGlassEventType _activeEvent = DynamicGlassEventType.None;
        private DynamicGlassEventType _previousEvent = DynamicGlassEventType.None;
        private DynamicGlassEventSpec _activeSpec;
        private float _remainingSeconds;
        private float _elapsedSeconds;
        private int _triggeredForEncounter = -1;
        private int _triggersThisEncounter;
        private bool _relentlessEventsEnabled;
        private float _windSign = 1f;
        private int _collectedGoldenCount;
        private int _detonatedFaultCount;

        private GUIStyle _bannerTitleStyle;
        private GUIStyle _bannerSubStyle;

        public DynamicGlassEventType ActiveEvent => _activeEvent;
        public float RemainingSeconds => Mathf.Max(0f, _remainingSeconds);
        public float DurationSeconds => _activeSpec.DurationSeconds;
        public bool IsEventActive => _activeEvent != DynamicGlassEventType.None;
        public int CollectedGoldenDropletCount => _collectedGoldenCount;
        public int DetonatedFaultLineCount => _detonatedFaultCount;
        public Vector2 ActiveWindDirection => _activeEvent == DynamicGlassEventType.CryoGale
            ? new Vector2(_windSign, 0f)
            : Vector2.zero;

        public int ActiveGoldenDropletCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _goldenDroplets.Count; i++)
                {
                    if (!_goldenDroplets[i].Collected)
                        count++;
                }
                return count;
            }
        }

        public int ArmedFaultLineCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _faultLines.Count; i++)
                {
                    if (!_faultLines[i].Detonated)
                        count++;
                }
                return count;
            }
        }

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkSystem link,
            SplitLinkCombat combat,
            EncounterSupportDirector support,
            ArcHunter arcHunter,
            AvalancheRushSystem avalanche,
            Collider2D playableBounds)
        {
            _run = run;
            _split = split;
            _link = link;
            _combat = combat;
            _support = support;
            _arcHunter = arcHunter;
            _avalanche = avalanche;
            _playableBounds = playableBounds;
        }

        public void SetRelentlessEventsEnabled(bool enabled)
        {
            _relentlessEventsEnabled = enabled;
        }

        public bool RelentlessEventsEnabled => _relentlessEventsEnabled;
        public int TriggersThisEncounter => _triggersThisEncounter;

        public void ResetForNewRun()
        {
            ClearActiveEvent();
            _previousEvent = DynamicGlassEventType.None;
            _triggeredForEncounter = -1;
            _triggersThisEncounter = 0;
        }

        public void ResetForNewEncounter()
        {
            ClearActiveEvent();
            _triggeredForEncounter = -1;
            _triggersThisEncounter = 0;
        }

        public void TriggerEventForTest(DynamicGlassEventType type)
        {
            StartEvent(type);
        }

        public void StepForTest(float dt)
        {
            StepActiveEvent(Mathf.Max(0f, dt));
        }

        private void OnDisable()
        {
            ClearActiveEvent();
        }

        private void OnDestroy()
        {
            ClearActiveEvent();
            if (_sharedLineMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_sharedLineMaterial);
                else
                    DestroyImmediate(_sharedLineMaterial);
                _sharedLineMaterial = null;
            }
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f)
                return;

            if (_run != null)
            {
                bool isWorldBoss = (_arcHunter != null && _arcHunter.IsWorldBoss) ||
                                   (BossEncounterDirector.Instance != null && BossEncounterDirector.Instance.IsBossFightOrIntroActive);
                bool invalidPhase = _run.Phase == MicroRunPhase.RewardChoice ||
                                    _run.Phase == MicroRunPhase.Complete ||
                                    _run.Phase == MicroRunPhase.Failed ||
                                    _run.Phase == MicroRunPhase.ChooseBuild ||
                                    isWorldBoss;
                if (invalidPhase)
                {
                    if (_activeEvent != DynamicGlassEventType.None)
                        ClearActiveEvent();
                    return;
                }

                bool encounterEligible = _relentlessEventsEnabled
                    ? !isWorldBoss
                    : DynamicGlassEventRules.IsEncounterEligible(_run.CurrentEncounter, isWorldBoss);
                int maxTriggers = _relentlessEventsEnabled ? 2 : 1;
                if (_triggeredForEncounter != _run.CurrentEncounter)
                {
                    _triggeredForEncounter = _run.CurrentEncounter;
                    _triggersThisEncounter = 0;
                }

                if (_activeEvent == DynamicGlassEventType.None &&
                    _run.IsWaveAssaultActive &&
                    encounterEligible &&
                    _triggersThisEncounter < maxTriggers)
                {
                    bool firstTrigger = _triggersThisEncounter == 0 &&
                        (_run.WaveProgress01 >= (_relentlessEventsEnabled ? 0.30f : 0.35f) ||
                         (_support != null && _support.WaveElapsedSeconds >= 10.0f));
                    bool secondTrigger = _triggersThisEncounter == 1 &&
                        _relentlessEventsEnabled &&
                        _run.WaveProgress01 >= 0.72f;
                    if (firstTrigger || secondTrigger)
                    {
                        _triggersThisEncounter++;
                        DynamicGlassEventType picked = DynamicGlassEventRules.PickEventForEncounter(
                            _run.RunSeed + _triggersThisEncounter * 97,
                            _run.CurrentEncounter,
                            _previousEvent);
                        _previousEvent = picked;
                        StartEvent(picked);
                    }
                }
            }

            if (_activeEvent != DynamicGlassEventType.None)
                StepActiveEvent(Time.deltaTime);
        }

        private void StartEvent(DynamicGlassEventType type)
        {
            ClearActiveEvent();
            if (type == DynamicGlassEventType.None)
                return;

            _activeEvent = type;
            _activeSpec = DynamicGlassEventRules.GetSpec(type);
            _remainingSeconds = _activeSpec.DurationSeconds;
            _elapsedSeconds = 0f;
            _collectedGoldenCount = 0;
            _detonatedFaultCount = 0;

            int seed = (_run != null ? _run.RunSeed : 1337) ^ ((_run != null ? _run.CurrentEncounter : 2) * 7919) ^ ((int)type * 313);
            System.Random rng = new System.Random(seed);

            switch (type)
            {
                case DynamicGlassEventType.GoldenDownpour:
                    GlassfallAudioDirector.PlayEventGoldenDownpour();
                    SpawnGoldenDroplets(rng);
                    break;

                case DynamicGlassEventType.PressureFracture:
                    GlassfallAudioDirector.PlayEventPressureFracture();
                    SpawnFaultLines(rng);
                    break;

                case DynamicGlassEventType.GridSurge:
                    GlassfallAudioDirector.PlayEventGridSurge();
                    _combat?.SetEventDamageMultiplier(GridSurgeLinkDamageMultiplier);
                    _support?.SetEventSpeedMultiplier(GridSurgeEnemySpeedMultiplier);
                    if (_arcHunter != null && !_arcHunter.IsWorldBoss)
                        _arcHunter.SetEventModifiers(GridSurgeEnemySpeedMultiplier, Vector2.zero);
                    break;

                case DynamicGlassEventType.CryoGale:
                    GlassfallAudioDirector.PlayEventCryoGale();
                    _windSign = (rng.Next(0, 2) == 0) ? 1f : -1f;
                    Vector2 windVel = new Vector2(_windSign * CryoGaleEnemyWindSpeed, 0f);
                    _support?.SetEventWindVelocity(windVel);
                    if (_arcHunter != null && !_arcHunter.IsWorldBoss)
                        _arcHunter.SetEventModifiers(1f, windVel);
                    SpawnWindStreaks(rng);
                    break;
            }
        }

        private void StepActiveEvent(float dt)
        {
            if (_activeEvent == DynamicGlassEventType.None)
                return;

            _elapsedSeconds += dt;
            _remainingSeconds -= dt;

            switch (_activeEvent)
            {
                case DynamicGlassEventType.GoldenDownpour:
                    StepGoldenDownpour();
                    break;

                case DynamicGlassEventType.PressureFracture:
                    StepPressureFracture();
                    break;

                case DynamicGlassEventType.CryoGale:
                    StepCryoGale(dt);
                    break;
            }

            if (_remainingSeconds <= 0f)
                ClearActiveEvent();
        }

        private void StepGoldenDownpour()
        {
            DropletController primary = _split != null ? _split.PrimaryController : null;
            DropletController mirror = (_split != null && _split.IsSplit) ? _split.MirrorController : null;

            int remaining = 0;
            for (int i = 0; i < _goldenDroplets.Count; i++)
            {
                GoldenDropletNode node = _goldenDroplets[i];
                if (node.Collected)
                    continue;

                bool picked = IsDropletTouchingPoint(primary, node.Position, GoldenDropletPickupRadius) ||
                              IsDropletTouchingPoint(mirror, node.Position, GoldenDropletPickupRadius);
                if (picked)
                {
                    node.Collected = true;
                    DestroyVisualObject(node.Visual);
                    node.Visual = null;
                    _goldenDroplets[i] = node;
                    _collectedGoldenCount++;

                    if (_link != null)
                        _link.TryAddCombinedMassReward(GoldenDropletMassReward);
                    else if (primary != null)
                        primary.SetMass(primary.CurrentMass + GoldenDropletMassReward);

                    _avalanche?.AddCharge(GoldenDropletAvalancheCharge);
                    MetaProgressionStore.AwardXp(GoldenDropletXpReward, flushToDisk: false);
                    GlassfallAudioDirector.PlayCollectPlip(1.24f, 0.85f);
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        node.Position,
                        new Color(1.85f, 1.48f, 0.35f, 1f),
                        7,
                        1.15f);
                }
                else
                {
                    remaining++;
                    if (node.Visual != null)
                    {
                        float pulse = 1f + Mathf.Sin(_elapsedSeconds * 8f + i * 1.1f) * 0.12f;
                        node.Visual.transform.localScale = new Vector3(pulse, pulse, 1f);
                    }
                }
            }

            if (remaining == 0 && _goldenDroplets.Count > 0)
                ClearActiveEvent();
        }

        private void StepPressureFracture()
        {
            _enemyPosScratch.Clear();
            _support?.CopyActiveEnemyPositions(_enemyPosScratch);
            if (_arcHunter != null && _arcHunter.IsActiveTarget && !_arcHunter.IsDefeated && !_arcHunter.IsWorldBoss)
                _enemyPosScratch.Add(_arcHunter.Position);

            Vector2 linkStart = Vector2.zero;
            Vector2 linkEnd = Vector2.zero;
            bool hasSplitLink = _link != null && _link.TryGetFullSegment(out linkStart, out linkEnd);
            Vector2 linkMid = hasSplitLink ? (linkStart + linkEnd) * 0.5f : Vector2.zero;

            int armed = 0;
            for (int i = 0; i < _faultLines.Count; i++)
            {
                FaultLineNode fault = _faultLines[i];
                if (fault.Detonated)
                    continue;

                bool triggered = false;
                if (hasSplitLink &&
                    (DistancePointToSegment(linkMid, fault.Start, fault.End) <= FaultLinkTriggerDistance ||
                     SegmentsIntersectOrNear(linkStart, linkEnd, fault.Start, fault.End, FaultLinkTriggerDistance)))
                {
                    triggered = true;
                }
                else
                {
                    for (int e = 0; e < _enemyPosScratch.Count; e++)
                    {
                        if (DistancePointToSegment(_enemyPosScratch[e], fault.Start, fault.End) <= FaultEnemyTriggerDistance)
                        {
                            triggered = true;
                            break;
                        }
                    }
                }

                if (triggered)
                {
                    fault.Detonated = true;
                    DestroyVisualObject(fault.Visual);
                    fault.Visual = null;
                    _faultLines[i] = fault;
                    _detonatedFaultCount++;

                    Vector2 center = (fault.Start + fault.End) * 0.5f;
                    // Heavy burst: shatters FrostShell & Armored Mini-Bosses and cleanly vaporizes SplitLeech!
                    _combat?.ApplyBurstInRadius(center, FaultBurstRadius, FaultBurstDamage, FaultBurstKnockback);
                    GlassfallAudioDirector.PlayEventPressureFracture();
                    CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                    vfx?.PlayHeatPulseBurst(center, FaultBurstRadius);
                    vfx?.PlayHitSparks(center, new Color(1.85f, 0.72f, 0.25f, 1f), 14, 1.45f);
                }
                else
                {
                    armed++;
                    if (fault.Visual != null)
                    {
                        LineRenderer lr = fault.Visual.GetComponent<LineRenderer>();
                        if (lr != null)
                        {
                            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsedSeconds * 11f + i * 2.1f);
                            Color col = Color.Lerp(
                                new Color(1.45f, 0.45f, 0.16f, 0.68f),
                                new Color(1.90f, 1.25f, 0.45f, 0.96f),
                                pulse);
                            lr.startColor = col;
                            lr.endColor = col;
                        }
                    }
                }
            }

            if (armed == 0 && _faultLines.Count > 0)
                ClearActiveEvent();
        }

        private void StepCryoGale(float dt)
        {
            Vector2 windDir = new Vector2(_windSign, 0f);
            UpdateDropletTailwind(_split != null ? _split.PrimaryController : null, windDir);
            UpdateDropletTailwind((_split != null && _split.IsSplit) ? _split.MirrorController : null, windDir);

            // Animate lateral frost streaks cleanly inside playable bounds
            if (_playableBounds != null)
            {
                Bounds b = _playableBounds.bounds;
                for (int i = 0; i < _windStreakVisuals.Count; i++)
                {
                    GameObject streak = _windStreakVisuals[i];
                    if (streak == null)
                        continue;

                    Vector3 p = streak.transform.position;
                    p.x += _windSign * (7.5f + (i % 3) * 1.4f) * dt;
                    if (_windSign > 0f && p.x > b.max.x + 1.2f)
                        p.x = b.min.x - 1.2f;
                    else if (_windSign < 0f && p.x < b.min.x - 1.2f)
                        p.x = b.max.x + 1.2f;
                    streak.transform.position = p;
                }
            }
        }

        private static void UpdateDropletTailwind(DropletController droplet, Vector2 windDir)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            float aligned = Vector2.Dot(droplet.CurrentVelocity, windDir);
            droplet.SetExternalWindBoost(aligned > 0.35f ? CryoGaleTailwindMultiplier : 1f);
        }

        public void ClearActiveEvent()
        {
            DynamicGlassEventType ending = _activeEvent;
            _activeEvent = DynamicGlassEventType.None;
            _remainingSeconds = 0f;
            _elapsedSeconds = 0f;

            if (ending == DynamicGlassEventType.GridSurge || ending == DynamicGlassEventType.CryoGale)
            {
                _combat?.SetEventDamageMultiplier(1f);
                _support?.SetEventSpeedMultiplier(1f);
                _support?.SetEventWindVelocity(Vector2.zero);
                if (_arcHunter != null && !_arcHunter.IsWorldBoss)
                    _arcHunter.SetEventModifiers(1f, Vector2.zero);
            }

            if (_split != null)
            {
                _split.PrimaryController?.SetExternalWindBoost(1f);
                _split.MirrorController?.SetExternalWindBoost(1f);
            }

            for (int i = 0; i < _goldenDroplets.Count; i++)
                DestroyVisualObject(_goldenDroplets[i].Visual);
            _goldenDroplets.Clear();

            for (int i = 0; i < _faultLines.Count; i++)
                DestroyVisualObject(_faultLines[i].Visual);
            _faultLines.Clear();

            for (int i = 0; i < _windStreakVisuals.Count; i++)
                DestroyVisualObject(_windStreakVisuals[i]);
            _windStreakVisuals.Clear();
        }

        private void SpawnGoldenDroplets(System.Random rng)
        {
            Bounds b = GetEffectiveBounds();
            Vector2 playerPos = GetPlayerFocusPos();
            float padX = Mathf.Min(1.2f, b.extents.x * 0.25f);
            float padY = Mathf.Min(1.1f, b.extents.y * 0.25f);

            for (int i = 0; i < GoldenDropletCount; i++)
            {
                Vector2 chosen = b.center;
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    float x = Mathf.Lerp(b.min.x + padX, b.max.x - padX, (float)rng.NextDouble());
                    float y = Mathf.Lerp(b.min.y + padY, b.max.y - padY, (float)rng.NextDouble());
                    Vector2 candidate = new Vector2(x, y);
                    if (Vector2.Distance(candidate, playerPos) < 1.8f && attempt < 7)
                        continue;

                    bool tooClose = false;
                    for (int k = 0; k < _goldenDroplets.Count; k++)
                    {
                        if (Vector2.Distance(candidate, _goldenDroplets[k].Position) < 1.45f)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    chosen = candidate;
                    if (!tooClose)
                        break;
                }

                GameObject vis = CreateGoldenDropletVisual(chosen, i);
                _goldenDroplets.Add(new GoldenDropletNode
                {
                    Position = chosen,
                    Collected = false,
                    Visual = vis
                });
            }
        }

        private void SpawnFaultLines(System.Random rng)
        {
            Bounds b = GetEffectiveBounds();
            float padX = Mathf.Min(1.8f, b.extents.x * 0.30f);
            float padY = Mathf.Min(1.4f, b.extents.y * 0.30f);

            for (int i = 0; i < FaultLineCount; i++)
            {
                float x = Mathf.Lerp(b.min.x + padX, b.max.x - padX, i == 0 ? 0.30f : 0.70f);
                float y = Mathf.Lerp(b.min.y + padY, b.max.y - padY, 0.28f + (float)rng.NextDouble() * 0.44f);
                float angle = ((float)rng.NextDouble() - 0.5f) * 1.15f + (i == 0 ? 0.35f : -0.35f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 center = new Vector2(x, y);
                Vector2 start = center - dir * FaultLineHalfLength;
                Vector2 end = center + dir * FaultLineHalfLength;

                GameObject vis = CreateFaultLineVisual(start, end, i);
                _faultLines.Add(new FaultLineNode
                {
                    Start = start,
                    End = end,
                    Detonated = false,
                    Visual = vis
                });
            }
        }

        private void SpawnWindStreaks(System.Random rng)
        {
            Bounds b = GetEffectiveBounds();
            const int streakCount = 7;
            Material mat = GetSharedLineMaterial();
            for (int i = 0; i < streakCount; i++)
            {
                GameObject obj = new GameObject($"CryoGaleStreak_{i}");
                obj.transform.SetParent(transform, false);
                float x = Mathf.Lerp(b.min.x, b.max.x, (float)rng.NextDouble());
                float y = Mathf.Lerp(b.min.y + 0.6f, b.max.y - 0.6f, (i + 0.5f) / streakCount);
                obj.transform.position = new Vector3(x, y, 0f);

                LineRenderer lr = obj.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 2;
                lr.startWidth = 0.045f;
                lr.endWidth = 0.015f;
                lr.sortingOrder = 2;
                if (mat != null)
                    lr.sharedMaterial = mat;
                Color c = new Color(0.55f, 1.35f, 1.65f, 0.45f);
                lr.startColor = c;
                lr.endColor = new Color(c.r, c.g, c.b, 0.05f);
                lr.SetPosition(0, Vector3.zero);
                lr.SetPosition(1, new Vector3(-_windSign * 1.75f, 0f, 0f));
                _windStreakVisuals.Add(obj);
            }
        }

        private GameObject CreateGoldenDropletVisual(Vector2 pos, int idx)
        {
            GameObject obj = new GameObject($"GoldenDroplet_{idx}");
            obj.transform.SetParent(transform, false);
            obj.transform.position = new Vector3(pos.x, pos.y, 0f);

            LineRenderer lr = obj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            const int segs = 16;
            lr.positionCount = segs;
            lr.startWidth = 0.075f;
            lr.endWidth = 0.075f;
            lr.sortingOrder = 5;
            Material mat = GetSharedLineMaterial();
            if (mat != null)
                lr.sharedMaterial = mat;
            Color gold = new Color(1.85f, 1.48f, 0.35f, 0.95f);
            lr.startColor = gold;
            lr.endColor = gold;
            for (int s = 0; s < segs; s++)
            {
                float a = s * Mathf.PI * 2f / segs;
                lr.SetPosition(s, new Vector3(Mathf.Cos(a) * 0.28f, Mathf.Sin(a) * 0.28f, 0f));
            }
            return obj;
        }

        private GameObject CreateFaultLineVisual(Vector2 start, Vector2 end, int idx)
        {
            GameObject obj = new GameObject($"PressureFault_{idx}");
            obj.transform.SetParent(transform, false);
            LineRenderer lr = obj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 4;
            lr.startWidth = 0.11f;
            lr.endWidth = 0.11f;
            lr.sortingOrder = 3;
            Material mat = GetSharedLineMaterial();
            if (mat != null)
                lr.sharedMaterial = mat;
            Color col = new Color(1.65f, 0.68f, 0.22f, 0.88f);
            lr.startColor = col;
            lr.endColor = col;

            Vector2 dir = (end - start).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            lr.SetPosition(0, start);
            lr.SetPosition(1, Vector2.Lerp(start, end, 0.35f) + perp * 0.14f);
            lr.SetPosition(2, Vector2.Lerp(start, end, 0.68f) - perp * 0.14f);
            lr.SetPosition(3, end);
            return obj;
        }

        private Material GetSharedLineMaterial()
        {
            if (_sharedLineMaterial != null)
                return _sharedLineMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _sharedLineMaterial = new Material(shader) { name = "DynamicGlassEvent_LineMat" };
            return _sharedLineMaterial;
        }

        private Bounds GetEffectiveBounds()
        {
            if (_playableBounds != null)
                return _playableBounds.bounds;
            return new Bounds(Vector3.zero, new Vector3(12f, 7f, 1f));
        }

        private Vector2 GetPlayerFocusPos()
        {
            if (_split != null && _split.PrimaryTransform != null)
                return _split.PrimaryTransform.position;
            return Vector2.zero;
        }

        private static bool IsDropletTouchingPoint(DropletController droplet, Vector2 point, float pickupRadius)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return false;
            return Vector2.Distance(droplet.transform.position, point) <= pickupRadius + droplet.CurrentRadius;
        }

        private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= 0.00001f)
                return Vector2.Distance(point, a);

            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lenSq);
            return Vector2.Distance(point, a + ab * t);
        }

        private static bool SegmentsIntersectOrNear(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2, float threshold)
        {
            if (SegmentsIntersect(p1, p2, q1, q2))
                return true;

            float minDist = Mathf.Min(
                Mathf.Min(DistancePointToSegment(p1, q1, q2), DistancePointToSegment(p2, q1, q2)),
                Mathf.Min(DistancePointToSegment(q1, p1, p2), DistancePointToSegment(q2, p1, p2)));
            return minDist <= threshold;
        }

        private static bool SegmentsIntersect(Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2)
        {
            float d1 = Cross(b2 - b1, a1 - b1);
            float d2 = Cross(b2 - b1, a2 - b1);
            float d3 = Cross(a2 - a1, b1 - a1);
            float d4 = Cross(a2 - a1, b2 - a1);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
                   ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private static void DestroyVisualObject(GameObject obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;
            if (_activeEvent == DynamicGlassEventType.None ||
                PauseMenuOverlay.IsPaused ||
                RunSummaryOverlay.IsSummaryOpen ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen)
            {
                return;
            }

            if (_bannerTitleStyle == null)
            {
                _bannerTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _bannerTitleStyle.normal.textColor = Color.white;
            }
            if (_bannerSubStyle == null)
            {
                _bannerSubStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Normal,
                    alignment = TextAnchor.MiddleCenter
                };
                _bannerSubStyle.normal.textColor = new Color(0.90f, 0.96f, 1f, 0.92f);
            }

            // Positioned cleanly below top-center Wave/Mini-Boss bar + Room Buff pill (never overlaps!)
            float w = Mathf.Min(360f, Screen.width - 40f);
            const float h = 44f;
            float x = (Screen.width - w) * 0.5f;
            const float y = 114f;
            Rect rect = new Rect(x, y, w, h);

            float fadeAlpha = Mathf.Clamp01(Mathf.Min(_elapsedSeconds / 0.20f, _remainingSeconds / 0.35f));
            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPill(rect, _activeSpec.AccentColor, fadeAlpha * 0.94f, 0.28f);

            GUI.color = new Color(_activeSpec.AccentColor.r, _activeSpec.AccentColor.g, _activeSpec.AccentColor.b, fadeAlpha);
            string title = $"◆ {_activeSpec.TitleTr}  ·  {_remainingSeconds:0.0}s";
            GUI.Label(new Rect(rect.x + 10f, rect.y + 4f, rect.width - 20f, 17f), title, _bannerTitleStyle);

            GUI.color = new Color(0.94f, 0.98f, 1f, fadeAlpha * 0.92f);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 19f, rect.width - 20f, 15f), _activeSpec.SubtitleTr, _bannerSubStyle);

            float progress01 = _activeSpec.DurationSeconds > 0.01f
                ? Mathf.Clamp01(_remainingSeconds / _activeSpec.DurationSeconds)
                : 0f;
            Rect barRect = new Rect(rect.x + 14f, rect.yMax - 7f, rect.width - 28f, 3.5f);
            GlassUiTheme.DrawGlassBar(barRect, progress01, _activeSpec.AccentColor);
            GUI.color = prev;
        }
    }
}
