using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Gameplay.Surface
{
    /// <summary>
    /// Signature "Raindrop Race" fantasy: builds Surface Tension charge from fog wiping,
    /// tsunami wave beads, headlight prism refractions, and high-speed movement.
    /// At 100%, pressing Shift or Right-Click snaps surface tension into AVALANCHE RUSH —
    /// a screaming hydrodynamic slide that plows through enemies with combo bursts.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(115)]
    public sealed class AvalancheRushSystem : MonoBehaviour
    {
        private static AvalancheRushSystem _activeInstance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _activeInstance = null;
        }

        public static bool IsAnyRushActive =>
            _activeInstance != null && _activeInstance.isActiveAndEnabled && _activeInstance._isRushing;

        [Header("Charge & Duration")]
        [Min(1f)] [SerializeField] private float rushDurationSeconds = 4.0f;
        [Min(0.5f)] [SerializeField] private float passiveSpeedChargeRate = 0.028f;
        [Min(1f)] [SerializeField] private float rushTargetSpeed = 12.2f;
        [Min(0.2f)] [SerializeField] private float rushBurstDamage = 1.15f;

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private SplitLinkCombat _combat;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private WindowFogWipeSystem _fogWipe;
        private CameraFeedbackTarget _cachedCameraFeedback;

        private float _charge01;
        private bool _isRushing;
        private float _rushRemaining;
        private float _metaWorldStartCharge01;
        private float _metaExtraDurationSeconds;
        private float _liquidChargeGainMultiplier = 1f;
        private int _comboCount;
        private float _impactTickCooldown;
        private float _wakeVfxCooldown;
        private Vector2 _rushDirection = Vector2.down;

        private GUIStyle _barLabelStyle;
        private GUIStyle _comboStyle;
        private int _lastLabelPct = -1;
        private int _lastLabelCombo = -1;
        private bool _lastLabelRushing;
        private bool _lastLabelReady;
        private string _cachedBarLabel = "YÜZEY GERİLİMİ  0%";

        public float Charge01 => _charge01;
        public bool IsRushing => _isRushing;
        public int ComboCount => _comboCount;

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkCombat combat,
            WetnessField wetness,
            ContaminationSystem contamination,
            WindowFogWipeSystem fogWipe)
        {
            _runController = run;
            _splitSystem = split;
            _combat = combat;
            _wetnessField = wetness;
            _contamination = contamination;
            _fogWipe = fogWipe;
            ResetState();
        }

        public void ResetState()
        {
            _charge01 = Mathf.Max(0.25f, _metaWorldStartCharge01);
            _isRushing = false;
            _rushRemaining = 0f;
            _comboCount = 0;
            _impactTickCooldown = 0f;
            _wakeVfxCooldown = 0f;
            if (_contamination != null)
                _contamination.IsShielded = false;
        }

        public void SetMetaAvalancheModifiers(float worldStartCharge01, float extraDurationSeconds)
        {
            _metaWorldStartCharge01 = Mathf.Clamp01(worldStartCharge01);
            _metaExtraDurationSeconds = Mathf.Max(0f, extraDurationSeconds);
            ApplyWorldStartBonus();
        }

        public void SetLiquidChargeGainMultiplier(float multiplier)
        {
            _liquidChargeGainMultiplier = Mathf.Clamp(multiplier, 0.25f, 3f);
        }

        public void ApplyWorldStartBonus()
        {
            if (!_isRushing && _metaWorldStartCharge01 > _charge01)
                _charge01 = _metaWorldStartCharge01;
        }

        private void Awake()
        {
            _activeInstance = this;
        }

        private void OnEnable()
        {
            _activeInstance = this;
        }

        private void OnDisable()
        {
            if (_activeInstance == this)
                _activeInstance = null;
            if (_contamination != null)
                _contamination.IsShielded = false;
        }

        private void OnDestroy()
        {
            if (_activeInstance == this)
                _activeInstance = null;
            if (_contamination != null)
                _contamination.IsShielded = false;
        }

        public void AddCharge(float delta01)
        {
            if (_isRushing || delta01 <= 0f)
                return;

            _charge01 = Mathf.Clamp01(_charge01 + delta01 * _liquidChargeGainMultiplier);
        }

        private void Update()
        {
            // Freeze in place while paused or time-stopped — NEVER cancel an active Avalanche Rush on pause!
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f)
                return;

            if (!CanOperate())
            {
                if (_isRushing)
                {
                    _isRushing = false;
                    _rushRemaining = 0f;
                    if (_contamination != null)
                        _contamination.IsShielded = false;
                }
                return;
            }

            DropletController primary = _splitSystem != null ? _splitSystem.PrimaryController : null;
            if (primary == null)
                return;

            float dt = Time.deltaTime;

            if (_isRushing)
            {
                _rushRemaining -= dt;
                float effectiveDuration = Mathf.Max(0.1f, rushDurationSeconds + _metaExtraDurationSeconds);
                _charge01 = Mathf.Clamp01(_rushRemaining / effectiveDuration);

                Vector2 pos = primary.transform.position;
                _wetnessField?.DepositWorld(pos, 1.35f, 0.85f);
                _fogWipe?.WipeWorldCircle(pos, 2.2f, 1.0f);

                _wakeVfxCooldown -= dt;
                if (_wakeVfxCooldown <= 0f)
                {
                    _wakeVfxCooldown = 0.09f;
                    CombatVfxDirector.GetOrCreate()?.PlayWaterSplashDroplets(
                        pos - _rushDirection * 0.45f,
                        5,
                        1.15f);
                }

                _impactTickCooldown -= dt;
                if (_impactTickCooldown <= 0f && _combat != null)
                {
                    _impactTickCooldown = 0.24f;
                    float radius = primary.CurrentRadius + 1.05f;
                    int hits = _combat.ApplyBurstInRadius(pos, radius, rushBurstDamage, 1.15f);
                    if (hits > 0)
                    {
                        _comboCount += hits;
                        RunSummaryOverlay.RecordAvalancheCombo(_comboCount);
                        _contamination?.ApplyNeutralCleanse();
                        CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                        vfx?.PlayHitSparks(pos, new Color(0.35f, 1f, 0.92f, 1f), 8);
                        vfx?.TriggerHitstop(0.035f);
                        if (_cachedCameraFeedback == null)
                            _cachedCameraFeedback = FindAnyObjectByType<CameraFeedbackTarget>();
                        _cachedCameraFeedback?.PlayCombatImpact(0.75f);
                    }
                }

                if (_rushRemaining <= 0f)
                {
                    _isRushing = false;
                    _charge01 = 0f;
                    _comboCount = 0;
                    if (_contamination != null)
                        _contamination.IsShielded = false;
                    CombatVfxDirector.GetOrCreate()?.PlayResonanceCompleteWave(pos);
                }

                return;
            }

            // Build gentle charge from moving fast across the glass
            float speedRatio = Mathf.Clamp01(primary.CurrentSpeed / Mathf.Max(1f, primary.MaxSpeed));
            if (speedRatio > 0.35f)
            {
                _charge01 = Mathf.Clamp01(_charge01 + passiveSpeedChargeRate * speedRatio * _liquidChargeGainMultiplier * dt);
            }

            if (_charge01 >= 0.999f && WasTriggerPressed())
            {
                ActivateAvalancheRush(primary);
            }
        }

        private void FixedUpdate()
        {
            if (!_isRushing || _splitSystem == null || _splitSystem.PrimaryController == null)
                return;

            DropletController primary = _splitSystem.PrimaryController;
            Rigidbody2D body = primary.GetComponent<Rigidbody2D>();
            if (body == null)
                return;

            Vector2 steer = ReadSteerInput();
            if (steer.sqrMagnitude > 0.04f)
            {
                _rushDirection = Vector2.Lerp(_rushDirection, steer.normalized, Time.fixedDeltaTime * 7.5f).normalized;
            }
            else if (body.linearVelocity.sqrMagnitude > 0.25f)
            {
                _rushDirection = body.linearVelocity.normalized;
            }

            body.linearVelocity = Vector2.Lerp(body.linearVelocity, _rushDirection * rushTargetSpeed, Time.fixedDeltaTime * 11f);
        }

        private void ActivateAvalancheRush(DropletController primary)
        {
            // Auto-merge cleanly if currently split so you surge as one unified hydro-comet
            if (_splitSystem != null && _splitSystem.IsSplit)
                _splitSystem.TryForceMerge();

            _isRushing = true;
            _rushRemaining = rushDurationSeconds + _metaExtraDurationSeconds;
            _comboCount = 0;
            _impactTickCooldown = 0f;
            _wakeVfxCooldown = 0f;

            if (_contamination != null)
                _contamination.IsShielded = true;

            GlassfallAudioDirector.PlayAvalancheRush();

            Vector2 steer = ReadSteerInput();
            if (steer.sqrMagnitude > 0.04f)
                _rushDirection = steer.normalized;
            else if (primary.CurrentVelocity.sqrMagnitude > 0.1f)
                _rushDirection = primary.CurrentVelocity.normalized;
            else
                _rushDirection = Vector2.down;

            Vector2 pos = primary.transform.position;
            _contamination?.ApplyNeutralCleanse();
            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            if (vfx != null)
            {
                vfx.PlayResonanceCompleteWave(pos);
                vfx.PlayWaterSplashDroplets(pos, 14, 1.45f);
                vfx.TriggerHitstop(0.05f);
            }

            if (_cachedCameraFeedback == null)
                _cachedCameraFeedback = FindAnyObjectByType<CameraFeedbackTarget>();
            _cachedCameraFeedback?.PlayCombatImpact(1.0f);
        }

        private static bool WasTriggerPressed()
        {
            bool shift = Keyboard.current != null &&
                (Keyboard.current.leftShiftKey.wasPressedThisFrame || Keyboard.current.rightShiftKey.wasPressedThisFrame);
            bool rightClick = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            return shift || rightClick;
        }

        private static Vector2 ReadSteerInput()
        {
            if (Keyboard.current == null)
                return Vector2.zero;

            float x = 0f;
            float y = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
            return new Vector2(x, y);
        }

        private bool CanOperate()
        {
            if (_runController == null)
                return false;

            if (MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen ||
                PauseMenuOverlay.IsPaused ||
                BossEncounterDirector.IsBossIntroActive)
            {
                return false;
            }

            MicroRunPhase p = _runController.Phase;
            return p != MicroRunPhase.ChooseBuild &&
                   p != MicroRunPhase.RewardChoice &&
                   p != MicroRunPhase.Failed &&
                   p != MicroRunPhase.Complete;
        }

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (!CanOperate() || BossEncounterDirector.IsBossIntroActive)
                return;

            EnsureStyles();

            const float w = 292f;
            const float h = 32f;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - 46f, w, h);

            Color prev = GUI.color;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (_isRushing ? 14f : 7f));
            bool ready = !_isRushing && _charge01 >= 0.999f;

            Color fillCol = _isRushing
                ? Color.Lerp(new Color(0.18f, 0.98f, 0.92f, 0.95f), new Color(1f, 0.90f, 0.35f, 0.98f), pulse)
                : ready
                    ? Color.Lerp(new Color(0.22f, 0.96f, 0.88f, 0.92f), new Color(1f, 0.88f, 0.36f, 0.98f), pulse)
                    : new Color(0.26f, 0.82f, 1f, 0.84f);

            GlassUiTheme.DrawGlassPill(box, fillCol, 1f, ready || _isRushing ? 0.16f : 0.06f);
            GlassUiTheme.DrawGlassBar(
                new Rect(box.x + 8f, box.y + 6f, box.width - 16f, box.height - 12f),
                _charge01,
                fillCol);

            int pct = Mathf.RoundToInt(_charge01 * 100f);
            if (_isRushing != _lastLabelRushing ||
                ready != _lastLabelReady ||
                _comboCount != _lastLabelCombo ||
                (!_isRushing && !ready && pct != _lastLabelPct))
            {
                _lastLabelRushing = _isRushing;
                _lastLabelReady = ready;
                _lastLabelCombo = _comboCount;
                _lastLabelPct = pct;
                _cachedBarLabel = _isRushing
                    ? (_comboCount > 0 ? $"ÇIĞ AKIŞI  ·  x{_comboCount} KOMBO!" : "ÇIĞ AKIŞI AKTİF!")
                    : ready
                        ? "ÇIĞ AKIŞI HAZIR  [SHIFT / SAĞ TIK]"
                        : $"YÜZEY GERİLİMİ  %{pct}";
            }

            GUI.color = new Color(0f, 0.02f, 0.05f, 0.80f);
            GUI.Label(new Rect(box.x, box.y + 1f, box.width, box.height), _cachedBarLabel, _isRushing ? _comboStyle : _barLabelStyle);
            GUI.color = Color.white;
            GUI.Label(box, _cachedBarLabel, _isRushing ? _comboStyle : _barLabelStyle);

            GUI.color = prev;
        }

        private void EnsureStyles()
        {
            if (_barLabelStyle != null)
                return;

            _barLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _barLabelStyle.normal.textColor = Color.white;

            _comboStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _comboStyle.normal.textColor = Color.white;
        }
    }
}
