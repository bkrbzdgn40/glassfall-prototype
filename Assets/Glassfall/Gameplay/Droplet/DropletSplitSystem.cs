using System;
using Glassfall.Gameplay.Surface;
using Glassfall.Gameplay.Wetness;
using Glassfall.Input;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DropletController))]
    [DefaultExecutionOrder(120)]
    public sealed class DropletSplitSystem : MonoBehaviour
    {
        [Header("Split Tuning")]
        [Range(0f, 0.99f)]
        [SerializeField] private float splitCostRatio = 0.10f;

        [Min(0.01f)]
        [SerializeField] private float minimumChildMass = 4f;

        [Min(0f)]
        [SerializeField] private float splitGap = 0.15f;

        [Min(0f)]
        [SerializeField] private float remergePadding = 0.05f;

        [Min(0f)]
        [SerializeField] private float remergeLockSeconds = 0.20f;

        [SerializeField] private LayerMask blockingLayers = ~0;

        [Header("Split Separation Limit")]
        [Min(0.01f)]
        [SerializeField] private float separationResistanceStartDistance = 8f;

        [Min(0.02f)]
        [SerializeField] private float maximumSeparationDistance = 10f;

        [Header("Runtime Mirrors (observation only)")]
        [SerializeField] private bool debugIsSplit;
        [SerializeField] private float debugPrimaryMass;
        [SerializeField] private float debugMirrorMass;
        [SerializeField] private float debugCombinedMass;
        [SerializeField] private float debugLastSplitCost;
        [SerializeField] private float debugCurrentSeparation;
        [SerializeField] private float debugRemergeThreshold;
        [SerializeField] private float debugRemergeLockRemaining;
        [SerializeField] private float debugSeparationResistance01;
        [SerializeField] private float debugMaximumSeparationDistance;
        [SerializeField] private float debugPrimaryInputPolarity = 1f;
        [SerializeField] private float debugMirrorInputPolarity;

        private DropletController _primaryController;
        private DropletVisual _primaryVisual;
        private Rigidbody2D _primaryBody;
        private CircleCollider2D _primaryCollider;
        private DropletTrailDepositor _primaryDepositor;
        private float _remergeUnlockTime;
        private bool _splitActive;
        private float _runtimeSplitCostRatio;
        private bool _runtimeSplitCostInitialized;
        private float _runtimeSeparationDistanceBonus;

        private GameObject _mirrorObject;
        private DropletController _mirrorController;
        private Rigidbody2D _mirrorBody;
        private CircleCollider2D _mirrorCollider;
        private Glassfall.Gameplay.Run.ContaminationSystem _cachedContamination;
        private Glassfall.Gameplay.Combat.ArcHunter _cachedHunter;
        private float _snapRecallRemaining;
        private float _currentPeakSplitSeparation;
        private float _lastPeakSplitSeparation;
        private Vector2 _lastReMergeTensionDirection = Vector2.right;
        private float _pactSeparationMultiplier = 1f;
        private bool _orbitMirrorModeEnabled;

        public float LastPeakSplitSeparation => _lastPeakSplitSeparation;
        public float CurrentPeakSplitSeparation => _currentPeakSplitSeparation;
        public Vector2 LastReMergeTensionDirection => _lastReMergeTensionDirection;
        public bool IsSnapRecallActive => _snapRecallRemaining > 0.001f;
        public bool OrbitMirrorModeEnabled
        {
            get => _orbitMirrorModeEnabled;
            set
            {
                _orbitMirrorModeEnabled = value;
                if (_mirrorController != null)
                    _mirrorController.ExternalVelocityOverride = value && !IsSnapRecallActive;
            }
        }

        public void SetPactSeparationMultiplier(float multiplier)
        {
            _pactSeparationMultiplier = Mathf.Clamp(multiplier, 0.5f, 1.5f);
        }

        public void SetLastPeakSplitSeparationForTest(float separation)
        {
            _lastPeakSplitSeparation = Mathf.Max(0f, separation);
            _currentPeakSplitSeparation = _lastPeakSplitSeparation;
        }

        public event Action<SplitResult> SplitPerformed;
        public event Action<ReMergeResult> ReMergePerformed;

        public bool IsSplit =>
            _splitActive &&
            _mirrorObject != null &&
            _mirrorObject.activeInHierarchy &&
            _mirrorController != null;

        public DropletController PrimaryController
        {
            get
            {
                if (_primaryController == null)
                    _primaryController = GetComponent<DropletController>();
                return _primaryController;
            }
        }
        public DropletController MirrorController =>
            IsSplit ? _mirrorController : null;
        public Transform PrimaryTransform =>
            PrimaryController != null ? PrimaryController.transform : null;
        public Transform MirrorTransform =>
            IsSplit ? _mirrorController.transform : null;
        public float SplitCostRatio => GetRuntimeSplitCostRatio();
        public float SeparationResistanceStartDistance =>
            GetRuntimeSeparationResistanceStartDistance();
        public float MaximumSeparationDistance =>
            GetRuntimeMaximumSeparationDistance();
        public float CurrentSeparation => IsSplit &&
            _primaryBody != null &&
            _mirrorBody != null
            ? Vector2.Distance(_primaryBody.position, _mirrorBody.position)
            : 0f;
        public float SeparationResistance01 =>
            CalculateSeparationResistance01(
                CurrentSeparation,
                SeparationResistanceStartDistance,
                MaximumSeparationDistance);

        private void Awake()
        {
            _primaryController = GetComponent<DropletController>();
            _primaryVisual = GetComponent<DropletVisual>();
            _primaryBody = GetComponent<Rigidbody2D>();
            _primaryCollider = GetComponent<CircleCollider2D>();
            _primaryDepositor = GetComponent<DropletTrailDepositor>();
            ResetRuntimeRewardTuning();
        }

        private void OnValidate()
        {
            splitCostRatio = Mathf.Clamp(splitCostRatio, 0f, 0.99f);
            minimumChildMass = Mathf.Max(0.01f, minimumChildMass);
            splitGap = Mathf.Max(0f, splitGap);
            remergePadding = Mathf.Max(0f, remergePadding);
            remergeLockSeconds = Mathf.Max(0f, remergeLockSeconds);
            separationResistanceStartDistance = Mathf.Max(
                0.01f,
                separationResistanceStartDistance);
            maximumSeparationDistance = Mathf.Max(
                separationResistanceStartDistance + 0.01f,
                maximumSeparationDistance);
        }

        public void ResetRuntimeRewardTuning()
        {
            _runtimeSplitCostRatio =
                Mathf.Clamp(splitCostRatio, 0f, 0.99f);
            _runtimeSplitCostInitialized = true;
            _runtimeSeparationDistanceBonus = 0f;
        }

        public void ConfigureSeparationLimit(
            float resistanceStartDistance = 8f,
            float maximumDistance = 10f)
        {
            separationResistanceStartDistance = Mathf.Max(
                0.01f,
                resistanceStartDistance);
            maximumSeparationDistance = Mathf.Max(
                separationResistanceStartDistance + 0.01f,
                maximumDistance);
        }

        public void ApplyElasticMembraneSeparationBonus(float distanceBonus)
        {
            _runtimeSeparationDistanceBonus = Mathf.Max(0f, distanceBonus);
        }

        private float _metaSplitCostMultiplier = 1f;

        public void SetMetaSplitCostMultiplier(float multiplier)
        {
            _metaSplitCostMultiplier = Mathf.Clamp(multiplier, 0.25f, 2f);
        }

        public static float CalculateSeparationResistance01(
            float separation,
            float resistanceStartDistance,
            float maximumDistance)
        {
            float start = Mathf.Max(0f, resistanceStartDistance);
            float maximum = Mathf.Max(start + 0.01f, maximumDistance);
            return Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(start, maximum, Mathf.Max(0f, separation)));
        }

        public static float CalculateAllowedOutwardSpeed(
            float separation,
            float outwardSpeed,
            float resistanceStartDistance,
            float maximumDistance,
            float deltaTime)
        {
            if (outwardSpeed <= 0f)
                return outwardSpeed;

            float start = Mathf.Max(0f, resistanceStartDistance);
            float maximum = Mathf.Max(start + 0.01f, maximumDistance);
            float dt = Mathf.Max(0.0001f, deltaTime);
            float resistance01 = CalculateSeparationResistance01(
                separation,
                start,
                maximum);
            float allowed = outwardSpeed * (1f - resistance01);
            if (separation >= maximum)
                return 0f;

            float distanceLimited =
                Mathf.Max(0f, maximum - Mathf.Max(0f, separation)) / dt;
            return Mathf.Min(allowed, distanceLimited);
        }

        public static Vector2 CalculateConstrainedRelativeVelocity(
            Vector2 separationVector,
            Vector2 relativeVelocity,
            float resistanceStartDistance,
            float maximumDistance,
            float deltaTime)
        {
            float separation = separationVector.magnitude;
            Vector2 axis = separation > 0.0001f
                ? separationVector / separation
                : relativeVelocity.sqrMagnitude > 0.0001f
                    ? relativeVelocity.normalized
                    : Vector2.right;
            float radialVelocity = Vector2.Dot(relativeVelocity, axis);
            float desiredRadialVelocity = radialVelocity;
            float maximum = Mathf.Max(
                Mathf.Max(0f, resistanceStartDistance) + 0.01f,
                maximumDistance);

            if (separation > maximum)
            {
                float overflow = separation - maximum;
                float inwardCorrection = Mathf.Min(
                    4f,
                    overflow / Mathf.Max(0.0001f, deltaTime));
                desiredRadialVelocity = Mathf.Min(
                    radialVelocity,
                    -inwardCorrection);
            }
            else if (radialVelocity > 0f)
            {
                desiredRadialVelocity = CalculateAllowedOutwardSpeed(
                    separation,
                    radialVelocity,
                    resistanceStartDistance,
                    maximum,
                    deltaTime);
            }

            float correction = radialVelocity - desiredRadialVelocity;
            return correction > 0.0001f
                ? relativeVelocity - axis * correction
                : relativeVelocity;
        }

        public void ApplyEfficientDivisionTuning(
            float costRatio = 0.07f)
        {
            EnsureRuntimeSplitCostInitialized();
            _runtimeSplitCostRatio = Mathf.Min(
                _runtimeSplitCostRatio,
                Mathf.Clamp(costRatio, 0f, 0.99f));
        }

        private void FixedUpdate()
        {
            if (_splitActive && !IsSplit)
            {
                RecoverFromMissingMirror();
                return;
            }

            if (!IsSplit)
            {
                _snapRecallRemaining = 0f;
                return;
            }

            if (_snapRecallRemaining > 0f && _primaryBody != null && _mirrorBody != null)
            {
                _snapRecallRemaining = Mathf.Max(0f, _snapRecallRemaining - Time.fixedDeltaTime);
                if (_mirrorController != null)
                    _mirrorController.ExternalVelocityOverride = true;
                Vector2 toMirror = _mirrorBody.position - _primaryBody.position;
                if (toMirror.sqrMagnitude > 0.0001f)
                {
                    Vector2 dir = toMirror.normalized;
                    const float recallSpeed = 7.4f;
                    _primaryBody.linearVelocity = Vector2.Lerp(_primaryBody.linearVelocity, dir * recallSpeed, Time.fixedDeltaTime * 18f);
                    _mirrorBody.linearVelocity = Vector2.Lerp(_mirrorBody.linearVelocity, -dir * recallSpeed, Time.fixedDeltaTime * 18f);
                }
            }
            else if (_mirrorController != null)
            {
                _mirrorController.ExternalVelocityOverride = _orbitMirrorModeEnabled;
            }

            if (!_orbitMirrorModeEnabled || _snapRecallRemaining > 0f)
                ConstrainSeparation(Time.fixedDeltaTime);

            float currentSep = Vector2.Distance(_primaryBody.position, _mirrorBody.position);
            if (currentSep > _currentPeakSplitSeparation)
                _currentPeakSplitSeparation = currentSep;

            if (Time.fixedTime < _remergeUnlockTime)
                return;

            float threshold = _primaryController.CurrentRadius +
                _mirrorController.CurrentRadius +
                remergePadding;

            if (currentSep <= threshold)
                ReMergeInternal();
        }

        private void Update()
        {
            UpdateDiagnostics();
        }

        public bool ProcessCommand(PlayerCommand command)
        {
            if (command.ResetPressed)
            {
                if (IsSplit)
                    ReMergeInternal();
                else if (_splitActive)
                    RecoverFromMissingMirror();

                _primaryController.ResetToSpawn();
                _primaryVisual?.ReinitializeFromCurrentState();
                _primaryDepositor?.ResetDepositAnchor(
                    _primaryBody.position);
                return true;
            }

            if (command.SplitPressed)
            {
                if (!IsSplit)
                    TrySplit(command.MoveDirection);
                else if (Time.fixedTime >= _remergeUnlockTime)
                    TriggerManualSnapRecall();
            }

            return false;
        }

        /// <summary>
        /// Active Manual Snap-Recall: pressing Space / Left-Click while split rapidly
        /// pulls Primary and Mirror together into a crisp high-speed Snap-Merge Burst!
        /// </summary>
        public bool TriggerManualSnapRecall()
        {
            if (!IsSplit || _primaryBody == null || _mirrorBody == null)
                return false;

            _snapRecallRemaining = 0.42f;
            if (_mirrorController != null)
                _mirrorController.ExternalVelocityOverride = true;
            Vector2 toMirror = _mirrorBody.position - _primaryBody.position;
            Vector2 dir = toMirror.sqrMagnitude > 0.0001f ? toMirror.normalized : Vector2.right;
            _primaryBody.linearVelocity = dir * 7.6f;
            _mirrorBody.linearVelocity = -dir * 7.6f;
            _primaryBody.WakeUp();
            _mirrorBody.WakeUp();
            return true;
        }

        public static bool TryCalculateChildMass(
            float originalMass,
            float costRatio,
            float minimumMass,
            out float splitCost,
            out float childMass)
        {
            splitCost = 0f;
            childMass = 0f;

            if (originalMass <= 0f ||
                costRatio < 0f ||
                costRatio >= 1f ||
                minimumMass <= 0f)
            {
                return false;
            }

            splitCost = originalMass * costRatio;
            float remainingMass = originalMass - splitCost;
            childMass = remainingMass * 0.5f;
            return childMass >= minimumMass;
        }

        private bool TrySplit(Vector2 requestedAxis)
        {
            if (IsSplit || _splitActive)
                return false;

            if (!HasRequiredComponents())
                return false;

            float originalMass = _primaryController.CurrentMass;
            float effectiveCostRatio = GetRuntimeSplitCostRatio();

            // Prevent repeated splits from disarming the player below minimumChildMass * 2 (especially in Boss duels).
            float costFreeFloor = minimumChildMass * 2.25f;
            if (originalMass <= costFreeFloor)
                effectiveCostRatio = 0f;

            float effectiveMinimumChild = minimumChildMass;
            if (!TryCalculateChildMass(
                    originalMass,
                    effectiveCostRatio,
                    effectiveMinimumChild,
                    out float splitCost,
                    out float childMass))
            {
                // Fallback 1: waive split cost if raw mass is enough for two minimum children.
                if (effectiveCostRatio > 0f &&
                    TryCalculateChildMass(originalMass, 0f, effectiveMinimumChild, out splitCost, out childMass))
                {
                    effectiveCostRatio = 0f;
                }
                else
                {
                    // Fallback 2: inside an active World Boss fight, never leave the player completely disarmed.
                    bool inBossFight = BossEncounterDirector.Instance != null &&
                                       BossEncounterDirector.Instance.IsBossFightOrIntroActive;
                    if (inBossFight && originalMass >= 4f)
                    {
                        splitCost = 0f;
                        childMass = originalMass * 0.5f;
                    }
                    else
                    {
                        return false;
                    }
                }
            }

            Vector2 axis = GetSplitAxis(requestedAxis);
            float childRadius =
                _primaryController.GetRadiusForMass(childMass);

            if (!TryFindSafeSpawnPositions(
                    axis,
                    childRadius,
                    out Vector2 primaryPosition,
                    out Vector2 mirrorPosition))
            {
                return false;
            }

            Vector2 parentVelocity = _primaryController.CurrentVelocity;
            Vector2 mirrorVelocity = -parentVelocity;
            Quaternion inheritedRotation = _primaryController.transform.rotation;
            _primaryVisual.ResetToCanonicalState();
            GameObject mirrorObject = Instantiate(
                gameObject,
                mirrorPosition,
                inheritedRotation,
                transform.parent);
            mirrorObject.name = "Droplet_Mirror";

            if (!TryGetMirrorComponents(
                    mirrorObject,
                    out DropletController mirrorController,
                    out DropletVisual mirrorVisual,
                    out Rigidbody2D mirrorBody,
                    out CircleCollider2D mirrorCollider,
                    out UnityInputAdapter mirrorInput,
                    out DropletSurfaceSensor mirrorSurface,
                    out DropletTrailDepositor mirrorDepositor))
            {
                _primaryVisual.ReinitializeFromCurrentState();
                mirrorObject.SetActive(false);
                Destroy(mirrorObject);
                return false;
            }

            DropletSplitSystem mirrorSplit =
                mirrorObject.GetComponent<DropletSplitSystem>();
            if (mirrorSplit == null)
            {
                _primaryVisual.ReinitializeFromCurrentState();
                mirrorObject.SetActive(false);
                Destroy(mirrorObject);
                return false;
            }

            mirrorSplit.enabled = false;
            mirrorInput.ClearQueuedCommands();
            mirrorSurface.ResetState();
            DropletWetnessSensor mirrorWetness =
                mirrorObject.GetComponent<DropletWetnessSensor>();
            mirrorWetness?.Refresh(mirrorPosition);
            mirrorController.ConfigureSplitRole(-1f, false, false, true);
            mirrorController.SetMetaMoveSpeedMultiplier(_primaryController.MetaMoveSpeedMultiplier);
            mirrorController.SetLiquidWarmEvaporationMultiplier(_primaryController.LiquidWarmEvaporationMultiplier);
            if (_primaryDepositor != null && mirrorDepositor != null)
            {
                mirrorDepositor.SetLiquidTrailModifiers(
                    _primaryDepositor.LiquidDepositMultiplier,
                    _primaryDepositor.LiquidWidthMultiplier);
            }

            _primaryController.ConfigureSplitRole(1f, true, false, true);
            _primaryController.SetMass(childMass);
            mirrorController.SetMass(childMass);

            _primaryBody.position = primaryPosition;
            mirrorBody.position = mirrorPosition;
            _primaryBody.linearVelocity = parentVelocity;
            mirrorBody.linearVelocity = mirrorVelocity;
            _primaryVisual.ReinitializeFromCurrentState();
            mirrorVisual.ReinitializeFromCurrentState();
            _primaryBody.WakeUp();
            mirrorBody.WakeUp();

            Physics2D.IgnoreCollision(
                _primaryCollider,
                mirrorCollider,
                true);

            _primaryDepositor?.ResetDepositAnchor(primaryPosition);
            mirrorDepositor.ResetDepositAnchor(mirrorPosition);

            _mirrorObject = mirrorObject;
            _mirrorController = mirrorController;
            _mirrorBody = mirrorBody;
            _mirrorCollider = mirrorCollider;
            _mirrorController.ExternalVelocityOverride = _orbitMirrorModeEnabled;
            _remergeUnlockTime = Time.fixedTime + remergeLockSeconds;
            _currentPeakSplitSeparation = Vector2.Distance(primaryPosition, mirrorPosition);
            _splitActive = true;
            debugLastSplitCost = splitCost;

            GetContaminationSystem()?.GrantDodgeSafeFrames(
                Glassfall.Gameplay.Combat.BossFairFightRules.SplitDodgeSafeFramesSeconds);

            SplitPerformed?.Invoke(
                new SplitResult(
                    _primaryController.CurrentMass,
                    childMass,
                    splitCost,
                    (primaryPosition + mirrorPosition) * 0.5f));
            return true;
        }

        private float GetRuntimeSplitCostRatio()
        {
            EnsureRuntimeSplitCostInitialized();
            return Mathf.Clamp(_runtimeSplitCostRatio * _metaSplitCostMultiplier, 0f, 0.99f);
        }

        private void EnsureRuntimeSplitCostInitialized()
        {
            if (!_runtimeSplitCostInitialized)
                ResetRuntimeRewardTuning();
        }

        private bool HasRequiredComponents()
        {
            return _primaryController != null &&
                _primaryVisual != null &&
                _primaryBody != null &&
                _primaryCollider != null &&
                _primaryDepositor != null &&
                GetComponent<UnityInputAdapter>() != null &&
                GetComponent<DropletMergeSystem>() != null &&
                GetComponent<DropletWetnessSensor>() != null &&
                GetComponent<DropletSurfaceSensor>() != null &&
                _primaryDepositor.Field != null &&
                GetComponent<DropletWetnessSensor>().Field != null;
        }

        private bool TryGetMirrorComponents(
            GameObject mirrorObject,
            out DropletController controller,
            out DropletVisual visual,
            out Rigidbody2D body,
            out CircleCollider2D collider,
            out UnityInputAdapter input,
            out DropletSurfaceSensor surface,
            out DropletTrailDepositor depositor)
        {
            controller = mirrorObject.GetComponent<DropletController>();
            visual = mirrorObject.GetComponent<DropletVisual>();
            body = mirrorObject.GetComponent<Rigidbody2D>();
            collider = mirrorObject.GetComponent<CircleCollider2D>();
            input = mirrorObject.GetComponent<UnityInputAdapter>();
            surface = mirrorObject.GetComponent<DropletSurfaceSensor>();
            depositor = mirrorObject.GetComponent<DropletTrailDepositor>();

            return controller != null &&
                visual != null &&
                body != null &&
                collider != null &&
                input != null &&
                surface != null &&
                depositor != null &&
                mirrorObject.GetComponent<DropletMergeSystem>() != null &&
                mirrorObject.GetComponent<DropletWetnessSensor>() != null;
        }

        private Vector2 GetSplitAxis(Vector2 requestedAxis)
        {
            if (requestedAxis.sqrMagnitude > 0.0001f)
                return requestedAxis.normalized;

            Vector2 velocity = _primaryController.CurrentVelocity;
            if (velocity.sqrMagnitude > 0.0001f)
                return velocity.normalized;

            return Vector2.right;
        }

        private bool TryFindSafeSpawnPositions(
            Vector2 axis,
            float childRadius,
            out Vector2 primaryPosition,
            out Vector2 mirrorPosition)
        {
            float separation = childRadius * 2f + splitGap;
            float halfSeparation = separation * 0.5f;
            Vector2 center = _primaryBody.position;

            if (TryGetSafePair(
                    center,
                    axis,
                    halfSeparation,
                    childRadius,
                    out primaryPosition,
                    out mirrorPosition))
            {
                return true;
            }

            Vector2 perpendicular = new Vector2(-axis.y, axis.x);
            return TryGetSafePair(
                center,
                perpendicular,
                halfSeparation,
                childRadius,
                out primaryPosition,
                out mirrorPosition);
        }

        private bool TryGetSafePair(
            Vector2 center,
            Vector2 axis,
            float halfSeparation,
            float radius,
            out Vector2 primaryPosition,
            out Vector2 mirrorPosition)
        {
            primaryPosition = center + axis * halfSeparation;
            mirrorPosition = center - axis * halfSeparation;
            return IsPositionClear(primaryPosition, radius) &&
                IsPositionClear(mirrorPosition, radius);
        }

        private bool IsPositionClear(Vector2 position, float radius)
        {
            Collider2D[] overlaps = Physics2D.OverlapCircleAll(
                position,
                radius,
                blockingLayers);

            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider2D overlap = overlaps[i];
                if (overlap == null || overlap.isTrigger)
                    continue;

                if (overlap.transform == transform ||
                    overlap.transform.IsChildOf(transform) ||
                    overlap.attachedRigidbody == _primaryBody)
                {
                    continue;
                }

                return false;
            }

            // Also keep split spawn positions inside any active Boss Arena Seal and outside Boss Cover Pillars!
            BossEncounterDirector bossDir = BossEncounterDirector.Instance;
            if (bossDir != null && bossDir.IsSealActive)
            {
                float maxDist = Mathf.Max(1.2f, bossDir.ArenaRadius - Mathf.Max(0.35f, radius + 0.15f));
                if (Vector2.Distance(position, bossDir.ArenaCenter) > maxDist)
                    return false;
            }

            if (_cachedHunter == null)
                _cachedHunter = FindAnyObjectByType<Glassfall.Gameplay.Combat.ArcHunter>();
            if (_cachedHunter != null && _cachedHunter.IsWorldBoss && _cachedHunter.CoverPillarCount > 0)
            {
                for (int i = 0; i < _cachedHunter.CoverPillarCount; i++)
                {
                    Glassfall.Gameplay.Combat.BossCoverPillar p = _cachedHunter.GetCoverPillar(i);
                    if (Vector2.Distance(position, p.Position) < p.Radius + radius + 0.05f)
                        return false;
                }
            }

            return true;
        }

        private Glassfall.Gameplay.Run.ContaminationSystem GetContaminationSystem()
        {
            if (_cachedContamination == null)
                _cachedContamination = FindAnyObjectByType<Glassfall.Gameplay.Run.ContaminationSystem>();
            return _cachedContamination;
        }

        public bool TryForceMerge()
        {
            if (!IsSplit)
                return false;

            ReMergeInternal();
            return true;
        }

        private void ReMergeInternal()
        {
            if (!IsSplit)
            {
                if (_mirrorController != null)
                    RecoverFromMissingMirror();
                return;
            }

            float primaryMass = _primaryController.CurrentMass;
            float mirrorMass = _mirrorController.CurrentMass;
            float combinedMass = primaryMass + mirrorMass;
            if (combinedMass <= 0f)
                return;

            Vector2 combinedPosition = (
                primaryMass * _primaryBody.position +
                mirrorMass * _mirrorBody.position) /
                combinedMass;
            Vector2 combinedVelocity = (
                primaryMass * _primaryBody.linearVelocity +
                mirrorMass * _mirrorBody.linearVelocity) /
                combinedMass;
            Vector2 deltaPos = _mirrorBody.position - _primaryBody.position;
            Vector2 closingAxis = deltaPos.sqrMagnitude > 0.0001f
                ? deltaPos.normalized
                : Vector2.right;
            _lastReMergeTensionDirection = -closingAxis;
            float closingSpeed = Mathf.Max(
                0f,
                Vector2.Dot(
                    _primaryBody.linearVelocity - _mirrorBody.linearVelocity,
                    closingAxis));

            Physics2D.IgnoreCollision(
                _primaryCollider,
                _mirrorCollider,
                false);

            _mirrorObject.SetActive(false);
            Destroy(_mirrorObject);
            _splitActive = false;
            _mirrorObject = null;
            _mirrorController = null;
            _mirrorBody = null;
            _mirrorCollider = null;

            _primaryController.SetMass(combinedMass);
            _primaryBody.position = combinedPosition;
            _primaryBody.linearVelocity = combinedVelocity;
            _primaryVisual?.ReinitializeFromCurrentState();
            _primaryBody.WakeUp();
            _primaryController.ConfigureSplitRole(1f, true, true, false);
            _primaryDepositor?.ResetDepositAnchor(combinedPosition);

            _snapRecallRemaining = 0f;
            _lastPeakSplitSeparation = _currentPeakSplitSeparation;
            _currentPeakSplitSeparation = 0f;
            if (closingSpeed >= 1.25f)
            {
                GetContaminationSystem()?.GrantDodgeSafeFrames(
                    Glassfall.Gameplay.Combat.BossFairFightRules.SnapMergeDodgeSafeFramesSeconds);
            }

            ReMergePerformed?.Invoke(
                new ReMergeResult(
                    primaryMass,
                    mirrorMass,
                    combinedMass,
                    combinedPosition,
                    closingSpeed));
        }

        private void RecoverFromMissingMirror()
        {
            _splitActive = false;
            _mirrorObject = null;
            _mirrorController = null;
            _mirrorBody = null;
            _mirrorCollider = null;
            _primaryController.ConfigureSplitRole(1f, true, true, false);
            _primaryVisual?.ReinitializeFromCurrentState();
            _primaryDepositor?.ResetDepositAnchor(_primaryBody.position);
        }

        private void UpdateDiagnostics()
        {
            debugIsSplit = IsSplit;
            debugPrimaryMass = _primaryController != null
                ? _primaryController.CurrentMass
                : 0f;
            debugMirrorMass = IsSplit
                ? _mirrorController.CurrentMass
                : 0f;
            debugCombinedMass = debugPrimaryMass + debugMirrorMass;
            debugCurrentSeparation = IsSplit
                ? Vector2.Distance(
                    _primaryBody.position,
                    _mirrorBody.position)
                : 0f;
            debugRemergeThreshold = IsSplit
                ? _primaryController.CurrentRadius +
                  _mirrorController.CurrentRadius +
                  remergePadding
                : 0f;
            debugRemergeLockRemaining = IsSplit
                ? Mathf.Max(0f, _remergeUnlockTime - Time.fixedTime)
                : 0f;
            debugSeparationResistance01 = SeparationResistance01;
            debugMaximumSeparationDistance = MaximumSeparationDistance;
            debugPrimaryInputPolarity = _primaryController != null
                ? _primaryController.MovementInputPolarity
                : 1f;
            debugMirrorInputPolarity = IsSplit
                ? _mirrorController.MovementInputPolarity
                : 0f;
        }

        private float GetRuntimeSeparationResistanceStartDistance()
        {
            return Mathf.Max(
                0.01f,
                (separationResistanceStartDistance +
                _runtimeSeparationDistanceBonus) * _pactSeparationMultiplier);
        }

        private float GetRuntimeMaximumSeparationDistance()
        {
            return Mathf.Max(
                GetRuntimeSeparationResistanceStartDistance() + 0.01f,
                (maximumSeparationDistance +
                _runtimeSeparationDistanceBonus) * _pactSeparationMultiplier);
        }

        private void ConstrainSeparation(float deltaTime)
        {
            if (_primaryBody == null || _mirrorBody == null)
                return;

            Vector2 primaryPosition = _primaryBody.position;
            Vector2 mirrorPosition = _mirrorBody.position;
            Vector2 delta = mirrorPosition - primaryPosition;
            Vector2 relativeVelocity =
                _mirrorBody.linearVelocity - _primaryBody.linearVelocity;
            Vector2 constrainedRelativeVelocity =
                CalculateConstrainedRelativeVelocity(
                    delta,
                    relativeVelocity,
                    GetRuntimeSeparationResistanceStartDistance(),
                    GetRuntimeMaximumSeparationDistance(),
                    deltaTime);
            Vector2 correction =
                relativeVelocity - constrainedRelativeVelocity;
            if (correction.sqrMagnitude <= 0.00000001f)
                return;

            float primaryMass = Mathf.Max(0.01f, _primaryBody.mass);
            float mirrorMass = Mathf.Max(0.01f, _mirrorBody.mass);
            float totalMass = primaryMass + mirrorMass;
            _primaryBody.linearVelocity = _primaryBody.linearVelocity +
                correction * (mirrorMass / totalMass);
            _mirrorBody.linearVelocity = _mirrorBody.linearVelocity -
                correction * (primaryMass / totalMass);
        }
    }

    public readonly struct SplitResult
    {
        public SplitResult(
            float primaryMass,
            float mirrorMass,
            float splitCost)
            : this(primaryMass, mirrorMass, splitCost, Vector2.zero)
        {
        }

        public SplitResult(
            float primaryMass,
            float mirrorMass,
            float splitCost,
            Vector2 splitPosition)
        {
            PrimaryMass = primaryMass;
            MirrorMass = mirrorMass;
            SplitCost = splitCost;
            SplitPosition = splitPosition;
        }

        public float PrimaryMass { get; }
        public float MirrorMass { get; }
        public float SplitCost { get; }
        public Vector2 SplitPosition { get; }
    }

    public readonly struct ReMergeResult
    {
        public ReMergeResult(
            float primaryMass,
            float mirrorMass,
            float combinedMass)
            : this(primaryMass, mirrorMass, combinedMass, Vector2.zero, 0f)
        {
        }

        public ReMergeResult(
            float primaryMass,
            float mirrorMass,
            float combinedMass,
            Vector2 mergePosition,
            float closingSpeed)
        {
            PrimaryMass = primaryMass;
            MirrorMass = mirrorMass;
            CombinedMass = combinedMass;
            MergePosition = mergePosition;
            ClosingSpeed = Mathf.Max(0f, closingSpeed);
        }

        public float PrimaryMass { get; }
        public float MirrorMass { get; }
        public float CombinedMass { get; }
        public Vector2 MergePosition { get; }
        public float ClosingSpeed { get; }
    }
}
