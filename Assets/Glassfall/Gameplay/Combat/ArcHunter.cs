using System;
using System.Collections.Generic;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Wetness;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    public enum ArcHunterMovementMode
    {
        Chase = 0,
        Strafe = 1,
        WetRoutePressure = 2
    }

    public enum ArcHunterCombatState
    {
        Hunt = 0,
        TargetLock = 1,
        Telegraph = 2,
        CommitAttack = 3,
        Recover = 4,
        Reposition = 5
    }

    public static class ArcHunterMovement
    {
        public static Vector2 CalculateStrafeDirection(
            Vector2 current,
            Vector2 target,
            int direction = 1,
            float preferredRadius = 2.25f)
        {
            Vector2 radial = current - target;
            float distance = radial.magnitude;
            if (distance <= 0.0001f)
                return direction >= 0 ? Vector2.right : Vector2.left;

            Vector2 radialDirection = radial / distance;
            Vector2 tangent = new Vector2(
                -radialDirection.y,
                radialDirection.x) * (direction >= 0 ? 1f : -1f);
            float radius = Mathf.Max(0.1f, preferredRadius);
            float correction = Mathf.Clamp(
                (distance - radius) / radius,
                -1f,
                1f);

            return (tangent - radialDirection * correction * 0.85f)
                .normalized;
        }

        public static Vector2 CalculateWetRouteDirection(
            Vector2 current,
            Vector2 target,
            Func<Vector2, float> sampleWetness,
            int direction = 1,
            float probeDistance = 1.25f,
            float routeBias = 0.7f)
        {
            Vector2 toTarget = target - current;
            Vector2 direct = toTarget.sqrMagnitude > 0.0001f
                ? toTarget.normalized
                : Vector2.right;

            if (sampleWetness == null)
                return direct;

            float clampedBias = Mathf.Clamp01(routeBias);
            Vector2 bestDirection = direct;
            float bestScore = ScoreWetRouteCandidate(
                current,
                direct,
                direct,
                sampleWetness,
                probeDistance,
                clampedBias);

            for (int index = 0; index < 8; index++)
            {
                float angle = (360f / 8f) * index;
                Vector2 candidate = Quaternion.Euler(
                    0f,
                    0f,
                    angle * (direction >= 0 ? 1f : -1f)) * direct;
                float score = ScoreWetRouteCandidate(
                    current,
                    candidate,
                    direct,
                    sampleWetness,
                    probeDistance,
                    clampedBias);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDirection = candidate;
                }
            }

            return bestDirection.normalized;
        }

        private static float ScoreWetRouteCandidate(
            Vector2 current,
            Vector2 candidate,
            Vector2 direct,
            Func<Vector2, float> sampleWetness,
            float probeDistance,
            float routeBias)
        {
            float wetness = Mathf.Clamp01(sampleWetness(
                current + candidate * Mathf.Max(0f, probeDistance)));
            float targetAlignment = Mathf.Clamp01(
                (Vector2.Dot(candidate, direct) + 1f) * 0.5f);
            return wetness * routeBias +
                targetAlignment * (1f - routeBias);
        }
    }

    [DisallowMultipleComponent]
    public sealed class ArcHunter : MonoBehaviour, ISplitLinkTarget
    {
        [Header("References")]
        [SerializeField] private SplitLinkSystem linkSystem;
        [SerializeField] private WetnessField wetnessField;
        [SerializeField] private Collider2D playableBounds;
        [SerializeField] private MassShearSystem massShearSystem;

        [Header("Movement")]
        [Min(0f)]
        [SerializeField] private float moveSpeed = 2f;

        [SerializeField] private ArcHunterMovementMode movementMode =
            ArcHunterMovementMode.Chase;

        [Min(0.1f)]
        [SerializeField] private float strafeRadius = 2.25f;

        [Min(0.1f)]
        [SerializeField] private float wetRouteProbeDistance = 1.25f;

        [Range(0f, 1f)]
        [SerializeField] private float wetRouteBias = 0.7f;

        [Header("Arena Containment")]
        [Min(0f)]
        [SerializeField] private float containmentPadding = 0.18f;

        [Header("Telegraphed Combat Cycle")]
        [Min(0.1f)]
        [SerializeField] private float preferredAttackRange = 2.4f;

        [Min(0.1f)]
        [SerializeField] private float telegraphDurationSeconds = 0.55f;

        [Min(0.1f)]
        [SerializeField] private float dashSpeed = 6f;

        [Min(0.1f)]
        [SerializeField] private float maxDashDistance = 3.2f;

        [Min(0.1f)]
        [SerializeField] private float recoverDurationSeconds = 0.6f;

        [Min(0.1f)]
        [SerializeField] private float repositionDurationSeconds = 0.7f;

        [Min(0f)]
        [SerializeField] private float attackCooldownSeconds = 1f;

        [Min(0f)]
        [SerializeField] private float linkAvoidanceRadius = 0.55f;

        [Header("Combat")]
        [Min(0.1f)]
        [SerializeField] private float maxHealth = 10f;

        [Min(0.05f)]
        [SerializeField] private float interactionRadius = 0.32f;

        [Header("Reward")]
        [Min(0f)]
        [SerializeField] private float combinedMassReward = 1.5f;

        [Header("Runtime Mirrors")]
        [SerializeField] private float debugHealth;
        [SerializeField] private bool debugTakingLinkDamage;
        [SerializeField] private float debugConductivity01;
        [SerializeField] private bool debugDefeated;
        [SerializeField] private ArcHunterCombatState debugCombatState;
        [SerializeField] private bool debugTargetLocked;
        [SerializeField] private float debugTelegraph01;

        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private int _strafeDirection = 1;
        private ArcHunterCombatState _combatState = ArcHunterCombatState.Hunt;
        private float _stateRemaining;
        private float _nextAttackAllowedTime;
        private float _dashRemainingDistance;
        private Vector2 _committedDirection;
        private DropletController _lockedTarget;
        private bool _attackImpactApplied;
        private float _effectiveMaxHealth;
        private bool _isWorldBoss;
        private bool _isPhase2Enraged;
        private int _bossWorldIndex;
        private string _bossDisplayTitle;
        private float _novaCooldownRemaining;
        private float _novaTelegraphElapsed;
        private bool _novaCharging;
        private float _bossLaserAngleRad;
        private float _bossLaserFireFlashRemaining;
        private Vector2 _bossTargetedStrikePos;
        private float _bossBodyContactCooldown;
        private bool _bossIntroLocked;
        private bool _bossArenaSealActive;
        private Vector2 _bossArenaSealCenter;
        private float _bossArenaSealRadius;
        private const float NovaTelegraphDuration = 1.15f;

        // Fair Boss Fight (Part 2 — all 10 steps) runtime state
        private BossFightState _bossFightState = BossFightState.Inactive;
        private int _bossPatternIndex;
        private BossMoveSpec _currentBossMove;
        private float _bossStateElapsed;
        private float _bossStateDuration;
        private Vector2 _bossSlamOrigin;
        private Vector2 _bossSlamDestination;
        private float _bossSweepAngleRad;
        private bool _bossCurrentMoveHitPlayer;
        private bool _bossCurrentMoveDodged;
        private bool _bossSlamImpactFired;
        private bool _bossSweepFired;
        private readonly BossMeteorStrike[] _activeMeteors = new BossMeteorStrike[6];
        private int _activeMeteorCount;

        // Step 9 & 10: Weak Point Core Crits, Stagger Meter & Damage Popups
        private float _bossStaggerCurrent;
        private float _bossStaggerMax = BossFairFightRules.BaseStaggerThreshold;
        private int _bossStaggerBreakCount;
        private float _lastStaggerGainTime = -100f;
        private BossHitZone _lastBossHitZone = BossHitZone.Armor;
        private float _lastBossHitTime = -100f;
        private float _linkPopupDamageAccum;
        private BossHitZone _linkPopupHighestZone = BossHitZone.Armor;
        private Vector2 _linkPopupLastPos;
        private float _nextLinkPopupTime;
        private float _nextHitSfxTime;

        // Part 3 (The Finale — 11 steps) runtime state
        private bool _phase2CheckpointSaved;
        private bool _bossArenaBroken;
        private readonly BossCoverPillar[] _coverPillars = new BossCoverPillar[2];
        private int _coverPillarCount;
        private readonly BossHazardPatch[] _hazardPatches = new BossHazardPatch[6];
        private int _hazardPatchCount;
        private float _hazardTickCooldown;
        private int _phase2CycleCount;
        private float _coreBeamAngleRad;
        private float _coreBeamSweepDir = 1f;
        private Vector2 _coreBeamEndpoint;
        private bool _coreBeamBlockedByCover;
        private bool _coreBeamFiring;
        private float _coreBeamHitCooldown;
        private bool _desperationTriggered;
        private float _desperationInterruptAccum;
        private readonly List<GameObject> _bossMinions = new List<GameObject>(4);
        private float _nextMinionSummonCooldown;
        private bool _deathSlowMoActive;
        private int _deathCrumbleBurstsFired;
        private bool _deathFreezeFired;
        private bool _deathCoreOutFired;

        // Cached runtime dependencies (avoids per-frame FindAnyObjectByType!)
        private Glassfall.Gameplay.Surface.AvalancheRushSystem _cachedRush;
        private Glassfall.Gameplay.Run.ContaminationSystem _cachedContamination;
        private Glassfall.Presentation.CameraFeedbackTarget _cachedCameraFeedback;
        private Glassfall.Gameplay.Surface.WindowFogWipeSystem _cachedFogWipe;
        private SplitLinkCombat _cachedSplitLinkCombat;

        // Mini-Boss & Meta Skill Tree bonuses
        private bool _isMiniBoss;
        private float _miniBossScaleMultiplier = 1f;
        private float _metaCritAndStaggerMultiplier = 1f;
        private bool _allowOffScreenEntry;
        private MiniBossMutation _activeMiniBossMutation = MiniBossMutation.None;
        private MiniBossMutation _secondaryMiniBossMutation = MiniBossMutation.None;
        private bool _miniBossArmorIntact;
        private bool _twinDashSecondPending;
        private bool _isSecondTwinDash;
        private float _thermalWakeTickCooldown;
        private float _eventSpeedMultiplier = 1f;
        private float _loopPactSpeedMultiplier = 1f;
        private float _morphSlowMultiplier = 1f;
        private float _morphSlowRemaining;
        private Vector2 _eventWindVelocity;

        public event Action<BossCombatPopupEvent> BossCombatPopup;
        public event Action<int, Vector2, float> BossPhaseTransitionStarted;

        public Vector2 Position => transform.position;
        public bool IsActiveTarget => isActiveAndEnabled && gameObject.activeInHierarchy && !_bossIntroLocked;
        public float InteractionRadius => _isWorldBoss ? Mathf.Max(interactionRadius, 1.18f) : interactionRadius;
        public float CurrentHealth => Mathf.Max(0f, _health);
        public float EffectiveMaxHealth => _effectiveMaxHealth > 0f ? _effectiveMaxHealth : maxHealth;
        public bool IsBossIntroLocked => _bossIntroLocked;
        public float Health01 => EffectiveMaxHealth <= 0f
            ? 0f
            : Mathf.Clamp01(_health / EffectiveMaxHealth);
        public bool IsWorldBoss => _isWorldBoss;
        public bool IsMiniBoss => _isMiniBoss;
        public float MiniBossScaleMultiplier => _isMiniBoss ? _miniBossScaleMultiplier : 1f;
        public MiniBossMutation ActiveMiniBossMutation => _isMiniBoss ? _activeMiniBossMutation : MiniBossMutation.None;
        public MiniBossMutation SecondaryMiniBossMutation => _isMiniBoss ? _secondaryMiniBossMutation : MiniBossMutation.None;
        public bool HasMiniBossMutation(MiniBossMutation mutation) =>
            _isMiniBoss && mutation != MiniBossMutation.None &&
            (_activeMiniBossMutation == mutation || _secondaryMiniBossMutation == mutation);
        public bool IsMiniBossArmorIntact => HasMiniBossMutation(MiniBossMutation.Armored) && _miniBossArmorIntact;
        public bool TryGetActiveBossArenaSeal(out Vector2 center, out float radius)
        {
            if (_bossArenaSealActive && _bossArenaSealRadius > 0.5f)
            {
                center = _bossArenaSealCenter;
                radius = _bossArenaSealRadius;
                return true;
            }
            center = Vector2.zero;
            radius = 0f;
            return false;
        }
        public float EventSpeedMultiplier => _eventSpeedMultiplier;
        public float LoopPactSpeedMultiplier => _loopPactSpeedMultiplier;
        public float MorphSlowMultiplier => _morphSlowRemaining > 0.001f ? _morphSlowMultiplier : 1f;
        public Vector2 EventWindVelocity => _eventWindVelocity;
        public bool IsPhase2Enraged => _isPhase2Enraged;
        public int BossWorldIndex => _bossWorldIndex;
        public string BossDisplayTitle => _bossDisplayTitle;
        public float BossNovaRadius => _isPhase2Enraged ? 3.25f : 2.75f;
        public float BossNovaTelegraph01 => _novaCharging
            ? Mathf.Clamp01(_novaTelegraphElapsed / NovaTelegraphDuration)
            : 0f;
        public float BossLaserAngleRad => _bossLaserAngleRad;
        public float BossLaserFireFlash01 => Mathf.Clamp01(_bossLaserFireFlashRemaining / 0.32f);
        public Vector2 BossTargetedStrikePos => _bossTargetedStrikePos;
        public float BossTargetedStrikeRadius => _isPhase2Enraged ? 2.1f : 1.75f;
        public BossFightState BossState => _bossFightState;
        public int BossPatternIndex => _bossPatternIndex;
        public BossMoveSpec CurrentBossMove => _currentBossMove;
        public float BossState01 => _bossStateDuration > 0.001f
            ? Mathf.Clamp01(_bossStateElapsed / _bossStateDuration)
            : 0f;
        public float BossStateRemaining => Mathf.Max(0f, _bossStateDuration - _bossStateElapsed);
        public bool IsBossInPunishWindow => _isWorldBoss && _bossFightState == BossFightState.PunishWindow;
        public bool IsBossStaggered => _isWorldBoss && _bossFightState == BossFightState.Staggered;
        public bool IsBossWindingUp => _isWorldBoss && _bossFightState == BossFightState.Windup;
        public bool IsBossExecutingMove => _isWorldBoss && _bossFightState == BossFightState.Execute;
        public bool IsBossImmune => _isWorldBoss &&
            (_bossFightState == BossFightState.PhaseTransition || _bossFightState == BossFightState.Dying);
        public bool IsBossInPhaseTransition => _isWorldBoss && _bossFightState == BossFightState.PhaseTransition;
        public bool IsPhase2CheckpointSaved => _phase2CheckpointSaved;
        public bool IsBossArenaBroken => _bossArenaBroken;
        public int CoverPillarCount => _coverPillarCount;
        public BossCoverPillar GetCoverPillar(int index) =>
            (index >= 0 && index < _coverPillarCount) ? _coverPillars[index] : default;
        public int HazardPatchCount => _hazardPatchCount;
        public BossHazardPatch GetHazardPatch(int index) =>
            (index >= 0 && index < _hazardPatchCount) ? _hazardPatches[index] : default;
        public bool IsBossCoreBeamActive => _isWorldBoss && _bossFightState == BossFightState.CoreBeam;
        public bool IsBossCoreBeamFiring => IsBossCoreBeamActive && _coreBeamFiring;
        public float BossCoreBeamAngleRad => _coreBeamAngleRad;
        public Vector2 BossCoreBeamEnd => _coreBeamEndpoint;
        public bool IsBossCoreBeamBlockedByCover => _coreBeamBlockedByCover;
        public bool IsBossDelayedSlamHold => IsBossWindingUp &&
            _isPhase2Enraged &&
            _currentBossMove.Kind == BossMoveKind.Slam &&
            _bossStateElapsed >= _currentBossMove.WindupSeconds;
        public bool IsBossDesperationActive => _isWorldBoss && _bossFightState == BossFightState.DesperationCharge;
        public float BossDesperationCharge01 => IsBossDesperationActive ? BossState01 : 0f;
        public float BossDesperationInterrupt01 => Mathf.Clamp01(
            _desperationInterruptAccum / BossFairFightRules.GetDesperationInterruptRequiredDamage(EffectiveMaxHealth));
        public bool IsBossDying => _isWorldBoss && _bossFightState == BossFightState.Dying;
        public float BossDeathElapsed => IsBossDying ? _bossStateElapsed : 0f;
        public float BossDeathCrumble01
        {
            get
            {
                if (!IsBossDying) return 0f;
                float start = BossFairFightRules.FinalHitSlowMoDuration + BossFairFightRules.FinalHitFreezeDuration;
                return Mathf.Clamp01((_bossStateElapsed - start) / BossFairFightRules.PieceByPieceCrumbleDuration);
            }
        }
        public float BossDeathCoreFade01
        {
            get
            {
                if (!IsBossDying) return 0f;
                float start = BossFairFightRules.FinalHitSlowMoDuration +
                              BossFairFightRules.FinalHitFreezeDuration +
                              BossFairFightRules.PieceByPieceCrumbleDuration;
                return Mathf.Clamp01((_bossStateElapsed - start) / BossFairFightRules.CoreExtinguishDuration);
            }
        }
        public int ActiveBossMinionCount
        {
            get
            {
                PruneDeadBossMinions();
                return _bossMinions.Count;
            }
        }
        public float BossStaggerCurrent => _bossStaggerCurrent;
        public float BossStaggerMax => Mathf.Max(1f, _bossStaggerMax);
        public float BossStagger01 => Mathf.Clamp01(_bossStaggerCurrent / BossStaggerMax);
        public int BossStaggerBreakCount => _bossStaggerBreakCount;
        public BossHitZone LastBossHitZone => _lastBossHitZone;
        public float LastBossHitTime => _lastBossHitTime;
        public Vector2 BossSlamOrigin => _bossSlamOrigin;
        public Vector2 BossSlamDestination => _bossSlamDestination;
        public float BossSweepAngleRad => _bossSweepAngleRad;
        public int ActiveMeteorCount => _activeMeteorCount;
        public BossMeteorStrike GetActiveMeteor(int index) =>
            (index >= 0 && index < _activeMeteorCount) ? _activeMeteors[index] : default;
        public Vector2 BossCoreWorldPosition
        {
            get
            {
                BossAnatomyLayout layout = BossFairFightRules.GetAnatomyLayout(_bossWorldIndex);
                return (Vector2)transform.position + layout.CoreLocalOffset;
            }
        }
        public bool IsTakingLinkDamage => _takingLinkDamage;
        public float Conductivity01 => _conductivity01;
        public bool IsConductive => _conductivity01 > 0.001f;
        public bool IsDefeated => _defeated;
        public ArcHunterMovementMode MovementMode => movementMode;
        public float EngagementDistance => preferredAttackRange;
        public Collider2D PlayableBounds => playableBounds;
        public ArcHunterCombatState CombatState => _combatState;
        public bool IsTelegraphing => _combatState == ArcHunterCombatState.Telegraph;
        public bool IsCommittingAttack =>
            _combatState == ArcHunterCombatState.CommitAttack;
        public bool IsRecovering => _combatState == ArcHunterCombatState.Recover;
        public float Telegraph01 => IsTelegraphing
            ? 1f - Mathf.Clamp01(
                _stateRemaining / Mathf.Max(telegraphDurationSeconds, 0.01f))
            : 0f;
        public Vector2 CommittedAttackDirection => _committedDirection;
        public DropletController LockedTarget => _lockedTarget;

        public void Configure(SplitLinkSystem source)
        {
            linkSystem = source;
        }

        public void ConfigureArenaContainment(
            Collider2D bounds,
            float padding = 0.18f)
        {
            playableBounds = bounds;
            containmentPadding = Mathf.Max(0f, padding);
        }

        public void ConfigureCombatCycle(
            float preferredDistance = 2.4f,
            float telegraphDuration = 0.55f,
            float attackDashSpeed = 6f,
            float attackMaxDistance = 3.2f,
            float recoverDuration = 0.6f,
            float repositionDuration = 0.7f,
            float attackCooldown = 1f,
            float avoidanceRadius = 0.55f)
        {
            preferredAttackRange = Mathf.Max(0.1f, preferredDistance);
            telegraphDurationSeconds = Mathf.Max(0.1f, telegraphDuration);
            dashSpeed = Mathf.Max(0.1f, attackDashSpeed);
            maxDashDistance = Mathf.Max(0.1f, attackMaxDistance);
            recoverDurationSeconds = Mathf.Max(0.1f, recoverDuration);
            repositionDurationSeconds = Mathf.Max(0.1f, repositionDuration);
            attackCooldownSeconds = Mathf.Max(0f, attackCooldown);
            linkAvoidanceRadius = Mathf.Max(0f, avoidanceRadius);
        }

        public void ConfigureMassShear(MassShearSystem source)
        {
            massShearSystem = source;
            massShearSystem?.SetContactThreatEnabled(false);
        }

        public void ConfigureWetness(WetnessField source)
        {
            wetnessField = source;
        }

        public void ConfigureMovementMode(ArcHunterMovementMode mode)
        {
            movementMode = mode;
            _strafeDirection = 1;
        }

        private void Awake()
        {
            if (linkSystem == null)
                linkSystem = FindAnyObjectByType<SplitLinkSystem>();
            if (wetnessField == null)
                wetnessField = FindAnyObjectByType<WetnessField>();
            if (massShearSystem == null)
                massShearSystem = GetComponent<MassShearSystem>();
            if (playableBounds == null)
            {
                GameObject area = GameObject.Find("NeurtalSpawnArea");
                if (area == null)
                    area = GameObject.Find("NeutralSpawnArea");
                if (area != null)
                    playableBounds = area.GetComponent<Collider2D>();
            }

            massShearSystem?.SetContactThreatEnabled(false);
            _health = maxHealth;
            ResetCombatState();
            transform.position = ConstrainToPlayableBounds(transform.position);
            UpdateDiagnostics();
        }

        private void OnDisable()
        {
            RestoreDeathTimeScaleIfNeeded();
        }

        private void OnDestroy()
        {
            RestoreDeathTimeScaleIfNeeded();
            ClearBossMinions();
        }

        private void RestoreDeathTimeScaleIfNeeded()
        {
            if (_deathSlowMoActive)
            {
                _deathSlowMoActive = false;
                Glassfall.Gameplay.Run.TimeScaleArbiter.ClearLayer(
                    Glassfall.Gameplay.Run.TimeScaleLayer.BossDeathSlowMo);
                Glassfall.Gameplay.Run.TimeScaleArbiter.ClearLayer(
                    Glassfall.Gameplay.Run.TimeScaleLayer.BossDeathFreeze);
            }
        }

        private void Update()
        {
            if (_defeated || linkSystem == null)
                return;

            if (Glassfall.Presentation.PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f)
                return;

            if (_allowOffScreenEntry && !_isWorldBoss)
            {
                Vector2 rawPos = transform.position;
                if (IsInsidePlayableBoundsRect(rawPos))
                {
                    _allowOffScreenEntry = false;
                }
                else
                {
                    DropletController entryTarget = GetCandidateTarget(rawPos);
                    Vector2 dest = entryTarget != null
                        ? (Vector2)entryTarget.transform.position
                        : (playableBounds != null ? (Vector2)playableBounds.bounds.center : Vector2.zero);
                    Vector2 toDest = dest - rawPos;
                    if (toDest.sqrMagnitude > 0.001f)
                    {
                        float entrySpeed = Mathf.Max(moveSpeed * 1.65f, 4.4f);
                        transform.position = rawPos + toDest.normalized * (entrySpeed * Time.deltaTime);
                    }
                    UpdateDiagnostics();
                    return;
                }
            }

            Vector2 currentPosition = ConstrainToPlayableBounds(
                transform.position);
            transform.position = currentPosition;

            if (_bossIntroLocked)
            {
                UpdateDiagnostics();
                return;
            }

            if (_isWorldBoss)
            {
                UpdateWorldBossFairFight(currentPosition, Time.deltaTime);
                UpdateDiagnostics();
                return;
            }

            StepNonBossCombat(currentPosition, Time.deltaTime);
            UpdateDiagnostics();
        }

        public void StepMiniBossForTest(float deltaTime)
        {
            if (_defeated || _isWorldBoss || linkSystem == null)
                return;

            float dt = Mathf.Max(0f, deltaTime);
            Vector2 currentPosition = ConstrainToPlayableBounds(transform.position);
            transform.position = currentPosition;
            StepNonBossCombat(currentPosition, dt);
            UpdateDiagnostics();
        }

        private void StepNonBossCombat(Vector2 currentPosition, float deltaTime)
        {
            if (_morphSlowRemaining > 0f)
            {
                _morphSlowRemaining = Mathf.Max(0f, _morphSlowRemaining - deltaTime);
                if (_morphSlowRemaining <= 0f)
                    _morphSlowMultiplier = 1f;
            }

            if (HasMiniBossMutation(MiniBossMutation.ThermalWake))
                StepMiniBossThermalWake(currentPosition, deltaTime);

            switch (_combatState)
            {
                case ArcHunterCombatState.Hunt:
                    UpdateHunt(currentPosition, deltaTime);
                    break;
                case ArcHunterCombatState.TargetLock:
                    UpdateTargetLock(currentPosition, deltaTime);
                    break;
                case ArcHunterCombatState.Telegraph:
                    UpdateTelegraph(currentPosition, deltaTime);
                    break;
                case ArcHunterCombatState.CommitAttack:
                    UpdateCommitAttack(currentPosition, deltaTime);
                    break;
                case ArcHunterCombatState.Recover:
                    UpdateRecover(deltaTime);
                    break;
                case ArcHunterCombatState.Reposition:
                    UpdateReposition(currentPosition, deltaTime);
                    break;
            }

            if (_isMiniBoss && _eventWindVelocity.sqrMagnitude > 0.0001f && !_allowOffScreenEntry)
            {
                // Mini-Bosses feel 50% of CryoGale drift so wind tactically matters without trivializing them.
                transform.position = ConstrainToPlayableBounds(
                    (Vector2)transform.position + _eventWindVelocity * (0.50f * deltaTime));
            }
        }

        private void StepMiniBossThermalWake(Vector2 currentPosition, float deltaTime)
        {
            wetnessField?.EvaporateWorld(currentPosition, 1.35f, 0.90f * deltaTime);

            _thermalWakeTickCooldown -= deltaTime;
            if (_thermalWakeTickCooldown > 0f)
                return;

            _thermalWakeTickCooldown = 0.95f;
            wetnessField?.EvaporateWorld(currentPosition, 1.55f, 0.35f);

            if (Application.isPlaying)
            {
                Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    currentPosition,
                    new Color(1.65f, 0.62f, 0.18f, 1f),
                    5,
                    1.05f);
            }

            DropletController nearest = GetCandidateTarget(currentPosition);
            if (nearest != null)
            {
                float dist = Vector2.Distance(currentPosition, nearest.transform.position);
                if (dist <= 1.25f + nearest.CurrentRadius)
                {
                    if (_cachedContamination == null)
                        _cachedContamination = FindAnyObjectByType<Glassfall.Gameplay.Run.ContaminationSystem>();
                    _cachedContamination?.ApplyMinorContaminationHit(0.045f);
                }
            }
        }

        public void SetTakingLinkDamage(bool value)
        {
            _takingLinkDamage = !_defeated && value;
            UpdateDiagnostics();
        }

        public void SetConductivity(float value)
        {
            _conductivity01 = _defeated
                ? 0f
                : Mathf.Clamp01(value);
            UpdateDiagnostics();
        }

        public void ApplyBodyDisplacement(Vector2 displacement)
        {
            if (_defeated || _bossIntroLocked || IsBossImmune || displacement.sqrMagnitude <= 0f)
                return;

            transform.position = ConstrainToPlayableBounds(
                (Vector2)transform.position + displacement);
        }

        public void ApplyLinkDamage(float amount)
        {
            if (_defeated || _bossIntroLocked || amount <= 0f)
                return;

            float effectiveAmount = amount;
            if (IsMiniBossArmorIntact)
            {
                effectiveAmount = amount * 0.45f;
                Glassfall.Presentation.GlassfallAudioDirector.PlayFrostShellDeflect();
            }

            _health = Mathf.Max(0f, _health - effectiveAmount);
            if (_health <= 0f)
            {
                Defeat();
            }
            else if (_isWorldBoss && !_isPhase2Enraged && Health01 <= 0.50f)
            {
                TriggerPhase2Enrage();
            }

            UpdateDiagnostics();
        }

        public void ConfigureBossTier(bool isWorldBoss, string displayTitle = null, float healthMultiplier = 1.6f, float visualScale = 1.38f, int worldIndex = 0)
        {
            _isWorldBoss = isWorldBoss;
            _isMiniBoss = false;
            _activeMiniBossMutation = MiniBossMutation.None;
            _secondaryMiniBossMutation = MiniBossMutation.None;
            _miniBossArmorIntact = false;
            _twinDashSecondPending = false;
            _isSecondTwinDash = false;
            _eventSpeedMultiplier = 1f;
            _loopPactSpeedMultiplier = 1f;
            _morphSlowMultiplier = 1f;
            _morphSlowRemaining = 0f;
            _eventWindVelocity = Vector2.zero;
            _allowOffScreenEntry = false;
            _miniBossScaleMultiplier = 1f;
            _isPhase2Enraged = false;
            _bossWorldIndex = worldIndex;
            _bossDisplayTitle = displayTitle;
            _novaCharging = false;
            _novaTelegraphElapsed = 0f;
            _novaCooldownRemaining = isWorldBoss ? 4.2f : 999f;
            _effectiveMaxHealth = isWorldBoss
                ? Mathf.Max(0.1f, maxHealth * Mathf.Max(1f, healthMultiplier))
                : maxHealth;
            _health = _effectiveMaxHealth;
            transform.localScale = isWorldBoss ? Vector3.one * Mathf.Max(1f, visualScale) : Vector3.one;
            ResetBossFairFightState(isWorldBoss);
            UpdateDiagnostics();
        }

        public void ConfigureMiniBossTier(bool enabled, float healthMultiplier = 1.35f, float scaleMultiplier = 1.18f)
        {
            _isWorldBoss = false;
            _isMiniBoss = enabled;
            _activeMiniBossMutation = MiniBossMutation.None;
            _secondaryMiniBossMutation = MiniBossMutation.None;
            _miniBossArmorIntact = false;
            _twinDashSecondPending = false;
            _isSecondTwinDash = false;
            _miniBossScaleMultiplier = enabled ? Mathf.Max(1f, scaleMultiplier) : 1f;
            _isPhase2Enraged = false;
            _bossDisplayTitle = null;
            _effectiveMaxHealth = enabled
                ? Mathf.Max(0.1f, maxHealth * Mathf.Max(1f, healthMultiplier))
                : maxHealth;
            _health = _effectiveMaxHealth;
            transform.localScale = Vector3.one * _miniBossScaleMultiplier;
            ResetBossFairFightState(active: false);
            UpdateDiagnostics();
        }

        public void ConfigureMiniBossMutation(MiniBossMutation mutation)
        {
            _activeMiniBossMutation = _isMiniBoss ? mutation : MiniBossMutation.None;
            if (_secondaryMiniBossMutation == _activeMiniBossMutation)
                _secondaryMiniBossMutation = MiniBossMutation.None;
            _miniBossArmorIntact = HasMiniBossMutation(MiniBossMutation.Armored);
            _twinDashSecondPending = false;
            _isSecondTwinDash = false;
            _thermalWakeTickCooldown = 0.55f;
            UpdateDiagnostics();
        }

        public void ConfigureMiniBossSecondaryMutation(MiniBossMutation mutation)
        {
            if (!_isMiniBoss || mutation == MiniBossMutation.None || mutation == _activeMiniBossMutation)
            {
                _secondaryMiniBossMutation = MiniBossMutation.None;
            }
            else
            {
                _secondaryMiniBossMutation = mutation;
            }
            _miniBossArmorIntact = HasMiniBossMutation(MiniBossMutation.Armored);
            UpdateDiagnostics();
        }

        public void ApplyLoopHealthMultiplier(float multiplier)
        {
            float safe = Mathf.Clamp(multiplier, 1f, 8f);
            if (safe <= 1.001f)
                return;

            float baseMax = _effectiveMaxHealth > 0f ? _effectiveMaxHealth : maxHealth;
            _effectiveMaxHealth = baseMax * safe;
            _health = _effectiveMaxHealth;
            UpdateDiagnostics();
        }

        public void SetEventModifiers(float speedMultiplier, Vector2 windVelocity)
        {
            _eventSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.5f, 2.0f);
            _eventWindVelocity = windVelocity;
        }

        public void SetLoopAndPactSpeedMultiplier(float multiplier)
        {
            _loopPactSpeedMultiplier = Mathf.Clamp(multiplier, 0.5f, 2.5f);
        }

        public void ApplyMorphSlow(float multiplier, float durationSeconds)
        {
            if (_isWorldBoss || durationSeconds <= 0f)
                return;
            _morphSlowMultiplier = Mathf.Clamp(multiplier, 0.3f, 1f);
            _morphSlowRemaining = Mathf.Max(_morphSlowRemaining, durationSeconds);
        }

        public void AllowOffScreenEntry()
        {
            _allowOffScreenEntry = !_isWorldBoss && !IsInsidePlayableBoundsRect(transform.position);
        }

        public void SetMetaCritAndStaggerMultiplier(float multiplier)
        {
            _metaCritAndStaggerMultiplier = Mathf.Max(1f, multiplier);
        }

        private void ResetBossFairFightState(bool active)
        {
            _bossPatternIndex = 0;
            _currentBossMove = BossFairFightRules.GetPatternMove(_bossWorldIndex, 0, _isPhase2Enraged);
            _bossFightState = active ? BossFightState.Approach : BossFightState.Inactive;
            _bossStateElapsed = 0f;
            _bossStateDuration = active ? 0.90f : 0f;
            _bossSlamOrigin = transform.position;
            _bossSlamDestination = transform.position;
            _bossSweepAngleRad = 0f;
            _bossCurrentMoveHitPlayer = false;
            _bossCurrentMoveDodged = false;
            _bossSlamImpactFired = false;
            _bossSweepFired = false;
            _activeMeteorCount = 0;
            _bossStaggerCurrent = 0f;
            _bossStaggerBreakCount = 0;
            _bossStaggerMax = BossFairFightRules.BaseStaggerThreshold;
            _lastStaggerGainTime = -100f;
            _lastBossHitZone = BossHitZone.Armor;
            _lastBossHitTime = -100f;
            _linkPopupDamageAccum = 0f;
            _linkPopupHighestZone = BossHitZone.Armor;
            _nextLinkPopupTime = 0f;
            _nextHitSfxTime = 0f;

            // Reset Part 3 finale state cleanly
            RestoreDeathTimeScaleIfNeeded();
            ClearBossMinions();
            _phase2CheckpointSaved = false;
            _bossArenaBroken = false;
            _coverPillarCount = 0;
            _hazardPatchCount = 0;
            _hazardTickCooldown = 0f;
            _phase2CycleCount = 0;
            _coreBeamFiring = false;
            _coreBeamBlockedByCover = false;
            _coreBeamHitCooldown = 0f;
            _desperationTriggered = false;
            _desperationInterruptAccum = 0f;
            _nextMinionSummonCooldown = 6f;
            _deathCrumbleBurstsFired = 0;
            _deathFreezeFired = false;
            _deathCoreOutFired = false;
        }

        /// <summary>
        /// Part 3 Step 7 (The Retry): Restores the boss directly at the Phase 2 (50% HP)
        /// checkpoint with the broken arena & cover pillars intact — never back to the start!
        /// </summary>
        public void RestoreBossToPhase2Checkpoint(Vector2 arenaCenter, float arenaRadius)
        {
            if (!_isWorldBoss)
                return;

            RestoreDeathTimeScaleIfNeeded();
            ClearBossMinions();
            _defeated = false;
            _bossIntroLocked = false;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            _health = EffectiveMaxHealth * BossFairFightRules.Phase2HealthThreshold01;
            _isPhase2Enraged = true;
            _phase2CheckpointSaved = true;
            _bossArenaBroken = true;
            SpawnArenaCoverPillars(arenaCenter, arenaRadius);

            _bossPatternIndex = 0;
            _phase2CycleCount = 0;
            _currentBossMove = BossFairFightRules.GetPatternMove(_bossWorldIndex, 0, true);
            _bossFightState = BossFightState.Approach;
            _bossStateElapsed = 0f;
            _bossStateDuration = 0.85f;
            _activeMeteorCount = 0;
            _hazardPatchCount = 0;
            _bossStaggerCurrent = 0f;
            _bossStaggerBreakCount = 0;
            _bossStaggerMax = BossFairFightRules.BaseStaggerThreshold;
            _desperationTriggered = false;
            _desperationInterruptAccum = 0f;
            _nextMinionSummonCooldown = 5.5f;
            _coreBeamFiring = false;
            _bossLaserFireFlashRemaining = 0f;
            UpdateDiagnostics();
        }

        public void ApplyBossPrecisionDamage(
            float rawAmount,
            BossHitZone zone,
            Vector2 hitWorldPos,
            bool isBurst)
        {
            if (_defeated || _bossIntroLocked || rawAmount <= 0f)
                return;

            if (!_isWorldBoss)
            {
                ApplyLinkDamage(rawAmount);
                return;
            }

            // Part 3 Step 2 & 10: Boss is IMMUNE during 50% Phase Transition & Death Sequence!
            if (IsBossImmune)
            {
                if (Time.time >= _nextHitSfxTime)
                {
                    _nextHitSfxTime = Time.time + 0.24f;
                    EmitBossPopup(hitWorldPos, "BAĞIŞIK!", BossPopupKind.Immune);
                    if (Application.isPlaying)
                    {
                        Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                            Glassfall.Presentation.BossAudioSynthesizer.GetImmuneDeflectClip(), 0.70f, 0.96f, 1.04f);
                        Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                            hitWorldPos, new Color(0.82f, 0.92f, 1f, 0.9f), 3, 0.85f);
                    }
                }
                return;
            }

            bool inPunish = _bossFightState == BossFightState.PunishWindow;
            bool inDesperation = _bossFightState == BossFightState.DesperationCharge;
            BossHitZone resolvedZone = _bossFightState == BossFightState.Staggered
                ? BossHitZone.StaggerCrit
                : (inDesperation && zone == BossHitZone.CoreCrit ? BossHitZone.CoreCrit : zone);

            float baseMult = BossFairFightRules.CalculateDamageMultiplier(resolvedZone, inPunish);
            float mult = baseMult;
            if (resolvedZone == BossHitZone.CoreCrit || resolvedZone == BossHitZone.StaggerCrit)
                mult *= _metaCritAndStaggerMultiplier;
            float scaledRaw = isBurst ? rawAmount * BossFairFightRules.BossBurstDamageScale : rawAmount;
            float preMetaDamage = scaledRaw * baseMult;
            float finalDamage = scaledRaw * mult;
            if (isBurst)
            {
                float maxSingleBurst = EffectiveMaxHealth * BossFairFightRules.BossSingleHitMaxHpFraction;
                preMetaDamage = Mathf.Min(preMetaDamage, maxSingleBurst);
                finalDamage = Mathf.Min(finalDamage, maxSingleBurst);
            }

            _lastBossHitZone = resolvedZone;
            _lastBossHitTime = Time.time;

            // Part 3 Step 6: Hitting the Core during Desperation fills the interrupt bar!
            if (inDesperation && resolvedZone == BossHitZone.CoreCrit)
            {
                _desperationInterruptAccum += finalDamage;
            }

            // Step 10 (Part 2): Build Stagger bar (heavily from Core Crits & Bursts, barely from Armor).
            // Use pre-meta damage so CoreBreaker scales stagger once by _metaCritAndStaggerMultiplier (not squared).
            float staggerGain = BossFairFightRules.CalculateStaggerGain(resolvedZone, preMetaDamage, isBurst) * _metaCritAndStaggerMultiplier;
            if (staggerGain > 0f && _bossFightState != BossFightState.Staggered && !inDesperation)
            {
                _bossStaggerCurrent = Mathf.Min(BossStaggerMax, _bossStaggerCurrent + staggerGain);
                _lastStaggerGainTime = Time.time;
            }

            // Emit readable damage popups & audio cues (crisp immediate pop for bursts, ~0.18s batched pop for link DPS).
            float displayScale = 10f;
            if (isBurst)
            {
                int displayVal = Mathf.Max(1, Mathf.RoundToInt(finalDamage * displayScale));
                BossPopupKind popKind = resolvedZone == BossHitZone.StaggerCrit
                    ? BossPopupKind.StaggerCrit
                    : resolvedZone == BossHitZone.CoreCrit
                        ? BossPopupKind.CoreCrit
                        : BossPopupKind.ArmorChip;
                string txt = popKind == BossPopupKind.ArmorChip ? $"{displayVal}" : $"{displayVal}!";
                EmitBossPopup(hitWorldPos, txt, popKind);
                PlayPrecisionHitFeedback(resolvedZone, hitWorldPos, isBurst: true);
            }
            else
            {
                _linkPopupDamageAccum += finalDamage;
                if ((int)resolvedZone > (int)_linkPopupHighestZone)
                    _linkPopupHighestZone = resolvedZone;
                _linkPopupLastPos = hitWorldPos;

                if (Time.time >= _nextLinkPopupTime && _linkPopupDamageAccum > 0.01f)
                {
                    _nextLinkPopupTime = Time.time + 0.19f;
                    int displayVal = Mathf.Max(1, Mathf.RoundToInt(_linkPopupDamageAccum * displayScale));
                    BossPopupKind popKind = _linkPopupHighestZone == BossHitZone.StaggerCrit
                        ? BossPopupKind.StaggerCrit
                        : _linkPopupHighestZone == BossHitZone.CoreCrit
                            ? BossPopupKind.CoreCrit
                            : BossPopupKind.ArmorChip;
                    string txt = popKind == BossPopupKind.ArmorChip ? $"{displayVal}" : $"{displayVal}!";
                    EmitBossPopup(_linkPopupLastPos, txt, popKind);
                    PlayPrecisionHitFeedback(_linkPopupHighestZone, _linkPopupLastPos, isBurst: false);
                    _linkPopupDamageAccum = 0f;
                    _linkPopupHighestZone = BossHitZone.Armor;
                }
            }

            // Apply precision health reduction with Part 3 Phase-2 Gate (50%), Desperation Gate (22%) & Finale Death Sequence (0%)!
            float halfHp = EffectiveMaxHealth * BossFairFightRules.Phase2HealthThreshold01;
            float despHp = EffectiveMaxHealth * BossFairFightRules.DesperationHealthThreshold01;
            float nextHealth = _health - finalDamage;

            if (!_phase2CheckpointSaved && nextHealth <= halfHp)
            {
                // Part 3 Step 2: Clamp cleanly at 50%, save Checkpoint, enter Immune Phase Transition!
                _health = halfHp;
                BeginPhase2Transition();
                UpdateDiagnostics();
                return;
            }

            // Part 3 Step 6: Clamp cleanly at 22% so no huge burst or Stagger window can skip Desperation!
            if (_isPhase2Enraged && !_desperationTriggered && nextHealth <= despHp)
            {
                _health = despHp;
                BeginDesperationCharge();
                UpdateDiagnostics();
                return;
            }

            // Part 3 Step 6: Check Desperation interrupt BEFORE checking 0 HP so landing the interrupt always rewards Stagger!
            if (inDesperation &&
                _desperationInterruptAccum >= BossFairFightRules.GetDesperationInterruptRequiredDamage(EffectiveMaxHealth))
            {
                _health = Mathf.Max(EffectiveMaxHealth * 0.06f, nextHealth);
                EmitBossPopup((Vector2)transform.position + new Vector2(0f, 1.25f), "PATLAMA ENGELLENDİ!", BossPopupKind.DesperationInterrupted);
                TriggerBossStaggerBreak();
                UpdateDiagnostics();
                return;
            }

            if (nextHealth <= 0f)
            {
                // Part 3 Step 9 & 10: Final Hit Slow-Mo -> Freeze -> Flash -> Piece-by-Piece Death!
                _health = 0f;
                BeginBossDeathSequence();
                UpdateDiagnostics();
                return;
            }

            _health = nextHealth;

            if (_bossFightState != BossFightState.Staggered &&
                _bossFightState != BossFightState.DesperationCharge &&
                _bossStaggerCurrent >= BossStaggerMax - 0.001f)
            {
                TriggerBossStaggerBreak();
            }

            UpdateDiagnostics();
        }

        private void BeginPhase2Transition()
        {
            if (_bossFightState == BossFightState.Staggered)
            {
                _bossStaggerBreakCount++;
                _bossStaggerMax = BossFairFightRules.GetStaggerThresholdForBreakCount(_bossStaggerBreakCount);
            }
            _bossStaggerCurrent = 0f;
            _phase2CheckpointSaved = true;
            _bossArenaBroken = true;
            _bossFightState = BossFightState.PhaseTransition;
            _bossStateElapsed = 0f;
            _bossStateDuration = BossFairFightRules.PhaseTransitionDurationSeconds;
            _activeMeteorCount = 0;
            _coreBeamFiring = false;
            _bossLaserFireFlashRemaining = 0f;
            _combatState = ArcHunterCombatState.Recover;

            Vector2 center = _bossArenaSealActive ? _bossArenaSealCenter : (Vector2)transform.position;
            float radius = _bossArenaSealActive ? _bossArenaSealRadius : 6.4f;
            SpawnArenaCoverPillars(center, radius);

            EmitBossPopup((Vector2)transform.position + new Vector2(0f, 1.15f), "⚑ KONTROL NOKTASI!", BossPopupKind.CheckpointSaved);
            BossPhaseTransitionStarted?.Invoke(_bossWorldIndex, center, radius);

            if (Application.isPlaying)
            {
                Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                vfx?.PlayResonanceCompleteWave(transform.position);
                vfx?.PlayHitSparks(transform.position, new Color(1f, 0.45f, 0.28f, 1f), 16, 1.35f);
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetPhaseTransitionCrackClip(), 1.0f, 0.96f, 1.02f);
                FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.32f, 0.72f, 42f);
                Glassfall.Presentation.BossEncounterDirector.Instance?.TriggerArenaBreakVisuals(center, radius);
            }
        }

        private void SpawnArenaCoverPillars(Vector2 arenaCenter, float arenaRadius)
        {
            BossFairFightRules.ComputeCoverPillarPositions(
                arenaCenter,
                arenaRadius,
                out BossCoverPillar left,
                out BossCoverPillar right);
            _coverPillars[0] = new BossCoverPillar(ConstrainToPlayableBounds(left.Position), left.Radius);
            _coverPillars[1] = new BossCoverPillar(ConstrainToPlayableBounds(right.Position), right.Radius);
            _coverPillarCount = 2;
        }

        private void BeginDesperationCharge()
        {
            _desperationTriggered = true;
            _desperationInterruptAccum = 0f;
            _bossFightState = BossFightState.DesperationCharge;
            _bossStateElapsed = 0f;
            _bossStateDuration = BossFairFightRules.DesperationChargeDurationSeconds;
            _activeMeteorCount = 0;
            _coreBeamFiring = false;
            _bossLaserFireFlashRemaining = 0f;
            _bossCurrentMoveDodged = false;
            _combatState = ArcHunterCombatState.Telegraph;

            EmitBossPopup((Vector2)transform.position + new Vector2(0f, 1.15f), "ÇEKİRDEĞE VUR!", BossPopupKind.PunishOpen);

            if (Application.isPlaying)
            {
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetDesperationAlarmClip(), 0.96f, 0.98f, 1.02f);
                FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.18f, 0.40f, 36f);
            }
        }

        public void BeginBossDeathSequence()
        {
            if (_defeated || _bossFightState == BossFightState.Dying)
                return;

            _health = 0f;
            _bossFightState = BossFightState.Dying;
            _bossStateElapsed = 0f;
            _bossStateDuration = BossFairFightRules.TotalDeathSequenceDuration;
            _activeMeteorCount = 0;
            _hazardPatchCount = 0;
            _coreBeamFiring = false;
            _bossLaserFireFlashRemaining = 0f;
            _takingLinkDamage = false;
            _deathCrumbleBurstsFired = 0;
            _deathFreezeFired = false;
            _deathCoreOutFired = false;
            ClearBossMinions();

            if (Application.isPlaying)
            {
                _deathSlowMoActive = true;
                Glassfall.Gameplay.Run.TimeScaleArbiter.SetLayer(
                    Glassfall.Gameplay.Run.TimeScaleLayer.BossDeathSlowMo,
                    0.18f);
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetFinalHitBoomClip(), 1.0f, 0.98f, 1.02f);
                Glassfall.Presentation.BossEncounterDirector.Instance?.TriggerFinalHitFlash();
                GetCameraFeedback()?.PlayBossShake(0.36f, 0.55f, 44f);
            }
        }

        private void UpdateBossDeathSequence(float unscaledDt)
        {
            if (Application.isPlaying && Glassfall.Presentation.PauseMenuOverlay.IsPaused)
                return;

            _bossStateElapsed += unscaledDt;

            float slowEnd = BossFairFightRules.FinalHitSlowMoDuration;
            float freezeEnd = slowEnd + BossFairFightRules.FinalHitFreezeDuration;
            float crumbleEnd = freezeEnd + BossFairFightRules.PieceByPieceCrumbleDuration;

            if (_bossStateElapsed < slowEnd)
                return;

            if (_bossStateElapsed < freezeEnd)
            {
                if (!_deathFreezeFired)
                {
                    _deathFreezeFired = true;
                    if (Application.isPlaying)
                    {
                        Glassfall.Gameplay.Run.TimeScaleArbiter.SetLayer(
                            Glassfall.Gameplay.Run.TimeScaleLayer.BossDeathFreeze,
                            0.01f);
                        Glassfall.Presentation.BossEncounterDirector.Instance?.TriggerFinalHitFlash(stronger: true);
                    }
                }
                return;
            }

            // Restore full speed for piece-by-piece crumble!
            RestoreDeathTimeScaleIfNeeded();

            if (_bossStateElapsed < crumbleEnd)
            {
                float crumbleT = Mathf.Clamp01((_bossStateElapsed - freezeEnd) / BossFairFightRules.PieceByPieceCrumbleDuration);
                int desiredBursts = Mathf.FloorToInt(crumbleT * 5f) + 1;
                while (_deathCrumbleBurstsFired < desiredBursts && _deathCrumbleBurstsFired < 5)
                {
                    _deathCrumbleBurstsFired++;
                    if (Application.isPlaying)
                    {
                        Vector2 jitter = new Vector2(
                            UnityEngine.Random.Range(-0.75f, 0.75f),
                            UnityEngine.Random.Range(-0.65f, 0.65f));
                        Vector2 burstPos = (Vector2)transform.position + jitter;
                        BossAnatomyLayout layout = BossFairFightRules.GetAnatomyLayout(_bossWorldIndex);
                        Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(burstPos, layout.CoreGlowColor, 8, 1.25f);
                        Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                            Glassfall.Presentation.BossAudioSynthesizer.GetDeathCrumbleClip(), 0.78f, 0.85f + _deathCrumbleBurstsFired * 0.05f, 1.08f);
                        FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.14f, 0.18f, 32f);
                    }
                }
                return;
            }

            if (!_deathCoreOutFired)
            {
                _deathCoreOutFired = true;
                if (Application.isPlaying)
                {
                    Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                        Glassfall.Presentation.BossAudioSynthesizer.GetCoreExtinguishClip(), 0.90f, 0.98f, 1.02f);
                    Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayResonanceCompleteWave(BossCoreWorldPosition);
                }
            }

            if (_bossStateElapsed >= _bossStateDuration)
            {
                // Step 11: Trigger Boss Defeated Victory Banner + Collectible Core + Way Out Opens!
                if (Application.isPlaying)
                {
                    Glassfall.Presentation.BossEncounterDirector.Instance?.TriggerBossVictoryCelebration(
                        BossCoreWorldPosition,
                        _bossWorldIndex);
                }
                Defeat();
            }
        }

        public void TriggerBossStaggerBreak()
        {
            if (!_isWorldBoss || _defeated || IsBossImmune || _bossFightState == BossFightState.Staggered)
                return;

            _bossFightState = BossFightState.Staggered;
            _bossStateElapsed = 0f;
            _bossStateDuration = BossFairFightRules.StaggerDurationSeconds;
            _bossStaggerCurrent = BossStaggerMax;
            _activeMeteorCount = 0;
            _bossLaserFireFlashRemaining = 0f;
            _bossCurrentMoveHitPlayer = false;
            _bossSlamImpactFired = false;
            _bossSweepFired = false;
            _combatState = ArcHunterCombatState.Recover;

            Vector2 pos = transform.position;
            EmitBossPopup(pos + new Vector2(0f, 1.05f), "SERSEMLEDİ!", BossPopupKind.StaggerBreak);

            if (Application.isPlaying)
            {
                Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                if (vfx != null)
                {
                    vfx.PlayResonanceCompleteWave(pos);
                    vfx.PlayHitSparks(pos, new Color(1f, 0.88f, 0.25f, 1f), 14, 1.35f);
                    vfx.TriggerHitstop(0.075f);
                }

                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetStaggerBreakClip(),
                    1.0f,
                    0.98f,
                    1.02f);
                FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.28f, 0.45f, 40f);
            }
        }

        public void StepBossFairFightForTest(float dt, Vector2 simulatedPlayerPos)
        {
            if (!_isWorldBoss || _defeated || _bossIntroLocked)
                return;

            if (_bossFightState == BossFightState.Dying)
            {
                UpdateBossDeathSequence(Mathf.Max(0f, dt));
                return;
            }

            UpdateWorldBossFairFightInternal(transform.position, Mathf.Max(0f, dt), simulatedPlayerPos, hasRealPlayer: false);
        }

        private void UpdateWorldBossFairFight(Vector2 currentPosition, float dt)
        {
            // Part 3 Steps 9 & 10: Death Sequence uses unscaled time so Slow-Mo & Hit-Freeze advance cleanly!
            if (_bossFightState == BossFightState.Dying)
            {
                UpdateBossDeathSequence(Time.unscaledDeltaTime);
                return;
            }

            if (_bossLaserFireFlashRemaining > 0f)
                _bossLaserFireFlashRemaining = Mathf.Max(0f, _bossLaserFireFlashRemaining - dt);
            if (_bossBodyContactCooldown > 0f)
                _bossBodyContactCooldown = Mathf.Max(0f, _bossBodyContactCooldown - dt);
            if (_hazardTickCooldown > 0f)
                _hazardTickCooldown = Mathf.Max(0f, _hazardTickCooldown - dt);
            if (_coreBeamHitCooldown > 0f)
                _coreBeamHitCooldown = Mathf.Max(0f, _coreBeamHitCooldown - dt);

            // Step 8, 10 & PhaseTransition: Body contact hazard is disabled during PunishWindow, Staggered, PhaseTransition, and Desperation!
            if (_bossFightState != BossFightState.PunishWindow &&
                _bossFightState != BossFightState.Staggered &&
                _bossFightState != BossFightState.PhaseTransition &&
                _bossFightState != BossFightState.DesperationCharge)
            {
                EnforceSolidBossBody(currentPosition);
            }

            // Solid Cover Pillars also push player droplets out cleanly (never trap them inside!)
            EnforceSolidCoverPillarsOnPlayer();

            // Step 5: Tick lingering hazard patches left behind in Phase 2
            TickHazardPatches(dt, hasRealPlayer: true);

            // Step 4: Periodic Phase 2 Minion summons
            if (_isPhase2Enraged &&
                _bossFightState != BossFightState.PhaseTransition &&
                _bossFightState != BossFightState.Staggered &&
                _bossFightState != BossFightState.DesperationCharge)
            {
                UpdatePhase2MinionSpawning(currentPosition, dt);
            }

            DropletController target = GetCandidateTarget(currentPosition);
            Vector2 playerPos = target != null
                ? ConstrainToPlayableBounds(target.transform.position)
                : currentPosition + Vector2.down * 2.5f;

            UpdateWorldBossFairFightInternal(currentPosition, dt, playerPos, hasRealPlayer: target != null);
        }

        private void UpdateWorldBossFairFightInternal(
            Vector2 currentPosition,
            float dt,
            Vector2 playerPos,
            bool hasRealPlayer)
        {
            // Step 10: Gentle stagger decay only after prolonged pause without weak-point pressure.
            if (_bossFightState != BossFightState.Staggered &&
                _bossStaggerCurrent > 0f &&
                Time.time - _lastStaggerGainTime >= BossFairFightRules.StaggerDecayDelaySeconds)
            {
                _bossStaggerCurrent = Mathf.Max(0f, _bossStaggerCurrent - BossFairFightRules.StaggerDecayPerSecond * dt);
            }

            _bossStateElapsed += dt;

            switch (_bossFightState)
            {
                case BossFightState.Approach:
                    _combatState = ArcHunterCombatState.Hunt;
                    Vector2 toPlayer = playerPos - currentPosition;
                    float dist = toPlayer.magnitude;
                    if (dist > 3.1f && dist > 0.01f)
                    {
                        Vector2 dir = ConstrainDirectionAtBounds(currentPosition, toPlayer / dist, playerPos);
                        MoveByDirection(dir, moveSpeed * 0.92f, dt);
                    }
                    else if (dist < 1.8f && dist > 0.01f)
                    {
                        Vector2 away = ConstrainDirectionAtBounds(currentPosition, -(toPlayer / dist), currentPosition - toPlayer);
                        MoveByDirection(away, moveSpeed * 0.55f, dt);
                    }

                    if (_bossStateElapsed >= _bossStateDuration)
                    {
                        BeginBossMoveWindup(transform.position, playerPos);
                    }
                    break;

                case BossFightState.Windup:
                    _combatState = ArcHunterCombatState.Telegraph;
                    UpdateBossMoveWindup(currentPosition, playerPos, dt);
                    break;

                case BossFightState.Execute:
                    _combatState = ArcHunterCombatState.CommitAttack;
                    UpdateBossMoveExecute(currentPosition, dt, hasRealPlayer);
                    break;

                case BossFightState.StepRecover:
                    _combatState = ArcHunterCombatState.Recover;
                    if (_bossStateElapsed >= _bossStateDuration)
                    {
                        _bossPatternIndex++;
                        BeginBossMoveWindup(transform.position, playerPos);
                    }
                    break;

                case BossFightState.PunishWindow:
                    _combatState = ArcHunterCombatState.Recover;
                    if (_bossStateElapsed >= _bossStateDuration)
                    {
                        _bossPatternIndex = 0;
                        _bossFightState = BossFightState.Approach;
                        _bossStateElapsed = 0f;
                        _bossStateDuration = _isPhase2Enraged ? 0.52f : 0.72f;
                    }
                    break;

                case BossFightState.Staggered:
                    _combatState = ArcHunterCombatState.Recover;
                    if (_bossStateElapsed >= _bossStateDuration)
                    {
                        _bossStaggerBreakCount++;
                        _bossStaggerMax = BossFairFightRules.GetStaggerThresholdForBreakCount(_bossStaggerBreakCount);
                        _bossStaggerCurrent = 0f;
                        _bossPatternIndex = 0;
                        _bossFightState = BossFightState.Approach;
                        _bossStateElapsed = 0f;
                        _bossStateDuration = 0.85f;
                    }
                    break;

                case BossFightState.PhaseTransition:
                    _combatState = ArcHunterCombatState.Recover;
                    if (_bossStateElapsed >= _bossStateDuration)
                    {
                        if (!_isPhase2Enraged)
                            TriggerPhase2Enrage();
                        if (hasRealPlayer)
                            SummonPhase2Minions(currentPosition, 2);
                        _bossPatternIndex = 0;
                        _phase2CycleCount = 0;
                        _bossFightState = BossFightState.Approach;
                        _bossStateElapsed = 0f;
                        _bossStateDuration = 0.55f;
                    }
                    break;

                case BossFightState.CoreBeam:
                    UpdateCoreBeamState(currentPosition, playerPos, dt, hasRealPlayer);
                    break;

                case BossFightState.DesperationCharge:
                    UpdateDesperationChargeState(currentPosition, dt, hasRealPlayer);
                    break;

                case BossFightState.Dying:
                    UpdateBossDeathSequence(dt);
                    break;
            }
        }

        private void UpdateCoreBeamState(Vector2 bossPos, Vector2 playerPos, float dt, bool hasRealPlayer)
        {
            float windup = BossFairFightRules.CoreBeamWindupSeconds;
            if (_bossStateElapsed < windup)
            {
                _coreBeamFiring = false;
                _combatState = ArcHunterCombatState.Telegraph;
                // Lock aim early then hold steady before firing!
                if (_bossStateElapsed < windup * 0.45f)
                {
                    Vector2 toP = playerPos - bossPos;
                    if (toP.sqrMagnitude > 0.001f)
                        _coreBeamAngleRad = Mathf.Atan2(toP.y, toP.x) - _coreBeamSweepDir * (38f * Mathf.Deg2Rad);
                }
                Vector2 lockDir = new Vector2(Mathf.Cos(_coreBeamAngleRad), Mathf.Sin(_coreBeamAngleRad));
                _coreBeamEndpoint = BossFairFightRules.EvaluateCoreBeamEndpointWithCover(
                    bossPos, lockDir, BossFairFightRules.CoreBeamRange, _coverPillars, _coverPillarCount, out _coreBeamBlockedByCover);
                return;
            }

            if (!_coreBeamFiring)
            {
                _coreBeamFiring = true;
                if (Application.isPlaying)
                {
                    Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                        Glassfall.Presentation.BossAudioSynthesizer.GetCoreBeamFireClip(), 0.94f, 0.98f, 1.03f);
                    FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.20f, 0.45f, 38f);
                }
            }

            _combatState = ArcHunterCombatState.CommitAttack;
            float sweepSpeedRad = (96f * Mathf.Deg2Rad) / Mathf.Max(0.5f, BossFairFightRules.CoreBeamSweepSeconds);
            _coreBeamAngleRad += _coreBeamSweepDir * sweepSpeedRad * dt;

            Vector2 dir = new Vector2(Mathf.Cos(_coreBeamAngleRad), Mathf.Sin(_coreBeamAngleRad));
            _coreBeamEndpoint = BossFairFightRules.EvaluateCoreBeamEndpointWithCover(
                bossPos, dir, BossFairFightRules.CoreBeamRange, _coverPillars, _coverPillarCount, out _coreBeamBlockedByCover);

            if (hasRealPlayer && _coreBeamHitCooldown <= 0f)
            {
                EvaluateCoreBeamDamageOnPlayer(bossPos, _coreBeamEndpoint);
            }

            if (_bossStateElapsed >= _bossStateDuration)
            {
                _coreBeamFiring = false;
                _bossFightState = BossFightState.PunishWindow;
                _bossStateElapsed = 0f;
                _bossStateDuration = BossFairFightRules.GetPunishDuration(true);
                EmitBossPopup((Vector2)transform.position + new Vector2(0f, 1.0f), "AÇIK!", BossPopupKind.PunishOpen);
            }
        }

        private void EvaluateCoreBeamDamageOnPlayer(Vector2 beamOrigin, Vector2 beamEnd)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return;

            bool check(DropletController d) => BossFairFightRules.EvaluateCoreBeamHitOnPlayer(
                d.transform.position, d.CurrentRadius, beamOrigin, beamEnd, BossFairFightRules.CoreBeamVisualHalfWidth);

            DropletController primary = linkSystem.SplitSystem.PrimaryController;
            DropletController mirror = linkSystem.IsSplit ? linkSystem.SplitSystem.MirrorController : null;

            bool prevHit = _bossCurrentMoveHitPlayer;
            _bossCurrentMoveHitPlayer = false;
            TryFairHitDroplet(primary, check, beamOrigin, allowRepeatAcrossMeteors: true);
            if (!_bossCurrentMoveHitPlayer && mirror != null)
                TryFairHitDroplet(mirror, check, beamOrigin, allowRepeatAcrossMeteors: true);

            if (_bossCurrentMoveHitPlayer)
                _coreBeamHitCooldown = 0.55f;
            _bossCurrentMoveHitPlayer = prevHit;
        }

        private void UpdateDesperationChargeState(Vector2 bossPos, float dt, bool hasRealPlayer)
        {
            _combatState = ArcHunterCombatState.Telegraph;
            if (_bossStateElapsed < _bossStateDuration)
                return;

            // Player failed to interrupt in time -> HUGE Desperation Shockwave Blast!
            if (Application.isPlaying)
            {
                Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                vfx?.PlayResonanceCompleteWave(bossPos);
                vfx?.PlayHitSparks(bossPos, new Color(1f, 0.32f, 0.24f, 1f), 18, 1.55f);
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetSlamImpactClip(), 1.0f, 0.72f, 0.78f);
                FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.36f, 0.55f, 44f);
            }

            if (hasRealPlayer)
            {
                _bossCurrentMoveHitPlayer = false;
                EvaluateFairCircleAttackOnPlayer(
                    bossPos,
                    6.2f,
                    allowRepeatAcrossMeteors: false,
                    contaminationOverride: BossFairFightRules.DesperationBlastContamination);
            }

            _bossFightState = BossFightState.PunishWindow;
            _bossStateElapsed = 0f;
            _bossStateDuration = BossFairFightRules.GetPunishDuration(true);
            EmitBossPopup(bossPos + new Vector2(0f, 1.0f), "AÇIK!", BossPopupKind.PunishOpen);
        }

        private void AddLingeringHazardPatch(Vector2 pos)
        {
            if (!_isPhase2Enraged)
                return;

            Vector2 clamped = ConstrainToPlayableBounds(pos);
            BossHazardPatch patch = new BossHazardPatch(
                clamped,
                BossFairFightRules.LingeringHazardVisualRadius,
                BossFairFightRules.LingeringHazardDurationSeconds,
                BossFairFightRules.LingeringHazardDurationSeconds);

            if (_hazardPatchCount < _hazardPatches.Length)
            {
                _hazardPatches[_hazardPatchCount++] = patch;
            }
            else
            {
                for (int i = 1; i < _hazardPatches.Length; i++)
                    _hazardPatches[i - 1] = _hazardPatches[i];
                _hazardPatches[_hazardPatches.Length - 1] = patch;
            }
        }

        private void TickHazardPatches(float dt, bool hasRealPlayer)
        {
            for (int i = _hazardPatchCount - 1; i >= 0; i--)
            {
                BossHazardPatch p = _hazardPatches[i];
                float rem = p.Remaining - dt;
                if (rem <= 0f)
                {
                    for (int j = i + 1; j < _hazardPatchCount; j++)
                        _hazardPatches[j - 1] = _hazardPatches[j];
                    _hazardPatchCount--;
                }
                else
                {
                    _hazardPatches[i] = new BossHazardPatch(p.Position, p.Radius, rem, p.Duration);
                }
            }

            if (!hasRealPlayer || _hazardPatchCount == 0 || _hazardTickCooldown > 0f || linkSystem == null || linkSystem.SplitSystem == null)
                return;

            DropletController primary = linkSystem.SplitSystem.PrimaryController;
            DropletController mirror = linkSystem.IsSplit ? linkSystem.SplitSystem.MirrorController : null;

            for (int i = 0; i < _hazardPatchCount; i++)
            {
                BossHazardPatch p = _hazardPatches[i];
                DropletController hitDroplet = null;
                if (primary != null && primary.gameObject.activeInHierarchy &&
                    BossFairFightRules.EvaluateForgivingCircleHit(primary.transform.position, primary.CurrentRadius, p.Position, p.Radius))
                {
                    hitDroplet = primary;
                }
                else if (mirror != null && mirror.gameObject.activeInHierarchy &&
                    BossFairFightRules.EvaluateForgivingCircleHit(mirror.transform.position, mirror.CurrentRadius, p.Position, p.Radius))
                {
                    hitDroplet = mirror;
                }

                if (hitDroplet != null)
                {
                    Glassfall.Gameplay.Run.ContaminationSystem contam = GetContaminationSystem();
                    if (contam != null && !contam.IsInDodgeSafeFrames && !contam.IsShielded)
                    {
                        _hazardTickCooldown = 0.65f;
                        contam.ApplyMinorContaminationHit(0.06f);
                        Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                            hitDroplet.transform.position, new Color(1f, 0.45f, 0.22f, 1f), 4, 0.85f);
                    }
                    break;
                }
            }
        }

        private void EnforceSolidCoverPillarsOnPlayer()
        {
            if (_coverPillarCount <= 0 || linkSystem == null || linkSystem.SplitSystem == null)
                return;

            for (int i = 0; i < _coverPillarCount; i++)
            {
                BossCoverPillar pillar = _coverPillars[i];
                PushDropletOutOfPillar(linkSystem.SplitSystem.PrimaryController, pillar);
                if (linkSystem.IsSplit)
                    PushDropletOutOfPillar(linkSystem.SplitSystem.MirrorController, pillar);
            }
        }

        private static void PushDropletOutOfPillar(DropletController droplet, BossCoverPillar pillar)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            Vector2 dPos = droplet.transform.position;
            Vector2 delta = dPos - pillar.Position;
            float dist = delta.magnitude;
            float minDist = pillar.Radius + droplet.CurrentRadius;
            if (dist >= minDist)
                return;

            Vector2 dir = dist > 0.001f ? delta / dist : Vector2.right;
            Vector2 resolved = pillar.Position + dir * (minDist + 0.02f);
            droplet.transform.position = new Vector3(resolved.x, resolved.y, droplet.transform.position.z);
            Rigidbody2D rb = droplet.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = resolved;
                float inward = Vector2.Dot(rb.linearVelocity, -dir);
                if (inward > 0f)
                    rb.linearVelocity += dir * inward;
            }
        }

        private void UpdatePhase2MinionSpawning(Vector2 bossPos, float dt)
        {
            PruneDeadBossMinions();
            if (_bossMinions.Count >= 2)
                return;

            _nextMinionSummonCooldown -= dt;
            if (_nextMinionSummonCooldown <= 0f)
            {
                _nextMinionSummonCooldown = 14.0f;
                SummonPhase2Minions(bossPos, 2 - _bossMinions.Count);
            }
        }

        private void SummonPhase2Minions(Vector2 bossPos, int count)
        {
            if (!Application.isPlaying || count <= 0)
                return;

            SplitLinkCombat combat = FindAnyObjectByType<SplitLinkCombat>();
            Glassfall.Gameplay.Run.ContaminationSystem contam = FindAnyObjectByType<Glassfall.Gameplay.Run.ContaminationSystem>();
            if (combat == null || linkSystem == null)
                return;

            for (int i = 0; i < count; i++)
            {
                float angle = (i == 0 ? 0.8f : -2.3f) + UnityEngine.Random.Range(-0.35f, 0.35f);
                Vector2 spawnPos = ConstrainToPlayableBounds(bossPos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 2.15f);
                GameObject miteObj = new GameObject($"BossPhase2Minion_{_bossWorldIndex}_{_bossMinions.Count + 1}");
                miteObj.transform.position = spawnPos;
                SparkMite mite = miteObj.AddComponent<SparkMite>();
                mite.Configure(linkSystem, contam, playableBounds, i * 2.1f);
                combat.RegisterTarget(mite);
                _bossMinions.Add(miteObj);
                Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    spawnPos, BossFairFightRules.GetAnatomyLayout(_bossWorldIndex).CoreGlowColor, 6, 1.0f);
            }
        }

        private void PruneDeadBossMinions()
        {
            for (int i = _bossMinions.Count - 1; i >= 0; i--)
            {
                GameObject go = _bossMinions[i];
                if (go == null)
                {
                    _bossMinions.RemoveAt(i);
                    continue;
                }
                SparkMite m = go.GetComponent<SparkMite>();
                if (m == null || m.IsDefeated)
                {
                    _bossMinions.RemoveAt(i);
                }
            }
        }

        private void ClearBossMinions()
        {
            SplitLinkCombat combat = _bossMinions.Count > 0 ? FindAnyObjectByType<SplitLinkCombat>() : null;
            for (int i = 0; i < _bossMinions.Count; i++)
            {
                GameObject go = _bossMinions[i];
                if (go == null) continue;
                SparkMite m = go.GetComponent<SparkMite>();
                if (m != null && combat != null)
                    combat.UnregisterTarget(m);
                if (Application.isPlaying)
                    Destroy(go);
                else
                    DestroyImmediate(go);
            }
            _bossMinions.Clear();
        }

        private void BeginBossMoveWindup(Vector2 bossPos, Vector2 playerPos)
        {
            _currentBossMove = BossFairFightRules.GetPatternMove(_bossWorldIndex, _bossPatternIndex, _isPhase2Enraged);
            _bossFightState = BossFightState.Windup;
            _bossStateElapsed = 0f;
            // Part 3 Step 5 (The Twist): "And a slam that waits." — Phase 2 Slam adds a fake-out hold beat!
            _bossStateDuration = _currentBossMove.WindupSeconds +
                (_isPhase2Enraged && _currentBossMove.Kind == BossMoveKind.Slam
                    ? BossFairFightRules.Phase2DelayedSlamExtraHoldSeconds
                    : 0f);
            _bossCurrentMoveHitPlayer = false;
            _bossCurrentMoveDodged = false;
            _bossSlamImpactFired = false;
            _bossSweepFired = false;
            _activeMeteorCount = 0;

            Vector2 toPlayer = playerPos - bossPos;
            Vector2 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : Vector2.down;
            _committedDirection = dir;

            if (_currentBossMove.Kind == BossMoveKind.Slam)
            {
                _bossSlamOrigin = bossPos;
                float slamDist = Mathf.Min(_currentBossMove.VisualRange, Mathf.Max(2.2f, toPlayer.magnitude + 0.55f));
                _bossSlamDestination = ConstrainToPlayableBounds(bossPos + dir * slamDist);
            }
            else if (_currentBossMove.Kind == BossMoveKind.Throw)
            {
                ScheduleMeteorStrikes(bossPos, playerPos);
            }
            else if (_currentBossMove.Kind == BossMoveKind.Sweep)
            {
                float aimAngle = Mathf.Atan2(dir.y, dir.x);
                _bossSweepAngleRad = aimAngle;
                _bossLaserAngleRad = aimAngle;
            }

            if (Application.isPlaying)
            {
                float pitch = _currentBossMove.Kind == BossMoveKind.Slam ? 0.90f
                    : _currentBossMove.Kind == BossMoveKind.Throw ? 1.08f
                    : 1.0f;
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetWindupTellClip(),
                    0.76f,
                    pitch,
                    pitch + 0.03f);
            }
        }

        private void ScheduleMeteorStrikes(Vector2 bossPos, Vector2 playerPos)
        {
            int count = Mathf.Clamp(_currentBossMove.StrikeCount, 1, _activeMeteors.Length);
            _activeMeteorCount = count;
            Vector2 leadDir = Vector2.zero;
            DropletController primary = linkSystem != null && linkSystem.SplitSystem != null
                ? linkSystem.SplitSystem.PrimaryController
                : null;
            if (primary != null && primary.CurrentVelocity.sqrMagnitude > 0.25f)
                leadDir = primary.CurrentVelocity.normalized;

            for (int i = 0; i < count; i++)
            {
                Vector2 spot;
                if (i == 0)
                {
                    spot = playerPos;
                }
                else
                {
                    float ringAngle = (i - 1) * (Mathf.PI * 2f / Mathf.Max(1, count - 1)) + (_bossPatternIndex * 0.6f);
                    Vector2 offset = new Vector2(Mathf.Cos(ringAngle), Mathf.Sin(ringAngle)) * 2.15f + leadDir * (i * 0.55f);
                    spot = ConstrainToPlayableBounds(playerPos + offset);
                }

                float delay = i * 0.24f;
                float teleDur = Mathf.Max(0.75f, _currentBossMove.WindupSeconds * 0.95f);
                _activeMeteors[i] = new BossMeteorStrike(
                    spot,
                    delay,
                    teleDur,
                    _currentBossMove.VisualRadiusOrWidth,
                    elapsed: 0f,
                    detonated: false);
            }
            _bossTargetedStrikePos = _activeMeteors[0].TargetPos;
        }

        private void UpdateBossMoveWindup(Vector2 bossPos, Vector2 playerPos, float dt)
        {
            float progress = BossState01;

            // Only gently track during the first 30% of windup; then LOCK the ground warning cleanly so it feels 100% fair!
            if (progress < 0.30f)
            {
                Vector2 toPlayer = playerPos - bossPos;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    Vector2 dir = toPlayer.normalized;
                    _committedDirection = dir;
                    if (_currentBossMove.Kind == BossMoveKind.Slam)
                    {
                        float slamDist = Mathf.Min(_currentBossMove.VisualRange, Mathf.Max(2.2f, toPlayer.magnitude + 0.55f));
                        _bossSlamDestination = ConstrainToPlayableBounds(bossPos + dir * slamDist);
                    }
                    else if (_currentBossMove.Kind == BossMoveKind.Sweep && !_currentBossMove.UsesHollowRing)
                    {
                        float aimAngle = Mathf.Atan2(dir.y, dir.x);
                        _bossSweepAngleRad = aimAngle;
                        _bossLaserAngleRad = aimAngle;
                    }
                }
            }

            if (_currentBossMove.Kind == BossMoveKind.Throw)
            {
                TickMeteors(dt, allowDetonate: false);
            }

            if (_bossStateElapsed >= _bossStateDuration)
            {
                _bossFightState = BossFightState.Execute;
                _bossStateElapsed = 0f;
                _bossStateDuration = _currentBossMove.ExecuteSeconds;
                _bossSlamOrigin = transform.position;
            }
        }

        private void UpdateBossMoveExecute(Vector2 bossPos, float dt, bool hasRealPlayer)
        {
            float t = BossState01;

            if (_currentBossMove.Kind == BossMoveKind.Slam)
            {
                // Smooth heavy lunge along the telegraphed corridor
                float eased = t * t * (3f - 2f * t);
                Vector2 nextPos = ConstrainToPlayableBounds(Vector2.Lerp(_bossSlamOrigin, _bossSlamDestination, eased));
                transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);

                if (hasRealPlayer && !_bossCurrentMoveHitPlayer)
                {
                    // Corridor body check along lunge
                    EvaluateFairCircleAttackOnPlayer(nextPos, _currentBossMove.VisualRadiusOrWidth * 0.85f);
                }

                if (!_bossSlamImpactFired && t >= 0.86f)
                {
                    _bossSlamImpactFired = true;
                    Vector2 impactPos = transform.position;
                    if (Application.isPlaying)
                    {
                        Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                        vfx?.PlayResonanceCompleteWave(impactPos);
                        vfx?.PlayHitSparks(impactPos, BossFairFightRules.GetAnatomyLayout(_bossWorldIndex).CoreGlowColor, 12, 1.25f);
                        Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                            Glassfall.Presentation.BossAudioSynthesizer.GetSlamImpactClip(), 0.96f, 0.95f, 1.03f);
                        FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.22f, 0.32f, 38f);
                    }
                    if (hasRealPlayer && !_bossCurrentMoveHitPlayer)
                    {
                        EvaluateFairCircleAttackOnPlayer(impactPos, _currentBossMove.VisualRadiusOrWidth * 1.18f);
                    }
                    // Part 3 Step 5 ("Fire left behind"): Phase 2 Slam leaves a lingering hazard patch!
                    AddLingeringHazardPatch(impactPos);
                }
            }
            else if (_currentBossMove.Kind == BossMoveKind.Throw)
            {
                TickMeteors(dt, allowDetonate: hasRealPlayer);
            }
            else if (_currentBossMove.Kind == BossMoveKind.Sweep)
            {
                if (_currentBossMove.UsesCrossLaser)
                {
                    if (!_bossSweepFired)
                    {
                        _bossSweepFired = true;
                        _bossLaserFireFlashRemaining = _currentBossMove.ExecuteSeconds;
                        if (Application.isPlaying)
                        {
                            Glassfall.Presentation.GlassfallAudioDirector.PlayPrismBeamRefract();
                            Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(bossPos, new Color(1f, 0.28f, 0.92f, 1f), 14, 1.2f);
                            FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.22f, 0.34f, 40f);
                        }
                    }

                    if (_isPhase2Enraged)
                        _bossLaserAngleRad += dt * 0.42f;

                    if (hasRealPlayer && !_bossCurrentMoveHitPlayer)
                    {
                        EvaluateFairCrossLaserOnPlayer(bossPos, _bossLaserAngleRad, _currentBossMove.VisualRadiusOrWidth);
                    }
                }
                else if (_currentBossMove.UsesHollowRing)
                {
                    if (!_bossSweepFired)
                    {
                        _bossSweepFired = true;
                        if (Application.isPlaying)
                        {
                            Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                            vfx?.PlayResonanceCompleteWave(bossPos);
                            vfx?.PlayHitSparks(bossPos, new Color(0.50f, 0.92f, 1f, 1f), 16, 1.3f);
                            Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                                Glassfall.Presentation.BossAudioSynthesizer.GetSlamImpactClip(), 0.95f, 0.85f, 0.92f);
                            FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.26f, 0.38f, 42f);
                        }
                        if (hasRealPlayer && !_bossCurrentMoveHitPlayer)
                        {
                            EvaluateFairHollowRingOnPlayer(bossPos, _currentBossMove.VisualRadiusOrWidth, _currentBossMove.VisualRange);
                        }
                    }
                }
                else
                {
                    // Crescent Frost Wing Sweep (World 1)
                    if (!_bossSweepFired)
                    {
                        _bossSweepFired = true;
                        if (Application.isPlaying)
                        {
                            Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                            vfx?.PlayHitSparks(bossPos, new Color(0.55f, 0.95f, 1f, 1f), 14, 1.3f);
                            Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                                Glassfall.Presentation.BossAudioSynthesizer.GetSweepWhooshClip(), 0.96f, 0.95f, 1.05f);
                            FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.20f, 0.28f, 34f);
                            FindAnyObjectByType<Glassfall.Gameplay.Surface.WindowFogWipeSystem>()?.ResetFog(_isPhase2Enraged ? 0.50f : 0.36f);
                        }
                    }

                    if (hasRealPlayer && !_bossCurrentMoveHitPlayer && t <= 0.70f)
                    {
                        EvaluateFairArcSweepOnPlayer(bossPos, _bossSweepAngleRad, _currentBossMove.SweepArcDegrees, _currentBossMove.VisualRange);
                    }
                }
            }

            if (_bossStateElapsed >= _bossStateDuration)
            {
                FinishCurrentBossPatternMove();
            }
        }

        private void TickMeteors(float dt, bool allowDetonate)
        {
            for (int i = 0; i < _activeMeteorCount; i++)
            {
                BossMeteorStrike m = _activeMeteors[i];
                if (m.Detonated)
                    continue;

                float nextElapsed = m.Elapsed + dt;
                bool detonated = false;
                if (allowDetonate && nextElapsed >= m.DelayBeforeStart + m.TelegraphDuration)
                {
                    detonated = true;
                    if (Application.isPlaying)
                    {
                        BossAnatomyLayout layout = BossFairFightRules.GetAnatomyLayout(_bossWorldIndex);
                        Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
                        vfx?.PlayResonanceCompleteWave(m.TargetPos);
                        vfx?.PlayHitSparks(m.TargetPos, layout.CoreGlowColor, 10, 1.2f);
                        vfx?.PlayWaterSplashDroplets(m.TargetPos, 6, 1.15f);
                        Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                            Glassfall.Presentation.BossAudioSynthesizer.GetMeteorImpactClip(), 0.85f, 0.92f, 1.10f);
                        FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayBossShake(0.14f, 0.20f, 34f);
                    }

                    EvaluateFairCircleAttackOnPlayer(m.TargetPos, m.VisualRadius, allowRepeatAcrossMeteors: true);
                }

                _activeMeteors[i] = new BossMeteorStrike(
                    m.TargetPos,
                    m.DelayBeforeStart,
                    m.TelegraphDuration,
                    m.VisualRadius,
                    nextElapsed,
                    detonated);
            }
        }

        private void FinishCurrentBossPatternMove()
        {
            _activeMeteorCount = 0;
            BossMoveSpec[] pattern = BossFairFightRules.GetPattern(_bossWorldIndex);

            if (_bossPatternIndex >= pattern.Length - 1)
            {
                // Part 3 Step 5 ("Fire left behind"): Phase 2 Sweep leaves a lingering hazard patch too!
                if (_isPhase2Enraged)
                {
                    Vector2 ahead = (Vector2)transform.position + new Vector2(Mathf.Cos(_bossSweepAngleRad), Mathf.Sin(_bossSweepAngleRad)) * 2.1f;
                    AddLingeringHazardPatch(ahead);
                }

                // Part 3 Step 3 ("New moves: A core beam — HIDE BEHIND A ROCK!"):
                // On Phase 2, every alternate cycle fires the Sweeping Core Beam before PunishWindow!
                if (_isPhase2Enraged && _coverPillarCount > 0 && (_phase2CycleCount % 2 == 0))
                {
                    _phase2CycleCount++;
                    _bossFightState = BossFightState.CoreBeam;
                    _bossStateElapsed = 0f;
                    _bossStateDuration = BossFairFightRules.CoreBeamWindupSeconds + BossFairFightRules.CoreBeamSweepSeconds;
                    _coreBeamSweepDir = (_phase2CycleCount % 4 == 1) ? 1f : -1f;
                    _coreBeamFiring = false;
                    _coreBeamHitCooldown = 0f;
                    _bossCurrentMoveDodged = false;
                    EmitBossPopup((Vector2)transform.position + new Vector2(0f, 1.05f), "SİPER AL!", BossPopupKind.PunishOpen);
                    if (Application.isPlaying)
                    {
                        Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                            Glassfall.Presentation.BossAudioSynthesizer.GetWindupTellClip(), 0.85f, 1.12f, 1.16f);
                    }
                    return;
                }

                if (_isPhase2Enraged)
                    _phase2CycleCount++;

                // Step 8: Chain finisher complete -> Boss is STUCK in Punish Window!
                _bossFightState = BossFightState.PunishWindow;
                _bossStateElapsed = 0f;
                _bossStateDuration = BossFairFightRules.GetPunishDuration(_isPhase2Enraged);
                EmitBossPopup((Vector2)transform.position + new Vector2(0f, 1.0f), "AÇIK!", BossPopupKind.PunishOpen);
            }
            else
            {
                _bossFightState = BossFightState.StepRecover;
                _bossStateElapsed = 0f;
                _bossStateDuration = _currentBossMove.StepRecoverSeconds;
            }
        }

        private void EvaluateFairCircleAttackOnPlayer(
            Vector2 center,
            float visualRadius,
            bool allowRepeatAcrossMeteors = false,
            float contaminationOverride = -1f)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return;

            // Prevent a single meteor/blast from double-hitting both Primary & Mirror droplets!
            bool prevMoveHit = _bossCurrentMoveHitPlayer;
            if (allowRepeatAcrossMeteors)
                _bossCurrentMoveHitPlayer = false;

            TryFairHitDroplet(
                linkSystem.SplitSystem.PrimaryController,
                d => BossFairFightRules.EvaluateForgivingCircleHit(d.transform.position, d.CurrentRadius, center, visualRadius),
                center,
                allowRepeatAcrossMeteors: false,
                contaminationOverride: contaminationOverride);

            if (!_bossCurrentMoveHitPlayer && linkSystem.IsSplit)
            {
                TryFairHitDroplet(
                    linkSystem.SplitSystem.MirrorController,
                    d => BossFairFightRules.EvaluateForgivingCircleHit(d.transform.position, d.CurrentRadius, center, visualRadius),
                    center,
                    allowRepeatAcrossMeteors: false,
                    contaminationOverride: contaminationOverride);
            }

            if (allowRepeatAcrossMeteors)
                _bossCurrentMoveHitPlayer = prevMoveHit || _bossCurrentMoveHitPlayer;
        }

        private void EvaluateFairArcSweepOnPlayer(Vector2 center, float angleRad, float arcDeg, float visualRadius)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return;

            TryFairHitDroplet(
                linkSystem.SplitSystem.PrimaryController,
                d => BossFairFightRules.EvaluateForgivingArcSweepHit(d.transform.position, d.CurrentRadius, center, angleRad, arcDeg, visualRadius),
                center,
                false);

            if (linkSystem.IsSplit)
            {
                TryFairHitDroplet(
                    linkSystem.SplitSystem.MirrorController,
                    d => BossFairFightRules.EvaluateForgivingArcSweepHit(d.transform.position, d.CurrentRadius, center, angleRad, arcDeg, visualRadius),
                    center,
                    false);
            }
        }

        private void EvaluateFairCrossLaserOnPlayer(Vector2 center, float angleRad, float visualHalfWidth)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return;

            TryFairHitDroplet(
                linkSystem.SplitSystem.PrimaryController,
                d => BossFairFightRules.EvaluateForgivingCrossBeamHit(d.transform.position, d.CurrentRadius, center, angleRad, visualHalfWidth),
                center,
                false);

            if (linkSystem.IsSplit)
            {
                TryFairHitDroplet(
                    linkSystem.SplitSystem.MirrorController,
                    d => BossFairFightRules.EvaluateForgivingCrossBeamHit(d.transform.position, d.CurrentRadius, center, angleRad, visualHalfWidth),
                    center,
                    false);
            }
        }

        private void EvaluateFairHollowRingOnPlayer(Vector2 center, float innerSafeRadius, float outerVisualRadius)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return;

            TryFairHitDroplet(
                linkSystem.SplitSystem.PrimaryController,
                d => BossFairFightRules.EvaluateForgivingHollowRingHit(d.transform.position, d.CurrentRadius, center, innerSafeRadius, outerVisualRadius),
                center,
                false);

            if (linkSystem.IsSplit)
            {
                TryFairHitDroplet(
                    linkSystem.SplitSystem.MirrorController,
                    d => BossFairFightRules.EvaluateForgivingHollowRingHit(d.transform.position, d.CurrentRadius, center, innerSafeRadius, outerVisualRadius),
                    center,
                    false);
            }
        }

        private void TryFairHitDroplet(
            DropletController droplet,
            Func<DropletController, bool> hitPredicate,
            Vector2 knockbackOrigin,
            bool allowRepeatAcrossMeteors,
            float contaminationOverride = -1f)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;
            if (!allowRepeatAcrossMeteors && _bossCurrentMoveHitPlayer)
                return;
            if (!hitPredicate(droplet))
                return;

            Glassfall.Gameplay.Run.ContaminationSystem contam = GetContaminationSystem();

            // Step 7: Respect Player Dodge Safe Frames (Split / Snap-Merge i-frames) or Avalanche Rush Shield!
            if (contam != null && (contam.IsInDodgeSafeFrames || contam.IsShielded))
            {
                if (!_bossCurrentMoveDodged)
                {
                    _bossCurrentMoveDodged = true;
                    Vector2 dPos = droplet.transform.position;
                    EmitBossPopup(dPos + new Vector2(0f, 0.65f), "KAÇIŞ!", BossPopupKind.ClutchDodge);
                    if (Application.isPlaying)
                    {
                        Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(dPos, new Color(0.35f, 0.98f, 1f, 1f), 7, 1.15f);
                        Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                            Glassfall.Presentation.BossAudioSynthesizer.GetClutchDodgeClip(), 0.85f, 0.98f, 1.05f);
                        GetAvalancheRush()?.AddCharge(0.08f);
                    }
                }
                return;
            }

            _bossCurrentMoveHitPlayer = true;
            float dmg = contaminationOverride > 0f ? contaminationOverride : _currentBossMove.ContaminationDamage;
            contam?.ApplyMinorContaminationHit(dmg);

            Rigidbody2D rb = droplet.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                Vector2 pushDir = (Vector2)droplet.transform.position - knockbackOrigin;
                pushDir = pushDir.sqrMagnitude > 0.001f ? pushDir.normalized : Vector2.right;
                rb.linearVelocity += pushDir * _currentBossMove.KnockbackSpeed;
            }

            if (Application.isPlaying)
            {
                Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    droplet.transform.position, new Color(1f, 0.34f, 0.30f, 1f), 8, 1.1f);
                GetCameraFeedback()?.PlayCombatImpact(0.70f);
            }
        }

        private void PlayPrecisionHitFeedback(BossHitZone zone, Vector2 pos, bool isBurst)
        {
            if (!Application.isPlaying)
                return;

            if (!isBurst && Time.time < _nextHitSfxTime)
                return;
            _nextHitSfxTime = Time.time + 0.16f;

            Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
            if (zone == BossHitZone.Armor)
            {
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetArmorClinkClip(), 0.55f, 0.92f, 1.08f);
                vfx?.PlayHitSparks(pos, new Color(0.68f, 0.72f, 0.78f, 0.85f), 2, 0.65f);
            }
            else
            {
                float pitch = zone == BossHitZone.StaggerCrit ? 1.16f : 1.0f;
                Glassfall.Presentation.GlassfallAudioDirector.PlayBossOneShot(
                    Glassfall.Presentation.BossAudioSynthesizer.GetCoreCritClip(),
                    isBurst ? 0.92f : 0.70f,
                    pitch - 0.03f,
                    pitch + 0.04f);
                vfx?.PlayHitSparks(pos, new Color(1f, 0.86f, 0.28f, 1f), isBurst ? 9 : 4, isBurst ? 1.25f : 1.0f);
                if (isBurst)
                    vfx?.TriggerHitstop(0.045f);
            }
        }

        private void EmitBossPopup(Vector2 worldPos, string text, BossPopupKind kind)
        {
            BossCombatPopup?.Invoke(new BossCombatPopupEvent(worldPos, text, kind));
        }

        private Glassfall.Gameplay.Surface.AvalancheRushSystem GetAvalancheRush()
        {
            if (_cachedRush == null)
                _cachedRush = FindAnyObjectByType<Glassfall.Gameplay.Surface.AvalancheRushSystem>();
            return _cachedRush;
        }

        private Glassfall.Gameplay.Run.ContaminationSystem GetContaminationSystem()
        {
            if (_cachedContamination == null)
                _cachedContamination = FindAnyObjectByType<Glassfall.Gameplay.Run.ContaminationSystem>();
            return _cachedContamination;
        }

        private Glassfall.Presentation.CameraFeedbackTarget GetCameraFeedback()
        {
            if (_cachedCameraFeedback == null)
                _cachedCameraFeedback = FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>();
            return _cachedCameraFeedback;
        }

        private void EnforceSolidBossBody(Vector2 bossPos)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return;

            // Allow Avalanche Rush to plow through the Boss cleanly!
            Glassfall.Gameplay.Surface.AvalancheRushSystem rush = GetAvalancheRush();
            if (rush != null && rush.IsRushing)
                return;

            const float bossSolidRadius = 0.86f;
            PushDropletOutOfBossBody(linkSystem.SplitSystem.PrimaryController, bossPos, bossSolidRadius);
            if (linkSystem.IsSplit)
                PushDropletOutOfBossBody(linkSystem.SplitSystem.MirrorController, bossPos, bossSolidRadius);
        }

        private void PushDropletOutOfBossBody(DropletController droplet, Vector2 bossPos, float bossRadius)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            Vector2 dPos = droplet.transform.position;
            Vector2 delta = dPos - bossPos;
            float dist = delta.magnitude;
            float minDist = bossRadius + droplet.CurrentRadius;
            if (dist >= minDist)
                return;

            // Gentle physical separation only (no unfair passive contamination punishment when aiming for the Core!)
            Vector2 pushDir = dist > 0.001f ? delta / dist : Vector2.right;
            Vector2 resolved = bossPos + pushDir * (minDist + 0.04f);
            droplet.transform.position = new Vector3(resolved.x, resolved.y, droplet.transform.position.z);

            Rigidbody2D rb = droplet.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = resolved;
                rb.linearVelocity = pushDir * 4.2f;
            }
        }

        private void TriggerPhase2Enrage()
        {
            _isPhase2Enraged = true;
            dashSpeed *= 1.22f;
            attackCooldownSeconds = Mathf.Max(0.45f, attackCooldownSeconds * 0.72f);

            if (!Application.isPlaying)
                return;

            Glassfall.Presentation.CombatVfxDirector vfx = Glassfall.Presentation.CombatVfxDirector.GetOrCreate();
            if (vfx != null)
            {
                vfx.PlayResonanceCompleteWave(transform.position);
                vfx.PlayHitSparks(transform.position, new Color(1f, 0.35f, 0.45f, 1f), 14);
                vfx.TriggerHitstop(0.065f);
            }
            Glassfall.Presentation.GlassfallAudioDirector.PlayPrismBeamRefract();
            FindAnyObjectByType<Glassfall.Presentation.CameraFeedbackTarget>()?.PlayCombatImpact(1.0f);
        }

        public void SetBossIntroLocked(bool locked)
        {
            _bossIntroLocked = locked;
            if (locked)
            {
                _takingLinkDamage = false;
                _novaCharging = false;
                _novaTelegraphElapsed = 0f;
                ResetCombatState();
                if (_isWorldBoss)
                    ResetBossFairFightState(active: true);
            }
            UpdateDiagnostics();
        }

        public void ConfigureBossArenaSeal(Vector2 center, float radius)
        {
            _bossArenaSealActive = radius > 0.5f;
            _bossArenaSealCenter = center;
            _bossArenaSealRadius = Mathf.Max(0.5f, radius);
        }

        public void ClearBossArenaSeal()
        {
            _bossArenaSealActive = false;
        }

        public void ApplyBurstDamage(float amount, Vector2 displacement)
        {
            if (_defeated || _bossIntroLocked || IsBossImmune)
                return;

            bool isHeavyBurst = !SplitLinkCombat.IsAmbientBurstActive &&
                                (SplitLinkCombat.IsHeavyBurstActive || amount >= 1.2f);
            bool shatteredMiniBossArmor = false;
            if (IsMiniBossArmorIntact && isHeavyBurst)
            {
                _miniBossArmorIntact = false;
                shatteredMiniBossArmor = true;
                _combatState = ArcHunterCombatState.Recover;
                _stateRemaining = 1.20f;
                _dashRemainingDistance = 0f;
                _twinDashSecondPending = false;
                _isSecondTwinDash = false;
                Glassfall.Presentation.GlassfallAudioDirector.PlayFrostShellCrack();
                Glassfall.Presentation.CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    transform.position,
                    new Color(0.65f, 1.65f, 1.95f, 1f),
                    14,
                    1.50f);
            }

            if (displacement.sqrMagnitude > 0.0001f)
            {
                float dispScale = _isWorldBoss ? 0.35f : (IsMiniBossArmorIntact ? 0.40f : 1f);
                ApplyBodyDisplacement(displacement * dispScale);
            }

            if (amount > 0f)
            {
                if (_isWorldBoss)
                {
                    ApplyBossPrecisionDamage(amount, BossHitZone.Armor, transform.position, isBurst: true);
                }
                else if (shatteredMiniBossArmor)
                {
                    _health = Mathf.Max(0f, _health - amount);
                    if (_health <= 0f)
                        Defeat();
                    UpdateDiagnostics();
                }
                else
                {
                    ApplyLinkDamage(amount);
                }
            }
        }

        public void ResetHunter()
        {
            _isWorldBoss = false;
            _isMiniBoss = false;
            _activeMiniBossMutation = MiniBossMutation.None;
            _secondaryMiniBossMutation = MiniBossMutation.None;
            _miniBossArmorIntact = false;
            _twinDashSecondPending = false;
            _isSecondTwinDash = false;
            _eventSpeedMultiplier = 1f;
            _loopPactSpeedMultiplier = 1f;
            _morphSlowMultiplier = 1f;
            _morphSlowRemaining = 0f;
            _eventWindVelocity = Vector2.zero;
            _isPhase2Enraged = false;
            _bossIntroLocked = false;
            _bossArenaSealActive = false;
            _bossWorldIndex = 0;
            _bossDisplayTitle = null;
            _novaCharging = false;
            _novaTelegraphElapsed = 0f;
            _novaCooldownRemaining = 999f;
            ResetBossFairFightState(active: false);
            _effectiveMaxHealth = maxHealth;
            transform.localScale = Vector3.one;
            _health = maxHealth;
            _defeated = false;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            movementMode = ArcHunterMovementMode.Chase;
            _strafeDirection = 1;
            massShearSystem?.SetContactThreatEnabled(false);
            ResetCombatState();
            transform.position = ConstrainToPlayableBounds(transform.position);
            UpdateDiagnostics();
        }

        private void UpdateHunt(Vector2 currentPosition, float deltaTime)
        {
            DropletController target = GetCandidateTarget(currentPosition);
            if (target == null)
                return;

            Vector2 targetPosition = ConstrainToPlayableBounds(
                target.transform.position);
            float distance = Vector2.Distance(currentPosition, targetPosition);
            if (Time.time >= _nextAttackAllowedTime &&
                distance <= preferredAttackRange)
            {
                _lockedTarget = target;
                _stateRemaining = 0.1f;
                _combatState = ArcHunterCombatState.TargetLock;
                return;
            }

            Vector2 direction = GetHuntDirection(
                currentPosition,
                targetPosition);
            direction = ConstrainDirectionAtBounds(
                currentPosition,
                direction,
                targetPosition);
            float miniBossMult = _isMiniBoss ? _loopPactSpeedMultiplier : 1f;
            float huntSpeed = ((_isMiniBoss && distance > 7.0f) ? moveSpeed * 1.65f : moveSpeed) *
                              _eventSpeedMultiplier * miniBossMult * MorphSlowMultiplier;
            MoveByDirection(direction, huntSpeed, deltaTime);
        }

        private void UpdateTargetLock(Vector2 currentPosition, float deltaTime)
        {
            if (!IsLockedTargetValid())
            {
                AbortAttackToHunt();
                return;
            }

            _stateRemaining = Mathf.Max(0f, _stateRemaining - deltaTime);
            if (_stateRemaining > 0f)
                return;

            _stateRemaining = telegraphDurationSeconds;
            _attackImpactApplied = false;
            _twinDashSecondPending = HasMiniBossMutation(MiniBossMutation.TwinDash);
            _isSecondTwinDash = false;
            _combatState = ArcHunterCombatState.Telegraph;
        }

        private void UpdateTelegraph(Vector2 currentPosition, float deltaTime)
        {
            if (!IsLockedTargetValid())
            {
                AbortAttackToHunt();
                return;
            }

            // A tell is intentionally readable: only a tiny approach is allowed.
            DropletController target = _lockedTarget;
            Vector2 targetPosition = ConstrainToPlayableBounds(
                target.transform.position);
            Vector2 direction = targetPosition - currentPosition;
            if (direction.sqrMagnitude > 0.0001f)
            {
                MoveByDirection(
                    ConstrainDirectionAtBounds(
                        currentPosition,
                        direction.normalized,
                        targetPosition),
                    moveSpeed * 0.12f,
                    deltaTime);
            }

            _stateRemaining = Mathf.Max(0f, _stateRemaining - deltaTime);
            if (_stateRemaining <= 0f)
                BeginCommittedAttack();
        }

        private void BeginCommittedAttack()
        {
            if (!IsLockedTargetValid())
            {
                AbortAttackToHunt();
                return;
            }

            Vector2 targetPosition = ConstrainToPlayableBounds(
                _lockedTarget.transform.position);
            Vector2 offset = targetPosition - (Vector2)transform.position;
            float distance = offset.magnitude;
            if (distance <= 0.0001f)
                offset = Vector2.right;

            _committedDirection = offset.normalized;
            float dashCap = _isSecondTwinDash ? maxDashDistance * 0.65f : maxDashDistance;
            _dashRemainingDistance = Mathf.Min(
                dashCap,
                Mathf.Max(interactionRadius, distance));
            _combatState = ArcHunterCombatState.CommitAttack;
            _stateRemaining = _dashRemainingDistance /
                Mathf.Max(dashSpeed, 0.1f);
        }

        private void UpdateCommitAttack(Vector2 currentPosition, float deltaTime)
        {
            if (_dashRemainingDistance <= 0.0001f)
            {
                FinishCommittedAttack();
                return;
            }

            float distanceThisFrame = Mathf.Min(
                _dashRemainingDistance,
                dashSpeed * Mathf.Max(0f, deltaTime));
            Vector2 nextPosition = ConstrainToPlayableBounds(
                currentPosition + _committedDirection * distanceThisFrame);
            float travelled = Vector2.Distance(currentPosition, nextPosition);
            transform.position = nextPosition;
            _dashRemainingDistance = Mathf.Max(
                0f,
                _dashRemainingDistance - travelled);
            _stateRemaining = _dashRemainingDistance /
                Mathf.Max(dashSpeed, 0.1f);

            if (!_attackImpactApplied && massShearSystem != null)
            {
                _attackImpactApplied = massShearSystem.TryApplyAttackImpact(
                    _lockedTarget);
            }

            if (travelled <= 0.0001f || _dashRemainingDistance <= 0.0001f)
                FinishCommittedAttack();
        }

        private void FinishCommittedAttack()
        {
            if (HasMiniBossMutation(MiniBossMutation.TwinDash) &&
                _twinDashSecondPending &&
                IsLockedTargetValid())
            {
                _twinDashSecondPending = false;
                _isSecondTwinDash = true;
                _attackImpactApplied = false;
                _dashRemainingDistance = 0f;
                _combatState = ArcHunterCombatState.Telegraph;
                _stateRemaining = 0.38f;
                return;
            }

            _twinDashSecondPending = false;
            _isSecondTwinDash = false;
            _combatState = ArcHunterCombatState.Recover;
            _stateRemaining = recoverDurationSeconds;
            _nextAttackAllowedTime = Time.time + attackCooldownSeconds;
            _lockedTarget = null;
            _dashRemainingDistance = 0f;
        }

        private void UpdateRecover(float deltaTime)
        {
            _stateRemaining = Mathf.Max(0f, _stateRemaining - deltaTime);
            if (_stateRemaining <= 0f)
            {
                _combatState = ArcHunterCombatState.Reposition;
                _stateRemaining = repositionDurationSeconds;
                _strafeDirection *= -1;
            }
        }

        private void UpdateReposition(Vector2 currentPosition, float deltaTime)
        {
            DropletController target = GetCandidateTarget(currentPosition);
            if (target != null)
            {
                Vector2 targetPosition = ConstrainToPlayableBounds(
                    target.transform.position);
                Vector2 repositionDirection =
                    ArcHunterMovement.CalculateStrafeDirection(
                        currentPosition,
                        targetPosition,
                        _strafeDirection,
                        preferredAttackRange);
                if (IsDirectPathOnActiveLink(
                        currentPosition,
                        repositionDirection))
                {
                    repositionDirection = RotateDirection(
                        repositionDirection,
                        _strafeDirection >= 0 ? 35f : -35f);
                }

                repositionDirection = ConstrainDirectionAtBounds(
                    currentPosition,
                    repositionDirection,
                    targetPosition);
                float miniBossRepMult = _isMiniBoss ? _loopPactSpeedMultiplier : 1f;
                MoveByDirection(
                    repositionDirection,
                    moveSpeed * _eventSpeedMultiplier * miniBossRepMult * MorphSlowMultiplier,
                    deltaTime);
            }

            _stateRemaining = Mathf.Max(0f, _stateRemaining - deltaTime);
            if (_stateRemaining <= 0f)
                _combatState = ArcHunterCombatState.Hunt;
        }

        private DropletController GetCandidateTarget(Vector2 currentPosition)
        {
            if (linkSystem == null || linkSystem.SplitSystem == null)
                return null;

            DropletController primary =
                linkSystem.SplitSystem.PrimaryController;
            DropletController mirror =
                linkSystem.SplitSystem.MirrorController;

            if (!linkSystem.IsSplit)
                return IsUsableTarget(primary) ? primary : null;
            if (!IsUsableTarget(mirror))
                return IsUsableTarget(primary) ? primary : null;
            if (!IsUsableTarget(primary))
                return mirror;

            float primaryDistance = Vector2.Distance(
                currentPosition,
                primary.transform.position);
            float mirrorDistance = Vector2.Distance(
                currentPosition,
                mirror.transform.position);
            return primaryDistance <= mirrorDistance ? primary : mirror;
        }

        private bool IsLockedTargetValid()
        {
            if (!IsUsableTarget(_lockedTarget) || linkSystem == null ||
                linkSystem.SplitSystem == null)
            {
                return false;
            }

            DropletController primary =
                linkSystem.SplitSystem.PrimaryController;
            DropletController mirror =
                linkSystem.SplitSystem.MirrorController;
            return _lockedTarget == primary || _lockedTarget == mirror;
        }

        private static bool IsUsableTarget(DropletController target)
        {
            return target != null && target.gameObject.activeInHierarchy;
        }

        private Vector2 GetHuntDirection(
            Vector2 currentPosition,
            Vector2 targetPosition)
        {
            Vector2 direct = targetPosition - currentPosition;
            if (direct.sqrMagnitude <= 0.0001f)
                return Vector2.right;
            direct.Normalize();

            if (IsDirectPathOnActiveLink(currentPosition, direct))
            {
                Vector2 lateral = new Vector2(
                    -direct.y,
                    direct.x) * (_strafeDirection >= 0 ? 1f : -1f);
                return lateral.normalized;
            }

            if (movementMode == ArcHunterMovementMode.Strafe)
            {
                return ArcHunterMovement.CalculateStrafeDirection(
                    currentPosition,
                    targetPosition,
                    _strafeDirection,
                    strafeRadius);
            }

            if (movementMode == ArcHunterMovementMode.WetRoutePressure)
            {
                return ArcHunterMovement.CalculateWetRouteDirection(
                    currentPosition,
                    targetPosition,
                    wetnessField != null
                        ? wetnessField.SampleWorld
                        : null,
                    _strafeDirection,
                    wetRouteProbeDistance,
                    wetRouteBias);
            }

            return direct;
        }

        private bool IsDirectPathOnActiveLink(
            Vector2 currentPosition,
            Vector2 directDirection)
        {
            if (linkSystem == null || !linkSystem.IsSplit)
                return false;

            if (!linkSystem.TryGetTrimmedSegment(
                    0.32f,
                    out Vector2 linkStart,
                    out Vector2 linkEnd))
            {
                return false;
            }

            float probeDistance = Mathf.Max(0.45f, moveSpeed * 0.35f);
            Vector2 probePosition = currentPosition +
                directDirection.normalized * probeDistance;
            float dangerRadius = interactionRadius + linkAvoidanceRadius;

            return SplitLinkGeometry.DistancePointToSegment(
                       probePosition,
                       linkStart,
                       linkEnd) <= dangerRadius;
        }

        private static Vector2 RotateDirection(Vector2 direction, float degrees)
        {
            return (Quaternion.Euler(0f, 0f, degrees) *
                (direction.sqrMagnitude > 0.0001f
                    ? direction.normalized
                    : Vector2.right)).normalized;
        }

        private void MoveByDirection(
            Vector2 direction,
            float speed,
            float deltaTime)
        {
            if (direction.sqrMagnitude <= 0.0001f || speed <= 0f)
                return;

            Vector2 current = ConstrainToPlayableBounds(transform.position);
            Vector2 constrained = ConstrainDirectionAtBounds(
                current,
                direction.normalized,
                current + direction);
            transform.position = ConstrainToPlayableBounds(
                current + constrained * speed * Mathf.Max(0f, deltaTime));
        }

        private void AbortAttackToHunt()
        {
            _lockedTarget = null;
            _attackImpactApplied = false;
            _dashRemainingDistance = 0f;
            _combatState = ArcHunterCombatState.Hunt;
            _stateRemaining = 0f;
        }

        private void ResetCombatState()
        {
            _combatState = ArcHunterCombatState.Hunt;
            _stateRemaining = 0f;
            _nextAttackAllowedTime = 0f;
            _dashRemainingDistance = 0f;
            _committedDirection = Vector2.zero;
            _lockedTarget = null;
            _attackImpactApplied = false;
            _twinDashSecondPending = false;
            _isSecondTwinDash = false;
        }

        private bool IsInsidePlayableBoundsRect(Vector2 position)
        {
            if (playableBounds == null)
                return true;

            Bounds bounds = playableBounds.bounds;
            float margin = Mathf.Max(0.05f, interactionRadius + containmentPadding);
            return position.x >= bounds.min.x + margin &&
                   position.x <= bounds.max.x - margin &&
                   position.y >= bounds.min.y + margin &&
                   position.y <= bounds.max.y - margin;
        }

        private Vector2 ConstrainToPlayableBounds(Vector2 position)
        {
            if (_allowOffScreenEntry && !_isWorldBoss)
                return position;
            if (_bossArenaSealActive && _bossArenaSealRadius > 0.5f)
            {
                Vector2 rel = position - _bossArenaSealCenter;
                float dist = rel.magnitude;
                if (dist > _bossArenaSealRadius && dist > 0.0001f)
                    position = _bossArenaSealCenter + (rel / dist) * _bossArenaSealRadius;
            }

            // Keep Boss cleanly outside its own solid Cover Pillars so Core Beam cover logic never breaks!
            if (_isWorldBoss && _coverPillarCount > 0)
            {
                const float bossPillarClearance = 0.85f;
                for (int i = 0; i < _coverPillarCount; i++)
                {
                    BossCoverPillar p = _coverPillars[i];
                    Vector2 delta = position - p.Position;
                    float dist = delta.magnitude;
                    float minDist = p.Radius + bossPillarClearance;
                    if (dist < minDist)
                    {
                        Vector2 dir = dist > 0.001f ? delta / dist : Vector2.up;
                        position = p.Position + dir * minDist;
                    }
                }
            }

            if (playableBounds == null)
                return position;

            Bounds bounds = playableBounds.bounds;
            float margin = Mathf.Max(
                0.05f,
                interactionRadius + containmentPadding);
            if (bounds.size.x <= margin * 2f ||
                bounds.size.y <= margin * 2f)
            {
                return bounds.center;
            }

            return new Vector2(
                Mathf.Clamp(
                    position.x,
                    bounds.min.x + margin,
                    bounds.max.x - margin),
                Mathf.Clamp(
                    position.y,
                    bounds.min.y + margin,
                    bounds.max.y - margin));
        }

        private Vector2 ConstrainDirectionAtBounds(
            Vector2 position,
            Vector2 direction,
            Vector2 targetPosition)
        {
            if (playableBounds == null)
                return direction.sqrMagnitude > 0.0001f
                    ? direction.normalized
                    : Vector2.zero;

            Bounds bounds = playableBounds.bounds;
            float margin = Mathf.Max(
                0.05f,
                interactionRadius + containmentPadding);
            const float edgeEpsilon = 0.01f;

            if (position.x <= bounds.min.x + margin + edgeEpsilon &&
                direction.x < 0f)
            {
                direction.x = 0f;
            }
            else if (position.x >= bounds.max.x - margin - edgeEpsilon &&
                     direction.x > 0f)
            {
                direction.x = 0f;
            }

            if (position.y <= bounds.min.y + margin + edgeEpsilon &&
                direction.y < 0f)
            {
                direction.y = 0f;
            }
            else if (position.y >= bounds.max.y - margin - edgeEpsilon &&
                     direction.y > 0f)
            {
                direction.y = 0f;
            }

            if (direction.sqrMagnitude <= 0.0001f)
            {
                Vector2 inward = targetPosition - position;
                if (inward.sqrMagnitude > 0.0001f)
                    return inward.normalized;
            }

            return direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : Vector2.zero;
        }

        private void Defeat()
        {
            if (_defeated)
                return;

            _defeated = true;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            _lockedTarget = null;
            RestoreDeathTimeScaleIfNeeded();
            ClearBossMinions();
            massShearSystem?.SetContactThreatEnabled(false);
            linkSystem?.TryAddCombinedMassReward(combinedMassReward);
        }

        private void UpdateDiagnostics()
        {
            debugHealth = _health;
            debugTakingLinkDamage = _takingLinkDamage;
            debugConductivity01 = _conductivity01;
            debugDefeated = _defeated;
            debugCombatState = _combatState;
            debugTargetLocked = _lockedTarget != null;
            debugTelegraph01 = Telegraph01;
        }

        private void OnValidate()
        {
            moveSpeed = Mathf.Max(0f, moveSpeed);
            strafeRadius = Mathf.Max(0.1f, strafeRadius);
            wetRouteProbeDistance = Mathf.Max(0.1f, wetRouteProbeDistance);
            wetRouteBias = Mathf.Clamp01(wetRouteBias);
            containmentPadding = Mathf.Max(0f, containmentPadding);
            preferredAttackRange = Mathf.Max(0.1f, preferredAttackRange);
            telegraphDurationSeconds = Mathf.Max(
                0.1f,
                telegraphDurationSeconds);
            dashSpeed = Mathf.Max(0.1f, dashSpeed);
            maxDashDistance = Mathf.Max(0.1f, maxDashDistance);
            recoverDurationSeconds = Mathf.Max(
                0.1f,
                recoverDurationSeconds);
            repositionDurationSeconds = Mathf.Max(
                0.1f,
                repositionDurationSeconds);
            attackCooldownSeconds = Mathf.Max(0f, attackCooldownSeconds);
            linkAvoidanceRadius = Mathf.Max(0f, linkAvoidanceRadius);
            maxHealth = Mathf.Max(0.1f, maxHealth);
            interactionRadius = Mathf.Max(0.05f, interactionRadius);
            combinedMassReward = Mathf.Max(0f, combinedMassReward);
        }
    }
}
