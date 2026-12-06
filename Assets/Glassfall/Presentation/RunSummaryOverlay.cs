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
        public static int PrismsRefracted { get; private set; }
        public static int MaxAvalancheCombo { get; private set; }
        public static int WaveBeadsScooped { get; private set; }
        public static int StormStrikesLanded { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsSummaryOpen = false;
            ResetRunStats();
        }

        [SerializeField] private MicroRunController runController;
        [SerializeField] private MicroBuildChoiceController buildController;

        private bool _summaryFinalized;
        private int _finalScore;
        private int _bestScore;
        private bool _isNewRecord;
        private float _fade;

        private static Texture2D _panelTex;
        private static Texture2D _pillTex;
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

            return victory
                ? Mathf.Max(0, runController.EncounterCount)
                : Mathf.Max(0, runController.CurrentEncounter - 1);
        }

        private void FinalizeSummary(bool victory)
        {
            int cleared = GetClearedEncounterCount(victory);
            int score = cleared * 250
                + PrismsRefracted * 150
                + MaxAvalancheCombo * 80
                + WaveBeadsScooped * 45
                + StormStrikesLanded * 120
                + (victory ? 1000 : 0);

            _finalScore = score;
            int prevBest = PlayerPrefs.GetInt(BestScoreKey, 0);
            _isNewRecord = score > prevBest && score > 0;
            _bestScore = Mathf.Max(prevBest, score);
            if (_isNewRecord)
            {
                PlayerPrefs.SetInt(BestScoreKey, _bestScore);
                PlayerPrefs.Save();
            }
        }

        private void OnGUI()
        {
            if (_fade <= 0.01f || runController == null || PauseMenuOverlay.IsPaused || MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen)
                return;

            EnsureStyles();
            EnsureTextures();

            bool victory = runController.Phase == MicroRunPhase.Complete;
            Glassfall.Gameplay.Combat.BossFailureSnapshot bossFail = runController.LastBossFailureSnapshot;
            bool showBossRetry = !victory && bossFail.WasWorldBossFight;
            Color accent = victory
                ? new Color(0.20f, 0.96f, 0.86f, 1f)
                : new Color(1f, 0.42f, 0.34f, 1f);

            GUI.depth = -120;
            Color prev = GUI.color;

            float sw = Screen.width;
            float sh = Screen.height;

            GUI.color = new Color(0.01f, 0.025f, 0.05f, 0.72f * _fade);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            const float w = 540f;
            float desiredH = showBossRetry ? 618f : 546f;
            float h = Mathf.Min(desiredH, sh - 24f);
            float slide = (1f - _fade) * 24f;
            Rect box = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f + slide, w, h);

            GUI.color = new Color(accent.r, accent.g, accent.b, 0.22f * _fade);
            GUI.DrawTexture(new Rect(box.x - 32f, box.y - 32f, box.width + 64f, box.height + 64f), _softGlowTex);

            GUI.color = new Color(1f, 1f, 1f, 0.97f * _fade);
            GUI.DrawTexture(box, _panelTex);

            // Title & Subtitle
            GUI.color = new Color(accent.r, accent.g, accent.b, _fade);
            GUI.Label(
                new Rect(box.x, box.y + 24f, box.width, 40f),
                victory ? "PENCERE STABİLİZE EDİLDİ!" : (showBossRetry ? "YENİLDİN" : "DAMLA KİRLENDİ"),
                _titleStyle);

            float yOffset = 0f;
            if (showBossRetry)
            {
                // Part 3 Step 7 ("Show how close: 6% LEFT! Then back to the checkpoint, not the start.")
                int pctLeft = Mathf.Clamp(Mathf.CeilToInt(bossFail.RemainingHp01 * 100f), 1, 100);
                Rect barBg = new Rect(box.x + 44f, box.y + 68f, box.width - 88f, 16f);
                GUI.color = new Color(0.08f, 0.11f, 0.16f, 0.92f * _fade);
                GUI.DrawTexture(barBg, Texture2D.whiteTexture);
                GUI.color = new Color(0.96f, 0.24f, 0.30f, 0.95f * _fade);
                GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * bossFail.RemainingHp01, barBg.height), Texture2D.whiteTexture);

                // 50% Checkpoint Notch on the retry bar
                float midX = barBg.x + barBg.width * 0.5f;
                GUI.color = bossFail.Phase2CheckpointReached
                    ? new Color(1f, 0.88f, 0.30f, _fade)
                    : new Color(0.85f, 0.92f, 1f, 0.7f * _fade);
                GUI.DrawTexture(new Rect(midX - 1.5f, barBg.y - 3f, 3f, barBg.height + 6f), Texture2D.whiteTexture);

                GUI.color = new Color(1f, 0.86f, 0.36f, _fade);
                GUI.Label(
                    new Rect(box.x + 44f, box.y + 88f, box.width - 88f, 22f),
                    $"{bossFail.BossDisplayName}  ·  SADECE %{pctLeft} KALDI!" +
                    (bossFail.Phase2CheckpointReached ? "   ⚑ FAZ 2 KONTROL NOKTASI AKTİF" : string.Empty),
                    _recordBadgeStyle);
                yOffset = 58f;
            }

            string buildName = buildController != null && buildController.HasChoice
                ? GetLocalizedBuildName(buildController.SelectedBuild)
                : "STANDART";
            string worldName = MicroRunOverlay.FormatWorldName(runController.CurrentWorldId);
            GUI.color = new Color(0.72f, 0.88f, 0.96f, 0.90f * _fade);
            GUI.Label(
                new Rect(box.x, box.y + 62f + yOffset, box.width, 24f),
                $"BUILD: {buildName}  ·  DÜNYA: {worldName}",
                _subtitleStyle);

            // Big Score readout
            GUI.color = new Color(1f, 1f, 1f, _fade);
            GUI.Label(
                new Rect(box.x, box.y + 96f + yOffset, box.width, 46f),
                $"SKOR  {_finalScore:N0}",
                _scoreStyle);

            if (_isNewRecord)
            {
                Rect badge = new Rect(box.x + (box.width - 156f) * 0.5f, box.y + 142f + yOffset, 156f, 24f);
                GUI.color = new Color(1f, 0.84f, 0.26f, 0.24f * _fade);
                GUI.DrawTexture(badge, _pillTex);
                GUI.color = new Color(1f, 0.90f, 0.36f, _fade);
                GUI.Label(badge, "★ YENİ REKOR!", _recordBadgeStyle);
            }
            else
            {
                GUI.color = new Color(0.64f, 0.82f, 0.94f, 0.85f * _fade);
                GUI.Label(new Rect(box.x, box.y + 142f + yOffset, box.width, 22f), $"EN İYİ SKOR: {_bestScore:N0}", _subtitleStyle);
            }

            // Stats table
            float rowX = box.x + 44f;
            float rowW = box.width - 88f;
            float y = box.y + 178f + yOffset;
            float rowH = h < 490f ? 26f : 29f;

            DrawStatRow(rowX, y, rowW, rowH, "Tamamlanan Karşılaşma", $"{GetClearedEncounterCount(victory)} / {runController.EncounterCount}", _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "Kırılan Far Prizması", PrismsRefracted.ToString(), _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "En Yüksek Çığ Akışı Kombosu", $"x{MaxAvalancheCombo}", _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "Toplanan Silecek Boncuğu", WaveBeadsScooped.ToString(), _fade);
            y += rowH;
            DrawStatRow(rowX, y, rowW, rowH, "Fırtına Şimşeği İsabeti", StormStrikesLanded.ToString(), _fade);
            y += rowH + 6f;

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
            GUI.Label(new Rect(rowX, y, rowW, 20f), xpSummary, _recordBadgeStyle);

            float xpBarProgress = 1f;
            if (metaProfile.Level < MetaSkillTreeRules.MaxLevel)
            {
                MetaSkillTreeRules.ComputeLevelFromTotalXp(metaProfile.TotalXp, out int xpInto, out int needXp);
                xpBarProgress = needXp > 0 ? Mathf.Clamp01(xpInto / (float)needXp) : 1f;
            }
            GlassUiTheme.DrawGlassBar(
                new Rect(rowX, y + 22f, rowW, 7f),
                xpBarProgress,
                runLvls > 0 ? new Color(1f, 0.84f, 0.28f, _fade) : new Color(0.28f, 0.92f, 0.88f, _fade));

            // Action buttons: Checkpoint Retry (when died to Boss!) / Skill Tree / Restart Run & Main Menu
            float btnH = 40f;
            float bottomBtnY = box.yMax - 54f;
            float skillBtnY = bottomBtnY - btnH - 10f;

            if (showBossRetry)
            {
                float cpBtnY = skillBtnY - btnH - 10f;
                Rect cpBtn = new Rect(box.x + 44f, cpBtnY, box.width - 88f, btnH);
                string cpLabel = bossFail.Phase2CheckpointReached
                    ? "⚑ KONTROL NOKTASINDAN DEVAM ET (FAZ 2)"
                    : "↻ BOSS'U TEKRAR DENE";
                if (DrawActionPill(cpBtn, cpLabel, new Color(1f, 0.82f, 0.26f, 1f), _fade))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    IsSummaryOpen = false;
                    _summaryFinalized = false;
                    _fade = 0f;
                    TimeScaleArbiter.ClearLayer(TimeScaleLayer.RunSummary);
                    runController.TryRetryBossFromCheckpoint();
                }
            }

            float btnW = 220f;
            bool newlyUnlockedForm = MetaProgressionStore.RunNewlyUnlockedFormsMask != 0;
            Rect skillBtn = new Rect(box.x + 44f, skillBtnY, btnW, btnH);
            string skillLabel = availPts > 0
                ? $"★ YETENEK (+{availPts})"
                : $"YETENEK AĞACI";
            Color skillAccent = availPts > 0
                ? new Color(1f, 0.84f, 0.28f, 1f)
                : new Color(0.32f, 0.88f, 1f, 1f);
            if (DrawActionPill(skillBtn, skillLabel, skillAccent, _fade))
            {
                GlassfallAudioDirector.PlayCardSelect();
                MetaSkillTreeOverlay.Open(readOnly: false, showNextRunNotice: showBossRetry);
            }

            Rect formBtn = new Rect(box.xMax - 44f - btnW, skillBtnY, btnW, btnH);
            string formLabel = newlyUnlockedForm
                ? "★ YENİ SIVI FORMU!"
                : $"💧 {LiquidFormRules.GetSpec(LiquidFormRules.ResolveSelectedFormId(metaProfile)).DisplayNameTr}";
            Color formAccent = newlyUnlockedForm
                ? new Color(1f, 0.84f, 0.28f, 1f)
                : LiquidFormRules.GetSpec(LiquidFormRules.ResolveSelectedFormId(metaProfile)).AccentColor;
            if (DrawActionPill(formBtn, formLabel, formAccent, _fade))
            {
                GlassfallAudioDirector.PlayCardSelect();
                LiquidFormOverlay.Open(showNextRunNotice: showBossRetry);
            }

            float btnY = bottomBtnY;
            Rect retryRect = new Rect(box.x + 44f, btnY, btnW, btnH);
            Rect menuRect = new Rect(box.xMax - 44f - btnW, btnY, btnW, btnH);

            if (DrawActionPill(retryRect, showBossRetry ? "BAŞTAN BAŞLA" : "TEKRAR DENE", new Color(0.18f, 0.96f, 0.86f, 1f), _fade))
            {
                GlassfallAudioDirector.PlayCardSelect();
                IsSummaryOpen = false;
                MainMenuCanvasController.SkipMenuOnNextLoad = true;
                TimeScaleArbiter.ResetAll();
                Scene active = SceneManager.GetActiveScene();
                SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
            }

            if (DrawActionPill(menuRect, "ANA MENÜ", new Color(0.42f, 0.82f, 1f, 1f), _fade))
            {
                GlassfallAudioDirector.PlayDropletPop(0.8f, 0.95f);
                IsSummaryOpen = false;
                MainMenuCanvasController.SkipMenuOnNextLoad = false;
                TimeScaleArbiter.ResetAll();
                Scene active = SceneManager.GetActiveScene();
                SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
            }

            GUI.color = prev;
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
            bool hover = rect.Contains(Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity);
            GUI.color = new Color(accent.r, accent.g, accent.b, (hover ? 0.36f : 0.18f) * alpha);
            GUI.DrawTexture(rect, _pillTex);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            return GUI.Button(rect, label, _buttonStyle);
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

            _buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _buttonStyle.normal.textColor = Color.white;
        }

        private static void EnsureTextures()
        {
            if (_panelTex != null)
                return;

            _panelTex = CreateRoundedShell(256, 256, 22f);
            _pillTex = CreateRoundedShell(160, 44, 18f);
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
                    float pxC = x - w * 0.5f + 0.5f;
                    float qx = Mathf.Abs(pxC) - (halfW - radius);
                    float qy = Mathf.Abs(py) - (halfH - radius);
                    float sd = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float mask = 1f - SmoothStep01(-1.1f, 1.0f, sd);
                    if (mask <= 0.001f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float border = SmoothStep01(-2.4f, -0.8f, sd) * (1f - SmoothStep01(-0.4f, 0.9f, sd));
                    Color body = Color.Lerp(
                        new Color(0.032f, 0.062f, 0.114f, 0.95f),
                        new Color(0.078f, 0.142f, 0.230f, 0.93f),
                        v);
                    px[y * w + x] = new Color(
                        Mathf.Clamp01(body.r + border * 0.40f),
                        Mathf.Clamp01(body.g + border * 0.65f),
                        Mathf.Clamp01(body.b + border * 0.80f),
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

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
