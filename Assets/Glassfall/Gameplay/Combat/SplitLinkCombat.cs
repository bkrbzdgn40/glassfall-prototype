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
        [SerializeField] private float debugDamageMultiplier = 1f;
        [SerializeField] private bool debugLinkHit;

        public WetnessField WetnessField => wetnessField;
        public float TargetWetness => debugTargetWetness;
        public float Conductivity01 => debugConductivity01;
        public float CurrentDamageMultiplier => debugDamageMultiplier;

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
                linkSystem = FindFirstObjectByType<SplitLinkSystem>();
            if (target == null)
                target = FindFirstObjectByType<ArcHunter>();
        }

        private void OnDisable()
        {
            ClearTargetRuntimeState();
        }

        private void FixedUpdate()
        {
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
                    conductivityActivationThreshold,
                    fullEffectWetness);

            float damageMultiplier =
                WetLinkConductivity.CalculateDamageMultiplier(
                    conductivity01,
                    fullConductivityDamageMultiplier);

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
                    damageMultiplier,
                    false);
                return;
            }

            bool hit = SplitLinkGeometry.IsCircleTouchingSegment(
                target.transform.position,
                target.InteractionRadius + hitPadding,
                start,
                end);

            target.SetTakingLinkDamage(hit);
            if (hit)
            {
                target.ApplyLinkDamage(
                    damagePerSecond *
                    damageMultiplier *
                    Time.fixedDeltaTime);
            }

            UpdateDiagnostics(
                targetWetness,
                conductivity01,
                damageMultiplier,
                hit);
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
            float damageMultiplier,
            bool linkHit)
        {
            debugTargetWetness = wetness;
            debugConductivity01 = conductivity01;
            debugDamageMultiplier = damageMultiplier;
            debugLinkHit = linkHit;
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
