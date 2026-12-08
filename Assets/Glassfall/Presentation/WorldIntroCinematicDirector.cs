using System.Collections.Generic;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Meta;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Phase 1 "Droplet Birth" world intro (4.4s, skippable with SPACE / CLICK / ESC):
    /// a tiny seed droplet slides down the glass leaving a real wet trail, stops at the
    /// spawn point, awakens with two meniscus light rings, and the real player droplet
    /// organically manifests (0.28 → 1.00) before control and the Bond Form choice open.
    /// Driven by the pure <see cref="WorldIntroCinematicTimeline"/>. Never runs in batch mode.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldIntroCinematicDirector : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const float SkipInputGraceSeconds = 0.25f;

        private static WorldIntroCinematicDirector _instance;
        private static int _finishedFrame = -1;

        /// <summary>True from the request until the intro completes or is skipped.</summary>
        public static bool IsIntroActive => _instance != null && _instance._active;
        /// <summary>True on the frame the intro ended (guards ESC/click from leaking into pause/menus).</summary>
        public static bool WasFinishedThisFrame => _finishedFrame == Time.frameCount;
        public static WorldIntroCinematicDirector Instance => _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _finishedFrame = -1;
        }

        private bool _active;
        private bool _started;
        private float _elapsed;
        private float _startedAtUnscaled;
        private WorldIntroStage _lastStage = WorldIntroStage.Inactive;
        private WorldCampaignSpec _spec;
        private MicroRunController _run;
        private DropletSplitSystem _split;
        private DropletVisual _playerVisual;
        private WetnessField _wetness;
        private WorldCameraFollow _cameraFollow;
        private bool _cameraOverridden;
        private Vector2 _spawnPos;
        private Vector2 _lastSeedPos;
        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>(8);

        private GameObject _seedObject;
        private SpriteRenderer _seedRenderer;
        private LineRenderer[] _rings;
        private Material _lineMat;
        private Texture2D _seedTex;
        private Sprite _seedSprite;
        private Texture2D _vignetteTex;

        private GUIStyle _titleStyle;
        private GUIStyle _whisperStyle;
        private GUIStyle _hintStyle;

        public float ElapsedSeconds => _elapsed;
        public bool HasStarted => _started;

        public static void RequestIntro(MicroRunController run, WorldCampaignId world)
        {
            if (!Application.isPlaying || Application.isBatchMode)
                return;

            if (_instance == null)
            {
                _instance = FindAnyObjectByType<WorldIntroCinematicDirector>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("GlassfallWorldIntroCinematic");
                    _instance = go.AddComponent<WorldIntroCinematicDirector>();
                }
            }

            _instance.Arm(run, world);
        }

        /// <summary>Immediately and cleanly ends the intro (restores droplet, clears visuals).</summary>
        public static void SkipActiveIntro()
        {
            if (_instance != null && _instance._active)
                _instance.Finish();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
                return;
            }

            _instance = this;
        }

        private void Arm(MicroRunController run, WorldCampaignId world)
        {
            if (_active)
                Finish();

            _run = run;
            _spec = WorldCampaignRules.GetSpec(world);
            _active = true;
            _started = false;
            _elapsed = 0f;
            _lastStage = WorldIntroStage.Inactive;
        }

        private static bool IsWaitingForMenus =>
            MainMenuCanvasController.IsMenuOpen ||
            MainMenuOverlay.IsMenuOpen ||
            WorldSelectOverlay.IsOpen;

        private void Update()
        {
            if (!_active)
                return;

            if (IsWaitingForMenus)
                return;

            if (!_started)
                StartSequence();

            if (PauseMenuOverlay.IsPaused)
                return;

            if (Time.unscaledTime - _startedAtUnscaled >= SkipInputGraceSeconds && IsSkipPressed())
            {
                Finish();
                return;
            }

            _elapsed += Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            StepSequence();
        }

        private static bool IsSkipPressed()
        {
            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.escapeKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame))
            {
                return true;
            }

            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        }

        private void StartSequence()
        {
            _started = true;
            _startedAtUnscaled = Time.unscaledTime;
            _elapsed = 0f;

            if (_run == null)
                _run = FindAnyObjectByType<MicroRunController>();
            _split = FindAnyObjectByType<DropletSplitSystem>();
            _wetness = FindAnyObjectByType<WetnessField>();

            DropletController primary = _split != null ? _split.PrimaryController : FindAnyObjectByType<DropletController>();
            _spawnPos = primary != null ? (Vector2)primary.transform.position : Vector2.zero;
            _lastSeedPos = WorldIntroCinematicTimeline.EvaluateSeedPosition(_spawnPos, 0f);

            HidePlayerDroplet(primary);
            EnsureVisuals();
            BeginCameraPan();
            StepSequence();
        }

        private void StepSequence()
        {
            WorldIntroStage stage = WorldIntroCinematicTimeline.EvaluateStage(_elapsed, out _);
            if (stage != _lastStage)
            {
                OnStageEntered(stage);
                _lastStage = stage;
            }

            if (stage == WorldIntroStage.Complete)
            {
                Finish();
                return;
            }

            // Seed droplet
            Vector2 seedPos = WorldIntroCinematicTimeline.EvaluateSeedPosition(_spawnPos, _elapsed);
            float seedScale = WorldIntroCinematicTimeline.EvaluateSeedScale(_elapsed);
            float seedAlpha = WorldIntroCinematicTimeline.EvaluateSeedAlpha(_elapsed);
            if (_seedObject != null)
            {
                _seedObject.transform.position = new Vector3(seedPos.x, seedPos.y, 0f);
                _seedObject.transform.localScale = Vector3.one * seedScale;
                Color c = Color.Lerp(Color.white, _spec.AccentColor, 0.35f);
                c.a = seedAlpha;
                _seedRenderer.color = c;
            }

            // Real wet trail while sliding
            if (stage == WorldIntroStage.SeedSlideDown && _wetness != null)
            {
                float dist = Vector2.Distance(seedPos, _lastSeedPos);
                int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.12f), 1, 8);
                for (int i = 1; i <= steps; i++)
                    _wetness.DepositWorld(Vector2.Lerp(_lastSeedPos, seedPos, i / (float)steps), 0.16f, 0.55f);
            }

            _lastSeedPos = seedPos;
            UpdateCameraPan();

            // Meniscus awakening rings
            if (_rings != null)
            {
                for (int r = 0; r < _rings.Length; r++)
                {
                    float radius = WorldIntroCinematicTimeline.EvaluateAwakeningRingRadius(_elapsed, r);
                    float alpha = WorldIntroCinematicTimeline.EvaluateAwakeningRingAlpha(_elapsed, r);
                    LineRenderer lr = _rings[r];
                    lr.enabled = radius > 0.01f && alpha > 0.01f;
                    if (!lr.enabled)
                        continue;

                    Color ringColor = r == 0 ? _spec.AccentColor : _spec.SecondaryColor;
                    ringColor.a = alpha * 0.9f;
                    lr.startColor = ringColor;
                    lr.endColor = ringColor;
                    lr.widthMultiplier = Mathf.Lerp(0.02f, 0.08f, alpha);
                    for (int i = 0; i < lr.positionCount; i++)
                    {
                        float a = i / (float)lr.positionCount * Mathf.PI * 2f;
                        float wobble = 1f + Mathf.Sin(a * 5f + _elapsed * 9f) * 0.03f;
                        lr.SetPosition(i, new Vector3(
                            _spawnPos.x + Mathf.Cos(a) * radius * wobble,
                            _spawnPos.y + Mathf.Sin(a) * radius * wobble,
                            0f));
                    }
                }
            }

            // Real droplet organic manifest
            float playerScale = WorldIntroCinematicTimeline.EvaluatePlayerDropletScale(_elapsed);
            if (playerScale > 0f)
            {
                ShowPlayerRenderers();
                if (_playerVisual != null)
                    _playerVisual.SetPresentationScaleMultiplier(playerScale);
            }
            else if (_playerVisual != null)
            {
                _playerVisual.SetPresentationScaleMultiplier(0.01f);
            }
        }

        private void OnStageEntered(WorldIntroStage stage)
        {
            switch (stage)
            {
                case WorldIntroStage.SeedSlideDown:
                    GlassfallAudioDirector.PlayWorldIntroSlide();
                    break;
                case WorldIntroStage.AwakeningPulse:
                    GlassfallAudioDirector.PlayWorldIntroAwaken();
                    CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                    if (vfx != null)
                    {
                        vfx.PlayHitSparks(_spawnPos, _spec.AccentColor, 6, 0.75f);
                        vfx.PlayHitSparks(_spawnPos, _spec.SecondaryColor, 4, 0.55f);
                    }
                    break;
                case WorldIntroStage.DropletManifest:
                    ShowPlayerRenderers();
                    if (_playerVisual != null)
                    {
                        _playerVisual.SetPresentationScaleMultiplier(WorldIntroCinematicTimeline.ManifestStartScale);
                        _playerVisual.ReinitializeFromCurrentState();
                    }
                    CombatVfxDirector manifestVfx = CombatVfxDirector.GetOrCreate();
                    if (manifestVfx != null)
                        manifestVfx.PlayHitSparks(_spawnPos, Color.white, 4, 0.45f);
                    break;
            }
        }

        /// <summary>Starts the top→bottom camera pan: snaps the camera high on the seed, slightly zoomed in.</summary>
        private void BeginCameraPan()
        {
            _cameraFollow = FindAnyObjectByType<WorldCameraFollow>();
            if (_cameraFollow == null)
                return;

            Vector2 focus = WorldIntroCinematicTimeline.EvaluateCameraFocus(_spawnPos, 0f);
            float ortho = _cameraFollow.BaseOrthoSize * WorldIntroCinematicTimeline.EvaluateCameraZoom(0f);
            _cameraFollow.SetBossCinematicOverride(focus, ortho, 9f, clampToBounds: true);
            _cameraOverridden = true;

            Camera cam = _cameraFollow.GetComponent<Camera>();
            Transform camTransform = _cameraFollow.transform;
            camTransform.position = new Vector3(focus.x, focus.y, camTransform.position.z);
            if (cam != null && cam.orthographic)
                cam.orthographicSize = Mathf.Max(2.2f, ortho);
        }

        private void UpdateCameraPan()
        {
            if (!_cameraOverridden || _cameraFollow == null)
                return;

            Vector2 focus = WorldIntroCinematicTimeline.EvaluateCameraFocus(_spawnPos, _elapsed);
            float ortho = _cameraFollow.BaseOrthoSize * WorldIntroCinematicTimeline.EvaluateCameraZoom(_elapsed);
            _cameraFollow.SetBossCinematicOverride(focus, ortho, 9f, clampToBounds: true);
        }

        private void ReleaseCamera()
        {
            if (_cameraOverridden && _cameraFollow != null)
                _cameraFollow.ClearBossCinematicOverride();
            _cameraOverridden = false;
            _cameraFollow = null;
        }

        private void HidePlayerDroplet(DropletController primary)
        {
            _hiddenRenderers.Clear();
            _playerVisual = null;
            if (primary == null)
                return;

            _playerVisual = primary.GetComponent<DropletVisual>();
            if (_playerVisual == null)
                _playerVisual = primary.GetComponentInChildren<DropletVisual>();
            Renderer[] renderers = primary.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].enabled)
                {
                    renderers[i].enabled = false;
                    _hiddenRenderers.Add(renderers[i]);
                }
            }

            if (_playerVisual != null)
            {
                _playerVisual.SetPresentationScaleMultiplier(0.01f);
                _playerVisual.ReinitializeFromCurrentState();
            }
        }

        private void ShowPlayerRenderers()
        {
            if (_hiddenRenderers.Count == 0)
                return;

            for (int i = 0; i < _hiddenRenderers.Count; i++)
            {
                if (_hiddenRenderers[i] != null)
                    _hiddenRenderers[i].enabled = true;
            }

            _hiddenRenderers.Clear();
        }

        private void Finish()
        {
            if (!_active)
                return;

            _active = false;
            _started = false;
            _finishedFrame = Time.frameCount;
            ReleaseCamera();
            ShowPlayerRenderers();
            if (_playerVisual != null)
            {
                _playerVisual.SetPresentationScaleMultiplier(1f);
                _playerVisual.ReinitializeFromCurrentState();
            }

            if (_seedObject != null)
                _seedObject.SetActive(false);
            if (_rings != null)
            {
                for (int i = 0; i < _rings.Length; i++)
                {
                    if (_rings[i] != null)
                        _rings[i].enabled = false;
                }
            }
        }

        private void EnsureVisuals()
        {
            if (_lineMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null)
                    shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    _lineMat = new Material(shader);
            }

            if (_seedObject == null)
            {
                _seedTex = CreateSeedTexture(64);
                _seedSprite = Sprite.Create(_seedTex, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 64f);
                _seedObject = new GameObject("WorldIntroSeedDroplet");
                _seedObject.transform.SetParent(transform, false);
                _seedRenderer = _seedObject.AddComponent<SpriteRenderer>();
                _seedRenderer.sprite = _seedSprite;
                if (_lineMat != null)
                    _seedRenderer.sharedMaterial = _lineMat;
                ApplySorting(_seedRenderer, 40);
            }

            _seedObject.SetActive(true);

            if (_rings == null)
            {
                _rings = new LineRenderer[2];
                for (int r = 0; r < 2; r++)
                {
                    GameObject go = new GameObject($"WorldIntroMeniscusRing{r}");
                    go.transform.SetParent(transform, false);
                    LineRenderer lr = go.AddComponent<LineRenderer>();
                    lr.useWorldSpace = true;
                    lr.loop = true;
                    lr.positionCount = 48;
                    lr.numCornerVertices = 2;
                    if (_lineMat != null)
                        lr.sharedMaterial = _lineMat;
                    ApplySorting(lr, 39);
                    lr.enabled = false;
                    _rings[r] = lr;
                }
            }
        }

        private static void ApplySorting(Renderer renderer, int order)
        {
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                renderer.sortingLayerName = DropletsSortingLayerName;
                renderer.sortingOrder = order;
            }
            else
            {
                renderer.sortingOrder = 60 + order;
            }
        }

        private static Texture2D CreateSeedTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] px = new Color[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float body = Mathf.Clamp01((1f - d) * 6f);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) * 9f) * 0.55f;
                    float hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-0.32f, 0.36f)) * 4.2f);
                    float a = Mathf.Clamp01(body * 0.38f + rim + hl * 0.8f);
                    float v = Mathf.Clamp01(0.72f + hl * 0.28f + rim * 0.2f);
                    px[y * size + x] = new Color(v, v, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        private void EnsureGuiResources()
        {
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 30,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _titleStyle.normal.textColor = Color.white;

                _whisperStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Italic,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
                _whisperStyle.normal.textColor = new Color(0.90f, 0.96f, 1f, 1f);

                _hintStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleRight
                };
                _hintStyle.normal.textColor = new Color(0.82f, 0.92f, 1f, 0.8f);
            }

            if (_vignetteTex == null)
            {
                const int size = 128;
                _vignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                Color[] px = new Color[size * size];
                float c = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - c) / c;
                        float dy = (y - c) / c;
                        float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.25f);
                        px[y * size + x] = new Color(0.01f, 0.02f, 0.05f, Mathf.SmoothStep(0.15f, 0.92f, d));
                    }
                }

                _vignetteTex.SetPixels(px);
                _vignetteTex.Apply(false, false);
            }
        }

        private void OnGUI()
        {
            if (!_active || !_started)
                return;

            EnsureGuiResources();
            GUI.depth = -160;
            Color prev = GUI.color;

            float alpha = WorldIntroCinematicTimeline.EvaluateOverlayAlpha(_elapsed);
            if (alpha <= 0.01f)
            {
                DrawSideBars();
                GUI.color = prev;
                return;
            }

            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignetteTex, ScaleMode.StretchToFill, true);
            DrawSideBars();

            float barW = Screen.width * WorldIntroCinematicTimeline.SideBarMaxCoverage *
                         WorldIntroCinematicTimeline.EvaluateSideBarClosure01(_elapsed);
            float w = Mathf.Min(900f, Screen.width - 40f - barW * 2f);
            float x = (Screen.width - w) * 0.5f;
            float top = Screen.height * 0.12f;

            Rect titleRect = new Rect(x, top, w, 42f);
            Color accent = _spec.AccentColor;
            GUI.color = new Color(accent.r, accent.g, accent.b, alpha * 0.35f);
            GUI.Label(new Rect(titleRect.x + 2f, titleRect.y + 2f, titleRect.width, titleRect.height), _spec.IntroTitleTr, _titleStyle);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(titleRect, _spec.IntroTitleTr, _titleStyle);

            GlassUiTheme.DrawPrismDivider(new Rect(x + w * 0.3f, top + 46f, w * 0.4f, 8f), accent, alpha);

            float whisperAlpha = alpha * Mathf.Clamp01((_elapsed - 0.25f) / 0.5f);
            GUI.color = new Color(1f, 1f, 1f, whisperAlpha);
            GUI.Label(new Rect(x, top + 58f, w, 48f), "“" + _spec.IntroWhisperTr + "”", _whisperStyle);

            GUI.color = new Color(1f, 1f, 1f, alpha * 0.85f);
            GUI.Label(new Rect(Screen.width - barW - 340f, Screen.height - 40f, 320f, 24f), "[SPACE / TIKLA / ESC]  ATLA", _hintStyle);

            GUI.color = prev;
        }

        /// <summary>Black cinematic bars narrowing the frame from the left and right, with a thin world-tinted meniscus edge.</summary>
        private void DrawSideBars()
        {
            float closure = WorldIntroCinematicTimeline.EvaluateSideBarClosure01(_elapsed);
            if (closure <= 0.001f)
                return;

            float barW = Mathf.Round(Screen.width * WorldIntroCinematicTimeline.SideBarMaxCoverage * closure);
            float h = Screen.height;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, barW, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width - barW, 0f, barW, h), Texture2D.whiteTexture);

            Color edge = Color.Lerp(_spec.AccentColor, Color.white, 0.35f);
            edge.a = 0.55f * closure;
            GUI.color = edge;
            GUI.DrawTexture(new Rect(barW - 1f, 0f, 1.5f, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width - barW - 0.5f, 0f, 1.5f, h), Texture2D.whiteTexture);
        }

        private void OnDisable()
        {
            if (_active)
                Finish();
        }

        private void OnDestroy()
        {
            if (_active)
                Finish();
            if (_instance == this)
                _instance = null;

            DestroySafe(_lineMat);
            DestroySafe(_seedSprite);
            DestroySafe(_seedTex);
            DestroySafe(_vignetteTex);
            _lineMat = null;
            _seedSprite = null;
            _seedTex = null;
            _vignetteTex = null;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
