using System.Collections.Generic;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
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

        [Header("Warm Patch Evaporation & Thermal Cleanse")]
        [Min(0f)] [SerializeField] private float warmEvaporatePerSecond = 0.55f;
        [Min(0f)] [SerializeField] private float warmMassEvaporatePerSecond = 0.75f;
        [Min(1f)] [SerializeField] private float warmMinMassFloor = 6.5f;
        [Min(0f)] [SerializeField] private float warmContaminationCleansePerSecond = 0.085f;
        [SerializeField] private WetnessField wetnessField;
        [SerializeField] private ContaminationSystem contaminationSystem;

        private static readonly int ActiveBoostId = Shader.PropertyToID("_ActiveBoost");

        private readonly List<DropletController> _insideDroplets = new List<DropletController>(4);
        private BoxCollider2D _trigger;
        private Material _reactiveMaterial;
        private float _activeIntensity01;

        public SurfaceType SurfaceType => surfaceType;
        public bool HasDropletInside => _insideDroplets.Count > 0;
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
                        return new SurfaceModifiers(1.10f, 1.12f, 0.92f, 1.05f);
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

        public void BindContaminationSystem(ContaminationSystem contamination)
        {
            contaminationSystem = contamination;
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
            PruneNullDroplets();
            float target = _insideDroplets.Count > 0 ? 1f : 0f;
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
            DropletController droplet = other != null ? other.GetComponentInParent<DropletController>() : null;
            if (droplet != null && !_insideDroplets.Contains(droplet))
                _insideDroplets.Add(droplet);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            DropletController droplet = other != null ? other.GetComponentInParent<DropletController>() : null;
            if (droplet != null)
                _insideDroplets.Remove(droplet);
        }

        private void FixedUpdate()
        {
            if (surfaceType != SurfaceType.WarmPatch)
                return;

            float dt = Time.fixedDeltaTime;

            if (warmEvaporatePerSecond > 0f)
            {
                if (wetnessField == null)
                    wetnessField = FindAnyObjectByType<WetnessField>();
                if (wetnessField != null && _trigger != null)
                {
                    Bounds b = _trigger.bounds;
                    float radius = Mathf.Max(b.extents.x, b.extents.y);
                    wetnessField.EvaporateWorld(
                        b.center,
                        radius,
                        warmEvaporatePerSecond * dt);
                }
            }

            PruneNullDroplets();
            if (_insideDroplets.Count == 0)
                return;

            // Real risk-reward thermal effect:
            // Slowly steams off excess mass (above safe floor) while boiling away contamination!
            if (warmMassEvaporatePerSecond > 0f)
            {
                float baseMassLoss = warmMassEvaporatePerSecond * dt;
                for (int i = 0; i < _insideDroplets.Count; i++)
                {
                    DropletController drop = _insideDroplets[i];
                    if (drop == null || drop.CurrentMass <= warmMinMassFloor)
                        continue;
                    float massLoss = baseMassLoss * drop.LiquidWarmEvaporationMultiplier;
                    float nextMass = Mathf.Max(warmMinMassFloor, drop.CurrentMass - massLoss);
                    drop.SetMass(nextMass);
                }
            }

            if (warmContaminationCleansePerSecond > 0f)
            {
                if (contaminationSystem == null)
                    contaminationSystem = FindAnyObjectByType<ContaminationSystem>();
                contaminationSystem?.ApplyThermalCleanse(warmContaminationCleansePerSecond * dt);
            }
        }

        private void PruneNullDroplets()
        {
            for (int i = _insideDroplets.Count - 1; i >= 0; i--)
            {
                if (_insideDroplets[i] == null || !_insideDroplets[i].gameObject.activeInHierarchy)
                    _insideDroplets.RemoveAt(i);
            }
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
