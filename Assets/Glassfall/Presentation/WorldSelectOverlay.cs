using System;
using Glassfall.Gameplay.Meta;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Phase 1 Option B ("Prism Cut & Liquid Meniscus") World Select screen: three glass
    /// window cards (Sisli Pencere / Neon Cam / Fırtınalı Kule) with stage info, lore,
    /// Symbolic Key status and the readable Glass Memory (Cam Günlüğü) of each world.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldSelectOverlay : MonoBehaviour
    {
        private static WorldSelectOverlay _instance;
        private static int _lastClosedFrame = -1;

        public static bool IsOpen => _instance != null && _instance._isOpen;
        public static bool WasClosedThisFrame => _lastClosedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _lastClosedFrame = -1;
        }

        private bool _isOpen;
        private float _fade;
        private float _openedAt;
        private int _memoryOpenWorld = -1;
        private Action<WorldCampaignId> _onWorldChosen;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardSubStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _keyStyle;
        private GUIStyle _memoryTitleStyle;
        private GUIStyle _memoryBodyStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _lockStyle;
        private GUIStyle _fitStyle;
        private GUIStyle _popupTitleStyle;
        private GUIStyle _popupBodyStyle;
        private GUIStyle _popupKeyStyle;
        private readonly GUIContent _fitContent = new GUIContent();

        public static void Open(Action<WorldCampaignId> onWorldChosen)
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<WorldSelectOverlay>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("GlassfallWorldSelectOverlay");
                    _instance = go.AddComponent<WorldSelectOverlay>();
                }
            }

            _instance._onWorldChosen = onWorldChosen;
            _instance._isOpen = true;
            _instance._fade = 0f;
            _instance._openedAt = Time.unscaledTime;
            _instance._memoryOpenWorld = -1;
        }

        public static void Close()
        {
            if (_instance == null || !_instance._isOpen)
                return;

            _instance._isOpen = false;
            _instance._onWorldChosen = null;
            _lastClosedFrame = Time.frameCount;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
                return;
            }

            _instance = this;
        }

        private void OnDisable()
        {
            if (_isOpen)
                Close();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private static bool IsSubModalOpen =>
            LiquidFormOverlay.IsOpen || StormPactOverlay.IsOpen || MetaSkillTreeOverlay.IsOpen;

        private void Update()
        {
            if (!_isOpen)
                return;

            _fade = Mathf.MoveTowards(_fade, 1f, Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f) * 5.5f);

            if (IsSubModalOpen ||
                LiquidFormOverlay.WasClosedThisFrame ||
                StormPactOverlay.WasClosedThisFrame ||
                MetaSkillTreeOverlay.WasClosedThisFrame)
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_memoryOpenWorld >= 0)
                {
                    _memoryOpenWorld = -1;
                }
                else
                {
                    GlassfallAudioDirector.PlayMenuUiClick(0.78f);
                    Close();
                }
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _titleStyle = MakeStyle(24, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, false);
            _subStyle = MakeStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.76f, 0.90f, 1f, 0.92f), false);
            _cardTitleStyle = MakeStyle(17, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, false);
            _cardSubStyle = MakeStyle(11, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.80f, 0.90f, 1f, 0.9f), false);
            _bodyStyle = MakeStyle(12, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.88f, 0.95f, 1f, 0.94f), true);
            _keyStyle = MakeStyle(12, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, false);
            _memoryTitleStyle = MakeStyle(12, FontStyle.Bold, TextAnchor.MiddleLeft, GlassUiTheme.ChampagneGold, false);
            _memoryBodyStyle = MakeStyle(11, FontStyle.Italic, TextAnchor.UpperLeft, new Color(0.92f, 0.96f, 1f, 0.92f), true);
            _badgeStyle = MakeStyle(11, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, false);
            _btnStyle = MakeStyle(13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, false);
            _lockStyle = MakeStyle(11, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.70f, 0.95f), true);
            _fitStyle = new GUIStyle(GUI.skin.label);
            _popupTitleStyle = MakeStyle(20, FontStyle.Bold, TextAnchor.MiddleLeft, GlassUiTheme.ChampagneGold, false);
            _popupKeyStyle = MakeStyle(12, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.80f, 0.92f, 1f, 0.92f), false);
            _popupBodyStyle = MakeStyle(15, FontStyle.Italic, TextAnchor.UpperLeft, new Color(0.93f, 0.97f, 1f, 0.97f), true);
        }

        private static GUIStyle MakeStyle(int size, FontStyle fontStyle, TextAnchor anchor, Color color, bool wrap)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = fontStyle,
                alignment = anchor,
                wordWrap = wrap,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            style.normal.textColor = color;
            return style;
        }

        /// <summary>
        /// Draws text that always fits its rect: the font shrinks (down to minSize) until a single
        /// line fits the width, or wrapped text fits the height. Nothing is ever cut off mid-word.
        /// </summary>
        private void DrawFitted(Rect rect, string text, GUIStyle baseStyle, int minSize)
        {
            if (string.IsNullOrEmpty(text) || rect.width < 4f || rect.height < 4f)
                return;

            _fitStyle.font = baseStyle.font;
            _fitStyle.fontStyle = baseStyle.fontStyle;
            _fitStyle.alignment = baseStyle.alignment;
            _fitStyle.wordWrap = baseStyle.wordWrap;
            _fitStyle.clipping = TextClipping.Clip;
            _fitStyle.padding = baseStyle.padding;
            _fitStyle.margin = baseStyle.margin;
            _fitStyle.richText = false;
            _fitStyle.normal.textColor = baseStyle.normal.textColor;

            _fitContent.text = text;
            int size = baseStyle.fontSize;
            int floor = Mathf.Max(7, Mathf.Min(minSize, size));
            for (; size > floor; size--)
            {
                _fitStyle.fontSize = size;
                bool fits = baseStyle.wordWrap
                    ? _fitStyle.CalcHeight(_fitContent, rect.width) <= rect.height + 0.5f
                    : _fitStyle.CalcSize(_fitContent).x <= rect.width + 0.5f;
                if (fits)
                    break;
            }

            _fitStyle.fontSize = size;
            GUI.Label(rect, _fitContent, _fitStyle);
        }

        private void OnGUI()
        {
            if (!_isOpen || IsSubModalOpen)
                return;

            EnsureStyles();
            GUI.depth = -170;

            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.03f, 0.07f, 0.84f * _fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;

            float panelW = Mathf.Min(1120f, Screen.width - 24f);
            float panelH = Mathf.Min(620f, Screen.height - 20f);
            Rect panel = new Rect((Screen.width - panelW) * 0.5f, (Screen.height - panelH) * 0.5f, panelW, panelH);
            GlassUiTheme.DrawGlassPanel(panel, GlassUiTheme.RefractiveAqua, topAccent: true);

            bool compact = panelH < 560f;
            int keysMask = MetaProgressionStore.SymbolicKeysMask;
            int keyCount = CountBits(keysMask);

            // Header (left of the two top-bar buttons, which take the right 440px)
            float headerW = Mathf.Max(200f, panel.width - 24f - 452f);
            float titleY = panel.y + (compact ? 12f : 16f);
            float titleH = compact ? 26f : 32f;
            GUI.color = new Color(1f, 1f, 1f, _fade);
            DrawFitted(new Rect(panel.x + 24f, titleY, headerW, titleH), "◈ DÜNYA SEÇİMİ · PENCERENİN HAFIZASI", _titleStyle, 14);
            GUI.color = new Color(0.78f, 0.92f, 1f, 0.92f * _fade);
            DrawFitted(
                new Rect(panel.x + 24f, titleY + titleH + 2f, headerW, 18f),
                $"Her dünya 6 aşamalı bağımsız bir sefer. Sembolik Anahtarlar: {keyCount} / {WorldCampaignRules.WorldCount}",
                _subStyle,
                9);

            // While the memory popup is open, everything underneath is drawn but never receives input.
            bool popupOpen = _memoryOpenWorld >= 0 && WorldCampaignRules.IsValidWorldIndex(_memoryOpenWorld);
            bool interactUnder = !popupOpen || Event.current == null || Event.current.type == EventType.Repaint;

            if (interactUnder)
                DrawTopBar(panel, compact);

            float footerH = compact ? 48f : 60f;
            float gridX = panel.x + 18f;
            float gridY = titleY + titleH + 26f;
            float gridW = panel.width - 36f;
            float gridH = panel.yMax - footerH - gridY;
            const float gap = 14f;
            float cardW = (gridW - gap * 2f) / 3f;

            if (interactUnder)
            {
                for (int i = 0; i < WorldCampaignRules.WorldCount; i++)
                {
                    Rect card = new Rect(gridX + i * (cardW + gap), gridY, cardW, gridH);
                    DrawWorldCard(card, WorldCampaignRules.GetSpecByIndex(i), keysMask, compact);
                }
            }

            float backH = compact ? 32f : 36f;
            Rect backRect = new Rect(panel.x + 24f, panel.yMax - footerH + (footerH - backH) * 0.5f, 164f, backH);
            if (interactUnder &&
                GlassUiTheme.DrawPrismButton(backRect, "GERİ  [ESC]", GlassUiTheme.PaleSilver, _btnStyle, _fade, controlKey: "WorldSelect_Back"))
            {
                GlassfallAudioDirector.PlayMenuUiClick(0.78f);
                Close();
            }

            GUI.color = new Color(0.72f, 0.86f, 0.96f, 0.78f * _fade);
            DrawFitted(
                new Rect(backRect.xMax + 18f, backRect.y, panel.xMax - 24f - (backRect.xMax + 18f), backH),
                "Son Boss’u yen, düşen Sembolik Anahtar Kalıntısını topla ve bir sonraki camın mührünü kır.",
                _subStyle,
                9);

            if (popupOpen)
                DrawMemoryPopup(WorldCampaignRules.GetSpecByIndex(_memoryOpenWorld));

            GlassUiTheme.DrawActiveWaterSplashes();
            GUI.color = prev;
        }

        /// <summary>Centered "Cam Anısı" story popup over a dimmed backdrop. Click outside, KAPAT or ESC closes it.</summary>
        private void DrawMemoryPopup(WorldCampaignSpec spec)
        {
            GUI.color = new Color(0f, 0.01f, 0.03f, 0.62f * _fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            const float padX = 30f;
            const float padTop = 24f;
            const float padBottom = 22f;
            float w = Mathf.Min(600f, Screen.width - 48f);
            float textW = w - padX * 2f;

            _fitContent.text = spec.GlassMemoryBodyTr;
            float maxH = Screen.height - 48f;
            float bodyH = _popupBodyStyle.CalcHeight(_fitContent, textW);
            float fixedH = padTop + 28f + 20f + 18f + 16f + 34f + padBottom;
            bodyH = Mathf.Min(bodyH, maxH - fixedH);
            float h = fixedH + bodyH;
            Rect popup = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.color = new Color(1f, 1f, 1f, _fade);
            GlassUiTheme.DrawGlassPanel(popup, spec.AccentColor, topAccent: true);

            float x = popup.x + padX;
            float y = popup.y + padTop;
            GUI.color = new Color(1f, 1f, 1f, _fade);
            DrawFitted(new Rect(x, y, textW, 28f), $"CAM ANISI #{spec.WorldIndex + 1} · {spec.GlassMemoryTitleTr}", _popupTitleStyle, 12);
            y += 28f;
            DrawFitted(new Rect(x, y, textW, 20f), $"{spec.KeySymbolGlyph} {spec.KeyDisplayNameTr}  ·  {spec.NumberedTitleTr}", _popupKeyStyle, 9);
            y += 20f;
            GlassUiTheme.DrawPrismDivider(new Rect(x, y + 5f, textW, 8f), spec.AccentColor, _fade);
            y += 18f;
            GUI.color = new Color(1f, 1f, 1f, _fade);
            DrawFitted(new Rect(x, y, textW, bodyH), spec.GlassMemoryBodyTr, _popupBodyStyle, 10);
            y += bodyH + 16f;

            Rect closeRect = new Rect(popup.center.x - 90f, y, 180f, 34f);
            bool close = GlassUiTheme.DrawPrismButton(closeRect, "KAPAT  [ESC]", spec.AccentColor, _btnStyle, _fade, controlKey: "WorldSelect_MemoryClose");
            if (!close &&
                Event.current != null &&
                Event.current.type == EventType.MouseDown &&
                !popup.Contains(Event.current.mousePosition))
            {
                close = true;
                Event.current.Use();
            }

            if (close)
            {
                GlassfallAudioDirector.PlayMenuUiClick(0.7f);
                _memoryOpenWorld = -1;
            }
        }

        private void DrawTopBar(Rect panel, bool compact)
        {
            float h = compact ? 30f : 34f;
            float y = panel.y + (compact ? 12f : 18f);
            LiquidFormId form = MetaProgressionStore.SelectedLiquidForm;
            LiquidFormSpec formSpec = LiquidFormRules.GetSpec(form);
            Rect liquidRect = new Rect(panel.xMax - 440f, y, 206f, h);
            if (GlassUiTheme.DrawPrismButton(liquidRect, $"💧 SIVI: {formSpec.DisplayNameTr}", formSpec.AccentColor, _badgeStyle, _fade, controlKey: "WorldSelect_Liquid"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                LiquidFormOverlay.Open(showNextRunNotice: false);
            }

            int pressure = MetaProgressionStore.SelectedStormPressure;
            Rect pactRect = new Rect(panel.xMax - 224f, y, 204f, h);
            Color pactAccent = pressure > 0 ? GlassUiTheme.ChampagneGold : new Color(0.76f, 0.56f, 1.0f, 1f);
            string pactLabel = pressure > 0 ? $"⚡ SÖZLEŞME · BASINÇ {pressure}" : "⚡ FIRTINA SÖZLEŞMELERİ";
            if (GlassUiTheme.DrawPrismButton(pactRect, pactLabel, pactAccent, _badgeStyle, _fade, highlighted: pressure > 0, controlKey: "WorldSelect_Pacts"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                StormPactOverlay.Open();
            }
        }

        private void DrawWorldCard(Rect card, WorldCampaignSpec spec, int keysMask, bool compact)
        {
            bool unlocked = WorldCampaignRules.IsWorldUnlocked(keysMask, spec.Id);
            bool keyCollected = WorldCampaignRules.HasKey(keysMask, spec.DroppedSymbolicKey);
            bool selected = MetaProgressionStore.SelectedWorld == spec.Id;
            float pulse = 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime - _openedAt) * 2.4f + spec.WorldIndex);

            Color accent = unlocked ? spec.AccentColor : new Color(0.42f, 0.52f, 0.62f, 0.75f);
            GlassUiTheme.DrawGlassPanel(card, accent, topAccent: unlocked);

            float x = card.x + 14f;
            float w = card.width - 28f;
            float y = card.y + 10f;

            // Window "pane" header: the prism cut eats ~18px on each side and ~10px top/bottom,
            // so text is inset well inside the pill.
            float paneH = compact ? 58f : 68f;
            Rect pane = new Rect(x, y, w, paneH);
            GlassUiTheme.DrawGlassPill(pane, accent, _fade, unlocked ? 0.20f + pulse * 0.08f : 0.06f, unlocked ? pulse : 0f);
            float textX = pane.x + 20f;
            float textW = pane.width - 40f;
            float titleH = paneH * 0.40f;
            float subH = paneH * 0.26f;
            float textTop = pane.y + (paneH - titleH - subH) * 0.5f;
            GUI.color = unlocked ? new Color(1f, 1f, 1f, _fade) : new Color(0.72f, 0.80f, 0.88f, 0.8f * _fade);
            DrawFitted(new Rect(textX, textTop, textW, titleH), spec.NumberedTitleTr, _cardTitleStyle, 11);
            GUI.color = new Color(1f, 1f, 1f, (unlocked ? 0.92f : 0.6f) * _fade);
            DrawFitted(new Rect(textX, textTop + titleH, textW, subH), spec.SubtitleTr, _cardSubStyle, 8);
            y += paneH + 6f;

            float pillH = compact ? 20f : 24f;
            Rect stagePill = new Rect(x, y, w, pillH);
            GlassUiTheme.DrawGlassPill(stagePill, accent, _fade, 0.10f);
            GUI.color = new Color(0.94f, 0.98f, 1f, (unlocked ? 0.95f : 0.6f) * _fade);
            DrawFitted(new Rect(stagePill.x + 16f, stagePill.y, stagePill.width - 32f, pillH),
                $"{spec.StageCount} AŞAMA · 2 ÖNCÜ · DÜNYA SONU BOSS’U", _badgeStyle, 8);
            y += pillH + 6f;

            float enterH = compact ? 30f : 36f;
            Rect enterRect = new Rect(x, card.yMax - enterH - 10f, w, enterH);

            float descH = compact ? 34f : 46f;
            GUI.color = new Color(1f, 1f, 1f, (unlocked ? 1f : 0.62f) * _fade);
            DrawFitted(new Rect(x + 2f, y, w - 4f, descH), spec.WorldDescriptionTr, _bodyStyle, 9);
            y += descH + 2f;

            GlassUiTheme.DrawPrismDivider(new Rect(x, y, w, 8f), accent, _fade * 0.8f);
            y += 10f;

            // Symbolic Key status
            GUI.color = keyCollected
                ? new Color(GlassUiTheme.ChampagneGold.r, GlassUiTheme.ChampagneGold.g, GlassUiTheme.ChampagneGold.b, _fade)
                : new Color(0.80f, 0.88f, 0.96f, 0.85f * _fade);
            string keyState = keyCollected ? "✓ ALINDI" : "◇ BEKLİYOR";
            DrawFitted(new Rect(x + 2f, y, w - 4f, 18f), $"{spec.KeySymbolGlyph} {spec.KeyDisplayNameTr}  ·  {keyState}", _keyStyle, 9);
            y += 22f;

            // Glass Memory (Cam Anısı): a compact box sized to its text. Clicking a collected
            // memory opens the full story in a popup. Padding clears the panel's inner filigree
            // frame and its 45° corner chamfers.
            const float memPadX = 18f;
            const float memPadTop = 13f;
            const float memPadBottom = 13f;
            const float memTitleH = 18f;
            const float memGap = 5f;
            float memTextW = w - memPadX * 2f;
            string memoryBody = keyCollected
                ? $"“{spec.KeyLoreSnippetTr}”\n[Anının tamamını okumak için tıkla]"
                : "Bu dünyanın Son Boss’unu yenip kalıntıyı topladığında okunabilir.";
            float maxMemoryH = Mathf.Max(48f, enterRect.y - 8f - y);
            _fitContent.text = memoryBody;
            float bodyH = _memoryBodyStyle.CalcHeight(_fitContent, memTextW);
            float memoryH = Mathf.Min(maxMemoryH, memPadTop + memTitleH + memGap + bodyH + memPadBottom);
            bodyH = memoryH - memPadTop - memTitleH - memGap - memPadBottom;
            Rect memoryRect = new Rect(x, y, w, memoryH);

            bool hovered = keyCollected && Event.current != null && memoryRect.Contains(Event.current.mousePosition);
            GUI.color = new Color(1f, 1f, 1f, (keyCollected ? 1f : 0.75f) * _fade);
            GlassUiTheme.DrawGlassPanel(
                memoryRect,
                keyCollected ? GlassUiTheme.ChampagneGold : new Color(0.5f, 0.6f, 0.7f, 0.6f),
                topAccent: hovered);

            GUI.color = keyCollected ? new Color(1f, 1f, 1f, _fade) : new Color(0.74f, 0.82f, 0.90f, 0.75f * _fade);
            DrawFitted(new Rect(memoryRect.x + memPadX, memoryRect.y + memPadTop, memTextW, memTitleH),
                keyCollected
                    ? $"CAM ANISI #{spec.WorldIndex + 1} · {spec.GlassMemoryTitleTr}"
                    : $"CAM ANISI #{spec.WorldIndex + 1} · MÜHÜRLÜ",
                _memoryTitleStyle,
                8);
            GUI.color = keyCollected ? new Color(1f, 1f, 1f, _fade) : new Color(0.74f, 0.82f, 0.90f, 0.70f * _fade);
            DrawFitted(new Rect(memoryRect.x + memPadX, memoryRect.y + memPadTop + memTitleH + memGap, memTextW, bodyH),
                memoryBody, _memoryBodyStyle, 7);

            if (keyCollected &&
                Event.current != null &&
                Event.current.type == EventType.MouseDown &&
                memoryRect.Contains(Event.current.mousePosition))
            {
                _memoryOpenWorld = spec.WorldIndex;
                GlassfallAudioDirector.PlayMenuUiClick(0.7f);
                Event.current.Use();
            }

            // Enter / locked footer
            if (unlocked)
            {
                string label = selected ? "▶ BU DÜNYAYA GİR" : "BU DÜNYAYA GİR";
                if (GlassUiTheme.DrawPrismButton(enterRect, label, spec.AccentColor, _btnStyle, _fade, highlighted: selected, controlKey: $"WorldSelect_Enter_{spec.WorldIndex}") &&
                    _fade > 0.35f)
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    GlassUiTheme.SpawnWaterSplash(enterRect.center, spec.AccentColor);
                    MetaProgressionStore.TrySelectWorld(spec.Id);
                    Action<WorldCampaignId> callback = _onWorldChosen;
                    Close();
                    callback?.Invoke(spec.Id);
                }
            }
            else
            {
                GlassUiTheme.DrawGlassPill(enterRect, new Color(0.9f, 0.5f, 0.42f, 0.8f), _fade, 0.06f);
                GUI.color = new Color(1f, 1f, 1f, _fade);
                DrawFitted(new Rect(enterRect.x + 18f, enterRect.y + 2f, enterRect.width - 36f, enterRect.height - 4f),
                    "🔒 " + WorldCampaignRules.GetLockedHintTr(spec.Id), _lockStyle, 8);
            }
        }

        private static int CountBits(int mask)
        {
            int count = 0;
            for (int i = 0; i < WorldCampaignRules.WorldCount; i++)
            {
                if ((mask & (1 << i)) != 0)
                    count++;
            }

            return count;
        }
    }
}
