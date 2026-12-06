using System.Collections.Generic;
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Meta;
using UnityEngine;

namespace Glassfall.Presentation
{
    [DisallowMultipleComponent]
    public sealed class MainMenuOverlay : MonoBehaviour
    {
        private struct AmbientDroplet
        {
            public Vector2 Position;
            public float Radius;
            public float FallSpeed;
            public float WobblePhase;
            public float WobbleAmp;
            public float SpawnProgress;
            public float HoverAmount;
            public Color Tint;
        }

        private struct SplashParticle
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Radius;
            public float Age;
            public float Lifetime;
            public Color Tint;
        }

        private struct WaterRipple
        {
            public Vector2 Center;
            public float StartRadius;
            public float EndRadius;
            public float Age;
            public float Lifetime;
            public Color Tint;
        }

        public static bool IsMenuOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsMenuOpen = false;
        }

        [SerializeField] private MicroBuildChoiceController buildController;

        private readonly List<AmbientDroplet> _ambientDroplets = new List<AmbientDroplet>(18);
        private readonly List<SplashParticle> _splashParticles = new List<SplashParticle>(96);
        private readonly List<WaterRipple> _ripples = new List<WaterRipple>(24);

        private bool _isOpen = true;
        private bool _isStartingTransition;
        private float _startTransitionElapsed;
        private bool _showHowToPlay;
        private float _howToPlayFade;
        private float _menuFade = 1f;
        private float _elapsed;
        private float _lastFrameDt = 0.016f;
        private float _spawnCooldown;
        private int _poppedCount;
        private Vector2 _lastScreenSize;

        private float _hoverPlay;
        private float _hoverHowTo;
        private float _hoverQuit;
        private int _cachedMetaLevel = -1;
        private int _cachedMetaAvail = -1;
        private string _cachedSkillTreeLabel = string.Empty;
        private LiquidFormId _cachedLiquidForm = (LiquidFormId)(-1);
        private string _cachedLiquidLabel = string.Empty;

        private static Texture2D _dropletBodyTex;
        private static Texture2D _dropletHighlightTex;
        private static Texture2D _rippleRingTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _modalShellTex;
        private static Texture2D _pillTex;

        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _dropletLabelLargeStyle;
        private GUIStyle _dropletLabelMedStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _counterStyle;
        private GUIStyle _modalHeaderStyle;
        private GUIStyle _modalItemTitleStyle;
        private GUIStyle _modalItemBodyStyle;
        private GUIStyle _closeButtonStyle;

        public static MainMenuOverlay EnsureInstalled(MicroBuildChoiceController ownerBuildController)
        {
            MainMenuOverlay existing = FindAnyObjectByType<MainMenuOverlay>();
            if (existing != null)
            {
                if (existing.buildController == null)
                    existing.buildController = ownerBuildController;
                return existing;
            }

            GameObject host = ownerBuildController != null
                ? ownerBuildController.gameObject
                : new GameObject("GlassfallMainMenu");
            MainMenuOverlay menu = host.AddComponent<MainMenuOverlay>();
            menu.buildController = ownerBuildController;
            return menu;
        }

        private void Awake()
        {
            if (buildController == null)
                buildController = GetComponent<MicroBuildChoiceController>() ?? FindAnyObjectByType<MicroBuildChoiceController>();

            _isOpen = buildController == null || !buildController.HasChoice;
            IsMenuOpen = _isOpen;
            if (buildController != null)
                buildController.InputBlocked = _isOpen;
        }

        private void OnDisable()
        {
            if (_isOpen)
            {
                IsMenuOpen = false;
                if (buildController != null)
                    buildController.InputBlocked = false;
            }
        }

        private void OnDestroy()
        {
            IsMenuOpen = false;
            if (buildController != null)
                buildController.InputBlocked = false;
        }

        private void Update()
        {
            if (!_isOpen)
            {
                IsMenuOpen = false;
                if (buildController != null)
                    buildController.InputBlocked = false;
                return;
            }

            // If automated PlayMode tests or external code chose a build directly, step aside immediately.
            if (buildController != null && buildController.HasChoice)
            {
                _isOpen = false;
                IsMenuOpen = false;
                buildController.InputBlocked = false;
                return;
            }

            IsMenuOpen = true;
            if (buildController != null)
                buildController.InputBlocked = true;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _lastFrameDt = dt;
            StepSimulation(dt);
        }

        private void OnGUI()
        {
            if (!_isOpen)
                return;

            if (buildController != null && buildController.HasChoice)
            {
                _isOpen = false;
                IsMenuOpen = false;
                return;
            }

            EnsureStyles();
            EnsureTextures();

            float dt = _lastFrameDt;

            GUI.depth = -150;
            Color prevColor = GUI.color;

            float sw = Screen.width;
            float sh = Screen.height;

            if (_ambientDroplets.Count == 0 && sw > 100f && sh > 100f)
            {
                _lastScreenSize = new Vector2(sw, sh);
                SeedInitialAmbientDroplets(sw, sh);
            }
            else if (Mathf.Abs(_lastScreenSize.x - sw) > 4f || Mathf.Abs(_lastScreenSize.y - sh) > 4f)
            {
                _lastScreenSize = new Vector2(sw, sh);
            }

            // Atmospheric dark rain-glass veil
            GUI.color = new Color(0.012f, 0.028f, 0.055f, 0.66f * _menuFade);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            // Soft center aqua backlight behind title & play droplet
            float bgGlowSize = Mathf.Min(sw, sh) * 0.95f;
            GUI.color = new Color(0.10f, 0.68f, 0.84f, 0.14f * _menuFade);
            GUI.DrawTexture(
                new Rect((sw - bgGlowSize) * 0.5f, (sh - bgGlowSize) * 0.44f, bgGlowSize, bgGlowSize),
                _softGlowTex);

            // Compute main menu droplet positions
            Vector2 playCenter = new Vector2(sw * 0.50f, sh * 0.53f);
            float playRadius = Mathf.Clamp(Mathf.Min(sw, sh) * 0.115f, 68f, 88f);

            float sideOffset = Mathf.Clamp(sw * 0.21f, 175f, 275f);
            Vector2 howToCenter = new Vector2(sw * 0.50f - sideOffset, sh * 0.61f);
            float howToRadius = Mathf.Clamp(playRadius * 0.80f, 54f, 70f);

            Vector2 quitCenter = new Vector2(sw * 0.50f + sideOffset, sh * 0.61f);
            float quitRadius = Mathf.Clamp(playRadius * 0.74f, 50f, 65f);

            // Draw ambient playable droplets (menu droplets get click priority via exclusion check)
            Vector2 playAnimCenter = playCenter + new Vector2(
                Mathf.Sin(_elapsed * 1.15f) * 4f,
                Mathf.Cos(_elapsed * 1.45f) * 5f);
            Vector2 howToAnimCenter = howToCenter + new Vector2(
                Mathf.Cos(_elapsed * 1.05f + 1.4f) * 4f,
                Mathf.Sin(_elapsed * 1.35f + 0.7f) * 5f);
            Vector2 quitAnimCenter = quitCenter + new Vector2(
                Mathf.Sin(_elapsed * 1.10f + 2.8f) * 4f,
                Mathf.Cos(_elapsed * 1.30f + 2.1f) * 5f);

            bool modalOpen = MetaSkillTreeOverlay.IsOpen || LiquidFormOverlay.IsOpen;
            bool mainInteractive = !_showHowToPlay && !modalOpen && !_isStartingTransition && _menuFade > 0.5f;
            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            Rect skillTreeBtnRect = new Rect(24f, 20f, 256f, 38f);
            Rect liquidFormBtnRect = new Rect(24f, 66f, 256f, 36f);
            bool pointerOverMenuButton =
                skillTreeBtnRect.Contains(mousePos) ||
                liquidFormBtnRect.Contains(mousePos) ||
                Vector2.Distance(mousePos, playAnimCenter) <= playRadius * 1.08f ||
                Vector2.Distance(mousePos, howToAnimCenter) <= howToRadius * 1.08f ||
                Vector2.Distance(mousePos, quitAnimCenter) <= quitRadius * 1.08f;

            DrawAmbientDroplets(_menuFade, mainInteractive && !pointerOverMenuButton, dt);

            // Draw expanding water ripples
            DrawRipples(_menuFade);

            // Draw flying splash micro-droplets
            DrawSplashParticles(_menuFade);

            // Draw title & main menu droplets when How-To-Play is closed (or dimmed behind it)
            float mainContentAlpha = _menuFade * (1f - _howToPlayFade * 0.72f);
            DrawTitle(sw, sh, mainContentAlpha);

            // Play Droplet ("BAŞLA")
            if (DrawMenuDroplet(
                playAnimCenter,
                playRadius,
                "BAŞLA",
                new Color(0.18f, 0.96f, 0.86f, 1f),
                _dropletLabelLargeStyle,
                mainContentAlpha,
                mainInteractive,
                ref _hoverPlay,
                dt))
            {
                SpawnBurst(playAnimCenter, playRadius, new Color(0.24f, 1f, 0.90f, 1f), 16);
                _isStartingTransition = true;
                _startTransitionElapsed = 0f;
            }

            // How To Play Droplet ("NASIL\nOYNANIR")
            if (DrawMenuDroplet(
                howToAnimCenter,
                howToRadius,
                "NASIL\nOYNANIR",
                new Color(0.36f, 0.76f, 1f, 1f),
                _dropletLabelMedStyle,
                mainContentAlpha,
                mainInteractive,
                ref _hoverHowTo,
                dt))
            {
                SpawnBurst(howToAnimCenter, howToRadius, new Color(0.45f, 0.82f, 1f, 1f), 12);
                _showHowToPlay = true;
            }

            // Quit Droplet ("ÇIKIŞ")
            if (DrawMenuDroplet(
                quitAnimCenter,
                quitRadius,
                "ÇIKIŞ",
                new Color(1f, 0.56f, 0.42f, 1f),
                _dropletLabelMedStyle,
                mainContentAlpha,
                mainInteractive,
                ref _hoverQuit,
                dt))
            {
                SpawnBurst(quitAnimCenter, quitRadius, new Color(1f, 0.62f, 0.48f, 1f), 12);
                QuitApplication();
            }

            // Permanent Meta Skill Tree & Liquid Forms pills (top-left, clear of center droplets & top-right counter)
            if (!_showHowToPlay && !modalOpen && !_isStartingTransition)
            {
                MetaProgressionProfile profile = MetaProgressionStore.Current;
                int avail = profile.AvailableSkillPoints;
                if (profile.Level != _cachedMetaLevel || avail != _cachedMetaAvail)
                {
                    _cachedMetaLevel = profile.Level;
                    _cachedMetaAvail = avail;
                    _cachedSkillTreeLabel = avail > 0
                        ? $"★ YETENEK AĞACI  ·  +{avail} PUAN"
                        : $"YETENEK AĞACI  ·  SV.{profile.Level}";
                }

                bool skillHover = skillTreeBtnRect.Contains(mousePos);
                Color accent = avail > 0
                    ? new Color(1f, 0.84f, 0.28f, 1f)
                    : new Color(0.28f, 0.90f, 1f, 1f);
                GlassUiTheme.DrawGlassPill(skillTreeBtnRect, accent, _menuFade, skillHover ? 0.34f : (avail > 0 ? 0.24f : 0.14f));
                GUI.color = avail > 0
                    ? new Color(1f, 0.96f, 0.82f, _menuFade)
                    : new Color(0.92f, 0.98f, 1f, _menuFade);
                if (GUI.Button(skillTreeBtnRect, _cachedSkillTreeLabel, _counterStyle))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    MetaSkillTreeOverlay.Open(readOnly: false, showNextRunNotice: false);
                }

                LiquidFormId selectedForm = LiquidFormRules.ResolveSelectedFormId(profile);
                if (selectedForm != _cachedLiquidForm)
                {
                    _cachedLiquidForm = selectedForm;
                    _cachedLiquidLabel = $"💧 SIVI: {LiquidFormRules.GetSpec(selectedForm).DisplayNameTr}";
                }

                bool liquidHover = liquidFormBtnRect.Contains(mousePos);
                Color liquidAccent = LiquidFormRules.GetSpec(selectedForm).AccentColor;
                GlassUiTheme.DrawGlassPill(liquidFormBtnRect, liquidAccent, _menuFade, liquidHover ? 0.34f : 0.16f);
                GUI.color = new Color(0.94f, 0.98f, 1f, _menuFade);
                if (GUI.Button(liquidFormBtnRect, _cachedLiquidLabel, _counterStyle))
                {
                    GlassfallAudioDirector.PlayCardSelect();
                    LiquidFormOverlay.Open(showNextRunNotice: false);
                }
            }

            // Popped droplet counter badge (appears playfully once player pops an ambient droplet)
            if (_poppedCount > 0 && !_showHowToPlay)
            {
                Rect counterRect = new Rect(sw - 178f, 20f, 156f, 30f);
                GUI.color = new Color(0.18f, 0.90f, 0.95f, 0.16f * _menuFade);
                GUI.DrawTexture(counterRect, _pillTex);
                GUI.color = new Color(0.76f, 0.96f, 1f, 0.92f * _menuFade);
                GUI.Label(counterRect, $"DAĞITILAN: {_poppedCount}", _counterStyle);
            }

            // Bottom subtle playful hint
            if (!_showHowToPlay)
            {
                GUI.color = new Color(0.72f, 0.88f, 0.96f, 0.78f * _menuFade);
                GUI.Label(
                    new Rect(0f, sh - 44f, sw, 28f),
                    "Boş su damlacıklarına tıklayıp onları dağıtabilirsin",
                    _hintStyle);
            }

            // Background empty-glass click ripple
            if (mainInteractive &&
                Event.current != null &&
                Event.current.type == EventType.MouseDown &&
                Event.current.button == 0)
            {
                Vector2 mouse = Event.current.mousePosition;
                _ripples.Add(new WaterRipple
                {
                    Center = mouse,
                    StartRadius = 6f,
                    EndRadius = 56f,
                    Age = 0f,
                    Lifetime = 0.52f,
                    Tint = new Color(0.62f, 0.90f, 1f, 0.55f)
                });
            }

            // How To Play frosted glass modal
            if (_howToPlayFade > 0.01f)
            {
                DrawHowToPlayModal(sw, sh, _howToPlayFade * _menuFade);
            }

            // Escape closes How-To-Play modal
            if (_showHowToPlay &&
                Event.current != null &&
                Event.current.type == EventType.KeyDown &&
                Event.current.keyCode == KeyCode.Escape)
            {
                _showHowToPlay = false;
                Event.current.Use();
            }

            GUI.color = prevColor;
        }

        private void StepSimulation(float dt)
        {
            _elapsed += dt;

            float targetHowTo = _showHowToPlay ? 1f : 0f;
            _howToPlayFade = Mathf.MoveTowards(_howToPlayFade, targetHowTo, dt * 6.5f);

            if (_isStartingTransition)
            {
                _startTransitionElapsed += dt;
                _menuFade = Mathf.Clamp01(1f - _startTransitionElapsed / 0.34f);
                if (_startTransitionElapsed >= 0.34f)
                {
                    _isOpen = false;
                    IsMenuOpen = false;
                    if (buildController != null)
                        buildController.InputBlocked = false;
                    return;
                }
            }

            float sw = Mathf.Max(400f, Screen.width);
            float sh = Mathf.Max(300f, Screen.height);

            // Spawn fresh ambient droplets if below target count
            _spawnCooldown -= dt;
            if (_ambientDroplets.Count < 13 && _spawnCooldown <= 0f)
            {
                SpawnAmbientDroplet(sw, sh, randomY: false);
                _spawnCooldown = Random.Range(0.45f, 1.05f);
            }

            // Drift ambient droplets gently down the glass
            for (int i = _ambientDroplets.Count - 1; i >= 0; i--)
            {
                AmbientDroplet d = _ambientDroplets[i];
                d.SpawnProgress = Mathf.MoveTowards(d.SpawnProgress, 1f, dt * 2.2f);
                d.WobblePhase += dt * (1.2f + d.Radius * 0.012f);
                d.Position.y += d.FallSpeed * dt;
                d.Position.x += Mathf.Sin(d.WobblePhase) * d.WobbleAmp * dt;

                if (d.Position.y - d.Radius > sh + 24f)
                {
                    _ambientDroplets.RemoveAt(i);
                    continue;
                }

                _ambientDroplets[i] = d;
            }

            // Update splash micro-droplets with water gravity & glass drag
            for (int i = _splashParticles.Count - 1; i >= 0; i--)
            {
                SplashParticle p = _splashParticles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    _splashParticles.RemoveAt(i);
                    continue;
                }

                p.Velocity *= Mathf.Pow(0.14f, dt);
                p.Velocity.y += 165f * dt;
                p.Position += p.Velocity * dt;
                _splashParticles[i] = p;
            }

            // Update expanding water ripples
            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                WaterRipple r = _ripples[i];
                r.Age += dt;
                if (r.Age >= r.Lifetime)
                {
                    _ripples.RemoveAt(i);
                    continue;
                }

                _ripples[i] = r;
            }
        }

        private void SeedInitialAmbientDroplets(float sw, float sh)
        {
            _ambientDroplets.Clear();
            for (int i = 0; i < 12; i++)
            {
                SpawnAmbientDroplet(sw, sh, randomY: true);
            }
        }

        private void SpawnAmbientDroplet(float sw, float sh, bool randomY)
        {
            float radius = Random.Range(16f, 36f);
            Vector2 pos = Vector2.zero;

            // Try to place away from the center main menu cluster
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float x = Random.Range(radius + 20f, sw - radius - 20f);
                float y = randomY
                    ? Random.Range(radius + 20f, sh - radius - 40f)
                    : Random.Range(-radius * 0.5f, sh * 0.26f);
                pos = new Vector2(x, y);

                bool overlapsTitle = y < sh * 0.28f && Mathf.Abs(x - sw * 0.5f) < 260f;
                bool overlapsCenterButtons = Mathf.Abs(y - sh * 0.57f) < 120f && Mathf.Abs(x - sw * 0.5f) < 330f;
                if (!overlapsTitle && !overlapsCenterButtons)
                    break;
            }

            Color[] palette =
            {
                new Color(0.46f, 0.88f, 1f, 1f),
                new Color(0.28f, 0.95f, 0.90f, 1f),
                new Color(0.60f, 0.82f, 1f, 1f),
                new Color(0.42f, 0.92f, 0.96f, 1f)
            };

            _ambientDroplets.Add(new AmbientDroplet
            {
                Position = pos,
                Radius = radius,
                FallSpeed = Random.Range(6f, 18f) * (radius / 26f),
                WobblePhase = Random.Range(0f, Mathf.PI * 2f),
                WobbleAmp = Random.Range(4f, 12f),
                SpawnProgress = randomY ? 1f : 0.01f,
                HoverAmount = 0f,
                Tint = palette[Random.Range(0, palette.Length)]
            });
        }

        private void DrawAmbientDroplets(float masterAlpha, bool interactive, float dt)
        {
            Vector2 mouse = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            bool mouseClick = interactive &&
                Event.current != null &&
                Event.current.type == EventType.MouseDown &&
                Event.current.button == 0;

            for (int i = _ambientDroplets.Count - 1; i >= 0; i--)
            {
                AmbientDroplet d = _ambientDroplets[i];
                float spawnScale = d.SpawnProgress * d.SpawnProgress * (3f - 2f * d.SpawnProgress);
                float baseR = d.Radius * spawnScale;
                bool hovered = interactive && Vector2.Distance(mouse, d.Position) <= baseR + 6f;

                if (Event.current != null && Event.current.type == EventType.Repaint)
                {
                    d.HoverAmount = Mathf.MoveTowards(d.HoverAmount, hovered ? 1f : 0f, dt * 10f);
                    _ambientDroplets[i] = d;
                }

                if (mouseClick && hovered)
                {
                    SpawnBurst(d.Position, d.Radius, d.Tint, Mathf.RoundToInt(Mathf.Lerp(7f, 13f, d.Radius / 36f)));
                    _ambientDroplets.RemoveAt(i);
                    _poppedCount++;
                    Event.current.Use();
                    continue;
                }

                float wobble = Mathf.Sin(d.WobblePhase * 1.4f) * 0.045f + d.HoverAmount * 0.08f;
                float rx = baseR * (1f + wobble) * (1f + d.HoverAmount * 0.14f);
                float ry = baseR * (1f - wobble * 0.8f) * (1f + d.HoverAmount * 0.14f);

                DrawDropletSprite(
                    d.Position,
                    rx,
                    ry,
                    d.Tint,
                    (0.62f + d.HoverAmount * 0.30f) * spawnScale * masterAlpha,
                    0.22f + d.HoverAmount * 0.25f);
            }
        }

        private bool DrawMenuDroplet(
            Vector2 center,
            float baseRadius,
            string label,
            Color accent,
            GUIStyle labelStyle,
            float masterAlpha,
            bool interactive,
            ref float hoverAmount,
            float dt)
        {
            Vector2 mouse = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            bool isHovered = interactive && Vector2.Distance(mouse, center) <= baseRadius * 1.04f;

            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                hoverAmount = Mathf.MoveTowards(hoverAmount, isHovered ? 1f : 0f, dt * 8.5f);
            }

            float smoothHover = hoverAmount * hoverAmount * (3f - 2f * hoverAmount);
            float breath = Mathf.Sin(_elapsed * 2.2f + baseRadius * 0.1f) * 0.025f;
            float scale = 1f + smoothHover * 0.11f;
            float rx = baseRadius * scale * (1f + breath);
            float ry = baseRadius * scale * (1f - breath * 0.85f);

            // Soft luminous halo behind droplet
            float haloR = baseRadius * (1.85f + smoothHover * 0.35f);
            GUI.color = new Color(accent.r, accent.g, accent.b, (0.20f + smoothHover * 0.30f) * masterAlpha);
            GUI.DrawTexture(
                new Rect(center.x - haloR, center.y - haloR, haloR * 2f, haloR * 2f),
                _softGlowTex);

            // Glossy glass droplet sprite
            DrawDropletSprite(
                center,
                rx,
                ry,
                accent,
                (0.92f + smoothHover * 0.08f) * masterAlpha,
                0.45f + smoothHover * 0.42f);

            // Crisp readable label with subtle shadow
            Rect labelRect = new Rect(center.x - rx * 0.92f, center.y - ry * 0.55f, rx * 1.84f, ry * 1.10f);
            GUI.color = new Color(0f, 0.04f, 0.09f, 0.72f * masterAlpha);
            GUI.Label(new Rect(labelRect.x, labelRect.y + 2f, labelRect.width, labelRect.height), label, labelStyle);

            GUI.color = new Color(
                Mathf.Lerp(0.94f, 1f, smoothHover),
                Mathf.Lerp(0.98f, 1f, smoothHover),
                1f,
                masterAlpha);
            GUI.Label(labelRect, label, labelStyle);

            if (interactive &&
                isHovered &&
                Event.current != null &&
                Event.current.type == EventType.MouseDown &&
                Event.current.button == 0)
            {
                Event.current.Use();
                return true;
            }

            return false;
        }

        private void DrawDropletSprite(
            Vector2 center,
            float rx,
            float ry,
            Color tint,
            float alpha,
            float specBoost)
        {
            if (alpha <= 0.004f || rx <= 1f || ry <= 1f)
                return;

            // Soft contact shadow slightly below-right
            GUI.color = new Color(0f, 0.02f, 0.06f, 0.38f * alpha);
            GUI.DrawTexture(
                new Rect(center.x - rx * 1.06f + 3f, center.y - ry * 0.96f + 7f, rx * 2.12f, ry * 2.12f),
                _softGlowTex);

            // Colored translucent droplet body
            GUI.color = new Color(tint.r, tint.g, tint.b, alpha);
            GUI.DrawTexture(
                new Rect(center.x - rx, center.y - ry, rx * 2f, ry * 2f),
                _dropletBodyTex);

            // Crisp white specular crescent + bottom caustic highlight
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(specBoost) * alpha);
            GUI.DrawTexture(
                new Rect(center.x - rx, center.y - ry, rx * 2f, ry * 2f),
                _dropletHighlightTex);
        }

        private void DrawRipples(float masterAlpha)
        {
            for (int i = 0; i < _ripples.Count; i++)
            {
                WaterRipple r = _ripples[i];
                float t = Mathf.Clamp01(r.Age / Mathf.Max(0.01f, r.Lifetime));
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float radius = Mathf.Lerp(r.StartRadius, r.EndRadius, eased);
                float a = (1f - t) * (1f - t) * r.Tint.a * masterAlpha;

                GUI.color = new Color(r.Tint.r, r.Tint.g, r.Tint.b, a);
                GUI.DrawTexture(
                    new Rect(r.Center.x - radius, r.Center.y - radius, radius * 2f, radius * 2f),
                    _rippleRingTex);
            }
        }

        private void DrawSplashParticles(float masterAlpha)
        {
            for (int i = 0; i < _splashParticles.Count; i++)
            {
                SplashParticle p = _splashParticles[i];
                float t = Mathf.Clamp01(p.Age / Mathf.Max(0.01f, p.Lifetime));
                float a = (1f - t) * masterAlpha;
                float r = p.Radius * Mathf.Lerp(1f, 0.32f, t);

                DrawDropletSprite(p.Position, r, r * 1.08f, p.Tint, a * 0.92f, 0.65f);
            }
        }

        private void DrawTitle(float sw, float sh, float alpha)
        {
            float titleTop = Mathf.Clamp(sh * 0.09f, 34f, 82f);

            // Subtle glow behind title
            GUI.color = new Color(0.18f, 0.92f, 0.95f, 0.18f * alpha);
            GUI.DrawTexture(new Rect(sw * 0.5f - 240f, titleTop - 22f, 480f, 110f), _softGlowTex);

            // Shadow + crisp title
            Rect titleRect = new Rect(0f, titleTop, sw, 68f);
            GUI.color = new Color(0f, 0.03f, 0.08f, 0.78f * alpha);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 3f, titleRect.width, titleRect.height), "GLASSFALL", _titleStyle);
            GUI.color = new Color(0.94f, 0.99f, 1f, alpha);
            GUI.Label(titleRect, "GLASSFALL", _titleStyle);

            GUI.color = new Color(0.56f, 0.90f, 0.98f, 0.85f * alpha);
            GUI.Label(
                new Rect(0f, titleTop + 62f, sw, 26f),
                "CAM ÜZERİNDE YAŞAYAN SUYUN AKIŞI",
                _subtitleStyle);
        }

        private void DrawHowToPlayModal(float sw, float sh, float alpha)
        {
            // Dim backdrop
            GUI.color = new Color(0.01f, 0.02f, 0.05f, 0.65f * alpha);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            float w = Mathf.Min(640f, sw - 64f);
            float h = Mathf.Min(420f, sh - 72f);
            Rect box = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f, w, h);

            // Soft glow + frosted modal shell
            GUI.color = new Color(0.24f, 0.82f, 1f, 0.18f * alpha);
            GUI.DrawTexture(new Rect(box.x - 26f, box.y - 26f, box.width + 52f, box.height + 52f), _softGlowTex);

            GUI.color = new Color(1f, 1f, 1f, 0.97f * alpha);
            GUI.DrawTexture(box, _modalShellTex);

            GUI.color = new Color(0.86f, 0.98f, 1f, alpha);
            GUI.Label(new Rect(box.x, box.y + 24f, box.width, 38f), "NASIL OYNANIR", _modalHeaderStyle);

            float itemX = box.x + 34f;
            float itemW = box.width - 68f;
            float y = box.y + 80f;

            DrawHowToRow(
                new Rect(itemX, y, itemW, 56f),
                "HAREKET & ISLAK İZ   (WASD / Ok Tuşları)",
                "Cam üzerinde kayarak arkanda ıslak iz bırak. Islak zeminden geçen arklar çok daha güçlü vurur.",
                new Color(0.24f, 0.96f, 0.88f, alpha),
                alpha);
            y += 64f;

            DrawHowToRow(
                new Rect(itemX, y, itemW, 56f),
                "BÖLÜN & IŞIK ARKI   (SPACE / Sol Tık)",
                "İkiye bölündüğünde iki damla arasında elektrik-su arkı oluşur; düşmanları bu ark ile kes.",
                new Color(0.42f, 0.80f, 1f, alpha),
                alpha);
            y += 64f;

            DrawHowToRow(
                new Rect(itemX, y, itemW, 56f),
                "SNAP-MERGE PATLAMASI   (Hızlı Birleşme)",
                "Bölünmüş damlaları hızlıca tekrar birleştirerek çevrendeki tehditleri iten şok dalgası patlat.",
                new Color(1f, 0.84f, 0.36f, alpha),
                alpha);
            y += 64f;

            DrawHowToRow(
                new Rect(itemX, y, itemW, 56f),
                "KÜTLE & SAFLIK   (Yağmur Damlaları)",
                "Nötr ve yağmur damlalarını toplayarak büyü, kirlilikten arın ve her karşılaşma sonrası yeni kart seç.",
                new Color(0.68f, 0.92f, 1f, alpha),
                alpha);

            // Back button pill
            Rect closeRect = new Rect(box.x + (box.width - 170f) * 0.5f, box.yMax - 58f, 170f, 36f);
            bool hoverClose = closeRect.Contains(Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity);
            GUI.color = new Color(0.22f, 0.88f, 0.96f, (hoverClose ? 0.38f : 0.20f) * alpha);
            GUI.DrawTexture(closeRect, _pillTex);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (GUI.Button(closeRect, "GERİ DÖN", _closeButtonStyle))
            {
                _showHowToPlay = false;
            }
        }

        private void DrawHowToRow(Rect rect, string title, string body, Color accent, float alpha)
        {
            GUI.color = accent;
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 22f), title, _modalItemTitleStyle);
            GUI.color = new Color(0.80f, 0.90f, 0.97f, 0.92f * alpha);
            GUI.Label(new Rect(rect.x, rect.y + 22f, rect.width, 34f), body, _modalItemBodyStyle);
        }

        private void SpawnBurst(Vector2 center, float sourceRadius, Color tint, int count)
        {
            // Two layered expanding ripples
            _ripples.Add(new WaterRipple
            {
                Center = center,
                StartRadius = sourceRadius * 0.45f,
                EndRadius = sourceRadius * 2.8f,
                Age = 0f,
                Lifetime = 0.55f,
                Tint = new Color(tint.r, tint.g, tint.b, 0.85f)
            });
            _ripples.Add(new WaterRipple
            {
                Center = center,
                StartRadius = sourceRadius * 0.2f,
                EndRadius = sourceRadius * 1.9f,
                Age = 0f,
                Lifetime = 0.40f,
                Tint = new Color(1f, 1f, 1f, 0.65f)
            });

            // Radial flying micro-droplets
            for (int i = 0; i < count; i++)
            {
                float angle = (Mathf.PI * 2f * i / Mathf.Max(1, count)) + Random.Range(-0.28f, 0.28f);
                float speed = Random.Range(110f, 290f) * Mathf.Clamp(sourceRadius / 28f, 0.75f, 1.8f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                _splashParticles.Add(new SplashParticle
                {
                    Position = center + dir * (sourceRadius * Random.Range(0.15f, 0.55f)),
                    Velocity = dir * speed + new Vector2(0f, Random.Range(-45f, 15f)),
                    Radius = Random.Range(4.5f, Mathf.Clamp(sourceRadius * 0.28f, 6f, 13f)),
                    Age = 0f,
                    Lifetime = Random.Range(0.45f, 0.85f),
                    Tint = tint
                });
            }
        }

        private static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 54,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = Color.white;

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _subtitleStyle.normal.textColor = Color.white;

            _dropletLabelLargeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 23,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _dropletLabelLargeStyle.normal.textColor = Color.white;

            _dropletLabelMedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _dropletLabelMedStyle.normal.textColor = Color.white;

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            _hintStyle.normal.textColor = Color.white;

            _counterStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _counterStyle.normal.textColor = Color.white;

            _modalHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _modalHeaderStyle.normal.textColor = Color.white;

            _modalItemTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _modalItemTitleStyle.normal.textColor = Color.white;

            _modalItemBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
            _modalItemBodyStyle.normal.textColor = Color.white;

            _closeButtonStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _closeButtonStyle.normal.textColor = Color.white;
        }

        private static void EnsureTextures()
        {
            if (_dropletBodyTex != null)
                return;

            BuildDropletTextures(128);
            _rippleRingTex = CreateRippleTexture(128);
            _softGlowTex = CreateSoftGlowTexture(128);
            _modalShellTex = CreateRoundedGlassShell(256, 180, 18f);
            _pillTex = CreateRoundedGlassShell(128, 36, 16f);
        }

        private static void BuildDropletTextures(int size)
        {
            _dropletBodyTex = CreateTexture("Glassfall_MenuDropletBody", size, size);
            _dropletHighlightTex = CreateTexture("Glassfall_MenuDropletHighlight", size, size);

            Color[] body = new Color[size * size];
            Color[] hi = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                // Texture2D y=0 is bottom, y=size-1 is top
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    int idx = y * size + x;

                    float mask = 1f - SmoothStep01(0.88f, 0.94f, dist);
                    if (mask <= 0.001f)
                    {
                        body[idx] = Color.clear;
                        hi[idx] = Color.clear;
                        continue;
                    }

                    // Fresnel glass rim (thick bright edge, translucent dark-glass center)
                    float fresnel = Mathf.Pow(Mathf.Clamp01(dist / 0.90f), 2.3f);
                    float innerDepth = 0.24f + fresnel * 0.70f;
                    float rimLine = Mathf.Exp(-Mathf.Pow((dist - 0.87f) * 24f, 2f)) * 0.72f;

                    // Bottom-right internal caustic focus (light refracted through droplet)
                    float causticDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.24f, -0.36f));
                    float caustic = Mathf.Exp(-causticDist * causticDist * 4.5f) * 0.42f;

                    float bLum = Mathf.Clamp01(0.40f + fresnel * 0.52f + caustic * 0.45f + rimLine * 0.30f);
                    body[idx] = new Color(bLum, bLum, bLum, Mathf.Clamp01(innerDepth + rimLine * 0.4f) * mask);

                    // Top-left glossy specular crescent + tiny secondary dot
                    float spec1 = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.34f, 0.36f)) * 4.6f, 2f)) * 0.92f;
                    float spec2 = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.14f, 0.52f)) * 9.5f, 2f)) * 0.55f;
                    float bottomRimGlint = Mathf.Exp(-Mathf.Pow((dist - 0.78f) * 18f, 2f)) *
                        SmoothStep01(0.05f, 0.75f, -ny + nx * 0.4f) * 0.55f;

                    float hiAlpha = Mathf.Clamp01(spec1 + spec2 + bottomRimGlint) * mask;
                    hi[idx] = new Color(1f, 1f, 1f, hiAlpha);
                }
            }

            _dropletBodyTex.SetPixels(body);
            _dropletBodyTex.Apply(false, true);

            _dropletHighlightTex.SetPixels(hi);
            _dropletHighlightTex.Apply(false, true);
        }

        private static Texture2D CreateRippleTexture(int size)
        {
            Texture2D tex = CreateTexture("Glassfall_MenuRipple", size, size);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float ring = Mathf.Exp(-Mathf.Pow((dist - 0.84f) * 16f, 2f));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, ring);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateSoftGlowTexture(int size)
        {
            Texture2D tex = CreateTexture("Glassfall_MenuSoftGlow", size, size);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Exp(-r2 * 4.2f) * (1f - SmoothStep01(0.75f, 1f, Mathf.Sqrt(r2)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateRoundedGlassShell(int w, int h, float radius)
        {
            Texture2D tex = CreateTexture($"Glassfall_MenuShell_{w}x{h}", w, h);
            Color[] pixels = new Color[w * h];
            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float px = x - w * 0.5f + 0.5f;
                    float qx = Mathf.Abs(px) - (halfW - radius);
                    float qy = Mathf.Abs(py) - (halfH - radius);
                    float sd = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                    float mask = 1f - SmoothStep01(-1.1f, 1.0f, sd);
                    if (mask <= 0.001f)
                    {
                        pixels[y * w + x] = Color.clear;
                        continue;
                    }

                    float border = SmoothStep01(-2.4f, -0.8f, sd) * (1f - SmoothStep01(-0.4f, 0.9f, sd));
                    Color body = Color.Lerp(
                        new Color(0.032f, 0.064f, 0.118f, 0.94f),
                        new Color(0.072f, 0.132f, 0.215f, 0.92f),
                        v);
                    pixels[y * w + x] = new Color(
                        Mathf.Clamp01(body.r + border * 0.35f),
                        Mathf.Clamp01(body.g + border * 0.58f),
                        Mathf.Clamp01(body.b + border * 0.72f),
                        body.a * mask);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D CreateTexture(string name, int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }
    }
}
