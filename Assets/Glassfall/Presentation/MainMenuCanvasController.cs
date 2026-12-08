using System.Collections.Generic;
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class MainMenuCanvasController : MonoBehaviour
    {
        private sealed class AmbientDropletItem
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image BodyImage;
            public UnityEngine.UI.Image HighlightImage;
            public Vector2 Position;
            public float Radius;
            public float FallSpeed;
            public float WobblePhase;
            public float WobbleAmp;
            public float SpawnProgress;
            public float HoverAmount;
            public bool IsHovered;
            public Color Tint;
        }

        private sealed class SplashParticleItem
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image BodyImage;
            public UnityEngine.UI.Image HighlightImage;
            public Vector2 Position;
            public Vector2 Velocity;
            public float StartRadius;
            public float Age;
            public float Lifetime;
            public Color Tint;
        }

        private sealed class RippleItem
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Image;
            public float StartRadius;
            public float EndRadius;
            public float Age;
            public float Lifetime;
            public Color Tint;
        }

        private sealed class DropletHoverProxy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public System.Action<bool> OnHoverChanged;

            public void OnPointerEnter(PointerEventData eventData)
            {
                OnHoverChanged?.Invoke(true);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                OnHoverChanged?.Invoke(false);
            }
        }

        public static bool IsMenuOpen { get; private set; }
        public static bool SkipMenuOnNextLoad { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsMenuOpen = false;
            SkipMenuOnNextLoad = false;
        }

        [Header("Gameplay Wiring")]
        [SerializeField] private MicroBuildChoiceController buildController;

        [Header("Canvas & Buttons")]
        [SerializeField] private CanvasGroup rootCanvasGroup;
        [SerializeField] private UnityEngine.UI.Button playButton;
        [SerializeField] private UnityEngine.UI.Button howToPlayButton;
        [SerializeField] private UnityEngine.UI.Button quitButton;
        [SerializeField] private UnityEngine.UI.Button backdropClickCatcher;

        [Header("How To Play Modal")]
        [SerializeField] private GameObject howToPlayModal;
        [SerializeField] private UnityEngine.UI.Button howToPlayBackButton;

        [Header("Interactive Droplet Layers")]
        [SerializeField] private RectTransform ambientDropletLayer;
        [SerializeField] private RectTransform effectsLayer;
        [SerializeField] private GameObject poppedCounterRoot;
        [SerializeField] private UnityEngine.UI.Text poppedCounterText;

        [Header("Droplet Sprites")]
        [SerializeField] private Sprite dropletBodySprite;
        [SerializeField] private Sprite dropletHighlightSprite;
        [SerializeField] private Sprite rippleSprite;

        [Header("Tuning")]
        [Range(4, 24)]
        [SerializeField] private int targetAmbientDroplets = 12;

        [Min(0.1f)]
        [SerializeField] private float startFadeSeconds = 0.34f;

        private readonly List<AmbientDropletItem> _ambientDroplets = new List<AmbientDropletItem>(20);
        private readonly List<SplashParticleItem> _splashParticles = new List<SplashParticleItem>(96);
        private readonly List<RippleItem> _ripples = new List<RippleItem>(24);

        private RectTransform _playRect;
        private RectTransform _howToRect;
        private RectTransform _quitRect;
        private Vector2 _playBasePos;
        private Vector2 _howToBasePos;
        private Vector2 _quitBasePos;
        private Vector3 _playBaseScale = Vector3.one;
        private Vector3 _howToBaseScale = Vector3.one;
        private Vector3 _quitBaseScale = Vector3.one;

        private bool _playHovered;
        private bool _howToHovered;
        private bool _quitHovered;
        private float _playHoverLerp;
        private float _howToHoverLerp;
        private float _quitHoverLerp;

        private bool _isOpen;
        private bool _isStartingTransition;
        private float _startTransitionElapsed;
        private float _elapsed;
        private float _spawnCooldown;
        private int _poppedCount;
        private GUIStyle _skillTreeBtnStyle;
        private int _cachedMetaLevel = -1;
        private int _cachedMetaAvail = -1;
        private string _cachedSkillTreeBtnLabel = string.Empty;
        private LiquidFormId _cachedLiquidForm = (LiquidFormId)(-1);
        private string _cachedLiquidBtnLabel = string.Empty;
        private int _cachedPactPressure = -1;
        private string _cachedPactBtnLabel = string.Empty;

        public void ConfigureReferences(
            MicroBuildChoiceController build,
            CanvasGroup canvasGroup,
            UnityEngine.UI.Button play,
            UnityEngine.UI.Button howTo,
            UnityEngine.UI.Button quit,
            UnityEngine.UI.Button backdrop,
            GameObject modal,
            UnityEngine.UI.Button modalBack,
            RectTransform ambientLayer,
            RectTransform fxLayer,
            GameObject counterRoot,
            UnityEngine.UI.Text counterText,
            Sprite bodySprite,
            Sprite highlightSprite,
            Sprite ringSprite)
        {
            buildController = build;
            rootCanvasGroup = canvasGroup;
            playButton = play;
            howToPlayButton = howTo;
            quitButton = quit;
            backdropClickCatcher = backdrop;
            howToPlayModal = modal;
            howToPlayBackButton = modalBack;
            ambientDropletLayer = ambientLayer;
            effectsLayer = fxLayer;
            poppedCounterRoot = counterRoot;
            poppedCounterText = counterText;
            dropletBodySprite = bodySprite;
            dropletHighlightSprite = highlightSprite;
            rippleSprite = ringSprite;
        }

        private void Awake()
        {
            if (buildController == null)
                buildController = FindAnyObjectByType<MicroBuildChoiceController>();
            if (rootCanvasGroup == null)
                rootCanvasGroup = GetComponent<CanvasGroup>();

            CacheButtonTransforms();
            WireButtons();

            if (howToPlayModal != null)
                howToPlayModal.SetActive(false);
            if (poppedCounterRoot != null)
                poppedCounterRoot.SetActive(false);

            Transform legacyHint = transform.Find("BottomHintText");
            if (legacyHint != null)
                legacyHint.gameObject.SetActive(false);

            bool skipMenu = SkipMenuOnNextLoad;
            SkipMenuOnNextLoad = false;

            _isOpen = !skipMenu && (buildController == null || !buildController.HasChoice);
            IsMenuOpen = _isOpen;
            if (buildController != null)
                buildController.InputBlocked = _isOpen;

            if (!_isOpen)
                gameObject.SetActive(false);
        }

        private void Start()
        {
            if (!_isOpen)
                return;

            SeedInitialAmbientDroplets();

            // "DÜNYA SEÇİMİ" from the run summary reloads straight into the world picker.
            if (WorldCampaignSession.OpenWorldSelectOnNextMenu)
            {
                WorldCampaignSession.OpenWorldSelectOnNextMenu = false;
                WorldSelectOverlay.Open(HandleWorldChosen);
            }
        }

        private void OnDisable()
        {
            if (IsMenuOpen)
                IsMenuOpen = false;
            if (buildController != null)
                buildController.InputBlocked = false;
        }

        private void OnDestroy()
        {
            if (playButton != null)
                playButton.onClick.RemoveListener(HandlePlayClicked);
            if (howToPlayButton != null)
                howToPlayButton.onClick.RemoveListener(HandleHowToPlayClicked);
            if (quitButton != null)
                quitButton.onClick.RemoveListener(HandleQuitClicked);
            if (howToPlayBackButton != null)
                howToPlayBackButton.onClick.RemoveListener(HandleCloseHowToPlay);
            if (backdropClickCatcher != null)
                backdropClickCatcher.onClick.RemoveListener(HandleBackdropClicked);

            IsMenuOpen = false;
            if (buildController != null)
                buildController.InputBlocked = false;
        }

        private void Update()
        {
            if (!_isOpen)
            {
                IsMenuOpen = false;
                return;
            }

            // If automated tests or external logic picked a build directly, close cleanly.
            if (buildController != null && buildController.HasChoice)
            {
                CloseMenuImmediately();
                return;
            }

            IsMenuOpen = true;
            if (buildController != null)
                buildController.InputBlocked = true;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _elapsed += dt;

            if (howToPlayModal != null &&
                howToPlayModal.activeSelf &&
                Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                howToPlayModal.SetActive(false);
            }

            if (rootCanvasGroup != null && !_isStartingTransition)
            {
                bool blockForModal = MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen || StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame;
                rootCanvasGroup.interactable = !blockForModal;
                rootCanvasGroup.blocksRaycasts = !blockForModal;
            }

            AnimateMenuButtons(dt);
            StepAmbientDroplets(dt);
            StepSplashParticles(dt);
            StepRipples(dt);

            if (_isStartingTransition)
            {
                _startTransitionElapsed += dt;
                float alpha = Mathf.Clamp01(1f - _startTransitionElapsed / Mathf.Max(0.05f, startFadeSeconds));
                if (rootCanvasGroup != null)
                    rootCanvasGroup.alpha = alpha;

                if (_startTransitionElapsed >= startFadeSeconds)
                {
                    CloseMenuImmediately();
                }
            }
        }

        private void CacheButtonTransforms()
        {
            if (playButton != null)
            {
                _playRect = playButton.GetComponent<RectTransform>();
                if (_playRect != null)
                {
                    _playBasePos = _playRect.anchoredPosition;
                    _playBaseScale = _playRect.localScale;
                }
            }

            if (howToPlayButton != null)
            {
                _howToRect = howToPlayButton.GetComponent<RectTransform>();
                if (_howToRect != null)
                {
                    _howToBasePos = _howToRect.anchoredPosition;
                    _howToBaseScale = _howToRect.localScale;
                }
            }

            if (quitButton != null)
            {
                _quitRect = quitButton.GetComponent<RectTransform>();
                if (_quitRect != null)
                {
                    _quitBasePos = _quitRect.anchoredPosition;
                    _quitBaseScale = _quitRect.localScale;
                }
            }
        }

        private void WireButtons()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveListener(HandlePlayClicked);
                playButton.onClick.AddListener(HandlePlayClicked);
                AttachHoverProxy(playButton.gameObject, hovered => _playHovered = hovered);
            }

            if (howToPlayButton != null)
            {
                howToPlayButton.onClick.RemoveListener(HandleHowToPlayClicked);
                howToPlayButton.onClick.AddListener(HandleHowToPlayClicked);
                AttachHoverProxy(howToPlayButton.gameObject, hovered => _howToHovered = hovered);
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(HandleQuitClicked);
                quitButton.onClick.AddListener(HandleQuitClicked);
                AttachHoverProxy(quitButton.gameObject, hovered => _quitHovered = hovered);
            }

            if (howToPlayBackButton != null)
            {
                howToPlayBackButton.onClick.RemoveListener(HandleCloseHowToPlay);
                howToPlayBackButton.onClick.AddListener(HandleCloseHowToPlay);
            }

            if (backdropClickCatcher != null)
            {
                backdropClickCatcher.onClick.RemoveListener(HandleBackdropClicked);
                backdropClickCatcher.onClick.AddListener(HandleBackdropClicked);
            }
        }

        private static void AttachHoverProxy(GameObject target, System.Action<bool> callback)
        {
            DropletHoverProxy proxy = target.GetComponent<DropletHoverProxy>();
            if (proxy == null)
                proxy = target.AddComponent<DropletHoverProxy>();
            proxy.OnHoverChanged = callback;
        }

        private void HandlePlayClicked()
        {
            if (_isStartingTransition || MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen || StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame)
                return;

            GlassfallAudioDirector.PlayCardSelect();
            Vector2 center = GetLocalCenterInEffects(_playRect);
            SpawnBurst(center, 110f, new Color(0.22f, 0.98f, 0.88f, 1f), 16);
            WorldSelectOverlay.Open(HandleWorldChosen);
        }

        /// <summary>
        /// World picked in <see cref="WorldSelectOverlay"/>: configure the standalone 6-stage
        /// campaign, arm the droplet-birth intro (it waits for the menu fade) and start the fade.
        /// </summary>
        private void HandleWorldChosen(WorldCampaignId world)
        {
            if (_isStartingTransition || !_isOpen)
                return;

            MicroRunController run = FindAnyObjectByType<MicroRunController>();
            if (run != null && run.ConfigureStandaloneWorldCampaign(world))
                WorldIntroCinematicDirector.RequestIntro(run, world);

            Vector2 center = GetLocalCenterInEffects(_playRect);
            SpawnBurst(center, 140f, WorldCampaignRules.GetSpec(world).AccentColor, 20);
            _isStartingTransition = true;
            _startTransitionElapsed = 0f;
            if (rootCanvasGroup != null)
                rootCanvasGroup.interactable = false;
        }

        private void HandleHowToPlayClicked()
        {
            if (_isStartingTransition || MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen || StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame)
                return;

            GlassfallAudioDirector.PlayMenuUiClick(0.82f);
            Vector2 center = GetLocalCenterInEffects(_howToRect);
            SpawnBurst(center, 85f, new Color(0.42f, 0.82f, 1f, 1f), 12);
            if (howToPlayModal != null)
                howToPlayModal.SetActive(true);
        }

        private void HandleCloseHowToPlay()
        {
            if (howToPlayModal != null)
                howToPlayModal.SetActive(false);
        }

        private void HandleQuitClicked()
        {
            if (_isStartingTransition || MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen || StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame)
                return;

            GlassfallAudioDirector.PlayMenuUiClick(0.78f);
            Vector2 center = GetLocalCenterInEffects(_quitRect);
            SpawnBurst(center, 80f, new Color(1f, 0.60f, 0.46f, 1f), 12);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static Rect GetSkillTreeButtonRect() => new Rect(24f, 22f, 272f, 40f);
        private static Rect GetLiquidFormButtonRect() => new Rect(24f, 70f, 272f, 38f);
        private static Rect GetStormPactButtonRect() => new Rect(24f, 116f, 272f, 38f);

        private bool IsPointerOverOverlayButtons()
        {
            if (Mouse.current == null)
                return false;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Vector2 guiPos = new Vector2(screenPos.x, Screen.height - screenPos.y);
            Rect skillPad = ExpandRect(GetSkillTreeButtonRect(), 6f);
            Rect liquidPad = ExpandRect(GetLiquidFormButtonRect(), 6f);
            Rect pactPad = ExpandRect(GetStormPactButtonRect(), 6f);
            return skillPad.Contains(guiPos) || liquidPad.Contains(guiPos) || pactPad.Contains(guiPos);
        }

        private static Rect ExpandRect(Rect r, float pad)
        {
            return new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);
        }

        private void HandleBackdropClicked()
        {
            if (_isStartingTransition ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame ||
                (howToPlayModal != null && howToPlayModal.activeSelf) ||
                IsPointerOverOverlayButtons())
            {
                return;
            }

            if (effectsLayer == null || Mouse.current == null)
                return;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(effectsLayer, screenPos, null, out Vector2 localPos))
            {
                GlassfallAudioDirector.PlayMenuGlassRipple(0.55f);
                SpawnRipple(localPos, 10f, 88f, 0.52f, new Color(0.62f, 0.92f, 1f, 0.55f));
            }
        }

        private void CloseMenuImmediately()
        {
            _isOpen = false;
            if (WorldSelectOverlay.IsOpen)
                WorldSelectOverlay.Close();
            IsMenuOpen = false;
            if (buildController != null)
                buildController.InputBlocked = false;
            gameObject.SetActive(false);
        }

        private void AnimateMenuButtons(float dt)
        {
            AnimateSingleButton(_playRect, _playBasePos, _playBaseScale, _playHovered, ref _playHoverLerp, 1.15f, 0f, dt);
            AnimateSingleButton(_howToRect, _howToBasePos, _howToBaseScale, _howToHovered, ref _howToHoverLerp, 1.05f, 1.4f, dt);
            AnimateSingleButton(_quitRect, _quitBasePos, _quitBaseScale, _quitHovered, ref _quitHoverLerp, 1.10f, 2.8f, dt);
        }

        private void AnimateSingleButton(
            RectTransform rect,
            Vector2 basePos,
            Vector3 baseScale,
            bool isHovered,
            ref float hoverLerp,
            float speed,
            float phase,
            float dt)
        {
            if (rect == null)
                return;

            hoverLerp = Mathf.MoveTowards(hoverLerp, isHovered ? 1f : 0f, dt * 8.5f);
            float smooth = hoverLerp * hoverLerp * (3f - 2f * hoverLerp);

            float bobX = Mathf.Sin(_elapsed * speed + phase) * 5f;
            float bobY = Mathf.Cos(_elapsed * (speed * 1.25f) + phase) * 6f;
            rect.anchoredPosition = basePos + new Vector2(bobX, bobY);

            float breath = Mathf.Sin(_elapsed * 2.2f + phase) * 0.025f;
            float scale = 1f + smooth * 0.11f;
            rect.localScale = new Vector3(
                baseScale.x * scale * (1f + breath),
                baseScale.y * scale * (1f - breath * 0.85f),
                baseScale.z);
        }

        private void SeedInitialAmbientDroplets()
        {
            if (ambientDropletLayer == null)
                return;

            for (int i = 0; i < targetAmbientDroplets; i++)
            {
                SpawnAmbientDroplet(randomY: true);
            }
        }

        private void StepAmbientDroplets(float dt)
        {
            if (ambientDropletLayer == null)
                return;

            Rect bounds = ambientDropletLayer.rect;
            if (bounds.width < 10f || bounds.height < 10f)
                return;

            _spawnCooldown -= dt;
            if (_ambientDroplets.Count < targetAmbientDroplets && _spawnCooldown <= 0f)
            {
                SpawnAmbientDroplet(randomY: false);
                _spawnCooldown = Random.Range(0.45f, 1.05f);
            }

            float bottomLimit = -bounds.height * 0.5f - 64f;
            for (int i = _ambientDroplets.Count - 1; i >= 0; i--)
            {
                AmbientDropletItem d = _ambientDroplets[i];
                if (d.Rect == null)
                {
                    _ambientDroplets.RemoveAt(i);
                    continue;
                }

                d.SpawnProgress = Mathf.MoveTowards(d.SpawnProgress, 1f, dt * 2.2f);
                d.HoverAmount = Mathf.MoveTowards(d.HoverAmount, d.IsHovered ? 1f : 0f, dt * 10f);
                d.WobblePhase += dt * (1.2f + d.Radius * 0.01f);

                // uGUI Y axis goes UP, so falling down subtracts Y
                d.Position.y -= d.FallSpeed * dt;
                d.Position.x += Mathf.Sin(d.WobblePhase) * d.WobbleAmp * dt;

                if (d.Position.y + d.Radius < bottomLimit)
                {
                    Destroy(d.Rect.gameObject);
                    _ambientDroplets.RemoveAt(i);
                    continue;
                }

                float spawnScale = d.SpawnProgress * d.SpawnProgress * (3f - 2f * d.SpawnProgress);
                float wobble = Mathf.Sin(d.WobblePhase * 1.4f) * 0.045f + d.HoverAmount * 0.08f;
                float s = spawnScale * (1f + d.HoverAmount * 0.16f);

                d.Rect.anchoredPosition = d.Position;
                d.Rect.localScale = new Vector3(s * (1f + wobble), s * (1f - wobble * 0.8f), 1f);

                float alpha = (0.64f + d.HoverAmount * 0.30f) * spawnScale;
                if (d.BodyImage != null)
                    d.BodyImage.color = new Color(d.Tint.r, d.Tint.g, d.Tint.b, alpha);
                if (d.HighlightImage != null)
                    d.HighlightImage.color = new Color(1f, 1f, 1f, (0.35f + d.HoverAmount * 0.45f) * spawnScale);
            }
        }

        private void SpawnAmbientDroplet(bool randomY)
        {
            if (ambientDropletLayer == null)
                return;

            Rect bounds = ambientDropletLayer.rect;
            float halfW = Mathf.Max(200f, bounds.width * 0.5f);
            float halfH = Mathf.Max(150f, bounds.height * 0.5f);
            float radius = Random.Range(24f, 52f);

            Vector2 pos = Vector2.zero;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float x = Random.Range(-halfW + radius + 30f, halfW - radius - 30f);
                float y = randomY
                    ? Random.Range(-halfH + radius + 50f, halfH - radius - 40f)
                    : Random.Range(halfH * 0.55f, halfH + radius * 0.4f);
                pos = new Vector2(x, y);

                bool overlapsHeader = y > halfH * 0.42f && Mathf.Abs(x) < 380f;
                bool overlapsButtons = Mathf.Abs(y + 40f) < 190f && Mathf.Abs(x) < 480f;
                if (!overlapsHeader && !overlapsButtons)
                    break;
            }

            Color[] palette =
            {
                new Color(0.46f, 0.88f, 1f, 1f),
                new Color(0.28f, 0.96f, 0.90f, 1f),
                new Color(0.60f, 0.82f, 1f, 1f),
                new Color(0.42f, 0.92f, 0.96f, 1f)
            };
            Color tint = palette[Random.Range(0, palette.Length)];

            GameObject go = new GameObject("AmbientDroplet", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(ambientDropletLayer, false);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(radius * 2f, radius * 2f);
            rect.anchoredPosition = pos;

            UnityEngine.UI.Image bodyImg = go.GetComponent<UnityEngine.UI.Image>();
            bodyImg.sprite = dropletBodySprite;
            bodyImg.color = new Color(tint.r, tint.g, tint.b, randomY ? 0.64f : 0.01f);
            bodyImg.raycastTarget = true;

            // Glossy specular child
            GameObject hiGo = new GameObject("Highlight", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            hiGo.transform.SetParent(go.transform, false);
            RectTransform hiRect = hiGo.GetComponent<RectTransform>();
            hiRect.anchorMin = Vector2.zero;
            hiRect.anchorMax = Vector2.one;
            hiRect.offsetMin = Vector2.zero;
            hiRect.offsetMax = Vector2.zero;
            UnityEngine.UI.Image hiImg = hiGo.GetComponent<UnityEngine.UI.Image>();
            hiImg.sprite = dropletHighlightSprite;
            hiImg.color = new Color(1f, 1f, 1f, 0.35f);
            hiImg.raycastTarget = false;

            AmbientDropletItem item = new AmbientDropletItem
            {
                Rect = rect,
                BodyImage = bodyImg,
                HighlightImage = hiImg,
                Position = pos,
                Radius = radius,
                FallSpeed = Random.Range(10f, 28f) * (radius / 36f),
                WobblePhase = Random.Range(0f, Mathf.PI * 2f),
                WobbleAmp = Random.Range(6f, 18f),
                SpawnProgress = randomY ? 1f : 0.01f,
                Tint = tint
            };

            UnityEngine.UI.Button btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.transition = UnityEngine.UI.Selectable.Transition.None;
            btn.onClick.AddListener(() => PopAmbientDroplet(item));
            AttachHoverProxy(go, hovered => item.IsHovered = hovered);

            _ambientDroplets.Add(item);
        }

        private void PopAmbientDroplet(AmbientDropletItem item)
        {
            if (item == null ||
                item.Rect == null ||
                _isStartingTransition ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame ||
                (howToPlayModal != null && howToPlayModal.activeSelf) ||
                IsPointerOverOverlayButtons())
            {
                return;
            }

            Vector2 burstPos = GetLocalCenterInEffects(item.Rect);
            float radius01 = Mathf.Clamp01((item.Radius - 24f) / 28f);
            GlassfallAudioDirector.PlayMenuBubblePop(radius01, 0.88f);
            int splashCount = Mathf.RoundToInt(Mathf.Lerp(7f, 13f, radius01));
            SpawnBurst(burstPos, item.Radius, item.Tint, splashCount);

            _ambientDroplets.Remove(item);
            Destroy(item.Rect.gameObject);

            _poppedCount++;
            if (poppedCounterRoot != null && !poppedCounterRoot.activeSelf)
                poppedCounterRoot.SetActive(true);
            if (poppedCounterText != null)
                poppedCounterText.text = $"DAĞITILAN: {_poppedCount}";
        }

        private void SpawnBurst(Vector2 localCenter, float sourceRadius, Color tint, int count)
        {
            if (effectsLayer == null)
                return;

            SpawnRipple(localCenter, sourceRadius * 0.45f, sourceRadius * 2.8f, 0.55f, new Color(tint.r, tint.g, tint.b, 0.85f));
            SpawnRipple(localCenter, sourceRadius * 0.22f, sourceRadius * 1.9f, 0.40f, new Color(1f, 1f, 1f, 0.65f));

            for (int i = 0; i < count; i++)
            {
                float angle = (Mathf.PI * 2f * i / Mathf.Max(1, count)) + Random.Range(-0.28f, 0.28f);
                float speed = Random.Range(180f, 440f) * Mathf.Clamp(sourceRadius / 42f, 0.75f, 1.7f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float r = Random.Range(7f, Mathf.Clamp(sourceRadius * 0.28f, 9f, 19f));

                GameObject go = new GameObject("SplashDrop", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.transform.SetParent(effectsLayer, false);
                RectTransform rect = go.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(r * 2f, r * 2f);
                Vector2 startPos = localCenter + dir * (sourceRadius * Random.Range(0.15f, 0.55f));
                rect.anchoredPosition = startPos;

                UnityEngine.UI.Image bodyImg = go.GetComponent<UnityEngine.UI.Image>();
                bodyImg.sprite = dropletBodySprite;
                bodyImg.color = tint;
                bodyImg.raycastTarget = false;

                GameObject hiGo = new GameObject("Hi", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                hiGo.transform.SetParent(go.transform, false);
                RectTransform hiRect = hiGo.GetComponent<RectTransform>();
                hiRect.anchorMin = Vector2.zero;
                hiRect.anchorMax = Vector2.one;
                hiRect.offsetMin = Vector2.zero;
                hiRect.offsetMax = Vector2.zero;
                UnityEngine.UI.Image hiImg = hiGo.GetComponent<UnityEngine.UI.Image>();
                hiImg.sprite = dropletHighlightSprite;
                hiImg.color = new Color(1f, 1f, 1f, 0.7f);
                hiImg.raycastTarget = false;

                _splashParticles.Add(new SplashParticleItem
                {
                    Rect = rect,
                    BodyImage = bodyImg,
                    HighlightImage = hiImg,
                    Position = startPos,
                    Velocity = dir * speed + new Vector2(0f, Random.Range(20f, 90f)),
                    StartRadius = r,
                    Age = 0f,
                    Lifetime = Random.Range(0.45f, 0.85f),
                    Tint = tint
                });
            }
        }

        private void SpawnRipple(Vector2 localCenter, float startRadius, float endRadius, float lifetime, Color tint)
        {
            if (effectsLayer == null)
                return;

            GameObject go = new GameObject("WaterRipple", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(effectsLayer, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = localCenter;
            rect.sizeDelta = new Vector2(startRadius * 2f, startRadius * 2f);

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = rippleSprite;
            img.color = tint;
            img.raycastTarget = false;

            _ripples.Add(new RippleItem
            {
                Rect = rect,
                Image = img,
                StartRadius = startRadius,
                EndRadius = endRadius,
                Age = 0f,
                Lifetime = lifetime,
                Tint = tint
            });
        }

        private void StepSplashParticles(float dt)
        {
            for (int i = _splashParticles.Count - 1; i >= 0; i--)
            {
                SplashParticleItem p = _splashParticles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime || p.Rect == null)
                {
                    if (p.Rect != null)
                        Destroy(p.Rect.gameObject);
                    _splashParticles.RemoveAt(i);
                    continue;
                }

                // Water drag + downward glass gravity (uGUI -Y is down)
                p.Velocity *= Mathf.Pow(0.14f, dt);
                p.Velocity.y -= 280f * dt;
                p.Position += p.Velocity * dt;

                float t = Mathf.Clamp01(p.Age / p.Lifetime);
                float r = p.StartRadius * Mathf.Lerp(1f, 0.30f, t);
                p.Rect.anchoredPosition = p.Position;
                p.Rect.sizeDelta = new Vector2(r * 2f, r * 2.15f);

                float alpha = 1f - t;
                if (p.BodyImage != null)
                    p.BodyImage.color = new Color(p.Tint.r, p.Tint.g, p.Tint.b, alpha * 0.92f);
                if (p.HighlightImage != null)
                    p.HighlightImage.color = new Color(1f, 1f, 1f, alpha * 0.65f);
            }
        }

        private void StepRipples(float dt)
        {
            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                RippleItem r = _ripples[i];
                r.Age += dt;
                if (r.Age >= r.Lifetime || r.Rect == null)
                {
                    if (r.Rect != null)
                        Destroy(r.Rect.gameObject);
                    _ripples.RemoveAt(i);
                    continue;
                }

                float t = Mathf.Clamp01(r.Age / r.Lifetime);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float radius = Mathf.Lerp(r.StartRadius, r.EndRadius, eased);
                r.Rect.sizeDelta = new Vector2(radius * 2f, radius * 2f);

                float alpha = (1f - t) * (1f - t) * r.Tint.a;
                if (r.Image != null)
                    r.Image.color = new Color(r.Tint.r, r.Tint.g, r.Tint.b, alpha);
            }
        }

        private Vector2 GetLocalCenterInEffects(RectTransform source)
        {
            if (source == null || effectsLayer == null)
                return Vector2.zero;

            Vector3 worldPos = source.TransformPoint(source.rect.center);
            Vector3 localPos = effectsLayer.InverseTransformPoint(worldPos);
            return new Vector2(localPos.x, localPos.y);
        }

        private void OnGUI()
        {
            if (!_isOpen ||
                _isStartingTransition ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                StormPactOverlay.IsOpen || WorldSelectOverlay.IsOpen || WorldSelectOverlay.WasClosedThisFrame ||
                (howToPlayModal != null && howToPlayModal.activeSelf))
            {
                return;
            }

            if (_skillTreeBtnStyle == null)
            {
                _skillTreeBtnStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _skillTreeBtnStyle.normal.textColor = Color.white;
            }

            MetaProgressionProfile profile = MetaProgressionStore.Current;
            int avail = profile.AvailableSkillPoints;
            if (profile.Level != _cachedMetaLevel || avail != _cachedMetaAvail)
            {
                _cachedMetaLevel = profile.Level;
                _cachedMetaAvail = avail;
                _cachedSkillTreeBtnLabel = avail > 0
                    ? $"★ YETENEK AĞACI  ·  +{avail} PUAN"
                    : $"YETENEK AĞACI  ·  SV.{profile.Level}";
            }

            LiquidFormId selectedForm = LiquidFormRules.ResolveSelectedFormId(profile);
            if (selectedForm != _cachedLiquidForm)
            {
                _cachedLiquidForm = selectedForm;
                _cachedLiquidBtnLabel = $"💧 SIVI: {LiquidFormRules.GetSpec(selectedForm).DisplayNameTr}";
            }

            GUI.depth = -140;
            Color prev = GUI.color;
            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;

            Rect btnRect = GetSkillTreeButtonRect();
            Color accent = avail > 0
                ? GlassUiTheme.ChampagneGold
                : GlassUiTheme.RefractiveAqua;

            if (GlassUiTheme.DrawPrismButton(btnRect, _cachedSkillTreeBtnLabel, accent, _skillTreeBtnStyle, 0.98f, highlighted: avail > 0, controlKey: "MainMenu_SkillTree"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                MetaSkillTreeOverlay.Open(readOnly: false, showNextRunNotice: false);
            }

            Rect liquidRect = GetLiquidFormButtonRect();
            Color liquidAccent = LiquidFormRules.GetSpec(selectedForm).AccentColor;

            if (GlassUiTheme.DrawPrismButton(liquidRect, _cachedLiquidBtnLabel, liquidAccent, _skillTreeBtnStyle, 0.98f, controlKey: "MainMenu_LiquidForm"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                LiquidFormOverlay.Open(showNextRunNotice: false);
            }

            int pressure = MetaProgressionStore.SelectedStormPressure;
            if (pressure != _cachedPactPressure)
            {
                _cachedPactPressure = pressure;
                _cachedPactBtnLabel = pressure > 0
                    ? $"⚡ SÖZLEŞME  ·  BASINÇ {pressure}"
                    : "⚡ FIRTINA SÖZLEŞMELERİ";
            }

            Rect pactRect = GetStormPactButtonRect();
            Color pactAccent = pressure > 0 ? GlassUiTheme.ChampagneGold : new Color(0.76f, 0.56f, 1.0f, 1f);
            if (GlassUiTheme.DrawPrismButton(pactRect, _cachedPactBtnLabel, pactAccent, _skillTreeBtnStyle, 0.98f, highlighted: pressure > 0, controlKey: "MainMenu_StormPacts"))
            {
                GlassfallAudioDirector.PlayCardSelect();
                StormPactOverlay.Open();
            }

            GlassUiTheme.DrawActiveWaterSplashes();
            GUI.color = prev;
        }
    }
}
