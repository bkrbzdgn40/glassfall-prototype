using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Rewards;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class MicroBuildChoiceOverlay : MonoBehaviour
    {
        private static MicroBuildChoiceOverlay _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static bool IsChoiceOpen =>
            _instance != null &&
            _instance.isActiveAndEnabled &&
            _instance.controller != null &&
            !_instance.controller.HasChoice &&
            !MainMenuCanvasController.IsMenuOpen &&
            !MainMenuOverlay.IsMenuOpen &&
            !WorldSelectOverlay.IsOpen &&
            !WorldIntroCinematicDirector.IsIntroActive;

        [SerializeField] private MicroBuildChoiceController controller;

        private MicroRunController _runController;
        private MidRunRewardController _rewardController;

        [Min(0.5f)]
        [SerializeField] private float selectionFeedbackSeconds = 2.5f;

        private GUIStyle _headerStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _feedbackStyle;
        private GUIStyle _statusTitleStyle;
        private GUIStyle _statusBodyStyle;
        private GUIStyle _liquidPillStyle;
        private LiquidFormId _cachedLiquidForm = (LiquidFormId)(-1);
        private string _cachedLiquidPillLabel = string.Empty;

        private float _choiceElapsed;
        private float _lastGuiTime = -1f;
        private float _hover0;
        private float _hover1;
        private float _hover2;

        public void Configure(MicroBuildChoiceController source)
        {
            controller = source;
        }

        private void Awake()
        {
            _instance = this;
            if (controller == null)
                controller = GetComponent<MicroBuildChoiceController>();
            _runController = GetComponent<MicroRunController>() ?? FindAnyObjectByType<MicroRunController>();
            _rewardController = GetComponent<MidRunRewardController>() ?? FindAnyObjectByType<MidRunRewardController>();
            PauseMenuOverlay.EnsureInstalled(controller);
            RunSummaryOverlay.EnsureInstalled(controller);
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

        private void OnGUI()
        {
            if (controller == null)
                return;

            if (MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen ||
                PauseMenuOverlay.IsPaused ||
                LiquidFormOverlay.IsOpen ||
                MetaSkillTreeOverlay.IsOpen ||
                StormPactOverlay.IsOpen ||
                WorldSelectOverlay.IsOpen ||
                WorldIntroCinematicDirector.IsIntroActive ||
                LinkMorphChoiceOverlay.IsOpen)
            {
                _choiceElapsed = 0f;
                _lastGuiTime = -1f;
                return;
            }

            EnsureStyles();

            if (!controller.HasChoice)
            {
                GUI.depth = -100;
                DrawChoiceOverlay();
                return;
            }

            // Active build & collected upgrades are now shown cleanly inside the ESC Pause Menu
            // so gameplay stays uncluttered and immersive.
        }

        private void DrawChoiceOverlay()
        {
            float now = Time.unscaledTime;
            float dt = _lastGuiTime < 0f ? 0.016f : Mathf.Clamp(now - _lastGuiTime, 0f, 0.05f);
            _lastGuiTime = now;
            _choiceElapsed += dt;

            // Subtle atmospheric dark glass veil
            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.03f, 0.06f, 0.56f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;

            const float sideMargin = 36f;
            const float cardGap = 20f;
            const float headerHeight = 148f;
            const float footerHeight = 44f;

            float availableWidth = Mathf.Max(
                300f,
                Screen.width - sideMargin * 2f);

            float totalWidth = Mathf.Min(1120f, availableWidth);
            float cardWidth = (totalWidth - cardGap * 2f) / 3f;

            float desiredCardHeight = Mathf.Clamp(
                Screen.height * 0.46f,
                320f,
                384f);

            float totalHeight =
                headerHeight + desiredCardHeight + footerHeight;

            float left = (Screen.width - totalWidth) * 0.5f;
            float top = (Screen.height - totalHeight) * 0.5f;

            GUI.Label(
                new Rect(left, top + 6f, totalWidth, 38f),
                "BAĞ FORMU & REZONANSINI SEÇ",
                _headerStyle);

            // Row 1: 4 unusual Link Morphs (click to pick before locking Resonance!)
            LinkMorphController morphCtrl = _runController != null ? _runController.LinkMorphController : null;
            if (morphCtrl == null)
                morphCtrl = FindAnyObjectByType<LinkMorphController>();
            LinkMorphId activeMorph = morphCtrl != null ? morphCtrl.PrimaryMorph : LinkMorphId.TriPrismAnchor;

            if (_liquidPillStyle == null)
            {
                _liquidPillStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _liquidPillStyle.normal.textColor = Color.white;
            }

            LinkMorphSpec[] morphSpecs = LinkMorphRules.GetAllSpecs();
            float morphGap = 12f;
            float morphBtnW = (totalWidth - morphGap * (morphSpecs.Length - 1)) / morphSpecs.Length;
            float morphRowY = top + 52f;
            for (int m = 0; m < morphSpecs.Length; m++)
            {
                LinkMorphSpec ms = morphSpecs[m];
                bool selected = ms.Id == activeMorph;
                Rect mRect = new Rect(left + m * (morphBtnW + morphGap), morphRowY, morphBtnW, 42f);
                string mLabel = $"{ms.BadgeSymbol} {ms.DisplayNameTr}";
                if (GlassUiTheme.DrawPrismButton(
                    mRect,
                    mLabel,
                    selected ? ms.AccentColor : new Color(0.45f, 0.65f, 0.80f, 0.85f),
                    _liquidPillStyle,
                    0.98f,
                    highlighted: selected,
                    controlKey: $"BuildChoice_Morph_{ms.Id}"))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    morphCtrl?.SelectPrimaryMorph(ms.Id);
                    activeMorph = ms.Id;
                }
            }

            LinkMorphSpec activeMorphSpec = LinkMorphRules.GetSpec(activeMorph);
            bool prevWrap = _hintStyle.wordWrap;
            _hintStyle.wordWrap = true;
            GUI.color = new Color(activeMorphSpec.AccentColor.r, activeMorphSpec.AccentColor.g, activeMorphSpec.AccentColor.b, 0.95f);
            GUI.Label(
                new Rect(left, morphRowY + 44f, totalWidth, 34f),
                $"{activeMorphSpec.BadgeSymbol} {activeMorphSpec.DisplayNameTr}: {activeMorphSpec.DetailTr}",
                _hintStyle);
            _hintStyle.wordWrap = prevWrap;
            GUI.color = Color.white;

            // Top-right quick Liquid Form badge & switcher before locking in Build

            LiquidFormId activeForm = MetaProgressionStore.SelectedLiquidForm;
            if (activeForm != _cachedLiquidForm)
            {
                _cachedLiquidForm = activeForm;
                _cachedLiquidPillLabel = $"💧 {LiquidFormRules.GetSpec(activeForm).DisplayNameTr}  ·  DEĞİŞTİR";
            }

            const float formBtnW = 248f;
            Rect formBtnRect = new Rect(Screen.width - formBtnW - 22f, 18f, formBtnW, 36f);
            Color formAccent = LiquidFormRules.GetSpec(activeForm).AccentColor;
            if (GlassUiTheme.DrawPrismButton(formBtnRect, _cachedLiquidPillLabel, formAccent, _liquidPillStyle, 0.96f, controlKey: "BuildChoice_LiquidForm"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                LiquidFormOverlay.Open(showNextRunNotice: false);
            }

            float cardsTop = top + headerHeight;

            GlassCardSpec card1 = new GlassCardSpec(
                "[1]",
                "ISLAK DALGA",
                isSynergyBadge: false,
                "İLETKEN ODAK",
                "2.4x Islak Bağ Gücü\nErken İletkenlik",
                "Cama ıslak rotalar çiz ve sırılsıklam tehditleri erit.",
                new Color(0.18f, 1f, 0.86f, 1f),
                GlassCardIconKind.ConductiveArc);

            GlassCardSpec card2 = new GlassCardSpec(
                "[2]",
                "GENİŞ SÜPÜRME",
                isSynergyBadge: false,
                "GENİŞ ARK",
                "Genişletilmiş Kesme Halesi\n+%15 Boss Patlama Hasarı",
                "Kıvılcım böceklerini ve avcıları geniş bağla temizle.",
                new Color(0.35f, 0.78f, 1f, 1f),
                GlassCardIconKind.BroadBeam);

            GlassCardSpec card3 = new GlassCardSpec(
                "[3]",
                "AŞIRI YÜK",
                isSynergyBadge: false,
                "KAPASİTÖR",
                "1.6x DPS'e Kadar Şarj\nSnap-Merge Şok Deşarjı",
                "Bölünmüş kalarak bağı altın lazere dönüştür ve şokla boşalt.",
                new Color(1f, 0.82f, 0.28f, 1f),
                GlassCardIconKind.CapacitorCore);

            if (GlassCardRenderer.DrawPrismCard(
                    new Rect(left, cardsTop, cardWidth, desiredCardHeight),
                    in card1,
                    Mathf.Clamp01(_choiceElapsed / 0.28f),
                    ref _hover0,
                    dt))
            {
                controller.TryChoose(MicroBuildChoice.ConductiveFocus);
            }

            if (GlassCardRenderer.DrawPrismCard(
                    new Rect(left + cardWidth + cardGap, cardsTop, cardWidth, desiredCardHeight),
                    in card2,
                    Mathf.Clamp01((_choiceElapsed - 0.07f) / 0.28f),
                    ref _hover1,
                    dt))
            {
                controller.TryChoose(MicroBuildChoice.BroadArc);
            }

            if (GlassCardRenderer.DrawPrismCard(
                    new Rect(left + (cardWidth + cardGap) * 2f, cardsTop, cardWidth, desiredCardHeight),
                    in card3,
                    Mathf.Clamp01((_choiceElapsed - 0.14f) / 0.28f),
                    ref _hover2,
                    dt))
            {
                controller.TryChoose(MicroBuildChoice.Capacitor);
            }

            GlassUiTheme.DrawActiveWaterSplashes();
        }

        private void DrawPersistentBuildStatus()
        {
            if (PauseMenuOverlay.IsPaused || RunSummaryOverlay.IsSummaryOpen)
                return;

            const float width = 228f;
            const float height = 56f;
            const float margin = 16f;

            Rect box = new Rect(
                margin,
                margin,
                width,
                height);

            MicroBuildChoice build = controller.SelectedBuild;
            Color accent = GetBuildAccent(build);
            string status = GetBuildStatus(build, controller.Combat);

            GlassUiTheme.DrawGlassPanel(box, accent, topAccent: true);

            _statusTitleStyle.fontSize = 14;
            _statusTitleStyle.normal.textColor = accent;
            GUI.Label(
                new Rect(
                    box.x + 14f,
                    box.y + 7f,
                    box.width - 28f,
                    20f),
                GetBuildName(build),
                _statusTitleStyle);

            _statusBodyStyle.fontSize = 11;
            GUI.Label(
                new Rect(
                    box.x + 14f,
                    box.y + 26f,
                    box.width - 28f,
                    18f),
                status,
                _statusBodyStyle);

            if (build == MicroBuildChoice.Capacitor)
            {
                GlassUiTheme.DrawGlassBar(
                    new Rect(
                        box.x + 14f,
                        box.y + box.height - 10f,
                        box.width - 28f,
                        5f),
                    controller.Combat != null
                        ? controller.Combat.CapacitorCharge01
                        : 0f,
                    accent);
            }
        }

        private static string GetBuildStatus(
            MicroBuildChoice build,
            SplitLinkCombat combat)
        {
            switch (build)
            {
                case MicroBuildChoice.ConductiveFocus:
                {
                    float conductivity =
                        combat != null ? combat.Conductivity01 : 0f;
                    return conductivity > 0.01f
                        ? $"HEDEF İLETKENLİĞİ  %{conductivity * 100f:0}"
                        : "ISLAK HEDEF ARA";
                }

                case MicroBuildChoice.BroadArc:
                    return "GENİŞ HASAR BANDI AKTİF";

                case MicroBuildChoice.Capacitor:
                {
                    float charge =
                        combat != null ? combat.CapacitorCharge01 : 0f;
                    return $"BAĞ ŞARJI  %{charge * 100f:0}";
                }

                default:
                    return string.Empty;
            }
        }

        private static void DrawCapacitorBar(
            Rect rect,
            float charge01,
            Color accent)
        {
            Color previousColor = GUI.color;

            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            float fill = Mathf.Clamp01(charge01);
            GUI.color = accent;
            GUI.DrawTexture(
                new Rect(
                    rect.x,
                    rect.y,
                    rect.width * fill,
                    rect.height),
                Texture2D.whiteTexture);

            GUI.color = previousColor;
        }

        private void DrawSelectionFeedback()
        {
            float width = Mathf.Min(620f, Screen.width - 40f);

            Rect feedbackBox = new Rect(
                (Screen.width - width) * 0.5f,
                20f,
                width,
                62f);
            GlassUiTheme.DrawGlassPanel(
                feedbackBox,
                GetBuildAccent(controller.SelectedBuild),
                topAccent: true);

            GUI.Label(
                new Rect(
                    (Screen.width - width) * 0.5f + 18f,
                    28f,
                    width - 36f,
                    46f),
                "BUILD: " + GetBuildName(controller.SelectedBuild),
                _feedbackStyle);
        }

        private void EnsureStyles()
        {
            if (_headerStyle != null)
                return;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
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
                new Color(0.82f, 0.92f, 1f, 0.92f);

            _feedbackStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 25,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _feedbackStyle.normal.textColor = Color.white;

            _statusTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _statusBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft
            };
            _statusBodyStyle.normal.textColor =
                new Color(0.92f, 0.95f, 1f, 1f);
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
                    return Color.white;
            }
        }

        private static string GetBuildName(MicroBuildChoice choice)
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
                    return "YOK";
            }
        }

        private void OnValidate()
        {
            selectionFeedbackSeconds =
                Mathf.Max(0.5f, selectionFeedbackSeconds);
        }
    }
}
