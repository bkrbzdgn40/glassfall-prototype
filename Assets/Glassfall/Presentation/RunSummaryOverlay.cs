using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Frosted-glass End-of-Run Summary (Victory / Defeat) with live run stats,
    /// persistent PlayerPrefs Best Score, and one-click replay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunSummaryOverlay : MonoBehaviour
    {
        private const string BestScoreKey = "Glassfall_BestScore_V1";

        public static bool IsSummaryOpen { get; private set; }
        public static bool SuppressDiskPersistenceForTests { get; set; }
        public static int PrismsRefracted { get; private set; }
        public static int MaxAvalancheCombo { get; private set; }
        public static int WaveBeadsScooped { get; private set; }
        public static int StormStrikesLanded { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsSummaryOpen = false;
            SuppressDiskPersistenceForTests = false;
            ResetRunStats();
        }

        [SerializeField] private MicroRunController runController;
        [SerializeField] private MicroBuildChoiceController buildController;

        private bool _summaryFinalized;
        private int _finalScore;
        private int _bestScore;
        private bool _isNewRecord;
        private float _fade;

        private static Texture2D _softGlowTex;

        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _statLabelStyle;
        private GUIStyle _statValueStyle;
        private GUIStyle _scoreStyle;
        private GUIStyle _recordBadgeStyle;
        private GUIStyle _buttonStyle;

        public static void ResetRunStats()
        {
            PrismsRefracted = 0;
            MaxAvalancheCombo = 0;
            WaveBeadsScooped = 0;
            StormStrikesLanded = 0;
        }

        public static void RecordPrismRefracted() => PrismsRefracted++;
        public static void RecordAvalancheCombo(int combo)
        {
            if (combo > MaxAvalancheCombo)
                MaxAvalancheCombo = combo;
        }
        public static void RecordWaveBeadScooped() => WaveBeadsScooped++;
        public static void RecordStormStrike(int hits) => StormStrikesLanded += Mathf.Max(0, hits);

        public static RunSummaryOverlay EnsureInstalled(MicroBuildChoiceController build)
        {
            RunSummaryOverlay existing = FindAnyObjectByType<RunSummaryOverlay>();
            if (existing != null)
                return existing;

            GameObject host = build != null ? build.gameObject : new GameObject("GlassfallRunSummary");
            RunSummaryOverlay overlay = host.AddComponent<RunSummaryOverlay>();
            overlay.buildController = build;
            return overlay;
        }

        private void Awake()
        {
            ResetRunStats();
            IsSummaryOpen = false;
            if (runController == null)
                runController = FindAnyObjectByType<MicroRunController>();
            if (buildController == null)
                buildController = FindAnyObjectByType<MicroBuildChoiceController>();
            _bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        }

        private void OnDestroy()
        {
            if (IsSummaryOpen)
            {
                IsSummaryOpen = false;
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary);
            }
        }

        public static void DismissForCheckpointRetry()
        {
            IsSummaryOpen = false;
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary);
        }

        private void Update()
        {
            if (runController == null)
                return;

            bool isEndPhase = runController.Phase == MicroRunPhase.Complete ||
                              runController.Phase == MicroRunPhase.Failed;
            if (!isEndPhase)
            {
                if (IsSummaryOpen)
                {
                    IsSummaryOpen = false;
                    TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary);
                }
                _summaryFinalized = false;
                _fade = 0f;
                return;
            }

            if (!_summaryFinalized)
            {
                bool victory = runController.Phase == MicroRunPhase.Complete;
                FinalizeSummary(victory);
                _summaryFinalized = true;
                IsSummaryOpen = true;
                TimeScaleArbiter.SetLayer(TimeScaleLayer.RunSummary, 0f);

                if (!victory)
                    GlassfallAudioDirector.PlayDefeat();
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _fade = Mathf.MoveTowards(_fade, 1f, dt * 3.5f);
        }

        private int GetClearedEncounterCount(bool victory)
        {
            if (runController == null)
                return 0;

            if (runController.TotalClearedEncountersAcrossLoops > 0)
                return runController.TotalClearedEncountersAcrossLoops;

            return victory
                ? Mathf.Max(0, runController.EncounterCount)
                : Mathf.Max(0, runController.CurrentEncounter - 1);
        }

        private void FinalizeSummary(bool victory)
        {
            int cleared = GetClearedEncounterCount(victory);
            int rawScore = cleared * 250
                + PrismsRefracted * 150
                + MaxAvalancheCombo * 80
                + WaveBeadsScooped * 45
                + StormStrikesLanded * 120
                + (victory ? 1000 : 0);

            int loopIndex = runController != null ? runController.CurrentLoopIndex : 1;
            float loopMult = EndlessLoopRules.GetLoopXpAndScoreMultiplier(loopIndex);
            float pactMult = runController != null ? runController.ActiveStormPactModifiers.ScoreMultiplier : 1f;
            int score = Mathf.RoundToInt(rawScore * loopMult * pactMult);

            _finalScore = score;
            int prevBest = SuppressDiskPersistenceForTests ? 0 : PlayerPrefs.GetInt(BestScoreKey, 0);
            _isNewRecord = score > prevBest && score > 0;
            _bestScore = Mathf.Max(prevBest, score);
            if (_isNewRecord && !SuppressDiskPersistenceForTests)
            {
                PlayerPrefs.SetInt(BestScoreKey, _bestScore);
                PlayerPrefs.Save();
            }
        }

        private void OnGUI()
        {
            if (_fade <= 0.01f || runController == null || PauseMenuOverlay.IsPaused ||
                MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen ||
                StormPactOverlay.IsOpen || LinkMorphChoiceOverlay.IsOpen ||
                WorldSelectOverlay.IsOpen || SymbolicKeyDropDirector.IsCeremonyActive)
                return;

            EnsureStyles();
            EnsureTextures();

            bool victory = runController.Phase == MicroRunPhase.Complete;
            Glassfall.Gameplay.Combat.BossFailureSnapshot bossFail = runController.LastBossFailureSnapshot;
            bool showBossFailBar = !victory && bossFail.WasWorldBossFight;
            bool showBossRetry = !victory && runController.CanRetryBossFromCheckpoint;
            Color accent = victory
                ? new Color(0.20f, 0.96f, 0.86f, 1f)
                : new Color(1f, 0.42f, 0.34f, 1f);

            GUI.depth = -120;
            Color prev = GUI.color;

            float sw = Screen.width;
            float sh = Screen.height;

            GUI.color = new Color(0.01f, 0.025f, 0.05f, 0.78f * _fade);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
            GUI.color = prev;

            float w = Mathf.Min(540f, sw - 28f);
            bool standaloneWorld = runController.IsStandaloneWorldCampaign;
            bool showNewWorldBtn = victory && standaloneWorld &&
                                   runController.LastWorldVictoryUnlockedNewWorld &&
                                   WorldCampaignRules.IsValidWorldIndex(runController.LastWorldVictoryUnlockedWorldIndex);
            float desiredH = (showBossRetry || victory || showBossFailBar) ? 616f : 548f;
            if (showNewWorldBtn)
                desiredH += 48f;
            float h = Mathf.Min(desiredH, sh - 24f);
            bool compact = h < 530f;
            float slide = (1f - _fade) * 24f;
            Rect box = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f + slide, w, h);

            GUI.color = new Color(accent.r, accent.g, accent.b, 0.22f * _fade);
            GUI.DrawTexture(new Rect(box.x - 32f, box.y - 32f, box.width + 64f, box.height + 64f), _softGlowTex);

            GUI.color = new Color(1f, 1f, 1f, 0.98f * _fade);
            GlassUiTheme.DrawGlassPanel(box, victory ? GlassUiTheme.ChampagneGold : accent, topAccent: true);

            float padX = Mathf.Clamp(w * 0.08f, 24f, 44f);
            float innerW = box.width - padX * 2f;

            // Title & Subtitle
            GUI.color = new Color(accent.r, accent.g, accent.b, _fade);
            GUI.Label(
                new Rect(box.x + padX, box.y + (compact ? 14f : 22f), innerW, 34f),
                victory ? "CAM ARINDIRILDI!" : (showBossRetry ? "YENİLDİN" : "DAMLA KİRLENDİ"),
                _titleStyle);

            float cursorY = box.y + (compact ? 48f : 60f);
            if (showBossFailBar)
            {
                // Part 3 Step 7 ("Show how close: 6% LEFT! Then back to the checkpoint, not the start.")
                int pctLeft = Mathf.Clamp(Mathf.CeilToInt(bossFail.RemainingHp01 * 100f), 1, 100);
                Rect barBg = new Rect(box.x + padX, cursorY + 4f, innerW, 14f);
                GlassUiTheme.DrawGlassBar(barBg, bossFail.RemainingHp01, new Color(0.96f, 0.24f, 0.30f, _fade));

                // 50% Checkpoint Notch on the retry bar
                float midX = barBg.x + barBg.width * 0.5f;
                GUI.color = bossFail.Phase2CheckpointReached
                    ? new Color(1f, 0.88f, 0.30f, _fade)
                    : new Color(0.85f, 0.92f, 1f, 0.7f * _fade);
                GUI.DrawTexture(new Rect(midX - 1.5f, barBg.y - 3f, 3f, barBg.height + 6f), Texture2D.whiteTexture);

                GUI.color = new Color(1f, 0.86f, 0.36f, _fade);
                GUI.Label(
                    new Rect(box.x + padX, cursorY + 21f, innerW, 20f),
                    $"{bossFail.BossDisplayName}  ·  %{pctLeft} KALDI" +
                    (bossFail.Phase2CheckpointReached ? "  ·  ⚑ FAZ 2" : string.Empty),
                    _recordBadgeStyle);
                cursorY += compact ? 42f : 48f;
            }

            string buildName = buildController != null && buildController.HasChoice
                ? GetLocalizedBuildName(buildController.SelectedBuild)
                : "STANDART";
            string worldName = MicroRunOverlay.FormatWorldName(runController.CurrentWorldId);
            GUI.color = new Color(0.72f, 0.88f, 0.96f, 0.90f * _fade);
            string loopTag = runController.CurrentLoopIndex > 1 || victory
                ? $"DÖNGÜ {runController.CurrentLoopIndex}"
                : string.Empty;
            string pressureTag = runController.ActiveStormPressure > 0
                ? $"BASINÇ {runController.ActiveStormPressure}"
                : string.Empty;
            string extraTags = !string.IsNullOrEmpty(loopTag) && !string.IsNullOrEmpty(pressureTag)
                ? $"  ·  {loopTag}  ·  {pressureTag}"
                : (!string.IsNullOrEmpty(loopTag) ? $"  ·  {loopTag}" : (!string.IsNullOrEmpty(pressureTag) ? $"  ·  {pressureTag}" : string.Empty));
            GUI.Label(
                new Rect(box.x + padX, cursorY, innerW, 20f),
                $"YAPI: {buildName}  ·  {worldName}{extraTags}",
                _subtitleStyle);
            cursorY += compact ? 22f : 26f;

            // Big Score readout
            GUI.color = new Color(1f, 1f, 1f, _fade);
            GUI.Label(
                new Rect(box.x + padX, cursorY, innerW, compact ? 34f : 42f),
                $"SKOR  {_finalScore:N0}",
                _scoreStyle);
            cursorY += compact ? 34f : 42f;

            if (_isNewRecord)
            {
                Rect badge = new Rect(box.x + (box.width - 168f) * 0.5f, cursorY, 168f, 22f);
                GlassUiTheme.DrawGlassPill(badge, GlassUiTheme.ChampagneGold, _fade, 0.28f);
                GUI.color = new Color(1f, 0.94f, 0.52f, _fade);
                GUI.Label(badge, "★ YENİ REKOR!", _recordBadgeStyle);
            }
            else
            {
                GUI.color = new Color(0.64f, 0.82f, 0.94f, 0.85f * _fade);
                GUI.Label(new Rect(box.x + padX, cursorY, innerW, 20f), $"EN İYİ SKOR: {_bestScore:N0}", _subtitleStyle);
            }
            cursorY += compact ? 24f : 28f;

            GlassUiTheme.DrawPrismDivider(new Rect(box.x + padX, cursorY, innerW, 9f), GlassUiTheme.ChampagneGold, 0.65f * _fade);
            cursorY += compact ? 10f : 14f;

            // Reserve space from the bottom for buttons + XP bar so rows NEVER collide on short screens
            bool showEndlessLoopBtn = victory;
            float btnH = compact ? 34f : 38f;
            float btnGapY = compact ? 7f : 9f;
            int btnRows = (showBossRetry || showEndlessLoopBtn) ? 3 : 2;
            if (showNewWorldBtn)
                btnRows++;
            float buttonsBlockH = btnRows * btnH + (btnRows - 1) * btnGapY + 14f;
            float xpBlockH = compact ? 32f : 38f;
            float statsAvailH = Mathf.Max(90f, (box.yMax - buttonsBlockH - xpBlockH - 8f) - cursorY);
            float rowH = Mathf.Clamp(statsAvailH / 5f, 18f, 28f);

            float rowX = box.x + padX;
            float rowW = innerW;
            float y = cursorY;

            DrawStatRow(
                rowX,
                y,
                rowW,
                rowH,
                "Tamamlanan Karşılaşma",
                runController.CurrentLoopIndex > 1
                    ? $"{GetClearedEncounterCount(victory)} (Döngü {runController.CurrentLoopIndex})"
                    : $"{GetClearedEncounterCount(victory)} / {runController.EncounterCount}",
                _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "Kırılan Far Prizması", PrismsRefracted.ToString(), _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "En Yüksek Çığ Akışı Kombosu", $"x{MaxAvalancheCombo}", _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "Toplanan Silecek Boncuğu", WaveBeadsScooped.ToString(), _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "Fırtına Şimşeği İsabeti", StormStrikesLanded.ToString(), _fade);
            y += rowH + (compact ? 4f : 8f);

            // Meta Progression XP & Level summary bar
            MetaProgressionProfile metaProfile = MetaProgressionStore.Current;
            int runXp = runController.RunXpEarned;
            int runLvls = runController.RunLevelsGained;
            int availPts = metaProfile.AvailableSkillPoints;
            string xpSummary = runLvls > 0
                ? $"+{runXp} XP  ·  SEVİYE {metaProfile.Level}  (★ +{runLvls} SEVİYE!)"
                : $"+{runXp} XP  ·  SEVİYE {metaProfile.Level}";
            GUI.color = runLvls > 0
                ? new Color(1f, 0.90f, 0.38f, _fade)
                : new Color(0.76f, 0.94f, 1f, 0.94f * _fade);
            GUI.Label(new Rect(rowX, y, rowW, 18f), xpSummary, _recordBadgeStyle);

            float xpBarProgress = 1f;
            if (metaProfile.Level < MetaSkillTreeRules.MaxLevel)
            {
                MetaSkillTreeRules.ComputeLevelFromTotalXp(metaProfile.TotalXp, out int xpInto, out int needXp);
                xpBarProgress = needXp > 0 ? Mathf.Clamp01(xpInto / (float)needXp) : 1f;
            }
            GlassUiTheme.DrawGlassBar(
                new Rect(rowX, y + 20f, rowW, 7f),
                xpBarProgress,
                runLvls > 0 ? new Color(1f, 0.84f, 0.28f, _fade) : new Color(0.28f, 0.92f, 0.88f, _fade));

            // Action buttons: Checkpoint Retry (when died to Boss!) / Skill Tree / Restart Run & Main Menu
            float bottomBtnY = box.yMax - 14f - btnH;
            float skillBtnY = bottomBtnY - btnH - btnGapY;

            if (showEndlessLoopBtn)
            {
                float loopBtnY = skillBtnY - btnH - btnGapY;
                Rect loopBtn = new Rect(rowX, loopBtnY, innerW, btnH);
                int nextLoop = runController.CurrentLoopIndex + 1;
                string loopLabel = standaloneWorld
                    ? $"⚡ BU DÜNYADA DÖNGÜ {nextLoop}"
                    : $"⚡ CAMI PARÇALA  ·  DÖNGÜ {nextLoop}";
                if (DrawActionPill(loopBtn, loopLabel, GlassUiTheme.ChampagneGold, _fade))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    IsSummaryOpen = false;
                    _summaryFinalized = false;
                    _fade = 0f;
                    TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary);
                    runController.TryEnterNextEndlessLoop();
                }

                if (showNewWorldBtn)
                {
                    Rect newWorldBtn = new Rect(rowX, loopBtnY - btnH - btnGapY, innerW, btnH);
                    WorldCampaignId nextWorld = (WorldCampaignId)runController.LastWorldVictoryUnlockedWorldIndex;
                    WorldCampaignSpec nextSpec = WorldCampaignRules.GetSpec(nextWorld);
                    if (DrawActionPill(newWorldBtn, $"✦ YENİ DÜNYA AÇILDI: {nextSpec.DisplayNameTr} → HEMEN GİR", GlassUiTheme.ChampagneGold, _fade))
                    {
                        GlassfallAudioDirector.PlayCardSelect();
                        MetaProgressionStore.TrySelectWorld(nextWorld);
                        ReloadIntoWorld(nextWorld);
                    }
                }
            }
            else if (showBossRetry)
            {
                float cpBtnY = skillBtnY - btnH - btnGapY;
                Rect cpBtn = new Rect(rowX, cpBtnY, innerW, btnH);
                string cpLabel = bossFail.Phase2CheckpointReached
                    ? "⚑ KONTROL NOKTASINDAN DEVAM ET (FAZ 2)"
                    : "↻ BOSS'U TEKRAR DENE";
                if (DrawActionPill(cpBtn, cpLabel, GlassUiTheme.ChampagneGold, _fade))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    IsSummaryOpen = false;
                    _summaryFinalized = false;
                    _fade = 0f;
                    TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary);
                    runController.TryRetryBossFromCheckpoint();
                }
            }

            const float btnGapX = 12f;
            float btnW = (innerW - btnGapX) * 0.5f;
            bool newlyUnlockedForm = MetaProgressionStore.RunNewlyUnlockedFormsMask != 0;
            Rect skillBtn = new Rect(rowX, skillBtnY, btnW, btnH);
            string skillLabel = availPts > 0
                ? $"★ YETENEK (+{availPts})"
                : "YETENEK AĞACI";
            Color skillAccent = availPts > 0
                ? GlassUiTheme.ChampagneGold
                : GlassUiTheme.RefractiveAqua;
            if (DrawActionPill(skillBtn, skillLabel, skillAccent, _fade))
            {
                GlassfallAudioDirector.PlayCardSelect();
                MetaSkillTreeOverlay.Open(readOnly: false, showNextRunNotice: showBossRetry);
            }

            Rect formBtn = new Rect(box.xMax - padX - btnW, skillBtnY, btnW, btnH);
            string formLabel = newlyUnlockedForm
                ? "★ YENİ SIVI!"
                : $"💧 {LiquidFormRules.GetSpec(LiquidFormRules.ResolveSelectedFormId(metaProfile)).DisplayNameTr}";
            Color formAccent = newlyUnlockedForm
                ? GlassUiTheme.ChampagneGold
                : LiquidFormRules.GetSpec(LiquidFormRules.ResolveSelectedFormId(metaProfile)).AccentColor;
            if (DrawActionPill(formBtn, formLabel, formAccent, _fade))
            {
                GlassfallAudioDirector.PlayCardSelect();
                LiquidFormOverlay.Open(showNextRunNotice: showBossRetry);
            }

            float btnY = bottomBtnY;
            Rect retryRect = new Rect(rowX, btnY, btnW, btnH);
            Rect menuRect = new Rect(box.xMax - padX - btnW, btnY, btnW, btnH);

            if (standaloneWorld && victory)
            {
                if (DrawActionPill(retryRect, "DÜNYA SEÇİMİ", GlassUiTheme.RefractiveAqua, _fade))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    IsSummaryOpen = false;
                    WorldCampaignSession.ClearPendingLaunch();
                    WorldCampaignSession.OpenWorldSelectOnNextMenu = true;
                    MainMenuCanvasController.SkipMenuOnNextLoad = false;
                    TimeScaleArbiter.ResetAll();
                    Scene active = SceneManager.GetActiveScene();
                    SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
                }
            }
            else if (DrawActionPill(retryRect, showBossRetry ? "BAŞTAN BAŞLA" : "TEKRAR DENE", new Color(0.18f, 0.96f, 0.86f, 1f), _fade))
            {
                GlassfallAudioDirector.PlayCardSelect();
                if (standaloneWorld)
                {
                    ReloadIntoWorld(runController.StandaloneWorld);
                }
                else
                {
                    IsSummaryOpen = false;
                    MainMenuCanvasController.SkipMenuOnNextLoad = true;
                    TimeScaleArbiter.ResetAll();
                    Scene active = SceneManager.GetActiveScene();
                    SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
                }
            }

            if (DrawActionPill(menuRect, "ANA MENÜ", new Color(0.42f, 0.82f, 1f, 1f), _fade))
            {
                GlassfallAudioDirector.PlayDropletPop(0.8f, 0.95f);
                IsSummaryOpen = false;
                WorldCampaignSession.ClearPendingLaunch();
                WorldCampaignSession.OpenWorldSelectOnNextMenu = false;
                MainMenuCanvasController.SkipMenuOnNextLoad = false;
                TimeScaleArbiter.ResetAll();
                Scene active = SceneManager.GetActiveScene();
                SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
            }

            GlassUiTheme.DrawActiveWaterSplashes();
            GUI.color = prev;
        }

        /// <summary>Reloads the scene and launches a standalone world directly (menu skipped, intro plays).</summary>
        private void ReloadIntoWorld(WorldCampaignId world)
        {
            IsSummaryOpen = false;
            WorldCampaignSession.OpenWorldSelectOnNextMenu = false;
            WorldCampaignSession.RequestLaunch(world);
            MainMenuCanvasController.SkipMenuOnNextLoad = true;
            TimeScaleArbiter.ResetAll();
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        private static string GetLocalizedBuildName(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus:
                    return "İLETKEN ODAK";
                case MicroBuildChoice.BroadArc:
                    return "GENİŞ ARK";
                case MicroBuildChoice.Capacitor:
                    return "KAPASİTÖR";
                default:
                    return "STANDART";
            }
        }

        private void DrawStatRow(float x, float y, float w, float h, string label, string value, float alpha)
        {
            GUI.color = new Color(0.74f, 0.86f, 0.95f, 0.92f * alpha);
            GUI.Label(new Rect(x, y, w * 0.68f, h), label, _statLabelStyle);
            GUI.color = new Color(0.95f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(x + w * 0.68f, y, w * 0.32f, h), value, _statValueStyle);
        }

        private bool DrawActionPill(Rect rect, string label, Color accent, float alpha)
        {
            return GlassUiTheme.DrawPrismButton(rect, label, accent, _buttonStyle, alpha, controlKey: $"RunSummary_{label}");
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _titleStyle.normal.textColor = Color.white;

            _subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _subtitleStyle.normal.textColor = Color.white;

            _scoreStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _scoreStyle.normal.textColor = Color.white;

            _recordBadgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _recordBadgeStyle.normal.textColor = Color.white;

            _statLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
            _statLabelStyle.normal.textColor = Color.white;

            _statValueStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _statValueStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _buttonStyle.normal.textColor = Color.white;
        }

        private static void EnsureTextures()
        {
            if (_softGlowTex != null)
                return;

            _softGlowTex = CreateSoftGlow(128);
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

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
