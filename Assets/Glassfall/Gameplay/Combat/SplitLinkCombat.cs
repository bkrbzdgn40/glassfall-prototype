using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Wetness;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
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

        [Header("Runtime Mirrors")]
        [SerializeField] private float debugTargetWetness;
        [SerializeField] private float debugConductivity01;
        [SerializeField] private float debugWetnessDamageMultiplier = 1f;
        [SerializeField] private float debugCapacitorCharge01;
        [SerializeField] private float debugCapacitorDamageMultiplier = 1f;
        [SerializeField] private float debugFinalDamageMultiplier = 1f;
        [SerializeField] private bool debugLinkHit;

        private float _runtimeHitPadding;
        private float _runtimeDamagePerSecond;
        private float _runtimeConductivityActivationThreshold;
        private float _runtimeFullEffectWetness;
        private float _runtimeFullConductivityDamageMultiplier;
        private bool _runtimeTuningInitialized;

        private bool _encounterActive = true;
        private bool _capacitorEnabled;
        private float _capacitorChargeDelay = 1.5f;
        private float _capacitorChargeDuration = 2.5f;
        private float _capacitorMaxMultiplier = 1.6f;
        private float _splitDuration;

        public WetnessField WetnessField => wetnessField;
        public float TargetWetness => debugTargetWetness;
        public float Conductivity01 => debugConductivity01;
        public float CurrentDamageMultiplier => debugFinalDamageMultiplier;
        public float EndpointInset => endpointInset;
        public float HitPadding => GetRuntimeHitPadding();
        public float DamagePerSecond => GetRuntimeDamagePerSecond();
        public float ConductivityActivationThreshold =>
            GetRuntimeConductivityActivationThreshold();
        public float FullEffectWetness => GetRuntimeFullEffectWetness();
        public float FullConductivityDamageMultiplier =>
            GetRuntimeFullConductivityDamageMultiplier();
        public float CapacitorCharge01 => debugCapacitorCharge01;
        public float CapacitorDamageMultiplier => debugCapacitorDamageMultiplier;
        public bool CapacitorEnabled => _capacitorEnabled;
        public bool IsEncounterActive => _encounterActive;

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

        private void Awake()
        {
            if (linkSystem == null)
                linkSystem = GetComponent<SplitLinkSystem>();
            if (linkSystem == null)
                linkSystem = FindAnyObjectByType<SplitLinkSystem>();
            if (target == null)
                target = FindAnyObjectByType<ArcHunter>();

            ResetRuntimeBuildTuning();
        }

        private void OnDisable()
        {
            ClearTargetRuntimeState();
            _splitDuration = 0f;
            UpdateCapacitorDiagnostics(0f, 1f);
        }

        private void FixedUpdate()
        {
            if (!_encounterActive)
            {
                ClearTargetRuntimeState();
                _splitDuration = 0f;
                UpdateCapacitorDiagnostics(0f, 1f);
                UpdateDiagnostics(0f, 0f, 1f, false);
                return;
            }

            bool hasValidSplitPair = linkSystem != null &&
                linkSystem.TryGetFullSegment(out _, out _);
            UpdateCapacitorState(hasValidSplitPair, Time.fixedDeltaTime);

            if (target == null || target.IsDefeated || linkSystem == null)
            {
                ClearTargetRuntimeState();
                UpdateDiagnostics(0f, 0f, 1f, false);
                return;
            }

            float targetWetness = wetnessField != null
                ? wetnessField.SampleWorld(target.transform.position)
                : 0f;

            float conductivity01 =
                WetLinkConductivity.CalculateConductivity01(
                    targetWetness,
                    GetRuntimeConductivityActivationThreshold(),
                    GetRuntimeFullEffectWetness());

            float wetnessDamageMultiplier =
                WetLinkConductivity.CalculateDamageMultiplier(
                    conductivity01,
                    GetRuntimeFullConductivityDamageMultiplier());
            float finalDamageMultiplier =
                wetnessDamageMultiplier * debugCapacitorDamageMultiplier;

            target.SetConductivity(conductivity01);

            if (!linkSystem.TryGetTrimmedSegment(
                    endpointInset,
                    out Vector2 start,
                    out Vector2 end))
            {
                target.SetTakingLinkDamage(false);
                UpdateDiagnostics(
                    targetWetness,
                    conductivity01,
                    finalDamageMultiplier,
                    false);
                return;
            }

            bool hit = SplitLinkGeometry.IsCircleTouchingSegment(
                target.transform.position,
                target.InteractionRadius + GetRuntimeHitPadding(),
                start,
                end);

            target.SetTakingLinkDamage(hit);
            if (hit)
            {
                target.ApplyLinkDamage(
                    GetRuntimeDamagePerSecond() *
                    finalDamageMultiplier *
                    Time.fixedDeltaTime);
            }

            UpdateDiagnostics(
                targetWetness,
                conductivity01,
                finalDamageMultiplier,
                hit);
        }

        public void SetEncounterActive(bool active)
        {
            _encounterActive = active;

            if (active)
                return;

            ClearTargetRuntimeState();
            _splitDuration = 0f;
            UpdateCapacitorDiagnostics(0f, 1f);
            UpdateDiagnostics(0f, 0f, 1f, false);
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

        private void ClearTargetRuntimeState()
        {
            if (target == null)
                return;

            target.SetTakingLinkDamage(false);
            target.SetConductivity(0f);
        }

        private void UpdateDiagnostics(
            float wetness,
            float conductivity01,
            float finalDamageMultiplier,
            bool linkHit)
        {
            debugTargetWetness = wetness;
            debugConductivity01 = conductivity01;
            debugWetnessDamageMultiplier =
                WetLinkConductivity.CalculateDamageMultiplier(
                    conductivity01,
                    GetRuntimeFullConductivityDamageMultiplier());
            debugFinalDamageMultiplier = finalDamageMultiplier;
            debugLinkHit = linkHit;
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

        private float GetRuntimeHitPadding()
        {
            EnsureRuntimeInitialized();
            return _runtimeHitPadding;
        }

        private float GetRuntimeDamagePerSecond()
        {
            EnsureRuntimeInitialized();
            return _runtimeDamagePerSecond;
        }

        private float GetRuntimeConductivityActivationThreshold()
        {
            EnsureRuntimeInitialized();
            return _runtimeConductivityActivationThreshold;
        }

        private float GetRuntimeFullEffectWetness()
        {
            EnsureRuntimeInitialized();
            return _runtimeFullEffectWetness;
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
        }
    }
}
