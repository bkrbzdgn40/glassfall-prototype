using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Shared Art-Deco Prism & Liquid Meniscus UI theme (Option B) used across all Glassfall overlays:
    /// - True pixel-perfect 9-sliced chamfered obsidian-glass panels (zero corner stretching at any aspect ratio!)
    /// - Faceted hexagonal blade buttons with strictly-contained, mathematically seamless liquid meniscus waves
    /// - Unscaled-time water splash droplets & expanding ripple rings on click (works while paused!)
    /// - Faceted diamond sockets and crisp 9-sliced liquid glass vials
    /// </summary>
    internal static class GlassUiTheme
    {
        public static readonly Color ChampagneGold = new Color(0.86f, 0.77f, 0.56f, 1f);
        public static readonly Color PaleSilver = new Color(0.76f, 0.85f, 0.93f, 1f);
        public static readonly Color RefractiveAqua = new Color(0.24f, 0.88f, 0.96f, 1f);
        public static readonly Color IvoryText = new Color(0.95f, 0.97f, 0.99f, 1f);

        private const int PanelTexSize = 128;
        private const float PanelSlicePx = 28f;
        private const int BladeTexW = 192;
        private const int BladeTexH = 64;
        private const float BladeSliceX = 36f;
        private const float BladeSliceY = 16f;
        private const int VialTexW = 96;
        private const int VialTexH = 32;
        private const float VialSliceX = 12f;
        private const float VialSliceY = 8f;

        private struct UiSplashDrop
        {
            public Vector2 Origin;
            public Vector2 Velocity;
            public float StartTime;
            public float Duration;
            public float Size;
            public Color Tint;
        }

        private struct UiWaterRipple
        {
            public Vector2 Center;
            public float StartTime;
            public float Duration;
            public float MaxRadius;
            public Color Tint;
        }

        private static readonly List<UiSplashDrop> ActiveDrops = new List<UiSplashDrop>(48);
        private static readonly List<UiWaterRipple> ActiveRipples = new List<UiWaterRipple>(12);
        private static readonly Dictionary<int, float> ButtonHoverCache = new Dictionary<int, float>(32);

        private const string BladeLiquidShaderName = "Glassfall/UiPrismBladeLiquid";
        private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
        private static readonly int LiquidFillId = Shader.PropertyToID("_LiquidFill");
        private static readonly int Highlight01Id = Shader.PropertyToID("_Highlight01");
        private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int UnscaledTimeId = Shader.PropertyToID("_UnscaledTime");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        private static Material _bladeLiquidMat;
        private static bool _bladeShaderChecked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeShaderCache()
        {
            if (_bladeLiquidMat != null)
            {
                Object.DestroyImmediate(_bladeLiquidMat);
                _bladeLiquidMat = null;
            }
            _bladeShaderChecked = false;
            _panelStyle = null;
            _cardButtonStyle = null;
            ButtonHoverCache.Clear();
            ActiveDrops.Clear();
            ActiveRipples.Clear();
        }
        private static Texture2D _panelShellTex;
        private static Texture2D _panelRimTex;
        private static Texture2D _panelFiligreeTex;
        private static Texture2D _bladeShellTex;
        private static Texture2D _bladeRimTex;
        private static Texture2D _bladeMaskTex;
        private static Texture2D _liquidWaveTex;
        private static Texture2D _diamondShellTex;
        private static Texture2D _diamondRimTex;
        private static Texture2D _diamondStudTex;
        private static Texture2D _barFillTex;
        private static Texture2D _dividerTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _rippleRingTex;
        private static Texture2D _dropletBeadTex;
        private static Texture2D _vialGlassTex;

        private static GUIStyle _panelStyle;
        private static GUIStyle _cardButtonStyle;

        public static GUIStyle PanelStyle
        {
            get
            {
                EnsureResources();
                return _panelStyle;
            }
        }

        public static GUIStyle CardButtonStyle
        {
            get
            {
                EnsureResources();
                return _cardButtonStyle;
            }
        }

        public static Texture2D DropletBeadTexture
        {
            get
            {
                EnsureResources();
                return _dropletBeadTex;
            }
        }

        public static Texture2D SoftGlowTexture
        {
            get
            {
                EnsureResources();
                return _softGlowTex;
            }
        }

        /// <summary>
        /// Draws a pixel-perfect 9-sliced Art-Deco chamfered obsidian-glass panel with crisp 1:1 45° corners,
        /// uniform hairline bezels, champagne-gold inset filigree, and unstretched prism diamond studs.
        /// </summary>
        public static void DrawGlassPanel(
            Rect rect,
            Color accentColor,
            bool topAccent = false)
        {
            EnsureResources();
            if (rect.width < 4f || rect.height < 4f)
                return;

            Color prev = GUI.color;
            float alpha = prev.a;

            // Clamp slice so even compact panels preserve crisp 45° corners with zero overlap
            float slice = Mathf.Min(PanelSlicePx, Mathf.Min(rect.width, rect.height) * 0.42f);

            // 1. Grounded ambient drop shadow
            GUI.color = new Color(0f, 0.01f, 0.03f, 0.56f * alpha);
            GUI.DrawTexture(
                new Rect(rect.x - 10f, rect.y - 2f, rect.width + 20f, rect.height + 14f),
                _softGlowTex,
                ScaleMode.StretchToFill,
                true);

            // 2. Restrained refractive aura behind panel
            if (accentColor.a > 0.01f)
            {
                GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.07f * accentColor.a * alpha);
                GUI.DrawTexture(
                    new Rect(rect.x - 12f, rect.y - 8f, rect.width + 24f, rect.height + 16f),
                    _softGlowTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            // 3. 9-sliced chamfered obsidian-glass body
            GUI.color = new Color(1f, 1f, 1f, 0.96f * alpha);
            DrawNineSlice(rect, _panelShellTex, PanelSlicePx, PanelSlicePx, slice, slice);

            // 4. 9-sliced crisp outer chamfered bezel (uniform line weight at any width/height!)
            Color rimTint = accentColor.a > 0.01f
                ? Color.Lerp(ChampagneGold, accentColor, topAccent ? 0.35f : 0.22f)
                : ChampagneGold;
            GUI.color = new Color(rimTint.r, rimTint.g, rimTint.b, (topAccent ? 0.88f : 0.68f) * alpha);
            DrawNineSlice(rect, _panelRimTex, PanelSlicePx, PanelSlicePx, slice, slice);

            // 5. 9-sliced delicate inner inset Art-Deco filigree frame
            if (rect.width >= 80f && rect.height >= 48f)
            {
                GUI.color = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, (topAccent ? 0.52f : 0.32f) * alpha);
                DrawNineSlice(rect, _panelFiligreeTex, PanelSlicePx, PanelSlicePx, slice, slice);

                // Unstretched 1:1 centered top & bottom prism diamond studs (only on tall enough panels)
                if (topAccent && rect.height >= 96f && rect.width >= 160f)
                {
                    const float stud = 11f;
                    GUI.color = new Color(rimTint.r, rimTint.g, rimTint.b, 0.88f * alpha);
                    GUI.DrawTexture(new Rect(rect.center.x - stud * 0.5f, rect.y + 1.5f, stud, stud), _diamondStudTex, ScaleMode.ScaleToFit, true);
                    GUI.DrawTexture(new Rect(rect.center.x - stud * 0.5f, rect.yMax - stud - 1.5f, stud, stud), _diamondStudTex, ScaleMode.ScaleToFit, true);
                }
            }

            GUI.color = prev;
        }

        /// <summary>
        /// Draws a chamfered hexagonal prism blade (static badge by default; pass liquidWave01 > 0 for
        /// GPU-masked seamless animated liquid fill all the way into the pointed blade corners).
        /// </summary>
        public static void DrawGlassPill(
            Rect rect,
            Color accentColor,
            float alpha = 1f,
            float accentFillStrength = 0.14f,
            float liquidWave01 = 0f)
        {
            EnsureResources();
            if (rect.width < 4f || rect.height < 4f)
                return;

            Color prev = GUI.color;
            float a = prev.a * alpha;

            // Soft shadow
            GUI.color = new Color(0f, 0.01f, 0.03f, 0.40f * a);
            GUI.DrawTexture(
                new Rect(rect.x - 5f, rect.y, rect.width + 10f, rect.height + 6f),
                _softGlowTex,
                ScaleMode.StretchToFill,
                true);

            Color bezel = Color.Lerp(PaleSilver, accentColor, Mathf.Clamp01(0.32f + accentFillStrength * 1.4f));
            if (TryDrawShaderBlade(rect, accentColor, bezel, Mathf.Clamp01(liquidWave01), Mathf.Clamp01(accentFillStrength * 2.2f), a))
            {
                GUI.color = prev;
                return;
            }

            // Fallback (e.g., -nographics headless test mode)
            float tipW = Mathf.Min(rect.height * 0.52f, rect.width * 0.32f);
            float sliceY = Mathf.Min(BladeSliceY, rect.height * 0.42f);
            GUI.color = new Color(1f, 1f, 1f, 0.96f * a);
            DrawNineSlice(rect, _bladeShellTex, BladeSliceX, BladeSliceY, tipW, sliceY);
            if (liquidWave01 > 0.02f)
                DrawLiquidMeniscusInsideBlade(rect, tipW, accentColor, liquidWave01, a);
            GUI.color = new Color(bezel.r, bezel.g, bezel.b, Mathf.Clamp01(0.68f + accentFillStrength * 0.9f) * a);
            DrawNineSlice(rect, _bladeRimTex, BladeSliceX, BladeSliceY, tipW, sliceY);

            GUI.color = prev;
        }

        /// <summary>
        /// Interactive Option B Chamfered Prism Blade Button:
        /// - Calm static faceted blade when idle (highlighted adds a subtle static warm rim/glow ONLY — no idle water wave!)
        /// - Smooth GPU-masked liquid meniscus wave fills 100% into the pointed corners ONLY when hovered!
        /// - Water-droplet splash & ripple ring burst on click (works even while paused).
        /// </summary>
        public static bool DrawPrismButton(
            Rect rect,
            string label,
            Color accentColor,
            GUIStyle textStyle,
            float alpha = 1f,
            bool highlighted = false,
            string controlKey = null)
        {
            EnsureResources();
            if (rect.width < 4f || rect.height < 4f)
                return false;

            Color prev = GUI.color;
            float a = prev.a * alpha;

            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity;
            bool isHover = rect.Contains(mousePos);

            int key = !string.IsNullOrEmpty(controlKey)
                ? controlKey.GetHashCode()
                : (label != null ? label.GetHashCode() : 0) ^ Mathf.RoundToInt(rect.y * 7f);

            ButtonHoverCache.TryGetValue(key, out float hoverAmt);
            // ONLY cursor hover drives the animated liquid meniscus wave (highlighted stays calmly lit without waving!)
            float targetHover = isHover ? 1f : 0f;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                bool wasHover = hoverAmt > 0.12f;
                if (isHover && !wasHover)
                    GlassfallAudioDirector.PlayCardHover();
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.05f);
                hoverAmt = Mathf.MoveTowards(hoverAmt, targetHover, dt * 7.5f);
                ButtonHoverCache[key] = hoverAmt;
            }

            float smoothHover = hoverAmt * hoverAmt * (3f - 2f * hoverAmt);
            float staticHighlight = highlighted ? 1f : 0f;
            float tipW = Mathf.Min(rect.height * 0.52f, rect.width * 0.30f);
            float sliceY = Mathf.Min(BladeSliceY, rect.height * 0.42f);

            // Subtle expansion glow when hovered or highlighted
            float glowAmt = Mathf.Max(smoothHover * 0.24f, staticHighlight * 0.12f);
            if (glowAmt > 0.01f)
            {
                GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, glowAmt * a);
                GUI.DrawTexture(
                    new Rect(rect.x - 12f, rect.y - 6f, rect.width + 24f, rect.height + 12f),
                    _softGlowTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            Color rimCol = Color.Lerp(
                highlighted ? Color.Lerp(ChampagneGold, accentColor, 0.45f) : Color.Lerp(PaleSilver, ChampagneGold, 0.35f),
                Color.Lerp(accentColor, Color.white, 0.22f),
                smoothHover);

            if (!TryDrawShaderBlade(rect, accentColor, rimCol, smoothHover, staticHighlight, a))
            {
                // Fallback for -nographics headless test mode
                GUI.color = new Color(1f, 1f, 1f, 0.96f * a);
                DrawNineSlice(rect, _bladeShellTex, BladeSliceX, BladeSliceY, tipW, sliceY);
                if (smoothHover > 0.01f)
                    DrawLiquidMeniscusInsideBlade(rect, tipW, accentColor, smoothHover, a);
                GUI.color = new Color(rimCol.r, rimCol.g, rimCol.b, Mathf.Lerp(highlighted ? 0.85f : 0.64f, 0.98f, smoothHover) * a);
                DrawNineSlice(rect, _bladeRimTex, BladeSliceX, BladeSliceY, tipW, sliceY);
            }

            // Text shadow + crisp ivory label (strictly padded inside pointed tips so text never clips!)
            if (textStyle != null)
            {
                float textPadX = Mathf.Max(10f, tipW * 0.72f);
                Rect labelRect = new Rect(rect.x + textPadX, rect.y, Mathf.Max(8f, rect.width - textPadX * 2f), rect.height);
                GUI.color = new Color(0f, 0.02f, 0.05f, 0.72f * a);
                GUI.Label(new Rect(labelRect.x, labelRect.y + 1.5f, labelRect.width, labelRect.height), label, textStyle);
                Color idleText = highlighted
                    ? new Color(1f, 0.96f, 0.84f, a)
                    : new Color(0.86f, 0.92f, 0.97f, a);
                GUI.color = Color.Lerp(idleText, new Color(1f, 1f, 1f, a), smoothHover);
                GUI.Label(labelRect, label, textStyle);
            }

            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (clicked)
            {
                Vector2 splashPt = rect.Contains(mousePos) ? mousePos : rect.center;
                SpawnWaterSplash(splashPt, accentColor);
            }

            GUI.color = prev;
            return clicked;
        }

        private static bool TryDrawShaderBlade(
            Rect rect,
            Color accentColor,
            Color rimColor,
            float liquidFill01,
            float highlight01,
            float alpha)
        {
            if (!_bladeShaderChecked)
            {
                _bladeShaderChecked = true;
                Shader sh = Shader.Find(BladeLiquidShaderName);
                if (sh != null && sh.isSupported)
                    _bladeLiquidMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }

            if (_bladeLiquidMat == null)
                return false;

            if (Event.current == null || Event.current.type != EventType.Repaint)
                return true;

            _bladeLiquidMat.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
            _bladeLiquidMat.SetFloat(LiquidFillId, Mathf.Clamp01(liquidFill01));
            _bladeLiquidMat.SetFloat(Highlight01Id, Mathf.Clamp01(highlight01));
            _bladeLiquidMat.SetColor(AccentColorId, accentColor);
            _bladeLiquidMat.SetColor(RimColorId, rimColor);
            _bladeLiquidMat.SetFloat(UnscaledTimeId, Time.unscaledTime);
            _bladeLiquidMat.SetFloat(AlphaId, Mathf.Clamp01(alpha));
            Graphics.DrawTexture(rect, Texture2D.whiteTexture, _bladeLiquidMat);
            return true;
        }

        /// <summary>
        /// Draws a faceted Art-Deco diamond socket (Option B) for upgrade icons, relics, and badges.
        /// </summary>
        public static void DrawDiamondSocket(
            Rect rect,
            Color accentColor,
            float alpha = 1f,
            float glowStrength = 0.28f)
        {
            EnsureResources();
            Color prev = GUI.color;
            float a = prev.a * alpha;

            if (glowStrength > 0.01f)
            {
                GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, glowStrength * a);
                GUI.DrawTexture(
                    new Rect(rect.x - rect.width * 0.25f, rect.y - rect.height * 0.25f, rect.width * 1.50f, rect.height * 1.50f),
                    _softGlowTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            GUI.color = new Color(1f, 1f, 1f, 0.96f * a);
            GUI.DrawTexture(rect, _diamondShellTex, ScaleMode.ScaleToFit, true);

            Color rimCol = Color.Lerp(ChampagneGold, accentColor, 0.58f);
            GUI.color = new Color(rimCol.r, rimCol.g, rimCol.b, 0.92f * a);
            GUI.DrawTexture(rect, _diamondRimTex, ScaleMode.ScaleToFit, true);

            GUI.color = prev;
        }

        /// <summary>
        /// Draws a tapered champagne-gold Art-Deco filigree divider with an unstretched centered diamond prism.
        /// </summary>
        public static void DrawPrismDivider(Rect rect, Color tint, float alpha = 1f)
        {
            EnsureResources();
            Color prev = GUI.color;
            float a = tint.a * prev.a * alpha;
            GUI.color = new Color(tint.r, tint.g, tint.b, a * 0.78f);
            GUI.DrawTexture(new Rect(rect.x, rect.center.y - 1.5f, rect.width, 3f), _dividerTex, ScaleMode.StretchToFill, true);

            float stud = Mathf.Clamp(rect.height, 7f, 10f);
            GUI.color = new Color(tint.r, tint.g, tint.b, a);
            GUI.DrawTexture(new Rect(rect.center.x - stud * 0.5f, rect.center.y - stud * 0.5f, stud, stud), _diamondStudTex, ScaleMode.ScaleToFit, true);
            GUI.color = prev;
        }

        /// <summary>
        /// Draws a crisp 9-sliced liquid-filled glass vial bar with champagne-gold end bezels and a
        /// mathematically seamless undulating meniscus liquid wave (zero loop seam, zero overflow!).
        /// </summary>
        public static void DrawGlassBar(
            Rect rect,
            float fill01,
            Color fillColor)
        {
            EnsureResources();
            if (rect.width < 4f || rect.height < 4f)
                return;

            Color prev = GUI.color;
            float a = prev.a;

            float sliceX = Mathf.Min(VialSliceX, rect.width * 0.35f, rect.height * 0.70f);
            float sliceY = Mathf.Min(VialSliceY, rect.height * 0.45f);

            // Dark recessed 9-sliced glass chamber
            GUI.color = new Color(0.03f, 0.07f, 0.13f, 0.88f * a);
            DrawNineSlice(rect, _barFillTex, VialSliceX, VialSliceY, sliceX, sliceY);

            float clamped = Mathf.Clamp01(fill01);
            if (clamped > 0.004f)
            {
                float pad = 1.5f;
                float maxInnerW = Mathf.Max(2f, rect.width - pad * 2f);
                float fillW = Mathf.Clamp(maxInnerW * clamped, Mathf.Min(maxInnerW, rect.height * 0.6f), maxInnerW);
                Rect fillRect = new Rect(rect.x + pad, rect.y + pad, fillW, Mathf.Max(2f, rect.height - pad * 2f));
                float fillSliceX = Mathf.Min(sliceX * 0.85f, fillRect.width * 0.42f);
                float fillSliceY = Mathf.Min(sliceY * 0.85f, fillRect.height * 0.45f);

                // Ambient liquid glow
                GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.24f * a);
                GUI.DrawTexture(
                    new Rect(fillRect.x - 3f, fillRect.y - 3f, fillRect.width + 6f, fillRect.height + 6f),
                    _softGlowTex,
                    ScaleMode.StretchToFill,
                    true);

                // Liquid body (9-sliced so chamfers never blur)
                GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.92f * a);
                DrawNineSlice(fillRect, _barFillTex, VialSliceX, VialSliceY, fillSliceX, fillSliceY);

                // Mathematically seamless UV-scrolling meniscus shimmer strictly inside inner fill rect
                float waveInset = Mathf.Min(fillSliceX * 0.55f, fillRect.width * 0.20f);
                Rect waveRect = new Rect(
                    fillRect.x + waveInset,
                    fillRect.y,
                    Mathf.Max(2f, fillRect.width - waveInset * 2f),
                    fillRect.height);
                float uScroll = Mathf.Repeat(Time.unscaledTime * 0.42f, 1f);
                float tileX = Mathf.Max(1f, waveRect.width / 110f);
                GUI.color = new Color(1f, 1f, 1f, 0.34f * a);
                GUI.DrawTextureWithTexCoords(waveRect, _liquidWaveTex, new Rect(uScroll, 0f, tileX, 1f), true);
            }

            // Crisp 9-sliced glass tube rim
            GUI.color = new Color(ChampagneGold.r, ChampagneGold.g, ChampagneGold.b, 0.68f * a);
            DrawNineSlice(rect, _vialGlassTex, VialSliceX, VialSliceY, sliceX, sliceY);

            GUI.color = prev;
        }

        /// <summary>
        /// Spawns a crisp animated water-droplet splash & concentric water ripple at the clicked GUI point.
        /// </summary>
        public static void SpawnWaterSplash(Vector2 guiPoint, Color tint)
        {
            EnsureResources();
            float now = Time.unscaledTime;

            if (ActiveRipples.Count >= 10)
                ActiveRipples.RemoveAt(0);
            ActiveRipples.Add(new UiWaterRipple
            {
                Center = guiPoint,
                StartTime = now,
                Duration = 0.44f,
                MaxRadius = 56f,
                Tint = Color.Lerp(RefractiveAqua, tint, 0.55f)
            });

            const int dropCount = 9;
            for (int i = 0; i < dropCount; i++)
            {
                if (ActiveDrops.Count >= 48)
                    ActiveDrops.RemoveAt(0);

                float ang = (i / (float)dropCount) * Mathf.PI * 2f + Random.Range(-0.28f, 0.28f);
                float spd = Random.Range(68f, 165f);
                Vector2 vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - Random.Range(24f, 65f));
                ActiveDrops.Add(new UiSplashDrop
                {
                    Origin = guiPoint + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 6f,
                    Velocity = vel,
                    StartTime = now,
                    Duration = Random.Range(0.28f, 0.48f),
                    Size = Random.Range(4.5f, 9.5f),
                    Tint = i % 2 == 0 ? Color.Lerp(tint, Color.white, 0.45f) : Color.Lerp(RefractiveAqua, Color.white, 0.35f)
                });
            }
        }

        /// <summary>
        /// Renders active click water-splash droplets and concentric ripple rings on top of any UI screen.
        /// </summary>
        public static void DrawActiveWaterSplashes()
        {
            if (ActiveDrops.Count == 0 && ActiveRipples.Count == 0)
                return;

            EnsureResources();
            Color prev = GUI.color;
            float now = Time.unscaledTime;

            for (int i = ActiveRipples.Count - 1; i >= 0; i--)
            {
                UiWaterRipple r = ActiveRipples[i];
                float t = (now - r.StartTime) / Mathf.Max(0.05f, r.Duration);
                if (t >= 1f || t < 0f)
                {
                    ActiveRipples.RemoveAt(i);
                    continue;
                }

                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float radius = Mathf.Lerp(8f, r.MaxRadius, eased);
                float a = (1f - t) * (1f - t) * 0.85f;
                GUI.color = new Color(r.Tint.r, r.Tint.g, r.Tint.b, a);
                GUI.DrawTexture(
                    new Rect(r.Center.x - radius, r.Center.y - radius, radius * 2f, radius * 2f),
                    _rippleRingTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            for (int i = ActiveDrops.Count - 1; i >= 0; i--)
            {
                UiSplashDrop d = ActiveDrops[i];
                float elapsed = now - d.StartTime;
                float t = elapsed / Mathf.Max(0.05f, d.Duration);
                if (t >= 1f || t < 0f)
                {
                    ActiveDrops.RemoveAt(i);
                    continue;
                }

                Vector2 pos = d.Origin + d.Velocity * elapsed + new Vector2(0f, 190f * elapsed * elapsed);
                float sz = d.Size * Mathf.Lerp(1.1f, 0.25f, t * t);
                float a = (1f - t) * (1f - t) * 0.95f;
                GUI.color = new Color(d.Tint.r, d.Tint.g, d.Tint.b, a);
                GUI.DrawTexture(
                    new Rect(pos.x - sz * 0.5f, pos.y - sz * 0.5f, sz, sz),
                    _dropletBeadTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            GUI.color = prev;
        }

        /// <summary>
        /// Draws a texture in true 9-slice mode using GUI.DrawTextureWithTexCoords so 45° chamfered corners
        /// and outer/inner borders ALWAYS stay crisp 1:1 with zero horizontal/vertical distortion.
        /// </summary>
        public static void DrawNineSlice(
            Rect rect,
            Texture2D tex,
            float texBorderX,
            float texBorderY,
            float drawBorderX,
            float drawBorderY)
        {
            if (tex == null || rect.width <= 0.5f || rect.height <= 0.5f)
                return;

            float tw = tex.width;
            float th = tex.height;
            float bx = Mathf.Clamp(drawBorderX, 0f, rect.width * 0.49f);
            float by = Mathf.Clamp(drawBorderY, 0f, rect.height * 0.49f);
            float u = Mathf.Clamp(texBorderX / tw, 0.01f, 0.49f);
            float v = Mathf.Clamp(texBorderY / th, 0.01f, 0.49f);

            float x0 = rect.x;
            float x1 = rect.x + bx;
            float x2 = rect.xMax - bx;
            float midW = Mathf.Max(0f, x2 - x1);

            float y0 = rect.y;
            float y1 = rect.y + by;
            float y2 = rect.yMax - by;
            float midH = Mathf.Max(0f, y2 - y1);

            // Note: GUI Y grows downward, Texture UV Y grows upward (v=1 is top, v=0 is bottom)!
            // Top row (UV v: 1-v .. 1)
            GUI.DrawTextureWithTexCoords(new Rect(x0, y0, bx, by), tex, new Rect(0f, 1f - v, u, v), true);
            if (midW > 0.1f)
                GUI.DrawTextureWithTexCoords(new Rect(x1, y0, midW, by), tex, new Rect(u, 1f - v, 1f - 2f * u, v), true);
            GUI.DrawTextureWithTexCoords(new Rect(x2, y0, bx, by), tex, new Rect(1f - u, 1f - v, u, v), true);

            // Middle row (UV v: v .. 1-v)
            if (midH > 0.1f)
            {
                GUI.DrawTextureWithTexCoords(new Rect(x0, y1, bx, midH), tex, new Rect(0f, v, u, 1f - 2f * v), true);
                if (midW > 0.1f)
                    GUI.DrawTextureWithTexCoords(new Rect(x1, y1, midW, midH), tex, new Rect(u, v, 1f - 2f * u, 1f - 2f * v), true);
                GUI.DrawTextureWithTexCoords(new Rect(x2, y1, bx, midH), tex, new Rect(1f - u, v, u, 1f - 2f * v), true);
            }

            // Bottom row (UV v: 0 .. v)
            GUI.DrawTextureWithTexCoords(new Rect(x0, y2, bx, by), tex, new Rect(0f, 0f, u, v), true);
            if (midW > 0.1f)
                GUI.DrawTextureWithTexCoords(new Rect(x1, y2, midW, by), tex, new Rect(u, 0f, 1f - 2f * u, v), true);
            GUI.DrawTextureWithTexCoords(new Rect(x2, y2, bx, by), tex, new Rect(1f - u, 0f, u, v), true);
        }

        private static void DrawLiquidMeniscusInsideBlade(
            Rect rect,
            float tipW,
            Color accentColor,
            float intensity01,
            float alpha)
        {
            float fill = Mathf.Clamp01(intensity01);
            Color liquidTint = Color.Lerp(RefractiveAqua, accentColor, 0.52f);
            float sliceY = Mathf.Min(BladeSliceY, rect.height * 0.42f);

            // 1. Soft colored liquid wash strictly masked to the 9-sliced hexagonal blade interior
            GUI.color = new Color(liquidTint.r, liquidTint.g, liquidTint.b, 0.30f * fill * alpha);
            DrawNineSlice(rect, _bladeMaskTex, BladeSliceX, BladeSliceY, tipW, sliceY);

            // 2. Strictly-contained, mathematically seamless UV-scrolling meniscus wave
            // Inset inside the flat central rectangle (between the two slanted blade tips) so it NEVER overflows!
            float insetX = Mathf.Min(tipW + 2f, rect.width * 0.36f);
            float insetY = 3.5f;
            float waveW = rect.width - insetX * 2f;
            float fullInnerH = rect.height - insetY * 2f;
            if (waveW <= 6f || fullInnerH <= 4f)
                return;

            // Smoothly rise the liquid level from bottom up as hover fills
            float liquidH = fullInnerH * Mathf.Lerp(0.32f, 0.94f, fill);
            Rect waveRect = new Rect(
                rect.x + insetX,
                rect.yMax - insetY - liquidH,
                waveW,
                liquidH);

            float t = Time.unscaledTime;
            float tileCount = Mathf.Clamp(waveW / 120f, 0.85f, 3.0f);

            // Primary wave layer: exact TextureWrapMode.Repeat UV offset -> 100% seamless infinite loop!
            float u1 = Mathf.Repeat(t * 0.32f, 1f);
            GUI.color = new Color(
                Mathf.Lerp(liquidTint.r, 1f, 0.22f),
                Mathf.Lerp(liquidTint.g, 1f, 0.22f),
                Mathf.Lerp(liquidTint.b, 1f, 0.22f),
                0.54f * fill * alpha);
            GUI.DrawTextureWithTexCoords(waveRect, _liquidWaveTex, new Rect(u1, 0f, tileCount, 1f), true);

            // Secondary counter-drifting specular crest shimmer (also 100% seamless!)
            float u2 = Mathf.Repeat(-t * 0.19f + 0.37f, 1f);
            Rect crestRect = new Rect(
                waveRect.x,
                waveRect.y + liquidH * 0.10f,
                waveRect.width,
                liquidH * 0.78f);
            GUI.color = new Color(0.92f, 0.99f, 1f, 0.26f * fill * alpha);
            GUI.DrawTextureWithTexCoords(crestRect, _liquidWaveTex, new Rect(u2, 0f, tileCount * 1.35f, 1f), true);
        }

        private static void EnsureResources()
        {
            if (_panelShellTex != null)
                return;

            BuildChamferedPanelSet(PanelTexSize, PanelTexSize, 16f, out _panelShellTex, out _panelRimTex, out _panelFiligreeTex);
            BuildPrismBladeSet(BladeTexW, BladeTexH, out _bladeShellTex, out _bladeRimTex, out _bladeMaskTex);
            BuildDiamondSocketPair(128, out _diamondShellTex, out _diamondRimTex);
            _diamondStudTex = CreateDiamondStudTexture(32);
            _liquidWaveTex = CreateSeamlessLiquidWaveTexture(256, 64);
            _barFillTex = CreateChamberFillTexture(VialTexW, VialTexH);
            _vialGlassTex = CreateVialGlassFrameTexture(VialTexW, VialTexH);
            _dividerTex = CreateFiligreeLineTexture(256, 8);
            _softGlowTex = CreateSoftGlowTexture(96);
            _rippleRingTex = CreateWaterRippleTexture(128);
            _dropletBeadTex = CreateDropletBeadTexture(48);

            _panelStyle = new GUIStyle
            {
                border = new RectOffset(28, 28, 28, 28),
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            _panelStyle.normal.background = _panelShellTex;

            _cardButtonStyle = new GUIStyle
            {
                border = new RectOffset(28, 28, 28, 28),
                alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            _cardButtonStyle.normal.background = _panelShellTex;
            _cardButtonStyle.hover.background = _panelShellTex;
            _cardButtonStyle.active.background = _panelShellTex;
            _cardButtonStyle.focused.background = _panelShellTex;
        }

        private static void BuildChamferedPanelSet(
            int w,
            int h,
            float chamfer,
            out Texture2D shellTex,
            out Texture2D rimTex,
            out Texture2D filigreeTex)
        {
            shellTex = CreateTex($"Glassfall_PrismPanelShell_{w}x{h}", w, h);
            rimTex = CreateTex($"Glassfall_PrismPanelRim_{w}x{h}", w, h);
            filigreeTex = CreateTex($"Glassfall_PrismPanelFiligree_{w}x{h}", w, h);

            Color[] shell = new Color[w * h];
            Color[] rim = new Color[w * h];
            Color[] filigree = new Color[w * h];

            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float px = x - w * 0.5f + 0.5f;

                    float sd = SignedDistChamferBox(px, py, halfW, halfH, chamfer);
                    float mask = 1f - SmoothStep01(-0.85f, 0.85f, sd);
                    int idx = y * w + x;

                    if (mask <= 0.001f)
                    {
                        shell[idx] = Color.clear;
                        rim[idx] = Color.clear;
                        filigree[idx] = Color.clear;
                        continue;
                    }

                    // Clean vertical obsidian-glass gradient (9-slice friendly: no diagonal artifacts on stretch!)
                    Color body = Color.Lerp(
                        new Color(0.030f, 0.050f, 0.088f, 0.95f),
                        new Color(0.064f, 0.104f, 0.168f, 0.92f),
                        v);
                    float bevelLight = SmoothStep01(-3.8f, -0.8f, sd) * (0.04f + 0.05f * v);

                    shell[idx] = new Color(
                        Mathf.Clamp01(body.r + bevelLight),
                        Mathf.Clamp01(body.g + bevelLight * 1.05f),
                        Mathf.Clamp01(body.b + bevelLight * 1.12f),
                        body.a * mask);

                    // Crisp 1.8px outer chamfered bezel (uniform on every side when 9-sliced!)
                    float outerBorder = SmoothStep01(-2.0f, -0.7f, sd) * (1f - SmoothStep01(-0.15f, 0.75f, sd));
                    float topCatch = Mathf.Lerp(0.62f, 1.0f, SmoothStep01(0.08f, 0.95f, v));
                    rim[idx] = new Color(1f, 1f, 1f, outerBorder * topCatch * mask);

                    // Delicate 1.2px inset Art-Deco inner filigree frame (6px inside outer rim)
                    float sdInner = SignedDistChamferBox(px, py, halfW - 6.0f, halfH - 6.0f, Mathf.Max(6f, chamfer - 3.5f));
                    float innerLine = SmoothStep01(-1.25f, -0.35f, sdInner) * (1f - SmoothStep01(-0.10f, 0.55f, sdInner));
                    filigree[idx] = new Color(1f, 1f, 1f, innerLine * 0.85f * mask);
                }
            }

            shellTex.SetPixels(shell);
            shellTex.Apply(false, true);
            rimTex.SetPixels(rim);
            rimTex.Apply(false, true);
            filigreeTex.SetPixels(filigree);
            filigreeTex.Apply(false, true);
        }

        private static void BuildPrismBladeSet(
            int w,
            int h,
            out Texture2D shellTex,
            out Texture2D rimTex,
            out Texture2D maskTex)
        {
            shellTex = CreateTex($"Glassfall_PrismBladeShell_{w}x{h}", w, h);
            rimTex = CreateTex($"Glassfall_PrismBladeRim_{w}x{h}", w, h);
            maskTex = CreateTex($"Glassfall_PrismBladeMask_{w}x{h}", w, h);

            Color[] shell = new Color[w * h];
            Color[] rim = new Color[w * h];
            Color[] maskPx = new Color[w * h];

            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;
            float tipSlope = 0.82f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float px = x - w * 0.5f + 0.5f;

                    float sd = SignedDistHexBlade(px, py, halfW, halfH, tipSlope);
                    float mask = 1f - SmoothStep01(-0.85f, 0.85f, sd);
                    int idx = y * w + x;

                    if (mask <= 0.001f)
                    {
                        shell[idx] = Color.clear;
                        rim[idx] = Color.clear;
                        maskPx[idx] = Color.clear;
                        continue;
                    }

                    Color body = Color.Lerp(
                        new Color(0.036f, 0.062f, 0.110f, 0.95f),
                        new Color(0.080f, 0.130f, 0.208f, 0.92f),
                        v);

                    float tipZone = SmoothStep01(halfW - halfH * 1.05f, halfW - 3f, Mathf.Abs(px));
                    float tipBevel = tipZone * (0.08f + 0.09f * v);
                    float centerSheen = SmoothStep01(0.76f, 0.96f, v) * 0.07f;

                    shell[idx] = new Color(
                        Mathf.Clamp01(body.r + tipBevel + centerSheen),
                        Mathf.Clamp01(body.g + (tipBevel + centerSheen) * 1.06f),
                        Mathf.Clamp01(body.b + (tipBevel + centerSheen) * 1.12f),
                        body.a * mask);

                    // Crisp outer blade bezel + faceted tip chevron lines (cleanly inside left/right 9-slice caps!)
                    float outerBorder = SmoothStep01(-2.0f, -0.7f, sd) * (1f - SmoothStep01(-0.15f, 0.75f, sd));
                    float chevronX = halfW - halfH * tipSlope - 5.0f;
                    float chevronDist = Mathf.Abs(Mathf.Abs(px) - (chevronX - Mathf.Abs(py) * tipSlope * 0.62f));
                    float chevronLine = (1f - SmoothStep01(0.55f, 1.45f, chevronDist)) * (1f - SmoothStep01(halfH - 5f, halfH - 2f, Mathf.Abs(py)));

                    rim[idx] = new Color(1f, 1f, 1f, Mathf.Clamp01(outerBorder + chevronLine * 0.55f) * mask);
                    maskPx[idx] = new Color(1f, 1f, 1f, mask * SmoothStep01(-0.8f, -2.4f, sd));
                }
            }

            shellTex.SetPixels(shell);
            shellTex.Apply(false, true);
            rimTex.SetPixels(rim);
            rimTex.Apply(false, true);
            maskTex.SetPixels(maskPx);
            maskTex.Apply(false, true);
        }

        private static void BuildDiamondSocketPair(
            int size,
            out Texture2D shellTex,
            out Texture2D rimTex)
        {
            shellTex = CreateTex("Glassfall_DiamondSocketShell", size, size);
            rimTex = CreateTex("Glassfall_DiamondSocketRim", size, size);
            Color[] shell = new Color[size * size];
            Color[] rim = new Color[size * size];

            float half = size * 0.5f - 3f;
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float py = y - size * 0.5f + 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float px = x - size * 0.5f + 0.5f;
                    float sd = (Mathf.Abs(px) + Mathf.Abs(py) - half) * 0.70710678f;
                    float mask = 1f - SmoothStep01(-1.0f, 1.0f, sd);
                    int idx = y * size + x;
                    if (mask <= 0.001f)
                    {
                        shell[idx] = Color.clear;
                        rim[idx] = Color.clear;
                        continue;
                    }

                    Color body = Color.Lerp(
                        new Color(0.035f, 0.064f, 0.115f, 0.95f),
                        new Color(0.095f, 0.165f, 0.255f, 0.92f),
                        v);
                    shell[idx] = new Color(body.r, body.g, body.b, body.a * mask);

                    float outerRim = SmoothStep01(-2.6f, -0.9f, sd) * (1f - SmoothStep01(-0.25f, 0.85f, sd));
                    float innerRim = SmoothStep01(-7.0f, -5.8f, sd) * (1f - SmoothStep01(-5.4f, -4.2f, sd));
                    rim[idx] = new Color(1f, 1f, 1f, Mathf.Clamp01(outerRim + innerRim * 0.45f) * mask);
                }
            }

            shellTex.SetPixels(shell);
            shellTex.Apply(false, true);
            rimTex.SetPixels(rim);
            rimTex.Apply(false, true);
        }

        private static Texture2D CreateDiamondStudTexture(int size)
        {
            Texture2D tex = CreateTex("Glassfall_DiamondStud", size, size);
            Color[] px = new Color[size * size];
            float half = size * 0.5f - 2f;
            for (int y = 0; y < size; y++)
            {
                float py = y - size * 0.5f + 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float pxC = x - size * 0.5f + 0.5f;
                    float d = Mathf.Abs(pxC) + Mathf.Abs(py);
                    float outer = 1f - SmoothStep01(half - 1.2f, half + 0.8f, d);
                    float hollow = SmoothStep01(half * 0.34f, half * 0.52f, d);
                    float core = 1f - SmoothStep01(half * 0.20f, half * 0.34f, d);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(outer * hollow + core * 0.65f));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// Builds a 100% horizontally seamless (TextureWrapMode.Repeat) undulating liquid meniscus texture.
        /// Every sine harmonic and bubble wraps identically at u=0 and u=1 for completely invisible infinite scrolling!
        /// </summary>
        private static Texture2D CreateSeamlessLiquidWaveTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Glassfall_SeamlessLiquidWave",
                filterMode = FilterMode.Bilinear,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color[] px = new Color[w * h];
            const float twoPi = Mathf.PI * 2f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 = bottom, 1 = top
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w; // Exact periodic [0, 1)

                    // Strictly periodic integer harmonics (2 cycles + 4 cycles + 6 cycles)
                    float waveY = 0.74f
                        + 0.105f * Mathf.Sin(u * twoPi * 2f)
                        + 0.052f * Mathf.Cos(u * twoPi * 4f + 0.85f)
                        + 0.024f * Mathf.Sin(u * twoPi * 6f - 0.50f);

                    float belowSurface = 1f - SmoothStep01(waveY - 0.055f, waveY + 0.040f, v);
                    float meniscusCrest = Mathf.Exp(-Mathf.Pow((v - waveY) * 18f, 2f));
                    float depthGrad = Mathf.Lerp(0.46f, 0.94f, SmoothStep01(0f, waveY, v));

                    // Periodic wrapped bubble distances so bubbles NEVER clip at the u=0/1 seam!
                    float b1 = PeriodicBubble(u, v, 0.18f, 0.40f, 10f, 5.0f);
                    float b2 = PeriodicBubble(u, v, 0.52f, 0.28f, 12f, 5.5f);
                    float b3 = PeriodicBubble(u, v, 0.82f, 0.46f, 11f, 5.2f);
                    float bubbles = Mathf.Clamp01(b1 + b2 + b3) * belowSurface;

                    float lum = Mathf.Clamp01(depthGrad + meniscusCrest * 0.65f + bubbles * 0.50f);
                    float a = Mathf.Clamp01(belowSurface * 0.74f + meniscusCrest * 0.92f + bubbles * 0.38f);
                    px[y * w + x] = new Color(lum, lum, lum, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float PeriodicBubble(float u, float v, float cu, float cv, float scaleU, float scaleV)
        {
            float du = Mathf.Abs(u - cu);
            du = Mathf.Min(du, 1f - du);
            float dv = v - cv;
            float d2 = (du * scaleU) * (du * scaleU) + (dv * scaleV) * (dv * scaleV);
            return Mathf.Exp(-d2 * 6.5f);
        }

        private static Texture2D CreateChamberFillTexture(int w, int h)
        {
            Texture2D tex = CreateTex("Glassfall_LiquidChamberFill", w, h);
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f - 1.5f;
            float halfH = h * 0.5f - 1.5f;
            float chamfer = Mathf.Min(halfH * 0.62f, 6f);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float pxC = x - w * 0.5f + 0.5f;
                    float sd = SignedDistChamferBox(pxC, py, halfW, halfH, chamfer);
                    float mask = 1f - SmoothStep01(-0.85f, 0.85f, sd);
                    float grad = Mathf.Lerp(0.76f, 1.12f, v);
                    px[y * w + x] = new Color(grad, grad, grad, mask);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateVialGlassFrameTexture(int w, int h)
        {
            Texture2D tex = CreateTex("Glassfall_VialGlassFrame", w, h);
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f - 1.5f;
            float halfH = h * 0.5f - 1.5f;
            float chamfer = Mathf.Min(halfH * 0.62f, 6f);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float pxC = x - w * 0.5f + 0.5f;
                    float sd = SignedDistChamferBox(pxC, py, halfW, halfH, chamfer);
                    float mask = 1f - SmoothStep01(-0.85f, 0.85f, sd);
                    float rim = SmoothStep01(-2.0f, -0.7f, sd) * (1f - SmoothStep01(-0.15f, 0.80f, sd));
                    float glassSpec = SmoothStep01(0.72f, 0.90f, v) * (1f - SmoothStep01(0.90f, 0.99f, v)) * 0.30f;
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(rim + glassSpec) * mask);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateFiligreeLineTexture(int w, int h)
        {
            Texture2D tex = CreateTex("Glassfall_PrismFiligreeLine", w, h);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float line = Mathf.Exp(-ny * ny * 10f) * Mathf.Clamp01(1f - Mathf.Abs(nx));
                    px[y * w + x] = new Color(1f, 1f, 1f, line);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateSoftGlowTexture(int size)
        {
            Texture2D tex = CreateTex("Glassfall_HudSoftGlow", size, size);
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

        private static Texture2D CreateWaterRippleTexture(int size)
        {
            Texture2D tex = CreateTex("Glassfall_UiWaterRipple", size, size);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float outerRing = Mathf.Exp(-Mathf.Pow((d - 0.84f) * 18f, 2f));
                    float innerRing = Mathf.Exp(-Mathf.Pow((d - 0.62f) * 22f, 2f)) * 0.55f;
                    float a = Mathf.Clamp01(outerRing + innerRing) * (1f - SmoothStep01(0.92f, 1f, d));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateDropletBeadTexture(int size)
        {
            Texture2D tex = CreateTex("Glassfall_UiDropletBead", size, size);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float body = 1f - SmoothStep01(0.72f, 0.96f, d);
                    float rim = Mathf.Exp(-Mathf.Pow((d - 0.72f) * 8f, 2f)) * 0.45f;
                    float spec = Mathf.Exp(-Vector2.SqrMagnitude(new Vector2(nx + 0.28f, ny - 0.30f)) * 12f) * 0.75f;
                    float lum = Mathf.Clamp01(0.68f + rim + spec);
                    px[y * size + x] = new Color(lum, lum, lum, body);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float SignedDistChamferBox(float px, float py, float halfW, float halfH, float chamfer)
        {
            float ax = Mathf.Abs(px);
            float ay = Mathf.Abs(py);
            float dBox = Mathf.Max(ax - halfW, ay - halfH);
            float dChamfer = (ax + ay - (halfW + halfH - chamfer)) * 0.70710678f;
            return Mathf.Max(dBox, dChamfer);
        }

        private static float SignedDistHexBlade(float px, float py, float halfW, float halfH, float tipSlope)
        {
            float ax = Mathf.Abs(px);
            float ay = Mathf.Abs(py);
            float dVert = ay - halfH;
            float dSlope = (ax + ay * tipSlope - halfW) / Mathf.Sqrt(1f + tipSlope * tipSlope);
            return Mathf.Max(dVert, dSlope);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D CreateTex(string name, int w, int h)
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
