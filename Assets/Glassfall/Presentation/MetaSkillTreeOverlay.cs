using Glassfall.Gameplay.Meta;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Frosted-glass permanent Meta Skill Tree modal ("YETENEK AĞACI").
    /// Accessible from Main Menu (editable), End-of-Run Summary (editable, with next-run
    /// notice during World Boss checkpoint retry), and Pause Menu (read-only).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MetaSkillTreeOverlay : MonoBehaviour
    {
        private static MetaSkillTreeOverlay _instance;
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
        private bool _readOnly;
        private bool _showNextRunNotice;
        private float _fade;
        private int _hoveredNodeIndex = -1;

        // Cached strings to avoid per-Repaint GC allocations
        private int _cachedTotalXp = -1;
        private int _cachedSpentPoints = -1;
        private int _cachedLevel = -1;
        private int _cachedHoverIndex = -1;
        private string _cachedHoverDetail = string.Empty;
        private string _cachedLevelLabel = string.Empty;
        private string _cachedXpLabel = string.Empty;
        private string _cachedPointsLabel = string.Empty;
        private float _cachedXpProgress01;
        private MetaSkillNodeSpec[] _specs;

        private static readonly string[,] RankStrings =
        {
            { "0 / 1", "1 / 1", "1 / 1", "1 / 1" },
            { "0 / 2", "1 / 2", "2 / 2", "2 / 2" },
            { "0 / 3", "1 / 3", "2 / 3", "3 / 3" }
        };

        private GUIStyle _overlineStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _pillLabelStyle;
        private GUIStyle _xpLabelStyle;
        private GUIStyle _branchHeaderStyle;
        private GUIStyle _tierTagStyle;
        private GUIStyle _rankTagStyle;
        private GUIStyle _nodeTitleStyle;
        private GUIStyle _nodeEffectStyle;
        private GUIStyle _footerDetailStyle;
        private GUIStyle _buttonStyle;

        public static MetaSkillTreeOverlay EnsureInstalled()
        {
            if (_instance != null)
                return _instance;

            _instance = FindAnyObjectByType<MetaSkillTreeOverlay>();
            if (_instance != null)
                return _instance;

            GameObject host = new GameObject("GlassfallSkillTreeOverlay");
            _instance = host.AddComponent<MetaSkillTreeOverlay>();
            return _instance;
        }

        public static void Open(bool readOnly, bool showNextRunNotice = false)
        {
            MetaSkillTreeOverlay overlay = EnsureInstalled();
            overlay._readOnly = readOnly;
            overlay._showNextRunNotice = showNextRunNotice;
            overlay._isOpen = true;
            overlay._hoveredNodeIndex = -1;
            IsOpen = true;
        }

        public static void Close()
        {
            if (!IsOpen && (_instance == null || !_instance._isOpen))
                return;

            _closedFrame = Time.frameCount;
            IsOpen = false;
            if (_instance != null)
            {
                _instance._isOpen = false;
                _instance._hoveredNodeIndex = -1;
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
            RefreshCachedProfileStrings();

            float ease = _fade * _fade * (3f - 2f * _fade);
            float sw = Screen.width;
            float sh = Screen.height;

            GUI.depth = -250;
            Color prev = GUI.color;

            // Dimmed midnight glass veil
            GUI.color = new Color(0.008f, 0.020f, 0.044f, 0.78f * ease);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            float panelW = Mathf.Min(1080f, sw - 40f);
            float panelH = Mathf.Min(652f, sh - 32f);
            float slideY = (1f - ease) * 18f;
            Rect panel = new Rect((sw - panelW) * 0.5f, (sh - panelH) * 0.5f + slideY, panelW, panelH);

            GUI.color = new Color(1f, 1f, 1f, ease);
            GlassUiTheme.DrawGlassPanel(panel, new Color(0.28f, 0.90f, 1f, 0.90f), topAccent: true);

            MetaProgressionProfile profile = MetaProgressionStore.Current;
            DrawHeader(panel, profile, ease);
            DrawBranches(panel, profile, ease);
            DrawFooter(panel, profile, ease);

            GUI.color = prev;
        }

        private void DrawHeader(Rect panel, MetaProgressionProfile profile, float alpha)
        {
            float pad = 24f;
            float top = panel.y + 18f;
            float innerW = panel.width - pad * 2f;

            // Left title block
            GUI.color = new Color(0.36f, 0.92f, 1f, 0.90f * alpha);
            GUI.Label(new Rect(panel.x + pad, top, 240f, 16f), "KALICI GELİŞİM", _overlineStyle);

            GUI.color = new Color(0.96f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(panel.x + pad, top + 16f, 260f, 34f), "YETENEK AĞACI", _titleStyle);

            // Center Level + XP Progress bar
            float centerW = Mathf.Clamp(innerW * 0.38f, 240f, 360f);
            float centerX = panel.x + (panel.width - centerW) * 0.5f;
            Rect levelRect = new Rect(centerX, top + 2f, centerW, 22f);
            GUI.color = new Color(0.92f, 0.98f, 1f, 0.96f * alpha);
            GUI.Label(levelRect, _cachedLevelLabel, _pillLabelStyle);

            Rect xpBarRect = new Rect(centerX, top + 26f, centerW, 10f);
            Color xpCol = profile.Level >= MetaSkillTreeRules.MaxLevel
                ? new Color(1f, 0.86f, 0.30f, alpha)
                : new Color(0.28f, 0.94f, 0.88f, alpha);
            GlassUiTheme.DrawGlassBar(xpBarRect, _cachedXpProgress01, xpCol);

            GUI.color = new Color(0.72f, 0.88f, 0.98f, 0.90f * alpha);
            GUI.Label(new Rect(centerX, top + 38f, centerW, 16f), _cachedXpLabel, _xpLabelStyle);

            // Right available points pill
            float ptsW = 228f;
            Rect ptsRect = new Rect(panel.xMax - pad - ptsW, top + 10f, ptsW, 34f);
            bool hasPoints = profile.AvailableSkillPoints > 0;
            Color ptsAccent = hasPoints
                ? new Color(1f, 0.84f, 0.28f, 1f)
                : new Color(0.45f, 0.62f, 0.76f, 0.85f);
            GlassUiTheme.DrawGlassPill(ptsRect, ptsAccent, alpha, hasPoints ? 0.30f : 0.12f);
            GUI.color = hasPoints
                ? new Color(1f, 0.96f, 0.82f, alpha)
                : new Color(0.78f, 0.88f, 0.96f, 0.85f * alpha);
            GUI.Label(ptsRect, _cachedPointsLabel, _pillLabelStyle);

            // Header divider
            GUI.color = new Color(0.32f, 0.90f, 1f, 0.30f * alpha);
            GUI.DrawTexture(new Rect(panel.x + pad, top + 58f, innerW, 1.5f), Texture2D.whiteTexture);
        }

        private void DrawBranches(Rect panel, MetaProgressionProfile profile, float alpha)
        {
            float pad = 24f;
            float top = panel.y + 88f;
            float footerReserve = 78f;
            float bodyH = Mathf.Max(260f, panel.height - (top - panel.y) - footerReserve);
            float colGap = 18f;
            float colW = (panel.width - pad * 2f - colGap * 2f) / 3f;

            MetaSkillNodeSpec[] specs = _specs ?? (_specs = MetaSkillTreeRules.GetAllNodeSpecs());
            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            int newHover = -1;

            for (int b = 0; b < 3; b++)
            {
                MetaSkillBranch branch = (MetaSkillBranch)b;
                Color branchCol = GetBranchColor(branch);
                float colX = panel.x + pad + b * (colW + colGap);

                // Branch Header Pill
                Rect headerRect = new Rect(colX, top, colW, 28f);
                GlassUiTheme.DrawGlassPill(headerRect, branchCol, alpha, 0.22f);
                GUI.color = new Color(0.95f, 0.99f, 1f, alpha);
                GUI.Label(headerRect, GetBranchTitle(branch), _branchHeaderStyle);

                float cardsTop = top + 36f;
                float cardGap = 14f;
                float cardH = Mathf.Max(64f, (bodyH - 36f - cardGap * 3f) / 4f);

                // Draw vertical connector lines between tiers (T1 -> T2 -> T3 -> T4)
                float lineX = colX + colW * 0.5f - 1.5f;
                for (int t = 0; t < 3; t++)
                {
                    int upperIdx = b * 4 + t;
                    int upperRank = profile.GetRank(specs[upperIdx].Id);
                    float yStart = cardsTop + t * (cardH + cardGap) + cardH;
                    Color lineCol = upperRank > 0
                        ? new Color(branchCol.r, branchCol.g, branchCol.b, 0.85f * alpha)
                        : new Color(0.38f, 0.48f, 0.58f, 0.40f * alpha);
                    GUI.color = lineCol;
                    GUI.DrawTexture(new Rect(lineX, yStart, 3f, cardGap), Texture2D.whiteTexture);
                }

                // Draw 4 tier cards
                for (int t = 0; t < 4; t++)
                {
                    int idx = b * 4 + t;
                    MetaSkillNodeSpec spec = specs[idx];
                    Rect cardRect = new Rect(colX, cardsTop + t * (cardH + cardGap), colW, cardH);

                    int rank = profile.GetRank(spec.Id);
                    bool isMaxed = rank >= spec.MaxRank;
                    bool prereqMet = !spec.Prerequisite.HasValue || profile.GetRank(spec.Prerequisite.Value) >= 1;
                    bool canInvest = !_readOnly && MetaSkillTreeRules.CanInvestPoint(profile, spec.Id);
                    bool isHovered = cardRect.Contains(mousePos);
                    if (isHovered)
                        newHover = idx;

                    Color cardAccent;
                    float fillBoost;
                    if (isMaxed)
                    {
                        cardAccent = new Color(1f, 0.84f, 0.28f, 1f);
                        fillBoost = isHovered ? 0.30f : 0.22f;
                    }
                    else if (rank > 0)
                    {
                        cardAccent = new Color(0.24f, 0.96f, 0.78f, 1f);
                        fillBoost = canInvest && isHovered ? 0.32f : 0.18f;
                    }
                    else if (canInvest)
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                        cardAccent = Color.Lerp(branchCol, Color.white, isHovered ? 0.35f : pulse * 0.16f);
                        fillBoost = isHovered ? 0.32f : 0.18f;
                    }
                    else if (prereqMet)
                    {
                        cardAccent = new Color(branchCol.r * 0.72f, branchCol.g * 0.72f, branchCol.b * 0.72f, 0.72f);
                        fillBoost = 0.08f;
                    }
                    else
                    {
                        cardAccent = new Color(0.38f, 0.46f, 0.56f, 0.60f);
                        fillBoost = 0.04f;
                    }

                    GUI.color = new Color(1f, 1f, 1f, (prereqMet ? 0.98f : 0.68f) * alpha);
                    GlassUiTheme.DrawGlassPanel(cardRect, cardAccent, topAccent: spec.Tier == 4 || isMaxed);

                    if (fillBoost > 0.06f)
                    {
                        GUI.color = new Color(cardAccent.r, cardAccent.g, cardAccent.b, fillBoost * 0.45f * alpha);
                        GUI.DrawTexture(
                            new Rect(cardRect.x + 3f, cardRect.y + 3f, cardRect.width - 6f, cardRect.height - 6f),
                            Texture2D.whiteTexture);
                    }

                    // Tier tag (top-left) & Rank badge (top-right)
                    string tierTag = !prereqMet
                        ? (spec.Tier == 4 ? "🔒 ZİRVE" : $"🔒 K{spec.Tier}")
                        : (spec.Tier == 4 ? "★ ZİRVE" : $"K{spec.Tier}");
                    GUI.color = isMaxed
                        ? new Color(1f, 0.92f, 0.48f, alpha)
                        : prereqMet
                            ? new Color(branchCol.r, branchCol.g, branchCol.b, 0.95f * alpha)
                            : new Color(0.62f, 0.70f, 0.80f, 0.78f * alpha);
                    GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 6f, 88f, 16f), tierTag, _tierTagStyle);

                    Rect rankRect = new Rect(cardRect.xMax - 62f, cardRect.y + 5f, 50f, 18f);
                    GlassUiTheme.DrawGlassPill(rankRect, cardAccent, alpha * (prereqMet ? 1f : 0.7f), isMaxed ? 0.35f : 0.16f);
                    GUI.color = isMaxed
                        ? new Color(1f, 0.97f, 0.84f, alpha)
                        : new Color(0.92f, 0.98f, 1f, (prereqMet ? 0.96f : 0.70f) * alpha);
                    GUI.Label(rankRect, GetRankString(rank, spec.MaxRank), _rankTagStyle);

                    // Node Title
                    GUI.color = prereqMet
                        ? new Color(0.97f, 0.99f, 1f, alpha)
                        : new Color(0.68f, 0.76f, 0.84f, 0.78f * alpha);
                    GUI.Label(
                        new Rect(cardRect.x + 12f, cardRect.y + 23f, cardRect.width - 24f, 20f),
                        spec.DisplayNameTr,
                        _nodeTitleStyle);

                    // Node Effect Summary
                    GUI.color = prereqMet
                        ? new Color(0.76f, 0.90f, 0.98f, 0.92f * alpha)
                        : new Color(0.56f, 0.66f, 0.76f, 0.72f * alpha);
                    GUI.Label(
                        new Rect(cardRect.x + 12f, cardRect.y + 42f, cardRect.width - 24f, Mathf.Max(20f, cardRect.height - 46f)),
                        spec.EffectSummaryTr,
                        _nodeEffectStyle);

                    // Transparent button hit area (ignore clicks while fading out)
                    if (_isOpen && GUI.Button(cardRect, GUIContent.none, GUIStyle.none))
                    {
                        if (canInvest && MetaProgressionStore.TryInvestPoint(spec.Id))
                        {
                            GlassfallAudioDirector.PlayCardSelect();
                            RefreshCachedProfileStrings();
                        }
                        else
                        {
                            GlassfallAudioDirector.PlayDropletPop(0.55f, 0.78f);
                        }
                    }
                }
            }

            if (Event.current == null || Event.current.type == EventType.Repaint || Event.current.type == EventType.Layout)
                _hoveredNodeIndex = newHover;
        }

        private void DrawFooter(Rect panel, MetaProgressionProfile profile, float alpha)
        {
            float pad = 24f;
            float footerTop = panel.yMax - 68f;
            float innerW = panel.width - pad * 2f;

            GUI.color = new Color(0.32f, 0.90f, 1f, 0.26f * alpha);
            GUI.DrawTexture(new Rect(panel.x + pad, footerTop - 6f, innerW, 1.5f), Texture2D.whiteTexture);

            bool showRespec = !_readOnly && profile.SpentSkillPoints > 0;
            float closeW = 148f;
            float respecW = showRespec ? 186f : 0f;
            float buttonsTotalW = closeW + (showRespec ? respecW + 12f : 0f);
            float detailW = Mathf.Max(180f, innerW - buttonsTotalW - 18f);

            string footerText;
            Color footerCol;
            MetaSkillNodeSpec[] specs = _specs ?? (_specs = MetaSkillTreeRules.GetAllNodeSpecs());
            if (_hoveredNodeIndex >= 0 && _hoveredNodeIndex < specs.Length)
            {
                if (_cachedHoverIndex != _hoveredNodeIndex)
                {
                    _cachedHoverIndex = _hoveredNodeIndex;
                    MetaSkillNodeSpec hovered = specs[_hoveredNodeIndex];
                    _cachedHoverDetail = $"{hovered.DisplayNameTr}: {hovered.DetailTr}";
                }
                footerText = _cachedHoverDetail;
                footerCol = new Color(0.92f, 0.98f, 1f, 0.96f * alpha);
            }
            else if (_readOnly)
            {
                footerText = "Yetenek puanları Ana Menü veya Koşu Sonunda harcanır (Salt Okunur Görünüm)";
                footerCol = new Color(0.86f, 0.90f, 0.98f, 0.88f * alpha);
            }
            else if (_showNextRunNotice)
            {
                footerText = "Değişiklikler bir sonraki yeni koşuda geçerli olur (Boss kontrol noktası mevcut yapıyı korur)";
                footerCol = new Color(1f, 0.88f, 0.42f, 0.95f * alpha);
            }
            else
            {
                footerText = "Bir yetenek düğümüne tıkla ve kalıcı güçlendirme aç · Puanları dilediğin zaman ücretsiz sıfırlayabilirsin";
                footerCol = new Color(0.74f, 0.88f, 0.96f, 0.88f * alpha);
            }

            GUI.color = footerCol;
            GUI.Label(new Rect(panel.x + pad, footerTop + 4f, detailW, 48f), footerText, _footerDetailStyle);

            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            float btnY = footerTop + 8f;
            const float btnH = 40f;

            if (showRespec)
            {
                Rect respecRect = new Rect(panel.xMax - pad - closeW - 12f - respecW, btnY, respecW, btnH);
                bool hover = respecRect.Contains(mousePos);
                GlassUiTheme.DrawGlassPill(respecRect, new Color(1f, 0.56f, 0.36f, 1f), alpha, hover ? 0.34f : 0.16f);
                GUI.color = new Color(1f, 0.92f, 0.88f, alpha);
                if (_isOpen && GUI.Button(respecRect, "↺ PUANLARI SIFIRLA", _buttonStyle))
                {
                    MetaProgressionStore.RespecAll();
                    GlassfallAudioDirector.PlayDropletPop(0.82f, 0.90f);
                    RefreshCachedProfileStrings();
                }
            }

            Rect closeRect = new Rect(panel.xMax - pad - closeW, btnY, closeW, btnH);
            bool closeHover = closeRect.Contains(mousePos);
            GlassUiTheme.DrawGlassPill(closeRect, new Color(0.24f, 0.94f, 0.88f, 1f), alpha, closeHover ? 0.36f : 0.18f);
            GUI.color = new Color(0.95f, 1f, 0.99f, alpha);
            if (_isOpen && GUI.Button(closeRect, "KAPAT  [ESC]", _buttonStyle))
            {
                GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                Close();
            }
        }

        private void RefreshCachedProfileStrings()
        {
            MetaProgressionProfile profile = MetaProgressionStore.Current;
            int spent = profile.SpentSkillPoints;
            if (profile.TotalXp == _cachedTotalXp &&
                spent == _cachedSpentPoints &&
                profile.Level == _cachedLevel)
            {
                return;
            }

            _cachedTotalXp = profile.TotalXp;
            _cachedSpentPoints = spent;
            _cachedLevel = profile.Level;

            if (profile.Level >= MetaSkillTreeRules.MaxLevel)
            {
                _cachedLevelLabel = $"★ MAKSİMUM SEVİYE ({MetaSkillTreeRules.MaxLevel})";
                _cachedXpLabel = $"TOPLAM {profile.TotalXp:N0} XP  ·  TÜM PUANLAR AÇIK";
                _cachedXpProgress01 = 1f;
            }
            else
            {
                MetaSkillTreeRules.ComputeLevelFromTotalXp(profile.TotalXp, out int xpInto, out int xpNeeded);
                _cachedLevelLabel = $"SEVİYE {profile.Level}  /  {MetaSkillTreeRules.MaxLevel}";
                _cachedXpLabel = $"{xpInto} / {xpNeeded} XP  (Sonraki Seviye)";
                _cachedXpProgress01 = xpNeeded > 0 ? Mathf.Clamp01(xpInto / (float)xpNeeded) : 1f;
            }

            _cachedPointsLabel = $"KULLANILABİLİR PUAN: {profile.AvailableSkillPoints}";
        }

        private static string GetRankString(int rank, int maxRank)
        {
            int row = Mathf.Clamp(maxRank - 1, 0, 2);
            int col = Mathf.Clamp(rank, 0, 3);
            return RankStrings[row, col];
        }

        private static Color GetBranchColor(MetaSkillBranch branch)
        {
            switch (branch)
            {
                case MetaSkillBranch.FlowAndMass:
                    return new Color(0.20f, 0.94f, 0.86f, 1f);
                case MetaSkillBranch.ArcAndResonance:
                    return new Color(1f, 0.64f, 0.24f, 1f);
                default:
                    return new Color(0.36f, 0.78f, 1f, 1f);
            }
        }

        private static string GetBranchTitle(MetaSkillBranch branch)
        {
            switch (branch)
            {
                case MetaSkillBranch.FlowAndMass:
                    return "AKIŞ & KÜTLE";
                case MetaSkillBranch.ArcAndResonance:
                    return "ARK & REZONANS";
                default:
                    return "CAM HAKİMİYETİ";
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _overlineStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _overlineStyle.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _titleStyle.normal.textColor = Color.white;

            _pillLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _pillLabelStyle.normal.textColor = Color.white;

            _xpLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _xpLabelStyle.normal.textColor = Color.white;

            _branchHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _branchHeaderStyle.normal.textColor = Color.white;

            _tierTagStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _tierTagStyle.normal.textColor = Color.white;

            _rankTagStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _rankTagStyle.normal.textColor = Color.white;

            _nodeTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _nodeTitleStyle.normal.textColor = Color.white;

            _nodeEffectStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _nodeEffectStyle.normal.textColor = Color.white;

            _footerDetailStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            _footerDetailStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _buttonStyle.normal.textColor = Color.white;
        }
    }
}
