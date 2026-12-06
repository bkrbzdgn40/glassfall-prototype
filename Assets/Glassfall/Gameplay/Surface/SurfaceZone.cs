using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Wetness;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    public enum SurfaceType
    {
        NormalGlass,
        DirtyGlass,
        HydrophobicLane,
        WarmPatch
    }

    public readonly struct SurfaceModifiers
    {
        public SurfaceModifiers(
            float acceleration,
            float speed,
            float drag,
            float response)
        {
            Acceleration = Mathf.Max(0f, acceleration);
            Speed = Mathf.Max(0f, speed);
            Drag = Mathf.Max(0f, drag);
            Response = Mathf.Max(0f, response);
        }

        public float Acceleration { get; }
        public float Speed { get; }
        public float Drag { get; }
        public float Response { get; }

        public static SurfaceModifiers Normal =>
            new SurfaceModifiers(1f, 1f, 1f, 1f);
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class SurfaceZone : MonoBehaviour
    {
        [SerializeField] private SurfaceType surfaceType = SurfaceType.DirtyGlass;

        [Header("Dirty Glass Modifiers")]
        [Min(0f)] [SerializeField] private float accelerationMultiplier = 0.8f;
        [Min(0f)] [SerializeField] private float speedMultiplier = 0.75f;
        [Min(0f)] [SerializeField] private float dragMultiplier = 1.35f;
        [Min(0f)] [SerializeField] private float responseMultiplier = 0.8f;

        [Header("Warm Patch Evaporation")]
        [Min(0f)] [SerializeField] private float warmEvaporatePerSecond = 0.42f;
        [SerializeField] private WetnessField wetnessField;

        private static readonly int ActiveBoostId = Shader.PropertyToID("_ActiveBoost");

        private BoxCollider2D _trigger;
        private Material _reactiveMaterial;
        private int _dropletsInside;
        private float _activeIntensity01;

        public SurfaceType SurfaceType => surfaceType;
        public bool HasDropletInside => _dropletsInside > 0;
        public float ActiveIntensity01 => _activeIntensity01;

        public SurfaceModifiers Modifiers
        {
            get
            {
                switch (surfaceType)
                {
                    case SurfaceType.NormalGlass:
                        return SurfaceModifiers.Normal;
                    case SurfaceType.HydrophobicLane:
                        return new SurfaceModifiers(1.25f, 1.32f, 0.52f, 1.20f);
                    case SurfaceType.WarmPatch:
                        return new SurfaceModifiers(1.05f, 1.08f, 1.0f, 1.0f);
                    default:
                        return new SurfaceModifiers(
                            accelerationMultiplier,
                            speedMultiplier,
                            dragMultiplier,
                            responseMultiplier);
                }
            }
        }

        public void ConfigureRuntimeSurface(
            SurfaceType type,
            Vector2 boxSize,
            WetnessField field = null)
        {
            surfaceType = type;
            wetnessField = field;
            ConfigureTrigger();
            if (_trigger != null)
                _trigger.size = new Vector2(Mathf.Max(0.2f, boxSize.x), Mathf.Max(0.2f, boxSize.y));
        }

        public void BindReactiveMaterial(Material material)
        {
            _reactiveMaterial = material;
            if (_reactiveMaterial != null && _reactiveMaterial.HasProperty(ActiveBoostId))
                _reactiveMaterial.SetFloat(ActiveBoostId, _activeIntensity01);
        }

        private void Awake()
        {
            ConfigureTrigger();
        }

        private void Update()
        {
            float target = _dropletsInside > 0 ? 1f : 0f;
            if (Mathf.Approximately(_activeIntensity01, target))
                return;

            _activeIntensity01 = Mathf.MoveTowards(
                _activeIntensity01,
                target,
                Time.deltaTime * 5.5f);
            if (_reactiveMaterial != null && _reactiveMaterial.HasProperty(ActiveBoostId))
                _reactiveMaterial.SetFloat(ActiveBoostId, _activeIntensity01);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != null && other.GetComponentInParent<DropletController>() != null)
                _dropletsInside++;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other != null && other.GetComponentInParent<DropletController>() != null)
                _dropletsInside = Mathf.Max(0, _dropletsInside - 1);
        }

        private void FixedUpdate()
        {
            if (surfaceType != SurfaceType.WarmPatch || warmEvaporatePerSecond <= 0f)
                return;

            if (wetnessField == null)
                wetnessField = FindAnyObjectByType<WetnessField>();
            if (wetnessField == null || _trigger == null)
                return;

            Bounds b = _trigger.bounds;
            float radius = Mathf.Max(b.extents.x, b.extents.y);
            wetnessField.EvaporateWorld(
                b.center,
                radius,
                warmEvaporatePerSecond * Time.fixedDeltaTime);
        }

        private void Reset()
        {
            ConfigureTrigger();
        }

        private void OnValidate()
        {
            accelerationMultiplier = Mathf.Max(0f, accelerationMultiplier);
            speedMultiplier = Mathf.Max(0f, speedMultiplier);
            dragMultiplier = Mathf.Max(0f, dragMultiplier);
            responseMultiplier = Mathf.Max(0f, responseMultiplier);
            ConfigureTrigger();
        }

        private void ConfigureTrigger()
        {
            if (_trigger == null)
                _trigger = GetComponent<BoxCollider2D>();

            if (_trigger != null)
                _trigger.isTrigger = true;
        }
    }
}
