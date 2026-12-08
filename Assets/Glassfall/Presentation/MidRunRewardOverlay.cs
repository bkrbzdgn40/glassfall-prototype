using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Rewards;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class MidRunRewardOverlay : MonoBehaviour
    {
        private static MidRunRewardOverlay _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static bool IsOpen => _instance != null && _instance.isActiveAndEnabled && _instance.IsRewardModalVisible();

        [SerializeField] private MicroRunController runController;
        [SerializeField] private MidRunRewardController rewardController;
        [SerializeField] private MicroBuildChoiceController buildController;

        private GUIStyle _headerStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _rerollButtonStyle;

        [Header("Reward Presentation")]
        [Min(0.01f)]
        [SerializeField] private float entryFadeSeconds = 0.28f;

        private float _entryElapsed;
        private bool _wasVisible;
        private float _lastPresentationUpdateTime = -1f;
        private float _lastDeltaTime = 0.016f;
        private float _hover0;
        private float _hover1;
        private float _hover2;
        private int _cachedRerollCount = -1;
        private string _cachedRerollLabel = string.Empty;

        public void Configure(
            MicroRunController run,
            MidRunRewardController rewards)
        {
            runController = run;
            rewardController = rewards;
        }

        public void ConfigurePresentation(float fadeSeconds = 0.22f)
        {
            entryFadeSeconds = Mathf.Max(0.01f, fadeSeconds);
        }

        private void Awake()
        {
            _instance = this;
            if (runController == null)
                runController = GetComponent<MicroRunController>();
            if (rewardController == null)
                rewardController =
                    GetComponent<MidRunRewardController>();
            if (rewardController == null)
                rewardController =
                    FindAnyObjectByType<MidRunRewardController>();
            if (buildController == null)
                buildController =
                    FindAnyObjectByType<MicroBuildChoiceController>();
        }

        private void OnEnable()
        {
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private bool IsRewardModalVisible()
        {
            return !PauseMenuOverlay.IsPaused &&
                   !MetaSkillTreeOverlay.IsOpen &&
                   !LiquidFormOverlay.IsOpen &&
                   !WorldSelectOverlay.IsOpen &&
                   !WorldIntroCinematicDirector.IsIntroActive &&
                   !MainMenuCanvasController.IsMenuOpen &&
                   !MainMenuOverlay.IsMenuOpen &&
                   !RunSummaryOverlay.IsSummaryOpen &&
                   runController != null &&
                   rewardController != null &&
                   runController.Phase == MicroRunPhase.RewardChoice &&
                   rewardController.IsChoosing;
        }

        private void OnGUI()
        {
            if (PauseMenuOverlay.IsPaused ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                WorldSelectOverlay.IsOpen ||
                WorldIntroCinematicDirector.IsIntroActive ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen ||
                RunSummaryOverlay.IsSummaryOpen)
            {
                return;
            }

            bool visible = runController != null &&
                rewardController != null &&
                runController.Phase == MicroRunPhase.RewardChoice &&
                rewardController.IsChoosing;
            if (!visible)
            {
                _entryElapsed = 0f;
                _wasVisible = false;
                _lastPresentationUpdateTime = -1f;
                return;
            }

            if (!_wasVisible)
            {
                _entryElapsed = 0f;
                _hover0 = 0f;
                _hover1 = 0f;
                _hover2 = 0f;
                _wasVisible = true;
            }

            float now = Time.unscaledTime;
            float delta = _lastPresentationUpdateTime < 0f
                ? 0.016f
                : Mathf.Clamp(now - _lastPresentationUpdateTime, 0f, 0.05f);
            _lastPresentationUpdateTime = now;
            _lastDeltaTime = delta;
            _entryElapsed += delta;

            if (runController == null ||
                rewardController == null ||
                runController.Phase != MicroRunPhase.RewardChoice ||
                !rewardController.IsChoosing)
            {
                return;
            }

            EnsureStyles();
            GUI.depth = -100;
            float entryAlpha = Mathf.Clamp01(
                _entryElapsed / Mathf.Max(entryFadeSeconds, 0.01f));
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, entryAlpha);
            DrawRewardChoice(rewardController.ActiveRewardStep);
            GUI.color = previousColor;
        }

        private void DrawRewardChoice(int rewardStep)
        {
            Color previousColor = GUI.color;
            float entryAlpha = Mathf.Clamp01(
                _entryElapsed / Mathf.Max(entryFadeSeconds, 0.01f));
            GUI.color = new Color(0f, 0f, 0f, 0.58f * entryAlpha);
            GUI.DrawTexture(
                new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);
            GUI.color = previousColor;

            float availableWidth = Mathf.Max(300f, Screen.width - 36f);
            float totalWidth = Mathf.Min(1120f, availableWidth);
            const float gap = 20f;
            float cardWidth = (totalWidth - gap * 2f) / 3f;
            bool hasRerolls = rewardController.RemainingRerolls > 0;
            float bottomReserve = hasRerolls ? 74f : 24f;
            float maxCardH = Mathf.Max(260f, Screen.height - 92f - bottomReserve);
            float cardHeight = Mathf.Min(maxCardH, Mathf.Clamp(Screen.height * 0.52f, 320f, 404f));

            float left = (Screen.width - totalWidth) * 0.5f;
            float blockHeight = 70f + cardHeight + (hasRerolls ? 54f : 0f);
            float top = Mathf.Max(18f, (Screen.height - blockHeight) * 0.5f);

            GUI.Label(
                new Rect(left, top + 12f, totalWidth, 44f),
                $"YÜKSELTME SEÇ  ·  ADIM {rewardStep}",
                _headerStyle);

            float cardsTop = top + 70f;

            MidRunReward first = rewardController.GetActiveChoice(0);
            MidRunReward second = rewardController.GetActiveChoice(1);
            MidRunReward third = rewardController.GetActiveChoice(2);

            DrawPrismRewardCard(
                new Rect(left, cardsTop, cardWidth, cardHeight),
                first,
                "1",
                0f,
                ref _hover0);

            DrawPrismRewardCard(
                new Rect(left + cardWidth + gap, cardsTop, cardWidth, cardHeight),
                second,
                "2",
                0.07f,
                ref _hover1);

            DrawPrismRewardCard(
                new Rect(left + (cardWidth + gap) * 2f, cardsTop, cardWidth, cardHeight),
                third,
                "3",
                0.14f,
                ref _hover2);

            if (rewardController.RemainingRerolls > 0)
            {
                int rerolls = rewardController.RemainingRerolls;
                if (rerolls != _cachedRerollCount)
                {
                    _cachedRerollCount = rerolls;
                    _cachedRerollLabel = $"↻ KARTLARI YENİLE ({rerolls})  [R]";
                }

                const float rerollW = 300f;
                const float rerollH = 38f;
                float rerollY = Mathf.Min(cardsTop + cardHeight + 16f, Screen.height - rerollH - 12f);
                Rect rerollRect = new Rect((Screen.width - rerollW) * 0.5f, rerollY, rerollW, rerollH);
                Color goldAccent = GlassUiTheme.ChampagneGold;

                if (GlassUiTheme.DrawPrismButton(
                        rerollRect,
                        _cachedRerollLabel,
                        goldAccent,
                        _rerollButtonStyle,
                        entryAlpha,
                        highlighted: true,
                        controlKey: "Reward_Reroll"))
                {
                    if (rewardController.TryRerollActiveChoices())
                    {
                        GlassfallAudioDirector.PlayCardSelect();
                        _hover0 = 0f;
                        _hover1 = 0f;
                        _hover2 = 0f;
                    }
                }
                GUI.color = previousColor;
            }

            GlassUiTheme.DrawActiveWaterSplashes();
        }

        private void DrawPrismRewardCard(
            Rect rect,
            MidRunReward reward,
            string key,
            float staggerDelay,
            ref float hoverState)
        {
            MicroBuildChoice selectedBuild = buildController != null
                ? buildController.SelectedBuild
                : MicroBuildChoice.None;
            bool isSynergy = IsSynergyWithBuild(reward, selectedBuild);
            bool isSignature = IsSignatureBehaviorReward(reward);
            string badge = isSynergy
                ? "★ BUILD SİNERJİSİ"
                : isSignature
                    ? "★ İMZA"
                    : GetCategoryLabel(reward);

            GlassCardSpec spec = new GlassCardSpec(
                $"[{key}]",
                badge,
                isSynergy || isSignature,
                GetTitle(reward),
                GetEffect(reward),
                GetDetail(reward),
                GetAccent(reward),
                GetIcon(reward));

            float progress = Mathf.Clamp01(
                (_entryElapsed - staggerDelay) / Mathf.Max(entryFadeSeconds, 0.05f));

            if (GlassCardRenderer.DrawPrismCard(
                    rect,
                    in spec,
                    progress,
                    ref hoverState,
                    _lastDeltaTime))
            {
                rewardController.TryChoose(reward);
            }
        }

        private void EnsureStyles()
        {
            if (_headerStyle != null)
                return;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _headerStyle.normal.textColor = Color.white;

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter
            };
            _hintStyle.normal.textColor =
                new Color(0.82f, 0.90f, 1f, 0.92f);

            _rerollButtonStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _rerollButtonStyle.normal.textColor = Color.white;
        }

        private static bool IsSignatureBehaviorReward(MidRunReward reward)
        {
            return reward == MidRunReward.HydroSnap ||
                   reward == MidRunReward.ArcSpill ||
                   reward == MidRunReward.TidalRecoil;
        }

        private static bool IsSynergyWithBuild(
            MidRunReward reward,
            MicroBuildChoice build)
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

        private static GlassCardIconKind GetIcon(MidRunReward reward)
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

        private void OnValidate()
        {
            entryFadeSeconds = Mathf.Max(0.01f, entryFadeSeconds);
        }

        private static string GetTitle(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision:
                    return "VERİMLİ BÖLÜNME";
                case MidRunReward.AbsorbentCore:
                    return "EMİCİ ÇEKİRDEK";
                case MidRunReward.StableLink:
                    return "KARARLI BAĞ";
                case MidRunReward.ConductiveResidue:
                    return "İLETKEN KALINTI";
                case MidRunReward.GravitationalDrop:
                    return "ÇEKİM DAMLASI";
                case MidRunReward.DenseCore:
                    return "YOĞUN ÇEKİRDEK";
                case MidRunReward.HighCohesion:
                    return "YÜKSEK KOHEZYON";
                case MidRunReward.ElasticMembrane:
                    return "ELASTİK ZAR";
                case MidRunReward.SlowEvaporation:
                    return "YAVAŞ BUHARLAŞMA";
                case MidRunReward.PurifyingResonance:
                    return "ARINDIRICI REZONANS";
                case MidRunReward.HydroSnap:
                    return "HİDRO-ÇARPIŞMA";
                case MidRunReward.ArcSpill:
                    return "ARK SIÇRAMASI";
                case MidRunReward.TidalRecoil:
                    return "GELGİT TEPKİMESİ";
                default:
                    return "TEKLİF YOK";
            }
        }

        private static string GetEffect(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision:
                    return "Bölünme maliyeti\n%10  →  %7";
                case MidRunReward.AbsorbentCore:
                    return "Birleşik toplama\n%100  →  %125";
                case MidRunReward.StableLink:
                    return "Daha uzun merkez\nbağ hasar segmenti";
                case MidRunReward.ConductiveResidue:
                    return "Islak iletkenlik\ndaha erken başlar";
                case MidRunReward.GravitationalDrop:
                    return "Birleşik çekim\nyarıçapı +%35";
                case MidRunReward.DenseCore:
                    return "Birleşik çarpışma\nitmesi +%25";
                case MidRunReward.HighCohesion:
                    return "Birleşik kütle\nkaybı -%25";
                case MidRunReward.ElasticMembrane:
                    return "Kararlı bağ menzili\n+%20";
                case MidRunReward.SlowEvaporation:
                    return "Islak iz kuruma\nhızı -%25";
                case MidRunReward.PurifyingResonance:
                    return "Toparlanma arınması\n+%15";
                case MidRunReward.HydroSnap:
                    return "Snap-Merge şok dalgası\n+%45 alan ve itme";
                case MidRunReward.ArcSpill:
                    return "Islak bağ vuruşları\n%45 ark sıçratır";
                case MidRunReward.TidalRecoil:
                    return "Her bölünme çevresel\nsu şoku yayar";
                default:
                    return "Uygun yükseltme yok.";
            }
        }

        private static string GetDetail(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision:
                    return "Bölünmüş forma geçerken daha fazla kütle koru.";
                case MidRunReward.AbsorbentCore:
                    return "Birleşik haldeyken nötr damlaları daha verimli topla.";
                case MidRunReward.StableLink:
                    return "Merkez kesme alanını genişleterek tutarlı hasar ver.";
                case MidRunReward.ConductiveResidue:
                    return "Islak bağ çok daha erken devreye girer; İletken Odak ile hızla tam güce ulaşır.";
                case MidRunReward.GravitationalDrop:
                    return "Birleşik formda çevredeki nötr damlaları uzaktan çek.";
                case MidRunReward.DenseCore:
                    return "Bölünmeden önce düşmanları daha güçlü şekilde it.";
                case MidRunReward.HighCohesion:
                    return "Düşman baskısı altında birleşik kütleni daha iyi koru.";
                case MidRunReward.ElasticMembrane:
                    return "Daha geniş mesafe aralığında tam bağ verimini koru.";
                case MidRunReward.SlowEvaporation:
                    return "Hazırladığın ıslak rotalar daha uzun süre iletken kalır.";
                case MidRunReward.PurifyingResonance:
                    return "Toparlanma aşamalarında daha fazla kirlilik temizle.";
                case MidRunReward.HydroSnap:
                    return "Ana ve Ayna damlayı hızla birleştirip yakındaki tehditleri patlat.";
                case MidRunReward.ArcSpill:
                    return "Birden fazla düşmanı ıslatıp iletken elektrik arkını zincirle.";
                case MidRunReward.TidalRecoil:
                    return "Her bölünmede yakındaki düşmanları it ve taze su sıçrat.";
                default:
                    return string.Empty;
            }
        }

        private static string GetCategoryLabel(MidRunReward reward)
        {
            switch (MidRunRewardRules.GetCategory(reward))
            {
                case MidRunRewardCategory.LinkSplit:
                    return "BAĞ / BÖLÜNME";
                case MidRunRewardCategory.MergedMass:
                    return "BİRLEŞİK / KÜTLE";
                case MidRunRewardCategory.WetnessConductivity:
                    return "ISLAKLIK / İLETİM";
                case MidRunRewardCategory.RecoveryResonance:
                    return "ARINMA / REZONANS";
                default:
                    return "";
            }
        }

        private static Color GetAccent(MidRunReward reward)
        {
            switch (reward)
            {
                case MidRunReward.EfficientDivision:
                    return new Color(0.72f, 0.92f, 1f, 1f);
                case MidRunReward.AbsorbentCore:
                    return new Color(0.35f, 1f, 0.68f, 1f);
                case MidRunReward.StableLink:
                    return new Color(0.42f, 0.78f, 1f, 1f);
                case MidRunReward.ConductiveResidue:
                    return new Color(0.20f, 1f, 0.90f, 1f);
                case MidRunReward.GravitationalDrop:
                    return new Color(0.42f, 0.96f, 0.72f, 1f);
                case MidRunReward.DenseCore:
                    return new Color(1f, 0.72f, 0.34f, 1f);
                case MidRunReward.HighCohesion:
                    return new Color(0.96f, 0.58f, 0.78f, 1f);
                case MidRunReward.ElasticMembrane:
                    return new Color(0.54f, 0.78f, 1f, 1f);
                case MidRunReward.SlowEvaporation:
                    return new Color(0.30f, 0.90f, 1f, 1f);
                case MidRunReward.PurifyingResonance:
                    return new Color(0.78f, 0.90f, 1f, 1f);
                case MidRunReward.HydroSnap:
                    return new Color(0.32f, 0.95f, 1f, 1f);
                case MidRunReward.ArcSpill:
                    return new Color(0.28f, 1f, 0.82f, 1f);
                case MidRunReward.TidalRecoil:
                    return new Color(0.62f, 0.78f, 1f, 1f);
                default:
                    return Color.white;
            }
        }
    }
}
