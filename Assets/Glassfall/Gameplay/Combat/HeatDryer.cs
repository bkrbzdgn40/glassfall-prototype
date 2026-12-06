using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class HeatDryer : MonoBehaviour, ISplitLinkTarget
    {
        private const int RingSegments = 32;

        [SerializeField] private float maxHealth = 7.0f;
        [SerializeField] private float moveSpeed = 1.35f;
        [SerializeField] private float interactionRadius = 0.40f;
        [SerializeField] private float dryRadius = 1.65f;
        [SerializeField] private float evaporatePerSecond = 0.85f;
        [SerializeField] private float massReward = 1.0f;

        private SplitLinkSystem _linkSystem;
        private WetnessField _wetnessField;
        private Collider2D _playableBounds;
        private LineRenderer _coreRing;
        private LineRenderer _heatAuraRing;
        private Material _ringMaterial;
        private PixelEnemySpriteVisual _spriteVisual;
        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private float _nextSparkTime;
        private bool _enteredPlayableBounds = true;

        public event Action<HeatDryer> Defeated;

        public Vector2 Position => transform.position;
        public float InteractionRadius => interactionRadius;
        public bool IsDefeated => _defeated;
        public bool IsActiveTarget => !_defeated && isActiveAndEnabled && gameObject.activeInHierarchy;

        public void Configure(
            SplitLinkSystem linkSystem,
            WetnessField wetnessField,
            Collider2D bounds)
        {
            _linkSystem = linkSystem;
            _wetnessField = wetnessField;
            _playableBounds = bounds;
            _health = maxHealth;
            _defeated = false;
            _enteredPlayableBounds = IsInsidePlayableBounds(transform.position);
            EnsureVisuals();
        }

        private void Awake()
        {
            _health = maxHealth;
            EnsureVisuals();
        }

        private void OnDestroy()
        {
            if (_ringMaterial != null)
            {
                Destroy(_ringMaterial);
                _ringMaterial = null;
            }
        }

        private void FixedUpdate()
        {
            if (_defeated)
                return;

            // Continuously evaporate player's wet trails underneath the HeatDryer.
            _wetnessField?.EvaporateWorld(
                transform.position,
                dryRadius,
                evaporatePerSecond * Time.fixedDeltaTime);
        }

        private void Update()
        {
            if (_defeated)
                return;

            Vector2 current = transform.position;
            if (!_enteredPlayableBounds && IsInsidePlayableBounds(current))
                _enteredPlayableBounds = true;

            Vector2 moveDir;
            float speedMult = 1f;
            bool farFromPlayer = false;
            Vector2 toPlayerDir = Vector2.zero;
            if (_linkSystem != null && _linkSystem.SplitSystem != null &&
                _linkSystem.SplitSystem.PrimaryTransform != null)
            {
                Vector2 toPlayer = (Vector2)_linkSystem.SplitSystem.PrimaryTransform.position - current;
                float dist = toPlayer.magnitude;
                farFromPlayer = dist > 7.5f;
                if (dist > 0.001f)
                    toPlayerDir = toPlayer / dist;
            }

            if (!_enteredPlayableBounds || farFromPlayer)
            {
                moveDir = toPlayerDir.sqrMagnitude > 0.001f
                    ? toPlayerDir
                    : (_playableBounds != null
                        ? ((Vector2)_playableBounds.bounds.center - current).normalized
                        : Vector2.zero);
                speedMult = !_enteredPlayableBounds ? 1.55f : 1.45f;
            }
            else
            {
                moveDir = ChooseWettestDirection(current);
            }

            Vector2 next = current + moveDir * (moveSpeed * speedMult * Time.deltaTime);
            transform.position = _enteredPlayableBounds ? Constrain(next) : next;

            UpdateVisuals();
        }

        public void SetConductivity(float value)
        {
            _conductivity01 = _defeated ? 0f : Mathf.Clamp01(value);
        }

        public void SetTakingLinkDamage(bool value)
        {
            _takingLinkDamage = !_defeated && value;
        }

        public void ApplyLinkDamage(float amount)
        {
            if (_defeated || amount <= 0f)
                return;

            _health = Mathf.Max(0f, _health - amount);
            if (_health <= 0f)
                Defeat();
        }

        public void ApplyBurstDamage(float amount, Vector2 displacement)
        {
            if (_defeated)
                return;

            CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                transform.position,
                new Color(1.55f, 0.85f, 0.30f, 1f),
                6,
                1.15f);

            if (displacement.sqrMagnitude > 0.0001f)
                transform.position = Constrain((Vector2)transform.position + displacement);

            if (amount > 0f)
                ApplyLinkDamage(amount);
        }

        private void Defeat()
        {
            _defeated = true;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            vfx?.PlayEnemyShatter(
                transform.position,
                new Color(1.55f, 0.55f, 0.16f, 1f),
                new Color(1.65f, 1.25f, 0.45f, 1f),
                scale: 1.12f,
                isBoss: false);
            if (_linkSystem != null && _linkSystem.SplitSystem != null)
            {
                vfx?.PlayMassOrbsToTarget(
                    transform.position,
                    _linkSystem.SplitSystem.PrimaryTransform,
                    4);
            }
            _linkSystem?.TryAddCombinedMassReward(massReward);
            Defeated?.Invoke(this);
            gameObject.SetActive(false);
        }

        private Vector2 ChooseWettestDirection(Vector2 current)
        {
            Vector2 fallback = Vector2.zero;
            if (_linkSystem != null && _linkSystem.SplitSystem != null &&
                _linkSystem.SplitSystem.PrimaryTransform != null)
            {
                Vector2 toPlayer = (Vector2)_linkSystem.SplitSystem.PrimaryTransform.position - current;
                if (toPlayer.sqrMagnitude > 0.001f)
                    fallback = toPlayer.normalized;
            }

            if (_wetnessField == null)
                return fallback;

            // Probe 8 directions to hunt down the player's wettest trails and dry them out.
            Vector2 bestDir = fallback;
            float bestWet = 0.08f;
            const float probeDist = 2.0f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float sample = _wetnessField.SampleWorld(current + dir * probeDist);
                if (sample > bestWet)
                {
                    bestWet = sample;
                    bestDir = dir;
                }
            }

            return bestDir;
        }

        private bool IsInsidePlayableBounds(Vector2 pos)
        {
            if (_playableBounds == null)
                return true;

            Bounds b = _playableBounds.bounds;
            float margin = interactionRadius + 0.20f;
            return pos.x >= b.min.x + margin &&
                   pos.x <= b.max.x - margin &&
                   pos.y >= b.min.y + margin &&
                   pos.y <= b.max.y - margin;
        }

        private Vector2 Constrain(Vector2 pos)
        {
            if (_playableBounds == null)
                return pos;

            Bounds b = _playableBounds.bounds;
            float margin = interactionRadius + 0.20f;
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin),
                Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin));
        }

        private void EnsureVisuals()
        {
            if (_spriteVisual == null)
            {
                _spriteVisual = GetComponent<PixelEnemySpriteVisual>();
                if (_spriteVisual == null)
                    _spriteVisual = gameObject.AddComponent<PixelEnemySpriteVisual>();
                _spriteVisual.Configure(PixelEnemyArchetype.HeatDryer, 1.18f);
            }

            if (_coreRing != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _ringMaterial = new Material(shader) { name = "HeatDryer_RingMat" };

            _coreRing = gameObject.AddComponent<LineRenderer>();
            ConfigureRing(_coreRing, interactionRadius, 0.11f, 5);
            _coreRing.enabled = false;

            GameObject auraObj = new GameObject("HeatAuraRing");
            auraObj.transform.SetParent(transform, false);
            _heatAuraRing = auraObj.AddComponent<LineRenderer>();
            ConfigureRing(_heatAuraRing, dryRadius, 0.045f, 3);
        }

        private void ConfigureRing(LineRenderer lr, float radius, float width, int sortingOrder)
        {
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = RingSegments;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sortingOrder = sortingOrder;
            if (_ringMaterial != null)
                lr.sharedMaterial = _ringMaterial;

            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / RingSegments;
                lr.SetPosition(
                    i,
                    new Vector3(
                        Mathf.Cos(angle) * radius,
                        Mathf.Sin(angle) * radius,
                        0f));
            }
        }

        private void UpdateVisuals()
        {
            if (_coreRing == null || _heatAuraRing == null)
                return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6.5f);
            float hp01 = Mathf.Clamp01(_health / Mathf.Max(maxHealth, 0.01f));

            Color core = new Color(1.45f, 0.55f, 0.15f, Mathf.Lerp(0.55f, 1f, hp01));
            if (_takingLinkDamage)
                core = Color.Lerp(core, new Color(1.4f, 1.5f, 1.5f, 1f), 0.65f);
            else if (_conductivity01 > 0.05f)
                core = Color.Lerp(core, new Color(0.5f, 1.3f, 1.5f, 1f), _conductivity01 * 0.45f);

            if (_takingLinkDamage && Time.time >= _nextSparkTime)
            {
                _nextSparkTime = Time.time + 0.08f;
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    transform.position,
                    new Color(1.55f, 0.78f, 0.25f, 1f),
                    2,
                    0.95f);
            }

            _coreRing.startColor = core;
            _coreRing.endColor = core;

            if (_spriteVisual != null)
                _spriteVisual.SetCombatEmphasis(false, _takingLinkDamage);

            Color aura = new Color(1.25f, 0.42f, 0.10f, 0.20f + pulse * 0.14f);
            _heatAuraRing.startColor = aura;
            _heatAuraRing.endColor = aura;
            float auraScale = 0.94f + pulse * 0.08f;
            _heatAuraRing.transform.localScale = new Vector3(auraScale, auraScale, 1f);
        }
    }
}
