using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    [RequireComponent(typeof(ArcHunter))]
    public sealed class ArcHunterVisual : MonoBehaviour
    {
        private const string EntityCoreShaderName = "Glassfall/GlassEntityCore";
        private const string DropletsSortingLayerName = "Droplets";

        private static readonly int EntityModeId = Shader.PropertyToID("_EntityMode");
        private static readonly int Health01Id = Shader.PropertyToID("_Health01");
        private static readonly int Conductivity01Id = Shader.PropertyToID("_Conductivity01");
        private static readonly int Telegraph01Id = Shader.PropertyToID("_Telegraph01");
        private static readonly int HitFlash01Id = Shader.PropertyToID("_HitFlash01");

        [Header("Atmospheric Glass Visual")]
        [SerializeField] private bool useGlassLightVisual = true;

        [Header("References")]
        [SerializeField] private MicroBuildChoiceController buildController;
        [SerializeField] private SplitLinkCombat combat;
        [SerializeField] private SpriteRenderer authoredSprite;

        [Range(12, 64)]
        [SerializeField] private int segments = 28;

        [Min(0.01f)]
        [SerializeField] private float ringWidth = 0.10f;

        [SerializeField] private Color idleColor =
            new Color(1f, 0.44f, 0.35f, 0.95f);

        [SerializeField] private Color conductiveColor =
            new Color(0.25f, 0.95f, 1f, 1f);

        [SerializeField] private Color hitColor =
            new Color(0.45f, 0.95f, 1f, 1f);

        [SerializeField] private Color conductiveHitColor =
            new Color(0.92f, 1f, 1f, 1f);

        [SerializeField] private Color capacitorHitColor =
            new Color(1f, 0.84f, 0.30f, 1f);

        [SerializeField] private Color telegraphColor =
            new Color(1f, 0.82f, 0.22f, 1f);

        [SerializeField] private Color commitColor =
            new Color(1f, 0.96f, 0.75f, 1f);

        [SerializeField] private Color defeatedColor =
            new Color(0.5f, 0.75f, 0.85f, 0.22f);

        [Header("Combat Readability")]
        [Range(0f, 1f)]
        [SerializeField] private float ringAlphaMultiplier = 0.58f;

        [SerializeField] private Color hitFlashColor =
            new Color(0.85f, 1f, 1f, 1f);

        [Range(1f, 1.5f)]
        [SerializeField] private float hitPunchScale = 1.12f;

        [Min(0.01f)]
        [SerializeField] private float hitPunchDuration = 0.13f;

        [Header("Health Readability")]
        [SerializeField] private Color depletedHealthTint =
            new Color(0.42f, 0.58f, 0.62f, 1f);
        [Range(0f, 1f)]
        [SerializeField] private float healthDepletionTintStrength = 0.50f;
        [Range(0.2f, 1f)]
        [SerializeField] private float minimumHealthAlpha = 0.68f;

        [Header("Conduction Output Readability")]
        [SerializeField] private bool showConductionOutput = false;
        [Min(0.01f)]
        [SerializeField] private float outputSmoothTime = 0.22f;
        [Min(0f)]
        [SerializeField] private float outputHoldSeconds = 0.15f;
        [Min(0.01f)]
        [SerializeField] private float outputFadeSeconds = 0.70f;
        [SerializeField] private Vector2 outputScreenOffset =
            new Vector2(0f, -48f);

        [SerializeField] private int ringSortingOrder = 4;
        [SerializeField] private int spriteSortingOrder = 5;

        private ArcHunter _hunter;
        private LineRenderer _line;
        private LineRenderer _telegraphBeam;
        private Material _runtimeMaterial;
        private Material _coreMaterial;
        private PixelEnemySpriteVisual _stalkerSpriteVisual;
        private Vector3 _spriteBaseScale;
        private Color _spriteBaseColor = Color.white;
        private float _hitPunchRemaining;
        private bool _wasTakingLinkDamage;
        private bool _spriteStateCaptured;
        private float _smoothedOutputPerSecond;
        private float _outputSmoothVelocity;
        private float _outputAlpha;
        private float _lastOutputContactTime = -100f;
        private GUIStyle _outputStyle;
        private GUIStyle _outputShadowStyle;
        private GUIStyle _bossNameStyle;
        private GUIStyle _bossBadgeStyle;
        private GUIStyle _bossHpValueStyle;
        private GUIStyle _bossPatternPillStyle;
        private GUIStyle _bossStaggerLabelStyle;
        private GUIStyle _bossPopupStyle;

        private struct FloatingBossPopup
        {
            public Vector2 WorldPos;
            public string Text;
            public BossPopupKind Kind;
            public float Elapsed;
            public float Duration;
        }

        private readonly System.Collections.Generic.List<FloatingBossPopup> _bossPopups =
            new System.Collections.Generic.List<FloatingBossPopup>(16);
        private float _displayedStagger01;

        private bool _wasDefeated;
        private float _entranceElapsed;
        private bool _entranceRevealTriggered;
        private float _displayedHealth01;
        private float _drainHealth01;
        private float _nextHitSparkTime;
        private float _nextAfterimageTime;
        private Vector3 _spriteBaseLocalPos;
        private Glassfall.Gameplay.Droplet.DropletSplitSystem _cachedPlayerSplit;

        private const float EntranceDuration = 0.55f;

        public void ConfigureReadability(
            MicroBuildChoiceController controller,
            SplitLinkCombat combatSource)
        {
            buildController = controller;
            combat = combatSource;
        }

        public void ConfigureCombatReadability(
            SpriteRenderer sprite,
            float newRingWidth = 0.065f,
            float newRingAlphaMultiplier = 0.58f,
            int newRingSortingOrder = 4,
            int newSpriteSortingOrder = 5)
        {
            authoredSprite = sprite;
            ringWidth = Mathf.Max(0.01f, newRingWidth);
            ringAlphaMultiplier = Mathf.Clamp01(newRingAlphaMultiplier);
            ringSortingOrder = newRingSortingOrder;
            spriteSortingOrder = newSpriteSortingOrder;
            ApplyLayering();
        }

        public void ConfigureHealthReadability(
            Color depletionTint,
            float tintStrength = 0.50f,
            float minimumAlpha = 0.68f)
        {
            depletedHealthTint = depletionTint;
            healthDepletionTintStrength = Mathf.Clamp01(tintStrength);
            minimumHealthAlpha = Mathf.Clamp(minimumAlpha, 0.2f, 1f);
        }

        public void ConfigureConductionOutputReadability(
            bool enabled = true,
            float smoothTime = 0.22f,
            float holdSeconds = 0.15f,
            float fadeSeconds = 0.70f)
        {
            showConductionOutput = enabled;
            outputSmoothTime = Mathf.Max(0.01f, smoothTime);
            outputHoldSeconds = Mathf.Max(0f, holdSeconds);
            outputFadeSeconds = Mathf.Max(0.01f, fadeSeconds);
        }

        private void Awake()
        {
            _hunter = GetComponent<ArcHunter>();
            if (_hunter != null && _hunter.IsWorldBoss && GetComponent<WorldBossCrownVisual>() == null)
                gameObject.AddComponent<WorldBossCrownVisual>();
            _stalkerSpriteVisual = GetComponent<PixelEnemySpriteVisual>();
            if (_stalkerSpriteVisual == null)
                _stalkerSpriteVisual = gameObject.AddComponent<PixelEnemySpriteVisual>();
            _stalkerSpriteVisual.Configure(PixelEnemyArchetype.GlassStalker, 1.32f);
            _line = GetComponent<LineRenderer>();

            if (buildController == null)
                buildController = FindAnyObjectByType<MicroBuildChoiceController>();
            if (combat == null)
                combat = FindAnyObjectByType<SplitLinkCombat>();
            _cachedPlayerSplit = FindAnyObjectByType<Glassfall.Gameplay.Droplet.DropletSplitSystem>();

            CacheAuthoredSprite();
            ConfigureRenderer();
            EnsureTelegraphBeam();
            RebuildCircle();
        }

        private void OnEnable()
        {
            _wasDefeated = _hunter != null && _hunter.IsDefeated;
            _entranceElapsed = 0f;
            _entranceRevealTriggered = false;
            _displayedHealth01 = 0f;
            _drainHealth01 = 0f;
            _displayedStagger01 = 0f;
            _bossPopups.Clear();

            if (_hunter != null)
            {
                _hunter.BossCombatPopup -= HandleBossCombatPopup;
                _hunter.BossCombatPopup += HandleBossCombatPopup;
            }

            if (Application.isPlaying && _hunter != null && !_hunter.IsDefeated && !_hunter.IsWorldBoss)
            {
                if (authoredSprite != null)
                    authoredSprite.enabled = true;
                CombatVfxDirector.GetOrCreate()?.PlayEntranceBuildUp(
                    transform.position,
                    new Color(1.45f, 0.48f, 0.22f, 1f),
                    new Color(1.65f, 1.25f, 0.35f, 1f),
                    EntranceDuration);
            }
        }

        private void OnDisable()
        {
            if (_hunter != null)
                _hunter.BossCombatPopup -= HandleBossCombatPopup;
        }

        private void HandleBossCombatPopup(BossCombatPopupEvent evt)
        {
            float dur = evt.Kind == BossPopupKind.StaggerBreak || evt.Kind == BossPopupKind.PunishOpen
                ? 1.15f
                : evt.Kind == BossPopupKind.CoreCrit || evt.Kind == BossPopupKind.StaggerCrit
                    ? 0.78f
                    : 0.65f;

            Vector2 jitter = new Vector2(
                UnityEngine.Random.Range(-0.28f, 0.28f),
                UnityEngine.Random.Range(0.08f, 0.32f));

            if (_bossPopups.Count >= 16)
                _bossPopups.RemoveAt(0);

            _bossPopups.Add(new FloatingBossPopup
            {
                WorldPos = evt.WorldPosition + jitter,
                Text = evt.Text,
                Kind = evt.Kind,
                Elapsed = 0f,
                Duration = dur
            });
        }

        private void Update()
        {
            if (_hunter == null || _line == null)
                return;

            UpdateBossPopupsAndStaggerUi(Time.unscaledDeltaTime);

            if (_hunter.IsDefeated)
            {
                if (!_wasDefeated)
                {
                    _wasDefeated = true;
                    CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                    bool triggerExtraHitstop = !_hunter.IsWorldBoss || _hunter.BossState != BossFightState.Dying;
                    if (!_hunter.IsWorldBoss && _stalkerSpriteVisual != null)
                    {
                        vfx?.PlayEnemyDeathBurst(
                            transform.position,
                            _stalkerSpriteVisual,
                            new Color(1.50f, 0.48f, 0.20f, 1f),
                            new Color(0.55f, 1.55f, 1.70f, 1f),
                            scale: 1.25f,
                            isBoss: triggerExtraHitstop);
                    }
                    else
                    {
                        vfx?.PlayEnemyShatter(
                            transform.position,
                            new Color(1.50f, 0.48f, 0.20f, 1f),
                            new Color(0.55f, 1.55f, 1.70f, 1f),
                            scale: 1.35f,
                            isBoss: triggerExtraHitstop);
                    }

                    if (_cachedPlayerSplit == null)
                        _cachedPlayerSplit = FindAnyObjectByType<Glassfall.Gameplay.Droplet.DropletSplitSystem>();
                    if (_cachedPlayerSplit != null && _cachedPlayerSplit.PrimaryTransform != null)
                    {
                        vfx?.PlayMassOrbsToTarget(
                            transform.position,
                            _cachedPlayerSplit.PrimaryTransform,
                            6);
                    }
                }

                _smoothedOutputPerSecond = 0f;
                _outputSmoothVelocity = 0f;
                _outputAlpha = 0f;
                _line.startColor = defeatedColor;
                _line.endColor = defeatedColor;
                _line.startWidth = ringWidth;
                _line.endWidth = ringWidth;
                transform.localScale = Vector3.one * 0.75f;
                if (_telegraphBeam != null)
                    _telegraphBeam.enabled = false;
                if (authoredSprite != null)
                    authoredSprite.enabled = false;
                if (_stalkerSpriteVisual != null)
                    _stalkerSpriteVisual.SetHidden(true);
                RestoreAuthoredSprite();
                _wasTakingLinkDamage = false;
                return;
            }

            _wasDefeated = false;
            bool isWorldBoss = _hunter.IsWorldBoss;
            if (isWorldBoss && GetComponent<WorldBossCrownVisual>() == null)
                gameObject.AddComponent<WorldBossCrownVisual>();
            if (authoredSprite != null)
                authoredSprite.enabled = false;
            if (_line != null)
                _line.enabled = false;
            if (_stalkerSpriteVisual != null)
            {
                _stalkerSpriteVisual.SetHidden(isWorldBoss);
                if (!isWorldBoss)
                {
                    _stalkerSpriteVisual.SetCombatEmphasis(
                        _hunter.IsTelegraphing || _hunter.IsCommittingAttack,
                        _hunter.IsTakingLinkDamage);
                }
            }

            // Entrance build-up -> reveal burst & animated boss bar fill
            // (World Bosses use the full 8-stage BossEncounterDirector entrance instead of the 0.55s pop-in!)
            float entranceScale = 1f;
            if (!isWorldBoss && _entranceElapsed < EntranceDuration)
            {
                _entranceElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_entranceElapsed / EntranceDuration);
                float easeOutBack = 1f + 1.7f * Mathf.Pow(t - 1f, 3f) + 0.7f * Mathf.Pow(t - 1f, 2f);
                entranceScale = Mathf.Lerp(0.08f, 1f, Mathf.Clamp(easeOutBack, 0f, 1.22f));
                _displayedHealth01 = Mathf.Lerp(0f, _hunter.Health01, t * t * (3f - 2f * t));
                _drainHealth01 = _displayedHealth01;

                if (t >= 1f && !_entranceRevealTriggered)
                {
                    _entranceRevealTriggered = true;
                    CombatVfxDirector.GetOrCreate()?.PlayEntranceRevealBurst(
                        transform.position,
                        new Color(1.50f, 0.52f, 0.22f, 1f),
                        new Color(1.65f, 1.35f, 0.45f, 1f));
                }
            }
            else
            {
                BossEncounterDirector bossDirector = isWorldBoss ? BossEncounterDirector.Instance : null;
                float overrideFill = bossDirector != null ? bossDirector.BossBarFillOverride01 : -1f;
                if (overrideFill >= 0f)
                {
                    _displayedHealth01 = overrideFill;
                    _drainHealth01 = overrideFill;
                }
                else
                {
                    float targetHp = _hunter.Health01;
                    _displayedHealth01 = Mathf.MoveTowards(_displayedHealth01, targetHp, Time.deltaTime * 3.5f);
                    _drainHealth01 = Mathf.MoveTowards(_drainHealth01, targetHp, Time.deltaTime * 0.65f);
                }
            }

            bool takingLinkDamage = _hunter.IsTakingLinkDamage;
            if (takingLinkDamage && !_wasTakingLinkDamage)
                _hitPunchRemaining = hitPunchDuration;
            _wasTakingLinkDamage = takingLinkDamage;
            UpdateHitFeedback();
            UpdateConductionOutputFeedback();

            float conductivity = _hunter.Conductivity01;
            MicroBuildChoice selectedBuild =
                buildController != null
                    ? buildController.SelectedBuild
                    : MicroBuildChoice.None;

            Color idleStateColor = Color.Lerp(
                idleColor,
                conductiveColor,
                conductivity);

            Color hitStateColor = Color.Lerp(
                hitColor,
                conductiveHitColor,
                conductivity);

            float readabilityWidthMultiplier = 1f;

            ArcHunterCombatState combatState = _hunter.CombatState;
            float telegraph01 = _hunter.Telegraph01;
            if (combatState == ArcHunterCombatState.Telegraph)
            {
                idleStateColor = Color.Lerp(
                    idleStateColor,
                    telegraphColor,
                    0.35f + telegraph01 * 0.55f);
                readabilityWidthMultiplier += 0.20f +
                    telegraph01 * 0.30f;
            }
            else if (combatState == ArcHunterCombatState.CommitAttack)
            {
                idleStateColor = Color.Lerp(
                    idleStateColor,
                    commitColor,
                    0.75f);
                readabilityWidthMultiplier += 0.35f;
            }
            else if (combatState == ArcHunterCombatState.Recover)
            {
                idleStateColor = Color.Lerp(
                    idleStateColor,
                    conductiveColor,
                    0.25f);
                readabilityWidthMultiplier *= 0.82f;
            }

            if (selectedBuild == MicroBuildChoice.ConductiveFocus)
            {
                float emphasis = Mathf.Clamp01(conductivity);
                idleStateColor = Color.Lerp(
                    idleStateColor,
                    conductiveHitColor,
                    emphasis * 0.35f);
                hitStateColor = Color.Lerp(
                    hitStateColor,
                    Color.white,
                    emphasis * 0.25f);
                readabilityWidthMultiplier += emphasis * 0.30f;
            }
            else if (selectedBuild == MicroBuildChoice.Capacitor &&
                     _hunter.IsTakingLinkDamage)
            {
                float charge =
                    combat != null ? combat.CapacitorCharge01 : 0f;
                hitStateColor = Color.Lerp(
                    hitStateColor,
                    capacitorHitColor,
                    charge);
                readabilityWidthMultiplier += charge * 0.20f;
            }

            Color color = takingLinkDamage
                ? hitStateColor
                : idleStateColor;
            color.a *= ringAlphaMultiplier;

            if (_hunter.IsMiniBoss && _hunter.ActiveMiniBossMutation != MiniBossMutation.None)
            {
                Color mutAccent = WaveEncounterRules.GetMiniBossMutationAccent(_hunter.ActiveMiniBossMutation);
                if (_hunter.IsMiniBossArmorIntact)
                {
                    float armorPulse = 0.72f + 0.25f * Mathf.Sin(Time.time * 7f);
                    Color armorCol = WaveEncounterRules.GetMiniBossMutationAccent(MiniBossMutation.Armored);
                    color = new Color(armorCol.r * 1.1f, armorCol.g * 1.15f, armorCol.b * 1.2f, armorPulse);
                    readabilityWidthMultiplier *= 1.45f;
                }
                else
                {
                    color = Color.Lerp(color, new Color(mutAccent.r, mutAccent.g, mutAccent.b, 0.78f), 0.55f);
                    readabilityWidthMultiplier *= 1.15f;
                }
            }

            _line.startColor = color;
            _line.endColor = color;
            _line.startWidth = ringWidth * readabilityWidthMultiplier;
            _line.endWidth = ringWidth * readabilityWidthMultiplier;

            float conductivePulse = 1f +
                Mathf.Sin(Time.time * 10f) *
                0.025f *
                conductivity;

            if (selectedBuild == MicroBuildChoice.ConductiveFocus)
            {
                conductivePulse +=
                    Mathf.Sin(Time.time * 15f) *
                    0.018f *
                    conductivity;
            }

            float hitPulse = takingLinkDamage
                ? 1f + Mathf.Sin(Time.time * 24f) * 0.06f
                : 1f;

            float combatPulse = 1f;
            if (combatState == ArcHunterCombatState.Telegraph)
            {
                combatPulse += Mathf.Sin(Time.time * 20f) * 0.035f +
                    0.035f * telegraph01;
            }
            else if (combatState == ArcHunterCombatState.CommitAttack)
            {
                combatPulse = 1.10f;
            }
            else if (combatState == ArcHunterCombatState.Recover)
            {
                combatPulse = 0.94f;
            }

            float miniBossScale = _hunter.MiniBossScaleMultiplier;
            _stalkerSpriteVisual?.SetWorldSizeMultiplier(miniBossScale);
            transform.localScale =
                Vector3.one * conductivePulse * hitPulse * combatPulse * entranceScale * miniBossScale;

            // Continuous cutting sparks + micro hit-jitter while link slices the hunter
            if (takingLinkDamage)
            {
                if (Time.time >= _nextHitSparkTime)
                {
                    _nextHitSparkTime = Time.time + 0.075f;
                    Color sparkCol = conductivity > 0.1f
                        ? new Color(0.65f, 1.60f, 1.75f, 1f)
                        : new Color(1.55f, 1.10f, 0.45f, 1f);
                    CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                        transform.position,
                        sparkCol,
                        3,
                        1.05f);
                }

                if (authoredSprite != null && _spriteStateCaptured)
                {
                    float jitterX = Mathf.Sin(Time.time * 62f) * 0.032f;
                    float jitterY = Mathf.Cos(Time.time * 74f) * 0.026f;
                    authoredSprite.transform.localPosition =
                        _spriteBaseLocalPos + new Vector3(jitterX, jitterY, 0f);
                }
            }
            else if (authoredSprite != null && _spriteStateCaptured)
            {
                // Telegraph anticipation: coil slightly backward away from locked target
                Vector3 anticipationOffset = Vector3.zero;
                if (combatState == ArcHunterCombatState.Telegraph && _hunter.LockedTarget != null)
                {
                    Vector2 toTarget = (Vector2)_hunter.LockedTarget.transform.position - (Vector2)transform.position;
                    if (toTarget.sqrMagnitude > 0.001f)
                    {
                        Vector2 pullBack = -toTarget.normalized * (0.14f * telegraph01);
                        anticipationOffset = new Vector3(pullBack.x, pullBack.y, 0f);
                    }
                }

                authoredSprite.transform.localPosition = _spriteBaseLocalPos + anticipationOffset;
            }

            // Dash ghost afterimages during CommitAttack
            if (combatState == ArcHunterCombatState.CommitAttack && Time.time >= _nextAfterimageTime)
            {
                _nextAfterimageTime = Time.time + 0.055f;
                Vector2 dir = _hunter.CommittedAttackDirection;
                float angle = dir.sqrMagnitude > 0.001f
                    ? Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg
                    : 0f;
                CombatVfxDirector.GetOrCreate()?.PlayAfterimageGhost(
                    transform.position,
                    angle,
                    new Vector3(0.72f, 0.42f, 1f),
                    new Color(1.45f, 0.92f, 0.30f, 0.48f),
                    0.26f);
            }

            if (_hitPunchRemaining <= 0f)
                ApplyCombatStateSpriteFeedback(combatState, telegraph01);

            UpdateGlassCoreVisual(combatState, telegraph01, conductivity);
            UpdateTelegraphBeam(combatState, telegraph01);
        }

        private void EnsureGlassCoreVisual()
        {
            if (!useGlassLightVisual || authoredSprite == null)
                return;

            Shader shader = Shader.Find(EntityCoreShaderName);
            if (shader == null)
                return;

            if (_coreMaterial == null)
            {
                _coreMaterial = new Material(shader)
                {
                    name = "ArcHunter_GlassCoreMat"
                };
                _coreMaterial.SetFloat(EntityModeId, 0f);
            }

            authoredSprite.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
            authoredSprite.sharedMaterial = _coreMaterial;
            authoredSprite.color = Color.white;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                authoredSprite.sortingLayerName = DropletsSortingLayerName;
                authoredSprite.sortingOrder = 1;
            }
        }

        private void UpdateGlassCoreVisual(
            ArcHunterCombatState combatState,
            float telegraph01,
            float conductivity)
        {
            if (_coreMaterial == null || _hunter == null || authoredSprite == null || !authoredSprite.enabled)
                return;

            float visualTelegraph = combatState == ArcHunterCombatState.CommitAttack
                ? 1f
                : telegraph01;
            float hitFlash = _hitPunchRemaining > 0f
                ? Mathf.Clamp01(_hitPunchRemaining / Mathf.Max(hitPunchDuration, 0.01f))
                : (_hunter.IsTakingLinkDamage ? 0.30f : 0f);

            _coreMaterial.SetFloat(Health01Id, _hunter.Health01);
            _coreMaterial.SetFloat(Conductivity01Id, conductivity);
            _coreMaterial.SetFloat(Telegraph01Id, visualTelegraph);
            _coreMaterial.SetFloat(HitFlash01Id, hitFlash);
        }

        private void EnsureTelegraphBeam()
        {
            if (_telegraphBeam != null)
                return;

            Transform existing = transform.Find("TelegraphBeam");
            GameObject beamObj = existing != null
                ? existing.gameObject
                : new GameObject("TelegraphBeam");
            if (existing == null)
                beamObj.transform.SetParent(transform, false);

            _telegraphBeam = beamObj.GetComponent<LineRenderer>();
            if (_telegraphBeam == null)
                _telegraphBeam = beamObj.AddComponent<LineRenderer>();

            _telegraphBeam.useWorldSpace = true;
            _telegraphBeam.positionCount = 2;
            _telegraphBeam.numCapVertices = 3;
            _telegraphBeam.sortingOrder = ringSortingOrder;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                _telegraphBeam.sortingLayerName = DropletsSortingLayerName;
                _telegraphBeam.sortingOrder = 0;
            }
            if (_runtimeMaterial != null)
                _telegraphBeam.sharedMaterial = _runtimeMaterial;
            _telegraphBeam.enabled = false;
        }

        private void UpdateTelegraphBeam(
            ArcHunterCombatState combatState,
            float telegraph01)
        {
            if (_telegraphBeam == null || _hunter == null)
                return;

            bool show = combatState == ArcHunterCombatState.Telegraph ||
                combatState == ArcHunterCombatState.CommitAttack;
            if (!show)
            {
                _telegraphBeam.enabled = false;
                return;
            }

            Vector2 origin = transform.position;
            Vector2 dir;
            if (combatState == ArcHunterCombatState.CommitAttack &&
                _hunter.CommittedAttackDirection.sqrMagnitude > 0.001f)
            {
                dir = _hunter.CommittedAttackDirection.normalized;
            }
            else if (_hunter.LockedTarget != null)
            {
                Vector2 offset = (Vector2)_hunter.LockedTarget.transform.position - origin;
                dir = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector2.right;
            }
            else
            {
                _telegraphBeam.enabled = false;
                return;
            }

            float length = combatState == ArcHunterCombatState.CommitAttack
                ? 2.2f
                : Mathf.Lerp(1.6f, 3.3f, telegraph01);
            float width = combatState == ArcHunterCombatState.CommitAttack
                ? 0.12f
                : Mathf.Lerp(0.14f, 0.055f, telegraph01);

            Color startCol = combatState == ArcHunterCombatState.CommitAttack
                ? new Color(1.6f, 1.4f, 0.7f, 0.92f)
                : Color.Lerp(
                    new Color(1.3f, 0.75f, 0.20f, 0.35f),
                    new Color(1.65f, 1.25f, 0.35f, 0.95f),
                    telegraph01);
            Color endCol = startCol;
            endCol.a *= 0.12f;

            _telegraphBeam.enabled = true;
            _telegraphBeam.startWidth = width;
            _telegraphBeam.endWidth = width * 0.45f;
            _telegraphBeam.startColor = startCol;
            _telegraphBeam.endColor = endCol;
            _telegraphBeam.SetPosition(0, origin);
            _telegraphBeam.SetPosition(1, origin + dir * length);
        }

        private void ConfigureRenderer()
        {
            _line.useWorldSpace = false;
            _line.loop = true;
            _line.startWidth = ringWidth;
            _line.endWidth = ringWidth;
            _line.numCornerVertices = 2;
            _line.sortingOrder = ringSortingOrder;

            Shader shader = Shader.Find(
                "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                _runtimeMaterial = new Material(shader)
                {
                    name = "ArcHunterVisual_Runtime"
                };
                _line.material = _runtimeMaterial;
            }

            ApplyLayering();
        }

        private void CacheAuthoredSprite()
        {
            if (authoredSprite == null)
            {
                Transform child = transform.Find("PixelSprite");
                if (child != null)
                    authoredSprite = child.GetComponent<SpriteRenderer>();
            }

            if (authoredSprite == null || _spriteStateCaptured)
                return;

            _spriteBaseScale = authoredSprite.transform.localScale;
            _spriteBaseLocalPos = authoredSprite.transform.localPosition;
            _spriteBaseColor = authoredSprite.color;
            _spriteStateCaptured = true;
        }

        private void ApplyLayering()
        {
            if (_line == null)
                _line = GetComponent<LineRenderer>();
            if (_line != null)
                _line.sortingOrder = ringSortingOrder;

            if (authoredSprite != null)
                authoredSprite.sortingOrder = spriteSortingOrder;
        }

        private void UpdateHitFeedback()
        {
            CacheAuthoredSprite();
            if (!_spriteStateCaptured)
                return;

            if (_hitPunchRemaining <= 0f)
            {
                RestoreAuthoredSprite();
                return;
            }

            _hitPunchRemaining = Mathf.Max(
                0f,
                _hitPunchRemaining - Time.deltaTime);
            float normalized = 1f -
                _hitPunchRemaining / Mathf.Max(hitPunchDuration, 0.01f);
            float envelope = Mathf.Sin(Mathf.Clamp01(normalized) * Mathf.PI);
            float scale = Mathf.Lerp(1f, hitPunchScale, envelope);
            authoredSprite.transform.localScale = _spriteBaseScale * scale;
            authoredSprite.color = Color.Lerp(
                GetHealthAdjustedSpriteColor(),
                hitFlashColor,
                envelope);
        }

        private void RestoreAuthoredSprite()
        {
            if (!_spriteStateCaptured || authoredSprite == null)
                return;

            authoredSprite.transform.localScale = _spriteBaseScale;
            authoredSprite.color = GetHealthAdjustedSpriteColor();
        }

        private void ApplyCombatStateSpriteFeedback(
            ArcHunterCombatState combatState,
            float telegraph01)
        {
            if (!_spriteStateCaptured || authoredSprite == null)
                return;

            float scale = 1f;
            Color healthAdjustedColor = GetHealthAdjustedSpriteColor();
            Color color = healthAdjustedColor;
            if (combatState == ArcHunterCombatState.Telegraph)
            {
                scale = 1f + 0.04f * telegraph01 +
                    Mathf.Sin(Time.time * 20f) * 0.025f;
                color = Color.Lerp(
                    healthAdjustedColor,
                    telegraphColor,
                    0.18f + telegraph01 * 0.34f);
            }
            else if (combatState == ArcHunterCombatState.CommitAttack)
            {
                scale = 1.10f;
                color = Color.Lerp(
                    healthAdjustedColor,
                    commitColor,
                    0.42f);
            }
            else if (combatState == ArcHunterCombatState.Recover)
            {
                scale = 0.95f;
                color = Color.Lerp(
                    healthAdjustedColor,
                    conductiveColor,
                    0.18f);
            }

            authoredSprite.transform.localScale = _spriteBaseScale * scale;
            authoredSprite.color = color;
        }


        private Color GetHealthAdjustedSpriteColor()
        {
            if (!_spriteStateCaptured || _hunter == null)
                return _spriteBaseColor;

            float damage01 = 1f - Mathf.Clamp01(_hunter.Health01);
            Color depleted = depletedHealthTint;
            depleted.a = _spriteBaseColor.a;
            Color color = Color.Lerp(
                _spriteBaseColor,
                depleted,
                damage01 * healthDepletionTintStrength);
            color.a = _spriteBaseColor.a * Mathf.Lerp(
                1f,
                minimumHealthAlpha,
                damage01);
            return color;
        }

        private void UpdateConductionOutputFeedback()
        {
            if (!showConductionOutput || combat == null || _hunter == null)
            {
                _smoothedOutputPerSecond = 0f;
                _outputSmoothVelocity = 0f;
                _outputAlpha = 0f;
                return;
            }

            float rawOutput = Mathf.Max(
                0f,
                combat.CurrentAppliedOutputPerSecond);
            float deltaTime = Mathf.Max(0f, Time.unscaledDeltaTime);
            bool hasContact = combat.IsApplyingLinkDamage;

            _smoothedOutputPerSecond = Mathf.SmoothDamp(
                _smoothedOutputPerSecond,
                hasContact ? rawOutput : 0f,
                ref _outputSmoothVelocity,
                Mathf.Max(0.01f, outputSmoothTime),
                Mathf.Infinity,
                deltaTime);

            if (hasContact)
            {
                _lastOutputContactTime = Time.unscaledTime;
                _outputAlpha = Mathf.MoveTowards(
                    _outputAlpha,
                    1f,
                    deltaTime / Mathf.Max(0.01f, outputSmoothTime));
                return;
            }

            if (Time.unscaledTime - _lastOutputContactTime <=
                Mathf.Max(0f, outputHoldSeconds))
            {
                return;
            }

            _outputAlpha = Mathf.MoveTowards(
                _outputAlpha,
                0f,
                deltaTime / Mathf.Max(0.01f, outputFadeSeconds));
        }

        private void UpdateBossPopupsAndStaggerUi(float dt)
        {
            if (_hunter != null && _hunter.IsWorldBoss)
            {
                _displayedStagger01 = Mathf.MoveTowards(_displayedStagger01, _hunter.BossStagger01, dt * 4.5f);
            }

            for (int i = _bossPopups.Count - 1; i >= 0; i--)
            {
                FloatingBossPopup p = _bossPopups[i];
                p.Elapsed += dt;
                if (p.Elapsed >= p.Duration)
                    _bossPopups.RemoveAt(i);
                else
                    _bossPopups[i] = p;
            }
        }

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (_hunter == null || _hunter.IsDefeated)
                return;

            DrawBossHealthBar();
            DrawBossCombatPopups();

            if (!showConductionOutput || _outputAlpha <= 0.01f)
                return;

            Camera camera = Camera.main;
            if (camera == null)
                return;

            Vector3 screen = camera.WorldToScreenPoint(transform.position);
            if (screen.z <= 0f)
                return;

            EnsureOutputStyles();
            const float width = 190f;
            const float height = 26f;
            float x = screen.x - width * 0.5f + outputScreenOffset.x;
            float y = Screen.height - screen.y - height * 0.5f +
                outputScreenOffset.y;
            Rect rect = new Rect(x, y, width, height);
            string label = $"İLETİM {_smoothedOutputPerSecond:0.0}/sn";

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f * _outputAlpha);
            GUI.Label(
                new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height),
                label,
                _outputShadowStyle);
            GUI.color = new Color(0.82f, 1f, 1f, _outputAlpha);
            GUI.Label(rect, label, _outputStyle);
            GUI.color = previous;
        }

        private void DrawBossHealthBar()
        {
            if (PauseMenuOverlay.IsPaused || RunSummaryOverlay.IsSummaryOpen)
                return;

            bool isWorldBoss = _hunter.IsWorldBoss;
            BossEncounterDirector bossDirector = isWorldBoss ? BossEncounterDirector.Instance : null;
            if (isWorldBoss && bossDirector != null && bossDirector.IsBossFightOrIntroActive && !bossDirector.ShouldShowBossBar)
                return;

            EnsureOutputStyles();

            if (isWorldBoss)
            {
                DrawWorldBossMonumentalBar(bossDirector);
                return;
            }

            bool isMiniBoss = _hunter.IsMiniBoss;
            float barWidth = isMiniBoss
                ? Mathf.Min(448f, Screen.width * 0.38f)
                : Mathf.Min(400f, Screen.width * 0.34f);
            const float panelHeight = 52f;
            float left = (Screen.width - barWidth) * 0.5f;
            const float top = 16f;
            Rect panelRect = new Rect(left, top, barWidth, panelHeight);

            Color accent;
            MiniBossMutation mutation = isMiniBoss ? _hunter.ActiveMiniBossMutation : MiniBossMutation.None;
            if (isMiniBoss)
            {
                if (_hunter.IsTelegraphing || _hunter.IsCommittingAttack)
                    accent = new Color(1f, 0.34f, 0.24f, 0.98f);
                else if (mutation != MiniBossMutation.None)
                    accent = WaveEncounterRules.GetMiniBossMutationAccent(mutation);
                else
                    accent = new Color(1f, 0.72f, 0.24f, 0.96f);
            }
            else
            {
                accent = _hunter.IsTelegraphing || _hunter.IsCommittingAttack
                    ? new Color(1f, 0.80f, 0.25f, 0.95f)
                    : new Color(1f, 0.44f, 0.24f, 0.92f);
            }

            GlassUiTheme.DrawGlassPanel(panelRect, accent, topAccent: true);

            string titleLabel;
            if (isMiniBoss)
            {
                string mutLabel = WaveEncounterRules.GetMiniBossMutationLabelTr(mutation);
                string secLabel = WaveEncounterRules.GetMiniBossMutationLabelTr(_hunter.SecondaryMiniBossMutation);
                if (!string.IsNullOrEmpty(mutLabel))
                {
                    string combinedMut = !string.IsNullOrEmpty(secLabel)
                        ? $"{mutLabel} + {secLabel}"
                        : mutLabel;
                    string armorSuffix = _hunter.HasMiniBossMutation(MiniBossMutation.Armored) && !_hunter.IsMiniBossArmorIntact
                        ? " (KIRIK)"
                        : string.Empty;
                    titleLabel = $"★ MİNİ-BOSS  ·  {combinedMut}{armorSuffix}";
                }
                else
                {
                    titleLabel = _hunter.MovementMode switch
                    {
                        ArcHunterMovementMode.Strafe => "★ MİNİ-BOSS  ·  ARK AVCISI  ·  YAN SÜZÜLME",
                        ArcHunterMovementMode.WetRoutePressure => "★ MİNİ-BOSS  ·  ARK AVCISI  ·  ISLAK ROTA",
                        _ => "★ MİNİ-BOSS  ·  ARK AVCISI  ·  TAKİP"
                    };
                }
            }
            else
            {
                titleLabel = _hunter.MovementMode switch
                {
                    ArcHunterMovementMode.Strafe => "ARK AVCISI  ·  YAN SÜZÜLME",
                    ArcHunterMovementMode.WetRoutePressure => "ARK AVCISI  ·  ISLAK ROTA",
                    _ => "ARK AVCISI  ·  TAKİP"
                };
            }

            GUI.Label(
                new Rect(panelRect.x + 14f, panelRect.y + 7f, panelRect.width - 28f, 22f),
                titleLabel,
                _bossNameStyle);

            Rect trackRect = new Rect(
                panelRect.x + 14f,
                panelRect.y + 32f,
                panelRect.width - 28f,
                9f);

            Color prev = GUI.color;
            Color fillCol = _hunter.Conductivity01 > 0.15f
                ? Color.Lerp(accent, new Color(0.32f, 0.95f, 1f, 1f), _hunter.Conductivity01 * 0.55f)
                : accent;

            if (_drainHealth01 > _displayedHealth01 + 0.002f)
            {
                GlassUiTheme.DrawGlassBar(trackRect, _drainHealth01, new Color(1f, 0.88f, 0.55f, 0.55f));
            }
            GlassUiTheme.DrawGlassBar(trackRect, _displayedHealth01, fillCol);
            GUI.color = prev;
        }

        private void DrawWorldBossMonumentalBar(BossEncounterDirector bossDirector)
        {
            // Stage 5 (THE BOSS BAR) + Part 2 Steps 6/10 + Part 3 Steps 1/2/6 (Phase Markers, Checkpoint, Immune, Desperation)
            BossThemePalette palette = BossEntranceTimeline.GetPalette(_hunter.BossWorldIndex);
            float barWidth = Mathf.Min(680f, Screen.width * 0.62f);
            bool showFightMeters = bossDirector == null || !bossDirector.IsInIntroSequence;
            float panelHeight = showFightMeters ? 136f : 76f;
            float left = (Screen.width - barWidth) * 0.5f;
            const float top = 16f;
            Rect panelRect = new Rect(left, top, barWidth, panelHeight);

            float lockFlash = bossDirector != null ? bossDirector.BossBarLockFlash01 : 0f;
            Color accent = _hunter.IsPhase2Enraged
                ? new Color(1f, 0.22f, 0.40f, 0.98f)
                : palette.AccentColor;
            Color frameAccent = Color.Lerp(accent, Color.white, lockFlash * 0.7f);

            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPanel(panelRect, frameAccent, topAccent: true);

            // Bold "BOSS" / "FİNAL BOSS" pill badge on the left
            float badgeW = palette.BadgeText.Length > 5 ? 96f : 62f;
            Rect badgeRect = new Rect(panelRect.x + 16f, panelRect.y + 10f, badgeW, 22f);
            GlassUiTheme.DrawGlassPill(badgeRect, accent, 1f, 0.36f);
            GUI.color = new Color(1f, 0.98f, 0.92f, 1f);
            GUI.Label(badgeRect, palette.BadgeText, _bossBadgeStyle);

            // Boss Name + Phase tag
            string phaseTag = _hunter.IsPhase2Enraged ? "★ FAZ 2 ÖFKE!" : "FAZ 1";
            string headerText = $"{palette.DisplayName}   ·   {phaseTag}";
            GUI.color = _hunter.IsPhase2Enraged
                ? new Color(1f, 0.82f, 0.86f, 1f)
                : new Color(0.97f, 0.98f, 1f, 0.98f);
            _bossNameStyle.fontSize = 15;
            _bossNameStyle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(
                new Rect(badgeRect.xMax + 12f, panelRect.y + 8f, panelRect.width - badgeW - 150f, 26f),
                headerText,
                _bossNameStyle);
            _bossNameStyle.fontSize = 13;
            _bossNameStyle.alignment = TextAnchor.MiddleCenter;

            // Numeric HP readout ("0 / 1200" -> "1200 / 1200") matching 10x popup scale
            float maxDisplayHp = Mathf.Round(_hunter.EffectiveMaxHealth * 10f);
            float currentDisplayHp = Mathf.Round(maxDisplayHp * Mathf.Clamp01(_displayedHealth01));
            GUI.color = Color.Lerp(new Color(0.90f, 0.96f, 1f, 0.95f), Color.white, lockFlash);
            GUI.Label(
                new Rect(panelRect.xMax - 134f, panelRect.y + 10f, 118f, 22f),
                $"{currentDisplayHp:0} / {maxDisplayHp:0}",
                _bossHpValueStyle);

            // Huge 18px-tall segmented health bar track
            Rect trackRect = new Rect(
                panelRect.x + 16f,
                panelRect.y + 42f,
                panelRect.width - 32f,
                19f);

            Color fillCol = _hunter.IsPhase2Enraged
                ? new Color(1f, 0.24f, 0.38f, 1f)
                : new Color(0.96f, 0.24f, 0.30f, 1f);
            if (_hunter.Conductivity01 > 0.15f)
                fillCol = Color.Lerp(fillCol, new Color(0.32f, 0.95f, 1f, 1f), _hunter.Conductivity01 * 0.45f);
            fillCol = Color.Lerp(fillCol, Color.white, lockFlash * 0.55f);

            if (_drainHealth01 > _displayedHealth01 + 0.002f)
            {
                GlassUiTheme.DrawGlassBar(trackRect, _drainHealth01, new Color(1f, 0.88f, 0.55f, 0.60f));
            }
            GlassUiTheme.DrawGlassBar(trackRect, _displayedHealth01, fillCol);

            // Glowing leading charge tip while Stage 5 bar is actively filling up
            if (bossDirector != null && bossDirector.CurrentStage == BossEntranceStage.BossBarFill && _displayedHealth01 > 0.01f && _displayedHealth01 < 0.995f)
            {
                float tipX = trackRect.x + trackRect.width * _displayedHealth01;
                GUI.color = new Color(1f, 0.98f, 0.85f, 0.95f);
                GUI.DrawTexture(new Rect(tipX - 3f, trackRect.y - 2f, 6f, trackRect.height + 4f), Texture2D.whiteTexture);
            }

            // 10 crisp dark segment dividers + Part 3 Step 1 Phase Markers (50% Checkpoint Notch + 22% Desperation Notch)
            const int segmentCount = 10;
            for (int i = 1; i < segmentCount; i++)
            {
                float sx = trackRect.x + trackRect.width * (i / (float)segmentCount);
                bool isHalfway = i == segmentCount / 2;
                GUI.color = isHalfway
                    ? (_hunter.IsPhase2CheckpointSaved ? new Color(1f, 0.88f, 0.30f, 1f) : new Color(1f, 1f, 1f, 0.96f))
                    : new Color(0.02f, 0.04f, 0.08f, 0.58f);
                float tickW = isHalfway ? 3.5f : 1.5f;
                float padY = isHalfway ? 4f : 0f;
                GUI.DrawTexture(
                    new Rect(sx - tickW * 0.5f, trackRect.y - padY, tickW, trackRect.height + padY * 2f),
                    Texture2D.whiteTexture);
            }

            // Part 3 Step 1: 22% Desperation threshold notch on the HP bar
            float despX = trackRect.x + trackRect.width * BossFairFightRules.DesperationHealthThreshold01;
            GUI.color = new Color(1f, 0.45f, 0.25f, 0.85f);
            GUI.DrawTexture(new Rect(despX - 1f, trackRect.y - 2f, 2f, trackRect.height + 4f), Texture2D.whiteTexture);

            // Part 3 Step 2: Metallic IMMUNE badge overlay during 50% Phase Transition!
            if (_hunter.IsBossImmune && !_hunter.IsBossDying)
            {
                Rect immunePill = new Rect(trackRect.x + 10f, trackRect.y + 1f, 92f, trackRect.height - 2f);
                GlassUiTheme.DrawGlassPill(immunePill, new Color(0.75f, 0.86f, 0.98f, 0.95f), 1f, 0.50f);
                GUI.color = Color.white;
                GUI.Label(immunePill, "🛡 BAĞIŞIK", _bossStaggerLabelStyle);
            }

            if (showFightMeters)
            {
                // Part 3 Step 1: Crisp 50% CHECKPOINT badge directly below the 50% notch!
                float cpCenterX = trackRect.x + trackRect.width * 0.5f;
                Rect cpRect = new Rect(cpCenterX - 66f, trackRect.yMax + 2f, 132f, 14f);
                bool cpSaved = _hunter.IsPhase2CheckpointSaved;
                Color cpCol = cpSaved ? new Color(1f, 0.84f, 0.26f, 0.95f) : new Color(0.72f, 0.82f, 0.92f, 0.65f);
                GlassUiTheme.DrawGlassPill(cpRect, cpCol, 1f, cpSaved ? 0.34f : 0.14f);
                GUI.color = cpSaved ? new Color(1f, 0.98f, 0.85f, 1f) : new Color(0.84f, 0.90f, 0.96f, 0.82f);
                GUI.Label(cpRect, cpSaved ? "⚑ KONTROL NOKTASI ✓" : "⚑ FAZ 2 EŞİĞİ", _bossStaggerLabelStyle);

                // Step 10 (Part 2): Golden STAGGER bar directly under the Boss HP bar!
                float staggerTop = trackRect.yMax + 20f;
                const float staggerLabelW = 92f;
                bool staggered = _hunter.IsBossStaggered;
                float stagPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);

                Rect stagBadge = new Rect(panelRect.x + 16f, staggerTop - 1f, staggerLabelW, 15f);
                Color stagAccent = staggered
                    ? Color.Lerp(new Color(1f, 0.84f, 0.22f, 1f), Color.white, stagPulse * 0.55f)
                    : new Color(1f, 0.78f, 0.22f, 0.92f);
                GlassUiTheme.DrawGlassPill(stagBadge, stagAccent, 1f, staggered ? 0.45f : 0.22f);
                GUI.color = new Color(1f, 0.97f, 0.86f, 1f);
                GUI.Label(stagBadge, staggered ? "SERSEMLEDİ!" : "SERSEMLETME", _bossStaggerLabelStyle);

                Rect stagTrack = new Rect(
                    stagBadge.xMax + 8f,
                    staggerTop + 2f,
                    panelRect.width - 32f - staggerLabelW - 8f,
                    9f);
                float stagFill = staggered
                    ? Mathf.Clamp01(_hunter.BossStateRemaining / BossFairFightRules.StaggerDurationSeconds)
                    : _displayedStagger01;
                GlassUiTheme.DrawGlassBar(stagTrack, stagFill, stagAccent);

                // Step 6, 8 & Part 3 Steps 2/3/6: Pattern Chain Pills OR Phase Transition / Core Beam / Desperation Alert!
                float pillTop = staggerTop + 21f;
                BossMoveSpec[] pattern = BossFairFightRules.GetPattern(_hunter.BossWorldIndex);
                BossFightState fState = _hunter.BossState;
                bool isPunish = fState == BossFightState.PunishWindow;

                if (fState == BossFightState.PhaseTransition)
                {
                    Rect banner = new Rect(panelRect.x + 16f, pillTop, panelRect.width - 32f, 20f);
                    Color pCol = Color.Lerp(new Color(1f, 0.48f, 0.22f, 1f), new Color(1f, 0.88f, 0.34f, 1f), stagPulse);
                    GlassUiTheme.DrawGlassPill(banner, pCol, 1f, 0.40f);
                    GUI.color = Color.white;
                    GUI.Label(banner, "⚡ ARENA PARÇALANIYOR!  —  FAZ 2 KONTROL NOKTASI KAYDEDİLDİ!", _bossPatternPillStyle);
                }
                else if (fState == BossFightState.DesperationCharge)
                {
                    Rect banner = new Rect(panelRect.x + 16f, pillTop, panelRect.width - 32f, 20f);
                    Color dCol = Color.Lerp(new Color(1f, 0.20f, 0.24f, 1f), new Color(1f, 0.82f, 0.22f, 1f), stagPulse);
                    GlassUiTheme.DrawGlassPill(banner, dCol, 1f, 0.38f);
                    GlassUiTheme.DrawGlassBar(new Rect(banner.x + 4f, banner.yMax - 4f, banner.width - 8f, 3f), _hunter.BossDesperationInterrupt01, new Color(1f, 0.94f, 0.38f, 1f));
                    GUI.color = Color.white;
                    GUI.Label(banner, $"⚠ SON KOZ! ÇEKİRDEĞE VUR, PATLAMADAN DURDUR!  ({Mathf.RoundToInt(_hunter.BossDesperationInterrupt01 * 100f)}%)", _bossPatternPillStyle);
                }
                else if (fState == BossFightState.CoreBeam)
                {
                    Rect banner = new Rect(panelRect.x + 16f, pillTop, panelRect.width - 32f, 20f);
                    Color bCol = Color.Lerp(new Color(1f, 0.26f, 0.48f, 1f), new Color(0.32f, 0.96f, 1f, 1f), stagPulse);
                    GlassUiTheme.DrawGlassPill(banner, bCol, 1f, 0.36f);
                    GUI.color = Color.white;
                    GUI.Label(banner, "⚡ ÇEKİRDEK IŞINI!  —  SÜTUNUN ARKASINA SAKLAN!", _bossPatternPillStyle);
                }
                else if (staggered)
                {
                    Rect banner = new Rect(panelRect.x + 16f, pillTop, panelRect.width - 32f, 20f);
                    GlassUiTheme.DrawGlassPill(banner, stagAccent, 1f, 0.34f);
                    GUI.color = Color.white;
                    GUI.Label(banner, "★ SERSEMLEDİ!  —  TÜM VURUŞLAR KRİTİK SERBEST HASAR!", _bossPatternPillStyle);
                }
                else if (isPunish)
                {
                    Rect banner = new Rect(panelRect.x + 16f, pillTop, panelRect.width - 32f, 20f);
                    Color pCol = Color.Lerp(new Color(0.28f, 0.96f, 1f, 1f), new Color(1f, 0.86f, 0.28f, 1f), stagPulse);
                    GlassUiTheme.DrawGlassPill(banner, pCol, 1f, 0.32f);
                    GUI.color = Color.white;
                    GUI.Label(banner, "★ AÇIK PENCERE!  —  ÇEKİRDEĞE SALDIR!", _bossPatternPillStyle);
                }
                else
                {
                    float gap = 14f;
                    float totalW = panelRect.width - 32f;
                    float pillW = (totalW - gap * (pattern.Length - 1)) / pattern.Length;
                    int activeIdx = _hunter.BossPatternIndex;
                    bool moveActive = fState == BossFightState.Windup || fState == BossFightState.Execute;

                    for (int i = 0; i < pattern.Length; i++)
                    {
                        float px = panelRect.x + 16f + i * (pillW + gap);
                        Rect pillRect = new Rect(px, pillTop, pillW, 20f);
                        bool isCurrent = i == activeIdx;
                        bool isDone = i < activeIdx;

                        Color pillCol = isCurrent && moveActive
                            ? new Color(1f, 0.42f, 0.22f, 0.98f)
                            : isCurrent
                                ? palette.AccentColor
                                : isDone
                                    ? new Color(0.45f, 0.56f, 0.64f, 0.55f)
                                    : new Color(0.55f, 0.72f, 0.84f, 0.45f);
                        GlassUiTheme.DrawGlassPill(pillRect, pillCol, isCurrent ? 1f : 0.72f, isCurrent && moveActive ? 0.38f : 0.14f);
                        GUI.color = isCurrent ? Color.white : new Color(0.84f, 0.90f, 0.96f, isDone ? 0.55f : 0.78f);
                        GUI.Label(pillRect, $"{i + 1}. {pattern[i].ShortLabel}", _bossPatternPillStyle);

                        if (i < pattern.Length - 1)
                        {
                            GUI.color = new Color(0.85f, 0.92f, 1f, 0.55f);
                            GUI.Label(new Rect(pillRect.xMax, pillTop, gap, 20f), "›", _bossPatternPillStyle);
                        }
                    }
                }
            }

            GUI.color = prev;
        }

        private void DrawBossCombatPopups()
        {
            if (_bossPopups.Count == 0 || PauseMenuOverlay.IsPaused || RunSummaryOverlay.IsSummaryOpen)
                return;

            Camera cam = Camera.main;
            if (cam == null)
                return;

            EnsureOutputStyles();
            Color prev = GUI.color;

            for (int i = 0; i < _bossPopups.Count; i++)
            {
                FloatingBossPopup p = _bossPopups[i];
                float t = Mathf.Clamp01(p.Elapsed / Mathf.Max(0.05f, p.Duration));
                Vector3 screen = cam.WorldToScreenPoint(new Vector3(p.WorldPos.x, p.WorldPos.y + t * 0.85f, 0f));
                if (screen.z <= 0f)
                    continue;

                float alpha = t < 0.15f ? t / 0.15f : (t > 0.65f ? 1f - (t - 0.65f) / 0.35f : 1f);
                alpha = Mathf.Clamp01(alpha);

                int fontSize;
                Color col;
                switch (p.Kind)
                {
                    case BossPopupKind.StaggerBreak:
                        fontSize = 24;
                        col = new Color(1f, 0.90f, 0.28f, alpha);
                        break;
                    case BossPopupKind.StaggerCrit:
                        fontSize = 22;
                        col = new Color(1f, 0.95f, 0.48f, alpha);
                        break;
                    case BossPopupKind.CoreCrit:
                        fontSize = 19;
                        col = new Color(1f, 0.80f, 0.24f, alpha);
                        break;
                    case BossPopupKind.ClutchDodge:
                        fontSize = 17;
                        col = new Color(0.32f, 0.98f, 1f, alpha);
                        break;
                    case BossPopupKind.PunishOpen:
                        fontSize = 20;
                        col = new Color(0.45f, 0.98f, 0.88f, alpha);
                        break;
                    case BossPopupKind.Immune:
                        fontSize = 15;
                        col = new Color(0.84f, 0.92f, 1f, alpha * 0.92f);
                        break;
                    case BossPopupKind.CheckpointSaved:
                        fontSize = 21;
                        col = new Color(1f, 0.88f, 0.32f, alpha);
                        break;
                    case BossPopupKind.DesperationInterrupted:
                        fontSize = 22;
                        col = new Color(0.38f, 1f, 0.82f, alpha);
                        break;
                    default: // ArmorChip ("Hit the rock... nothing")
                        fontSize = 12;
                        col = new Color(0.75f, 0.80f, 0.86f, alpha * 0.78f);
                        break;
                }

                _bossPopupStyle.fontSize = fontSize;
                const float w = 200f;
                const float h = 34f;
                float px = Mathf.Clamp(screen.x - w * 0.5f, 12f, Screen.width - w - 12f);
                float py = Mathf.Clamp(Screen.height - screen.y - h * 0.5f, 158f, Screen.height - h - 54f);
                Rect r = new Rect(px, py, w, h);

                GUI.color = new Color(0f, 0f, 0f, 0.78f * alpha);
                GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), p.Text, _bossPopupStyle);
                GUI.color = col;
                GUI.Label(r, p.Text, _bossPopupStyle);
            }

            GUI.color = prev;
        }

        private void EnsureOutputStyles()
        {
            if (_outputStyle != null)
                return;

            _outputStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _outputStyle.normal.textColor = Color.white;

            _outputShadowStyle = new GUIStyle(_outputStyle);
            _outputShadowStyle.normal.textColor = Color.black;

            _bossNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bossNameStyle.normal.textColor = new Color(0.95f, 0.97f, 1f, 0.95f);

            _bossBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bossBadgeStyle.normal.textColor = Color.white;

            _bossHpValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            _bossHpValueStyle.normal.textColor = Color.white;

            _bossPatternPillStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bossPatternPillStyle.normal.textColor = Color.white;

            _bossStaggerLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bossStaggerLabelStyle.normal.textColor = Color.white;

            _bossPopupStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bossPopupStyle.normal.textColor = Color.white;
        }

        private void RebuildCircle()
        {
            int count = Mathf.Max(12, segments);
            _line.positionCount = count;
            float radius = _hunter != null ? _hunter.InteractionRadius : 0.32f;

            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                _line.SetPosition(
                    i,
                    new Vector3(
                        Mathf.Cos(angle) * radius,
                        Mathf.Sin(angle) * radius,
                        0f));
            }
        }

        private void OnDestroy()
        {
            RestoreAuthoredSprite();
            if (_runtimeMaterial != null)
                Destroy(_runtimeMaterial);
            if (_coreMaterial != null)
                Destroy(_coreMaterial);
        }

        private void OnValidate()
        {
            segments = Mathf.Clamp(segments, 12, 64);
            ringWidth = Mathf.Max(0.01f, ringWidth);
            ringAlphaMultiplier = Mathf.Clamp01(ringAlphaMultiplier);
            hitPunchScale = Mathf.Clamp(hitPunchScale, 1f, 1.5f);
            hitPunchDuration = Mathf.Max(0.01f, hitPunchDuration);
            healthDepletionTintStrength = Mathf.Clamp01(
                healthDepletionTintStrength);
            minimumHealthAlpha = Mathf.Clamp(
                minimumHealthAlpha,
                0.2f,
                1f);
            outputSmoothTime = Mathf.Max(0.01f, outputSmoothTime);
            outputHoldSeconds = Mathf.Max(0f, outputHoldSeconds);
            outputFadeSeconds = Mathf.Max(0.01f, outputFadeSeconds);
            ApplyLayering();
        }
    }
}
