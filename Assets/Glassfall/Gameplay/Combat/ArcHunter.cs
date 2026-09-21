using System;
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
    public sealed class ArcHunter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SplitLinkSystem linkSystem;
        [SerializeField] private WetnessField wetnessField;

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

        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private int _strafeDirection = 1;

        public float InteractionRadius => interactionRadius;
        public float Health01 => maxHealth <= 0f
            ? 0f
            : Mathf.Clamp01(_health / maxHealth);
        public bool IsTakingLinkDamage => _takingLinkDamage;
        public float Conductivity01 => _conductivity01;
        public bool IsConductive => _conductivity01 > 0.001f;
        public bool IsDefeated => _defeated;
        public ArcHunterMovementMode MovementMode => movementMode;

        public void Configure(SplitLinkSystem source)
        {
            linkSystem = source;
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

            _health = maxHealth;
            UpdateDiagnostics();
        }

        private void Update()
        {
            if (_defeated || linkSystem == null)
                return;

            if (!linkSystem.TryGetNearestActiveDropletPosition(
                    transform.position,
                    out Vector2 targetPosition))
            {
                return;
            }

            Vector2 currentPosition = transform.position;
            if (movementMode == ArcHunterMovementMode.Chase)
            {
                transform.position = Vector2.MoveTowards(
                    currentPosition,
                    targetPosition,
                    moveSpeed * Time.deltaTime);
                return;
            }

            Vector2 direction = movementMode == ArcHunterMovementMode.Strafe
                ? ArcHunterMovement.CalculateStrafeDirection(
                    currentPosition,
                    targetPosition,
                    _strafeDirection,
                    strafeRadius)
                : ArcHunterMovement.CalculateWetRouteDirection(
                    currentPosition,
                    targetPosition,
                    wetnessField != null
                        ? wetnessField.SampleWorld
                        : null,
                    _strafeDirection,
                    wetRouteProbeDistance,
                    wetRouteBias);

            transform.position = currentPosition +
                direction * (moveSpeed * Time.deltaTime);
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

        public void ApplyLinkDamage(float amount)
        {
            if (_defeated || amount <= 0f)
                return;

            _health = Mathf.Max(0f, _health - amount);
            if (_health <= 0f)
                Defeat();

            UpdateDiagnostics();
        }

        public void ResetHunter()
        {
            _health = maxHealth;
            _defeated = false;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            movementMode = ArcHunterMovementMode.Chase;
            _strafeDirection = 1;
            UpdateDiagnostics();
        }

        private void Defeat()
        {
            if (_defeated)
                return;

            _defeated = true;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            linkSystem?.TryAddCombinedMassReward(combinedMassReward);
        }

        private void UpdateDiagnostics()
        {
            debugHealth = _health;
            debugTakingLinkDamage = _takingLinkDamage;
            debugConductivity01 = _conductivity01;
            debugDefeated = _defeated;
        }

        private void OnValidate()
        {
            moveSpeed = Mathf.Max(0f, moveSpeed);
            strafeRadius = Mathf.Max(0.1f, strafeRadius);
            wetRouteProbeDistance = Mathf.Max(0.1f, wetRouteProbeDistance);
            wetRouteBias = Mathf.Clamp01(wetRouteBias);
            maxHealth = Mathf.Max(0.1f, maxHealth);
            interactionRadius = Mathf.Max(0.05f, interactionRadius);
            combinedMassReward = Mathf.Max(0f, combinedMassReward);
        }
    }
}
