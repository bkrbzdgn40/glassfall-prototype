using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Frosted-glass 2-door glass route selection modal shown between regular
    /// encounters after mid-run reward selection ([1] / [2] or mouse click).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BranchRoomChoiceOverlay : MonoBehaviour
    {
        private static BranchRoomChoiceOverlay _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static bool IsOpen => _instance != null && _instance.isActiveAndEnabled && _instance.IsVisible();

        private MicroRunController _runController;
        private float _revealProgress;
        private readonly float[] _cardHovers = new float[2];
        private bool _wasChoosing;
        private int _openedFrame = -1;
        private int _cachedNextEncounter = -1;
        private string _cachedHeader = string.Empty;

        private GUIStyle _overlineStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;

        public static BranchRoomChoiceOverlay EnsureInstalled(MicroRunController run)
        {
            BranchRoomChoiceOverlay existing = run != null
                ? run.GetComponent<BranchRoomChoiceOverlay>()
                : FindAnyObjectByType<BranchRoomChoiceOverlay>();
            if (existing == null)
            {
                GameObject host = run != null ? run.gameObject : new GameObject("GlassfallBranchRoomOverlay");
                existing = host.AddComponent<BranchRoomChoiceOverlay>();
            }
            existing._runController = run;
            _instance = existing;
            return existing;
        }

        private void Awake()
        {
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            bool visible = IsVisible();
            if (!visible)
            {
                _wasChoosing = false;
                _openedFrame = -1;
                _revealProgress = 0f;
                return;
            }

            if (!_wasChoosing)
            {
                _wasChoosing = true;
                _openedFrame = Time.frameCount;
                _revealProgress = 0f;
                _cardHovers[0] = 0f;
                _cardHovers[1] = 0f;
            }

            _revealProgress = Mathf.MoveTowards(_revealProgress, 1f, Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f) * 3.8f);

            // Prevent reward-choice [1]/[2] keypress from carrying over into an accidental instant room pick.
            if (Time.frameCount <= _openedFrame || _revealProgress < 0.12f)
                return;

            if (Keyboard.current == null)
                return;

            if (Keyboard.current.digit1Key.wasPressedThisFrame ||
                Keyboard.current.numpad1Key.wasPressedThisFrame)
            {
                SelectRoom(_runController.ActiveRoomOptionA);
            }
            else if (Keyboard.current.digit2Key.wasPressedThisFrame ||
                     Keyboard.current.numpad2Key.wasPressedThisFrame)
            {
                SelectRoom(_runController.ActiveRoomOptionB);
            }
        }

        private bool IsVisible()
        {
            return _runController != null &&
                   _runController.IsChoosingNextRoom &&
                   !PauseMenuOverlay.IsPaused &&
                   !MetaSkillTreeOverlay.IsOpen &&
                   !LiquidFormOverlay.IsOpen &&
                   !MainMenuCanvasController.IsMenuOpen &&
                   !MainMenuOverlay.IsMenuOpen &&
                   !RunSummaryOverlay.IsSummaryOpen;
        }

        private void SelectRoom(BranchRoomType chosen)
        {
            if (_runController != null && _runController.TryChooseNextRoom(chosen))
                GlassfallAudioDirector.PlayCardSelect();
        }

        private void OnGUI()
        {
            if (!IsVisible())
                return;

            EnsureStyles();
            GUI.depth = -120;
            Color prev = GUI.color;

            float sw = Screen.width;
            float sh = Screen.height;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            float alpha = Mathf.Clamp01(_revealProgress * 1.4f);

            // Frosted midnight glass backdrop
            GUI.color = new Color(0.008f, 0.022f, 0.048f, 0.78f * alpha);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            int nextEnc = Mathf.Clamp(_runController.CurrentEncounter + 1, 1, Mathf.Max(1, _runController.EncounterCount));
            if (nextEnc != _cachedNextEncounter)
            {
                _cachedNextEncounter = nextEnc;
                _cachedHeader = $"SONRAKİ CAM ROTASINI SEÇ  ·  KARŞILAŞMA {nextEnc}";
            }

            float cardW = Mathf.Clamp(sw * 0.28f, 278f, 342f);
            float cardH = Mathf.Clamp(sh * 0.56f, 352f, 412f);
            float gap = Mathf.Clamp(sw * 0.032f, 24f, 44f);
            float totalW = cardW * 2f + gap;
            float startX = (sw - totalW) * 0.5f;
            float cardsY = Mathf.Clamp((sh - cardH) * 0.54f, 128f, sh - cardH - 42f);

            // Header block
            float headerY = Mathf.Max(26f, cardsY - 76f);
            GUI.color = new Color(GlassUiTheme.ChampagneGold.r, GlassUiTheme.ChampagneGold.g, GlassUiTheme.ChampagneGold.b, 0.90f * alpha);
            GUI.Label(new Rect(0f, headerY, sw, 18f), "CAM GEÇİDİ AYRIMI", _overlineStyle);

            GUI.color = new Color(0.96f, 0.99f, 1f, alpha);
            GUI.Label(new Rect(0f, headerY + 20f, sw, 32f), _cachedHeader, _titleStyle);

            BranchRoomType optA = _runController.ActiveRoomOptionA;
            BranchRoomType optB = _runController.ActiveRoomOptionB;

            DrawRoomCard(new Rect(startX, cardsY, cardW, cardH), "1", optA, 0, alpha, dt);
            DrawRoomCard(new Rect(startX + cardW + gap, cardsY, cardW, cardH), "2", optB, 1, alpha, dt);

            GlassUiTheme.DrawActiveWaterSplashes();
            GUI.color = prev;
        }

        private void DrawRoomCard(
            Rect rect,
            string keyLabel,
            BranchRoomType roomType,
            int index,
            float alpha,
            float dt)
        {
            BranchRoomSpec spec = BranchRoomRules.GetSpec(roomType);
            GlassCardIconKind iconKind = roomType switch
            {
                BranchRoomType.EliteStormWave => GlassCardIconKind.CapacitorCore,
                BranchRoomType.PurifyingSpring => GlassCardIconKind.DropVortex,
                BranchRoomType.RelicVault => GlassCardIconKind.HydroShock,
                _ => GlassCardIconKind.BroadBeam
            };

            GlassCardSpec cardSpec = new GlassCardSpec(
                keyLabel: keyLabel,
                badgeLabel: spec.BadgeTr,
                isSynergyBadge: spec.IsHighRisk,
                title: spec.DisplayNameTr,
                headlineEffect: spec.RewardSummaryTr,
                tacticalNote: spec.RiskSummaryTr,
                accent: spec.AccentColor,
                icon: iconKind);

            float cardEntry = Mathf.Clamp01((_revealProgress - index * 0.12f) / 0.85f);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (GlassCardRenderer.DrawPrismCard(rect, cardSpec, cardEntry, ref _cardHovers[index], dt))
            {
                _runController?.TryChooseNextRoom(roomType);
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
                alignment = TextAnchor.MiddleCenter
            };
            _overlineStyle.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = Color.white;

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            _subtitleStyle.normal.textColor = Color.white;
        }
    }
}
