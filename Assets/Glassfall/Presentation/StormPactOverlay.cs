using Glassfall.Gameplay.Meta;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Option B Prism modal for toggling Storm Pacts (Pressure 0..10) before a run.
    /// Shows live Total Pressure, XP & Score multipliers, and persistent Loop/Pressure records.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StormPactOverlay : MonoBehaviour
    {
        private static StormPactOverlay _instance;

        public static bool IsOpen => _instance != null && _instance._isOpen;
        public static bool WasClosedThisFrame => _lastClosedFrame == Time.frameCount;
        private static int _lastClosedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _lastClosedFrame = -1;
        }

        private bool _isOpen;
        private float _fade;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardRiskStyle;
        private GUIStyle _cardEffectStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _btnStyle;

        public static void Open()
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<StormPactOverlay>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("GlassfallStormPactOverlay");
                    _instance = go.AddComponent<StormPactOverlay>();
                }
            }

            _instance._isOpen = true;
            _instance._fade = 0f;
        }

        public static void Close()
        {
            if (_instance != null && _instance._isOpen)
            {
                _instance._isOpen = false;
                _lastClosedFrame = Time.frameCount;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            if (!_isOpen)
                return;

            _fade = Mathf.MoveTowards(_fade, 1f, Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f) * 5.5f);

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GlassfallAudioDirector.PlayCardSelect();
                Close();
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _titleStyle.normal.textColor = Color.white;

            _subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            _subStyle.normal.textColor = new Color(0.76f, 0.90f, 1f, 0.92f);

            _cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _cardTitleStyle.normal.textColor = Color.white;

            _cardRiskStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            _cardRiskStyle.normal.textColor = new Color(1f, 0.78f, 0.62f, 0.94f);

            _cardEffectStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            _cardEffectStyle.normal.textColor = new Color(0.76f, 0.96f, 0.92f, 0.92f);

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _badgeStyle.normal.textColor = Color.white;

            _btnStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _btnStyle.normal.textColor = Color.white;
        }

        private void OnGUI()
        {
            if (!_isOpen)
                return;

            EnsureStyles();
            GUI.depth = -175;

            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.03f, 0.07f, 0.80f * _fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;

            float panelW = Mathf.Min(920f, Screen.width - 40f);
            float panelH = Mathf.Min(560f, Screen.height - 44f);
            Rect panel = new Rect((Screen.width - panelW) * 0.5f, (Screen.height - panelH) * 0.5f, panelW, panelH);

            MetaProgressionProfile profile = MetaProgressionStore.Current;
            int mask = MetaProgressionStore.SelectedStormPactsMask;
            StormPactModifiers mods = StormPactRules.EvaluateModifiers(mask);

            Color accent = mods.TotalPressure > 0 ? GlassUiTheme.ChampagneGold : GlassUiTheme.RefractiveAqua;
            GlassUiTheme.DrawGlassPanel(panel, accent, topAccent: true);

            // Header
            GUI.color = new Color(1f, 1f, 1f, _fade);
            GUI.Label(new Rect(panel.x + 24f, panel.y + 16f, 440f, 30f), "⚡ FIRTINA SÖZLEŞMELERİ", _titleStyle);

            string recHint = profile.HighestLoopReached == 0
                ? "İpucu: İstediğin zaman açabilirsin (Tavsiye: önce 1. Döngüyü tamamla)"
                : $"En Yüksek Rekor: DÖNGÜ {profile.HighestLoopReached}  ·  BASINÇ {profile.HighestPressureCleared}";
            GUI.color = new Color(0.78f, 0.92f, 1f, 0.92f * _fade);
            GUI.Label(new Rect(panel.x + 24f, panel.y + 46f, panel.width - 280f, 20f), recHint, _subStyle);

            // Live Pressure & Multiplier readout pill on top-right
            Rect meterRect = new Rect(panel.xMax - 270f, panel.y + 16f, 246f, 46f);
            GlassUiTheme.DrawGlassPill(meterRect, accent, _fade, 0.24f);
            GUI.color = new Color(accent.r, accent.g, accent.b, _fade);
            GUI.Label(
                new Rect(meterRect.x + 8f, meterRect.y + 4f, meterRect.width - 16f, 18f),
                $"BASINÇ {mods.TotalPressure} / {StormPactRules.MaxPressure}",
                _badgeStyle);
            GUI.color = new Color(0.92f, 0.98f, 1f, 0.94f * _fade);
            GUI.Label(
                new Rect(meterRect.x + 8f, meterRect.y + 22f, meterRect.width - 16f, 18f),
                $"XP x{mods.XpMultiplier:0.00}   ·   SKOR x{mods.ScoreMultiplier:0.00}",
                _badgeStyle);

            // 6 Pact cards in a 2x3 grid
            StormPactSpec[] specs = StormPactRules.GetAllSpecs();
            float gridX = panel.x + 24f;
            float gridY = panel.y + 80f;
            float gridW = panel.width - 48f;
            float gridH = panel.height - 150f;
            const float gapX = 14f;
            const float gapY = 12f;
            float cardW = (gridW - gapX) * 0.5f;
            float cardH = (gridH - gapY * 2f) / 3f;

            for (int i = 0; i < specs.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Rect cardRect = new Rect(gridX + col * (cardW + gapX), gridY + row * (cardH + gapY), cardW, cardH);
                StormPactSpec spec = specs[i];
                bool active = StormPactRules.HasPact(mask, spec.Id);

                Color cardAccent = active ? spec.AccentColor : new Color(0.45f, 0.62f, 0.74f, 0.65f);
                GlassUiTheme.DrawGlassPanel(cardRect, cardAccent, topAccent: active);

                GUI.color = active ? new Color(1f, 1f, 1f, _fade) : new Color(0.76f, 0.86f, 0.94f, 0.85f * _fade);
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 8f, cardRect.width - 110f, 22f), spec.DisplayNameTr, _cardTitleStyle);

                Rect costPill = new Rect(cardRect.xMax - 92f, cardRect.y + 8f, 78f, 22f);
                GlassUiTheme.DrawGlassPill(costPill, cardAccent, _fade, active ? 0.32f : 0.14f);
                GUI.color = new Color(1f, 0.96f, 0.85f, _fade);
                GUI.Label(costPill, $"+{spec.PressureCost} BASINÇ", _badgeStyle);

                GUI.color = new Color(1f, 0.80f, 0.64f, 0.95f * _fade);
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 34f, cardRect.width - 28f, 34f), $"▲ {spec.RiskTr}", _cardRiskStyle);

                GUI.color = new Color(0.74f, 0.96f, 0.92f, 0.92f * _fade);
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 68f, cardRect.width - 118f, 32f), $"◆ {spec.EffectTr}", _cardEffectStyle);

                Rect toggleBtn = new Rect(cardRect.xMax - 96f, cardRect.yMax - 36f, 82f, 26f);
                if (GlassUiTheme.DrawPrismButton(
                    toggleBtn,
                    active ? "AKTİF" : "AÇ",
                    active ? spec.AccentColor : GlassUiTheme.RefractiveAqua,
                    _btnStyle,
                    _fade,
                    highlighted: active,
                    controlKey: $"StormPact_{spec.Id}"))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    MetaProgressionStore.ToggleStormPact(spec.Id);
                }
            }

            // Bottom action bar
            float bottomY = panel.yMax - 52f;
            Rect clearRect = new Rect(panel.x + 24f, bottomY, 190f, 36f);
            if (mask != 0 && GlassUiTheme.DrawPrismButton(clearRect, "TÜMÜNÜ TEMİZLE", new Color(0.96f, 0.44f, 0.36f, 1f), _btnStyle, _fade, controlKey: "StormPact_Clear"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                MetaProgressionStore.SetStormPactsMask(0);
            }

            Rect closeRect = new Rect(panel.xMax - 196f, bottomY, 172f, 36f);
            if (GlassUiTheme.DrawPrismButton(closeRect, "ONAYLA  [ESC]", GlassUiTheme.RefractiveAqua, _btnStyle, _fade, controlKey: "StormPact_Close"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                Close();
            }

            GUI.color = prev;
        }
    }
}
