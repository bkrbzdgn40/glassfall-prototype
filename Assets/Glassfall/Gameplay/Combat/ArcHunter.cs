using Glassfall.Gameplay.Link;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class ArcHunter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SplitLinkSystem linkSystem;

        [Header("Movement")]
        [Min(0f)]
        [SerializeField] private float moveSpeed = 2f;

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

        public float InteractionRadius => interactionRadius;
        public float Health01 => maxHealth <= 0f
            ? 0f
            : Mathf.Clamp01(_health / maxHealth);
        public bool IsTakingLinkDamage => _takingLinkDamage;
        public float Conductivity01 => _conductivity01;
        public bool IsConductive => _conductivity01 > 0.001f;
        public bool IsDefeated => _defeated;

        public void Configure(SplitLinkSystem source)
        {
            linkSystem = source;
        }

        private void Awake()
        {
            if (linkSystem == null)
                linkSystem = FindFirstObjectByType<SplitLinkSystem>();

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

            transform.position = Vector2.MoveTowards(
                transform.position,
                targetPosition,
                moveSpeed * Time.deltaTime);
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
            maxHealth = Mathf.Max(0.1f, maxHealth);
            interactionRadius = Mathf.Max(0.05f, interactionRadius);
            combinedMassReward = Mathf.Max(0f, combinedMassReward);
        }
    }
}
