using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DropletVisual))]
    public sealed class DropletPresentationFeedback : MonoBehaviour
    {
        [Header("Collect")]
        [Min(1f)]
        [SerializeField] private float collectPulseScale = 1.10f;

        [Min(0.01f)]
        [SerializeField] private float collectPulseDuration = 0.15f;

        [Header("Split")]
        [Range(0.5f, 1f)]
        [SerializeField] private float splitCompressionScale = 0.94f;

        [Range(1f, 2f)]
        [SerializeField] private float splitExpansionScale = 1.08f;

        [Min(0.01f)]
        [SerializeField] private float splitPulseDuration = 0.22f;

        [Header("Re-Merge")]
        [Range(0.5f, 1f)]
        [SerializeField] private float remergeCompressionScale = 0.93f;

        [Range(1f, 2f)]
        [SerializeField] private float remergeOvershootScale = 1.12f;

        [Min(0.01f)]
        [SerializeField] private float remergePulseDuration = 0.25f;

        [Header("Mass Shear")]
        [Range(0.5f, 1f)]
        [SerializeField] private float shearCompressionScale = 0.82f;

        [Range(1f, 1.5f)]
        [SerializeField] private float shearReboundScale = 1.06f;

        [Min(0.01f)]
        [SerializeField] private float shearPulseDuration = 0.18f;

        [Header("Damage Hit Recoil")]
        [Range(0.4f, 1f)]
        [SerializeField] private float damageCompressionScale = 0.64f;

        [Range(1f, 1.6f)]
        [SerializeField] private float damageReboundScale = 1.28f;

        [Min(0.05f)]
        [SerializeField] private float damagePulseDuration = 0.36f;

        [Min(0f)]
        [SerializeField] private float damageJitterAmplitude = 0.14f;

        private static float _lastGlobalDamageImpactTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _lastGlobalDamageImpactTime = -10f;
        }

        private DropletVisual _visual;
        private DropletController _controller;
        private DropletSplitSystem _splitSystem;
        private DropletMergeSystem _mergeSystem;
        private MassShearSystem _massShearSystem;
        private ContaminationSystem _contaminationSystem;
        private CameraFeedbackTarget _cameraFeedback;
        private DropletPulseKind _pulseKind;
        private float _pulseDuration;
        private float _pulseElapsed;
        private bool _pulseActive;
        private float _damageJitterRemaining;
        private float _damageJitterDuration = 0.28f;
        private float _nextCriticalSparkTime;

        private void Awake()
        {
            CacheSources();
        }

        private void OnEnable()
        {
            CacheSources();

            if (_splitSystem != null)
            {
                _splitSystem.SplitPerformed -= HandleSplit;
                _splitSystem.ReMergePerformed -= HandleReMerge;
                _splitSystem.SplitPerformed += HandleSplit;
                _splitSystem.ReMergePerformed += HandleReMerge;
            }

            if (_mergeSystem != null)
            {
                _mergeSystem.DropletMerged -= HandleCollect;
                _mergeSystem.DropletMerged += HandleCollect;
            }

            if (_massShearSystem != null)
            {
                _massShearSystem.MassSheared -= HandleMassSheared;
                _massShearSystem.MassSheared += HandleMassSheared;
            }

            if (_contaminationSystem != null)
            {
                _contaminationSystem.ContaminationHitApplied -= HandleContaminationHit;
                _contaminationSystem.ContaminationHitApplied += HandleContaminationHit;
            }
        }

        private void OnDisable()
        {
            if (_splitSystem != null)
            {
                _splitSystem.SplitPerformed -= HandleSplit;
                _splitSystem.ReMergePerformed -= HandleReMerge;
            }

            if (_mergeSystem != null)
                _mergeSystem.DropletMerged -= HandleCollect;

            if (_massShearSystem != null)
                _massShearSystem.MassSheared -= HandleMassSheared;

            if (_contaminationSystem != null)
                _contaminationSystem.ContaminationHitApplied -= HandleContaminationHit;

            StopPulse();
        }

        private void Update()
        {
            if (_visual == null)
                return;

            // 1. Update scale pulse (uses unscaledDeltaTime for DamageHit so hitstop doesn't stall recoil feel!)
            if (_pulseActive)
            {
                float dt = _pulseKind == DropletPulseKind.DamageHit
                    ? Time.unscaledDeltaTime
                    : Time.deltaTime;
                _pulseElapsed += Mathf.Max(0f, dt);
                float normalizedTime = Mathf.Clamp01(
                    _pulseElapsed / Mathf.Max(_pulseDuration, 0.01f));

                float scaleMult = _pulseKind == DropletPulseKind.DamageHit
                    ? PresentationPulseMath.EvaluateDamageHit(
                        normalizedTime,
                        damageCompressionScale,
                        damageReboundScale)
                    : PresentationPulseMath.Evaluate(
                        (int)_pulseKind,
                        normalizedTime,
                        collectPulseScale,
                        splitCompressionScale,
                        splitExpansionScale,
                        remergeCompressionScale,
                        remergeOvershootScale,
                        shearCompressionScale,
                        shearReboundScale);

                _visual.SetPresentationScaleMultiplier(scaleMult);

                if (normalizedTime >= 1f)
                    StopPulse();
            }

            // 2. Update physical hit shudder + subtle critical health tremor
            Vector2 offset = Vector2.zero;
            if (_damageJitterRemaining > 0f)
            {
                _damageJitterRemaining = Mathf.Max(0f, _damageJitterRemaining - Time.unscaledDeltaTime);
                float j01 = Mathf.Clamp01(_damageJitterRemaining / Mathf.Max(0.01f, _damageJitterDuration));
                float decay = j01 * j01;
                float t = Time.unscaledTime * 88f;
                offset += new Vector2(
                    Mathf.Sin(t * 1.13f) * 0.75f + Mathf.Cos(t * 2.41f) * 0.25f,
                    Mathf.Cos(t * 1.37f) * 0.75f + Mathf.Sin(t * 2.11f) * 0.25f) * (damageJitterAmplitude * decay);
            }

            if (_contaminationSystem != null &&
                _contaminationSystem.State == ContaminationState.Critical &&
                !PauseMenuOverlay.IsPaused)
            {
                float t = Time.unscaledTime * 42f;
                offset += new Vector2(Mathf.Sin(t * 1.3f), Mathf.Cos(t * 1.7f)) * 0.022f;

                if (Time.unscaledTime >= _nextCriticalSparkTime)
                {
                    _nextCriticalSparkTime = Time.unscaledTime + 0.30f;
                    CombatVfxDirector.GetOrCreate()?.PlayCriticalWarningSpark(transform.position);
                }
            }

            _visual.SetPresentationOffset(offset);
        }

        private void HandleCollect(DropletMergeResult result)
        {
            StartPulse(
                DropletPulseKind.Collect,
                collectPulseDuration);
        }

        private void HandleSplit(SplitResult result)
        {
            StartPulse(
                DropletPulseKind.Split,
                splitPulseDuration);

            CombatVfxDirector.GetOrCreate()?.PlayWaterSplashDroplets(
                result.SplitPosition.sqrMagnitude > 0.0001f
                    ? result.SplitPosition
                    : (Vector2)transform.position,
                6,
                0.92f);

            DropletController mirror = _splitSystem != null
                ? _splitSystem.MirrorController
                : null;
            DropletPresentationFeedback mirrorFeedback = mirror != null
                ? mirror.GetComponent<DropletPresentationFeedback>()
                : null;
            mirrorFeedback?.PlaySplitPulse();
        }

        private void HandleReMerge(ReMergeResult result)
        {
            StartPulse(
                DropletPulseKind.ReMerge,
                remergePulseDuration);

            bool isSnap = result.ClosingSpeed >= 1.25f;
            CombatVfxDirector.GetOrCreate()?.PlayWaterSplashDroplets(
                result.MergePosition.sqrMagnitude > 0.0001f
                    ? result.MergePosition
                    : (Vector2)transform.position,
                isSnap ? 9 : 5,
                isSnap ? 1.25f : 0.85f);
        }

        private void HandleMassSheared(MassShearResult result)
        {
            if (result.Target != _controller)
                return;

            StartPulse(
                DropletPulseKind.DamageHit,
                damagePulseDuration);
            _damageJitterDuration = 0.26f;
            _damageJitterRemaining = _damageJitterDuration;
        }

        private void HandleContaminationHit(float gain, float newValue01, ContaminationState newState)
        {
            if (!gameObject.activeInHierarchy)
                return;

            StartPulse(DropletPulseKind.DamageHit, damagePulseDuration);
            bool critical = newState == ContaminationState.Critical || newState == ContaminationState.Contaminated;
            _damageJitterDuration = critical ? 0.34f : 0.26f;
            _damageJitterRemaining = _damageJitterDuration;

            // Fire world shockwave, crimson splash shards, brief hitstop, and camera kick once per impact frame
            if (Time.unscaledTime - _lastGlobalDamageImpactTime > 0.04f)
            {
                _lastGlobalDamageImpactTime = Time.unscaledTime;
                CombatVfxDirector.GetOrCreate()?.PlayPlayerDamageImpact(transform.position, critical);

                if (_cameraFeedback == null && Camera.main != null)
                    _cameraFeedback = Camera.main.GetComponent<CameraFeedbackTarget>();
                _cameraFeedback?.PlayBossShake(
                    amplitude: critical ? 0.19f : 0.13f,
                    duration: critical ? 0.28f : 0.20f,
                    frequency: 44f);
            }
        }

        public void ConfigureCombatReadability(
            float compressionScale = 0.82f,
            float reboundScale = 1.06f,
            float pulseDuration = 0.18f)
        {
            shearCompressionScale = Mathf.Clamp(
                compressionScale,
                0.5f,
                1f);
            shearReboundScale = Mathf.Clamp(
                reboundScale,
                1f,
                1.5f);
            shearPulseDuration = Mathf.Max(0.01f, pulseDuration);
        }

        private void PlaySplitPulse()
        {
            StartPulse(
                DropletPulseKind.Split,
                splitPulseDuration);
        }

        private void StartPulse(
            DropletPulseKind kind,
            float duration)
        {
            if (_visual == null)
                return;

            _pulseKind = kind;
            _pulseDuration = Mathf.Max(duration, 0.01f);
            _pulseElapsed = 0f;
            _pulseActive = true;
            _visual.SetPresentationScaleMultiplier(1f);
        }

        internal void ResetForClone()
        {
            StopPulse();
        }

        private void StopPulse()
        {
            _pulseActive = false;
            _pulseElapsed = 0f;
            _pulseDuration = 0f;
            _damageJitterRemaining = 0f;
            _visual?.SetPresentationScaleMultiplier(1f);
            _visual?.SetPresentationOffset(Vector2.zero);
        }

        private void CacheSources()
        {
            if (_visual == null)
                _visual = GetComponent<DropletVisual>();
            if (_controller == null)
                _controller = GetComponent<DropletController>();
            if (_splitSystem == null)
                _splitSystem = GetComponent<DropletSplitSystem>();
            if (_mergeSystem == null)
                _mergeSystem = GetComponent<DropletMergeSystem>();
            if (_massShearSystem == null)
                _massShearSystem = FindAnyObjectByType<MassShearSystem>();
            if (_contaminationSystem == null)
                _contaminationSystem = FindAnyObjectByType<ContaminationSystem>();
            if (_cameraFeedback == null && Camera.main != null)
                _cameraFeedback = Camera.main.GetComponent<CameraFeedbackTarget>();
        }

        private void OnValidate()
        {
            collectPulseScale = Mathf.Max(1f, collectPulseScale);
            collectPulseDuration = Mathf.Max(0.01f, collectPulseDuration);
            splitCompressionScale = Mathf.Clamp(
                splitCompressionScale,
                0.5f,
                1f);
            splitExpansionScale = Mathf.Max(1f, splitExpansionScale);
            splitPulseDuration = Mathf.Max(0.01f, splitPulseDuration);
            remergeCompressionScale = Mathf.Clamp(
                remergeCompressionScale,
                0.5f,
                1f);
            remergeOvershootScale = Mathf.Max(1f, remergeOvershootScale);
            remergePulseDuration = Mathf.Max(0.01f, remergePulseDuration);
            shearCompressionScale = Mathf.Clamp(
                shearCompressionScale,
                0.5f,
                1f);
            shearReboundScale = Mathf.Clamp(
                shearReboundScale,
                1f,
                1.5f);
            shearPulseDuration = Mathf.Max(0.01f, shearPulseDuration);
        }
    }

    internal enum DropletPulseKind
    {
        Collect = 0,
        Split = 1,
        ReMerge = 2,
        MassShear = 3,
        DamageHit = 4
    }

    internal static class PresentationPulseMath
    {
        public static float Evaluate(
            int pulseKind,
            float normalizedTime,
            float collectPeak,
            float splitCompression,
            float splitExpansion,
            float remergeCompression,
            float remergeOvershoot,
            float shearCompression,
            float shearRebound)
        {
            float t = Mathf.Clamp01(normalizedTime);

            if (pulseKind == (int)DropletPulseKind.Collect)
            {
                return Mathf.Lerp(
                    1f,
                    Mathf.Max(1f, collectPeak),
                    Mathf.Sin(t * Mathf.PI));
            }

            if (pulseKind == (int)DropletPulseKind.MassShear)
            {
                if (t < 0.35f)
                {
                    return Mathf.Lerp(
                        1f,
                        Mathf.Clamp01(shearCompression),
                        SmoothStep01(t / 0.35f));
                }

                if (t < 0.70f)
                {
                    return Mathf.Lerp(
                        Mathf.Clamp01(shearCompression),
                        Mathf.Max(1f, shearRebound),
                        SmoothStep01((t - 0.35f) / 0.35f));
                }

                return Mathf.Lerp(
                    Mathf.Max(1f, shearRebound),
                    1f,
                    SmoothStep01((t - 0.70f) / 0.30f));
            }

            float compression = pulseKind == (int)DropletPulseKind.ReMerge
                ? Mathf.Clamp01(remergeCompression)
                : Mathf.Clamp01(splitCompression);
            float expansion = pulseKind == (int)DropletPulseKind.ReMerge
                ? Mathf.Max(1f, remergeOvershoot)
                : Mathf.Max(1f, splitExpansion);

            if (t < 0.30f)
            {
                return Mathf.Lerp(
                    1f,
                    compression,
                    SmoothStep01(t / 0.30f));
            }

            if (t < 0.65f)
            {
                return Mathf.Lerp(
                    compression,
                    expansion,
                    SmoothStep01((t - 0.30f) / 0.35f));
            }

            return Mathf.Lerp(
                expansion,
                1f,
                SmoothStep01((t - 0.65f) / 0.35f));
        }

        public static float EvaluateDamageHit(
            float normalizedTime,
            float compressionScale = 0.64f,
            float reboundScale = 1.28f)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float comp = Mathf.Clamp(compressionScale, 0.35f, 0.95f);
            float reb = Mathf.Clamp(reboundScale, 1.05f, 1.60f);

            // Phase 1: Violent instant crush inward
            if (t < 0.20f)
                return Mathf.Lerp(1f, comp, SmoothStep01(t / 0.20f));

            // Phase 2: Whip rebound expansion
            if (t < 0.48f)
                return Mathf.Lerp(comp, reb, SmoothStep01((t - 0.20f) / 0.28f));

            // Phase 3: Secondary jelly recoil dip
            if (t < 0.74f)
                return Mathf.Lerp(reb, Mathf.Lerp(1f, comp, 0.32f), SmoothStep01((t - 0.48f) / 0.26f));

            // Phase 4: Settle cleanly back to 1.0
            return Mathf.Lerp(Mathf.Lerp(1f, comp, 0.32f), 1f, SmoothStep01((t - 0.74f) / 0.26f));
        }

        private static float SmoothStep01(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * (3f - 2f * t);
        }
    }
}
