using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class SplitLeech : MonoBehaviour, ISplitLinkTarget
    {
        private const float SafeMassFloor = 2.6f;
        private const float HeavyBurstFallbackThreshold = 1.2f;

        [SerializeField] private float parentMaxHealth = 2.4f;
        [SerializeField] private float childMaxHealth = 1.0f;
        [SerializeField] private float parentMoveSpeed = 2.15f;
        [SerializeField] private float childMoveSpeed = 2.55f;
        [SerializeField] private float parentInteractionRadius = 0.28f;
        [SerializeField] private float childInteractionRadius = 0.20f;
        [SerializeField] private float parentMassReward = 0.45f;
        [SerializeField] private float childMassReward = 0.15f;
        [SerializeField] private float cleanVaporizeBonusMass = 0.50f;
        [SerializeField] private float parentContactContamination = 0.055f;
        [SerializeField] private float childContactContamination = 0.035f;
        [SerializeField] private float parentMassSteal = 0.45f;
        [SerializeField] private float contactCooldown = 1.45f;
        [SerializeField] private float spawnGraceSeconds = 0.80f;

        private SplitLinkSystem _linkSystem;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;
        private PixelEnemySpriteVisual _spriteVisual;

        private bool _isSplitChild;
        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private float _weavePhase;
        private float _graceRemaining;
        private float _contactCooldownRemaining;
        private float _nextSparkTime;
        private bool _enteredPlayableBounds = true;
        private bool _killedByHeavyBurst;
        private float _eventSpeedMultiplier = 1f;
        private float _morphSlowMultiplier = 1f;
        private float _morphSlowRemaining;
        private Vector2 _eventWindVelocity;

        public float MorphSlowMultiplier => _morphSlowRemaining > 0.001f ? _morphSlowMultiplier : 1f;

        public event Action<SplitLeech, bool> Defeated;
        public event Action<SplitLeech, Vector2> SplitRequested;

        public Vector2 Position => transform.position;
        public float InteractionRadius => _isSplitChild ? childInteractionRadius : parentInteractionRadius;
        public float Health => _health;
        public bool IsDefeated => _defeated;
        public bool IsSplitChild => _isSplitChild;
        public bool WasCleanBurstKill => _killedByHeavyBurst && !_isSplitChild;
        public bool IsActiveTarget => !_defeated && isActiveAndEnabled && gameObject.activeInHierarchy;

        public void Configure(
            SplitLinkSystem linkSystem,
            ContaminationSystem contamination,
            Collider2D bounds,
            float weaveSeed,
            bool isSplitChild = false)
        {
            _linkSystem = linkSystem;
            _contamination = contamination != null ? contamination : FindAnyObjectByType<ContaminationSystem>();
            _playableBounds = bounds;
            _weavePhase = weaveSeed;
            _isSplitChild = isSplitChild;
            _health = isSplitChild ? childMaxHealth : parentMaxHealth;
            _defeated = false;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            _killedByHeavyBurst = false;
            _graceRemaining = isSplitChild ? 0.35f : spawnGraceSeconds;
            _contactCooldownRemaining = _graceRemaining;
            _enteredPlayableBounds = isSplitChild || IsInsidePlayableBounds(transform.position);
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
            float baseHp = _isSplitChild ? childMaxHealth : parentMaxHealth;
            _health = Mathf.Max(0.1f, baseHp * Mathf.Clamp(multiplier, 0.5f, 8f));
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
            _health = parentMaxHealth;
            _graceRemaining = spawnGraceSeconds;
            _contactCooldownRemaining = spawnGraceSeconds;
            EnsureVisual();
        }

        private void Update()
        {
            if (_defeated ||
                PauseMenuOverlay.IsPaused ||
                Time.timeScale <= 0.001f ||
                Time.deltaTime <= 0f)
            {
                return;
            }

            StepBehavior(Time.deltaTime);
            UpdateVisual();
        }

        public void StepCombatForTest(float dt)
        {
            if (_defeated)
                return;

            StepBehavior(Mathf.Max(0f, dt));
            UpdateVisual();
        }

        private void StepBehavior(float dt)
        {
            if (_linkSystem == null || _linkSystem.SplitSystem == null)
                return;

            if (_graceRemaining > 0f)
                _graceRemaining = Mathf.Max(0f, _graceRemaining - dt);
            if (_contactCooldownRemaining > 0f)
                _contactCooldownRemaining = Mathf.Max(0f, _contactCooldownRemaining - dt);

            DropletController target = GetNearestDroplet();
            if (target == null)
                return;

            Vector2 current = transform.position;
            if (!_enteredPlayableBounds && IsInsidePlayableBounds(current))
                _enteredPlayableBounds = true;

            Vector2 toTarget = (Vector2)target.transform.position - current;
            float dist = toTarget.magnitude;
            bool approachingFromOffScreen = !_enteredPlayableBounds || dist > 6.5f;
            float baseSpeed = _isSplitChild ? childMoveSpeed : parentMoveSpeed;
            float speedFactor = approachingFromOffScreen ? 1.50f : 1.0f;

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
                    float weave = Mathf.Sin(Time.time * 5.2f + _weavePhase) * 0.36f;
                    moveDir = (dir + perp * weave).normalized;
                }

                if (_morphSlowRemaining > 0f)
                {
                    _morphSlowRemaining = Mathf.Max(0f, _morphSlowRemaining - dt);
                    if (_morphSlowRemaining <= 0f)
                        _morphSlowMultiplier = 1f;
                }

                Vector2 step = moveDir * (baseSpeed * speedFactor * _eventSpeedMultiplier * MorphSlowMultiplier * dt);
                if (_enteredPlayableBounds && _eventWindVelocity.sqrMagnitude > 0.0001f)
                    step += _eventWindVelocity * dt;
                Vector2 next = current + step;
                transform.position = _enteredPlayableBounds ? Constrain(next) : next;
            }

            // Contact leech bite: steals mass (parent only, above SafeMassFloor) + applies light contamination
            current = transform.position;
            toTarget = (Vector2)target.transform.position - current;
            dist = toTarget.magnitude;
            if (_graceRemaining <= 0f &&
                _contactCooldownRemaining <= 0f &&
                dist <= InteractionRadius + target.CurrentRadius)
            {
                _contactCooldownRemaining = contactCooldown;
                float contam = _isSplitChild ? childContactContamination : parentContactContamination;
                _contamination?.ApplyMinorContaminationHit(contam);

                if (!_isSplitChild && parentMassSteal > 0f && target.CurrentMass > SafeMassFloor)
                {
                    target.SetMass(Mathf.Max(SafeMassFloor, target.CurrentMass - parentMassSteal));
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        target.transform.position,
                        new Color(0.35f, 1.55f, 0.95f, 1f),
                        5,
                        0.95f);
                }

                Vector2 bounce = dist > 0.001f ? (-toTarget / dist) * 1.40f : Vector2.right * 1.40f;
                transform.position = Constrain(current + bounce);
            }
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
                new Color(0.55f, 1.65f, 1.15f, 1f),
                6,
                1.10f);

            if (displacement.sqrMagnitude > 0.0001f)
                transform.position = Constrain((Vector2)transform.position + displacement);

            if (amount > 0f)
            {
                bool isHeavy = !SplitLinkCombat.IsAmbientBurstActive &&
                               (SplitLinkCombat.IsHeavyBurstActive || amount >= HeavyBurstFallbackThreshold);
                _health = Mathf.Max(0f, _health - amount);
                if (_health <= 0f)
                {
                    if (isHeavy && !_isSplitChild)
                        _killedByHeavyBurst = true;
                    Defeat();
                }
            }
        }

        private void Defeat()
        {
            _defeated = true;
            _takingLinkDamage = false;
            _conductivity01 = 0f;

            bool cleanBurstKill = !_isSplitChild && _killedByHeavyBurst;
            bool shouldSplit = !_isSplitChild && !_killedByHeavyBurst;

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            if (cleanBurstKill)
            {
                GlassfallAudioDirector.PlaySplitLeechVaporize();
                vfx?.PlayEnemyDeathBurst(
                    transform.position,
                    _spriteVisual,
                    new Color(0.42f, 1.70f, 1.15f, 1f),
                    new Color(1.25f, 1.85f, 1.35f, 1f),
                    scale: 1.05f,
                    isBoss: false);
                _linkSystem?.TryAddCombinedMassReward(parentMassReward + cleanVaporizeBonusMass);
            }
            else if (shouldSplit)
            {
                GlassfallAudioDirector.PlaySplitLeechDivide();
                vfx?.PlayHitSparks(
                    transform.position,
                    new Color(0.55f, 1.55f, 1.10f, 1f),
                    10,
                    1.15f);
                _linkSystem?.TryAddCombinedMassReward(parentMassReward);
                SplitRequested?.Invoke(this, transform.position);
            }
            else
            {
                vfx?.PlayEnemyDeathBurst(
                    transform.position,
                    _spriteVisual,
                    new Color(0.50f, 1.45f, 1.05f, 1f),
                    new Color(0.85f, 1.60f, 1.35f, 1f),
                    scale: 0.65f,
                    isBoss: false);
                _linkSystem?.TryAddCombinedMassReward(childMassReward);
            }

            if (_linkSystem != null && _linkSystem.SplitSystem != null)
            {
                vfx?.PlayMassOrbsToTarget(
                    transform.position,
                    _linkSystem.SplitSystem.PrimaryTransform,
                    cleanBurstKill ? 4 : (_isSplitChild ? 1 : 2));
            }

            Defeated?.Invoke(this, cleanBurstKill);
            gameObject.SetActive(false);
        }

        private DropletController GetNearestDroplet()
        {
            DropletController primary = _linkSystem.SplitSystem.PrimaryController;
            DropletController mirror = _linkSystem.SplitSystem.MirrorController;
            if (!_linkSystem.IsSplit || mirror == null || !mirror.gameObject.activeInHierarchy)
                return primary;
            if (primary == null || !primary.gameObject.activeInHierarchy)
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
            float margin = InteractionRadius + 0.15f;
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
            float margin = InteractionRadius + 0.15f;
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
            }
            _spriteVisual.Configure(PixelEnemyArchetype.SplitLeech, _isSplitChild ? 0.58f : 0.86f);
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
                    new Color(0.45f, 1.60f, 1.10f, 1f),
                    2,
                    0.85f);
            }
        }
    }
}
