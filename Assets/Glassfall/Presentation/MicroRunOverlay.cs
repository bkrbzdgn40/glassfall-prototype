using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Rewards;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class MicroRunOverlay : MonoBehaviour
    {
        [SerializeField] private MicroRunController runController;
        [SerializeField] private MicroBuildChoiceController buildController;
        [SerializeField] private DropletSplitSystem splitSystem;
        [SerializeField] private DropletMergeSystem mergeSystem;
        [SerializeField] private MidRunRewardController rewardController;
        private ContaminationSystem _contaminationSystem;
        private Texture2D _damageEdgeVignetteTex;

        private GUIStyle _objectiveTitle;
        private GUIStyle _objectiveBody;
        private GUIStyle _progressStyle;
        private GUIStyle _completeTitle;
        private GUIStyle _completeBody;
        private GUIStyle _massTitle;
        private GUIStyle _massBody;
        private GUIStyle _beatStyle;
        private GUIStyle _finalIntroStyle;
        private GUIStyle _failureTitle;
        private GUIStyle _failureBody;

        [Header("Encounter Presentation")]
        [Min(0.01f)]
        [SerializeField] private float completionBeatDisplaySeconds = 0.80f;

        [Min(0.01f)]
        [SerializeField] private float finalPressureIntroSeconds = 0.65f;

        [Min(0.01f)]
        [SerializeField] private float completePanelFadeSeconds = 0.18f;

        private MicroRunPhase _lastPhase;
        private bool _phaseInitialized;
        private bool _wasAwaitingEncounterArrival;
        private float _finalPressureIntroRemaining;
        private float _completePanelElapsed;
        private float _lastPresentationUpdateTime = -1f;

        public void Configure(
            MicroRunController run,
            MicroBuildChoiceController builds)
        {
            runController = run;
            buildController = builds;
        }

        public void ConfigureMass(
            DropletSplitSystem playerSplitSystem,
            DropletMergeSystem playerMergeSystem = null)
        {
            splitSystem = playerSplitSystem;
            mergeSystem = playerMergeSystem;
        }

        public void ConfigureRewards(MidRunRewardController rewards)
        {
            rewardController = rewards;
        }

        public void ConfigurePresentation(
            float completionBeatSeconds = 0.80f,
            float finalIntroSeconds = 0.65f,
            float completeFadeSeconds = 0.18f)
        {
            completionBeatDisplaySeconds = Mathf.Max(
                0.01f,
                completionBeatSeconds);
            finalPressureIntroSeconds = Mathf.Max(
                0.01f,
                finalIntroSeconds);
            completePanelFadeSeconds = Mathf.Max(
                0.01f,
                completeFadeSeconds);
        }

        private void Awake()
        {
            if (runController == null)
                runController = GetComponent<MicroRunController>();
            if (buildController == null)
                buildController = FindAnyObjectByType<MicroBuildChoiceController>();
            if (splitSystem == null)
                splitSystem = FindAnyObjectByType<DropletSplitSystem>();
            if (mergeSystem == null && splitSystem != null)
                mergeSystem = splitSystem.GetComponent<DropletMergeSystem>();
            if (rewardController == null)
                rewardController =
                    FindAnyObjectByType<MidRunRewardController>();
            if (_contaminationSystem == null)
                _contaminationSystem = FindAnyObjectByType<ContaminationSystem>();

            EncounterBeaconVisual.EnsureInstalled(runController);

            // The run controller owns the completion beat duration. Keep this
            // serialized field only as a fallback for scenes missing the run.
            if (runController != null)
            {
                completionBeatDisplaySeconds = Mathf.Max(
                    0.01f,
                    runController.EncounterCompletionBeatDuration);
            }
            else if (completionBeatDisplaySeconds < 0.50f)
            {
                completionBeatDisplaySeconds = 0.80f;
            }
        }

        private void OnGUI()
        {
            if (runController == null)
                return;

            EnsureStyles();
            UpdatePresentationState();

            if (runController.Phase == MicroRunPhase.ChooseBuild ||
                runController.Phase == MicroRunPhase.RewardChoice ||
                runController.IsChoosingNextRoom ||
                (rewardController != null && rewardController.IsChoosing))
            {
                return;
            }

            if (runController.IsFailureBeat)
            {
                DrawCollapseBeat();
                return;
            }

            if (runController.Phase == MicroRunPhase.Failed)
            {
                return;
            }

            if (runController.IsEncounterCompletionBeat)
            {
                DrawEncounterClearedBeat();
                DrawLevelUpToast();
                return;
            }

            if (BossEncounterDirector.IsBossIntroActive)
            {
                return;
            }

            // Diegetic visual feedback + ultra-compact Player Micro-HUD during active gameplay:
            DrawCriticalEdgePulse();
            DrawCompactPlayerMicroHud();
            if (Event.current != null && Event.current.type == EventType.Repaint)
                DrawCompactRunPill();
            DrawLevelUpToast();
        }

        private GUIStyle _microHudLabelStyle;
        private GUIStyle _microHudHintStyle;
        private GUIStyle _waveTitleStyle;
        private GUIStyle _toastStyle;
        private int _cachedWaveKills = -1;
        private int _cachedWaveTarget = -1;
        private string _cachedWaveLabel = string.Empty;
        private float _levelUpToastRemaining;
        private string _cachedToastLabel = string.Empty;

        private void OnEnable()
        {
            MetaProgressionStore.LevelUpOccurred -= HandleMetaLevelUp;
            MetaProgressionStore.LevelUpOccurred += HandleMetaLevelUp;
            MetaProgressionStore.LiquidFormUnlocked -= HandleLiquidFormUnlocked;
            MetaProgressionStore.LiquidFormUnlocked += HandleLiquidFormUnlocked;
        }

        private void OnDisable()
        {
            MetaProgressionStore.LevelUpOccurred -= HandleMetaLevelUp;
            MetaProgressionStore.LiquidFormUnlocked -= HandleLiquidFormUnlocked;
        }

        private void Update()
        {
            if (_levelUpToastRemaining > 0f && !PauseMenuOverlay.IsPaused)
            {
                _levelUpToastRemaining = Mathf.Max(
                    0f,
                    _levelUpToastRemaining - Time.unscaledDeltaTime);
            }
        }

        private float _levelUpToastDuration = 2.4f;

        private void HandleMetaLevelUp(int newLevel, int levelsGained)
        {
            _levelUpToastDuration = 2.4f;
            _levelUpToastRemaining = _levelUpToastDuration;
            int points = Mathf.Max(1, levelsGained);
            _cachedToastLabel = $"★ SEVİYE {newLevel}!   +{points} YETENEK PUANI";
        }

        private void HandleLiquidFormUnlocked(LiquidFormId unlockedForm)
        {
            _levelUpToastDuration = 3.0f;
            _levelUpToastRemaining = _levelUpToastDuration;
            string formName = LiquidFormRules.GetSpec(unlockedForm).DisplayNameTr;
            _cachedToastLabel = $"★ YENİ SIVI FORMU AÇILDI: {formName}!";
        }

        private void DrawLevelUpToast()
        {
            if (_levelUpToastRemaining <= 0.01f ||
                string.IsNullOrEmpty(_cachedToastLabel) ||
                PauseMenuOverlay.IsPaused ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen)
            {
                return;
            }

            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (_toastStyle == null)
            {
                _toastStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _toastStyle.normal.textColor = Color.white;
            }

            float elapsedToast = Mathf.Max(0f, _levelUpToastDuration - _levelUpToastRemaining);
            float alpha = Mathf.Clamp01(Mathf.Min(
                elapsedToast / 0.18f,
                _levelUpToastRemaining / 0.45f));
            float slideY = (1f - alpha) * 10f;
            float toastW = Mathf.Min(356f, Screen.width - 40f);
            const float toastH = 34f;
            Rect rect = new Rect(
                (Screen.width - toastW) * 0.5f,
                Mathf.Max(80f, Screen.height - 144f + slideY),
                toastW,
                toastH);

            Color prev = GUI.color;
            Color gold = new Color(1f, 0.84f, 0.28f, alpha);
            GlassUiTheme.DrawGlassPill(rect, gold, alpha, 0.30f);
            GUI.color = new Color(1f, 0.97f, 0.84f, alpha);
            GUI.Label(rect, _cachedToastLabel, _toastStyle);
            GUI.color = prev;
        }

        private void DrawCompactPlayerMicroHud()
        {
            if (runController == null ||
                PauseMenuOverlay.IsPaused ||
                RunSummaryOverlay.IsSummaryOpen ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen)
            {
                return;
            }

            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (_microHudLabelStyle == null)
            {
                _microHudLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _microHudLabelStyle.normal.textColor = Color.white;

                _microHudHintStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _microHudHintStyle.normal.textColor = Color.white;
            }

            float purity01 = 1f - Mathf.Clamp01(runController.Contamination01);
            int purityPct = Mathf.RoundToInt(purity01 * 100f);
            Color purityCol = runController.CurrentContaminationState switch
            {
                ContaminationState.Critical => new Color(1f, 0.24f, 0.24f, 1f),
                ContaminationState.Corrupted => new Color(1f, 0.58f, 0.20f, 1f),
                ContaminationState.Tainted => new Color(1f, 0.84f, 0.28f, 1f),
                _ => new Color(0.28f, 0.94f, 1f, 1f)
            };

            float totalMass = 0f;
            bool isSplit = false;
            bool canSplit = true;
            if (splitSystem != null && splitSystem.PrimaryController != null)
            {
                totalMass = splitSystem.PrimaryController.CurrentMass;
                isSplit = splitSystem.IsSplit;
                if (isSplit && splitSystem.MirrorController != null)
                    totalMass += splitSystem.MirrorController.CurrentMass;
                canSplit = isSplit || totalMass >= 8.9f;
            }

            bool showCapBar = buildController != null &&
                              buildController.SelectedBuild == MicroBuildChoice.Capacitor &&
                              buildController.Combat != null &&
                              buildController.Combat.CapacitorCharge01 > 0.02f;

            float pillW = canSplit ? 228f : 272f;
            float pillH = showCapBar ? 42f : 32f;
            Rect pill = new Rect(16f, Screen.height - pillH - 16f, pillW, pillH);

            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPanel(pill, purityCol, topAccent: false);

            // Purity micro-bar on left + Mass readout on right
            GUI.color = purityCol;
            GUI.Label(new Rect(pill.x + 12f, pill.y + 4f, 92f, 22f), $"SAFLIK %{purityPct}", _microHudLabelStyle);

            if (!canSplit)
            {
                GUI.color = new Color(1f, 0.78f, 0.26f, 0.98f);
                GUI.Label(new Rect(pill.x + 106f, pill.y + 4f, pillW - 116f, 22f), $"KÜTLE {totalMass:0.0} · BÖLÜNEMEZ", _microHudLabelStyle);
            }
            else
            {
                GUI.color = isSplit ? new Color(0.32f, 0.98f, 0.88f, 0.96f) : new Color(0.84f, 0.94f, 1f, 0.95f);
                GUI.Label(new Rect(pill.x + 106f, pill.y + 4f, pillW - 116f, 22f), $"KÜTLE {totalMass:0.0}", _microHudLabelStyle);
            }

            // Thin purity bar along bottom of pill
            GlassUiTheme.DrawGlassBar(new Rect(pill.x + 12f, pill.y + 25f, pillW - 24f, 3.5f), purity01, purityCol);

            // Capacitor charge golden micro-bar when charged
            if (showCapBar)
            {
                float cap01 = buildController.Combat.CapacitorCharge01;
                GlassUiTheme.DrawGlassBar(
                    new Rect(pill.x + 12f, pill.y + 33f, pillW - 24f, 4.5f),
                    cap01,
                    new Color(1f, 0.86f, 0.28f, 1f));
            }

            // Contextual ArmResonance objective hint pill at top-center (no clutter during fights)
            if (runController.Phase == MicroRunPhase.ArmResonance)
            {
                const float hintW = 340f;
                const float hintH = 30f;
                Rect hintRect = new Rect((Screen.width - hintW) * 0.5f, 16f, hintW, hintH);
                Color hintCol = new Color(0.36f, 0.98f, 0.88f, 1f);
                GlassUiTheme.DrawGlassPill(hintRect, hintCol, 0.95f, 0.16f);
                GUI.color = new Color(0.92f, 1f, 0.98f, 0.96f);
                GUI.Label(hintRect, "REZONANS NODUNDA BÖLÜN  [SPACE]", _microHudHintStyle);
            }
            else if (runController.IsWaveAssaultActive)
            {
                if (_waveTitleStyle == null)
                {
                    _waveTitleStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 12,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleCenter
                    };
                    _waveTitleStyle.normal.textColor = Color.white;
                }

                int kills = runController.WaveKills;
                int target = Mathf.Max(1, runController.WaveKillTarget);
                if (kills != _cachedWaveKills || target != _cachedWaveTarget)
                {
                    _cachedWaveKills = kills;
                    _cachedWaveTarget = target;
                    _cachedWaveLabel = $"DALGA BASKISI  ·  {kills} / {target}";
                }

                float waveW = Mathf.Min(360f, Screen.width * 0.34f);
                const float waveH = 46f;
                Rect waveRect = new Rect((Screen.width - waveW) * 0.5f, 16f, waveW, waveH);
                float progress01 = runController.WaveProgress01;
                Color waveAccent = Color.Lerp(
                    new Color(0.28f, 0.92f, 1f, 0.96f),
                    new Color(1f, 0.72f, 0.24f, 0.98f),
                    progress01 * 0.85f);

                GlassUiTheme.DrawGlassPanel(waveRect, waveAccent, topAccent: true);
                GUI.color = new Color(0.95f, 0.99f, 1f, 0.98f);
                GUI.Label(
                    new Rect(waveRect.x + 12f, waveRect.y + 5f, waveRect.width - 24f, 20f),
                    _cachedWaveLabel,
                    _waveTitleStyle);
                GlassUiTheme.DrawGlassBar(
                    new Rect(waveRect.x + 14f, waveRect.y + 29f, waveRect.width - 28f, 8f),
                    progress01,
                    waveAccent);
            }

            bool hasRoomBuffBadge = runController.Phase == MicroRunPhase.Encounter &&
                (runController.ActiveEncounterRoomBuff == BranchRoomType.EliteStormWave ||
                 runController.ActiveEncounterRoomBuff == BranchRoomType.PrismSurge);
            float roomBuffBottomY = runController.IsWaveAssaultActive ? 68f : 18f;
            if (hasRoomBuffBadge)
            {
                BranchRoomSpec roomSpec = BranchRoomRules.GetSpec(runController.ActiveEncounterRoomBuff);
                float badgeW = 248f;
                float badgeY = roomBuffBottomY;
                Rect badgeRect = new Rect((Screen.width - badgeW) * 0.5f, badgeY, badgeW, 24f);
                GlassUiTheme.DrawGlassPill(badgeRect, roomSpec.AccentColor, 0.92f, 0.24f);
                GUI.color = new Color(0.98f, 0.99f, 1f, 0.96f);
                GUI.Label(badgeRect, roomSpec.HudBadgeTr, _microHudHintStyle);
                roomBuffBottomY = badgeRect.yMax + 8f;
            }

            if (runController.MiniBossAlertRemaining > 0.01f)
            {
                float rem = runController.MiniBossAlertRemaining;
                float alertAlpha = Mathf.Clamp01(Mathf.Min((1.65f - rem) / 0.14f, rem / 0.35f));
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
                float alertW = Mathf.Min(380f, Screen.width - 40f);
                const float alertH = 30f;
                float alertY = Mathf.Max(76f, roomBuffBottomY);
                Rect alertRect = new Rect((Screen.width - alertW) * 0.5f, alertY, alertW, alertH);
                Color alertCol = Color.Lerp(
                    new Color(1f, 0.56f, 0.18f, alertAlpha),
                    new Color(1f, 0.88f, 0.32f, alertAlpha),
                    pulse);
                string mutLabel = WaveEncounterRules.GetMiniBossMutationLabelTr(runController.ActiveMiniBossMutation);
                string secLabel = runController.ActiveArcHunter != null
                    ? WaveEncounterRules.GetMiniBossMutationLabelTr(runController.ActiveArcHunter.SecondaryMiniBossMutation)
                    : string.Empty;
                string combinedMut = !string.IsNullOrEmpty(mutLabel) && !string.IsNullOrEmpty(secLabel)
                    ? $"{mutLabel} + {secLabel}"
                    : mutLabel;
                if (!string.IsNullOrEmpty(combinedMut))
                {
                    Color mutAccent = WaveEncounterRules.GetMiniBossMutationAccent(runController.ActiveMiniBossMutation);
                    alertCol = Color.Lerp(
                        new Color(mutAccent.r, mutAccent.g, mutAccent.b, alertAlpha),
                        new Color(1f, 0.92f, 0.65f, alertAlpha),
                        pulse * 0.45f);
                }
                GlassUiTheme.DrawGlassPill(alertRect, alertCol, alertAlpha, 0.34f);
                GUI.color = new Color(1f, 0.97f, 0.88f, alertAlpha);
                string alertText = !string.IsNullOrEmpty(combinedMut)
                    ? $"⚠ MİNİ-BOSS BELİRDİ!  ·  {combinedMut}"
                    : "⚠ MİNİ-BOSS BELİRDİ!  ·  ARK AVCISI";
                GUI.Label(alertRect, alertText, _microHudHintStyle);
            }

            GUI.color = prev;
        }

        private GUIStyle _compactPillStyle;

        private void DrawCompactRunPill()
        {
            if (runController == null || PauseMenuOverlay.IsPaused)
                return;

            if (_compactPillStyle == null)
            {
                _compactPillStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _compactPillStyle.normal.textColor = Color.white;
            }

            string worldShort = runController.CurrentWorldSegmentIndex == 0
                ? "DÜNYA 1"
                : runController.CurrentWorldSegmentIndex == 1
                    ? "DÜNYA 2"
                    : "DÜNYA 3";
            int enc = Mathf.Clamp(runController.CurrentEncounter, 1, Mathf.Max(1, runController.EncounterCount));
            int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(runController.ElapsedSeconds));
            string clock = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
            string label = $"{worldShort}  ·  {enc}/{runController.EncounterCount}  ·  {clock}";
            if (runController.CurrentLoopIndex > 1)
                label = $"D{runController.CurrentLoopIndex} · {label}";
            if (runController.ActiveStormPressure > 0)
                label = $"{label} · B{runController.ActiveStormPressure}";

            float w = (runController.CurrentLoopIndex > 1 || runController.ActiveStormPressure > 0) ? 286f : 220f;
            const float h = 32f;
            Rect pill = new Rect(Screen.width - w - 16f, 16f, w, h);

            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPill(pill, new Color(0.32f, 0.90f, 1f, 1f), 1f, 0.08f);
            GUI.color = new Color(0.92f, 0.98f, 1f, 0.96f);
            GUI.Label(pill, label, _compactPillStyle);
            GUI.color = prev;
        }

        private float _phaseBannerElapsed;
        private GUIStyle _transitionTitleStyle;
        private GUIStyle _transitionSubStyle;

        private void DrawPhaseTransitionBanner()
        {
            if (runController == null || PauseMenuOverlay.IsPaused)
                return;

            if (_transitionTitleStyle == null)
            {
                _transitionTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _transitionTitleStyle.normal.textColor = Color.white;

                _transitionSubStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    alignment = TextAnchor.MiddleCenter
                };
                _transitionSubStyle.normal.textColor = Color.white;
            }

            MicroRunPhase phase = runController.Phase;
            string headline = null;
            string subline = null;
            float progress01 = -1f;
            Color accent = new Color(0.28f, 0.94f, 1f, 1f);

            switch (phase)
            {
                case MicroRunPhase.Preparation:
                    headline = "HAZIRLIK  ·  KÜTLE TOPLA";
                    subline = "Nötr damlaları toplayarak büyü — birazdan Rezonans açılacak";
                    progress01 = Mathf.Clamp01(_phaseBannerElapsed / 4.0f);
                    break;

                case MicroRunPhase.ArmResonance:
                    headline = "REZONANS NODUNU ŞARJ ET";
                    subline = "Parlayan nodun üstünde BÖLÜN (Space / Sol Tık) ve halkayı doldur";
                    accent = new Color(0.42f, 0.98f, 0.88f, 1f);
                    break;

                case MicroRunPhase.Encounter when runController.IsAwaitingEncounterArrival:
                    headline = runController.IsCurrentWorldFinalEncounter
                        ? "☠ BÖLÜM SONU BOSSU YAKLAŞIYOR!"
                        : $"⚠ TEHDİT ALANI BELİRDİ ({runController.CurrentEncounter}/{runController.EncounterCount})";
                    subline = "Kırmızı tehlike işaretine dikkat et — düşmanlar oradan çıkacak!";
                    accent = runController.IsCurrentWorldFinalEncounter
                        ? new Color(1f, 0.24f, 0.34f, 1f)
                        : new Color(1f, 0.44f, 0.24f, 1f);
                    break;

                case MicroRunPhase.Recovery:
                    headline = "TOPARLANMA & ARINMA  ·  SONRAKİ BÖLÜM HAZIRLANIYOR";
                    subline = "Kısa mola: kirliliğini temizle ve kütle topla";
                    progress01 = Mathf.Clamp01(_phaseBannerElapsed / 5.0f);
                    accent = new Color(0.24f, 0.96f, 0.82f, 1f);
                    break;

                case MicroRunPhase.Intermission:
                    headline = runController.HasNextWorldSegment && runController.IsCurrentWorldFinalEncounter
                        ? $"DÜNYA GEÇİŞİ  →  {runController.NextWorldId}"
                        : $"SONRAKİ KARŞILAŞMAYA GEÇİLİYOR ({runController.CurrentEncounter + 1}/{runController.EncounterCount})";
                    subline = "Hazır ol — yeni dalga birazdan başlıyor...";
                    progress01 = Mathf.Clamp01(_phaseBannerElapsed / 1.0f);
                    accent = new Color(0.55f, 0.85f, 1f, 1f);
                    break;

                default:
                    return;
            }

            if (string.IsNullOrEmpty(headline))
                return;

            float w = Mathf.Min(420f, Screen.width * 0.36f);
            float h = progress01 >= 0f ? 56f : 48f;
            Rect box = new Rect((Screen.width - w) * 0.5f, 16f, w, h);

            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPanel(box, accent, topAccent: true);

            GUI.color = accent;
            GUI.Label(new Rect(box.x + 14f, box.y + 6f, box.width - 28f, 22f), headline, _transitionTitleStyle);

            GUI.color = new Color(0.82f, 0.92f, 0.98f, 0.92f);
            GUI.Label(new Rect(box.x + 14f, box.y + 26f, box.width - 28f, 18f), subline, _transitionSubStyle);

            if (progress01 >= 0f)
            {
                Rect track = new Rect(box.x + 18f, box.yMax - 9f, box.width - 36f, 5f);
                GlassUiTheme.DrawGlassBar(track, progress01, accent);
            }

            GUI.color = prev;
        }

        private void UpdatePresentationState()
        {
            float now = Time.unscaledTime;
            float delta = _lastPresentationUpdateTime < 0f
                ? 0f
                : Mathf.Max(0f, now - _lastPresentationUpdateTime);
            _lastPresentationUpdateTime = now;

            MicroRunPhase phase = runController.Phase;
            bool awaitingEncounterArrival =
                phase == MicroRunPhase.Encounter &&
                runController.IsAwaitingEncounterArrival;
            if (!_phaseInitialized)
            {
                _lastPhase = phase;
                _wasAwaitingEncounterArrival = awaitingEncounterArrival;
                _phaseInitialized = true;
            }
            else
            {
                bool phaseChanged = phase != _lastPhase;
                if (phaseChanged)
                    _phaseBannerElapsed = 0f;
                else
                    _phaseBannerElapsed += delta;
                bool finalEncounterActivated =
                    phase == MicroRunPhase.Encounter &&
                    runController.IsRunFinalEncounter &&
                    !awaitingEncounterArrival &&
                    (phaseChanged || _wasAwaitingEncounterArrival);
                if (finalEncounterActivated)
                {
                    _finalPressureIntroRemaining =
                        finalPressureIntroSeconds;
                }

                if (phaseChanged && phase == MicroRunPhase.Complete)
                    _completePanelElapsed = 0f;
                if (phaseChanged && phase == MicroRunPhase.Failed)
                    _completePanelElapsed = 0f;

                _lastPhase = phase;
                _wasAwaitingEncounterArrival = awaitingEncounterArrival;
            }

            _finalPressureIntroRemaining = Mathf.Max(
                0f,
                _finalPressureIntroRemaining - delta);
            _completePanelElapsed = Mathf.Min(
                completePanelFadeSeconds,
                _completePanelElapsed + delta);
        }

        private void DrawEncounterClearedBeat()
        {
            float remaining = runController.EncounterCompletionBeatRemaining;
            float fadeOutSeconds = Mathf.Min(
                0.25f,
                GetCompletionBeatDisplaySeconds() * 0.4f);
            float alpha = remaining > fadeOutSeconds
                ? 1f
                : Mathf.SmoothStep(
                    0f,
                    1f,
                    remaining / Mathf.Max(fadeOutSeconds, 0.01f));
            float width = Mathf.Min(540f, Screen.width - 48f);
            const float height = 112f;
            Rect box = new Rect(
                (Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f,
                width,
                height);

            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GlassUiTheme.DrawGlassPanel(
                box,
                new Color(0.45f, 1f, 0.86f, alpha),
                topAccent: true);
            GUI.color = new Color(0.78f, 1f, 0.92f, alpha);
            bool worldCompleted = runController.IsWorldCompletionBeat;
            string completedWorld = FormatWorldName(
                runController.CurrentWorldId);
            string headline = worldCompleted
                ? completedWorld + " STABİLİZE EDİLDİ"
                : "KARŞILAŞMA TAMAMLANDI";
            string followup = runController.IsComplete
                ? "KOŞU TAMAMLANDI"
                : worldCompleted && runController.HasNextWorldSegment
                    ? FormatWorldName(runController.NextWorldId) +
                      " SİNYALİ YAKALANDI"
                    : "ÖDÜL HAZIR";

            GUI.Label(
                new Rect(box.x + 20f, box.y + 18f, box.width - 40f, 44f),
                headline,
                _beatStyle);
            GUI.color = new Color(0.80f, 0.90f, 1f, alpha);
            GUI.Label(
                new Rect(box.x + 20f, box.y + 64f, box.width - 40f, 24f),
                followup,
                _progressStyle);
            GUI.color = previousColor;
        }

        private void DrawCollapseBeat()
        {
            float alpha = Mathf.Clamp01(
                runController.FailureBeatRemaining /
                Mathf.Max(runController.FailureBeatDuration, 0.01f));
            Color previousColor = GUI.color;
            GUI.color = new Color(0.20f, 0.01f, 0.03f, 0.62f * alpha);
            GUI.DrawTexture(
                new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);

            float width = Mathf.Min(540f, Screen.width - 48f);
            const float height = 112f;
            Rect box = new Rect(
                (Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f,
                width,
                height);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GlassUiTheme.DrawGlassPanel(
                box,
                new Color(1f, 0.35f, 0.42f, alpha),
                topAccent: true);
            GUI.color = new Color(1f, 0.62f, 0.68f, alpha);
            GUI.Label(
                new Rect(box.x + 20f, box.y + 18f, box.width - 40f, 44f),
                "ÇÖKTÜN",
                _beatStyle);
            GUI.color = new Color(1f, 0.82f, 0.84f, alpha);
            GUI.Label(
                new Rect(box.x + 20f, box.y + 64f, box.width - 40f, 24f),
                "DAMLA KİRLENDİ",
                _progressStyle);
            GUI.color = previousColor;
        }

        private void DrawFailedPanel()
        {
            float width = Mathf.Min(620f, Screen.width - 48f);
            const float height = 246f;
            Rect box = new Rect(
                (Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f,
                width,
                height);
            float panelAlpha = Mathf.Clamp01(
                _completePanelElapsed /
                Mathf.Max(completePanelFadeSeconds, 0.01f));
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, panelAlpha);
            GlassUiTheme.DrawGlassPanel(
                box,
                new Color(1f, 0.36f, 0.44f, panelAlpha),
                topAccent: true);

            GUI.color = new Color(1f, 0.42f, 0.50f, panelAlpha);
            GUI.Label(
                new Rect(box.x + 24f, box.y + 24f, box.width - 48f, 54f),
                "RUN FAILED",
                _failureTitle);

            string buildName = buildController != null
                ? GetBuildName(buildController.SelectedBuild)
                : "UNKNOWN";
            GUI.Label(
                new Rect(box.x + 34f, box.y + 96f, box.width - 68f, 100f),
                "CONTAMINATED\n" +
                $"BUILD: {buildName}\n" +
                $"TIME: {FormatTime(runController.ElapsedSeconds)}",
                _failureBody);
            GUI.color = previousColor;
        }


        private void DrawCriticalEdgePulse()
        {
            if (runController == null || PauseMenuOverlay.IsPaused || RunSummaryOverlay.IsSummaryOpen)
                return;

            if (_contaminationSystem == null)
                _contaminationSystem = FindAnyObjectByType<ContaminationSystem>();

            float hitFlash01 = _contaminationSystem != null ? _contaminationSystem.HitFlash01 : 0f;
            ContaminationState state = runController.CurrentContaminationState;
            bool isCorrupted = state == ContaminationState.Corrupted;
            bool isCritical = state == ContaminationState.Critical;

            if (hitFlash01 <= 0.005f && !isCorrupted && !isCritical)
                return;

            EnsureDamageEdgeVignette();
            Color previousColor = GUI.color;

            // 1. Continuous diegetic warning vignette when droplet health is low (Corrupted / Critical)
            if (isCorrupted || isCritical)
            {
                float speed = isCritical ? 9.5f : 4.2f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);
                float vigAlpha = isCritical
                    ? Mathf.Lerp(0.24f, 0.52f, pulse)
                    : Mathf.Lerp(0.08f, 0.18f, pulse);
                GUI.color = isCritical
                    ? new Color(0.95f, 0.08f, 0.10f, vigAlpha)
                    : new Color(0.95f, 0.42f, 0.10f, vigAlpha);
                GUI.DrawTexture(
                    new Rect(0f, 0f, Screen.width, Screen.height),
                    _damageEdgeVignetteTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            // 2. Immediate punchy crimson impact flash around screen edges on damage hit!
            if (hitFlash01 > 0.005f)
            {
                float hitCurve = Mathf.Pow(Mathf.Clamp01(hitFlash01), 0.75f);
                GUI.color = new Color(1f, 0.10f, 0.14f, 0.62f * hitCurve);
                GUI.DrawTexture(
                    new Rect(0f, 0f, Screen.width, Screen.height),
                    _damageEdgeVignetteTex,
                    ScaleMode.StretchToFill,
                    true);

                // Crisp crimson outer impact hairline
                float border = Mathf.Lerp(4f, 16f, hitCurve);
                GUI.color = new Color(1f, 0.22f, 0.18f, 0.42f * hitCurve);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, border), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - border, Screen.width, border), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, border, border, Screen.height - border * 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Screen.width - border, border, border, Screen.height - border * 2f), Texture2D.whiteTexture);
            }

            GUI.color = previousColor;
        }

        private void EnsureDamageEdgeVignette()
        {
            if (_damageEdgeVignetteTex != null)
                return;

            const int size = 128;
            _damageEdgeVignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_DamageEdgeVignette",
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
                    // Rectangular-radial hybrid so screen corners & edges catch the crimson glow cleanly
                    float radial = Mathf.Sqrt(nx * nx + ny * ny);
                    float boxEdge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float edge = Mathf.Clamp01((Mathf.Lerp(radial, boxEdge, 0.45f) - 0.56f) / 0.58f);
                    px[y * size + x] = new Color(1f, 1f, 1f, edge * edge);
                }
            }
            _damageEdgeVignetteTex.SetPixels(px);
            _damageEdgeVignetteTex.Apply(false, true);
        }

        private void OnDestroy()
        {
            if (_damageEdgeVignetteTex != null)
            {
                Destroy(_damageEdgeVignetteTex);
                _damageEdgeVignetteTex = null;
            }
        }

        private void DrawMassStatus()
        {
            if (splitSystem == null || splitSystem.PrimaryController == null)
                return;

            if (PauseMenuOverlay.IsPaused || RunSummaryOverlay.IsSummaryOpen)
                return;

            const float width = 228f;
            const float height = 96f;
            const float margin = 16f;
            Rect box = new Rect(margin, 80f, width, height);

            float purity01 = 1f - Mathf.Clamp01(runController.Contamination01);
            Color purityAccent = runController.CurrentContaminationState switch
            {
                ContaminationState.Critical => new Color(1f, 0.24f, 0.22f, 1f),
                ContaminationState.Corrupted => new Color(1f, 0.56f, 0.18f, 1f),
                ContaminationState.Tainted => new Color(1f, 0.82f, 0.26f, 1f),
                _ => new Color(0.26f, 0.92f, 1f, 1f)
            };

            GlassUiTheme.DrawGlassPanel(box, purityAccent, topAccent: true);

            float totalMass = splitSystem.PrimaryController.CurrentMass;
            if (splitSystem.IsSplit && splitSystem.MirrorController != null)
                totalMass += splitSystem.MirrorController.CurrentMass;

            _massTitle.fontSize = 16;
            GUI.Label(
                new Rect(box.x + 14f, box.y + 8f, 118f, 24f),
                $"KÜTLE  {totalMass:0.0}",
                _massTitle);

            // Compact Split/Merged status pill in top-right of card
            Color formCol = splitSystem.IsSplit
                ? new Color(0.22f, 0.96f, 0.88f, 1f)
                : new Color(0.58f, 0.84f, 1f, 0.92f);
            Rect formPill = new Rect(box.xMax - 88f, box.y + 9f, 76f, 20f);
            GlassUiTheme.DrawGlassPill(formPill, formCol, 0.95f, 0.14f);
            Color prevCol = GUI.color;
            GUI.color = formCol;
            GUI.Label(formPill, splitSystem.IsSplit ? "BÖLÜNMÜŞ" : "BİRLEŞİK", _compactPillStyle ?? _massBody);
            GUI.color = prevCol;

            _massBody.fontSize = 11;
            string purityLabel = runController.CurrentContaminationState switch
            {
                ContaminationState.Critical => "KRİTİK KİRLİLİK!",
                ContaminationState.Corrupted => "KİRLİ · ARIN",
                ContaminationState.Tainted => "HAFİF KİRLİ",
                _ => $"SAFLIK  {Mathf.RoundToInt(purity01 * 100f)}%"
            };
            GUI.color = new Color(purityAccent.r, purityAccent.g, purityAccent.b, 0.95f);
            GUI.Label(
                new Rect(box.x + 14f, box.y + 34f, box.width - 28f, 18f),
                purityLabel,
                _massBody);
            GUI.color = prevCol;

            GlassUiTheme.DrawGlassBar(
                new Rect(box.x + 14f, box.y + 54f, box.width - 28f, 8f),
                purity01,
                purityAccent);

            int rewardCount = rewardController != null ? rewardController.CompletedRewardStepCount : 0;
            GUI.color = new Color(0.76f, 0.88f, 0.96f, 0.88f);
            GUI.Label(
                new Rect(box.x + 14f, box.y + 68f, box.width - 28f, 20f),
                rewardCount > 0 ? $"YÜKSELTMELER  ·  {rewardCount} AKTİF" : "YÜKSELTMELER  ·  HENÜZ YOK",
                _massBody);
            GUI.color = prevCol;
        }

        private string GetRewardSummary()
        {
            if (rewardController == null)
                return "REWARDS · NONE";

            int completedCount = rewardController.CompletedRewardStepCount;
            if (completedCount <= 0)
                return "REWARDS · NONE";

            string first = GetRewardName(
                rewardController.GetRewardForStep(1));
            string second = GetRewardName(
                rewardController.GetRewardForStep(2));

            if (completedCount == 1 || second == null)
                return first != null ? $"REWARD · {first}" : "REWARDS · 1";
            if (completedCount == 2)
                return $"REWARDS · {first} + {second}";

            return $"REWARDS · {first} + {second} +{completedCount - 2}";
        }

        private string GetContaminationSummary()
        {
            switch (runController.CurrentContaminationState)
            {
                case ContaminationState.Tainted:
                    return "TAINTED · SEEK CLEAN WATER";
                case ContaminationState.Corrupted:
                    return "CORRUPTED · RECOVERY PURIFICATION";
                case ContaminationState.Critical:
                    return "CRITICAL · AVOID THE NEXT HIT";
                case ContaminationState.Contaminated:
                    return "CONTAMINATED · RESONANCE LOST";
                default:
                    return "RESONANCE · CLEAN";
            }
        }

        private void DrawObjectivePanel()
        {
            const float width = 390f;
            const float height = 132f;
            const float margin = 16f;

            Rect box = new Rect(
                Screen.width - width - margin,
                margin,
                width,
                height);

            GlassUiTheme.DrawGlassPanel(
                box,
                new Color(0.42f, 0.88f, 1f, 0.85f),
                topAccent: true);

            string title;
            string body;

            switch (runController.Phase)
            {
                case MicroRunPhase.Preparation:
                    title = "BUILD MASS";
                    body =
                        GetWindowStabilityText() + "\n" +
                        $"Harvest +{Mathf.Max(0f, runController.PhaseTargetMass - runController.PhaseStartMass):0.0} mass before resonance.\n" +
                        $"Gained {runController.PhaseMassGain:0.0} · " +
                        $"{runController.PreparationRemaining:0.0}s fallback";
                    break;

                case MicroRunPhase.ArmResonance:
                    title = "ARM THE GLASS";
                    body =
                        GetWindowStabilityText() + "\n" +
                        "Travel to the first anchor, then split and hold the link through the Resonance Node.";
                    break;

                case MicroRunPhase.Encounter:
                    bool worldFinalEncounter =
                        runController.IsCurrentWorldFinalEncounter;
                    bool runFinalEncounter = runController.IsRunFinalEncounter;
                    bool awaitingArrival =
                        runController.IsAwaitingEncounterArrival;
                    if (awaitingArrival)
                    {
                        title = runFinalEncounter
                            ? "REACH FINAL REGION"
                            : worldFinalEncounter
                                ? "REACH WINDOW CORE"
                            : $"REACH REGION {runController.CurrentWorldEncounter}/" +
                              $"{runController.CurrentWorldEncounterCount}";
                        body =
                            GetWindowStabilityText(
                                runController.CurrentWorldEncounter - 1) + "\n" +
                            "Follow the navigation marker to the next unstable region.";
                    }
                    else
                    {
                        if (runFinalEncounter)
                            DrawFinalPressureAccent();
                        title = runFinalEncounter
                            ? "FINAL PRESSURE"
                            : worldFinalEncounter
                                ? "WINDOW PRESSURE"
                            : $"HUNT {runController.CurrentWorldEncounter}/" +
                              $"{runController.CurrentWorldEncounterCount}";
                        body =
                            GetWindowStabilityText(
                                runController.CurrentWorldEncounter - 1) + "\n" +
                            GetEncounterSubtitle(
                                runController.CurrentMovementMode);
                    }
                    break;

                case MicroRunPhase.Recovery:
                    title = "RECOVER MASS";
                    body =
                        GetWindowStabilityText() + "\n" +
                        $"Rebuild +{Mathf.Max(0f, runController.PhaseTargetMass - runController.PhaseStartMass):0.0} mass and purify while you travel " +
                        (runController.IsCurrentWorldComplete &&
                         runController.HasNextWorldSegment
                            ? $"toward {FormatWorldName(runController.NextWorldId)}.\n"
                            : "to the next anchor.\n") +
                        $"Recovered {runController.PhaseMassGain:0.0} · " +
                        $"{runController.RecoveryRemaining:0.0}s fallback";
                    break;

                case MicroRunPhase.Intermission:
                    bool handingOff = runController.IsCurrentWorldComplete &&
                        runController.HasNextWorldSegment;
                    title = handingOff
                        ? "WINDOW STABILIZED"
                        : "RECOVERY COMPLETE";
                    body = GetWindowStabilityText() + "\n" +
                        (handingOff
                            ? $"Entering {FormatWorldName(runController.NextWorldId)} in " +
                              $"{runController.IntermissionRemaining:0.0}s"
                            : $"Next hunt in {runController.IntermissionRemaining:0.0}s");
                    break;

                default:
                    return;
            }

            GUI.Label(
                new Rect(box.x + 16f, box.y + 10f, box.width - 32f, 34f),
                title,
                _objectiveTitle);

            GUI.Label(
                new Rect(box.x + 16f, box.y + 43f, box.width - 32f, 54f),
                body,
                _objectiveBody);

            GUI.Label(
                new Rect(box.x + 16f, box.y + 104f, box.width - 32f, 20f),
                FormatTime(runController.ElapsedSeconds),
                _progressStyle);
        }

        private string GetWindowStabilityText(int completedOverride = -1)
        {
            int completed = completedOverride >= 0
                ? completedOverride
                : GetCompletedEncounterCount();
            int total = Mathf.Max(
                1,
                runController != null
                    ? runController.CurrentWorldEncounterCount
                    : 1);
            return $"WINDOW STABILITY {Mathf.Clamp(completed, 0, total)}/{total}";
        }

        private int GetCompletedEncounterCount()
        {
            return runController != null
                ? runController.CompletedCurrentWorldEncounterCount
                : 0;
        }

        private float GetCompletionBeatDisplaySeconds()
        {
            if (runController != null)
                return Mathf.Max(0.01f, runController.EncounterCompletionBeatDuration);

            return Mathf.Max(0.01f, completionBeatDisplaySeconds);
        }

        private static string GetEncounterSubtitle(
            ArcHunterMovementMode movementMode)
        {
            switch (movementMode)
            {
                case ArcHunterMovementMode.Strafe:
                    return "STRAFE HUNTER\nKeep rotating the link.";
                case ArcHunterMovementMode.WetRoutePressure:
                    return "WET-ROUTE HUNTER\nUse your wet routes.";
                default:
                    return "ARC HUNTER\nEliminate it with the central split link.";
            }
        }

        private void DrawCompletePanel()
        {
            float width = Mathf.Min(620f, Screen.width - 48f);
            const float height = 230f;
            Rect box = new Rect(
                (Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f,
                width,
                height);

            float panelAlpha = Mathf.Clamp01(
                _completePanelElapsed /
                Mathf.Max(completePanelFadeSeconds, 0.01f));
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, panelAlpha);
            GlassUiTheme.DrawGlassPanel(
                box,
                new Color(0.38f, 1f, 0.78f, panelAlpha),
                topAccent: true);

            GUI.color = new Color(0.38f, 1f, 0.78f, panelAlpha);
            GUI.Label(
                new Rect(box.x + 24f, box.y + 24f, box.width - 48f, 54f),
                "RUN COMPLETE",
                _completeTitle);

            string buildName = buildController != null
                ? GetBuildName(buildController.SelectedBuild)
                : "UNKNOWN";
            int completedRunEncounters = ResolveCompletionEncounterTotal(
                runController.EncounterCount,
                runController.CurrentWorldEncounterCount);

            GUI.Label(
                new Rect(box.x + 34f, box.y + 92f, box.width - 68f, 86f),
                $"{FormatWorldName(runController.CurrentWorldId)} STABILIZED\n" +
                $"{completedRunEncounters} / {completedRunEncounters} RESONANCE ANCHORS STABILIZED\n" +
                $"BUILD: {buildName}\n" +
                $"TIME: {FormatTime(runController.ElapsedSeconds)}",
                _completeBody);
            GUI.color = previousColor;
        }

        public static int ResolveCompletionEncounterTotal(
            int runEncounterCount,
            int currentWorldEncounterCount)
        {
            if (runEncounterCount > 0)
                return runEncounterCount;

            return Mathf.Max(1, currentWorldEncounterCount);
        }

        public static string FormatWorldName(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId))
                return "PENCERE";

            switch (worldId.Trim().ToUpperInvariant())
            {
                case "FOGGED_WINDOW":
                    return "BUĞULU PENCERE";
                case "NEON_WINDOW":
                    return "NEON PENCERE";
                case "STORM_WINDOW":
                    return "FIRTINA PENCERESİ";
                default:
                    return worldId.Trim().Replace('_', ' ');
            }
        }

        private void DrawFinalPressureAccent()
        {
            float introAlpha = Mathf.Clamp01(
                _finalPressureIntroRemaining /
                Mathf.Max(finalPressureIntroSeconds, 0.01f));
            float pulse = 0.5f + 0.5f *
                Mathf.Sin(Time.unscaledTime * 8f);

            Color previousColor = GUI.color;
            GUI.color = new Color(
                0.30f,
                0.05f,
                0.14f,
                0.055f + pulse * 0.025f);
            GUI.DrawTexture(
                new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);

            if (introAlpha > 0f)
            {
                GUI.color = new Color(1f, 0.72f, 0.48f, introAlpha);
                GUI.Label(
                    new Rect(
                        0f,
                        Screen.height * 0.18f,
                        Screen.width,
                        64f),
                    "FINAL PRESSURE",
                    _finalIntroStyle);
            }

            GUI.color = previousColor;
        }

        private void EnsureStyles()
        {
            if (_objectiveTitle != null)
                return;

            _objectiveTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _objectiveTitle.normal.textColor = Color.white;

            _objectiveBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _objectiveBody.normal.textColor =
                new Color(0.92f, 0.95f, 1f, 1f);

            _progressStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            _progressStyle.normal.textColor =
                new Color(0.70f, 0.86f, 1f, 1f);

            _completeTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _completeTitle.normal.textColor =
                new Color(0.70f, 1f, 0.90f, 1f);

            _completeBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _completeBody.normal.textColor = Color.white;

            _massTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _massTitle.normal.textColor =
                new Color(0.80f, 0.95f, 1f, 1f);

            _massBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            _massBody.normal.textColor =
                new Color(0.78f, 0.86f, 0.94f, 1f);

            _beatStyle = new GUIStyle(_completeTitle)
            {
                fontSize = 27
            };
            _finalIntroStyle = new GUIStyle(_completeTitle)
            {
                fontSize = 32
            };
            _failureTitle = new GUIStyle(_completeTitle);
            _failureTitle.normal.textColor =
                new Color(1f, 0.62f, 0.68f, 1f);
            _failureBody = new GUIStyle(_completeBody)
            {
                fontSize = 19
            };
            _failureBody.normal.textColor =
                new Color(1f, 0.92f, 0.94f, 1f);
        }

        private void OnValidate()
        {
            completionBeatDisplaySeconds = Mathf.Max(
                0.01f,
                completionBeatDisplaySeconds);
            finalPressureIntroSeconds = Mathf.Max(
                0.01f,
                finalPressureIntroSeconds);
            completePanelFadeSeconds = Mathf.Max(
                0.01f,
                completePanelFadeSeconds);
        }

        private static string GetRewardName(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision:
                    return "EFFICIENT DIVISION";
                case MidRunReward.AbsorbentCore:
                    return "ABSORBENT CORE";
                case MidRunReward.StableLink:
                    return "STABLE LINK";
                case MidRunReward.ConductiveResidue:
                    return "CONDUCTIVE RESIDUE";
                case MidRunReward.GravitationalDrop:
                    return "GRAVITATIONAL DROP";
                case MidRunReward.DenseCore:
                    return "DENSE CORE";
                case MidRunReward.HighCohesion:
                    return "HIGH COHESION";
                case MidRunReward.ElasticMembrane:
                    return "ELASTIC MEMBRANE";
                case MidRunReward.SlowEvaporation:
                    return "SLOW EVAPORATION";
                case MidRunReward.PurifyingResonance:
                    return "PURIFYING RESONANCE";
                case MidRunReward.HydroSnap:
                    return "HYDRO-SNAP";
                case MidRunReward.ArcSpill:
                    return "ARC SPILL";
                case MidRunReward.TidalRecoil:
                    return "TIDAL RECOIL";
                default:
                    return null;
            }
        }

        private static string FormatTime(float seconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int minutes = totalSeconds / 60;
            int remainingSeconds = totalSeconds % 60;
            return $"{minutes:00}:{remainingSeconds:00}";
        }

        private static string GetBuildName(MicroBuildChoice choice)
        {
            switch (choice)
            {
                case MicroBuildChoice.ConductiveFocus:
                    return "CONDUCTIVE FOCUS";
                case MicroBuildChoice.BroadArc:
                    return "BROAD ARC";
                case MicroBuildChoice.Capacitor:
                    return "CAPACITOR";
                default:
                    return "NONE";
            }
        }
    }
}
