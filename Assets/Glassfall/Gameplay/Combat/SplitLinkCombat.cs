using System.Collections.Generic;
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Wetness;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)]
    public sealed class SplitLinkCombat : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SplitLinkSystem linkSystem;
        [SerializeField] private ArcHunter target;
        [SerializeField] private WetnessField wetnessField;

        [Header("Link Damage")]
        [Min(0f)]
        [SerializeField] private float endpointInset = 0.45f;

        [Min(0f)]
        [SerializeField] private float hitPadding = 0.08f;

        [Min(0f)]
        [SerializeField] private float damagePerSecond = 7f;

        [Header("Wetness Conductivity")]
        [Range(0f, 1f)]
        [SerializeField] private float conductivityActivationThreshold = 0.15f;

        [Range(0f, 1f)]
        [SerializeField] private float fullEffectWetness = 0.50f;

        [Min(1f)]
        [SerializeField] private float fullConductivityDamageMultiplier = 2f;

        [Header("Surface Tension")]
        [Min(0f)]
        [SerializeField] private float closeMaxDistance = 1.5f;

        [Min(0.01f)]
        [SerializeField] private float stableMaxDistance = 5.5f;

        [Min(0.02f)]
        [SerializeField] private float fullPenaltyDistance = 9f;

        [Range(0f, 1f)]
        [SerializeField] private float minimumOverstretchedDamageMultiplier = 0.45f;

        [Header("Runtime Mirrors")]
        [SerializeField] private float debugTargetWetness;
        [SerializeField] private float debugConductivity01;
        [SerializeField] private float debugWetnessDamageMultiplier = 1f;
        [SerializeField] private float debugCapacitorCharge01;
        [SerializeField] private float debugCapacitorDamageMultiplier = 1f;
        [SerializeField] private float debugLinkSeparation;
        [SerializeField] private float debugSurfaceTensionOverstretch01;
        [SerializeField] private float debugSurfaceTensionDamageMultiplier = 1f;
        [SerializeField] private SurfaceTensionBand debugSurfaceTensionBand =
            SurfaceTensionBand.Close;
        [SerializeField] private float debugFinalDamageMultiplier = 1f;
        [SerializeField] private float debugAppliedOutputPerSecond;
        [SerializeField] private bool debugLinkHit;

        public static bool IsHeavyBurstActive { get; private set; }
        public static bool IsAmbientBurstActive { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCombatState()
        {
            IsHeavyBurstActive = false;
            IsAmbientBurstActive = false;
        }

        private float _runtimeHitPadding;
        private float _runtimeDamagePerSecond;
        private float _runtimeConductivityActivationThreshold;
        private float _runtimeFullEffectWetness;
        private float _runtimeFullConductivityDamageMultiplier;
        private bool _runtimeTuningInitialized;

        private bool _encounterActive = true;
        private bool _stableLinkRewardEnabled;
        private float _stableLinkEndpointInset = 0.32f;
        private bool _conductiveResidueRewardEnabled;
        private float _conductiveResidueActivationThreshold = 0.10f;
        private bool _elasticMembraneRewardEnabled;
        private float _elasticMembraneStableDistanceMultiplier = 1.20f;
        private bool _arcSpillRewardEnabled;
        private float _arcSpillRadius = 3.6f;
        private float _arcSpillDamageRatio = 0.45f;
        private bool _capacitorEnabled;
        private float _capacitorChargeDelay = 1.5f;
        private float _capacitorChargeDuration = 2.5f;
        private float _capacitorMaxMultiplier = 1.6f;
        private float _splitDuration;
        private int _activeHitCount;
        private float _linkDisruptionRemaining;

        public bool IsLinkDisrupted => _linkDisruptionRemaining > 0.001f;

        public void TriggerLinkDisruption(float durationSeconds)
        {
            if (durationSeconds <= 0f)
                return;

            _linkDisruptionRemaining = Mathf.Max(_linkDisruptionRemaining, durationSeconds);
        }

        private readonly List<ISplitLinkTarget> _extraTargets =
            new List<ISplitLinkTarget>(8);
        private readonly List<ISplitLinkTarget> _activeTargetsBuffer =
            new List<ISplitLinkTarget>(10);
        private readonly List<ISplitLinkTarget> _hitConductiveBuffer =
            new List<ISplitLinkTarget>(8);

        public WetnessField WetnessField => wetnessField;
        public float TargetWetness => debugTargetWetness;
        public float Conductivity01 => debugConductivity01;
        public float CurrentDamageMultiplier => debugFinalDamageMultiplier;
        public float CurrentAppliedOutputPerSecond =>
            debugAppliedOutputPerSecond;
        public bool IsApplyingLinkDamage =>
            debugLinkHit && debugAppliedOutputPerSecond > 0.001f;
        public float EndpointInset => GetRuntimeEndpointInset();
        public float HitPadding => GetRuntimeHitPadding();
        public float DamagePerSecond => GetRuntimeDamagePerSecond();
        public float ConductivityActivationThreshold =>
            GetRuntimeConductivityActivationThreshold();
        public float FullEffectWetness => GetRuntimeFullEffectWetness();
        public float FullConductivityDamageMultiplier =>
            GetRuntimeFullConductivityDamageMultiplier();
        public float CapacitorCharge01 => debugCapacitorCharge01;
        public float CapacitorDamageMultiplier => debugCapacitorDamageMultiplier;
        public float LinkSeparation => debugLinkSeparation;
        public float SurfaceTensionOverstretch01 =>
            debugSurfaceTensionOverstretch01;
        public float SurfaceTensionDamageMultiplier =>
            debugSurfaceTensionDamageMultiplier;
        public SurfaceTensionBand CurrentSurfaceTensionBand =>
            debugSurfaceTensionBand;
        public float StableMaxDistance => GetRuntimeStableMaxDistance();
        public float FullPenaltyDistance => GetRuntimeFullPenaltyDistance();
        public bool CapacitorEnabled => _capacitorEnabled;
        public bool IsEncounterActive => _encounterActive;
        public int ActiveHitCount => _activeHitCount;
        public int ExtraTargetCount => _extraTargets.Count;
        public bool ArcSpillRewardEnabled => _arcSpillRewardEnabled;

        public void RegisterTarget(ISplitLinkTarget extraTarget)
        {
            if (extraTarget == null || ReferenceEquals(extraTarget, target))
                return;

            if (!_extraTargets.Contains(extraTarget))
                _extraTargets.Add(extraTarget);
        }

        public void UnregisterTarget(ISplitLinkTarget extraTarget)
        {
            if (extraTarget == null)
                return;

            extraTarget.SetTakingLinkDamage(false);
            extraTarget.SetConductivity(0f);
            _extraTargets.Remove(extraTarget);
        }

        public void ClearExtraTargets()
        {
            for (int i = 0; i < _extraTargets.Count; i++)
            {
                ISplitLinkTarget extra = _extraTargets[i];
                if (extra != null)
                {
                    extra.SetTakingLinkDamage(false);
                    extra.SetConductivity(0f);
                }
            }

            _extraTargets.Clear();
        }

        public int ApplyBurstInRadius(
            Vector2 center,
            float radius,
            float baseDamage,
            float pushDistance = 0.65f)
        {
            return ApplyBurstInRadiusInternal(center, radius, baseDamage, pushDistance, isHeavyBurst: true);
        }

        public int ApplyAmbientBurstInRadius(
            Vector2 center,
            float radius,
            float baseDamage,
            float pushDistance = 0.65f)
        {
            return ApplyBurstInRadiusInternal(center, radius, baseDamage, pushDistance, isHeavyBurst: false);
        }

        private int ApplyBurstInRadiusInternal(
            Vector2 center,
            float radius,
            float baseDamage,
            float pushDistance,
            bool isHeavyBurst)
        {
            if (!_encounterActive || radius <= 0f || baseDamage <= 0f)
                return 0;

            float scaledBaseDamage = baseDamage * _eventDamageMultiplier;
            CollectActiveTargets();
            int hitCount = 0;
            bool prevHeavy = IsHeavyBurstActive;
            bool prevAmbient = IsAmbientBurstActive;
            IsHeavyBurstActive = isHeavyBurst;
            IsAmbientBurstActive = !isHeavyBurst;
            try
            {
                for (int i = 0; i < _activeTargetsBuffer.Count; i++)
                {
                    ISplitLinkTarget candidate = _activeTargetsBuffer[i];
                    Vector2 toTarget = candidate.Position - center;
                    float dist = toTarget.magnitude;
                    if (dist > radius + candidate.InteractionRadius)
                        continue;

                    float falloff = Mathf.Lerp(
                        1f,
                        0.55f,
                        Mathf.Clamp01(dist / Mathf.Max(radius, 0.01f)));
                    float wetness = wetnessField != null
                        ? wetnessField.SampleWorld(candidate.Position)
                        : 0f;
                    float conductivity01 = WetLinkConductivity.CalculateConductivity01(
                        wetness,
                        GetRuntimeConductivityActivationThreshold(),
                        GetRuntimeFullEffectWetness());
                    float wetnessMult = WetLinkConductivity.CalculateDamageMultiplier(
                        conductivity01,
                        GetRuntimeFullConductivityDamageMultiplier());

                    Vector2 pushDir = dist > 0.001f ? toTarget / dist : Vector2.right;
                    Vector2 displacement = pushDir * pushDistance * falloff;
                    if (candidate is ArcHunter worldBoss && worldBoss.IsWorldBoss)
                    {
                        BossHitZone zone = BossFairFightRules.EvaluateBurstHitZone(
                            center,
                            radius,
                            worldBoss.BossCoreWorldPosition,
                            worldBoss.IsBossInPunishWindow,
                            worldBoss.IsBossStaggered);
                        float bossWetMult = BossFairFightRules.ScaleWetnessMultiplierForBoss(wetnessMult);
                        float broadArcBonus = GetRuntimeHitPadding() > hitPadding + 0.01f ? 1.15f : 1f;
                        if (displacement.sqrMagnitude > 0.0001f)
                            worldBoss.ApplyBodyDisplacement(displacement * 0.35f);
                        worldBoss.ApplyBossPrecisionDamage(
                            scaledBaseDamage * falloff * bossWetMult * broadArcBonus,
                            zone,
                            zone == BossHitZone.Armor ? worldBoss.Position : worldBoss.BossCoreWorldPosition,
                            isBurst: true);
                    }
                    else
                    {
                        candidate.ApplyBurstDamage(scaledBaseDamage * falloff * wetnessMult, displacement);
                    }
                    hitCount++;
                }
            }
            finally
            {
                IsHeavyBurstActive = prevHeavy;
                IsAmbientBurstActive = prevAmbient;
            }

            return hitCount;
        }

        public int ApplyLineBeamBurst(
            Vector2 start,
            Vector2 end,
            float halfWidth,
            float baseDamage,
            float pushDistance = 0.85f)
        {
            return ApplyLineBeamBurstInternal(start, end, halfWidth, baseDamage, pushDistance, isHeavyBurst: true);
        }

        public int ApplyAmbientLineBeamBurst(
            Vector2 start,
            Vector2 end,
            float halfWidth,
            float baseDamage,
            float pushDistance = 0.85f)
        {
            return ApplyLineBeamBurstInternal(start, end, halfWidth, baseDamage, pushDistance, isHeavyBurst: false);
        }

        private int ApplyLineBeamBurstInternal(
            Vector2 start,
            Vector2 end,
            float halfWidth,
            float baseDamage,
            float pushDistance,
            bool isHeavyBurst)
        {
            if (!_encounterActive || halfWidth <= 0f || baseDamage <= 0f)
                return 0;

            Vector2 seg = end - start;
            float segLenSq = seg.sqrMagnitude;
            if (segLenSq <= 0.0001f)
                return 0;

            float scaledBaseDamage = baseDamage * _eventDamageMultiplier;
            CollectActiveTargets();
            int hitCount = 0;
            bool prevHeavy = IsHeavyBurstActive;
            bool prevAmbient = IsAmbientBurstActive;
            IsHeavyBurstActive = isHeavyBurst;
            IsAmbientBurstActive = !isHeavyBurst;
            try
            {
                for (int i = 0; i < _activeTargetsBuffer.Count; i++)
                {
                    ISplitLinkTarget candidate = _activeTargetsBuffer[i];
                    float t = Mathf.Clamp01(Vector2.Dot(candidate.Position - start, seg) / segLenSq);
                    Vector2 closest = start + seg * t;
                    Vector2 offset = candidate.Position - closest;
                    float dist = offset.magnitude;
                    if (dist > halfWidth + candidate.InteractionRadius)
                        continue;

                    float wetness = wetnessField != null
                        ? wetnessField.SampleWorld(candidate.Position)
                        : 0f;
                    float conductivity01 = WetLinkConductivity.CalculateConductivity01(
                        wetness,
                        GetRuntimeConductivityActivationThreshold(),
                        GetRuntimeFullEffectWetness());
                    float wetnessMult = WetLinkConductivity.CalculateDamageMultiplier(
                        conductivity01,
                        GetRuntimeFullConductivityDamageMultiplier());

                    Vector2 pushDir = dist > 0.001f ? offset / dist : new Vector2(-seg.y, seg.x).normalized;
                    if (candidate is ArcHunter worldBoss && worldBoss.IsWorldBoss)
                    {
                        BossHitZone zone = BossFairFightRules.EvaluateLinkHitZone(
                            start,
                            end,
                            worldBoss.BossCoreWorldPosition,
                            halfWidth,
                            worldBoss.IsBossInPunishWindow,
                            worldBoss.IsBossStaggered);
                        float bossWetMult = BossFairFightRules.ScaleWetnessMultiplierForBoss(wetnessMult);
                        worldBoss.ApplyBodyDisplacement(pushDir * Mathf.Max(0f, pushDistance) * 0.35f);
                        worldBoss.ApplyBossPrecisionDamage(
                            scaledBaseDamage * bossWetMult,
                            zone,
                            worldBoss.BossCoreWorldPosition,
                            isBurst: true);
                    }
                    else
                    {
                        candidate.ApplyBurstDamage(scaledBaseDamage * wetnessMult, pushDir * Mathf.Max(0f, pushDistance));
                    }
                    hitCount++;
                }
            }
            finally
            {
                IsHeavyBurstActive = prevHeavy;
                IsAmbientBurstActive = prevAmbient;
            }

            return hitCount;
        }

        public void Configure(
            SplitLinkSystem source,
            ArcHunter hunter)
        {
            linkSystem = source;
            target = hunter;
        }

        public void ConfigureWetness(WetnessField field)
        {
            wetnessField = field;
        }

        public void ConfigureSurfaceTension(
            float closeDistance = 1.5f,
            float stableDistance = 5.5f,
            float fullPenaltyAtDistance = 9f,
            float minimumDamageMultiplier = 0.45f)
        {
            closeMaxDistance = Mathf.Max(0f, closeDistance);
            stableMaxDistance = Mathf.Max(closeMaxDistance, stableDistance);
            fullPenaltyDistance = Mathf.Max(
                stableMaxDistance + 0.01f,
                fullPenaltyAtDistance);
            minimumOverstretchedDamageMultiplier =
                Mathf.Clamp01(minimumDamageMultiplier);
        }

        private void Awake()
        {
            if (linkSystem == null)
                linkSystem = GetComponent<SplitLinkSystem>();
            if (linkSystem == null)
                linkSystem = FindAnyObjectByType<SplitLinkSystem>();
            if (target == null)
                target = FindAnyObjectByType<ArcHunter>();

            ResetRuntimeBuildTuning();
            ResetRuntimeRewardTuning();
        }

        private void OnDisable()
        {
            ClearTargetRuntimeState();
            _splitDuration = 0f;
            UpdateCapacitorDiagnostics(0f, 1f);
            UpdateSurfaceTensionDiagnostics(false, Vector2.zero, Vector2.zero);
        }

        private void FixedUpdate()
        {
            Vector2 fullStart = default;
            Vector2 fullEnd = default;
            bool hasValidSplitPair = linkSystem != null &&
                linkSystem.TryGetFullSegment(
                    out fullStart,
                    out fullEnd);
            UpdateSurfaceTensionDiagnostics(
                hasValidSplitPair,
                fullStart,
                fullEnd);

            if (!_encounterActive)
            {
                ClearTargetRuntimeState();
                _splitDuration = 0f;
                _linkDisruptionRemaining = 0f;
                UpdateCapacitorDiagnostics(0f, 1f);
                UpdateDiagnostics(0f, 0f, 1f, false);
                return;
            }

            if (_linkDisruptionRemaining > 0f)
                _linkDisruptionRemaining = Mathf.Max(0f, _linkDisruptionRemaining - Time.fixedDeltaTime);

            UpdateCapacitorState(hasValidSplitPair, Time.fixedDeltaTime);

            CollectActiveTargets();
            if (_activeTargetsBuffer.Count == 0 || linkSystem == null)
            {
                ClearTargetRuntimeState();
                _activeHitCount = 0;
                UpdateDiagnostics(0f, 0f, 1f, false);
                return;
            }

            bool hasTrimmedSegment = linkSystem.TryGetTrimmedSegment(
                GetRuntimeEndpointInset(),
                out Vector2 start,
                out Vector2 end);

            float hitPad = GetRuntimeHitPadding();
            float baseDps = GetRuntimeDamagePerSecond();
            float actThreshold = GetRuntimeConductivityActivationThreshold();
            float fullWet = GetRuntimeFullEffectWetness();
            float fullMult = GetRuntimeFullConductivityDamageMultiplier();

            bool anyHit = false;
            int hitCount = 0;
            float maxTargetWetness = 0f;
            float maxConductivity = 0f;
            float maxFinalMult = 1f;
            float totalAppliedOutput = 0f;
            _hitConductiveBuffer.Clear();

            for (int i = 0; i < _activeTargetsBuffer.Count; i++)
            {
                ISplitLinkTarget candidate = _activeTargetsBuffer[i];
                float targetWetness = wetnessField != null
                    ? wetnessField.SampleWorld(candidate.Position)
                    : 0f;

                float conductivity01 =
                    WetLinkConductivity.CalculateConductivity01(
                        targetWetness,
                        actThreshold,
                        fullWet);

                float wetnessDamageMultiplier =
                    WetLinkConductivity.CalculateDamageMultiplier(
                        conductivity01,
                        fullMult);
                float finalDamageMultiplier =
                    wetnessDamageMultiplier *
                    debugCapacitorDamageMultiplier *
                    debugSurfaceTensionDamageMultiplier;

                candidate.SetConductivity(conductivity01);

                bool hit = hasTrimmedSegment &&
                    !IsLinkDisrupted &&
                    SplitLinkGeometry.IsCircleTouchingSegment(
                        candidate.Position,
                        candidate.InteractionRadius + hitPad,
                        start,
                        end);

                candidate.SetTakingLinkDamage(hit);
                if (hit)
                {
                    float dps = baseDps * finalDamageMultiplier;
                    if (candidate is ArcHunter worldBoss && worldBoss.IsWorldBoss)
                    {
                        float bossWetMult = BossFairFightRules.ScaleWetnessMultiplierForBoss(wetnessDamageMultiplier);
                        float bossDps = baseDps * bossWetMult * debugCapacitorDamageMultiplier * debugSurfaceTensionDamageMultiplier;
                        BossHitZone zone = BossFairFightRules.EvaluateLinkHitZone(
                            start,
                            end,
                            worldBoss.BossCoreWorldPosition,
                            hitPad,
                            worldBoss.IsBossInPunishWindow,
                            worldBoss.IsBossStaggered);
                        Vector2 hitSpot = zone == BossHitZone.Armor
                            ? worldBoss.Position + (Vector2)(worldBoss.BossCoreWorldPosition - start).normalized * 0.45f
                            : worldBoss.BossCoreWorldPosition;
                        worldBoss.ApplyBossPrecisionDamage(bossDps * Time.fixedDeltaTime, zone, hitSpot, isBurst: false);
                        totalAppliedOutput += bossDps * BossFairFightRules.CalculateDamageMultiplier(zone, worldBoss.IsBossInPunishWindow);
                    }
                    else
                    {
                        candidate.ApplyLinkDamage(dps * Time.fixedDeltaTime);
                        totalAppliedOutput += dps;
                    }
                    anyHit = true;
                    hitCount++;
                    if (conductivity01 > 0.01f)
                        _hitConductiveBuffer.Add(candidate);
                }

                if (ReferenceEquals(candidate, target) || target == null || target.IsDefeated)
                {
                    maxTargetWetness = Mathf.Max(maxTargetWetness, targetWetness);
                    maxConductivity = Mathf.Max(maxConductivity, conductivity01);
                    maxFinalMult = Mathf.Max(maxFinalMult, finalDamageMultiplier);
                }
            }

            // ArcSpill reward: hitting a wet target chains bonus arc damage to nearby wet targets.
            if (_arcSpillRewardEnabled && _hitConductiveBuffer.Count > 0 && _activeTargetsBuffer.Count > 1)
            {
                float spillDps = baseDps * _arcSpillDamageRatio * debugSurfaceTensionDamageMultiplier;
                for (int i = 0; i < _activeTargetsBuffer.Count; i++)
                {
                    ISplitLinkTarget secondary = _activeTargetsBuffer[i];
                    if (secondary.IsDefeated || _hitConductiveBuffer.Contains(secondary))
                        continue;

                    float secWetness = wetnessField != null
                        ? wetnessField.SampleWorld(secondary.Position)
                        : 0f;
                    if (secWetness < actThreshold)
                        continue;

                    for (int h = 0; h < _hitConductiveBuffer.Count; h++)
                    {
                        if (Vector2.Distance(secondary.Position, _hitConductiveBuffer[h].Position) <= _arcSpillRadius)
                        {
                            if (secondary is ArcHunter worldBoss && worldBoss.IsWorldBoss)
                            {
                                worldBoss.ApplyBossPrecisionDamage(
                                    spillDps * Time.fixedDeltaTime,
                                    BossHitZone.Armor,
                                    worldBoss.Position,
                                    isBurst: false);
                            }
                            else
                            {
                                secondary.ApplyLinkDamage(spillDps * Time.fixedDeltaTime);
                            }
                            totalAppliedOutput += spillDps;
                            break;
                        }
                    }
                }
            }

            _activeHitCount = hitCount;
            UpdateDiagnostics(
                maxTargetWetness,
                maxConductivity,
                maxFinalMult,
                anyHit,
                totalAppliedOutput);
        }

        public void SetEncounterActive(bool active)
        {
            _encounterActive = active;

            if (active)
                return;

            ClearTargetRuntimeState();
            _splitDuration = 0f;
            UpdateCapacitorDiagnostics(0f, 1f);
            RefreshSurfaceTensionDiagnostics();
            UpdateDiagnostics(0f, 0f, 1f, false);
        }

        /// <summary>
        /// Refreshes the tension readout without opening the damage gate.
        /// This is used when a link remains split between encounters.
        /// </summary>
        public void RefreshSurfaceTensionDiagnostics()
        {
            Vector2 start = default;
            Vector2 end = default;
            bool validSplitPair = linkSystem != null &&
                linkSystem.TryGetFullSegment(out start, out end);
            UpdateSurfaceTensionDiagnostics(validSplitPair, start, end);
        }

        // Focused validation hook; runtime uses the link-system overload above.
        public void RefreshSurfaceTensionDiagnosticsForPair(
            Vector2 start,
            Vector2 end)
        {
            UpdateSurfaceTensionDiagnostics(true, start, end);
        }

        public float CalculateSurfaceTensionOverstretch01(
            float separation)
        {
            return SurfaceTensionRules.CalculateOverstretch01(
                separation,
                GetRuntimeStableMaxDistance(),
                GetRuntimeFullPenaltyDistance());
        }

        public float CalculateSurfaceTensionDamageMultiplier(
            float separation)
        {
            return SurfaceTensionRules.CalculateDamageMultiplier(
                separation,
                GetRuntimeStableMaxDistance(),
                GetRuntimeFullPenaltyDistance(),
                minimumOverstretchedDamageMultiplier);
        }

        public SurfaceTensionBand CalculateSurfaceTensionBand(
            float separation)
        {
            return SurfaceTensionRules.CalculateBand(
                separation,
                closeMaxDistance,
                GetRuntimeStableMaxDistance());
        }

        public void ResetRuntimeBuildTuning()
        {
            _runtimeHitPadding = hitPadding;
            _runtimeDamagePerSecond = damagePerSecond;
            _runtimeConductivityActivationThreshold =
                conductivityActivationThreshold;
            _runtimeFullEffectWetness = fullEffectWetness;
            _runtimeFullConductivityDamageMultiplier =
                fullConductivityDamageMultiplier;
            _runtimeTuningInitialized = true;

            _capacitorEnabled = false;
            _splitDuration = 0f;
            UpdateCapacitorDiagnostics(0f, 1f);
        }

        public void ResetRuntimeRewardTuning()
        {
            _stableLinkRewardEnabled = false;
            _stableLinkEndpointInset = 0.32f;
            _conductiveResidueRewardEnabled = false;
            _conductiveResidueActivationThreshold = 0.10f;
            _elasticMembraneRewardEnabled = false;
            _elasticMembraneStableDistanceMultiplier = 1.20f;
            _arcSpillRewardEnabled = false;
            _arcSpillRadius = 3.6f;
            _arcSpillDamageRatio = 0.45f;
        }

        public void ApplyArcSpillReward(
            float spillRadius = 3.6f,
            float damageRatio = 0.45f)
        {
            _arcSpillRewardEnabled = true;
            _arcSpillRadius = Mathf.Max(0.5f, spillRadius);
            _arcSpillDamageRatio = Mathf.Clamp01(damageRatio);
        }

        public void ApplyStableLinkReward(
            float rewardEndpointInset = 0.32f)
        {
            _stableLinkRewardEnabled = true;
            _stableLinkEndpointInset = Mathf.Clamp(
                rewardEndpointInset,
                0.01f,
                Mathf.Max(0.01f, endpointInset));
        }

        public void ApplyConductiveResidueReward(
            float activationThreshold = 0.10f)
        {
            _conductiveResidueRewardEnabled = true;
            _conductiveResidueActivationThreshold =
                Mathf.Clamp01(activationThreshold);
        }

        public void ApplyElasticMembraneReward(
            float stableDistanceMultiplier = 1.20f)
        {
            _elasticMembraneRewardEnabled = true;
            _elasticMembraneStableDistanceMultiplier =
                Mathf.Max(1f, stableDistanceMultiplier);
        }

        public void ApplyConductiveFocusTuning(
            float activationThreshold = 0.05f,
            float conductiveFullEffectWetness = 0.35f,
            float maximumConductivityMultiplier = 2.4f)
        {
            ResetRuntimeBuildTuning();
            _runtimeConductivityActivationThreshold =
                Mathf.Clamp01(activationThreshold);
            _runtimeFullEffectWetness =
                Mathf.Clamp01(conductiveFullEffectWetness);
            _runtimeFullConductivityDamageMultiplier =
                Mathf.Max(1f, maximumConductivityMultiplier);
            EnsureRuntimeWetnessRange();
        }

        public void ApplyBroadArcTuning(
            float broadHitPadding = 0.17f,
            float damageScale = 0.825f)
        {
            ResetRuntimeBuildTuning();
            _runtimeHitPadding = Mathf.Max(hitPadding, broadHitPadding);
            _runtimeDamagePerSecond = damagePerSecond *
                Mathf.Clamp01(damageScale);
        }

        public void ConfigureCapacitor(
            float chargeDelay = 1.5f,
            float chargeDuration = 2.5f,
            float maximumMultiplier = 1.6f)
        {
            ResetRuntimeBuildTuning();
            _capacitorEnabled = true;
            _capacitorChargeDelay = Mathf.Max(0f, chargeDelay);
            _capacitorChargeDuration = Mathf.Max(0f, chargeDuration);
            _capacitorMaxMultiplier = Mathf.Max(1f, maximumMultiplier);
        }

        // Explicit hook used by focused EditMode tests. Runtime uses FixedUpdate.
        public void AdvanceCapacitor(bool validSplitPair, float deltaTime)
        {
            UpdateCapacitorState(validSplitPair, deltaTime);
        }

        private void CollectActiveTargets()
        {
            _activeTargetsBuffer.Clear();
            if (target != null && !target.IsDefeated && target.IsActiveTarget)
                _activeTargetsBuffer.Add(target);

            for (int i = _extraTargets.Count - 1; i >= 0; i--)
            {
                ISplitLinkTarget extra = _extraTargets[i];
                if (extra == null)
                {
                    _extraTargets.RemoveAt(i);
                    continue;
                }

                if (!extra.IsDefeated && extra.IsActiveTarget)
                    _activeTargetsBuffer.Add(extra);
            }
        }

        private void ClearTargetRuntimeState()
        {
            if (target != null)
            {
                target.SetTakingLinkDamage(false);
                target.SetConductivity(0f);
            }

            for (int i = 0; i < _extraTargets.Count; i++)
            {
                ISplitLinkTarget extra = _extraTargets[i];
                if (extra != null)
                {
                    extra.SetTakingLinkDamage(false);
                    extra.SetConductivity(0f);
                }
            }
        }

        private void UpdateDiagnostics(
            float wetness,
            float conductivity01,
            float finalDamageMultiplier,
            bool linkHit,
            float appliedOutputPerSecond = 0f)
        {
            debugTargetWetness = wetness;
            debugConductivity01 = conductivity01;
            debugWetnessDamageMultiplier =
                WetLinkConductivity.CalculateDamageMultiplier(
                    conductivity01,
                    GetRuntimeFullConductivityDamageMultiplier());
            debugFinalDamageMultiplier = finalDamageMultiplier;
            debugAppliedOutputPerSecond = linkHit
                ? Mathf.Max(0f, appliedOutputPerSecond)
                : 0f;
            debugLinkHit = linkHit;
        }

        private void UpdateSurfaceTensionDiagnostics(
            bool validSplitPair,
            Vector2 start,
            Vector2 end)
        {
            if (!validSplitPair)
            {
                debugLinkSeparation = 0f;
                debugSurfaceTensionOverstretch01 = 0f;
                debugSurfaceTensionDamageMultiplier = 1f;
                debugSurfaceTensionBand = SurfaceTensionBand.Close;
                return;
            }

            float separation = Vector2.Distance(start, end);
            debugLinkSeparation = separation;

            debugSurfaceTensionOverstretch01 =
                CalculateSurfaceTensionOverstretch01(separation);
            debugSurfaceTensionDamageMultiplier =
                CalculateSurfaceTensionDamageMultiplier(separation);
            debugSurfaceTensionBand = SurfaceTensionRules.CalculateBand(
                separation,
                closeMaxDistance,
                GetRuntimeStableMaxDistance());
        }

        private void UpdateCapacitorState(bool validSplitPair, float deltaTime)
        {
            if (!_capacitorEnabled || !validSplitPair)
            {
                _splitDuration = 0f;
                UpdateCapacitorDiagnostics(0f, 1f);
                return;
            }

            _splitDuration += Mathf.Max(0f, deltaTime);
            float charge01 = MicroBuildCapacitor.CalculateCharge01(
                _splitDuration,
                _capacitorChargeDelay,
                _capacitorChargeDuration);
            float multiplier = MicroBuildCapacitor.CalculateMultiplier(
                charge01,
                _capacitorMaxMultiplier);
            UpdateCapacitorDiagnostics(charge01, multiplier);
        }

        private void UpdateCapacitorDiagnostics(
            float charge01,
            float multiplier)
        {
            debugCapacitorCharge01 = Mathf.Clamp01(charge01);
            debugCapacitorDamageMultiplier = Mathf.Max(1f, multiplier);
        }

        private void EnsureRuntimeInitialized()
        {
            if (!_runtimeTuningInitialized)
                ResetRuntimeBuildTuning();
        }

        private float GetRuntimeStableMaxDistance()
        {
            float value = Mathf.Max(closeMaxDistance, stableMaxDistance);
            if (_elasticMembraneRewardEnabled)
            {
                value *= Mathf.Max(
                    1f,
                    _elasticMembraneStableDistanceMultiplier);
            }

            return value;
        }

        private float GetRuntimeFullPenaltyDistance()
        {
            float baselineStable = Mathf.Max(closeMaxDistance, stableMaxDistance);
            float penaltySpan = Mathf.Max(
                0.01f,
                fullPenaltyDistance - baselineStable);

            return GetRuntimeStableMaxDistance() + penaltySpan;
        }

        private float GetRuntimeEndpointInset()
        {
            float value = Mathf.Max(0f, endpointInset);
            if (_stableLinkRewardEnabled)
                value = Mathf.Min(value, _stableLinkEndpointInset);

            return value;
        }

        private float GetRuntimeHitPadding()
        {
            EnsureRuntimeInitialized();
            return _runtimeHitPadding;
        }

        private float _metaDamageMultiplier = 1f;
        private float _encounterTempDamageMultiplier = 1f;
        private float _eventDamageMultiplier = 1f;
        private float _pactDamageMultiplier = 1f;
        private float _morphTickRateMultiplier = 1f;

        public void SetMetaDamageMultiplier(float multiplier)
        {
            _metaDamageMultiplier = Mathf.Clamp(multiplier, 0.5f, 3f);
        }

        public void SetEncounterTemporaryDamageMultiplier(float multiplier)
        {
            _encounterTempDamageMultiplier = Mathf.Clamp(multiplier, 0.5f, 1.5f);
        }

        public void SetEventDamageMultiplier(float multiplier)
        {
            _eventDamageMultiplier = Mathf.Clamp(multiplier, 0.5f, 2.5f);
        }

        public void SetPactDamageMultiplier(float multiplier)
        {
            _pactDamageMultiplier = Mathf.Clamp(multiplier, 0.5f, 2.5f);
        }

        public void SetMorphTickRateMultiplier(float multiplier)
        {
            _morphTickRateMultiplier = Mathf.Clamp(multiplier, 0.5f, 2.0f);
        }

        public float EventDamageMultiplier => _eventDamageMultiplier;
        public float PactDamageMultiplier => _pactDamageMultiplier;
        public float MorphTickRateMultiplier => _morphTickRateMultiplier;
        public float EffectiveBaseDamagePerSecond => GetRuntimeDamagePerSecond();

        public void CopyActiveTargets(List<ISplitLinkTarget> destination)
        {
            if (destination == null)
                return;

            destination.Clear();
            CollectActiveTargets();
            for (int i = 0; i < _activeTargetsBuffer.Count; i++)
                destination.Add(_activeTargetsBuffer[i]);
        }

        private float GetRuntimeDamagePerSecond()
        {
            EnsureRuntimeInitialized();
            return _runtimeDamagePerSecond *
                   _metaDamageMultiplier *
                   _encounterTempDamageMultiplier *
                   _eventDamageMultiplier *
                   _pactDamageMultiplier *
                   _morphTickRateMultiplier;
        }

        private float GetRuntimeConductivityActivationThreshold()
        {
            EnsureRuntimeInitialized();
            float value = _runtimeConductivityActivationThreshold;

            if (_conductiveResidueRewardEnabled)
            {
                value = Mathf.Min(
                    value,
                    _conductiveResidueActivationThreshold);
            }

            return value;
        }

        private float GetRuntimeFullEffectWetness()
        {
            EnsureRuntimeInitialized();
            float value = _runtimeFullEffectWetness;
            // Make ConductiveResidue genuinely synergistic even with ConductiveFocus (threshold <= 0.10)!
            if (_conductiveResidueRewardEnabled &&
                _runtimeConductivityActivationThreshold <= _conductiveResidueActivationThreshold)
            {
                value = Mathf.Max(_runtimeConductivityActivationThreshold + 0.05f, value - 0.08f);
            }
            return value;
        }

        private float GetRuntimeFullConductivityDamageMultiplier()
        {
            EnsureRuntimeInitialized();
            return _runtimeFullConductivityDamageMultiplier;
        }

        private void EnsureRuntimeWetnessRange()
        {
            if (_runtimeFullEffectWetness <=
                _runtimeConductivityActivationThreshold)
            {
                _runtimeFullEffectWetness = Mathf.Min(
                    1f,
                    _runtimeConductivityActivationThreshold + 0.0001f);
            }
        }

        private void OnValidate()
        {
            endpointInset = Mathf.Max(0f, endpointInset);
            hitPadding = Mathf.Max(0f, hitPadding);
            damagePerSecond = Mathf.Max(0f, damagePerSecond);
            conductivityActivationThreshold =
                Mathf.Clamp01(conductivityActivationThreshold);
            fullEffectWetness = Mathf.Clamp01(fullEffectWetness);
            if (fullEffectWetness <= conductivityActivationThreshold)
            {
                fullEffectWetness = Mathf.Min(
                    1f,
                    conductivityActivationThreshold + 0.05f);
            }

            fullConductivityDamageMultiplier =
                Mathf.Max(1f, fullConductivityDamageMultiplier);

            closeMaxDistance = Mathf.Max(0f, closeMaxDistance);
            stableMaxDistance = Mathf.Max(
                closeMaxDistance,
                stableMaxDistance);
            fullPenaltyDistance = Mathf.Max(
                stableMaxDistance + 0.01f,
                fullPenaltyDistance);
            minimumOverstretchedDamageMultiplier =
                Mathf.Clamp01(minimumOverstretchedDamageMultiplier);
        }
    }
}
