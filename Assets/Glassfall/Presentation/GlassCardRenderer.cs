using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Presentation
{
    internal enum GlassCardIconKind
    {
        ConductiveArc = 0,
        BroadBeam = 1,
        CapacitorCore = 2,
        HydroShock = 3,
        DropVortex = 4
    }

    internal readonly struct GlassCardSpec
    {
        public GlassCardSpec(
            string keyLabel,
            string badgeLabel,
            bool isSynergyBadge,
            string title,
            string headlineEffect,
            string tacticalNote,
            Color accent,
            GlassCardIconKind icon)
        {
            KeyLabel = keyLabel;
            BadgeLabel = badgeLabel;
            IsSynergyBadge = isSynergyBadge;
            Title = title;
            HeadlineEffect = headlineEffect;
            TacticalNote = tacticalNote;
            Accent = accent;
            Icon = icon;
        }

        public string KeyLabel { get; }
        public string BadgeLabel { get; }
        public bool IsSynergyBadge { get; }
        public string Title { get; }
        public string HeadlineEffect { get; }
        public string TacticalNote { get; }
        public Color Accent { get; }
        public GlassCardIconKind Icon { get; }
    }

    internal static class GlassCardRenderer
    {
        private static readonly Dictionary<GlassCardIconKind, Texture2D> IconCache =
            new Dictionary<GlassCardIconKind, Texture2D>(5);

        private static Texture2D _cardShellTex;
        private static Texture2D _cardAccentRimTex;
        private static Texture2D _cardTopWashTex;
        private static Texture2D _cardSheenTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _pillFillTex;
        private static Texture2D _pillBorderTex;

        private static GUIStyle _keyBadgeStyle;
        private static GUIStyle _tierBadgeStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _headlineStyle;
        private static GUIStyle _noteStyle;
        private static GUIStyle _ctaStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _keyBadgeStyle = null;
            _tierBadgeStyle = null;
            _titleStyle = null;
            _headlineStyle = null;
            _noteStyle = null;
            _ctaStyle = null;
        }

        public static bool DrawPrismCard(
            Rect baseRect,
            in GlassCardSpec spec,
            float entranceProgress01,
            ref float hoverAmount01,
            float deltaTime)
        {
            EnsureStyles();
            EnsureSharedTextures();

            float easedEntry = 1f - Mathf.Pow(1f - Mathf.Clamp01(entranceProgress01), 3f);
            float slideOffsetY = (1f - easedEntry) * 28f;
            bool isHovered = easedEntry > 0.55f &&
                baseRect.Contains(Event.current != null ? Event.current.mousePosition : Vector2.negativeInfinity);

            bool wasHovered = hoverAmount01 > 0.05f;
            float targetHover = isHovered ? 1f : 0f;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                if (isHovered && !wasHovered)
                    GlassfallAudioDirector.PlayCardHover();
                hoverAmount01 = Mathf.MoveTowards(hoverAmount01, targetHover, Mathf.Max(0.001f, deltaTime) * 8.5f);
            }
            float smoothHover = hoverAmount01 * hoverAmount01 * (3f - 2f * hoverAmount01);
            float liftY = -10f * smoothHover;

            // Subtle scale bloom on hover
            float grow = smoothHover * 4f;
            Rect rect = new Rect(
                baseRect.x - grow * 0.5f,
                baseRect.y + slideOffsetY + liftY - grow * 0.5f,
                baseRect.width + grow,
                baseRect.height + grow);

            Color prevGuiColor = GUI.color;
            float alpha = prevGuiColor.a * easedEntry;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f);

            // 1. Soft ambient outer shadow (no hard rectangle)
            GUI.color = new Color(0f, 0.01f, 0.04f, (0.58f + smoothHover * 0.22f) * alpha);
            GUI.DrawTexture(
                new Rect(rect.x - 18f, rect.y - 4f + smoothHover * 8f, rect.width + 36f, rect.height + 34f),
                _softGlowTex);

            // 2. Luminous accent aura behind card (subtle idle, strong on hover)
            GUI.color = new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.12f + smoothHover * 0.28f + pulse * 0.04f) * alpha);
            GUI.DrawTexture(
                new Rect(rect.x - 24f, rect.y - 24f, rect.width + 48f, rect.height + 48f),
                _softGlowTex);

            // 3. Invisible click button (keeps chamfered visual silhouette pure)
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (clicked)
            {
                Vector2 clickPt = Event.current != null && rect.Contains(Event.current.mousePosition)
                    ? Event.current.mousePosition
                    : rect.center;
                GlassUiTheme.SpawnWaterSplash(clickPt, spec.Accent);
                GlassfallAudioDirector.PlayCardSelect();
            }

            // 4. 9-sliced Chamfered Art-Deco obsidian-glass card shell (crisp 45° corners at any size!)
            float cardSlice = Mathf.Min(32f, Mathf.Min(rect.width, rect.height) * 0.35f);
            GUI.color = new Color(
                Mathf.Lerp(0.94f, 1f, smoothHover),
                Mathf.Lerp(0.96f, 1f, smoothHover),
                1f,
                0.97f * alpha);
            GlassUiTheme.DrawNineSlice(rect, _cardShellTex, 32f, 32f, cardSlice, cardSlice);

            // 5. Subtle upper refractive wash inside chamfered card
            GUI.color = new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.20f + smoothHover * 0.16f) * alpha);
            GUI.DrawTexture(rect, _cardTopWashTex, ScaleMode.StretchToFill, true);

            // 6. Hover diagonal glass reflection sweep clipped to card
            if (smoothHover > 0.02f)
            {
                float sweep = Mathf.Repeat(Time.unscaledTime * 0.65f, 1.6f) - 0.3f;
                GUI.BeginGroup(rect);
                GUI.color = new Color(0.88f, 0.98f, 1f, 0.20f * smoothHover * alpha);
                float sheenW = rect.width * 0.72f;
                GUI.DrawTexture(
                    new Rect(sweep * (rect.width + sheenW) - sheenW, 0f, sheenW, rect.height),
                    _cardSheenTex,
                    ScaleMode.StretchToFill,
                    true);
                GUI.EndGroup();
            }

            // 7. 9-sliced Art-Deco champagne-gold chamfered bezel + inset filigree
            Color rimTint = Color.Lerp(GlassUiTheme.ChampagneGold, spec.Accent, 0.35f + smoothHover * 0.40f);
            GUI.color = new Color(
                Mathf.Lerp(rimTint.r, 1f, smoothHover * 0.18f),
                Mathf.Lerp(rimTint.g, 1f, smoothHover * 0.18f),
                Mathf.Lerp(rimTint.b, 1f, smoothHover * 0.18f),
                (0.76f + smoothHover * 0.24f) * alpha);
            GlassUiTheme.DrawNineSlice(rect, _cardAccentRimTex, 32f, 32f, cardSlice, cardSlice);

            const float pad = 20f;

            // 8. Top-left chamfered diamond keycap [1]
            Rect keyRect = new Rect(rect.x + pad, rect.y + 18f, 44f, 24f);
            GlassUiTheme.DrawGlassPill(keyRect, spec.Accent, alpha, 0.12f + smoothHover * 0.22f);
            GUI.color = new Color(
                Mathf.Lerp(GlassUiTheme.ChampagneGold.r, 1f, 0.45f),
                Mathf.Lerp(GlassUiTheme.ChampagneGold.g, 1f, 0.45f),
                Mathf.Lerp(GlassUiTheme.ChampagneGold.b, 1f, 0.45f),
                alpha);
            GUI.Label(keyRect, spec.KeyLabel, _keyBadgeStyle);

            // 9. Top-right faceted tier / synergy blade badge (sized to content so long labels never clip!)
            if (!string.IsNullOrEmpty(spec.BadgeLabel))
            {
                Color badgeCol = spec.IsSynergyBadge
                    ? new Color(1f, 0.84f, 0.36f, 1f)
                    : Color.Lerp(GlassUiTheme.ChampagneGold, spec.Accent, 0.45f);
                float maxBadgeW = Mathf.Max(110f, rect.width - pad * 2f - 52f);
                float preferredW = Mathf.Max(spec.IsSynergyBadge ? 148f : 122f, spec.BadgeLabel.Length * 7.2f + 26f);
                float badgeW = Mathf.Min(maxBadgeW, preferredW);
                Rect badgeRect = new Rect(rect.xMax - pad - badgeW, rect.y + 18f, badgeW, 24f);
                GlassUiTheme.DrawGlassPill(badgeRect, badgeCol, alpha, spec.IsSynergyBadge ? 0.24f : 0.10f);
                GUI.color = new Color(badgeCol.r, badgeCol.g, badgeCol.b, alpha);
                GUI.Label(badgeRect, spec.BadgeLabel, _tierBadgeStyle);
            }

            // 10. Faceted Art-Deco diamond emblem medallion with luminous halo
            bool compactCard = rect.height < 350f;
            float iconBaseSize = compactCard ? 72f : 84f;
            float iconSize = Mathf.Lerp(iconBaseSize, iconBaseSize + 7f, smoothHover);
            float iconCenterX = rect.x + rect.width * 0.5f;
            float iconCenterY = rect.y + (compactCard ? 82f : 92f);

            float socketSize = iconSize * 1.12f;
            GlassUiTheme.DrawDiamondSocket(
                new Rect(iconCenterX - socketSize * 0.5f, iconCenterY - socketSize * 0.5f, socketSize, socketSize),
                spec.Accent,
                alpha,
                0.22f + smoothHover * 0.22f + pulse * 0.05f);

            // Crisp 128x128 transparent SDF emblem nested inside diamond socket
            Texture2D iconTex = GetOrCreateIcon(spec.Icon);
            float glyphSize = iconSize * 0.72f;
            GUI.color = new Color(
                Mathf.Lerp(spec.Accent.r, 1f, 0.42f + smoothHover * 0.22f),
                Mathf.Lerp(spec.Accent.g, 1f, 0.42f + smoothHover * 0.22f),
                Mathf.Lerp(spec.Accent.b, 1f, 0.42f + smoothHover * 0.22f),
                alpha);
            GUI.DrawTexture(
                new Rect(iconCenterX - glyphSize * 0.5f, iconCenterY - glyphSize * 0.5f, glyphSize, glyphSize),
                iconTex,
                ScaleMode.ScaleToFit,
                true);

            // 11. Card Title (with subtle dark drop-shadow for crisp readability)
            float titleY = iconCenterY + iconBaseSize * 0.56f + 6f;
            Rect titleRect = new Rect(rect.x + pad, titleY, rect.width - pad * 2f, 32f);
            GUI.color = new Color(0f, 0.02f, 0.06f, 0.72f * alpha);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 1.5f, titleRect.width, titleRect.height), spec.Title, _titleStyle);
            GUI.color = new Color(0.96f, 0.98f, 1f, alpha);
            GUI.Label(titleRect, spec.Title, _titleStyle);

            // 12. Tapered champagne-gold filigree divider with center diamond prism
            float divY = titleRect.yMax + 2f;
            Color divCol = Color.Lerp(GlassUiTheme.ChampagneGold, spec.Accent, smoothHover * 0.55f);
            GlassUiTheme.DrawPrismDivider(
                new Rect(rect.x + pad * 1.3f, divY, rect.width - pad * 2.6f, 9f),
                divCol,
                (0.70f + smoothHover * 0.30f) * alpha);

            // 13. Punchy headline effect + 14. Tactical flavor note (adaptive vertical split prevents collision)
            float bodyTop = divY + 12f;
            float ctaTop = rect.yMax - 42f;
            float bodyAvail = Mathf.Max(64f, (ctaTop - 8f) - bodyTop);
            float headlineH = bodyAvail * 0.54f;
            float noteH = bodyAvail * 0.46f;

            GUI.color = new Color(
                Mathf.Lerp(spec.Accent.r, 1f, 0.58f),
                Mathf.Lerp(spec.Accent.g, 1f, 0.58f),
                Mathf.Lerp(spec.Accent.b, 1f, 0.58f),
                alpha);
            GUI.Label(
                new Rect(rect.x + pad, bodyTop, rect.width - pad * 2f, headlineH),
                spec.HeadlineEffect,
                _headlineStyle);

            GUI.color = new Color(0.76f, 0.85f, 0.93f, 0.88f * alpha);
            GUI.Label(
                new Rect(rect.x + pad + 2f, bodyTop + headlineH, rect.width - (pad + 2f) * 2f, noteH),
                spec.TacticalNote,
                _noteStyle);

            // 15. Bottom chamfered liquid-meniscus CTA blade (fills with GPU-masked liquid wave ONLY on hover!)
            Rect ctaRect = new Rect(rect.x + (rect.width - 156f) * 0.5f, ctaTop, 156f, 26f);
            GlassUiTheme.DrawGlassPill(ctaRect, spec.Accent, alpha, 0.08f + smoothHover * 0.22f, liquidWave01: smoothHover);
            GUI.color = new Color(
                Mathf.Lerp(0.80f, 1f, smoothHover),
                Mathf.Lerp(0.88f, 1f, smoothHover),
                Mathf.Lerp(0.95f, 1f, smoothHover),
                (0.78f + smoothHover * 0.22f) * alpha);
            GUI.Label(ctaRect, smoothHover > 0.35f ? "SEÇ" : $"TUŞ {spec.KeyLabel}", _ctaStyle);

            GUI.color = prevGuiColor;
            return clicked;
        }

        private static void DrawPill(Rect rect, Color fillColor, Color borderColor)
        {
            GUI.color = fillColor;
            GUI.DrawTexture(rect, _pillFillTex, ScaleMode.StretchToFill, true);
            GUI.color = borderColor;
            GUI.DrawTexture(rect, _pillBorderTex, ScaleMode.StretchToFill, true);
        }

        private static void EnsureStyles()
        {
            if (_titleStyle != null)
                return;

            _keyBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _keyBadgeStyle.normal.textColor = Color.white;

            _tierBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _tierBadgeStyle.normal.textColor = Color.white;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _titleStyle.normal.textColor = Color.white;

            _headlineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _headlineStyle.normal.textColor = Color.white;

            _noteStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _noteStyle.normal.textColor = Color.white;

            _ctaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _ctaStyle.normal.textColor = Color.white;
        }

        private static void EnsureSharedTextures()
        {
            if (_cardShellTex != null)
                return;

            BuildCardTextures();
            _softGlowTex = CreateSoftGlowTexture(128);
            BuildPillTextures(128, 36);
        }

        private static void BuildCardTextures()
        {
            const int w = 256;
            const int h = 360;

            _cardShellTex = CreateTexture("Glassfall_CardShell", w, h);
            _cardAccentRimTex = CreateTexture("Glassfall_CardAccentRim", w, h);
            _cardTopWashTex = CreateTexture("Glassfall_CardTopWash", w, h);
            _cardSheenTex = CreateTexture("Glassfall_CardSheen", 128, 256);

            Color[] shellPixels = new Color[w * h];
            Color[] rimPixels = new Color[w * h];
            Color[] washPixels = new Color[w * h];

            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;

            for (int y = 0; y < h; y++)
            {
                // Texture2D y=0 is bottom, y=h-1 is top
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;

                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float px = x - w * 0.5f + 0.5f;

                    float sd = SignedDistChamferBox(px, py, halfW, halfH, 22f);
                    float mask = 1f - SmoothStep01(-1.1f, 1.0f, sd);
                    int idx = y * w + x;

                    if (mask <= 0.001f)
                    {
                        shellPixels[idx] = Color.clear;
                        rimPixels[idx] = Color.clear;
                        washPixels[idx] = Color.clear;
                        continue;
                    }

                    // Deep obsidian-indigo Art-Deco glass body
                    Color bottomCol = new Color(0.026f, 0.044f, 0.080f, 0.96f);
                    Color midCol = new Color(0.044f, 0.076f, 0.132f, 0.95f);
                    Color topCol = new Color(0.076f, 0.128f, 0.205f, 0.93f);
                    Color body = v < 0.55f
                        ? Color.Lerp(bottomCol, midCol, v / 0.55f)
                        : Color.Lerp(midCol, topCol, (v - 0.55f) / 0.45f);

                    // Subtle prism diagonal glass reflection
                    float diag = u * 0.72f + (1f - v) * 1.15f;
                    float sheenBand = Mathf.Exp(-Mathf.Pow((diag - 0.34f) * 8.5f, 2f)) * 0.075f;
                    float sheenBand2 = Mathf.Exp(-Mathf.Pow((diag - 0.52f) * 18f, 2f)) * 0.035f;

                    // Crisp inner bevel highlight
                    float innerRim = SmoothStep01(-3.2f, -0.8f, sd) * (1f - SmoothStep01(-0.8f, 0.6f, sd));
                    float rimLight = Mathf.Clamp01(0.28f + v * 0.45f + (1f - u) * 0.22f);

                    float add = sheenBand + sheenBand2 + innerRim * rimLight * 0.16f;
                    shellPixels[idx] = new Color(
                        Mathf.Clamp01(body.r + add),
                        Mathf.Clamp01(body.g + add * 1.06f),
                        Mathf.Clamp01(body.b + add * 1.12f),
                        body.a * mask);

                    // Chamfered outer bezel + inset Art-Deco filigree frame (pure 9-slice ready, zero stretched studs!)
                    float borderBand = SmoothStep01(-2.2f, -0.8f, sd) * (1f - SmoothStep01(-0.20f, 0.80f, sd));
                    float sdInner = SignedDistChamferBox(px, py, halfW - 7.5f, halfH - 7.5f, 16f);
                    float innerFiligree = SmoothStep01(-1.25f, -0.35f, sdInner) * (1f - SmoothStep01(-0.10f, 0.55f, sdInner));
                    float rimAlpha = Mathf.Clamp01(borderBand * 0.95f + innerFiligree * 0.52f) * mask;
                    rimPixels[idx] = new Color(1f, 1f, 1f, rimAlpha);

                    // Smooth radial/vertical top light wash inside the chamfered card
                    float radialTop = Mathf.Exp(-(Mathf.Pow((u - 0.5f) * 2.0f, 2f) + Mathf.Pow((v - 0.80f) * 2.6f, 2f)));
                    float linearTop = SmoothStep01(0.45f, 1.0f, v) * 0.28f;
                    washPixels[idx] = new Color(1f, 1f, 1f, Mathf.Clamp01(radialTop * 0.65f + linearTop) * mask);
                }
            }

            _cardShellTex.SetPixels(shellPixels);
            _cardShellTex.Apply(false, true);

            _cardAccentRimTex.SetPixels(rimPixels);
            _cardAccentRimTex.Apply(false, true);

            _cardTopWashTex.SetPixels(washPixels);
            _cardTopWashTex.Apply(false, true);

            // Angled glass sheen sweep texture
            Color[] sheenPixels = new Color[128 * 256];
            for (int y = 0; y < 256; y++)
            {
                float v = (y + 0.5f) / 256f;
                for (int x = 0; x < 128; x++)
                {
                    float u = (x + 0.5f) / 128f;
                    float tilted = u - (v - 0.5f) * 0.45f;
                    float core = Mathf.Exp(-Mathf.Pow((tilted - 0.5f) * 5.2f, 2f));
                    float edgeFade = SmoothStep01(0f, 0.14f, v) * SmoothStep01(0f, 0.14f, 1f - v);
                    sheenPixels[y * 128 + x] = new Color(1f, 1f, 1f, core * edgeFade);
                }
            }

            _cardSheenTex.SetPixels(sheenPixels);
            _cardSheenTex.Apply(false, true);
        }

        private static Texture2D CreateSoftGlowTexture(int size)
        {
            Texture2D tex = CreateTexture("Glassfall_CardSoftGlow", size, size);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float falloff = Mathf.Exp(-r2 * 4.2f) * (1f - SmoothStep01(0.75f, 1.0f, Mathf.Sqrt(r2)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(falloff));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static void BuildPillTextures(int w, int h)
        {
            _pillFillTex = CreateTexture("Glassfall_PillFill", w, h);
            _pillBorderTex = CreateTexture("Glassfall_PillBorder", w, h);

            Color[] fillPixels = new Color[w * h];
            Color[] borderPixels = new Color[w * h];

            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;
            float r = halfH;

            for (int y = 0; y < h; y++)
            {
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float px = x - w * 0.5f + 0.5f;
                    float sd = SignedDistRoundedBox(px, py, halfW, halfH, r);
                    float mask = 1f - SmoothStep01(-1.0f, 1.0f, sd);
                    float border = SmoothStep01(-2.4f, -0.8f, sd) * (1f - SmoothStep01(-0.4f, 0.9f, sd));

                    int idx = y * w + x;
                    fillPixels[idx] = new Color(1f, 1f, 1f, mask);
                    borderPixels[idx] = new Color(1f, 1f, 1f, border * mask);
                }
            }

            _pillFillTex.SetPixels(fillPixels);
            _pillFillTex.Apply(false, true);

            _pillBorderTex.SetPixels(borderPixels);
            _pillBorderTex.Apply(false, true);
        }

        private static Texture2D CreateDividerTexture(int w, int h)
        {
            Texture2D tex = CreateTexture("Glassfall_CardDivider", w, h);
            Color[] pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float line = Mathf.Exp(-ny * ny * 18f) * Mathf.Clamp01(1f - Mathf.Abs(nx));
                    float diamond = 1f - SmoothStep01(0.05f, 0.14f, Mathf.Abs(nx) * 2.2f + Mathf.Abs(ny) * 0.28f);
                    float a = Mathf.Clamp01(line * 0.62f + diamond * 0.95f);
                    pixels[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        internal static Texture2D GetOrCreateIcon(GlassCardIconKind kind)
        {
            if (IconCache.TryGetValue(kind, out Texture2D existing) && existing != null)
                return existing;

            const int size = 128;
            Texture2D tex = CreateTexture($"Glassfall_CardIcon_{kind}", size, size);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    // Dark recessed glass medallion base
                    float medallionMask = 1f - SmoothStep01(0.84f, 0.89f, dist);

                    // Crisp luminous outer bezel ring + subtle dashed inner ring
                    float outerRing = Mathf.Exp(-Mathf.Pow((dist - 0.85f) * 26f, 2f)) * 0.92f;
                    float innerRing = Mathf.Exp(-Mathf.Pow((dist - 0.72f) * 32f, 2f)) * 0.28f *
                        (0.65f + 0.35f * Mathf.Cos(angle * 4f));

                    // Top-left glass dome specular glint inside medallion
                    float glintDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.28f, 0.34f));
                    float glassGlint = Mathf.Exp(-glintDist * glintDist * 5.5f) * 0.16f * medallionMask;

                    // Crisp high-contrast SDF symbol
                    float glyph = EvaluateIconGlyph(kind, nx, ny, dist, angle);
                    float glyphGlow = EvaluateIconGlow(kind, nx, ny, dist) * 0.35f * medallionMask;

                    // Dark translucent disc underneath makes the glowing emblem pop cleanly
                    float darkDiscAlpha = medallionMask * 0.58f;
                    float lightAlpha = Mathf.Clamp01(outerRing + innerRing + glassGlint + glyphGlow + glyph);
                    float finalAlpha = Mathf.Clamp01(Mathf.Max(darkDiscAlpha, lightAlpha));

                    if (finalAlpha <= 0.002f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    // Mix dark recessed glass tint with bright white-hot glyph
                    float lum = Mathf.Clamp01(0.14f + outerRing * 0.86f + innerRing * 0.60f + glassGlint * 1.4f + glyphGlow * 0.9f + glyph * 1.15f);
                    pixels[y * size + x] = new Color(lum, lum, lum, finalAlpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            IconCache[kind] = tex;
            return tex;
        }

        private static float EvaluateIconGlyph(GlassCardIconKind kind, float x, float y, float dist, float angle)
        {
            Vector2 p = new Vector2(x, y);
            switch (kind)
            {
                case GlassCardIconKind.ConductiveArc:
                {
                    // Sharp electric lightning bolt piercing a water ring
                    float s1 = SegmentAlpha(p, new Vector2(0.16f, 0.52f), new Vector2(-0.20f, 0.04f), 0.068f);
                    float s2 = SegmentAlpha(p, new Vector2(-0.20f, 0.04f), new Vector2(0.18f, 0.00f), 0.064f);
                    float s3 = SegmentAlpha(p, new Vector2(0.18f, 0.00f), new Vector2(-0.16f, -0.52f), 0.068f);
                    float spark1 = CircleAlpha(p, new Vector2(-0.34f, 0.32f), 0.055f);
                    float spark2 = CircleAlpha(p, new Vector2(0.36f, -0.28f), 0.055f);
                    return Mathf.Clamp01(Mathf.Max(Mathf.Max(s1, s2), Mathf.Max(s3, Mathf.Max(spark1, spark2))));
                }

                case GlassCardIconKind.BroadBeam:
                {
                    // Twin droplets connected by a sweeping dual-wave plasma arc
                    float dLeft = CircleAlpha(p, new Vector2(-0.44f, 0f), 0.165f);
                    float dRight = CircleAlpha(p, new Vector2(0.44f, 0f), 0.165f);
                    float coreBeam = SegmentAlpha(p, new Vector2(-0.32f, 0f), new Vector2(0.32f, 0f), 0.045f);
                    float upperArc = Mathf.Abs(x) < 0.36f
                        ? Mathf.Exp(-Mathf.Pow((y - (0.19f - x * x * 0.9f)) * 22f, 2f)) * 0.85f
                        : 0f;
                    float lowerArc = Mathf.Abs(x) < 0.36f
                        ? Mathf.Exp(-Mathf.Pow((y + (0.19f - x * x * 0.9f)) * 22f, 2f)) * 0.85f
                        : 0f;
                    return Mathf.Clamp01(Mathf.Max(Mathf.Max(dLeft, dRight), Mathf.Max(coreBeam, Mathf.Max(upperArc, lowerArc))));
                }

                case GlassCardIconKind.CapacitorCore:
                {
                    // Faceted diamond prism + concentric segmented charge rings + cardinal ticks
                    float diamond = 1f - SmoothStep01(0.20f, 0.25f, Mathf.Abs(x) + Mathf.Abs(y));
                    float ring = Mathf.Exp(-Mathf.Pow((dist - 0.48f) * 24f, 2f)) *
                        SmoothStep01(-0.15f, 0.20f, Mathf.Cos(angle * 4f + 0.785f));
                    float tickN = SegmentAlpha(p, new Vector2(0f, 0.36f), new Vector2(0f, 0.60f), 0.032f);
                    float tickS = SegmentAlpha(p, new Vector2(0f, -0.36f), new Vector2(0f, -0.60f), 0.032f);
                    float tickE = SegmentAlpha(p, new Vector2(0.36f, 0f), new Vector2(0.60f, 0f), 0.032f);
                    float tickW = SegmentAlpha(p, new Vector2(-0.36f, 0f), new Vector2(-0.60f, 0f), 0.032f);
                    float ticks = Mathf.Max(Mathf.Max(tickN, tickS), Mathf.Max(tickE, tickW));
                    return Mathf.Clamp01(Mathf.Max(diamond, Mathf.Max(ring * 0.92f, ticks)));
                }

                case GlassCardIconKind.HydroShock:
                {
                    // Concentric hydro shockwaves + crisp 4-point starburst center
                    float waveOuter = Mathf.Exp(-Mathf.Pow((dist - 0.56f) * 20f, 2f)) * 0.88f;
                    float waveInner = Mathf.Exp(-Mathf.Pow((dist - 0.34f) * 22f, 2f)) * 0.95f;
                    float star = 1f - SmoothStep01(0.14f, 0.20f, Mathf.Pow(Mathf.Abs(x), 0.65f) + Mathf.Pow(Mathf.Abs(y), 0.65f));
                    return Mathf.Clamp01(Mathf.Max(Mathf.Max(waveOuter, waveInner), star));
                }

                default: // DropVortex
                {
                    // Sculpted teardrop water droplet + 3 orbiting micro droplets
                    float dropBase = CircleAlpha(p, new Vector2(0f, -0.10f), 0.24f);
                    float tipDist = Vector2.Distance(p, new Vector2(0f, 0.14f));
                    float teardrop = y > -0.10f && y < 0.44f
                        ? 1f - SmoothStep01(0.0f, 0.045f, Mathf.Abs(x) - Mathf.Max(0f, (0.42f - y) * 0.48f))
                        : 0f;
                    float mainDrop = Mathf.Max(dropBase, teardrop * (1f - SmoothStep01(0.38f, 0.44f, y)) * (1f - SmoothStep01(0.18f, 0.55f, tipDist)));
                    float sat1 = CircleAlpha(p, new Vector2(0.45f, 0.24f), 0.085f);
                    float sat2 = CircleAlpha(p, new Vector2(-0.46f, 0.14f), 0.075f);
                    float sat3 = CircleAlpha(p, new Vector2(0.14f, -0.48f), 0.080f);
                    return Mathf.Clamp01(Mathf.Max(mainDrop, Mathf.Max(sat1, Mathf.Max(sat2, sat3))));
                }
            }
        }

        private static float EvaluateIconGlow(GlassCardIconKind kind, float x, float y, float dist)
        {
            return Mathf.Exp(-dist * dist * 3.4f);
        }

        private static float SignedDistChamferBox(float px, float py, float halfW, float halfH, float chamfer)
        {
            float ax = Mathf.Abs(px);
            float ay = Mathf.Abs(py);
            float dBox = Mathf.Max(ax - halfW, ay - halfH);
            float dChamfer = (ax + ay - (halfW + halfH - chamfer)) * 0.70710678f;
            return Mathf.Max(dBox, dChamfer);
        }

        private static float SignedDistRoundedBox(float px, float py, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(px) - (halfW - radius);
            float qy = Mathf.Abs(py) - (halfH - radius);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float CircleAlpha(Vector2 p, Vector2 center, float radius)
        {
            float d = Vector2.Distance(p, center);
            return 1f - SmoothStep01(radius - 0.035f, radius + 0.025f, d);
        }

        private static float SegmentAlpha(Vector2 p, Vector2 a, Vector2 b, float thickness)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            float d = Vector2.Distance(p, a + ab * t);
            return 1f - SmoothStep01(thickness - 0.022f, thickness + 0.022f, d);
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
