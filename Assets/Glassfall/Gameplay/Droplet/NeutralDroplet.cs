using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class NeutralDroplet : MonoBehaviour
    {
        private const float MinimumValue = 0.01f;

        [Header("Gameplay")]
        [Min(MinimumValue)]
        [SerializeField] private float mass = 1f;

        [Header("Visual Size Hint")]
        [Min(MinimumValue)]
        [SerializeField] private float baseRadius = 0.45f;

        [Min(MinimumValue)]
        [SerializeField] private float referenceMass = 10f;

        private CircleCollider2D _trigger;
        private bool _consumed;

        public float Mass => Mathf.Max(mass, MinimumValue);

        public float VisualRadius =>
            Mathf.Max(baseRadius, MinimumValue) *
            Mathf.Sqrt(
                Mass /
                Mathf.Max(referenceMass, MinimumValue));

        public bool IsConsumed => _consumed;

        private void Awake()
        {
            mass = Mathf.Max(mass, MinimumValue);
            ConfigureTrigger();
        }

        private void Reset()
        {
            ConfigureTrigger();
        }

        private void OnValidate()
        {
            mass = Mathf.Max(mass, MinimumValue);
            baseRadius = Mathf.Max(baseRadius, MinimumValue);
            referenceMass = Mathf.Max(referenceMass, MinimumValue);
            ConfigureTrigger();
        }

        public bool TryConsume(out float consumedMass)
        {
            if (_consumed)
            {
                consumedMass = 0f;
                return false;
            }

            _consumed = true;
            consumedMass = Mass;

            if (_trigger == null)
                _trigger = GetComponent<CircleCollider2D>();

            if (_trigger != null)
                _trigger.enabled = false;

            return true;
        }

        private void ConfigureTrigger()
        {
            if (_trigger == null)
                _trigger = GetComponent<CircleCollider2D>();

            if (_trigger != null)
                _trigger.isTrigger = true;
        }
    }
}
