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
    public sealed class HeatDryer : MonoBehaviour, ISplitLinkTarget
    {
        private const int RingSegments = 36;
        private const float SafeMassFloor = 2.6f;

        [SerializeField] private float maxHealth = 7.0f;
        [SerializeField] private float moveSpeed = 1.45f;
        [SerializeField] private float interactionRadius = 0.40f;
        [SerializeField] private float dryRadius = 1.65f;
        [SerializeField] private float evaporatePerSecond = 0.85f;
        [SerializeField] private float massReward = 1.0f;

        [Header("Thermal Combat")]
        [SerializeField] private float spawnGraceSeconds = 0.90f;
        [SerializeField] private float auraScorchInterval = 0.80f;
        [SerializeField] private float auraContaminationPerTick = 0.045f;
        [SerializeField] private float auraMassEvapPerSecond = 0.32f;
        [SerializeField] private float pulseTriggerRadius = 1.45f;
        [SerializeField] private float overheatChargeDuration = 0.65f;
        [SerializeField] private float overheatCooldown = 2.55f;
        [SerializeField] private float overheatContamination = 0.095f;
        [SerializeField] private float contactContamination = 0.055f;
        [SerializeField] private float contactCooldown = 1.35f;

        private SplitLinkSystem _linkSystem;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private Collider2D _playableBounds;
        private LineRenderer _coreRing;
        private LineRenderer _heatAuraRing;
        private LineRenderer _overheatTelegraphRing;
        private Material _ringMaterial;
        private PixelEnemySpriteVisual _spriteVisual;
        private float _health;
        private bool _defeated;
        private bool _takingLinkDamage;
        private float _conductivity01;
        private float _nextSparkTime;
        private float _spawnedAtTime;
        private float _auraExposureTimer;
        private float _nextSizzleVfxTime;
        private float _nextContactTime;
        private float _nextOverheatTime;
        private float _overheatChargeElapsed;
        private bool _isChargingOverheat;
        private bool _isScorchingPlayer;
        private float _overheatFlashRemaining;
        private bool _enteredPlayableBounds = true;
        private float _eventSpeedMultiplier = 1f;
        private float _morphSlowMultiplier = 1f;
        private float _morphSlowRemaining;
        private Vector2 _eventWindVelocity;

        public float MorphSlowMultiplier => _morphSlowRemaining > 0.001f ? _morphSlowMultiplier : 1f;

        public event Action<HeatDryer> Defeated;

        public Vector2 Position => transform.position;
        public float InteractionRadius => interactionRadius;
        public float DryRadius => dryRadius;
        public bool IsDefeated => _defeated;
        public bool IsActiveTarget => !_defeated && isActiveAndEnabled && gameObject.activeInHierarchy;
        public bool IsChargingOverheat => _isChargingOverheat;
        public bool IsScorchingPlayer => _isScorchingPlayer;
        public float OverheatCharge01 => _isChargingOverheat
            ? Mathf.Clamp01(_overheatChargeElapsed / Mathf.Max(overheatChargeDuration, 0.05f))
            : 0f;

        public void Configure(
            SplitLinkSystem linkSystem,
            WetnessField wetnessField,
            Collider2D bounds,
            ContaminationSystem contamination = null)
        {
            _linkSystem = linkSystem;
            _wetnessField = wetnessField;
            _playableBounds = bounds;
            _contamination = contamination != null ? contamination : FindAnyObjectByType<ContaminationSystem>();
            _health = maxHealth;
            _defeated = false;
            _spawnedAtTime = Time.time;
            _auraExposureTimer = 0f;
            _nextContactTime = Time.time + spawnGraceSeconds;
            _nextOverheatTime = Time.time + spawnGraceSeconds + 0.55f;
            _isChargingOverheat = false;
            _isScorchingPlayer = false;
            _overheatChargeElapsed = 0f;
            _overheatFlashRemaining = 0f;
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
            _spawnedAtTime = Time.time;
            _nextContactTime = Time.time + spawnGraceSeconds;
            _nextOverheatTime = Time.time + spawnGraceSeconds + 0.55f;
            EnsureVisuals();
        }

        private void OnDestroy()
        {
            if (_ringMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_ringMaterial);
                else
                    DestroyImmediate(_ringMaterial);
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
            if (_defeated || PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f || Time.deltaTime <= 0f)
                return;

            StepBehavior(Time.deltaTime);
            UpdateVisuals();
        }

        public void StepCombatForTest(float dt)
        {
            if (_defeated)
                return;

            StepBehavior(Mathf.Max(0f, dt));
        }

        private void StepBehavior(float dt)
        {
            if (_contamination == null)
                _contamination = FindAnyObjectByType<ContaminationSystem>();

            if (_overheatFlashRemaining > 0f)
                _overheatFlashRemaining = Mathf.Max(0f, _overheatFlashRemaining - dt);

            Vector2 current = transform.position;
            if (!_enteredPlayableBounds && IsInsidePlayableBounds(current))
                _enteredPlayableBounds = true;

            DropletController nearest = GetNearestDroplet();
            Vector2 toPlayer = nearest != null
                ? (Vector2)nearest.transform.position - current
                : Vector2.zero;
            float distToPlayer = toPlayer.magnitude;
            Vector2 toPlayerDir = distToPlayer > 0.001f ? toPlayer / distToPlayer : Vector2.zero;
            bool farFromPlayer = nearest != null && distToPlayer > 6.8f;

            Vector2 moveDir;
            float speedMult = 1f;
            if (!_enteredPlayableBounds || farFromPlayer)
            {
                moveDir = toPlayerDir.sqrMagnitude > 0.001f
                    ? toPlayerDir
                    : (_playableBounds != null
                        ? ((Vector2)_playableBounds.bounds.center - current).normalized
                        : Vector2.zero);
                speedMult = !_enteredPlayableBounds ? 1.60f : 1.45f;
            }
            else if (_isChargingOverheat)
            {
                // Slow menacing lock-on while charging the thermal burst.
                moveDir = distToPlayer > 0.55f ? toPlayerDir : Vector2.zero;
                speedMult = 0.28f;
            }
            else if (nearest != null && distToPlayer < 0.72f)
            {
                // Strafe/pressure around the player instead of sitting dead still on top of them.
                Vector2 perp = new Vector2(-toPlayerDir.y, toPlayerDir.x);
                moveDir = (perp * 0.75f - toPlayerDir * 0.45f).normalized;
                speedMult = 0.90f;
            }
            else
            {
                Vector2 wetDir = ChooseWettestDirection(current);
                if (nearest != null && distToPlayer <= 4.2f && toPlayerDir.sqrMagnitude > 0.001f)
                    moveDir = (wetDir * 0.45f + toPlayerDir * 0.55f).normalized;
                else
                    moveDir = wetDir;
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

            // Recompute after movement for accurate combat checks
            current = transform.position;
            if (nearest != null)
            {
                toPlayer = (Vector2)nearest.transform.position - current;
                distToPlayer = toPlayer.magnitude;
            }

            bool graceEnded = Time.time >= _spawnedAtTime + spawnGraceSeconds;
            StepThermalCombat(dt, nearest, toPlayer, distToPlayer, graceEnded);
        }

        private void StepThermalCombat(
            float dt,
            DropletController nearest,
            Vector2 toPlayer,
            float distToPlayer,
            bool graceEnded)
        {
            _isScorchingPlayer = false;
            if (nearest == null || !graceEnded)
            {
                _auraExposureTimer = Mathf.Max(0f, _auraExposureTimer - dt * 1.5f);
                return;
            }

            float playerRadius = nearest.CurrentRadius;
            float auraReach = dryRadius + playerRadius;
            bool insideAura = distToPlayer <= auraReach;

            // 1. Overheat Thermal Pulse Attack (Telegraph -> Blast -> Recoil)
            if (_isChargingOverheat)
            {
                _overheatChargeElapsed += dt;
                if (Time.time >= _nextSizzleVfxTime)
                {
                    _nextSizzleVfxTime = Time.time + 0.14f;
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        transform.position,
                        new Color(1.65f, 0.72f, 0.22f, 1f),
                        3,
                        0.85f);
                }

                if (_overheatChargeElapsed >= overheatChargeDuration)
                    DetonateOverheatPulse();
            }
            else if (Time.time >= _nextOverheatTime && distToPlayer <= pulseTriggerRadius + playerRadius)
            {
                _isChargingOverheat = true;
                _overheatChargeElapsed = 0f;
                GlassfallAudioDirector.PlayHeatDryerCharge();
            }

            // 2. Continuous Thermal Aura Burn + Mass Evaporation
            if (insideAura)
            {
                _isScorchingPlayer = true;
                float evapMult = Mathf.Clamp(nearest.LiquidWarmEvaporationMultiplier, 0.4f, 1.8f);

                // Gently boil off droplet mass while trapped inside the heat field
                if (auraMassEvapPerSecond > 0f && nearest.CurrentMass > SafeMassFloor)
                {
                    float nextMass = Mathf.Max(
                        SafeMassFloor,
                        nearest.CurrentMass - auraMassEvapPerSecond * evapMult * dt);
                    nearest.SetMass(nextMass);
                }

                if (Time.time >= _nextSizzleVfxTime && !_isChargingOverheat)
                {
                    _nextSizzleVfxTime = Time.time + 0.28f;
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        nearest.transform.position,
                        new Color(1.55f, 0.68f, 0.20f, 0.92f),
                        2,
                        0.72f);
                }

                _auraExposureTimer += dt;
                if (_auraExposureTimer >= auraScorchInterval)
                {
                    _auraExposureTimer -= auraScorchInterval;
                    float tickDamage = auraContaminationPerTick * Mathf.Lerp(1f, evapMult, 0.65f);
                    _contamination?.ApplyMinorContaminationHit(tickDamage);
                    GlassfallAudioDirector.PlayHeatDryerSizzle();
                }
            }
            else
            {
                _auraExposureTimer = Mathf.Max(0f, _auraExposureTimer - dt * 1.4f);
            }

            // 3. Direct Core Contact Scorch & Bounce (never sits harmlessly on top of player)
            if (Time.time >= _nextContactTime && distToPlayer <= interactionRadius + playerRadius)
            {
                _nextContactTime = Time.time + contactCooldown;
                float evapMult = Mathf.Clamp(nearest.LiquidWarmEvaporationMultiplier, 0.4f, 1.8f);
                _contamination?.ApplyMinorContaminationHit(contactContamination * Mathf.Lerp(1f, evapMult, 0.4f));
                GlassfallAudioDirector.PlayHeatDryerSizzle();
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    nearest.transform.position,
                    new Color(1.65f, 0.58f, 0.16f, 1f),
                    5,
                    1.05f);

                Vector2 awayDir = distToPlayer > 0.001f ? -toPlayer / distToPlayer : Vector2.right;
                transform.position = Constrain((Vector2)transform.position + awayDir * 1.25f);
            }
        }

        private void DetonateOverheatPulse()
        {
            _isChargingOverheat = false;
            _overheatChargeElapsed = 0f;
            _nextOverheatTime = Time.time + overheatCooldown;
            _overheatFlashRemaining = 0.28f;

            Vector2 center = transform.position;
            float blastRadius = dryRadius * 1.08f;

            CombatVfxDirector.GetOrCreate()?.PlayHeatPulseBurst(center, blastRadius);
            GlassfallAudioDirector.PlayHeatDryerPulse();

            // Check both primary & mirror droplets inside the thermal blast (deduplicate contamination when split)
            bool hitAny = false;
            bool contaminationApplied = false;
            Vector2 recoilFrom = Vector2.zero;
            if (_linkSystem != null && _linkSystem.SplitSystem != null)
            {
                hitAny |= TryApplyOverheatHit(_linkSystem.SplitSystem.PrimaryController, center, blastRadius, ref recoilFrom, ref contaminationApplied);
                if (_linkSystem.IsSplit)
                    hitAny |= TryApplyOverheatHit(_linkSystem.SplitSystem.MirrorController, center, blastRadius, ref recoilFrom, ref contaminationApplied);
            }

            // Also evaporate a stronger burst of wet trails around the dryer
            _wetnessField?.EvaporateWorld(center, blastRadius * 1.15f, 0.55f);

            if (hitAny && recoilFrom.sqrMagnitude > 0.0001f)
            {
                Vector2 away = (center - recoilFrom).normalized;
                transform.position = Constrain(center + away * 0.95f);
            }
        }

        private bool TryApplyOverheatHit(
            DropletController droplet,
            Vector2 center,
            float blastRadius,
            ref Vector2 hitOrigin,
            ref bool contaminationApplied)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return false;

            Vector2 pos = droplet.transform.position;
            float dist = Vector2.Distance(center, pos);
            if (dist > blastRadius + droplet.CurrentRadius)
                return false;

            float evapMult = Mathf.Clamp(droplet.LiquidWarmEvaporationMultiplier, 0.4f, 1.8f);
            if (!contaminationApplied)
            {
                contaminationApplied = true;
                _contamination?.ApplyMinorContaminationHit(overheatContamination * Mathf.Lerp(1f, evapMult, 0.5f));
            }
            if (droplet.CurrentMass > SafeMassFloor)
            {
                droplet.SetMass(Mathf.Max(SafeMassFloor, droplet.CurrentMass - 0.55f * evapMult));
            }
            hitOrigin = pos;
            return true;
        }

        private DropletController GetNearestDroplet()
        {
            if (_linkSystem == null || _linkSystem.SplitSystem == null)
                return null;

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
            vfx?.PlayEnemyDeathBurst(
                transform.position,
                _spriteVisual,
                new Color(1.55f, 0.55f, 0.16f, 1f),
                new Color(1.65f, 1.25f, 0.45f, 1f),
                scale: 1.15f,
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
            ConfigureRing(_heatAuraRing, dryRadius, 0.055f, 3);

            GameObject telegraphObj = new GameObject("HeatOverheatTelegraph");
            telegraphObj.transform.SetParent(transform, false);
            _overheatTelegraphRing = telegraphObj.AddComponent<LineRenderer>();
            ConfigureRing(_overheatTelegraphRing, dryRadius, 0.085f, 4);
            _overheatTelegraphRing.enabled = false;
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

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (_isChargingOverheat ? 18f : 6.5f));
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
                _spriteVisual.SetCombatEmphasis(_isChargingOverheat || _overheatFlashRemaining > 0f, _takingLinkDamage);

            float charge01 = OverheatCharge01;
            float flash01 = Mathf.Clamp01(_overheatFlashRemaining / 0.28f);
            Color baseAura = _isScorchingPlayer
                ? new Color(1.55f, 0.48f, 0.12f, 0.42f + pulse * 0.22f)
                : new Color(1.25f, 0.42f, 0.10f, 0.24f + pulse * 0.14f);
            Color hotAura = new Color(1.75f, 0.86f, 0.28f, 0.78f + pulse * 0.18f);
            Color aura = Color.Lerp(baseAura, hotAura, Mathf.Max(charge01, flash01));

            _heatAuraRing.startColor = aura;
            _heatAuraRing.endColor = aura;
            float auraWidth = Mathf.Lerp(0.052f, 0.125f, Mathf.Max(charge01, flash01));
            _heatAuraRing.startWidth = auraWidth;
            _heatAuraRing.endWidth = auraWidth;
            float auraScale = _isChargingOverheat
                ? Mathf.Lerp(0.95f, 1.08f, charge01)
                : (0.95f + pulse * 0.06f + flash01 * 0.14f);
            _heatAuraRing.transform.localScale = new Vector3(auraScale, auraScale, 1f);

            if (_overheatTelegraphRing != null)
            {
                _overheatTelegraphRing.enabled = _isChargingOverheat;
                if (_isChargingOverheat)
                {
                    float fillScale = Mathf.Lerp(0.24f, 1.06f, charge01);
                    _overheatTelegraphRing.transform.localScale = new Vector3(fillScale, fillScale, 1f);
                    Color teleCol = Color.Lerp(
                        new Color(1.55f, 0.50f, 0.14f, 0.55f),
                        new Color(1.85f, 1.25f, 0.55f, 0.95f),
                        charge01);
                    _overheatTelegraphRing.startColor = teleCol;
                    _overheatTelegraphRing.endColor = teleCol;
                    float w = Mathf.Lerp(0.05f, 0.14f, charge01);
                    _overheatTelegraphRing.startWidth = w;
                    _overheatTelegraphRing.endWidth = w;
                }
            }
        }
    }
}
