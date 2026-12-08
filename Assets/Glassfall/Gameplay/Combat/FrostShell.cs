using System;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class FrostShell : MonoBehaviour, ISplitLinkTarget
    {
        private const int RingSegments = 6;
        private const int AuraSegments = 32;
        private const float HeavyBurstFallbackThreshold = 1.2f;

        [SerializeField] private float maxHealth = 6.2f;
        [SerializeField] private float moveSpeed = 1.15f;
        [SerializeField] private float interactionRadius = 0.42f;
        [SerializeField] private float frostAuraRadius = 1.45f;
        [SerializeField] private float frostSlowMultiplier = 0.78f;
        [SerializeField] private float armoredLinkResistance = 0.60f;
        [SerializeField] private float crackedVulnerabilityMultiplier = 1.75f;
        [SerializeField] private float crackStaggerSeconds = 1.80f;
        [SerializeField] private float crackPuddleRadius = 1.60f;
        [SerializeField] private float massReward = 0.95f;
        [SerializeField] private float contactContamination = 0.07f;
        [SerializeField] private float contactCooldown = 1.50f;
        [SerializeField] private float spawnGraceSeconds = 0.95f;

        private SplitLinkSystem _linkSystem;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;
        private PixelEnemySpriteVisual _spriteVisual;
        private LineRenderer _armorHexRing;
        private LineRenderer _frostAuraRing;
        private Material _ringMaterial;

        private float _health;
        private bool _defeated;
        private bool _hasFrostArmor = true;
        private float _staggerRemaining;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private float _graceRemaining;
        private float _contactCooldownRemaining;
        private float _nextSparkTime;
        private bool _enteredPlayableBounds = true;
        private float _eventSpeedMultiplier = 1f;
        private float _morphSlowMultiplier = 1f;
        private float _morphSlowRemaining;
        private Vector2 _eventWindVelocity;

        public float MorphSlowMultiplier => _morphSlowRemaining > 0.001f ? _morphSlowMultiplier : 1f;

        public event Action<FrostShell> Defeated;

        public Vector2 Position => transform.position;
        public float InteractionRadius => interactionRadius;
        public float FrostAuraRadius => frostAuraRadius;
        public float Health => _health;
        public float MaxHealth => maxHealth;
        public bool IsDefeated => _defeated;
        public bool IsActiveTarget => !_defeated && isActiveAndEnabled && gameObject.activeInHierarchy;
        public bool HasFrostArmor => _hasFrostArmor;
        public bool IsStaggered => _staggerRemaining > 0.001f;

        public void Configure(
            SplitLinkSystem linkSystem,
            WetnessField wetnessField,
            ContaminationSystem contamination,
            Collider2D bounds)
        {
            _linkSystem = linkSystem;
            _wetnessField = wetnessField;
            _contamination = contamination != null ? contamination : FindAnyObjectByType<ContaminationSystem>();
            _playableBounds = bounds;
            _health = maxHealth;
            _defeated = false;
            _hasFrostArmor = true;
            _staggerRemaining = 0f;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            _graceRemaining = spawnGraceSeconds;
            _contactCooldownRemaining = spawnGraceSeconds;
            _enteredPlayableBounds = IsInsidePlayableBounds(transform.position);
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
            _hasFrostArmor = true;
            _graceRemaining = spawnGraceSeconds;
            _contactCooldownRemaining = spawnGraceSeconds;
            EnsureVisuals();
        }

        private void OnDestroy()
        {
            ClearNearbySlow();
            if (_ringMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_ringMaterial);
                else
                    DestroyImmediate(_ringMaterial);
                _ringMaterial = null;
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
            if (_graceRemaining > 0f)
                _graceRemaining = Mathf.Max(0f, _graceRemaining - dt);
            if (_contactCooldownRemaining > 0f)
                _contactCooldownRemaining = Mathf.Max(0f, _contactCooldownRemaining - dt);

            if (_staggerRemaining > 0f)
            {
                _staggerRemaining = Mathf.Max(0f, _staggerRemaining - dt);
                if (_eventWindVelocity.sqrMagnitude > 0.0001f && _enteredPlayableBounds)
                {
                    Vector2 blown = (Vector2)transform.position + _eventWindVelocity * (0.5f * dt);
                    transform.position = Constrain(blown);
                }
                return;
            }

            if (_linkSystem == null || _linkSystem.SplitSystem == null)
                return;

            DropletController nearest = GetNearestDroplet();
            if (nearest == null)
                return;

            Vector2 current = transform.position;
            if (!_enteredPlayableBounds && IsInsidePlayableBounds(current))
                _enteredPlayableBounds = true;

            Vector2 toTarget = (Vector2)nearest.transform.position - current;
            float dist = toTarget.magnitude;
            bool approachingFromOffScreen = !_enteredPlayableBounds || dist > 6.5f;

            float speedFactor = approachingFromOffScreen
                ? 1.55f
                : (_hasFrostArmor ? 1.0f : 0.85f);

            if (_morphSlowRemaining > 0f)
            {
                _morphSlowRemaining = Mathf.Max(0f, _morphSlowRemaining - dt);
                if (_morphSlowRemaining <= 0f)
                    _morphSlowMultiplier = 1f;
            }

            if (dist > 0.001f)
            {
                Vector2 dir = toTarget / dist;
                Vector2 step = dir * (moveSpeed * speedFactor * _eventSpeedMultiplier * MorphSlowMultiplier * dt);
                if (_enteredPlayableBounds && _eventWindVelocity.sqrMagnitude > 0.0001f)
                    step += _eventWindVelocity * dt;
                Vector2 next = current + step;
                transform.position = _enteredPlayableBounds ? Constrain(next) : next;
            }

            if (_graceRemaining > 0f)
                return;

            // 1. Frost chill aura slows droplets inside 1.45m while frost carapace is intact.
            if (_hasFrostArmor)
            {
                ApplyFrostSlowToDroplet(_linkSystem.SplitSystem.PrimaryController);
                if (_linkSystem.IsSplit)
                    ApplyFrostSlowToDroplet(_linkSystem.SplitSystem.MirrorController);
            }

            // 2. Contact contamination + clear knockback bounce
            current = transform.position;
            toTarget = (Vector2)nearest.transform.position - current;
            dist = toTarget.magnitude;
            if (_contactCooldownRemaining <= 0f && dist <= interactionRadius + nearest.CurrentRadius)
            {
                _contactCooldownRemaining = contactCooldown;
                _contamination?.ApplyMinorContaminationHit(contactContamination);
                Vector2 away = dist > 0.001f ? (-toTarget / dist) * 1.35f : Vector2.right * 1.35f;
                transform.position = Constrain(current + away);
            }
        }

        private void ApplyFrostSlowToDroplet(DropletController droplet)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            float dist = Vector2.Distance(transform.position, droplet.transform.position);
            if (dist <= frostAuraRadius + droplet.CurrentRadius)
                droplet.ApplyExternalSlow(frostSlowMultiplier, 0.25f);
        }

        private void ClearNearbySlow()
        {
            if (_linkSystem == null || _linkSystem.SplitSystem == null)
                return;

            DropletController primary = _linkSystem.SplitSystem.PrimaryController;
            if (primary != null)
                primary.ClearExternalSlow();
            DropletController mirror = _linkSystem.SplitSystem.MirrorController;
            if (mirror != null)
                mirror.ClearExternalSlow();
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

            float effective;
            if (_hasFrostArmor)
            {
                effective = amount * Mathf.Clamp01(1f - armoredLinkResistance);
                GlassfallAudioDirector.PlayFrostShellDeflect();
                if (Time.time >= _nextSparkTime)
                {
                    _nextSparkTime = Time.time + 0.14f;
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        transform.position,
                        new Color(0.65f, 1.45f, 1.75f, 1f),
                        3,
                        0.85f);
                }
            }
            else
            {
                effective = amount * crackedVulnerabilityMultiplier;
            }

            _health = Mathf.Max(0f, _health - effective);
            if (_health <= 0f)
                Defeat();
        }

        public void ApplyBurstDamage(float amount, Vector2 displacement)
        {
            if (_defeated)
                return;

            bool isHeavyBurst = !SplitLinkCombat.IsAmbientBurstActive &&
                                (SplitLinkCombat.IsHeavyBurstActive || amount >= HeavyBurstFallbackThreshold);
            bool crackedJustNow = false;
            if (_hasFrostArmor && isHeavyBurst)
            {
                CrackArmor();
                crackedJustNow = true;
            }

            if (displacement.sqrMagnitude > 0.0001f)
            {
                float dispScale = _hasFrostArmor ? 0.35f : 1.0f;
                transform.position = Constrain((Vector2)transform.position + displacement * dispScale);
            }

            if (amount > 0f)
            {
                float dmg = crackedJustNow
                    ? amount
                    : (_hasFrostArmor ? amount * Mathf.Clamp01(1f - armoredLinkResistance) : amount * crackedVulnerabilityMultiplier);
                _health = Mathf.Max(0f, _health - dmg);
                if (_health <= 0f)
                    Defeat();
            }
        }

        private void CrackArmor()
        {
            _hasFrostArmor = false;
            _staggerRemaining = crackStaggerSeconds;
            ClearNearbySlow();

            // Melting shell leaves a generous wet puddle rewarding the heavy burst counter-play.
            _wetnessField?.DepositWorld(transform.position, crackPuddleRadius, 0.95f);

            GlassfallAudioDirector.PlayFrostShellCrack();
            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            vfx?.PlayHitSparks(
                transform.position,
                new Color(0.75f, 1.65f, 1.85f, 1f),
                12,
                1.45f);
            vfx?.PlayWaterSplashDroplets(
                transform.position,
                10,
                1.25f);
            _spriteVisual?.TriggerHitFlash();
        }

        private void Defeat()
        {
            _defeated = true;
            _takingLinkDamage = false;
            _conductivity01 = 0f;
            ClearNearbySlow();

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            vfx?.PlayEnemyDeathBurst(
                transform.position,
                _spriteVisual,
                new Color(0.55f, 1.45f, 1.75f, 1f),
                new Color(1.15f, 1.65f, 1.85f, 1f),
                scale: 1.12f,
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
                _spriteVisual.Configure(PixelEnemyArchetype.FrostShell, 1.12f);
            }

            if (_armorHexRing != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _ringMaterial = new Material(shader) { name = "FrostShell_RingMat" };

            GameObject hexObj = new GameObject("FrostArmorHex");
            hexObj.transform.SetParent(transform, false);
            _armorHexRing = hexObj.AddComponent<LineRenderer>();
            ConfigureRing(_armorHexRing, RingSegments, interactionRadius * 1.48f, 0.085f, 5);

            GameObject auraObj = new GameObject("FrostChillAura");
            auraObj.transform.SetParent(transform, false);
            _frostAuraRing = auraObj.AddComponent<LineRenderer>();
            ConfigureRing(_frostAuraRing, AuraSegments, frostAuraRadius, 0.042f, 2);
        }

        private void ConfigureRing(LineRenderer lr, int segments, float radius, float width, int sortingOrder)
        {
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sortingOrder = sortingOrder;
            if (_ringMaterial != null)
                lr.sharedMaterial = _ringMaterial;

            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
        }

        private void UpdateVisuals()
        {
            if (_spriteVisual != null)
                _spriteVisual.SetCombatEmphasis(IsStaggered, _takingLinkDamage);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f);
            if (_armorHexRing != null)
            {
                _armorHexRing.enabled = _hasFrostArmor;
                if (_hasFrostArmor)
                {
                    Color c = _takingLinkDamage
                        ? new Color(1.25f, 1.70f, 1.95f, 0.95f)
                        : new Color(0.55f, 1.45f, 1.75f, 0.72f + pulse * 0.22f);
                    _armorHexRing.startColor = c;
                    _armorHexRing.endColor = c;
                    _armorHexRing.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 24f);
                }
            }

            if (_frostAuraRing != null)
            {
                _frostAuraRing.enabled = _hasFrostArmor && !IsStaggered;
                if (_frostAuraRing.enabled)
                {
                    Color aura = new Color(0.42f, 1.18f, 1.55f, 0.20f + pulse * 0.12f);
                    _frostAuraRing.startColor = aura;
                    _frostAuraRing.endColor = aura;
                }
            }
        }
    }
}
