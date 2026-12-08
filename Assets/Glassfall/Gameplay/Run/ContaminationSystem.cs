using System;
using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    public enum ContaminationState
    {
        Clean = 0,
        Tainted = 1,
        Corrupted = 2,
        Critical = 3,
        Contaminated = 4
    }

    [DisallowMultipleComponent]
    public sealed class ContaminationSystem : MonoBehaviour
    {
        public event Action<float, float, ContaminationState> ContaminationHitApplied;

        [Header("Arc Hunter Exposure")]
        [Range(0f, 1f)]
        [SerializeField] private float mergedHitGain = 0.18f;

        [Range(0f, 1f)]
        [SerializeField] private float splitHitGain = 0.23f;

        [Header("Purification")]
        [Range(0f, 1f)]
        [SerializeField] private float neutralCleanseAmount = 0.04f;

        [Range(0f, 1f)]
        [SerializeField] private float recoveryCleanseAmount = 0.24f;

        [Header("Runtime Reward Tuning")]
        [Range(0.5f, 1.5f)]
        [SerializeField] private float recoveryCleanseRewardMultiplier = 1f;

        [Header("Visual State Thresholds")]
        [Range(0f, 1f)]
        [SerializeField] private float taintedThreshold = 0.12f;

        [Range(0f, 1f)]
        [SerializeField] private float corruptedThreshold = 0.38f;

        [Range(0f, 1f)]
        [SerializeField] private float criticalThreshold = 0.72f;

        [Range(0.01f, 1f)]
        [SerializeField] private float failureThreshold = 1f;

        [Header("Presentation Beats")]
        [Min(0.01f)]
        [SerializeField] private float hitFlashSeconds = 0.42f;

        [Min(0.01f)]
        [SerializeField] private float cleansePulseSeconds = 0.38f;

        [Header("Runtime Mirrors")]
        [SerializeField] private float debugContamination01;
        [SerializeField] private ContaminationState debugState;

        private float _contamination01;
        private float _hitFlashRemaining;
        private float _cleansePulseRemaining;
        private float _dodgeSafeFramesRemaining;
        private float _dodgeSafeFramesTotal;
        private bool _bossMercyActive;
        private float _metaDamageMultiplier = 1f;
        private float _pactIncomingMultiplier = 1f;
        private float _pactCleanseMultiplier = 1f;

        public void SetMetaDamageMultiplier(float multiplier)
        {
            _metaDamageMultiplier = Mathf.Clamp(multiplier, 0.4f, 2f);
        }

        public void SetPactContaminationModifiers(float incomingMultiplier, float cleanseMultiplier)
        {
            _pactIncomingMultiplier = Mathf.Clamp(incomingMultiplier, 0.5f, 2.5f);
            _pactCleanseMultiplier = Mathf.Clamp(cleanseMultiplier, 0.5f, 2.5f);
        }

        public float Value01 => Mathf.Clamp01(_contamination01);
        public bool IsBossMercyActive => _bossMercyActive;
        public bool IsInMercyZone => _bossMercyActive && Value01 >= 0.80f;
        public bool IsInDodgeSafeFrames => _dodgeSafeFramesRemaining > 0.001f;
        public float DodgeSafeFrames01 => _dodgeSafeFramesTotal > 0.001f
            ? Mathf.Clamp01(_dodgeSafeFramesRemaining / _dodgeSafeFramesTotal)
            : 0f;
        public ContaminationState State => GetStateFor(
            Value01,
            taintedThreshold,
            corruptedThreshold,
            criticalThreshold,
            failureThreshold);
        public bool HasFailed => State == ContaminationState.Contaminated;
        public float HitFlash01 => Mathf.Clamp01(
            _hitFlashRemaining / Mathf.Max(hitFlashSeconds, 0.01f));
        public float CleansePulse01 => Mathf.Clamp01(
            _cleansePulseRemaining /
            Mathf.Max(cleansePulseSeconds, 0.01f));
        public float RecoveryCleanseAmount =>
            recoveryCleanseAmount * recoveryCleanseRewardMultiplier;

        public void Configure(
            float mergedGain = 0.18f,
            float splitGain = 0.23f,
            float neutralCleanse = 0.04f,
            float recoveryCleanse = 0.24f,
            float taintedAt = 0.12f,
            float corruptedAt = 0.38f,
            float criticalAt = 0.72f,
            float failedAt = 1f)
        {
            mergedHitGain = Mathf.Clamp01(mergedGain);
            splitHitGain = Mathf.Clamp01(splitGain);
            neutralCleanseAmount = Mathf.Clamp01(neutralCleanse);
            recoveryCleanseAmount = Mathf.Clamp01(recoveryCleanse);
            SetThresholds(
                taintedAt,
                corruptedAt,
                criticalAt,
                failedAt);
            UpdateDiagnostics();
        }

        public bool IsShielded { get; set; }

        /// <summary>
        /// Part 3 Step 8 (The Mercy): When active during World Boss fights, the player's
        /// last 20% health (contamination >= 0.80) counts double so clutch survivals feel epic!
        /// </summary>
        public void SetBossMercyActive(bool active)
        {
            _bossMercyActive = active;
        }

        public void GrantDodgeSafeFrames(float durationSeconds)
        {
            float safeDur = Mathf.Max(0f, durationSeconds);
            if (safeDur <= _dodgeSafeFramesRemaining)
                return;

            _dodgeSafeFramesRemaining = safeDur;
            _dodgeSafeFramesTotal = safeDur;
        }

        public float ApplyArcHunterHit(bool splitEndpointHit)
        {
            float gain = splitEndpointHit
                ? splitHitGain
                : mergedHitGain;
            return ApplyMinorContaminationHit(gain);
        }

        public float ApplyMinorContaminationHit(float gain)
        {
            if (IsShielded || IsInDodgeSafeFrames)
                return Value01;

            float safeGain = Mathf.Clamp01(gain * _metaDamageMultiplier * _pactIncomingMultiplier);
            if (safeGain <= 0f)
                return Value01;

            _contamination01 = _bossMercyActive
                ? CalculateAfterGainWithMercy(_contamination01, safeGain)
                : CalculateAfterGain(_contamination01, safeGain);
            _hitFlashRemaining = hitFlashSeconds;
            _cleansePulseRemaining = 0f;
            UpdateDiagnostics();
            ContaminationHitApplied?.Invoke(safeGain, Value01, State);
            return Value01;
        }

        public float ApplyNeutralCleanse()
        {
            return ApplyCleanse(neutralCleanseAmount * _pactCleanseMultiplier);
        }

        public float ApplyRecoveryCleanse()
        {
            return ApplyCleanse(
                RecoveryCleanseAmount * _pactCleanseMultiplier,
                guaranteeTierDrop: true);
        }

        /// <summary>
        /// Continuous gentle purification from WarmPatch (heated window defroster) boil-off.
        /// </summary>
        public float ApplyThermalCleanse(float amount)
        {
            if (amount <= 0f || _contamination01 <= 0f || HasFailed)
                return Value01;

            _contamination01 = Mathf.Clamp01(_contamination01 - amount);
            _cleansePulseRemaining = Mathf.Max(_cleansePulseRemaining, cleansePulseSeconds * 0.35f);
            UpdateDiagnostics();
            return Value01;
        }

        public void ResetRuntimeRewardTuning()
        {
            recoveryCleanseRewardMultiplier = 1f;
        }

        public void ApplyPurifyingResonanceReward(
            float cleanseMultiplier = 1.15f)
        {
            recoveryCleanseRewardMultiplier = Mathf.Clamp(
                Mathf.Max(1f, cleanseMultiplier),
                0.5f,
                1.5f);
        }

        public void ConfigurePresentationBeats(
            float hitFlashDuration = 0.18f,
            float cleansePulseDuration = 0.38f)
        {
            hitFlashSeconds = Mathf.Max(0.01f, hitFlashDuration);
            cleansePulseSeconds = Mathf.Max(0.01f, cleansePulseDuration);
        }

        /// <summary>
        /// Cleanses contamination back to 0% without erasing mid-run reward tuning
        /// (such as PurifyingResonance). Use on Boss Victory and Checkpoint Retry.
        /// </summary>
        public void ClearContamination()
        {
            _contamination01 = 0f;
            _hitFlashRemaining = 0f;
            _cleansePulseRemaining = cleansePulseSeconds;
            UpdateDiagnostics();
        }

        public void ResetForNewRun()
        {
            ResetRuntimeRewardTuning();
            _pactIncomingMultiplier = 1f;
            _pactCleanseMultiplier = 1f;
            _contamination01 = 0f;
            _hitFlashRemaining = 0f;
            _cleansePulseRemaining = 0f;
            _dodgeSafeFramesRemaining = 0f;
            _dodgeSafeFramesTotal = 0f;
            IsShielded = false;
            _bossMercyActive = false;
            UpdateDiagnostics();
        }

        public static float CalculateAfterGain(
            float current,
            float gain)
        {
            return Mathf.Clamp01(
                Mathf.Clamp01(current) + Mathf.Max(0f, gain));
        }

        /// <summary>
        /// Part 3 Step 8 (The Mercy): Any incoming damage pushing into or inside the
        /// final 20% health zone (contamination >= 0.80) is halved, making the last
        /// 20% health effectively worth 2x.
        /// </summary>
        public static float CalculateAfterGainWithMercy(
            float current,
            float gain,
            float mercyThreshold = 0.80f,
            float mercyScale = 0.50f)
        {
            float c = Mathf.Clamp01(current);
            float g = Mathf.Max(0f, gain);
            float thresh = Mathf.Clamp(mercyThreshold, 0.50f, 0.99f);
            float scale = Mathf.Clamp(mercyScale, 0.10f, 1.0f);

            if (c >= thresh)
                return Mathf.Clamp01(c + g * scale);

            float roomBeforeMercy = thresh - c;
            if (g <= roomBeforeMercy)
                return Mathf.Clamp01(c + g);

            float overflow = g - roomBeforeMercy;
            return Mathf.Clamp01(thresh + overflow * scale);
        }

        public static float CalculateAfterCleanse(
            float current,
            float cleanse)
        {
            return Mathf.Clamp01(
                Mathf.Clamp01(current) - Mathf.Max(0f, cleanse));
        }

        public static ContaminationState GetStateFor(
            float contamination,
            float taintedAt,
            float corruptedAt,
            float criticalAt,
            float failedAt)
        {
            float value = Mathf.Clamp01(contamination);
            float tainted = Mathf.Clamp01(taintedAt);
            float corrupted = Mathf.Clamp(
                corruptedAt,
                tainted,
                1f);
            float critical = Mathf.Clamp(
                criticalAt,
                corrupted,
                1f);
            float failed = Mathf.Clamp(
                failedAt,
                critical,
                1f);

            if (value + 0.0001f >= failed)
                return ContaminationState.Contaminated;
            if (value + 0.0001f >= critical)
                return ContaminationState.Critical;
            if (value + 0.0001f >= corrupted)
                return ContaminationState.Corrupted;
            if (value + 0.0001f >= tainted)
                return ContaminationState.Tainted;
            return ContaminationState.Clean;
        }

        private void Update()
        {
            // These are presentation-only timers. Keep them independent from
            // reward/pause timeScale changes so a hit or cleanse pulse cannot
            // get visually stuck behind a frozen gameplay state.
            float deltaTime = Time.unscaledDeltaTime;
            _hitFlashRemaining = Mathf.Max(
                0f,
                _hitFlashRemaining - deltaTime);
            _cleansePulseRemaining = Mathf.Max(
                0f,
                _cleansePulseRemaining - deltaTime);
            _dodgeSafeFramesRemaining = Mathf.Max(
                0f,
                _dodgeSafeFramesRemaining - Time.deltaTime);
            UpdateDiagnostics();
        }

        private float ApplyCleanse(
            float amount,
            bool guaranteeTierDrop = false)
        {
            float previous = _contamination01;
            ContaminationState previousState = State;

            _contamination01 = CalculateAfterCleanse(
                _contamination01,
                amount);

            if (guaranteeTierDrop &&
                previousState != ContaminationState.Clean)
            {
                float tierTarget = GetTierDropTarget(previousState);
                _contamination01 = Mathf.Min(
                    _contamination01,
                    tierTarget);
            }

            if (_contamination01 + 0.0001f < previous)
            {
                _cleansePulseRemaining = cleansePulseSeconds;
                _hitFlashRemaining = 0f;
            }

            UpdateDiagnostics();
            return Value01;
        }

        private float GetTierDropTarget(ContaminationState previousState)
        {
            const float epsilon = 0.01f;

            return previousState switch
            {
                ContaminationState.Contaminated =>
                    Mathf.Max(0f, failureThreshold - epsilon),
                ContaminationState.Critical =>
                    Mathf.Max(0f, criticalThreshold - epsilon),
                ContaminationState.Corrupted =>
                    Mathf.Max(0f, corruptedThreshold - epsilon),
                ContaminationState.Tainted =>
                    Mathf.Max(0f, taintedThreshold - epsilon),
                _ => 0f
            };
        }

        private void SetThresholds(
            float taintedAt,
            float corruptedAt,
            float criticalAt,
            float failedAt)
        {
            taintedThreshold = Mathf.Clamp01(taintedAt);
            corruptedThreshold = Mathf.Clamp(
                corruptedAt,
                taintedThreshold,
                1f);
            criticalThreshold = Mathf.Clamp(
                criticalAt,
                corruptedThreshold,
                1f);
            failureThreshold = Mathf.Clamp(
                failedAt,
                criticalThreshold,
                1f);
        }

        private void UpdateDiagnostics()
        {
            debugContamination01 = Value01;
            debugState = State;
        }

        private void OnValidate()
        {
            mergedHitGain = Mathf.Clamp01(mergedHitGain);
            splitHitGain = Mathf.Clamp01(splitHitGain);
            neutralCleanseAmount = Mathf.Clamp01(neutralCleanseAmount);
            recoveryCleanseAmount = Mathf.Clamp01(recoveryCleanseAmount);
            recoveryCleanseRewardMultiplier = Mathf.Clamp(
                recoveryCleanseRewardMultiplier,
                0.5f,
                1.5f);
            SetThresholds(
                taintedThreshold,
                corruptedThreshold,
                criticalThreshold,
                failureThreshold);
            hitFlashSeconds = Mathf.Max(0.01f, hitFlashSeconds);
            cleansePulseSeconds = Mathf.Max(0.01f, cleansePulseSeconds);
        }
    }
}
