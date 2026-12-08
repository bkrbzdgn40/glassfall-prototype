using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Wetness;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    public readonly struct SnapMergeBurstEvent
    {
        public SnapMergeBurstEvent(
            Vector2 position,
            float radius,
            float intensity01,
            int hitCount,
            bool isTidalRecoil)
        {
            Position = position;
            Radius = radius;
            Intensity01 = intensity01;
            HitCount = hitCount;
            IsTidalRecoil = isTidalRecoil;
        }

        public Vector2 Position { get; }
        public float Radius { get; }
        public float Intensity01 { get; }
        public int HitCount { get; }
        public bool IsTidalRecoil { get; }
    }

    [DisallowMultipleComponent]
    public sealed class SnapMergeBurstSystem : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DropletSplitSystem splitSystem;
        [SerializeField] private SplitLinkCombat combat;
        [SerializeField] private WetnessField wetnessField;

        [Header("Snap-Merge Tuning")]
        [Min(0f)]
        [SerializeField] private float minimumClosingSpeed = 1.25f;

        [Min(0.1f)]
        [SerializeField] private float fullClosingSpeed = 6.2f;

        [Min(0.2f)]
        [SerializeField] private float baseBurstRadius = 1.85f;

        [Min(0f)]
        [SerializeField] private float minimumBurstDamage = 2.4f;

        [Min(0f)]
        [SerializeField] private float maximumBurstDamage = 5.4f;

        [Min(0f)]
        [SerializeField] private float basePushDistance = 0.72f;

        [Header("Runtime Rewards")]
        private float _hydroSnapRadiusMultiplier = 1f;
        private float _hydroSnapPushMultiplier = 1f;
        private bool _tidalRecoilEnabled;
        private float _metaDamageMultiplier = 1f;
        private float _metaRadiusMultiplier = 1f;

        public event Action<SnapMergeBurstEvent> BurstTriggered;

        public bool SuppressKnockbackPush { get; set; }
        public bool HydroSnapEnabled => _hydroSnapRadiusMultiplier > 1.001f;
        public bool TidalRecoilEnabled => _tidalRecoilEnabled;

        public void Configure(
            DropletSplitSystem playerSplit,
            SplitLinkCombat linkCombat,
            WetnessField field)
        {
            Unsubscribe();
            splitSystem = playerSplit;
            combat = linkCombat;
            wetnessField = field;
            Subscribe();
        }

        public void ResetRuntimeRewardTuning()
        {
            _hydroSnapRadiusMultiplier = 1f;
            _hydroSnapPushMultiplier = 1f;
            _tidalRecoilEnabled = false;
        }

        public void ApplyHydroSnapReward(
            float radiusMultiplier = 1.45f,
            float pushMultiplier = 1.65f)
        {
            _hydroSnapRadiusMultiplier = Mathf.Max(1f, radiusMultiplier);
            _hydroSnapPushMultiplier = Mathf.Max(1f, pushMultiplier);
        }

        public void ApplyTidalRecoilReward()
        {
            _tidalRecoilEnabled = true;
        }

        public void SetMetaShockwaveModifiers(float damageMultiplier, float radiusMultiplier)
        {
            _metaDamageMultiplier = Mathf.Clamp(damageMultiplier, 0.5f, 3f);
            _metaRadiusMultiplier = Mathf.Clamp(radiusMultiplier, 0.5f, 2.5f);
        }

        private void Awake()
        {
            ResolveReferences();
            ResetRuntimeRewardTuning();
        }

        private void OnEnable()
        {
            ResolveReferences();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void ResolveReferences()
        {
            if (splitSystem == null)
                splitSystem = FindAnyObjectByType<DropletSplitSystem>();
            if (combat == null)
                combat = FindAnyObjectByType<SplitLinkCombat>();
            if (wetnessField == null)
                wetnessField = FindAnyObjectByType<WetnessField>();
        }

        private void Subscribe()
        {
            if (splitSystem == null)
                return;

            splitSystem.ReMergePerformed -= HandleReMerge;
            splitSystem.ReMergePerformed += HandleReMerge;
            splitSystem.SplitPerformed -= HandleSplit;
            splitSystem.SplitPerformed += HandleSplit;
        }

        private void Unsubscribe()
        {
            if (splitSystem == null)
                return;

            splitSystem.ReMergePerformed -= HandleReMerge;
            splitSystem.SplitPerformed -= HandleSplit;
        }

        private void HandleReMerge(ReMergeResult result)
        {
            if (result.ClosingSpeed < minimumClosingSpeed)
                return;

            ResolveReferences();
            float intensity01 = Mathf.InverseLerp(
                minimumClosingSpeed,
                Mathf.Max(minimumClosingSpeed + 0.1f, fullClosingSpeed),
                result.ClosingSpeed);

            float massBonus = Mathf.Clamp(result.CombinedMass * 0.025f, 0f, 0.75f);
            float radius = (baseBurstRadius + massBonus) * _hydroSnapRadiusMultiplier * _metaRadiusMultiplier;
            float capacitorBonus = combat != null && combat.CapacitorEnabled
                ? 1f + Mathf.Clamp01(combat.CapacitorCharge01) * 0.60f
                : 1f;
            float damage = Mathf.Lerp(minimumBurstDamage, maximumBurstDamage, intensity01) * capacitorBonus * _metaDamageMultiplier;
            float push = SuppressKnockbackPush
                ? 0f
                : basePushDistance * Mathf.Lerp(0.8f, 1.35f, intensity01) * _hydroSnapPushMultiplier;

            wetnessField?.DepositWorld(
                result.MergePosition,
                radius * 0.92f,
                Mathf.Lerp(0.45f, 0.88f, intensity01));

            int hits = combat != null
                ? combat.ApplyBurstInRadius(result.MergePosition, radius, damage, push)
                : 0;

            BurstTriggered?.Invoke(new SnapMergeBurstEvent(
                result.MergePosition,
                radius,
                intensity01,
                hits,
                isTidalRecoil: false));
        }

        private void HandleSplit(SplitResult result)
        {
            if (!_tidalRecoilEnabled)
                return;

            ResolveReferences();
            const float recoilRadius = 2.15f;
            const float recoilDamage = 1.65f;
            const float recoilPush = 1.15f;

            wetnessField?.DepositWorld(result.SplitPosition, recoilRadius * 0.8f, 0.50f);

            int hits = combat != null
                ? combat.ApplyBurstInRadius(
                    result.SplitPosition,
                    recoilRadius,
                    recoilDamage,
                    recoilPush)
                : 0;

            BurstTriggered?.Invoke(new SnapMergeBurstEvent(
                result.SplitPosition,
                recoilRadius,
                0.65f,
                hits,
                isTidalRecoil: true));
        }
    }
}
