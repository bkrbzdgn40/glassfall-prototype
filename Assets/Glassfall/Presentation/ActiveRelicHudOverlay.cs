using Glassfall.Gameplay.Relics;
using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Compact frosted-glass [Q] / [E] Active Relic Satchel HUD anchored beside
    /// the bottom-left Player Micro-HUD, with procedural 64x64 relic icons, cooldown
    /// sweep overlays, and brief Turkish activation callouts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActiveRelicHudOverlay : MonoBehaviour
    {
        private static Texture2D[] _relicIcons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (_relicIcons != null)
            {
                for (int i = 0; i < _relicIcons.Length; i++)
                {
                    if (_relicIcons[i] != null)
                        Object.DestroyImmediate(_relicIcons[i]);
                }
                _relicIcons = null;
            }
        }

        private ActiveRelicController _relicController;
        private MicroRunController _runController;
        private float _calloutRemaining;
        private string _calloutText = string.Empty;
        private Color _calloutColor = Color.white;

        private readonly int[] _cachedCdSeconds = { -1, -1 };
        private readonly string[] _cachedCdStrings = { string.Empty, string.Empty };

        private GUIStyle _keyStyle;
        private GUIStyle _cdStyle;
        private GUIStyle _calloutStyle;

        public static ActiveRelicHudOverlay EnsureInstalled(MicroRunController run, ActiveRelicController relics)
        {
            ActiveRelicHudOverlay existing = run != null
                ? run.GetComponent<ActiveRelicHudOverlay>()
                : FindAnyObjectByType<ActiveRelicHudOverlay>();
            if (existing == null)
            {
                GameObject host = run != null ? run.gameObject : new GameObject("GlassfallRelicHud");
                existing = host.AddComponent<ActiveRelicHudOverlay>();
            }
            existing.Bind(run, relics);
            return existing;
        }

        public void Bind(MicroRunController run, ActiveRelicController relics)
        {
            if (_relicController != null)
            {
                _relicController.RelicActivated -= HandleRelicActivated;
                _relicController.RelicEquipped -= HandleRelicEquipped;
            }

            _runController = run;
            _relicController = relics;

            if (_relicController != null)
            {
                _relicController.RelicActivated += HandleRelicActivated;
                _relicController.RelicEquipped += HandleRelicEquipped;
            }
        }

        private void OnDestroy()
        {
            if (_relicController != null)
            {
                _relicController.RelicActivated -= HandleRelicActivated;
                _relicController.RelicEquipped -= HandleRelicEquipped;
            }
        }

        private void HandleRelicActivated(int slot, RelicId id)
        {
            RelicSpec spec = RelicRules.GetSpec(id);
            _calloutText = $"✦ {spec.DisplayNameTr}!";
            _calloutColor = spec.AccentColor;
            _calloutRemaining = 1.45f;
        }

        private void HandleRelicEquipped(int slot, RelicId id)
        {
            RelicSpec spec = RelicRules.GetSpec(id);
            string key = slot == 0 ? "Q" : "E";
            _calloutText = $"★ YADİGÂR ALINDI [{key}]: {spec.DisplayNameTr}";
            _calloutColor = spec.IsBossCore ? new Color(1f, 0.84f, 0.28f, 1f) : spec.AccentColor;
            _calloutRemaining = 2.4f;
        }

        private void Update()
        {
            if (_calloutRemaining > 0f && !PauseMenuOverlay.IsPaused)
                _calloutRemaining = Mathf.Max(0f, _calloutRemaining - Time.unscaledDeltaTime);
        }

        private void OnGUI()
        {
            if (_relicController == null ||
                PauseMenuOverlay.IsPaused ||
                RunSummaryOverlay.IsSummaryOpen ||
                MainMenuCanvasController.IsMenuOpen ||
                MainMenuOverlay.IsMenuOpen ||
                MetaSkillTreeOverlay.IsOpen ||
                LiquidFormOverlay.IsOpen ||
                BossEncounterDirector.IsBossIntroActive)
            {
                return;
            }

            if (_runController != null &&
                (_runController.Phase == MicroRunPhase.ChooseBuild ||
                 _runController.Phase == MicroRunPhase.RewardChoice ||
                 _runController.Phase == MicroRunPhase.Failed ||
                 _runController.Phase == MicroRunPhase.Complete ||
                 _runController.IsChoosingNextRoom))
            {
                return;
            }

            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            EnsureStyles();

            if (_relicController.HasAnyRelic)
                DrawRelicSlots();

            if (_calloutRemaining > 0.01f && !string.IsNullOrEmpty(_calloutText))
                DrawCalloutBanner();
        }

        private void DrawRelicSlots()
        {
            const float slotSize = 46f;
            const float gap = 10f;
            float baseX = 296f;
            float baseY = Screen.height - slotSize - 14f;

            Color prev = GUI.color;
            for (int i = 0; i < RelicRules.SlotCount; i++)
            {
                RelicId id = _relicController.GetSlotRelic(i);
                Rect rect = new Rect(baseX + i * (slotSize + gap), baseY, slotSize, slotSize);

                if (id == RelicId.None)
                {
                    GlassUiTheme.DrawGlassPanel(rect, new Color(0.40f, 0.52f, 0.64f, 0.45f), topAccent: false);
                    GUI.color = new Color(0.65f, 0.78f, 0.88f, 0.55f);
                    GUI.Label(new Rect(rect.x, rect.y + 12f, rect.width, 20f), i == 0 ? "[Q]" : "[E]", _keyStyle);
                    continue;
                }

                RelicSpec spec = RelicRules.GetSpec(id);
                float cdRem = _relicController.GetCooldownRemaining(i);
                float cd01 = _relicController.GetCooldown01(i);
                bool ready = cdRem <= 0.001f;

                float pulse = ready ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f + i)) : 0f;
                Color accent = ready
                    ? Color.Lerp(spec.AccentColor, Color.white, pulse * 0.25f)
                    : new Color(spec.AccentColor.r * 0.5f, spec.AccentColor.g * 0.5f, spec.AccentColor.b * 0.5f, 0.65f);

                GlassUiTheme.DrawGlassPanel(rect, accent, topAccent: ready && spec.IsBossCore);

                // Bespoke relic icon
                GUI.color = ready
                    ? new Color(spec.AccentColor.r, spec.AccentColor.g, spec.AccentColor.b, 0.98f)
                    : new Color(0.58f, 0.66f, 0.74f, 0.55f);
                GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 6f, slotSize - 16f, slotSize - 16f), GetRelicIcon(id));

                // Cooldown dark sweep curtain
                if (!ready)
                {
                    float veilH = (slotSize - 4f) * cd01;
                    GUI.color = new Color(0.01f, 0.02f, 0.05f, 0.68f);
                    GUI.DrawTexture(new Rect(rect.x + 2f, rect.yMax - 2f - veilH, slotSize - 4f, veilH), Texture2D.whiteTexture);

                    int sec = Mathf.CeilToInt(cdRem);
                    if (sec != _cachedCdSeconds[i])
                    {
                        _cachedCdSeconds[i] = sec;
                        _cachedCdStrings[i] = sec.ToString();
                    }
                    GUI.color = new Color(0.95f, 0.98f, 1f, 0.96f);
                    GUI.Label(rect, _cachedCdStrings[i], _cdStyle);
                }

                // Keybind tag in top-left corner
                GUI.color = ready ? new Color(1f, 0.98f, 0.88f, 0.95f) : new Color(0.72f, 0.82f, 0.90f, 0.70f);
                GUI.Label(new Rect(rect.x + 3f, rect.y + 1f, 20f, 14f), i == 0 ? "Q" : "E", _keyStyle);
            }

            GUI.color = prev;
        }

        private void DrawCalloutBanner()
        {
            float alpha = Mathf.Clamp01(Mathf.Min(_calloutRemaining / 0.35f, 1f));
            const float w = 340f;
            const float h = 28f;
            Rect r = new Rect(16f, Screen.height - 96f, w, h);

            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPill(r, _calloutColor, alpha, 0.28f);
            GUI.color = new Color(0.98f, 0.99f, 1f, alpha);
            GUI.Label(r, _calloutText, _calloutStyle);
            GUI.color = prev;
        }

        private void EnsureStyles()
        {
            if (_keyStyle != null)
                return;

            _keyStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _keyStyle.normal.textColor = Color.white;

            _cdStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _cdStyle.normal.textColor = Color.white;

            _calloutStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _calloutStyle.normal.textColor = Color.white;
        }

        internal static Texture2D GetRelicIcon(RelicId id)
        {
            if (_relicIcons == null || _relicIcons.Length < 8 || _relicIcons[1] == null)
            {
                _relicIcons = new Texture2D[8];
                for (int i = 1; i < 8; i++)
                    _relicIcons[i] = CreateRelicIcon((RelicId)i);
            }

            int idx = (int)id;
            return idx >= 1 && idx < _relicIcons.Length ? _relicIcons[idx] : _relicIcons[1];
        }

        private static Texture2D CreateRelicIcon(RelicId id)
        {
            const int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    float a = EvaluateRelicIconAlpha(id, p);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float EvaluateRelicIconAlpha(RelicId id, Vector2 p)
        {
            float r = p.magnitude;
            float angle = Mathf.Atan2(p.y, p.x);

            switch (id)
            {
                case RelicId.VaporShield:
                {
                    float ring = SmoothStep(0.50f, 0.58f, r) * (1f - SmoothStep(0.68f, 0.76f, r));
                    float inner = 1f - SmoothStep(0.24f, 0.32f, r);
                    return Mathf.Clamp01(ring + inner * 0.75f);
                }
                case RelicId.VortexMagnet:
                {
                    float spiral = Mathf.Abs(Mathf.Sin(angle * 2f + r * 7.5f));
                    float arms = (1f - SmoothStep(0.10f, 0.34f, spiral)) * SmoothStep(0.16f, 0.28f, r) * (1f - SmoothStep(0.66f, 0.78f, r));
                    float core = 1f - SmoothStep(0.18f, 0.24f, r);
                    return Mathf.Clamp01(arms + core);
                }
                case RelicId.PrismFlash:
                {
                    float beamH = 1f - SmoothStep(0.08f, 0.14f, Mathf.Abs(p.y));
                    float beamV = 1f - SmoothStep(0.08f, 0.14f, Mathf.Abs(p.x));
                    float cap = 1f - SmoothStep(0.68f, 0.80f, r);
                    float center = 1f - SmoothStep(0.20f, 0.28f, r);
                    return Mathf.Clamp01((beamH + beamV) * cap + center);
                }
                case RelicId.CryoNova:
                {
                    float hex = Mathf.Abs(Mathf.Sin(angle * 3f));
                    float spokes = (1f - SmoothStep(0.08f, 0.22f, hex)) * (1f - SmoothStep(0.66f, 0.78f, r));
                    float ring = SmoothStep(0.38f, 0.44f, r) * (1f - SmoothStep(0.52f, 0.58f, r));
                    return Mathf.Clamp01(spokes + ring);
                }
                case RelicId.FogWardenCore:
                {
                    float outer = SmoothStep(0.56f, 0.62f, r) * (1f - SmoothStep(0.72f, 0.78f, r));
                    float petal = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 6f), 2f);
                    float core = 1f - SmoothStep(0.32f + petal * 0.10f, 0.40f + petal * 0.10f, r);
                    return Mathf.Clamp01(outer + core);
                }
                case RelicId.NeonSovereignCore:
                {
                    float d1 = 1f - SmoothStep(0.07f, 0.13f, Mathf.Abs(p.x - p.y) * 0.707f);
                    float d2 = 1f - SmoothStep(0.07f, 0.13f, Mathf.Abs(p.x + p.y) * 0.707f);
                    float cap = 1f - SmoothStep(0.68f, 0.80f, r);
                    float diamond = 1f - SmoothStep(0.30f, 0.38f, Mathf.Abs(p.x) + Mathf.Abs(p.y));
                    return Mathf.Clamp01((d1 + d2) * cap + diamond);
                }
                default: // StormHeartCore
                {
                    float star = Mathf.Min(
                        Mathf.Abs(p.x) * 2.1f + Mathf.Abs(p.y) * 0.55f,
                        Mathf.Abs(p.y) * 2.1f + Mathf.Abs(p.x) * 0.55f);
                    float sFill = 1f - SmoothStep(0.42f, 0.52f, star);
                    float ring = SmoothStep(0.54f, 0.60f, r) * (1f - SmoothStep(0.68f, 0.74f, r));
                    return Mathf.Clamp01(sFill + ring);
                }
            }
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(0.0001f, e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
