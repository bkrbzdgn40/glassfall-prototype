using System;
using System.Collections.Generic;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Rewards;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Builds
{
    [DisallowMultipleComponent]
    public sealed class LinkMorphController : MonoBehaviour
    {
        private const float TriCageTickInterval = 0.20f;
        private const float TriCageMinArea = 0.35f;
        private const float VolatileTrailCooldown = 1.35f;
        private const float SlingshotMinPeakSeparation = 2.20f;
        private const float SlingshotMinClosingSpeed = 1.25f;
        private const float SlingshotLaunchSpeed = 13.5f;
        private const float SlingshotDurationSeconds = 0.42f;
        private const float SlingshotRicochetRefresh = 0.14f;
        private const float EchoOrbitMaxRadius = 3.60f;
        private const float EchoOrbitMinRadius = 1.85f;
        private const float EchoOrbitMinAngularSpeed = 2.60f;
        private const float EchoOrbitMaxAngularSpeed = 5.60f;

        private readonly List<ISplitLinkTarget> _targetScratch = new List<ISplitLinkTarget>(16);
        private readonly HashSet<ISplitLinkTarget> _slingshotHitSet = new HashSet<ISplitLinkTarget>();
        private readonly List<Vector2> _volatileChainNodes = new List<Vector2>(8);

        private DropletSplitSystem _splitSystem;
        private SplitLinkSystem _linkSystem;
        private SplitLinkCombat _combat;
        private SnapMergeBurstSystem _snapMergeBurst;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private MidRunRewardController _rewardController;
        private ArcHunter _arcHunter;
        private Collider2D _playableBounds;

        private LinkMorphId _primaryMorph = LinkMorphId.TriPrismAnchor;
        private LinkMorphId _secondaryMorph = LinkMorphId.None;
        private int _morphOverdriveStacks;
        private int _unlockedEvolutionsMask;

        // TriPrismAnchor state
        private bool _triAnchorActive;
        private Vector2 _triAnchorPosition;
        private float _triTickTimer;
        private bool _triHadTrappedEnemies;
        private GameObject _triVisualRoot;
        private LineRenderer _triTriangleLine;
        private LineRenderer _triAnchorRing;

        // VolatileTrail state
        private float _volatileCooldown;
        private float _steamCleanseCooldown;
        private float _volatileArcFlashRemaining;
        private GameObject _volatileArcVisual;
        private LineRenderer _volatileArcLine;

        // SlingshotTether state
        private float _slingshotRemaining;
        private int _slingshotRicochetsLeft;
        private Vector2 _slingshotVelocity;
        private float _slingshotAfterimageCooldown;
        private int _slingshotLaunchCount;

        // EchoOrbit state
        private float _orbitAngle;
        private float _currentOrbitRadius = EchoOrbitMaxRadius;
        private float _currentOrbitAngularSpeed = EchoOrbitMinAngularSpeed;
        private GameObject _orbitVisualRoot;
        private LineRenderer _orbitRingLine;

        private Material _sharedLineMaterial;

        // Synergy Evolution toast UI state
        private SynergyEvolutionId _toastEvolution = SynergyEvolutionId.None;
        private float _toastRemaining;
        private GUIStyle _toastTitleStyle;
        private GUIStyle _toastSubStyle;

        public event Action<SynergyEvolutionId> SynergyEvolutionUnlocked;

        public LinkMorphId PrimaryMorph => _primaryMorph;
        public LinkMorphId SecondaryMorph => _secondaryMorph;
        public int MorphOverdriveStacks => _morphOverdriveStacks;
        public float MorphPowerMultiplier => EndlessLoopRules.GetMorphOverdriveMultiplier(_morphOverdriveStacks);
        public int UnlockedEvolutionsMask => _unlockedEvolutionsMask;
        public bool IsTriAnchorActive => _triAnchorActive;
        public Vector2 TriAnchorPosition => _triAnchorPosition;
        public bool IsSlingshotActive => _slingshotRemaining > 0.001f;
        public int SlingshotLaunchCount => _slingshotLaunchCount;
        public float CurrentOrbitRadius => _currentOrbitRadius;
        public float CurrentOrbitAngularSpeed => _currentOrbitAngularSpeed;
        public int LastVolatileChainCount => _volatileChainNodes.Count;

        public bool HasMorph(LinkMorphId id)
        {
            return id != LinkMorphId.None && (_primaryMorph == id || _secondaryMorph == id);
        }

        public bool HasEvolution(SynergyEvolutionId id)
        {
            return SynergyEvolutionRules.HasEvolution(_unlockedEvolutionsMask, id);
        }

        public void Configure(
            DropletSplitSystem split,
            SplitLinkSystem link,
            SplitLinkCombat combat,
            SnapMergeBurstSystem snapMerge,
            WetnessField wetness,
            ContaminationSystem contamination,
            MidRunRewardController rewards,
            ArcHunter hunter,
            Collider2D playableBounds)
        {
            Unsubscribe();
            _splitSystem = split;
            _linkSystem = link;
            _combat = combat;
            _snapMergeBurst = snapMerge;
            _wetnessField = wetness;
            _contamination = contamination;
            _rewardController = rewards;
            _arcHunter = hunter;
            _playableBounds = playableBounds;
            Subscribe();
            ApplyMorphRuntimeFlags();
            RefreshSynergyEvolutions(announce: false);
        }

        public void SelectPrimaryMorph(LinkMorphId id)
        {
            if (id == LinkMorphId.None)
                return;

            _primaryMorph = id;
            if (_secondaryMorph == _primaryMorph)
                _secondaryMorph = LinkMorphId.None;

            ApplyMorphRuntimeFlags();
            RefreshSynergyEvolutions(announce: false);
        }

        public void SelectSecondaryMorph(LinkMorphId id)
        {
            if (id == LinkMorphId.None || id == _primaryMorph)
                return;

            _secondaryMorph = id;
            ApplyMorphRuntimeFlags();
            RefreshSynergyEvolutions(announce: true);
        }

        public void AddLoopOverdriveStack()
        {
            _morphOverdriveStacks++;
        }

        public void ResetForNewRun(LinkMorphId defaultPrimary = LinkMorphId.None)
        {
            ClearTransientEffects();
            if (defaultPrimary != LinkMorphId.None)
                _primaryMorph = defaultPrimary;
            _secondaryMorph = LinkMorphId.None;
            _morphOverdriveStacks = 0;
            _unlockedEvolutionsMask = 0;
            _toastEvolution = SynergyEvolutionId.None;
            _toastRemaining = 0f;
            _slingshotLaunchCount = 0;
            ApplyMorphRuntimeFlags();
        }

        public void ClearTransientEffects()
        {
            _triAnchorActive = false;
            _triTickTimer = 0f;
            _triHadTrappedEnemies = false;
            _volatileCooldown = 0f;
            _steamCleanseCooldown = 0f;
            _volatileArcFlashRemaining = 0f;
            _volatileChainNodes.Clear();
            EndSlingshot();
            _combat?.SetMorphTickRateMultiplier(1f);
            HideVisuals();
        }

        public void RefreshSynergyEvolutions(bool announce = true)
        {
            if (_rewardController == null)
                return;

            RefreshSynergyEvolutionsFromRewards(_rewardController.SelectedOneTimeRewards, announce);
        }

        public void RefreshSynergyEvolutionsFromRewards(IReadOnlyList<MidRunReward> rewards, bool announce = true)
        {
            int nextMask = SynergyEvolutionRules.EvaluateUnlockedMask(_primaryMorph, _secondaryMorph, rewards);
            int newlyUnlocked = nextMask & ~_unlockedEvolutionsMask;
            _unlockedEvolutionsMask |= nextMask;

            if (newlyUnlocked == 0)
                return;

            for (int i = 1; i <= SynergyEvolutionRules.EvolutionCount; i++)
            {
                SynergyEvolutionId id = (SynergyEvolutionId)i;
                if (!SynergyEvolutionRules.HasEvolution(newlyUnlocked, id))
                    continue;

                if (announce)
                {
                    _toastEvolution = id;
                    _toastRemaining = 3.2f;
                    GlassfallAudioDirector.PlaySynergyEvolutionUnlock();
                }
                SynergyEvolutionUnlocked?.Invoke(id);
            }
        }

        public void StepForTest(float dt)
        {
            StepMorphs(Mathf.Max(0f, dt), isTestStep: true);
        }

        public void TriggerSlingshotForTest(Vector2 launchDirection)
        {
            Vector2 dir = launchDirection.sqrMagnitude > 0.0001f ? launchDirection.normalized : Vector2.right;
            StartSlingshotDash(dir);
        }

        public void TriggerTriAnchorForTest(Vector2 anchorPos)
        {
            _triAnchorPosition = anchorPos;
            _triAnchorActive = true;
            _triTickTimer = 0f;
            _triHadTrappedEnemies = false;
        }

        private void OnEnable()
        {
            Subscribe();
            ApplyMorphRuntimeFlags();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ClearTransientEffects();
            if (_splitSystem != null)
                _splitSystem.OrbitMirrorModeEnabled = false;
            if (_snapMergeBurst != null)
                _snapMergeBurst.SuppressKnockbackPush = false;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            ClearTransientEffects();
            DestroyObj(_triVisualRoot);
            DestroyObj(_volatileArcVisual);
            DestroyObj(_orbitVisualRoot);
            if (_sharedLineMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_sharedLineMaterial);
                else
                    DestroyImmediate(_sharedLineMaterial);
                _sharedLineMaterial = null;
            }
        }

        private void Subscribe()
        {
            if (_splitSystem != null)
            {
                _splitSystem.SplitPerformed -= HandleSplitPerformed;
                _splitSystem.SplitPerformed += HandleSplitPerformed;
                _splitSystem.ReMergePerformed -= HandleReMergePerformed;
                _splitSystem.ReMergePerformed += HandleReMergePerformed;
            }
            if (_rewardController != null)
            {
                _rewardController.RewardSelected -= HandleRewardSelected;
                _rewardController.RewardSelected += HandleRewardSelected;
            }
        }

        private void Unsubscribe()
        {
            if (_splitSystem != null)
            {
                _splitSystem.SplitPerformed -= HandleSplitPerformed;
                _splitSystem.ReMergePerformed -= HandleReMergePerformed;
            }
            if (_rewardController != null)
            {
                _rewardController.RewardSelected -= HandleRewardSelected;
            }
        }

        private void ApplyMorphRuntimeFlags()
        {
            if (_snapMergeBurst != null)
                _snapMergeBurst.SuppressKnockbackPush = HasMorph(LinkMorphId.SlingshotTether);
            if (_splitSystem != null)
                _splitSystem.OrbitMirrorModeEnabled = HasMorph(LinkMorphId.EchoOrbit);
        }

        private void HandleRewardSelected(int _, MidRunReward __)
        {
            RefreshSynergyEvolutions(announce: true);
        }

        private void HandleSplitPerformed(SplitResult result)
        {
            if (HasMorph(LinkMorphId.TriPrismAnchor))
            {
                Vector2 origin = result.SplitPosition;
                if (origin.sqrMagnitude <= 0.0001f && _splitSystem != null && _splitSystem.PrimaryTransform != null)
                    origin = _splitSystem.PrimaryTransform.position;

                _triAnchorPosition = ClampToArena(origin, 0.35f);
                _triAnchorActive = true;
                _triTickTimer = 0.05f;
                _triHadTrappedEnemies = false;
                GlassfallAudioDirector.PlayMorphTriCageHum();
            }

            if (HasMorph(LinkMorphId.EchoOrbit) && _splitSystem != null &&
                _splitSystem.PrimaryTransform != null && _splitSystem.MirrorTransform != null)
            {
                Vector2 rel = (Vector2)_splitSystem.MirrorTransform.position - (Vector2)_splitSystem.PrimaryTransform.position;
                _orbitAngle = rel.sqrMagnitude > 0.0001f ? Mathf.Atan2(rel.y, rel.x) : 0f;
                _currentOrbitRadius = Mathf.Clamp(rel.magnitude, EchoOrbitMinRadius, EchoOrbitMaxRadius);
            }
        }

        private void HandleReMergePerformed(ReMergeResult result)
        {
            // 1. TriPrismAnchor closing snap bonus when enemies were trapped inside the triangle
            if (HasMorph(LinkMorphId.TriPrismAnchor) && _triAnchorActive)
            {
                Vector2 centroid = (_triAnchorPosition + result.MergePosition * 2f) / 3f;
                bool anyInside = _triHadTrappedEnemies;
                if (!anyInside && _combat != null)
                {
                    _combat.CopyActiveTargets(_targetScratch);
                    for (int i = 0; i < _targetScratch.Count; i++)
                    {
                        if (Vector2.Distance(_targetScratch[i].Position, centroid) <= 2.3f + _targetScratch[i].InteractionRadius)
                        {
                            anyInside = true;
                            break;
                        }
                    }
                }

                if (anyInside && _combat != null)
                {
                    float dmg = 3.6f * MorphPowerMultiplier;
                    _combat.ApplyBurstInRadius(centroid, 2.3f, dmg, 0.90f);
                    GlassfallAudioDirector.PlayMorphTriCageHum();
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        centroid,
                        new Color(0.45f, 1.45f, 1.85f, 1f),
                        12,
                        1.35f);
                }

                _triAnchorActive = false;
                _triHadTrappedEnemies = false;
            }

            // 2. SlingshotTether launch on wide, fast Snap-Merge
            if (HasMorph(LinkMorphId.SlingshotTether) && _splitSystem != null)
            {
                bool wideEnough = _splitSystem.LastPeakSplitSeparation >= SlingshotMinPeakSeparation;
                bool fastEnough = result.ClosingSpeed >= SlingshotMinClosingSpeed;
                if (wideEnough && fastEnough)
                {
                    Vector2 launchDir = ResolveSlingshotDirection();
                    StartSlingshotDash(launchDir);
                }
            }

            _combat?.SetMorphTickRateMultiplier(1f);
        }

        private Vector2 ResolveSlingshotDirection()
        {
            DropletController primary = _splitSystem != null ? _splitSystem.PrimaryController : null;
            if (primary != null && primary.LastMoveInputDirection.sqrMagnitude > 0.04f)
                return primary.LastMoveInputDirection.normalized;
            if (_splitSystem != null && _splitSystem.LastReMergeTensionDirection.sqrMagnitude > 0.04f)
                return _splitSystem.LastReMergeTensionDirection.normalized;
            if (primary != null && primary.CurrentVelocity.sqrMagnitude > 0.04f)
                return primary.CurrentVelocity.normalized;
            return Vector2.right;
        }

        private void StartSlingshotDash(Vector2 dir)
        {
            _slingshotRemaining = SlingshotDurationSeconds;
            _slingshotRicochetsLeft = HasEvolution(SynergyEvolutionId.HyperRicochet) ? 2 : 1;
            _slingshotVelocity = dir.normalized * SlingshotLaunchSpeed;
            _slingshotAfterimageCooldown = 0f;
            _slingshotHitSet.Clear();
            _slingshotLaunchCount++;

            if (_splitSystem != null && _splitSystem.PrimaryController != null)
            {
                _splitSystem.PrimaryController.ExternalVelocityOverride = true;
                Rigidbody2D rb = _splitSystem.PrimaryController.GetComponent<Rigidbody2D>();
                if (rb != null)
                    rb.linearVelocity = _slingshotVelocity;
            }

            _contamination?.GrantDodgeSafeFrames(0.32f);
            GlassfallAudioDirector.PlayMorphSlingshotLaunch();
        }

        private void EndSlingshot()
        {
            if (_slingshotRemaining > 0f || (_splitSystem != null && _splitSystem.PrimaryController != null && _splitSystem.PrimaryController.ExternalVelocityOverride))
            {
                _slingshotRemaining = 0f;
                _slingshotRicochetsLeft = 0;
                _slingshotHitSet.Clear();
                if (_splitSystem != null && _splitSystem.PrimaryController != null)
                    _splitSystem.PrimaryController.ExternalVelocityOverride = false;
            }
        }

        private void Update()
        {
            if (_toastRemaining > 0f)
                _toastRemaining = Mathf.Max(0f, _toastRemaining - Time.unscaledDeltaTime);

            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f)
                return;

            StepMorphs(Time.deltaTime, isTestStep: false);
            UpdateVisuals();
        }

        private void StepMorphs(float dt, bool isTestStep)
        {
            ApplyMorphRuntimeFlags();

            if (_volatileCooldown > 0f)
                _volatileCooldown = Mathf.Max(0f, _volatileCooldown - dt);
            if (_steamCleanseCooldown > 0f)
                _steamCleanseCooldown = Mathf.Max(0f, _steamCleanseCooldown - dt);
            if (_volatileArcFlashRemaining > 0f)
                _volatileArcFlashRemaining = Mathf.Max(0f, _volatileArcFlashRemaining - dt);

            Vector2 segA = Vector2.zero;
            Vector2 segB = Vector2.zero;
            bool isSplit = _linkSystem != null && _linkSystem.TryGetFullSegment(out segA, out segB);
            bool linkDisrupted = _combat != null && _combat.IsLinkDisrupted;

            // 1. TriPrismAnchor
            if (HasMorph(LinkMorphId.TriPrismAnchor) && isSplit && _triAnchorActive && !linkDisrupted)
                StepTriPrismAnchor(segA, segB, dt);
            else if (!isSplit)
                _triAnchorActive = false;

            // 2. VolatileTrail
            if (HasMorph(LinkMorphId.VolatileTrail) && isSplit && !linkDisrupted && _wetnessField != null)
                StepVolatileTrail(segA, segB);

            // 3. SlingshotTether
            if (_slingshotRemaining > 0f)
                StepSlingshot(dt, isTestStep);

            // 4. EchoOrbit
            if (HasMorph(LinkMorphId.EchoOrbit) && isSplit && _splitSystem != null && !_splitSystem.IsSnapRecallActive)
                StepEchoOrbit(dt, isTestStep);
            else
                _combat?.SetMorphTickRateMultiplier(1f);
        }

        private void StepTriPrismAnchor(Vector2 a, Vector2 b, float dt)
        {
            Vector2 c = _triAnchorPosition;
            float area = 0.5f * Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            if (area < TriCageMinArea)
                return;

            _triTickTimer -= dt;
            if (_triTickTimer > 0f)
                return;

            _triTickTimer = TriCageTickInterval;
            Vector2 centroid = (a + b + c) / 3f;
            bool hasCryoPrison = HasEvolution(SynergyEvolutionId.CryoPrison);
            bool hasPrismTempest = HasEvolution(SynergyEvolutionId.PrismTempest);

            if (hasCryoPrison)
                _wetnessField?.DepositWorld(centroid, 1.40f, 0.25f);

            if (_combat == null)
                return;

            float baseDps = _combat.EffectiveBaseDamagePerSecond;
            float tickDamage = baseDps * 0.85f * TriCageTickInterval * MorphPowerMultiplier;
            _combat.CopyActiveTargets(_targetScratch);

            bool trappedAny = false;
            for (int i = 0; i < _targetScratch.Count; i++)
            {
                ISplitLinkTarget target = _targetScratch[i];
                if (target == null || !target.IsActiveTarget)
                    continue;

                Vector2 pos = target.Position;
                if (!IsPointInOrNearTriangle(pos, a, b, c, target.InteractionRadius))
                    continue;

                trappedAny = true;
                ApplyMorphTargetDamage(target, tickDamage);

                // Pull trapped non-World-Boss targets gently toward triangle centroid & apply CryoPrison 40% slow
                if (target is Component comp)
                {
                    if (hasCryoPrison)
                        ApplyCryoPrisonSlow(comp, 0.60f, 0.35f);

                    ArcHunter maybeBoss = comp.GetComponent<ArcHunter>();
                    if (maybeBoss == null || !maybeBoss.IsWorldBoss)
                    {
                        Vector2 toCenter = centroid - pos;
                        if (toCenter.sqrMagnitude > 0.002f)
                        {
                            float pullSpeed = hasCryoPrison ? 0.55f : 0.35f;
                            Vector2 nextPos = ClampToArena(pos + toCenter.normalized * (pullSpeed * TriCageTickInterval), target.InteractionRadius);
                            comp.transform.position = new Vector3(nextPos.x, nextPos.y, comp.transform.position.z);
                        }
                    }
                }

                // PrismTempest synergy: chain lightning to all other targets within 4.2m for 65% damage!
                if (hasPrismTempest)
                {
                    float chainDmg = tickDamage * 0.65f;
                    for (int k = 0; k < _targetScratch.Count; k++)
                    {
                        if (k == i)
                            continue;
                        ISplitLinkTarget other = _targetScratch[k];
                        if (other == null || !other.IsActiveTarget)
                            continue;
                        if (Vector2.Distance(pos, other.Position) <= 4.2f)
                            ApplyMorphTargetDamage(other, chainDmg);
                    }
                }
            }

            if (trappedAny)
            {
                _triHadTrappedEnemies = true;
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    centroid,
                    new Color(0.55f, 1.45f, 1.85f, 1f),
                    3,
                    0.95f);
            }
        }

        private static void ApplyMorphTargetDamage(ISplitLinkTarget target, float damage)
        {
            if (target == null || damage <= 0f)
                return;

            if (target is ArcHunter boss && boss.IsWorldBoss)
            {
                boss.ApplyBossPrecisionDamage(damage, BossHitZone.Armor, boss.Position, isBurst: false);
                return;
            }

            target.ApplyLinkDamage(damage);
        }

        private static void ApplyCryoPrisonSlow(Component comp, float multiplier, float duration)
        {
            if (comp == null)
                return;

            if (comp is SparkMite mite) { mite.ApplyMorphSlow(multiplier, duration); return; }
            if (comp is HeatDryer dryer) { dryer.ApplyMorphSlow(multiplier, duration); return; }
            if (comp is FrostShell frost) { frost.ApplyMorphSlow(multiplier, duration); return; }
            if (comp is PrismSniper sniper) { sniper.ApplyMorphSlow(multiplier, duration); return; }
            if (comp is SplitLeech leech) { leech.ApplyMorphSlow(multiplier, duration); return; }
            if (comp is ArcHunter hunter && !hunter.IsWorldBoss) { hunter.ApplyMorphSlow(multiplier, duration); }
        }

        private void StepVolatileTrail(Vector2 segA, Vector2 segB)
        {
            if (_volatileCooldown > 0f || _combat == null)
                return;

            bool hasChainFuse = HasEvolution(SynergyEvolutionId.ChainFuse);
            bool hasSteamSupernova = HasEvolution(SynergyEvolutionId.SteamSupernova);
            float threshold = hasChainFuse ? 0.28f : 0.45f;

            Vector2 ignitionPoint = Vector2.zero;
            bool ignited = false;
            for (int s = 0; s < 5; s++)
            {
                float t = (s + 0.5f) / 5f;
                Vector2 probe = Vector2.Lerp(segA, segB, t);
                if (_wetnessField.SampleWorld(probe) >= threshold)
                {
                    ignitionPoint = probe;
                    ignited = true;
                    break;
                }
            }

            if (!ignited)
                return;

            _volatileCooldown = VolatileTrailCooldown;
            _volatileChainNodes.Clear();
            _volatileChainNodes.Add(ignitionPoint);

            int maxNodes = hasChainFuse ? 7 : 4;
            float stepDist = 1.50f;
            float chainThreshold = hasChainFuse ? 0.22f : 0.32f;

            // Breadth-first wet pocket discovery along player's painted trail
            for (int cursor = 0; cursor < _volatileChainNodes.Count && _volatileChainNodes.Count < maxNodes; cursor++)
            {
                Vector2 origin = _volatileChainNodes[cursor];
                Vector2 bestNext = Vector2.zero;
                float bestWet = chainThreshold;
                bool found = false;

                for (int dirIdx = 0; dirIdx < 8; dirIdx++)
                {
                    float ang = dirIdx * Mathf.PI * 0.25f;
                    Vector2 candidate = origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * stepDist;
                    bool alreadyVisited = false;
                    for (int v = 0; v < _volatileChainNodes.Count; v++)
                    {
                        if (Vector2.Distance(candidate, _volatileChainNodes[v]) < 1.15f)
                        {
                            alreadyVisited = true;
                            break;
                        }
                    }
                    if (alreadyVisited)
                        continue;

                    float wet = _wetnessField.SampleWorld(candidate);
                    if (wet >= bestWet)
                    {
                        bestWet = wet;
                        bestNext = candidate;
                        found = true;
                    }
                }

                if (found)
                    _volatileChainNodes.Add(bestNext);
            }

            float burstRadius = 1.95f * (hasChainFuse ? 1.30f : 1f);
            float burstDamage = 2.60f * MorphPowerMultiplier * (hasSteamSupernova ? 1.35f : 1f);

            for (int i = 0; i < _volatileChainNodes.Count; i++)
            {
                Vector2 node = _volatileChainNodes[i];
                _wetnessField.EvaporateWorld(node, 1.35f, 0.70f);
                _combat.ApplyBurstInRadius(node, burstRadius, burstDamage, 0.75f);
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    node,
                    new Color(0.38f, 1.75f, 1.25f, 1f),
                    7,
                    1.20f);
            }

            if (hasSteamSupernova && _steamCleanseCooldown <= 0f)
            {
                _steamCleanseCooldown = 2.50f;
                _contamination?.ApplyThermalCleanse(0.025f);
            }

            _volatileArcFlashRemaining = 0.28f;
            GlassfallAudioDirector.PlayMorphVolatileIgnite();
        }

        private void StepSlingshot(float dt, bool isTestStep)
        {
            _slingshotRemaining = Mathf.Max(0f, _slingshotRemaining - dt);
            DropletController primary = _splitSystem != null ? _splitSystem.PrimaryController : null;
            if (primary == null)
            {
                EndSlingshot();
                return;
            }

            Vector2 pos = primary.transform.position;
            Rigidbody2D rb = primary.GetComponent<Rigidbody2D>();

            if (isTestStep || !Application.isPlaying)
            {
                Vector2 next = pos + _slingshotVelocity * dt;
                pos = ReflectAndClampSlingshot(next, primary.CurrentRadius);
                primary.transform.position = new Vector3(pos.x, pos.y, primary.transform.position.z);
                if (rb != null)
                    rb.linearVelocity = _slingshotVelocity;
            }
            else
            {
                Vector2 clamped = ReflectAndClampSlingshot(pos, primary.CurrentRadius);
                if ((clamped - pos).sqrMagnitude > 0.0001f)
                {
                    primary.transform.position = new Vector3(clamped.x, clamped.y, primary.transform.position.z);
                    if (rb != null)
                        rb.position = clamped;
                }
                if (rb != null)
                    rb.linearVelocity = _slingshotVelocity;
                pos = clamped;
            }

            // Pinball Heavy Burst impact on enemies (at most once per enemy per launch)
            if (_combat != null)
            {
                bool hyper = HasEvolution(SynergyEvolutionId.HyperRicochet);
                float dmg = 3.80f * MorphPowerMultiplier * (hyper ? 1.40f : 1f);
                float push = 2.80f * (hyper ? 1.40f : 1f);
                _combat.CopyActiveTargets(_targetScratch);
                for (int i = 0; i < _targetScratch.Count; i++)
                {
                    ISplitLinkTarget target = _targetScratch[i];
                    if (target == null || !target.IsActiveTarget || _slingshotHitSet.Contains(target))
                        continue;

                    float dist = Vector2.Distance(pos, target.Position);
                    if (dist <= 0.85f + target.InteractionRadius)
                    {
                        _slingshotHitSet.Add(target);
                        _combat.ApplyBurstInRadius(target.Position, 1.55f, dmg, push);
                        CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                            target.Position,
                            new Color(1.85f, 1.32f, 0.35f, 1f),
                            10,
                            1.35f);
                    }
                }
            }

            _slingshotAfterimageCooldown -= dt;
            if (_slingshotAfterimageCooldown <= 0f && Application.isPlaying)
            {
                _slingshotAfterimageCooldown = 0.045f;
                float angle = Mathf.Atan2(_slingshotVelocity.y, _slingshotVelocity.x) * Mathf.Rad2Deg;
                CombatVfxDirector.GetOrCreate()?.PlayAfterimageGhost(
                    pos,
                    angle,
                    new Vector3(0.68f, 0.42f, 1f),
                    new Color(1.65f, 1.25f, 0.38f, 0.52f),
                    0.22f);
            }

            if (_slingshotRemaining <= 0f)
                EndSlingshot();
        }

        private Vector2 ReflectAndClampSlingshot(Vector2 pos, float radius)
        {
            bool bounced = false;
            float margin = Mathf.Max(0.45f, radius + 0.12f);

            if (_playableBounds != null)
            {
                Bounds b = _playableBounds.bounds;
                if (pos.x <= b.min.x + margin && _slingshotVelocity.x < 0f)
                {
                    pos.x = b.min.x + margin;
                    _slingshotVelocity.x = Mathf.Abs(_slingshotVelocity.x);
                    bounced = true;
                }
                else if (pos.x >= b.max.x - margin && _slingshotVelocity.x > 0f)
                {
                    pos.x = b.max.x - margin;
                    _slingshotVelocity.x = -Mathf.Abs(_slingshotVelocity.x);
                    bounced = true;
                }

                if (pos.y <= b.min.y + margin && _slingshotVelocity.y < 0f)
                {
                    pos.y = b.min.y + margin;
                    _slingshotVelocity.y = Mathf.Abs(_slingshotVelocity.y);
                    bounced = true;
                }
                else if (pos.y >= b.max.y - margin && _slingshotVelocity.y > 0f)
                {
                    pos.y = b.max.y - margin;
                    _slingshotVelocity.y = -Mathf.Abs(_slingshotVelocity.y);
                    bounced = true;
                }
            }

            if (TryGetArenaSeal(out Vector2 sealCenter, out float sealRadius))
            {
                float maxDist = Mathf.Max(0.8f, sealRadius - margin);
                Vector2 rel = pos - sealCenter;
                float dist = rel.magnitude;
                if (dist >= maxDist && dist > 0.001f)
                {
                    Vector2 normal = rel / dist;
                    pos = sealCenter + normal * maxDist;
                    if (Vector2.Dot(_slingshotVelocity, normal) > 0f)
                    {
                        _slingshotVelocity = Vector2.Reflect(_slingshotVelocity, normal);
                        bounced = true;
                    }
                }
            }

            if (bounced && _slingshotRicochetsLeft > 0)
            {
                _slingshotRicochetsLeft--;
                _slingshotRemaining = Mathf.Min(0.42f, _slingshotRemaining + SlingshotRicochetRefresh);
                GlassfallAudioDirector.PlayBossBarrierBounce();
            }

            return pos;
        }

        private void StepEchoOrbit(float dt, bool isTestStep)
        {
            DropletController primary = _splitSystem.PrimaryController;
            DropletController mirror = _splitSystem.MirrorController;
            if (primary == null || mirror == null)
                return;

            float pSpeed = primary.CurrentSpeed;
            float moveT = Mathf.InverseLerp(1.2f, 2.5f, pSpeed);
            bool hasVortex = HasEvolution(SynergyEvolutionId.VortexBlade);

            float targetRadius = Mathf.Lerp(EchoOrbitMaxRadius, EchoOrbitMinRadius, moveT);
            float targetAngular = Mathf.Lerp(EchoOrbitMinAngularSpeed, EchoOrbitMaxAngularSpeed, moveT) * (hasVortex ? 1.35f : 1f);

            _currentOrbitRadius = Mathf.MoveTowards(_currentOrbitRadius, targetRadius, dt * 6.5f);
            _currentOrbitAngularSpeed = Mathf.MoveTowards(_currentOrbitAngularSpeed, targetAngular, dt * 10f);
            _orbitAngle = Mathf.Repeat(_orbitAngle + _currentOrbitAngularSpeed * dt, Mathf.PI * 2f);

            Vector2 primaryPos = primary.transform.position;
            Vector2 desiredMirror = primaryPos + new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * _currentOrbitRadius;
            Vector2 clampedMirror = ClampToArena(desiredMirror, mirror.CurrentRadius + 0.14f);

            Rigidbody2D mirrorRb = mirror.GetComponent<Rigidbody2D>();
            if (isTestStep || !Application.isPlaying || mirrorRb == null)
            {
                mirror.transform.position = new Vector3(clampedMirror.x, clampedMirror.y, mirror.transform.position.z);
            }
            else
            {
                Vector2 delta = clampedMirror - mirrorRb.position;
                Vector2 steerVel = delta * 18f;
                if (steerVel.magnitude > 22f)
                    steerVel = steerVel.normalized * 22f;
                mirrorRb.linearVelocity = steerVel;
            }

            bool fastSpin = _currentOrbitAngularSpeed >= 4.0f;
            _combat?.SetMorphTickRateMultiplier(fastSpin ? 1.20f : 1.0f);
            if (fastSpin && Application.isPlaying)
                GlassfallAudioDirector.PlayMorphOrbitSpin();

            // VortexBlade synergy: pull non-World-Boss enemies within 3.8m inward toward spinning link midpoint
            if (hasVortex && _combat != null)
            {
                Vector2 mid = (primaryPos + clampedMirror) * 0.5f;
                _combat.CopyActiveTargets(_targetScratch);
                for (int i = 0; i < _targetScratch.Count; i++)
                {
                    ISplitLinkTarget target = _targetScratch[i];
                    if (target == null || !target.IsActiveTarget)
                        continue;

                    float dist = Vector2.Distance(target.Position, mid);
                    if (dist <= 3.8f && dist > 0.25f && target is Component comp)
                    {
                        ArcHunter maybeBoss = comp.GetComponent<ArcHunter>();
                        if (maybeBoss == null || !maybeBoss.IsWorldBoss)
                        {
                            Vector2 pullDir = (mid - target.Position) / dist;
                            Vector2 nextPos = ClampToArena(target.Position + pullDir * (1.10f * dt), target.InteractionRadius);
                            comp.transform.position = new Vector3(nextPos.x, nextPos.y, comp.transform.position.z);
                        }
                    }
                }
            }
        }

        private bool TryGetArenaSeal(out Vector2 center, out float radius)
        {
            if (_arcHunter != null && _arcHunter.TryGetActiveBossArenaSeal(out center, out radius))
                return true;

            BossEncounterDirector bossDir = BossEncounterDirector.Instance;
            if (bossDir != null && bossDir.IsSealActive)
            {
                center = bossDir.ArenaCenter;
                radius = bossDir.ArenaRadius;
                return true;
            }

            center = Vector2.zero;
            radius = 0f;
            return false;
        }

        private Vector2 ClampToArena(Vector2 pos, float margin)
        {
            if (_playableBounds != null)
            {
                Bounds b = _playableBounds.bounds;
                pos.x = Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin);
                pos.y = Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin);
            }

            if (TryGetArenaSeal(out Vector2 sealCenter, out float sealRadius))
            {
                float maxDist = Mathf.Max(0.6f, sealRadius - margin);
                Vector2 rel = pos - sealCenter;
                float dist = rel.magnitude;
                if (dist > maxDist && dist > 0.001f)
                    pos = sealCenter + (rel / dist) * maxDist;
            }

            return pos;
        }

        private static bool IsPointInOrNearTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float tolerance)
        {
            float d1 = Sign(p, a, b);
            float d2 = Sign(p, b, c);
            float d3 = Sign(p, c, a);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            if (!(hasNeg && hasPos))
                return true;

            float tol = Mathf.Max(0.05f, tolerance);
            return DistToSegment(p, a, b) <= tol ||
                   DistToSegment(p, b, c) <= tol ||
                   DistToSegment(p, c, a) <= tol;
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= 0.00001f)
                return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private void UpdateVisuals()
        {
            Vector2 segA = Vector2.zero;
            Vector2 segB = Vector2.zero;
            bool isSplit = _linkSystem != null && _linkSystem.TryGetFullSegment(out segA, out segB);

            // TriPrismAnchor visuals
            if (HasMorph(LinkMorphId.TriPrismAnchor) && isSplit && _triAnchorActive)
            {
                EnsureTriVisuals();
                _triVisualRoot.SetActive(true);
                _triTriangleLine.SetPosition(0, segA);
                _triTriangleLine.SetPosition(1, _triAnchorPosition);
                _triTriangleLine.SetPosition(2, segB);

                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
                Color col = _triHadTrappedEnemies
                    ? new Color(0.75f, 1.65f, 1.95f, 0.92f)
                    : new Color(0.45f, 1.25f, 1.65f, 0.55f + pulse * 0.22f);
                _triTriangleLine.startColor = col;
                _triTriangleLine.endColor = col;
                _triAnchorRing.transform.position = _triAnchorPosition;
                _triAnchorRing.startColor = col;
                _triAnchorRing.endColor = col;
            }
            else if (_triVisualRoot != null)
            {
                _triVisualRoot.SetActive(false);
            }

            // VolatileTrail chain arc flash
            if (_volatileArcFlashRemaining > 0f && _volatileChainNodes.Count >= 2)
            {
                EnsureVolatileArcVisual();
                _volatileArcVisual.SetActive(true);
                _volatileArcLine.positionCount = _volatileChainNodes.Count;
                for (int i = 0; i < _volatileChainNodes.Count; i++)
                    _volatileArcLine.SetPosition(i, _volatileChainNodes[i]);
                float alpha = Mathf.Clamp01(_volatileArcFlashRemaining / 0.28f);
                Color c = new Color(0.42f, 1.95f, 1.45f, alpha);
                _volatileArcLine.startColor = c;
                _volatileArcLine.endColor = new Color(1.75f, 1.55f, 0.45f, alpha);
            }
            else if (_volatileArcVisual != null)
            {
                _volatileArcVisual.SetActive(false);
            }

            // EchoOrbit guide ring
            if (HasMorph(LinkMorphId.EchoOrbit) && isSplit && _splitSystem != null && _splitSystem.PrimaryTransform != null)
            {
                EnsureOrbitVisual();
                _orbitVisualRoot.SetActive(true);
                _orbitVisualRoot.transform.position = _splitSystem.PrimaryTransform.position;
                _orbitVisualRoot.transform.localScale = new Vector3(_currentOrbitRadius, _currentOrbitRadius, 1f);
                bool fast = _currentOrbitAngularSpeed >= 4.0f;
                Color c = fast
                    ? new Color(1.45f, 0.72f, 1.95f, 0.48f)
                    : new Color(0.84f, 0.48f, 1.25f, 0.26f);
                _orbitRingLine.startColor = c;
                _orbitRingLine.endColor = c;
            }
            else if (_orbitVisualRoot != null)
            {
                _orbitVisualRoot.SetActive(false);
            }
        }

        private void HideVisuals()
        {
            if (_triVisualRoot != null) _triVisualRoot.SetActive(false);
            if (_volatileArcVisual != null) _volatileArcVisual.SetActive(false);
            if (_orbitVisualRoot != null) _orbitVisualRoot.SetActive(false);
        }

        private void EnsureTriVisuals()
        {
            if (_triVisualRoot != null)
                return;

            _triVisualRoot = new GameObject("TriPrismAnchorVisual");
            _triVisualRoot.transform.SetParent(transform, false);

            _triTriangleLine = _triVisualRoot.AddComponent<LineRenderer>();
            _triTriangleLine.useWorldSpace = true;
            _triTriangleLine.positionCount = 3;
            _triTriangleLine.startWidth = 0.085f;
            _triTriangleLine.endWidth = 0.085f;
            _triTriangleLine.sortingOrder = 4;
            if (GetSharedLineMaterial() != null)
                _triTriangleLine.sharedMaterial = GetSharedLineMaterial();

            GameObject ringObj = new GameObject("TriAnchorNode");
            ringObj.transform.SetParent(_triVisualRoot.transform, false);
            _triAnchorRing = ringObj.AddComponent<LineRenderer>();
            _triAnchorRing.useWorldSpace = false;
            _triAnchorRing.loop = true;
            _triAnchorRing.positionCount = 6;
            _triAnchorRing.startWidth = 0.075f;
            _triAnchorRing.endWidth = 0.075f;
            _triAnchorRing.sortingOrder = 5;
            if (GetSharedLineMaterial() != null)
                _triAnchorRing.sharedMaterial = GetSharedLineMaterial();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                _triAnchorRing.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.26f, Mathf.Sin(a) * 0.26f, 0f));
            }
        }

        private void EnsureVolatileArcVisual()
        {
            if (_volatileArcVisual != null)
                return;

            _volatileArcVisual = new GameObject("VolatileTrailArcVisual");
            _volatileArcVisual.transform.SetParent(transform, false);
            _volatileArcLine = _volatileArcVisual.AddComponent<LineRenderer>();
            _volatileArcLine.useWorldSpace = true;
            _volatileArcLine.startWidth = 0.14f;
            _volatileArcLine.endWidth = 0.10f;
            _volatileArcLine.sortingOrder = 6;
            if (GetSharedLineMaterial() != null)
                _volatileArcLine.sharedMaterial = GetSharedLineMaterial();
        }

        private void EnsureOrbitVisual()
        {
            if (_orbitVisualRoot != null)
                return;

            _orbitVisualRoot = new GameObject("EchoOrbitRingVisual");
            _orbitVisualRoot.transform.SetParent(transform, false);
            _orbitRingLine = _orbitVisualRoot.AddComponent<LineRenderer>();
            _orbitRingLine.useWorldSpace = false;
            _orbitRingLine.loop = true;
            const int segs = 36;
            _orbitRingLine.positionCount = segs;
            _orbitRingLine.startWidth = 0.045f;
            _orbitRingLine.endWidth = 0.045f;
            _orbitRingLine.sortingOrder = 2;
            if (GetSharedLineMaterial() != null)
                _orbitRingLine.sharedMaterial = GetSharedLineMaterial();
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                _orbitRingLine.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
            }
        }

        private Material GetSharedLineMaterial()
        {
            if (_sharedLineMaterial != null)
                return _sharedLineMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _sharedLineMaterial = new Material(shader) { name = "LinkMorph_LineMat" };
            return _sharedLineMaterial;
        }

        private static void DestroyObj(GameObject obj)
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
            if (_toastRemaining <= 0.01f ||
                _toastEvolution == SynergyEvolutionId.None ||
                PauseMenuOverlay.IsPaused ||
                RunSummaryOverlay.IsSummaryOpen ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen)
            {
                return;
            }

            if (_toastTitleStyle == null)
            {
                _toastTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _toastTitleStyle.normal.textColor = Color.white;
            }
            if (_toastSubStyle == null)
            {
                _toastSubStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    alignment = TextAnchor.MiddleCenter
                };
                _toastSubStyle.normal.textColor = new Color(0.92f, 0.98f, 1f, 0.94f);
            }

            SynergyEvolutionSpec spec = SynergyEvolutionRules.GetSpec(_toastEvolution);
            float alpha = Mathf.Clamp01(Mathf.Min((3.2f - _toastRemaining) / 0.22f, _toastRemaining / 0.45f));
            float w = Mathf.Min(420f, Screen.width - 40f);
            const float h = 46f;
            Rect rect = new Rect((Screen.width - w) * 0.5f, Screen.height - 196f, w, h);

            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPill(rect, spec.AccentColor, alpha * 0.96f, 0.34f);
            GUI.color = new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, alpha);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width - 24f, 18f), $"★ SİNERJİ EVRİMİ AÇILDI  ·  {spec.DisplayNameTr}", _toastTitleStyle);
            GUI.color = new Color(0.95f, 0.99f, 1f, alpha * 0.94f);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 22f, rect.width - 24f, 18f), spec.SummaryTr, _toastSubStyle);
            GUI.color = prev;
        }
    }
}
