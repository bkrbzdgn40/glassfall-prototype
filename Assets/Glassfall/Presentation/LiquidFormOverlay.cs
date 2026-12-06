using Glassfall.Gameplay.Meta;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Frosted-glass Liquid Forms gallery modal ("SIVI FORMLARI").
    /// Displays all 5 unlockable liquid forms with procedural orb previews,
    /// Turkish risk-reward stats, dual unlock requirements (Boss or Level), and 1-click equip.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LiquidFormOverlay : MonoBehaviour
    {
        private static LiquidFormOverlay _instance;
        private static int _closedFrame = -1;

        public static bool IsOpen { get; private set; }
        public static bool WasClosedThisFrame => _closedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            IsOpen = false;
            _closedFrame = -1;
        }

        private bool _isOpen;
        private bool _showNextRunNotice;
        private float _fade;
        private LiquidFormSpec[] _specs;

        private int _cachedUnlockedMask = -1;
        private string _cachedUnlockedCountLabel = string.Empty;

        private GUIStyle _overlineStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _pillStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardTaglineStyle;
        private GUIStyle _bonusStyle;
        private GUIStyle _tradeoffStyle;
        private GUIStyle _lockStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _footerStyle;

        public static LiquidFormOverlay EnsureInstalled()
        {
            if (_instance != null)
                return _instance;

            _instance = FindAnyObjectByType<LiquidFormOverlay>();
            if (_instance != null)
                return _instance;

            GameObject host = new GameObject("GlassfallLiquidFormOverlay");
            _instance = host.AddComponent<LiquidFormOverlay>();
            return _instance;
        }

        public static void Open(bool showNextRunNotice = false)
        {
            LiquidFormOverlay overlay = EnsureInstalled();
            overlay._showNextRunNotice = showNextRunNotice;
            overlay._isOpen = true;
            IsOpen = true;
        }

        public static void Close()
        {
            if (!IsOpen && (_instance == null || !_instance._isOpen))
                return;

            _closedFrame = Time.frameCount;
            IsOpen = false;
            if (_instance != null)
                _instance._isOpen = false;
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

        private void OnDisable()
        {
            if (_instance == this && _isOpen)
            {
                _isOpen = false;
                IsOpen = false;
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                IsOpen = false;
            }
        }

        private void Update()
        {
            if (_isOpen &&
                Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                Close();
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _fade = Mathf.MoveTowards(_fade, _isOpen ? 1f : 0f, dt * 10f);
        }

        private void OnGUI()
        {
            if (!_isOpen && _fade <= 0.01f)
                return;

            EnsureStyles();

            float ease = _fade * _fade * (3f - 2f * _fade);
            float sw = Screen.width;
            float sh = Screen.height;

            GUI.depth = -245;
            Color prev = GUI.color;

            // Dimmed midnight rain-glass backdrop
            GUI.color = new Color(0.010f, 0.024f, 0.052f, 0.84f * ease);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            float panelW = Mathf.Min(1180f, sw - 36f);
            float panelH = Mathf.Min(568f, sh - 36f);
            float slideY = (1f - ease) * 18f;
            Rect panel = new Rect((sw - panelW) * 0.5f, (sh - panelH) * 0.5f + slideY, panelW, panelH);

            GUI.color = new Color(1f, 1f, 1f, ease);
            GlassUiTheme.DrawGlassPanel(panel, new Color(0.32f, 0.90f, 1f, 0.90f), topAccent: true);

            MetaProgressionProfile profile = MetaProgressionStore.Current;
            LiquidFormSpec[] specs = _specs ?? (_specs = LiquidFormRules.GetAllSpecs());
            LiquidFormId selectedId = LiquidFormRules.ResolveSelectedFormId(profile);

            int unlockedMask = LiquidFormRules.ComputeUnlockedMask(profile);
            if (unlockedMask != _cachedUnlockedMask)
            {
                _cachedUnlockedMask = unlockedMask;
                int count = 0;
                for (int i = 0; i < specs.Length; i++)
                {
                    if ((unlockedMask & (1 << i)) != 0)
                        count++;
                }
                _cachedUnlockedCountLabel = $"{count} / {specs.Length} FORM AÇIK";
            }

            DrawHeader(panel, ease);
            DrawCards(panel, profile, specs, selectedId, ease);
            DrawFooter(panel, ease);

            GUI.color = prev;
        }

        private void DrawHeader(Rect panel, float alpha)
        {
            const float pad = 24f;
            float top = panel.y + 18f;
            float innerW = panel.width - pad * 2f;

            GUI.color = new Color(0.36f, 0.92f, 1f, 0.90f * alpha);
            GUI.Label(new Rect(panel.x + pad, top, 240f, 16f), "DAMLA KİMLİĞİ", _overlineStyle);

            GUI.color = new Color(0.96f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(panel.x + pad, top + 16f, 280f, 32f), "SIVI FORMLARI", _titleStyle);

            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;

            const float closeW = 142f;
            Rect closeRect = new Rect(panel.xMax - pad - closeW, top + 10f, closeW, 36f);
            bool closeHover = closeRect.Contains(mousePos);
            GlassUiTheme.DrawGlassPill(closeRect, new Color(0.24f, 0.94f, 0.88f, 1f), alpha, closeHover ? 0.36f : 0.18f);
            GUI.color = new Color(0.95f, 1f, 0.99f, alpha);
            if (_isOpen && GUI.Button(closeRect, "KAPAT  [ESC]", _buttonStyle))
            {
                GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                Close();
            }

            const float countW = 166f;
            Rect countRect = new Rect(closeRect.x - 12f - countW, top + 10f, countW, 36f);
            GlassUiTheme.DrawGlassPill(countRect, new Color(0.45f, 0.84f, 1f, 1f), alpha, 0.16f);
            GUI.color = new Color(0.88f, 0.96f, 1f, alpha);
            GUI.Label(countRect, _cachedUnlockedCountLabel, _pillStyle);

            GUI.color = new Color(0.32f, 0.90f, 1f, 0.28f * alpha);
            GUI.DrawTexture(new Rect(panel.x + pad, top + 56f, innerW, 1.5f), Texture2D.whiteTexture);
        }

        private void DrawCards(
            Rect panel,
            MetaProgressionProfile profile,
            LiquidFormSpec[] specs,
            LiquidFormId selectedId,
            float alpha)
        {
            const float pad = 22f;
            const float gap = 12f;
            float top = panel.y + 86f;
            float cardH = Mathf.Max(320f, panel.height - 144f);
            float cardW = (panel.width - pad * 2f - gap * (specs.Length - 1)) / specs.Length;

            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            Texture2D glowTex = MetaSkillTreeTextures.SoftGlow;

            for (int i = 0; i < specs.Length; i++)
            {
                LiquidFormSpec spec = specs[i];
                bool unlocked = LiquidFormRules.IsUnlocked(profile, spec.Id);
                bool selected = spec.Id == selectedId;
                bool newlyUnlocked = (MetaProgressionStore.RunNewlyUnlockedFormsMask & (1 << i)) != 0;

                Rect card = new Rect(panel.x + pad + i * (cardW + gap), top, cardW, cardH);
                bool hover = card.Contains(mousePos);

                Color accent = selected
                    ? new Color(1f, 0.84f, 0.28f, 1f)
                    : unlocked
                        ? spec.AccentColor
                        : new Color(0.40f, 0.48f, 0.58f, 0.70f);

                GUI.color = new Color(1f, 1f, 1f, (unlocked ? 0.98f : 0.74f) * alpha);
                GlassUiTheme.DrawGlassPanel(card, accent, topAccent: selected || newlyUnlocked);

                // Top status pill
                Rect badgeRect = new Rect(card.x + 10f, card.y + 10f, card.width - 20f, 20f);
                string badgeText = selected
                    ? "✓ AKTİF FORM"
                    : newlyUnlocked
                        ? "★ YENİ AÇILDI!"
                        : unlocked
                            ? "AÇIK"
                            : "🔒 KİLİTLİ";
                Color badgeCol = selected || newlyUnlocked
                    ? new Color(1f, 0.84f, 0.28f, 1f)
                    : accent;
                GlassUiTheme.DrawGlassPill(badgeRect, badgeCol, alpha * (unlocked ? 1f : 0.72f), selected || newlyUnlocked ? 0.36f : 0.16f);
                GUI.color = selected || newlyUnlocked
                    ? new Color(1f, 0.97f, 0.84f, alpha)
                    : new Color(0.90f, 0.96f, 1f, (unlocked ? 0.95f : 0.72f) * alpha);
                GUI.Label(badgeRect, badgeText, _pillStyle);

                // Procedural droplet preview orb with soft radial glow
                float orbSize = Mathf.Clamp(cardW * 0.46f, 72f, 98f);
                Vector2 orbCenter = new Vector2(card.x + card.width * 0.5f, card.y + 38f + orbSize * 0.56f);
                float glowDiam = orbSize * (selected || hover ? 2.15f : 1.75f);
                GUI.color = new Color(accent.r, accent.g, accent.b, (unlocked ? (selected ? 0.36f : 0.22f) : 0.08f) * alpha);
                GUI.DrawTexture(new Rect(orbCenter.x - glowDiam * 0.5f, orbCenter.y - glowDiam * 0.5f, glowDiam, glowDiam), glowTex);

                float orbScale = hover && unlocked ? 1.06f : 1f;
                float drawOrb = orbSize * orbScale;
                GUI.color = unlocked
                    ? new Color(1f, 1f, 1f, alpha)
                    : new Color(0.45f, 0.50f, 0.58f, 0.62f * alpha);
                GUI.DrawTexture(
                    new Rect(orbCenter.x - drawOrb * 0.5f, orbCenter.y - drawOrb * 0.5f, drawOrb, drawOrb),
                    LiquidFormTextures.GetPreviewOrb(spec.Id));

                float textY = orbCenter.y + orbSize * 0.58f;
                float innerX = card.x + 12f;
                float innerW = card.width - 24f;

                // Name + Tagline
                GUI.color = unlocked ? new Color(0.97f, 0.99f, 1f, alpha) : new Color(0.68f, 0.76f, 0.84f, 0.80f * alpha);
                GUI.Label(new Rect(innerX, textY, innerW, 22f), spec.DisplayNameTr, _cardTitleStyle);

                GUI.color = unlocked
                    ? new Color(accent.r, accent.g, accent.b, 0.92f * alpha)
                    : new Color(0.56f, 0.66f, 0.76f, 0.75f * alpha);
                GUI.Label(new Rect(innerX, textY + 21f, innerW, 28f), spec.TaglineTr, _cardTaglineStyle);

                // Advantages (+)
                float statsTop = textY + 52f;
                float actionReserve = 50f;
                float availH = Mathf.Max(64f, card.yMax - actionReserve - statsTop);
                float bonusH = availH * 0.62f;
                float tradeH = availH * 0.38f;

                GUI.color = unlocked ? new Color(0.52f, 0.98f, 0.82f, 0.96f * alpha) : new Color(0.58f, 0.70f, 0.74f, 0.72f * alpha);
                GUI.Label(new Rect(innerX, statsTop, innerW, bonusH), $"+ {spec.BonusSummaryTr}", _bonusStyle);

                // Trade-off (-)
                bool hasTradeoff = spec.Id != LiquidFormId.PureWater;
                GUI.color = hasTradeoff
                    ? (unlocked ? new Color(1f, 0.70f, 0.44f, 0.94f * alpha) : new Color(0.68f, 0.60f, 0.56f, 0.68f * alpha))
                    : new Color(0.66f, 0.80f, 0.90f, 0.76f * alpha);
                GUI.Label(new Rect(innerX, statsTop + bonusH, innerW, tradeH), hasTradeoff ? $"− {spec.TradeoffSummaryTr}" : spec.TradeoffSummaryTr, _tradeoffStyle);

                // Bottom action button or unlock requirement
                Rect btnRect = new Rect(card.x + 12f, card.yMax - 44f, card.width - 24f, 34f);
                if (!unlocked)
                {
                    GlassUiTheme.DrawGlassPill(btnRect, new Color(0.38f, 0.48f, 0.58f, 0.72f), alpha * 0.82f, 0.12f);
                    GUI.color = new Color(0.76f, 0.84f, 0.92f, 0.86f * alpha);
                    GUI.Label(btnRect, spec.UnlockRequirementTr, _lockStyle);
                }
                else if (selected)
                {
                    GlassUiTheme.DrawGlassPill(btnRect, new Color(1f, 0.84f, 0.28f, 1f), alpha, 0.36f);
                    GUI.color = new Color(1f, 0.97f, 0.84f, alpha);
                    GUI.Label(btnRect, "✓ SEÇİLİ", _buttonStyle);
                }
                else
                {
                    bool btnHover = btnRect.Contains(mousePos);
                    GlassUiTheme.DrawGlassPill(btnRect, spec.AccentColor, alpha, btnHover ? 0.36f : 0.18f);
                    GUI.color = new Color(0.95f, 0.99f, 1f, alpha);
                    if (_isOpen && GUI.Button(btnRect, "BU FORMU SEÇ", _buttonStyle))
                    {
                        if (MetaProgressionStore.TrySelectLiquidForm(spec.Id))
                            GlassfallAudioDirector.PlayCardSelect();
                    }
                }
            }
        }

        private void DrawFooter(Rect panel, float alpha)
        {
            string text = _showNextRunNotice
                ? "Değişiklikler bir sonraki yeni koşuda geçerli olur (Boss kontrol noktası mevcut sıvı formunu korur)"
                : "Her sıvı formu hem görünümünü hem oynanış tarzını değiştirir · Boss yenerek veya seviye atlayarak yeni formlar aç";
            GUI.color = _showNextRunNotice
                ? new Color(1f, 0.88f, 0.42f, 0.95f * alpha)
                : new Color(0.72f, 0.88f, 0.96f, 0.84f * alpha);
            GUI.Label(new Rect(panel.x + 24f, panel.yMax - 36f, panel.width - 48f, 22f), text, _footerStyle);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _overlineStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _overlineStyle.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _titleStyle.normal.textColor = Color.white;

            _pillStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _pillStyle.normal.textColor = Color.white;

            _cardTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _cardTitleStyle.normal.textColor = Color.white;

            _cardTaglineStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, alignment = TextAnchor.UpperCenter };
            _cardTaglineStyle.normal.textColor = Color.white;

            _bonusStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _bonusStyle.normal.textColor = Color.white;

            _tradeoffStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _tradeoffStyle.normal.textColor = Color.white;

            _lockStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            _lockStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _buttonStyle.normal.textColor = Color.white;

            _footerStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _footerStyle.normal.textColor = Color.white;
        }
    }
}
