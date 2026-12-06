using System.Collections.Generic;
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Relics;
using Glassfall.Gameplay.Rewards;
using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Glassfall.Presentation
{
    public readonly struct PauseUpgradeEntry
    {
        public readonly MidRunReward Reward;
        public readonly int StackCount;

        public PauseUpgradeEntry(MidRunReward reward, int stackCount)
        {
            Reward = reward;
            StackCount = Mathf.Max(1, stackCount);
        }
    }

    /// <summary>
    /// Frosted-glass ESC Pause Menu:
    /// - Left-aligned vertical navigation & settings column
    /// - Right-side Glassfall prism showcase presenting the active Core Resonance
    ///   and all collected Mid-Run Upgrades, plus a subtle diegetic droplet-health legend.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuOverlay : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsPaused = false;
        }

        [SerializeField] private MicroBuildChoiceController buildController;
        [SerializeField] private MidRunRewardController rewardController;
        [SerializeField] private MicroRunController runController;

        private bool _isPaused;
        private bool _showSettings;
        private float _savedTimeScale = 1f;
        private bool _savedBuildInputBlocked;
        private float _fade;
        private Vector2 _upgradesScrollPos;

        private static Texture2D _panelTex;
        private static Texture2D _pillTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _dropDotTex;

        private GUIStyle _overlineStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _sliderLabelStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardEffectStyle;
        private GUIStyle _cardDescStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _emptyStyle;
        private GUIStyle _legendStyle;

        public static PauseMenuOverlay EnsureInstalled(MicroBuildChoiceController ownerBuildController)
        {
            PauseMenuOverlay existing = FindAnyObjectByType<PauseMenuOverlay>();
            if (existing != null)
            {
                if (existing.buildController == null)
                    existing.buildController = ownerBuildController;
                return existing;
            }

            GameObject host = ownerBuildController != null
                ? ownerBuildController.gameObject
                : new GameObject("GlassfallPauseMenu");
            PauseMenuOverlay menu = host.AddComponent<PauseMenuOverlay>();
            menu.buildController = ownerBuildController;
            return menu;
        }

        public static PauseUpgradeEntry[] GroupCollectedUpgrades(MidRunReward[] collected)
        {
            if (collected == null || collected.Length == 0)
                return System.Array.Empty<PauseUpgradeEntry>();

            List<MidRunReward> order = new List<MidRunReward>(collected.Length);
            Dictionary<MidRunReward, int> counts = new Dictionary<MidRunReward, int>(collected.Length);

            for (int i = 0; i < collected.Length; i++)
            {
                MidRunReward r = collected[i];
                if (r == MidRunReward.None)
                    continue;
                if (counts.TryGetValue(r, out int c))
                {
                    counts[r] = c + 1;
                }
                else
                {
                    counts[r] = 1;
                    order.Add(r);
                }
            }

            PauseUpgradeEntry[] entries = new PauseUpgradeEntry[order.Count];
            for (int i = 0; i < order.Count; i++)
                entries[i] = new PauseUpgradeEntry(order[i], counts[order[i]]);
            return entries;
        }

        private void Awake()
        {
            CacheReferences();
            IsPaused = false;
        }

        private void OnDisable()
        {
            if (_isPaused)
                SetPaused(false);
        }

        private void OnDestroy()
        {
            if (_isPaused)
                SetPaused(false);
            IsPaused = false;
        }

        private void Update()
        {
            if (MainMenuCanvasController.IsMenuOpen || MainMenuOverlay.IsMenuOpen || RunSummaryOverlay.IsSummaryOpen)
            {
                if (_isPaused)
                    SetPaused(false);
                return;
            }

            if (MetaSkillTreeOverlay.IsOpen || MetaSkillTreeOverlay.WasClosedThisFrame ||
                LiquidFormOverlay.IsOpen || LiquidFormOverlay.WasClosedThisFrame)
            {
                float dtModal = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
                _fade = Mathf.MoveTowards(_fade, _isPaused ? 1f : 0f, dtModal * 8.5f);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetPaused(!_isPaused);
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _fade = Mathf.MoveTowards(_fade, _isPaused ? 1f : 0f, dt * 8.5f);
        }

        public void SetPaused(bool pause)
        {
            if (_isPaused == pause)
                return;

            CacheReferences();
            _isPaused = pause;
            IsPaused = pause;

            if (pause)
            {
                _showSettings = false;
                _upgradesScrollPos = Vector2.zero;
                TimeScaleArbiter.SetLayer(TimeScaleLayer.Pause, 0f);
                if (buildController != null)
                {
                    _savedBuildInputBlocked = buildController.InputBlocked;
                    buildController.InputBlocked = true;
                }
            }
            else
            {
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.Pause);
                if (buildController != null)
                    buildController.InputBlocked = _savedBuildInputBlocked;
            }
        }

        private void OnGUI()
        {
            if (_fade <= 0.01f || MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen)
                return;

            CacheReferences();
            EnsureStyles();
            EnsureTextures();

            GUI.depth = -200;
            Color prev = GUI.color;

            float sw = Screen.width;
            float sh = Screen.height;
            float ease = _fade * _fade * (3f - 2f * _fade);

            // Full-screen atmospheric frosted midnight veil
            GUI.color = new Color(0.008f, 0.022f, 0.048f, 0.80f * ease);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            // Subtle ambient cyan radial glow behind the split layout
            GUI.color = new Color(0.14f, 0.72f, 0.94f, 0.11f * ease);
            GUI.DrawTexture(new Rect(-sw * 0.08f, sh * 0.06f, sw * 0.45f, sh * 0.88f), _softGlowTex);
            GUI.color = new Color(0.22f, 0.88f, 0.96f, 0.09f * ease);
            GUI.DrawTexture(new Rect(sw * 0.36f, sh * 0.04f, sw * 0.64f, sh * 0.92f), _softGlowTex);

            float marginX = Mathf.Clamp(sw * 0.045f, 28f, 64f);
            float marginY = Mathf.Clamp(sh * 0.075f, 34f, 72f);
            float contentH = Mathf.Max(420f, sh - marginY * 2f);
            float gapX = Mathf.Clamp(sw * 0.028f, 20f, 40f);

            float leftW = Mathf.Clamp(sw * 0.27f, 290f, 355f);
            float rightW = Mathf.Max(340f, sw - marginX * 2f - leftW - gapX);

            float slideLeft = (1f - ease) * -26f;
            float slideRight = (1f - ease) * 26f;

            Rect leftPanel = new Rect(marginX + slideLeft, marginY, leftW, contentH);
            Rect rightPanel = new Rect(marginX + leftW + gapX + slideRight, marginY, rightW, contentH);

            DrawLeftMenuColumn(leftPanel, ease);
            DrawRightUpgradesShowcase(rightPanel, ease);

            GUI.color = prev;
        }

        private void DrawLeftMenuColumn(Rect panel, float alpha)
        {
            // Left frosted glass shell
            GUI.color = new Color(1f, 1f, 1f, 0.94f * alpha);
            GlassUiTheme.DrawGlassPanel(panel, new Color(0.28f, 0.90f, 1f, 0.85f), topAccent: true);

            float pad = 26f;
            float innerX = panel.x + pad;
            float innerW = panel.width - pad * 2f;
            float y = panel.y + 26f;

            // Overline + Left-aligned title
            GUI.color = new Color(0.34f, 0.92f, 1f, 0.88f * alpha);
            GUI.Label(new Rect(innerX, y, innerW, 18f), "GLASSFALL", _overlineStyle);
            y += 18f;

            GUI.color = new Color(0.95f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(innerX, y, innerW, 38f), _showSettings ? "AYARLAR" : "DURAKLATILDI", _titleStyle);
            y += 38f;

            // Subtle run progress pill inside pause menu (moved out of gameplay HUD)
            if (runController != null)
            {
                string worldName = runController.CurrentWorldSegmentIndex == 0
                    ? "DÜNYA 1 · BUĞULU CAM"
                    : runController.CurrentWorldSegmentIndex == 1
                        ? "DÜNYA 2 · NEON CAM"
                        : "DÜNYA 3 · FIRTINA CAMI";
                int enc = Mathf.Clamp(runController.CurrentEncounter, 1, Mathf.Max(1, runController.EncounterCount));
                int sec = Mathf.Max(0, Mathf.FloorToInt(runController.ElapsedSeconds));
                string runLine = $"{worldName}  ·  {enc}/{runController.EncounterCount}  ·  {sec / 60:00}:{sec % 60:00}";
                GUI.color = new Color(0.68f, 0.88f, 0.98f, 0.86f * alpha);
                GUI.Label(new Rect(innerX, y, innerW, 20f), runLine, _subtitleStyle);
                y += 26f;
            }
            else
            {
                y += 10f;
            }

            // Crisp glowing cyan hairline divider
            GUI.color = new Color(0.32f, 0.92f, 1f, 0.36f * alpha);
            GUI.DrawTexture(new Rect(innerX, y, innerW, 1.5f), Texture2D.whiteTexture);
            y += 22f;

            const float btnH = 46f;
            const float btnGap = 12f;

            if (_showSettings)
            {
                DrawAudioSlider(innerX, ref y, innerW, "ANA SES", GlassfallAudioDirector.MasterVolume, v => GlassfallAudioDirector.MasterVolume = v, alpha);
                DrawAudioSlider(innerX, ref y, innerW, "MÜZİK", GlassfallAudioDirector.MusicVolume, v => GlassfallAudioDirector.MusicVolume = v, alpha);
                DrawAudioSlider(innerX, ref y, innerW, "YAĞMUR AMBİYANSI", GlassfallAudioDirector.RainVolume, v => GlassfallAudioDirector.RainVolume = v, alpha);
                DrawAudioSlider(innerX, ref y, innerW, "EFEKTLER (SFX)", GlassfallAudioDirector.SfxVolume, v => GlassfallAudioDirector.SfxVolume = v, alpha);

                y += 10f;
                string fsLabel = Screen.fullScreen ? "TAM EKRAN: AÇIK" : "TAM EKRAN: KAPALI";
                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), fsLabel, new Color(0.36f, 0.82f, 1f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.05f);
                    Screen.fullScreen = !Screen.fullScreen;
                }

                if (DrawLeftAlignedMenuButton(new Rect(innerX, panel.yMax - pad - btnH, innerW, btnH), "←  GERİ DÖN", new Color(0.18f, 0.96f, 0.86f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 0.95f);
                    PlayerPrefs.Save();
                    _showSettings = false;
                }
            }
            else
            {
                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "DEVAM ET", new Color(0.18f, 0.96f, 0.86f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.05f);
                    SetPaused(false);
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "YETENEK AĞACI  (GÖRÜNTÜLE)", new Color(1f, 0.84f, 0.30f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    MetaSkillTreeOverlay.Open(readOnly: true, showNextRunNotice: false);
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "AYARLAR  (SES / EKRAN)", new Color(0.45f, 0.86f, 1f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                    _showSettings = true;
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "YENİDEN BAŞLA", new Color(0.36f, 0.78f, 1f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    MainMenuCanvasController.SkipMenuOnNextLoad = true;
                    ReloadCurrentScene();
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "ANA MENÜ", new Color(0.62f, 0.86f, 0.98f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 0.95f);
                    MainMenuCanvasController.SkipMenuOnNextLoad = false;
                    ReloadCurrentScene();
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "ÇIKIŞ", new Color(1f, 0.44f, 0.36f, 1f), alpha))
                {
                    QuitApplication();
                }

                // Bottom hint inside left sidebar
                GUI.color = new Color(0.62f, 0.82f, 0.94f, 0.65f * alpha);
                GUI.Label(new Rect(innerX, panel.yMax - 38f, innerW, 20f), "Devam etmek için ESC'ye bas", _subtitleStyle);
            }
        }

        private void DrawRightUpgradesShowcase(Rect panel, float alpha)
        {
            MicroBuildChoice selectedBuild = buildController != null
                ? buildController.SelectedBuild
                : MicroBuildChoice.None;
            Color panelAccent = GetBuildAccent(selectedBuild);

            GUI.color = new Color(1f, 1f, 1f, 0.95f * alpha);
            GlassUiTheme.DrawGlassPanel(panel, panelAccent, topAccent: true);

            float pad = 28f;
            float innerX = panel.x + pad;
            float innerW = panel.width - pad * 2f;
            float y = panel.y + 24f;

            // Right Panel Header
            GUI.color = new Color(panelAccent.r, panelAccent.g, panelAccent.b, 0.92f * alpha);
            GUI.Label(new Rect(innerX, y, innerW, 18f), "AKTİF YAPI & PRİZMA YÜKSELTMELERİ", _overlineStyle);
            y += 20f;

            // --- SECTION 1: CORE RESONANCE BUILD ---
            DrawCoreBuildCard(new Rect(innerX, y, innerW, 92f), selectedBuild, alpha);
            y += 104f;

            // --- SECTION 1B: EQUIPPED ACTIVE RELICS ([Q] / [E]) ---
            ActiveRelicController relics = runController != null ? runController.RelicController : null;
            if (relics != null && relics.HasAnyRelic)
            {
                DrawEquippedRelicsRow(new Rect(innerX, y, innerW, 60f), relics, alpha);
                y += 72f;
            }

            // --- SECTION 2: COLLECTED UPGRADES ---
            MidRunReward[] rawCollected = rewardController != null
                ? rewardController.CopyCollectedRewards()
                : System.Array.Empty<MidRunReward>();
            PauseUpgradeEntry[] upgrades = GroupCollectedUpgrades(rawCollected);

            string upgradeHeader = upgrades.Length > 0
                ? $"ALINAN GÜÇLENDİRMELER  ({rawCollected.Length})"
                : "ALINAN GÜÇLENDİRMELER";
            GUI.color = new Color(0.86f, 0.95f, 1f, 0.94f * alpha);
            GUI.Label(new Rect(innerX, y, innerW, 22f), upgradeHeader, _sectionHeaderStyle);
            y += 26f;

            GUI.color = new Color(0.38f, 0.88f, 1f, 0.28f * alpha);
            GUI.DrawTexture(new Rect(innerX, y, innerW, 1.5f), Texture2D.whiteTexture);
            y += 14f;

            const float legendHeight = 52f;
            float listHeight = Mathf.Max(100f, panel.yMax - pad - legendHeight - y - 10f);
            Rect listArea = new Rect(innerX, y, innerW, listHeight);

            if (upgrades.Length == 0)
            {
                Rect emptyCard = new Rect(listArea.x, listArea.y, listArea.width, Mathf.Min(116f, listArea.height));
                GUI.color = new Color(1f, 1f, 1f, 0.72f * alpha);
                GlassUiTheme.DrawGlassPanel(emptyCard, new Color(0.32f, 0.76f, 0.92f, 0.40f), topAccent: false);

                GUI.color = new Color(0.74f, 0.88f, 0.96f, 0.86f * alpha);
                GUI.Label(
                    new Rect(emptyCard.x + 24f, emptyCard.y + 18f, emptyCard.width - 48f, emptyCard.height - 36f),
                    "Henüz ek güçlendirme alınmadı.\nKarşılaşmaları temizledikçe seçtiğin prizma güçlendirmeleri burada görünecek.",
                    _emptyStyle);
            }
            else
            {
                int cols = innerW >= 540f ? 2 : 1;
                const float cardGap = 12f;
                const float cardH = 88f;
                float cardW = (innerW - (cols - 1) * cardGap - 14f) / cols;
                int rows = Mathf.CeilToInt(upgrades.Length / (float)cols);
                float totalContentH = rows * cardH + Mathf.Max(0, rows - 1) * cardGap;

                Rect viewRect = new Rect(0f, 0f, innerW - 14f, Mathf.Max(listHeight, totalContentH));
                _upgradesScrollPos = GUI.BeginScrollView(listArea, _upgradesScrollPos, viewRect);

                for (int i = 0; i < upgrades.Length; i++)
                {
                    int row = i / cols;
                    int col = i % cols;
                    Rect cardRect = new Rect(
                        col * (cardW + cardGap),
                        row * (cardH + cardGap),
                        cardW,
                        cardH);
                    DrawCollectedUpgradeCard(cardRect, upgrades[i], selectedBuild, alpha);
                }

                GUI.EndScrollView();
            }

            // --- SECTION 3: DIEGETIC DROPLET HEALTH LEGEND ---
            Rect legendRect = new Rect(innerX, panel.yMax - pad - legendHeight, innerW, legendHeight);
            DrawDiegeticHealthLegend(legendRect, alpha);
        }

        private void DrawEquippedRelicsRow(Rect rect, ActiveRelicController relics, float alpha)
        {
            const float gap = 12f;
            float slotW = (rect.width - gap) * 0.5f;

            for (int i = 0; i < RelicRules.SlotCount; i++)
            {
                Rect slotRect = new Rect(rect.x + i * (slotW + gap), rect.y, slotW, rect.height);
                RelicId id = relics.GetSlotRelic(i);
                string keyTag = i == 0 ? "[Q]" : "[E]";

                if (id == RelicId.None)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.58f * alpha);
                    GlassUiTheme.DrawGlassPanel(slotRect, new Color(0.36f, 0.54f, 0.68f, 0.45f), topAccent: false);
                    GUI.color = new Color(0.68f, 0.82f, 0.92f, 0.65f * alpha);
                    GUI.Label(new Rect(slotRect.x + 14f, slotRect.y + 18f, slotRect.width - 28f, 22f), $"{keyTag} BOŞ YADİGÂR YUVASI", _cardDescStyle);
                    continue;
                }

                RelicSpec spec = RelicRules.GetSpec(id);
                Color accent = spec.IsBossCore ? new Color(1f, 0.84f, 0.28f, 1f) : spec.AccentColor;
                GUI.color = new Color(1f, 1f, 1f, 0.94f * alpha);
                GlassUiTheme.DrawGlassPanel(slotRect, accent, topAccent: spec.IsBossCore);

                Texture2D icon = ActiveRelicHudOverlay.GetRelicIcon(id);
                if (icon != null)
                {
                    GUI.color = new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, 0.98f * alpha);
                    GUI.DrawTexture(new Rect(slotRect.x + 10f, slotRect.y + 10f, 40f, 40f), icon, ScaleMode.ScaleToFit, true);
                }

                float tx = slotRect.x + 58f;
                float tw = slotRect.width - 68f;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(tx, slotRect.y + 8f, tw, 20f), $"{keyTag} {spec.DisplayNameTr}", _cardEffectStyle);

                GUI.color = new Color(0.80f, 0.92f, 0.98f, 0.88f * alpha);
                GUI.Label(new Rect(tx, slotRect.y + 28f, tw, 26f), spec.DescriptionTr, _cardDescStyle);
            }
        }

        private void DrawCoreBuildCard(Rect rect, MicroBuildChoice build, float alpha)
        {
            Color accent = GetBuildAccent(build);
            GUI.color = new Color(1f, 1f, 1f, 0.96f * alpha);
            GlassUiTheme.DrawGlassPanel(rect, accent, topAccent: true);

            // Soft left-side accent wash
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.14f * alpha);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, 88f, rect.height - 4f), _softGlowTex);

            // Prism medallion icon
            Texture2D icon = GlassCardRenderer.GetOrCreateIcon(GetBuildIcon(build));
            if (icon != null)
            {
                Rect iconRect = new Rect(rect.x + 16f, rect.y + (rect.height - 58f) * 0.5f, 58f, 58f);
                GUI.color = new Color(accent.r, accent.g, accent.b, 0.98f * alpha);
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
            }

            float textX = rect.x + 88f;
            float textW = rect.width - 104f;

            // Badge
            Rect badgeRect = new Rect(textX, rect.y + 12f, 128f, 19f);
            GlassUiTheme.DrawGlassPill(badgeRect, accent, alpha, 0.24f);
            GUI.color = new Color(1f, 0.98f, 0.95f, alpha);
            GUI.Label(badgeRect, "ANA REZONANS", _badgeStyle);

            // Title
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(textX, rect.y + 34f, textW, 24f), GetBuildTurkishTitle(build), _cardTitleStyle);

            // Description
            GUI.color = new Color(0.80f, 0.92f, 0.98f, 0.92f * alpha);
            GUI.Label(new Rect(textX, rect.y + 58f, textW, 24f), GetBuildTurkishDesc(build), _cardDescStyle);
        }

        private void DrawCollectedUpgradeCard(
            Rect rect,
            PauseUpgradeEntry entry,
            MicroBuildChoice activeBuild,
            float alpha)
        {
            Color accent = GetRewardAccent(entry.Reward);
            bool synergy = IsSynergyWithBuild(entry.Reward, activeBuild);

            GUI.color = new Color(1f, 1f, 1f, 0.94f * alpha);
            GlassUiTheme.DrawGlassPanel(rect, accent, topAccent: false);

            // Crisp glowing vertical left bar
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.85f * alpha);
            GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 10f, 3f, rect.height - 20f), Texture2D.whiteTexture);

            // Prism icon
            Texture2D icon = GlassCardRenderer.GetOrCreateIcon(GetRewardIcon(entry.Reward));
            if (icon != null)
            {
                Rect iconRect = new Rect(rect.x + 14f, rect.y + (rect.height - 46f) * 0.5f, 46f, 46f);
                GUI.color = new Color(accent.r, accent.g, accent.b, 0.96f * alpha);
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
            }

            float textX = rect.x + 70f;
            float textW = rect.width - 82f;

            // Title
            string title = GetRewardTurkishTitle(entry.Reward);
            GUI.color = new Color(0.96f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(textX, rect.y + 11f, textW - 64f, 22f), title, _cardTitleStyle);

            // Optional stack or synergy pill on top-right
            if (entry.StackCount > 1)
            {
                Rect stackPill = new Rect(rect.xMax - 46f, rect.y + 10f, 36f, 20f);
                GlassUiTheme.DrawGlassPill(stackPill, accent, alpha, 0.34f);
                GUI.color = Color.white;
                GUI.Label(stackPill, $"x{entry.StackCount}", _badgeStyle);
            }
            else if (synergy)
            {
                Rect synPill = new Rect(rect.xMax - 82f, rect.y + 10f, 72f, 19f);
                GlassUiTheme.DrawGlassPill(synPill, new Color(1f, 0.84f, 0.28f, 1f), alpha, 0.28f);
                GUI.color = new Color(1f, 0.96f, 0.78f, alpha);
                GUI.Label(synPill, "★ SİNERJİ", _badgeStyle);
            }

            // Concise effect highlight
            GUI.color = new Color(
                Mathf.Lerp(accent.r, 1f, 0.45f),
                Mathf.Lerp(accent.g, 1f, 0.45f),
                Mathf.Lerp(accent.b, 1f, 0.45f),
                0.96f * alpha);
            GUI.Label(new Rect(textX, rect.y + 34f, textW, 20f), GetRewardTurkishEffect(entry.Reward), _cardEffectStyle);

            // Brief tactical note
            GUI.color = new Color(0.74f, 0.86f, 0.95f, 0.84f * alpha);
            GUI.Label(new Rect(textX, rect.y + 54f, textW, 26f), GetRewardTurkishNote(entry.Reward), _cardDescStyle);
        }

        private void DrawDiegeticHealthLegend(Rect rect, float alpha)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.80f * alpha);
            GlassUiTheme.DrawGlassPanel(rect, new Color(0.30f, 0.82f, 0.96f, 0.42f), topAccent: false);

            GUI.color = new Color(0.74f, 0.88f, 0.96f, 0.88f * alpha);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 6f, rect.width - 32f, 16f), "DAMLA SAFLIK DURUMU  (SAĞLIK GÖSTERGESİ)", _overlineStyle);

            (string label, Color col)[] states =
            {
                ("Saf", new Color(0.32f, 0.94f, 1f, 1f)),
                ("Bulanık", new Color(1f, 0.74f, 0.22f, 1f)),
                ("Kirli", new Color(1f, 0.42f, 0.14f, 1f)),
                ("Kritik", new Color(1f, 0.16f, 0.18f, 1f))
            };

            float colW = (rect.width - 32f) / states.Length;
            float rowY = rect.y + 25f;
            for (int i = 0; i < states.Length; i++)
            {
                float x = rect.x + 16f + i * colW;
                GUI.color = new Color(states[i].col.r, states[i].col.g, states[i].col.b, alpha);
                GUI.DrawTexture(new Rect(x, rowY + 3f, 14f, 14f), _dropDotTex, ScaleMode.ScaleToFit, true);
                GUI.color = new Color(0.88f, 0.94f, 0.98f, 0.92f * alpha);
                GUI.Label(new Rect(x + 20f, rowY, colW - 22f, 20f), states[i].label, _legendStyle);
            }
        }

        private void DrawAudioSlider(float x, ref float y, float width, string label, float current, System.Action<float> onChanged, float alpha)
        {
            GUI.color = new Color(0.84f, 0.94f, 1f, alpha);
            GUI.Label(new Rect(x, y, width, 20f), $"{label}  ·  {Mathf.RoundToInt(current * 100f)}%", _sliderLabelStyle);
            y += 22f;
            GUI.color = new Color(0.36f, 0.90f, 1f, alpha);
            float next = GUI.HorizontalSlider(new Rect(x, y, width, 20f), current, 0f, 1f);
            if (!Mathf.Approximately(next, current))
                onChanged?.Invoke(next);
            y += 26f;
        }

        private bool DrawLeftAlignedMenuButton(Rect rect, string label, Color accent, float alpha)
        {
            bool hovered = _isPaused &&
                rect.Contains(Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity);

            GUI.color = new Color(accent.r, accent.g, accent.b, (hovered ? 0.30f : 0.12f) * alpha);
            GUI.DrawTexture(rect, _pillTex);

            // Crisp left accent indicator bar (brightens on hover)
            GUI.color = new Color(accent.r, accent.g, accent.b, (hovered ? 0.98f : 0.45f) * alpha);
            GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 9f, hovered ? 4f : 2.5f, rect.height - 18f), Texture2D.whiteTexture);

            Rect labelRect = new Rect(rect.x + 20f, rect.y, rect.width - 28f, rect.height);
            GUI.color = new Color(
                Mathf.Lerp(0.86f, 1f, hovered ? 1f : 0f),
                Mathf.Lerp(0.94f, 1f, hovered ? 1f : 0f),
                1f,
                alpha);

            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.Label(labelRect, label, _buttonStyle);
            return clicked;
        }

        private void CacheReferences()
        {
            if (buildController == null)
                buildController = GetComponent<MicroBuildChoiceController>() ?? FindAnyObjectByType<MicroBuildChoiceController>();
            if (rewardController == null)
                rewardController = GetComponent<MidRunRewardController>() ?? FindAnyObjectByType<MidRunRewardController>();
            if (runController == null)
                runController = GetComponent<MicroRunController>() ?? FindAnyObjectByType<MicroRunController>();
        }

        private void ReloadCurrentScene()
        {
            _isPaused = false;
            IsPaused = false;
            Time.timeScale = 1f;
            if (buildController != null)
                buildController.InputBlocked = false;

            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        private static void QuitApplication()
        {
            Time.timeScale = 1f;
            IsPaused = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static Color GetBuildAccent(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus:
                    return new Color(0.18f, 1f, 0.86f, 1f);
                case MicroBuildChoice.BroadArc:
                    return new Color(0.35f, 0.78f, 1f, 1f);
                case MicroBuildChoice.Capacitor:
                    return new Color(1f, 0.82f, 0.28f, 1f);
                default:
                    return new Color(0.36f, 0.88f, 1f, 1f);
            }
        }

        private static GlassCardIconKind GetBuildIcon(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus: return GlassCardIconKind.ConductiveArc;
                case MicroBuildChoice.BroadArc: return GlassCardIconKind.BroadBeam;
                case MicroBuildChoice.Capacitor: return GlassCardIconKind.CapacitorCore;
                default: return GlassCardIconKind.DropVortex;
            }
        }

        private static string GetBuildTurkishTitle(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus: return "İLETKEN ODAK  (Conductive Focus)";
                case MicroBuildChoice.BroadArc: return "GENİŞ ARK  (Broad Arc)";
                case MicroBuildChoice.Capacitor: return "KAPASİTÖR  (Capacitor)";
                default: return "HENÜZ SEÇİLMEDİ";
            }
        }

        private static string GetBuildTurkishDesc(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus: return "Islak hatlarda 2.4x bağ gücü ve daha erken iletkenlik tetiklemesi.";
                case MicroBuildChoice.BroadArc: return "Genişletilmiş kesme kuşağıyla kalabalık düşman kontrolü.";
                case MicroBuildChoice.Capacitor: return "Bölünmüş kalırken 1.6x DPS'e kadar şarj olan altın lazer bağı.";
                default: return "Koşunun başında seçilen ana rezonans burada görünür.";
            }
        }

        private static bool IsSynergyWithBuild(MidRunReward reward, MicroBuildChoice build)
        {
            switch (build)
            {
                case MicroBuildChoice.ConductiveFocus:
                    return reward == MidRunReward.ArcSpill ||
                           reward == MidRunReward.ConductiveResidue ||
                           reward == MidRunReward.SlowEvaporation;
                case MicroBuildChoice.BroadArc:
                    return reward == MidRunReward.StableLink ||
                           reward == MidRunReward.ElasticMembrane ||
                           reward == MidRunReward.TidalRecoil;
                case MicroBuildChoice.Capacitor:
                    return reward == MidRunReward.EfficientDivision ||
                           reward == MidRunReward.ElasticMembrane ||
                           reward == MidRunReward.HydroSnap;
                default:
                    return false;
            }
        }

        private static GlassCardIconKind GetRewardIcon(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.ArcSpill:
                case MidRunReward.ConductiveResidue:
                    return GlassCardIconKind.ConductiveArc;
                case MidRunReward.StableLink:
                case MidRunReward.ElasticMembrane:
                    return GlassCardIconKind.BroadBeam;
                case MidRunReward.EfficientDivision:
                    return GlassCardIconKind.CapacitorCore;
                case MidRunReward.HydroSnap:
                case MidRunReward.TidalRecoil:
                case MidRunReward.DenseCore:
                    return GlassCardIconKind.HydroShock;
                default:
                    return GlassCardIconKind.DropVortex;
            }
        }

        private static Color GetRewardAccent(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision: return new Color(0.72f, 0.92f, 1f, 1f);
                case MidRunReward.AbsorbentCore: return new Color(0.35f, 1f, 0.68f, 1f);
                case MidRunReward.StableLink: return new Color(0.42f, 0.78f, 1f, 1f);
                case MidRunReward.ConductiveResidue: return new Color(0.20f, 1f, 0.90f, 1f);
                case MidRunReward.GravitationalDrop: return new Color(0.42f, 0.96f, 0.72f, 1f);
                case MidRunReward.DenseCore: return new Color(1f, 0.72f, 0.34f, 1f);
                case MidRunReward.HighCohesion: return new Color(0.96f, 0.58f, 0.78f, 1f);
                case MidRunReward.ElasticMembrane: return new Color(0.54f, 0.78f, 1f, 1f);
                case MidRunReward.SlowEvaporation: return new Color(0.30f, 0.90f, 1f, 1f);
                case MidRunReward.PurifyingResonance: return new Color(0.78f, 0.90f, 1f, 1f);
                case MidRunReward.HydroSnap: return new Color(0.32f, 0.95f, 1f, 1f);
                case MidRunReward.ArcSpill: return new Color(0.28f, 1f, 0.82f, 1f);
                case MidRunReward.TidalRecoil: return new Color(0.62f, 0.78f, 1f, 1f);
                default: return Color.white;
            }
        }

        private static string GetRewardTurkishTitle(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision: return "VERİMLİ BÖLÜNME";
                case MidRunReward.AbsorbentCore: return "EMİCİ ÇEKİRDEK";
                case MidRunReward.StableLink: return "KARARLI BAĞ";
                case MidRunReward.ConductiveResidue: return "İLETKEN KALINTI";
                case MidRunReward.GravitationalDrop: return "ÇEKİM DAMLASI";
                case MidRunReward.DenseCore: return "YOĞUN ÇEKİRDEK";
                case MidRunReward.HighCohesion: return "YÜKSEK KOHEZYON";
                case MidRunReward.ElasticMembrane: return "ELASTİK ZAR";
                case MidRunReward.SlowEvaporation: return "YAVAŞ BUHARLAŞMA";
                case MidRunReward.PurifyingResonance: return "ARINDIRICI REZONANS";
                case MidRunReward.HydroSnap: return "HİDRO-PATLAMA";
                case MidRunReward.ArcSpill: return "ARK SIÇRAMASI";
                case MidRunReward.TidalRecoil: return "GELGİT TEPKİSİ";
                default: return "YÜKSELTME";
            }
        }

        private static string GetRewardTurkishEffect(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision: return "Bölünme maliyeti %10 → %7";
                case MidRunReward.AbsorbentCore: return "Birleşik toplama +%25";
                case MidRunReward.StableLink: return "Daha uzun merkez bağ hasar alanı";
                case MidRunReward.ConductiveResidue: return "Islak iletkenlik daha erken açılır";
                case MidRunReward.GravitationalDrop: return "Birleşik çekim yarıçapı +%35";
                case MidRunReward.DenseCore: return "Birleşik gövde itişi +%25";
                case MidRunReward.HighCohesion: return "Gövde kütle kaybı -%25";
                case MidRunReward.ElasticMembrane: return "Kararlı bağ menzili +%20";
                case MidRunReward.SlowEvaporation: return "Islak iz kalıcılığı +%25";
                case MidRunReward.PurifyingResonance: return "Toparlanma arınması +%15";
                case MidRunReward.HydroSnap: return "Snap-Merge şok dalgası +%45 menzil";
                case MidRunReward.ArcSpill: return "Islak hedeflere %45 zincirleme ark";
                case MidRunReward.TidalRecoil: return "Bölünürken dairesel su itiş dalgası";
                default: return string.Empty;
            }
        }

        private static string GetRewardTurkishNote(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision: return "Bölünürken daha fazla kütle korursun.";
                case MidRunReward.AbsorbentCore: return "Nötr damlaları daha verimli toplarsın.";
                case MidRunReward.StableLink: return "Bağın etkili kesme bölgesi genişler.";
                case MidRunReward.ConductiveResidue: return "Daha az ıslaklıkta tam iletkenlik sağlar.";
                case MidRunReward.GravitationalDrop: return "Yakındaki kütleleri uzaktan çeker.";
                case MidRunReward.DenseCore: return "Düşmanları daha güçlü savurursun.";
                case MidRunReward.HighCohesion: return "Darbelerde daha az kütle kaybedersin.";
                case MidRunReward.ElasticMembrane: return "Uzak mesafede bağ verimini korursun.";
                case MidRunReward.SlowEvaporation: return "Islak yollar camda daha uzun kalır.";
                case MidRunReward.PurifyingResonance: return "Toparlanma anında daha fazla arınır.";
                case MidRunReward.HydroSnap: return "Hızlı birleşmede güçlü şok patlaması.";
                case MidRunReward.ArcSpill: return "Islak düşmanlar arasında hasar sıçrar.";
                case MidRunReward.TidalRecoil: return "Her bölünme çevredeki düşmanları iter.";
                default: return string.Empty;
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _overlineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _overlineStyle.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _titleStyle.normal.textColor = Color.white;

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            _subtitleStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _buttonStyle.normal.textColor = Color.white;

            _sliderLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _sliderLabelStyle.normal.textColor = Color.white;

            _sectionHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _sectionHeaderStyle.normal.textColor = Color.white;

            _cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _cardTitleStyle.normal.textColor = Color.white;

            _cardEffectStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _cardEffectStyle.normal.textColor = Color.white;

            _cardDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
            _cardDescStyle.normal.textColor = Color.white;

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _badgeStyle.normal.textColor = Color.white;

            _emptyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _emptyStyle.normal.textColor = Color.white;

            _legendStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _legendStyle.normal.textColor = Color.white;
        }

        private static void EnsureTextures()
        {
            if (_panelTex != null)
                return;

            _panelTex = CreateRoundedShell(256, 256, 20f);
            _pillTex = CreateRoundedShell(200, 46, 14f);
            _softGlowTex = CreateSoftGlow(128);
            _dropDotTex = CreateCircleDot(32);
        }

        private static Texture2D CreateRoundedShell(int w, int h, float radius)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float pxCoord = x - w * 0.5f + 0.5f;
                    float qx = Mathf.Abs(pxCoord) - (halfW - radius);
                    float qy = Mathf.Abs(py) - (halfH - radius);
                    float sd = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                    float mask = 1f - SmoothStep01(-1.1f, 1.0f, sd);
                    if (mask <= 0.001f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float border = SmoothStep01(-2.2f, -0.7f, sd) * (1f - SmoothStep01(-0.3f, 0.9f, sd));
                    Color body = Color.Lerp(
                        new Color(0.032f, 0.062f, 0.114f, 0.95f),
                        new Color(0.075f, 0.138f, 0.225f, 0.93f),
                        v);
                    px[y * w + x] = new Color(
                        Mathf.Clamp01(body.r + border * 0.42f),
                        Mathf.Clamp01(body.g + border * 0.68f),
                        Mathf.Clamp01(body.b + border * 0.84f),
                        body.a * mask);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateSoftGlow(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Exp(-r2 * 4.2f) * (1f - SmoothStep01(0.75f, 1f, Mathf.Sqrt(r2)));
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateCircleDot(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float mask = 1f - SmoothStep01(0.72f, 0.92f, r);
                    float spec = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.28f, 0.30f)) * 4.2f, 2f));
                    float luma = Mathf.Clamp01(0.78f + spec * 0.55f);
                    px[y * size + x] = new Color(luma, luma, luma, mask);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
