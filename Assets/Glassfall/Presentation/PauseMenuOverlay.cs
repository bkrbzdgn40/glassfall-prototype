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
        [SerializeField] private ContaminationSystem contaminationSystem;

        private bool _isPaused;
        private bool _showSettings;
        private bool _savedBuildInputBlocked;
        private float _fade;
        private Vector2 _upgradesScrollPos;

        private static Texture2D _softGlowTex;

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
            else
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.Pause);
        }

        private void OnDestroy()
        {
            if (_isPaused)
                SetPaused(false);
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.Pause);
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
                LiquidFormOverlay.IsOpen || LiquidFormOverlay.WasClosedThisFrame ||
                LinkMorphChoiceOverlay.IsOpen || LinkMorphChoiceOverlay.WasClosedThisFrame ||
                StormPactOverlay.IsOpen || StormPactOverlay.WasClosedThisFrame ||
                WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame ||
                WorldIntroCinematicDirector.IsIntroActive || WorldIntroCinematicDirector.WasFinishedThisFrame)
            {
                float dtModal = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
                _fade = Mathf.MoveTowards(_fade, _isPaused ? 1f : 0f, dtModal * 8.5f);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_isPaused && _showSettings)
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 0.95f);
                    PlayerPrefs.Save();
                    _showSettings = false;
                }
                else
                {
                    SetPaused(!_isPaused);
                }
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
                if (_showSettings)
                {
                    PlayerPrefs.Save();
                    _showSettings = false;
                }
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.Pause);
                if (buildController != null)
                    buildController.InputBlocked = _savedBuildInputBlocked;
            }
        }

        private void OnGUI()
        {
            if (_fade <= 0.01f || MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen ||
                LinkMorphChoiceOverlay.IsOpen || StormPactOverlay.IsOpen ||
                WorldSelectOverlay.IsOpen || WorldIntroCinematicDirector.IsIntroActive)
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

            float marginX = Mathf.Clamp(sw * 0.042f, 18f, 60f);
            float marginY = Mathf.Clamp(sh * 0.048f, 16f, 52f);
            float contentH = Mathf.Max(280f, sh - marginY * 2f);
            float gapX = Mathf.Clamp(sw * 0.026f, 18f, 38f);

            float leftW = Mathf.Clamp(sw * 0.28f, 290f, 360f);
            float rightW = Mathf.Max(340f, sw - marginX * 2f - leftW - gapX);

            float slideLeft = (1f - ease) * -26f;
            float slideRight = (1f - ease) * 26f;

            Rect leftPanel = new Rect(marginX + slideLeft, marginY, leftW, contentH);
            Rect rightPanel = new Rect(marginX + leftW + gapX + slideRight, marginY, rightW, contentH);

            DrawLeftMenuColumn(leftPanel, ease);
            DrawRightUpgradesShowcase(rightPanel, ease);

            // Render live click water-droplet splashes & ripple rings on top of the menu
            GlassUiTheme.DrawActiveWaterSplashes();

            GUI.color = prev;
        }

        private void DrawLeftMenuColumn(Rect panel, float alpha)
        {
            // Left chamfered Art-Deco obsidian-glass shell
            GUI.color = new Color(1f, 1f, 1f, 0.96f * alpha);
            GlassUiTheme.DrawGlassPanel(panel, GlassUiTheme.ChampagneGold, topAccent: true);

            float pad = 22f;
            float innerX = panel.x + pad;
            float innerW = panel.width - pad * 2f;
            float y = panel.y + 20f;

            // Overline + Centered Champagne-Gold Title
            GUI.color = new Color(GlassUiTheme.ChampagneGold.r, GlassUiTheme.ChampagneGold.g, GlassUiTheme.ChampagneGold.b, 0.92f * alpha);
            GUI.Label(new Rect(innerX, y, innerW, 16f), "GLASSFALL", _overlineStyle);
            y += 17f;

            GUI.color = new Color(0.96f, 0.98f, 1f, alpha);
            GUI.Label(new Rect(innerX, y, innerW, 34f), _showSettings ? "AYARLAR" : "DURAKLATILDI", _titleStyle);
            y += 34f;

            // Subtle run progress line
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
                GUI.color = new Color(0.74f, 0.86f, 0.94f, 0.86f * alpha);
                GUI.Label(new Rect(innerX, y, innerW, 18f), runLine, _subtitleStyle);
                y += 22f;
            }
            else
            {
                y += 6f;
            }

            // Art-Deco champagne-gold filigree divider with center diamond prism
            GlassUiTheme.DrawPrismDivider(new Rect(innerX, y, innerW, 10f), GlassUiTheme.ChampagneGold, 0.78f * alpha);
            y += 16f;

            // Compute responsive button height so all 6 blades ALWAYS fit cleanly above the ESC hint with zero overflow!
            const float footerReserve = 22f;
            float availH = Mathf.Max(210f, (panel.yMax - footerReserve) - y);

            if (_showSettings)
            {
                float backBtnH = Mathf.Clamp(availH * 0.14f, 36f, 44f);
                DrawAudioSlider(innerX, ref y, innerW, "ANA SES", GlassfallAudioDirector.MasterVolume, v => GlassfallAudioDirector.MasterVolume = v, alpha);
                DrawAudioSlider(innerX, ref y, innerW, "MÜZİK", GlassfallAudioDirector.MusicVolume, v => GlassfallAudioDirector.MusicVolume = v, alpha);
                DrawAudioSlider(innerX, ref y, innerW, "YAĞMUR AMBİYANSI", GlassfallAudioDirector.RainVolume, v => GlassfallAudioDirector.RainVolume = v, alpha);
                DrawAudioSlider(innerX, ref y, innerW, "EFEKTLER (SFX)", GlassfallAudioDirector.SfxVolume, v => GlassfallAudioDirector.SfxVolume = v, alpha);

                y += 6f;
                string fsLabel = Screen.fullScreen ? "TAM EKRAN: AÇIK" : "TAM EKRAN: KAPALI";
                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, backBtnH), fsLabel, GlassUiTheme.RefractiveAqua, alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.05f);
                    Screen.fullScreen = !Screen.fullScreen;
                }

                if (DrawLeftAlignedMenuButton(new Rect(innerX, panel.yMax - pad - backBtnH, innerW, backBtnH), "←  GERİ DÖN", GlassUiTheme.ChampagneGold, alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 0.95f);
                    PlayerPrefs.Save();
                    _showSettings = false;
                }
            }
            else
            {
                const int buttonCount = 6;
                float btnGap = Mathf.Clamp(availH * 0.028f, 6f, 12f);
                float btnH = Mathf.Clamp((availH - btnGap * (buttonCount - 1)) / buttonCount, 30f, 46f);
                float totalBtnBlock = btnH * buttonCount + btnGap * (buttonCount - 1);
                y += Mathf.Max(0f, (availH - totalBtnBlock) * 0.35f);

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "DEVAM ET", GlassUiTheme.RefractiveAqua, alpha, highlighted: false))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.05f);
                    SetPaused(false);
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "YETENEK AĞACI", GlassUiTheme.ChampagneGold, alpha))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    MetaSkillTreeOverlay.Open(readOnly: true, showNextRunNotice: false);
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "AYARLAR", new Color(0.42f, 0.86f, 0.98f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 1.0f);
                    _showSettings = true;
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "YENİDEN BAŞLA", new Color(0.36f, 0.80f, 0.98f, 1f), alpha))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    MainMenuCanvasController.SkipMenuOnNextLoad = true;
                    ReloadCurrentScene();
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "ANA MENÜ", GlassUiTheme.PaleSilver, alpha))
                {
                    GlassfallAudioDirector.PlayDropletPop(0.75f, 0.95f);
                    MainMenuCanvasController.SkipMenuOnNextLoad = false;
                    ReloadCurrentScene();
                }
                y += btnH + btnGap;

                if (DrawLeftAlignedMenuButton(new Rect(innerX, y, innerW, btnH), "ÇIKIŞ", new Color(0.95f, 0.42f, 0.36f, 1f), alpha))
                {
                    QuitApplication();
                }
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

            // Right Panel Header (cleanly inset below top chamfer & diamond stud)
            GUI.color = new Color(panelAccent.r, panelAccent.g, panelAccent.b, 0.92f * alpha);
            GUI.Label(new Rect(innerX + 4f, y, innerW - 8f, 18f), "AKTİF YAPI & PRİZMA YÜKSELTMELERİ", _overlineStyle);
            y += 22f;

            // --- SECTION 1: CORE RESONANCE BUILD ---
            DrawCoreBuildCard(new Rect(innerX, y, innerW, 92f), selectedBuild, alpha);
            y += 100f;

            // --- SECTION 1B: EQUIPPED ACTIVE RELICS ([Q] / [E]) ---
            ActiveRelicController relics = runController != null ? runController.RelicController : null;
            if (relics != null && relics.HasAnyRelic)
            {
                DrawEquippedRelicsRow(new Rect(innerX, y, innerW, 78f), relics, alpha);
                y += 86f;
            }

            // --- SECTION 2: COLLECTED UPGRADES ---
            MidRunReward[] rawCollected = rewardController != null
                ? rewardController.CopyCollectedRewards()
                : System.Array.Empty<MidRunReward>();
            PauseUpgradeEntry[] upgrades = GroupCollectedUpgrades(rawCollected);

            string upgradeHeader = upgrades.Length > 0
                ? $"ALINAN GÜÇLENDİRMELER  ({rawCollected.Length})"
                : "ALINAN GÜÇLENDİRMELER";
            GUI.color = new Color(GlassUiTheme.ChampagneGold.r, GlassUiTheme.ChampagneGold.g, GlassUiTheme.ChampagneGold.b, 0.95f * alpha);
            GUI.Label(new Rect(innerX + 4f, y, innerW - 8f, 20f), upgradeHeader, _sectionHeaderStyle);
            y += 22f;

            GlassUiTheme.DrawPrismDivider(new Rect(innerX, y, innerW, 9f), GlassUiTheme.ChampagneGold, 0.65f * alpha);
            y += 12f;

            const float legendHeight = 68f;
            float listHeight = Mathf.Max(48f, panel.yMax - pad - legendHeight - y - 10f);
            Rect listArea = new Rect(innerX, y, innerW, listHeight);

            if (upgrades.Length == 0)
            {
                Rect emptyCard = new Rect(listArea.x, listArea.y, listArea.width, Mathf.Min(116f, listArea.height));
                GUI.color = new Color(1f, 1f, 1f, 0.72f * alpha);
                GlassUiTheme.DrawGlassPanel(emptyCard, new Color(0.32f, 0.76f, 0.92f, 0.40f), topAccent: false);

                GUI.color = new Color(0.74f, 0.88f, 0.96f, 0.86f * alpha);
                GUI.Label(
                    new Rect(emptyCard.x + 24f, emptyCard.y + 18f, emptyCard.width - 48f, emptyCard.height - 36f),
                    "Aktif güçlendirme yok",
                    _emptyStyle);
            }
            else
            {
                int cols = innerW >= 540f ? 2 : 1;
                const float cardGap = 12f;
                const float cardH = 96f;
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
                Color accent = spec.IsBossCore ? GlassUiTheme.ChampagneGold : spec.AccentColor;
                GUI.color = new Color(1f, 1f, 1f, 0.95f * alpha);
                GlassUiTheme.DrawGlassPanel(slotRect, accent, topAccent: spec.IsBossCore);

                Rect socketRect = new Rect(slotRect.x + 12f, slotRect.y + (slotRect.height - 48f) * 0.5f, 48f, 48f);
                GlassUiTheme.DrawDiamondSocket(socketRect, spec.AccentColor, alpha, 0.22f);

                Texture2D icon = ActiveRelicHudOverlay.GetRelicIcon(id);
                if (icon != null)
                {
                    GUI.color = new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, 0.98f * alpha);
                    GUI.DrawTexture(new Rect(socketRect.x + 9f, socketRect.y + 9f, 30f, 30f), icon, ScaleMode.ScaleToFit, true);
                }

                float tx = slotRect.x + 68f;
                float tw = slotRect.width - 78f;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(tx, slotRect.y + 9f, tw, 20f), $"{keyTag} {spec.DisplayNameTr}", _cardEffectStyle);

                GUI.color = new Color(0.80f, 0.90f, 0.96f, 0.90f * alpha);
                GUI.Label(new Rect(tx, slotRect.y + 29f, tw, slotRect.height - 35f), spec.DescriptionTr, _cardDescStyle);
            }
        }

        private void DrawCoreBuildCard(Rect rect, MicroBuildChoice build, float alpha)
        {
            Color accent = GetBuildAccent(build);
            GUI.color = new Color(1f, 1f, 1f, 0.96f * alpha);
            GlassUiTheme.DrawGlassPanel(rect, accent, topAccent: true);

            // Faceted diamond socket around Core Resonance emblem
            Rect socketRect = new Rect(rect.x + 14f, rect.y + (rect.height - 62f) * 0.5f, 62f, 62f);
            GlassUiTheme.DrawDiamondSocket(socketRect, accent, alpha, 0.28f);

            Texture2D icon = GlassCardRenderer.GetOrCreateIcon(GetBuildIcon(build));
            if (icon != null)
            {
                Rect iconRect = new Rect(socketRect.x + 11f, socketRect.y + 11f, 40f, 40f);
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

            // Faceted diamond socket around Upgrade emblem
            Rect socketRect = new Rect(rect.x + 12f, rect.y + (rect.height - 48f) * 0.5f, 48f, 48f);
            GlassUiTheme.DrawDiamondSocket(socketRect, accent, alpha, 0.18f);

            Texture2D icon = GlassCardRenderer.GetOrCreateIcon(GetRewardIcon(entry.Reward));
            if (icon != null)
            {
                Rect iconRect = new Rect(socketRect.x + 9f, socketRect.y + 9f, 30f, 30f);
                GUI.color = new Color(accent.r, accent.g, accent.b, 0.96f * alpha);
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
            }

            float textX = rect.x + 70f;
            float textW = rect.width - 86f;

            // Title (only reserve right-side pill width if a stack or synergy badge is actually drawn!)
            float badgeReserve = entry.StackCount > 1 ? 48f : (synergy ? 86f : 0f);
            string title = GetRewardTurkishTitle(entry.Reward);
            GUI.color = new Color(0.96f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(textX, rect.y + 13f, Mathf.Max(60f, textW - badgeReserve), 22f), title, _cardTitleStyle);

            // Optional stack or synergy pill on top-right
            if (entry.StackCount > 1)
            {
                Rect stackPill = new Rect(rect.xMax - 52f, rect.y + 12f, 38f, 20f);
                GlassUiTheme.DrawGlassPill(stackPill, accent, alpha, 0.34f);
                GUI.color = Color.white;
                GUI.Label(stackPill, $"x{entry.StackCount}", _badgeStyle);
            }
            else if (synergy)
            {
                Rect synPill = new Rect(rect.xMax - 90f, rect.y + 12f, 76f, 20f);
                GlassUiTheme.DrawGlassPill(synPill, GlassUiTheme.ChampagneGold, alpha, 0.28f);
                GUI.color = new Color(1f, 0.96f, 0.78f, alpha);
                GUI.Label(synPill, "★ SİNERJİ", _badgeStyle);
            }

            // Concise effect highlight
            GUI.color = new Color(
                Mathf.Lerp(accent.r, 1f, 0.45f),
                Mathf.Lerp(accent.g, 1f, 0.45f),
                Mathf.Lerp(accent.b, 1f, 0.45f),
                0.96f * alpha);
            GUI.Label(new Rect(textX, rect.y + 37f, textW, 20f), GetRewardTurkishEffect(entry.Reward), _cardEffectStyle);

            // Brief tactical note (cleanly fits 2 lines inside card without touching bottom border)
            GUI.color = new Color(0.74f, 0.86f, 0.95f, 0.86f * alpha);
            GUI.Label(new Rect(textX, rect.y + 57f, textW, 30f), GetRewardTurkishNote(entry.Reward), _cardDescStyle);
        }

        private void DrawDiegeticHealthLegend(Rect rect, float alpha)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.92f * alpha);
            GlassUiTheme.DrawGlassPanel(rect, GlassUiTheme.ChampagneGold, topAccent: false);

            float contam01 = contaminationSystem != null ? contaminationSystem.Value01 : 0f;
            float purity01 = Mathf.Clamp01(1f - contam01);
            Color purityCol = purity01 >= 0.78f
                ? GlassUiTheme.RefractiveAqua
                : purity01 >= 0.50f
                    ? new Color(1f, 0.76f, 0.26f, 1f)
                    : purity01 >= 0.25f
                        ? new Color(1f, 0.45f, 0.16f, 1f)
                        : new Color(0.95f, 0.20f, 0.24f, 1f);

            GUI.color = new Color(GlassUiTheme.ChampagneGold.r, GlassUiTheme.ChampagneGold.g, GlassUiTheme.ChampagneGold.b, 0.92f * alpha);
            GUI.Label(new Rect(rect.x + 20f, rect.y + 10f, 180f, 18f), $"DAMLA SAFLIĞI  ·  %{Mathf.RoundToInt(purity01 * 100f)}", _overlineStyle);

            // Live undulating liquid purity vial cleanly inset inside the chamfered frame!
            float vialX = rect.x + 206f;
            float vialW = Mathf.Max(80f, rect.width - 228f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GlassUiTheme.DrawGlassBar(new Rect(vialX, rect.y + 12f, vialW, 13f), purity01, purityCol);

            (string label, Color col)[] states =
            {
                ("Saf", GlassUiTheme.RefractiveAqua),
                ("Bulanık", new Color(1f, 0.74f, 0.22f, 1f)),
                ("Kirli", new Color(1f, 0.42f, 0.14f, 1f)),
                ("Kritik", new Color(0.96f, 0.20f, 0.22f, 1f))
            };

            float colW = (rect.width - 40f) / states.Length;
            float rowY = rect.y + 36f;
            for (int i = 0; i < states.Length; i++)
            {
                float x = rect.x + 20f + i * colW;
                GUI.color = new Color(states[i].col.r, states[i].col.g, states[i].col.b, alpha);
                GUI.DrawTexture(new Rect(x, rowY + 3f, 14f, 14f), GlassUiTheme.DropletBeadTexture, ScaleMode.ScaleToFit, true);
                GUI.color = new Color(0.88f, 0.94f, 0.98f, 0.92f * alpha);
                GUI.Label(new Rect(x + 20f, rowY, colW - 22f, 20f), states[i].label, _legendStyle);
            }
        }

        private void DrawAudioSlider(float x, ref float y, float width, string label, float current, System.Action<float> onChanged, float alpha)
        {
            GUI.color = new Color(0.88f, 0.94f, 0.98f, alpha);
            GUI.Label(new Rect(x, y, width, 18f), $"{label}  ·  {Mathf.RoundToInt(current * 100f)}%", _sliderLabelStyle);
            y += 20f;

            // Live liquid vial visual track with invisible interactive slider + clean diamond thumb
            Rect barRect = new Rect(x, y + 3f, width, 12f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GlassUiTheme.DrawGlassBar(barRect, current, GlassUiTheme.RefractiveAqua);

            float next = GUI.HorizontalSlider(new Rect(x, y, width, 18f), current, 0f, 1f, GUIStyle.none, GUIStyle.none);
            float thumbX = x + Mathf.Clamp01(next) * Mathf.Max(1f, width - 12f);
            GlassUiTheme.DrawDiamondSocket(new Rect(thumbX - 2f, y + 1f, 16f, 16f), GlassUiTheme.ChampagneGold, alpha, 0.45f);
            if (!Mathf.Approximately(next, current))
                onChanged?.Invoke(next);
            y += 24f;
        }

        private bool DrawLeftAlignedMenuButton(Rect rect, string label, Color accent, float alpha, bool highlighted = false)
        {
            if (!_isPaused)
                return false;

            return GlassUiTheme.DrawPrismButton(rect, label, accent, _buttonStyle, alpha, highlighted, controlKey: label);
        }

        private void CacheReferences()
        {
            if (buildController == null)
                buildController = GetComponent<MicroBuildChoiceController>() ?? FindAnyObjectByType<MicroBuildChoiceController>();
            if (rewardController == null)
                rewardController = GetComponent<MidRunRewardController>() ?? FindAnyObjectByType<MidRunRewardController>();
            if (runController == null)
                runController = GetComponent<MicroRunController>() ?? FindAnyObjectByType<MicroRunController>();
            if (contaminationSystem == null)
                contaminationSystem = GetComponent<ContaminationSystem>() ?? FindAnyObjectByType<ContaminationSystem>();
        }

        private void ReloadCurrentScene()
        {
            _isPaused = false;
            IsPaused = false;
            TimeScaleArbiter.ResetAll();
            if (buildController != null)
                buildController.InputBlocked = false;

            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        private static void QuitApplication()
        {
            TimeScaleArbiter.ResetAll();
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
                case MicroBuildChoice.ConductiveFocus: return "İLETKEN ODAK";
                case MicroBuildChoice.BroadArc: return "GENİŞ ARK";
                case MicroBuildChoice.Capacitor: return "KAPASİTÖR";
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
                default: return "Henüz seçilmedi.";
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
                case MidRunReward.HydroSnap: return "HİDRO-ÇARPIŞMA";
                case MidRunReward.ArcSpill: return "ARK SIÇRAMASI";
                case MidRunReward.TidalRecoil: return "GELGİT TEPKİMESİ";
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
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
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
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _cardTitleStyle.normal.textColor = Color.white;

            _cardEffectStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip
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
            if (_softGlowTex != null)
                return;

            _softGlowTex = CreateSoftGlow(128);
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
