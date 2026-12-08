using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class SparkMite : MonoBehaviour, ISplitLinkTarget
    {
        [SerializeField] private float maxHealth = 1.8f;
        [SerializeField] private float moveSpeed = 1.85f;
        [SerializeField] private float interactionRadius = 0.22f;
        [SerializeField] private float massReward = 0.45f;
        [SerializeField] private float contactContamination = 0.055f;
        [SerializeField] private float contactCooldown = 1.85f;
        [SerializeField] private float spawnGraceSeconds = 1.15f;

        private SplitLinkSystem _linkSystem;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;
        private LineRenderer _ring;
        private PixelEnemySpriteVisual _spriteVisual;
        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private float _weavePhase;
        private float _nextContactTime;
        private float _spawnedAtTime;
        private float _nextSparkTime;
        private bool _enteredPlayableBounds = true;
        private float _eventSpeedMultiplier = 1f;
        private float _morphSlowMultiplier = 1f;
        private float _morphSlowRemaining;
        private Vector2 _eventWindVelocity;

        public float MorphSlowMultiplier => _morphSlowRemaining > 0.001f ? _morphSlowMultiplier : 1f;

        public event Action<SparkMite> Defeated;

        public Vector2 Position => transform.position;
        public float InteractionRadius => interactionRadius;
        public bool IsDefeated => _defeated;
        public bool IsActiveTarget => !_defeated && isActiveAndEnabled && gameObject.activeInHierarchy;

        public void Configure(
            SplitLinkSystem linkSystem,
            ContaminationSystem contamination,
            Collider2D bounds,
            float weaveSeed)
        {
            _linkSystem = linkSystem;
            _contamination = contamination;
            _playableBounds = bounds;
            _weavePhase = weaveSeed;
            _health = maxHealth;
            _defeated = false;
            _spawnedAtTime = Time.time;
            _nextContactTime = Time.time + spawnGraceSeconds;
            _enteredPlayableBounds = IsInsidePlayableBounds(transform.position);
            _eventSpeedMultiplier = 1f;
            _eventWindVelocity = Vector2.zero;
            EnsureVisual();
        }

        public void SetEventModifiers(float speedMultiplier, Vector2 windVelocity)
        {
            _eventSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.5f, 2.5f);
            _eventWindVelocity = windVelocity;
        }

        public void ApplyHealthScale(float multiplier)
        {
            _health = Mathf.Max(0.1f, maxHealth * Mathf.Clamp(multiplier, 0.5f, 8f));
        }

        public void ApplyMorphSlow(float multiplier, float durationSeconds)
        {
            if (durationSeconds <= 0f)
                return;
            _morphSlowMultiplier = Mathf.Clamp(multiplier, 0.3f, 1f);
            _morphSlowRemaining = Mathf.Max(_morphSlowRemaining, durationSeconds);
        }

        private void Awake()
        {
            _health = maxHealth;
            _spawnedAtTime = Time.time;
            _nextContactTime = Time.time + spawnGraceSeconds;
            EnsureVisual();
        }

        private void Update()
        {
            if (_defeated ||
                _linkSystem == null ||
                _linkSystem.SplitSystem == null ||
                PauseMenuOverlay.IsPaused ||
                Time.timeScale <= 0.001f ||
                Time.deltaTime <= 0f)
            {
                return;
            }

            DropletController target = GetNearestDroplet();
            if (target == null)
                return;

            Vector2 current = transform.position;
            if (!_enteredPlayableBounds && IsInsidePlayableBounds(current))
                _enteredPlayableBounds = true;

            Vector2 toTarget = (Vector2)target.transform.position - current;
            float dist = toTarget.magnitude;

            float grace01 = Mathf.Clamp01(
                (Time.time - _spawnedAtTime) / Mathf.Max(spawnGraceSeconds, 0.01f));
            bool approachingFromOffScreen = !_enteredPlayableBounds || dist > 6.5f;
            float speedFactor = approachingFromOffScreen
                ? 1.55f
                : Mathf.Lerp(0.45f, 1f, grace01);

            if (dist > 0.001f)
            {
                Vector2 dir = toTarget / dist;
                Vector2 moveDir;
                if (approachingFromOffScreen)
                {
                    moveDir = dir;
                }
                else
                {
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    float weave = Mathf.Sin(Time.time * 4.2f + _weavePhase) * 0.48f;
                    moveDir = (dir + perp * weave).normalized;
                }

                if (_morphSlowRemaining > 0f)
                {
                    _morphSlowRemaining = Mathf.Max(0f, _morphSlowRemaining - Time.deltaTime);
                    if (_morphSlowRemaining <= 0f)
                        _morphSlowMultiplier = 1f;
                }

                Vector2 step = moveDir * (moveSpeed * speedFactor * _eventSpeedMultiplier * MorphSlowMultiplier * Time.deltaTime);
                if (_enteredPlayableBounds && _eventWindVelocity.sqrMagnitude > 0.0001f)
                    step += _eventWindVelocity * Time.deltaTime;
                Vector2 next = current + step;
                transform.position = _enteredPlayableBounds ? Constrain(next) : next;
            }

            // Gentle contact sting only after spawn grace ends and with generous cooldown.
            if (grace01 >= 1f &&
                Time.time >= _nextContactTime &&
                dist <= interactionRadius + target.CurrentRadius)
            {
                _nextContactTime = Time.time + contactCooldown;
                _contamination?.ApplyMinorContaminationHit(contactContamination);
                // Bounce clearly away after stinging so it never camps on the player.
                Vector2 bounce = dist > 0.001f ? (-toTarget / dist) * 1.45f : Vector2.right * 1.45f;
                transform.position = Constrain((Vector2)transform.position + bounce);
            }

            transform.localScale = approachingFromOffScreen
                ? Vector3.one
                : Vector3.one * Mathf.Lerp(0.55f, 1f, grace01);
            UpdateVisual();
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
                new Color(1.5f, 0.7f, 1.3f, 1f),
                5,
                1.1f);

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
            vfx?.PlayEnemyDeathBurst(
                transform.position,
                _spriteVisual,
                new Color(1.45f, 0.40f, 1.05f, 1f),
                new Color(0.55f, 1.50f, 1.65f, 1f),
                scale: 0.84f,
                isBoss: false);
            if (_linkSystem != null && _linkSystem.SplitSystem != null)
            {
                vfx?.PlayMassOrbsToTarget(
                    transform.position,
                    _linkSystem.SplitSystem.PrimaryTransform,
                    2);
            }
            _linkSystem?.TryAddCombinedMassReward(massReward);
            Defeated?.Invoke(this);
            gameObject.SetActive(false);
        }

        private DropletController GetNearestDroplet()
        {
            DropletController primary = _linkSystem.SplitSystem.PrimaryController;
            DropletController mirror = _linkSystem.SplitSystem.MirrorController;
            if (!_linkSystem.IsSplit || mirror == null)
                return primary;
            if (primary == null)
                return mirror;

            float d1 = Vector2.SqrMagnitude((Vector2)primary.transform.position - (Vector2)transform.position);
            float d2 = Vector2.SqrMagnitude((Vector2)mirror.transform.position - (Vector2)transform.position);
            return d1 <= d2 ? primary : mirror;
        }

        private bool IsInsidePlayableBounds(Vector2 pos)
        {
            if (_playableBounds == null)
                return true;

            Bounds b = _playableBounds.bounds;
            float margin = interactionRadius + 0.15f;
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
            float margin = interactionRadius + 0.15f;
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin),
                Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin));
        }

        private void EnsureVisual()
        {
            if (_spriteVisual == null)
            {
                _spriteVisual = GetComponent<PixelEnemySpriteVisual>();
                if (_spriteVisual == null)
                    _spriteVisual = gameObject.AddComponent<PixelEnemySpriteVisual>();
                _spriteVisual.Configure(PixelEnemyArchetype.SparkMite, 0.72f);
            }

            if (_ring != null)
                return;

            _ring = GetComponent<LineRenderer>();
            if (_ring == null)
                _ring = gameObject.AddComponent<LineRenderer>();
            _ring.enabled = false;
        }

        private void UpdateVisual()
        {
            if (_spriteVisual != null)
                _spriteVisual.SetCombatEmphasis(false, _takingLinkDamage);

            if (_takingLinkDamage && Time.time >= _nextSparkTime)
            {
                _nextSparkTime = Time.time + 0.08f;
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    transform.position,
                    new Color(1.45f, 0.65f, 1.35f, 1f),
                    2,
                    0.85f);
            }
        }
    }
}
