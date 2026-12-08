using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Option B Prism modal opened when entering Loop 2+ in Endless Storm Loop:
    /// - Loop 2: choose a 2nd stackable Link Morph (from the remaining 3 Morphs).
    /// - Loop 3+: choose +25% Morph Overdrive OR swap Secondary Link Morph.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LinkMorphChoiceOverlay : MonoBehaviour
    {
        private static LinkMorphChoiceOverlay _instance;
        private static int _lastClosedFrame = -1;

        public static bool IsOpen => _instance != null && _instance._isOpen;
        public static bool WasClosedThisFrame => _lastClosedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _lastClosedFrame = -1;
        }

        private LinkMorphController _morphController;
        private int _loopIndex = 2;
        private bool _isOpen;
        private float _fade;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardTagStyle;
        private GUIStyle _cardBodyStyle;
        private GUIStyle _btnStyle;

        public static void OpenForLoopTransition(LinkMorphController morphController, int loopIndex)
        {
            if (morphController == null)
                return;

            if (_instance == null)
            {
                _instance = FindAnyObjectByType<LinkMorphChoiceOverlay>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("GlassfallLinkMorphChoiceOverlay");
                    _instance = go.AddComponent<LinkMorphChoiceOverlay>();
                }
            }

            _instance._morphController = morphController;
            _instance._loopIndex = Mathf.Max(2, loopIndex);
            _instance._isOpen = true;
            _instance._fade = 0f;
            TimeScaleArbiter.SetLayer(TimeScaleLayer.ModalReward, 0f);
        }

        public static void Close()
        {
            if (_instance == null || !_instance._isOpen)
                return;

            _instance._isOpen = false;
            _lastClosedFrame = Time.frameCount;
            TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);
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

        private void OnDestroy()
        {
            if (_isOpen)
            {
                _isOpen = false;
                TimeScaleArbiter.ClearLayer(TimeScaleLayer.ModalReward);
            }
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            if (!_isOpen)
                return;

            _fade = Mathf.MoveTowards(_fade, 1f, Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f) * 5f);

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_morphController != null)
                {
                    if (_loopIndex >= 3 && _morphController.SecondaryMorph != LinkMorphId.None)
                    {
                        _morphController.AddLoopOverdriveStack();
                    }
                    else if (_morphController.SecondaryMorph == LinkMorphId.None)
                    {
                        LinkMorphSpec[] specs = LinkMorphRules.GetAllSpecs();
                        for (int i = 0; i < specs.Length; i++)
                        {
                            if (specs[i].Id != _morphController.PrimaryMorph)
                            {
                                _morphController.SelectSecondaryMorph(specs[i].Id);
                                break;
                            }
                        }
                    }
                }
                Close();
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = Color.white;

            _subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            _subStyle.normal.textColor = new Color(0.76f, 0.92f, 1f, 0.92f);

            _cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _cardTitleStyle.normal.textColor = Color.white;

            _cardTagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _cardTagStyle.normal.textColor = GlassUiTheme.ChampagneGold;

            _cardBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                alignment = TextAnchor.UpperCenter
            };
            _cardBodyStyle.normal.textColor = new Color(0.88f, 0.95f, 1f, 0.94f);

            _btnStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _btnStyle.normal.textColor = Color.white;
        }

        private void OnGUI()
        {
            if (!_isOpen || _morphController == null)
                return;

            EnsureStyles();
            GUI.depth = -180;

            Color prev = GUI.color;
            GUI.color = new Color(0.01f, 0.03f, 0.07f, 0.78f * _fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;

            bool isOverdriveChoice = _loopIndex >= 3 && _morphController.SecondaryMorph != LinkMorphId.None;
            float panelW = Mathf.Min(920f, Screen.width - 48f);
            float panelH = Mathf.Min(430f, Screen.height - 64f);
            Rect panel = new Rect((Screen.width - panelW) * 0.5f, (Screen.height - panelH) * 0.5f, panelW, panelH);

            GlassUiTheme.DrawGlassPanel(panel, GlassUiTheme.ChampagneGold, topAccent: true);

            string title = isOverdriveChoice
                ? $"⚡ DÖNGÜ {_loopIndex}  ·  BAĞ AŞIRI YÜKÜ"
                : $"⚡ DÖNGÜ {_loopIndex}  ·  İKİNCİL BAĞ FORMUNU SEÇ";
            string sub = isOverdriveChoice
                ? "Mevcut bağ formlarını +%25 güçlendir ya da ikincil bağ formunu değiştir."
                : $"Birincil formun ({LinkMorphRules.GetSpec(_morphController.PrimaryMorph).DisplayNameTr}) ile üst üste binecek 2. Bağ Formunu seç!";

            GUI.color = new Color(1f, 0.96f, 0.85f, _fade);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 18f, panel.width - 40f, 34f), title, _titleStyle);
            GUI.color = new Color(0.78f, 0.92f, 1f, _fade);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 52f, panel.width - 40f, 22f), sub, _subStyle);

            LinkMorphSpec[] all = LinkMorphRules.GetAllSpecs();
            float padX = 24f;
            float gap = 16f;
            float cardsY = panel.y + 94f;
            float cardsH = panel.yMax - cardsY - 24f;

            if (isOverdriveChoice)
            {
                // Left: +25% Overdrive Power; Right 2-3: Swap Secondary Morph
                int swapCount = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].Id != _morphController.PrimaryMorph && all[i].Id != _morphController.SecondaryMorph)
                        swapCount++;
                }

                int cols = 1 + swapCount;
                float cardW = (panel.width - padX * 2f - gap * (cols - 1)) / cols;

                Rect overRect = new Rect(panel.x + padX, cardsY, cardW, cardsH);
                if (DrawMorphOptionCard(
                    overRect,
                    "⚡",
                    "EVRİM AŞIRI YÜKÜ",
                    "+%25 BAĞ FORMU GÜCÜ",
                    $"Tüm aktif Bağ Formlarının hasar ve patlama gücü kalıcı olarak +%25 artar (Toplam: {(_morphController.MorphPowerMultiplier + 0.25f):0.00}x).",
                    GlassUiTheme.ChampagneGold,
                    "LoopOverdrive_Power"))
                {
                    GlassfallAudioDirector.PlaySynergyEvolutionUnlock();
                    _morphController.AddLoopOverdriveStack();
                    Close();
                }

                int colIdx = 1;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].Id == _morphController.PrimaryMorph || all[i].Id == _morphController.SecondaryMorph)
                        continue;

                    Rect r = new Rect(panel.x + padX + colIdx * (cardW + gap), cardsY, cardW, cardsH);
                    if (DrawMorphOptionCard(
                        r,
                        all[i].BadgeSymbol,
                        all[i].DisplayNameTr,
                        "İKİNCİL FORMU DEĞİŞTİR",
                        all[i].DetailTr,
                        all[i].AccentColor,
                        $"LoopSwap_{all[i].Id}"))
                    {
                        GlassfallAudioDirector.PlayCardSelect();
                        _morphController.SelectSecondaryMorph(all[i].Id);
                        Close();
                    }
                    colIdx++;
                }
            }
            else
            {
                // Loop 2: pick from the 3 remaining Link Morphs
                const int cols = 3;
                float cardW = (panel.width - padX * 2f - gap * (cols - 1)) / cols;
                int colIdx = 0;
                for (int i = 0; i < all.Length && colIdx < cols; i++)
                {
                    if (all[i].Id == _morphController.PrimaryMorph)
                        continue;

                    Rect r = new Rect(panel.x + padX + colIdx * (cardW + gap), cardsY, cardW, cardsH);
                    if (DrawMorphOptionCard(
                        r,
                        all[i].BadgeSymbol,
                        all[i].DisplayNameTr,
                        all[i].TaglineTr,
                        all[i].DetailTr,
                        all[i].AccentColor,
                        $"Loop2Morph_{all[i].Id}"))
                    {
                        GlassfallAudioDirector.PlaySynergyEvolutionUnlock();
                        _morphController.SelectSecondaryMorph(all[i].Id);
                        Close();
                    }
                    colIdx++;
                }
            }

            GUI.color = prev;
        }

        private bool DrawMorphOptionCard(
            Rect rect,
            string symbol,
            string title,
            string tagline,
            string body,
            Color accent,
            string key)
        {
            GlassUiTheme.DrawGlassPanel(rect, accent, topAccent: true);

            GUI.color = new Color(accent.r, accent.g, accent.b, _fade);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 18f, rect.width - 20f, 34f), symbol, _titleStyle);

            GUI.color = new Color(1f, 1f, 1f, _fade);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 56f, rect.width - 20f, 24f), title, _cardTitleStyle);

            GUI.color = new Color(accent.r, accent.g, accent.b, 0.94f * _fade);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 82f, rect.width - 20f, 20f), tagline, _cardTagStyle);

            GUI.color = new Color(0.90f, 0.96f, 1f, 0.92f * _fade);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 112f, rect.width - 28f, rect.height - 170f), body, _cardBodyStyle);

            Rect btnRect = new Rect(rect.x + 18f, rect.yMax - 48f, rect.width - 36f, 34f);
            return GlassUiTheme.DrawPrismButton(btnRect, "SEÇ", accent, _btnStyle, _fade, controlKey: key);
        }
    }
}
