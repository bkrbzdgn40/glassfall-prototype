using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    public enum PrismSniperState
    {
        Positioning = 0,
        Aiming = 1,
        Locked = 2,
        Firing = 3
    }

    [DisallowMultipleComponent]
    public sealed class PrismSniper : MonoBehaviour, ISplitLinkTarget
    {
        [SerializeField] private float maxHealth = 4.2f;
        [SerializeField] private float moveSpeed = 2.0f;
        [SerializeField] private float interactionRadius = 0.34f;
        [SerializeField] private float preferredMinDistance = 4.2f;
        [SerializeField] private float preferredMaxDistance = 6.2f;
        [SerializeField] private float shotCooldownSeconds = 3.40f;
        [SerializeField] private float aimTrackSeconds = 0.85f;
        [SerializeField] private float aimLockSeconds = 0.40f;
        [SerializeField] private float beamFlashSeconds = 0.18f;
        [SerializeField] private float beamLength = 9.5f;
        [SerializeField] private float beamHalfWidth = 0.28f;
        [SerializeField] private float beamContamination = 0.09f;
        [SerializeField] private float beamKnockbackSpeed = 5.5f;
        [SerializeField] private float linkDisruptionSeconds = 0.65f;
        [SerializeField] private float massReward = 0.85f;
        [SerializeField] private float spawnGraceSeconds = 0.90f;

        private SplitLinkSystem _linkSystem;
        private SplitLinkCombat _combat;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;
        private PixelEnemySpriteVisual _spriteVisual;
        private LineRenderer _beamLine;
        private Material _beamMaterial;

        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private PrismSniperState _state = PrismSniperState.Positioning;
        private float _stateTimer;
        private float _cooldownRemaining;
        private float _graceRemaining;
        private float _strafeSign = 1f;
        private float _nextSparkTime;
        private bool _enteredPlayableBounds = true;
        private Vector2 _aimDirection = Vector2.up;
        private float _eventSpeedMultiplier = 1f;
        private float _morphSlowMultiplier = 1f;
        private float _morphSlowRemaining;
        private Vector2 _eventWindVelocity;

        public float MorphSlowMultiplier => _morphSlowRemaining > 0.001f ? _morphSlowMultiplier : 1f;

        public event Action<PrismSniper> Defeated;

        public Vector2 Position => transform.position;
        public float InteractionRadius => interactionRadius;
        public float Health => _health;
        public bool IsDefeated => _defeated;
        public bool IsActiveTarget => !_defeated && isActiveAndEnabled && gameObject.activeInHierarchy;
        public PrismSniperState State => _state;
        public Vector2 AimDirection => _aimDirection;
        public float BeamLength => beamLength;

        public void Configure(
            SplitLinkSystem linkSystem,
            SplitLinkCombat combat,
            ContaminationSystem contamination,
            Collider2D bounds,
            float strafeSeed = 0f)
        {
            _linkSystem = linkSystem;
            _combat = combat;
            _contamination = contamination != null ? contamination : FindAnyObjectByType<ContaminationSystem>();
            _playableBounds = bounds;
            _health = maxHealth;
            _defeated = false;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            _state = PrismSniperState.Positioning;
            _stateTimer = 0f;
            _graceRemaining = spawnGraceSeconds;
            _cooldownRemaining = 1.15f;
            _strafeSign = Mathf.Sin(strafeSeed) >= 0f ? 1f : -1f;
            _enteredPlayableBounds = IsInsidePlayableBounds(transform.position);
            _aimDirection = Vector2.up;
            _eventSpeedMultiplier = 1f;
            _eventWindVelocity = Vector2.zero;
            EnsureVisuals();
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
            _graceRemaining = spawnGraceSeconds;
            _cooldownRemaining = 1.15f;
            EnsureVisuals();
        }

        private void OnDestroy()
        {
            if (_beamMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_beamMaterial);
                else
                    DestroyImmediate(_beamMaterial);
                _beamMaterial = null;
            }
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
            UpdateVisuals();
        }

        public void StepCombatForTest(float dt)
        {
            if (_defeated)
                return;

            StepBehavior(Mathf.Max(0f, dt));
            UpdateVisuals();
        }

        private void StepBehavior(float dt)
        {
            if (_linkSystem == null || _linkSystem.SplitSystem == null)
                return;

            if (_graceRemaining > 0f)
                _graceRemaining = Mathf.Max(0f, _graceRemaining - dt);
            if (_cooldownRemaining > 0f && _state == PrismSniperState.Positioning)
                _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - dt);

            Vector2 current = transform.position;
            if (!_enteredPlayableBounds && IsInsidePlayableBounds(current))
                _enteredPlayableBounds = true;

            DropletController target = GetNearestDroplet();
            if (target == null)
                return;

            Vector2 toTarget = (Vector2)target.transform.position - current;
            float dist = toTarget.magnitude;
            Vector2 toTargetDir = dist > 0.001f ? toTarget / dist : Vector2.up;

            switch (_state)
            {
                case PrismSniperState.Positioning:
                {
                    Vector2 moveDir;
                    float speedMult = 1f;
                    if (!_enteredPlayableBounds)
                    {
                        moveDir = toTargetDir;
                        speedMult = 1.55f;
                    }
                    else if (dist > preferredMaxDistance)
                    {
                        moveDir = toTargetDir;
                        speedMult = 1.15f;
                    }
                    else if (dist < preferredMinDistance)
                    {
                        Vector2 perp = new Vector2(-toTargetDir.y, toTargetDir.x) * _strafeSign;
                        moveDir = (-toTargetDir * 0.72f + perp * 0.68f).normalized;
                        speedMult = 1.05f;
                    }
                    else
                    {
                        Vector2 perp = new Vector2(-toTargetDir.y, toTargetDir.x) * _strafeSign;
                        moveDir = perp;
                        speedMult = 0.78f;
                    }

                    if (_morphSlowRemaining > 0f)
                    {
                        _morphSlowRemaining = Mathf.Max(0f, _morphSlowRemaining - dt);
                        if (_morphSlowRemaining <= 0f)
                            _morphSlowMultiplier = 1f;
                    }

                    Vector2 step = moveDir * (moveSpeed * speedMult * _eventSpeedMultiplier * MorphSlowMultiplier * dt);
                    if (_enteredPlayableBounds && _eventWindVelocity.sqrMagnitude > 0.0001f)
                        step += _eventWindVelocity * dt;
                    Vector2 next = current + step;
                    transform.position = _enteredPlayableBounds ? Constrain(next) : next;

                    if (_enteredPlayableBounds && _graceRemaining <= 0f && _cooldownRemaining <= 0f && dist <= beamLength * 0.92f)
                    {
                        _state = PrismSniperState.Aiming;
                        _stateTimer = aimTrackSeconds;
                        _aimDirection = toTargetDir;
                        GlassfallAudioDirector.PlayPrismSniperCharge();
                    }
                    break;
                }

                case PrismSniperState.Aiming:
                {
                    // Tracks target smoothly for 0.85s while telegraphing
                    _aimDirection = Vector2.Lerp(_aimDirection, toTargetDir, Mathf.Clamp01(dt * 9f)).normalized;
                    if (_aimDirection.sqrMagnitude < 0.001f)
                        _aimDirection = toTargetDir;

                    if (_enteredPlayableBounds && _eventWindVelocity.sqrMagnitude > 0.0001f)
                        transform.position = Constrain((Vector2)transform.position + _eventWindVelocity * (0.45f * dt));

                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _state = PrismSniperState.Locked;
                        _stateTimer = aimLockSeconds;
                    }
                    break;
                }

                case PrismSniperState.Locked:
                {
                    // Aim freezes for 0.40s giving the player a crisp dodge/split window!
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        FireBeam();
                        _state = PrismSniperState.Firing;
                        _stateTimer = beamFlashSeconds;
                    }
                    break;
                }

                case PrismSniperState.Firing:
                {
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _state = PrismSniperState.Positioning;
                        _cooldownRemaining = shotCooldownSeconds;
                        _strafeSign = -_strafeSign;
                    }
                    break;
                }
            }
        }

        private void FireBeam()
        {
            Vector2 origin = transform.position;
            Vector2 dir = _aimDirection.sqrMagnitude > 0.001f ? _aimDirection.normalized : Vector2.up;
            Vector2 end = origin + dir * beamLength;

            GlassfallAudioDirector.PlayPrismSniperFire();
            CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                origin + dir * 0.45f,
                new Color(1.75f, 0.55f, 1.45f, 1f),
                8,
                1.25f);

            bool contaminationApplied = false;
            bool invulnerable = _contamination != null &&
                                (_contamination.IsShielded || _contamination.IsInDodgeSafeFrames);

            if (!invulnerable && _linkSystem != null && _linkSystem.SplitSystem != null)
            {
                TryHitDropletWithBeam(
                    _linkSystem.SplitSystem.PrimaryController,
                    origin,
                    end,
                    dir,
                    ref contaminationApplied);
                if (_linkSystem.IsSplit)
                {
                    TryHitDropletWithBeam(
                        _linkSystem.SplitSystem.MirrorController,
                        origin,
                        end,
                        dir,
                        ref contaminationApplied);
                }
            }

            // Disrupt active split-link if the prism beam slices through the link midpoint (respects dodge/shield i-frames)!
            if (!invulnerable &&
                _linkSystem != null &&
                _combat != null &&
                _linkSystem.TryGetFullSegment(out Vector2 linkStart, out Vector2 linkEnd))
            {
                Vector2 midpoint = (linkStart + linkEnd) * 0.5f;
                float midDist = DistancePointToSegment(midpoint, origin, end);
                if (midDist <= beamHalfWidth + 0.20f)
                {
                    _combat.TriggerLinkDisruption(linkDisruptionSeconds);
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        midpoint,
                        new Color(1.85f, 0.92f, 0.45f, 1f),
                        9,
                        1.25f);
                }
            }
        }

        private void TryHitDropletWithBeam(
            DropletController droplet,
            Vector2 origin,
            Vector2 end,
            Vector2 dir,
            ref bool contaminationApplied)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            Vector2 pos = droplet.transform.position;
            float dist = DistancePointToSegment(pos, origin, end);
            if (dist > beamHalfWidth + droplet.CurrentRadius)
                return;

            if (!contaminationApplied)
            {
                contaminationApplied = true;
                _contamination?.ApplyMinorContaminationHit(beamContamination);
            }

            Rigidbody2D rb = droplet.GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.linearVelocity = dir * beamKnockbackSpeed;

            CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                pos,
                new Color(1.85f, 0.65f, 1.55f, 1f),
                6,
                1.1f);
        }

        private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= 0.00001f)
                return Vector2.Distance(point, a);

            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lenSq);
            Vector2 closest = a + ab * t;
            return Vector2.Distance(point, closest);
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
                new Color(1.65f, 0.65f, 1.45f, 1f),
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
            if (_beamLine != null)
                _beamLine.enabled = false;

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            vfx?.PlayEnemyDeathBurst(
                transform.position,
                _spriteVisual,
                new Color(1.55f, 0.42f, 1.25f, 1f),
                new Color(1.75f, 1.40f, 0.55f, 1f),
                scale: 1.0f,
                isBoss: false);
            if (_linkSystem != null && _linkSystem.SplitSystem != null)
            {
                vfx?.PlayMassOrbsToTarget(
                    transform.position,
                    _linkSystem.SplitSystem.PrimaryTransform,
                    3);
            }

            _linkSystem?.TryAddCombinedMassReward(massReward);
            Defeated?.Invoke(this);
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
            float margin = interactionRadius + 0.18f;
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
            float margin = interactionRadius + 0.18f;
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
                _spriteVisual.Configure(PixelEnemyArchetype.PrismSniper, 0.98f);
            }

            if (_beamLine != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _beamMaterial = new Material(shader) { name = "PrismSniper_BeamMat" };

            GameObject beamObj = new GameObject("PrismSniperBeam");
            beamObj.transform.SetParent(transform, false);
            _beamLine = beamObj.AddComponent<LineRenderer>();
            _beamLine.useWorldSpace = true;
            _beamLine.positionCount = 2;
            _beamLine.sortingOrder = 6;
            if (_beamMaterial != null)
                _beamLine.sharedMaterial = _beamMaterial;
            _beamLine.enabled = false;
        }

        private void UpdateVisuals()
        {
            bool telegraphing = _state == PrismSniperState.Aiming || _state == PrismSniperState.Locked;
            if (_spriteVisual != null)
                _spriteVisual.SetCombatEmphasis(telegraphing || _state == PrismSniperState.Firing, _takingLinkDamage);

            if (_takingLinkDamage && Time.time >= _nextSparkTime)
            {
                _nextSparkTime = Time.time + 0.09f;
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    transform.position,
                    new Color(1.55f, 0.55f, 1.35f, 1f),
                    2,
                    0.90f);
            }

            if (_beamLine == null)
                return;

            if (_state == PrismSniperState.Positioning)
            {
                _beamLine.enabled = false;
                return;
            }

            _beamLine.enabled = true;
            Vector3 start = transform.position;
            Vector3 end = start + (Vector3)(_aimDirection.normalized * beamLength);
            _beamLine.SetPosition(0, start);
            _beamLine.SetPosition(1, end);

            if (_state == PrismSniperState.Aiming)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                Color col = new Color(1.55f, 0.38f, 1.35f, 0.42f + pulse * 0.25f);
                _beamLine.startColor = col;
                _beamLine.endColor = new Color(col.r, col.g, col.b, 0.15f);
                _beamLine.startWidth = 0.055f;
                _beamLine.endWidth = 0.035f;
            }
            else if (_state == PrismSniperState.Locked)
            {
                float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * 32f);
                Color col = Color.Lerp(
                    new Color(1.85f, 1.25f, 0.45f, 0.85f),
                    new Color(2.0f, 1.90f, 1.60f, 1.0f),
                    flash);
                _beamLine.startColor = col;
                _beamLine.endColor = col;
                _beamLine.startWidth = 0.105f;
                _beamLine.endWidth = 0.085f;
            }
            else
            {
                float t = Mathf.Clamp01(_stateTimer / Mathf.Max(beamFlashSeconds, 0.01f));
                Color col = new Color(2.0f, 1.15f, 1.95f, t);
                _beamLine.startColor = col;
                _beamLine.endColor = new Color(1.85f, 0.65f, 1.65f, t * 0.85f);
                _beamLine.startWidth = Mathf.Lerp(0.08f, beamHalfWidth * 1.9f, t);
                _beamLine.endWidth = Mathf.Lerp(0.05f, beamHalfWidth * 1.4f, t);
            }
        }
    }
}
