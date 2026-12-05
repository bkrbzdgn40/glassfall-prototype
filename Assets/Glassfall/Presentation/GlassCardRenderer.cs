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
        private static Texture2D _dividerTex;

        private static GUIStyle _keyBadgeStyle;
        private static GUIStyle _tierBadgeStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _headlineStyle;
        private static GUIStyle _noteStyle;
        private static GUIStyle _ctaStyle;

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
            if (isHovered && !wasHovered && Event.current != null && Event.current.type == EventType.Repaint)
                GlassfallAudioDirector.PlayCardHover();
            hoverAmount01 = Mathf.MoveTowards(hoverAmount01, targetHover, Mathf.Max(0.001f, deltaTime) * 8.5f);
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

            // 3. Invisible click button (keeps rounded visual silhouette pure)
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (clicked)
                GlassfallAudioDirector.PlayCardSelect();

            // 4. Rounded frosted-glass card shell
            GUI.color = new Color(
                Mathf.Lerp(0.92f, 1f, smoothHover),
                Mathf.Lerp(0.95f, 1f, smoothHover),
                1f,
                0.96f * alpha);
            GUI.DrawTexture(rect, _cardShellTex, ScaleMode.StretchToFill, true);

            // 5. Rounded top-half accent light wash (smooth vertical fade inside rounded mask)
            GUI.color = new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.26f + smoothHover * 0.18f) * alpha);
            GUI.DrawTexture(rect, _cardTopWashTex, ScaleMode.StretchToFill, true);

            // 6. Hover diagonal glass reflection sweep clipped to card
            if (smoothHover > 0.02f)
            {
                float sweep = Mathf.Repeat(Time.unscaledTime * 0.65f, 1.6f) - 0.3f;
                GUI.BeginGroup(rect);
                GUI.color = new Color(0.88f, 0.98f, 1f, 0.22f * smoothHover * alpha);
                float sheenW = rect.width * 0.72f;
                GUI.DrawTexture(
                    new Rect(sweep * (rect.width + sheenW) - sheenW, 0f, sheenW, rect.height),
                    _cardSheenTex,
                    ScaleMode.StretchToFill,
                    true);
                GUI.EndGroup();
            }

            // 7. Glowing rounded prism border + top crown highlight
            GUI.color = new Color(
                Mathf.Lerp(spec.Accent.r, 1f, smoothHover * 0.28f),
                Mathf.Lerp(spec.Accent.g, 1f, smoothHover * 0.28f),
                Mathf.Lerp(spec.Accent.b, 1f, smoothHover * 0.28f),
                (0.68f + smoothHover * 0.32f) * alpha);
            GUI.DrawTexture(rect, _cardAccentRimTex, ScaleMode.StretchToFill, true);

            const float pad = 18f;

            // 8. Top-left rounded keycap pill [1]
            Rect keyRect = new Rect(rect.x + pad, rect.y + 15f, 38f, 24f);
            DrawPill(
                keyRect,
                new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.16f + smoothHover * 0.22f) * alpha),
                new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.58f + smoothHover * 0.36f) * alpha));
            GUI.color = new Color(
                Mathf.Lerp(spec.Accent.r, 1f, 0.45f),
                Mathf.Lerp(spec.Accent.g, 1f, 0.45f),
                Mathf.Lerp(spec.Accent.b, 1f, 0.45f),
                alpha);
            GUI.Label(keyRect, spec.KeyLabel, _keyBadgeStyle);

            // 9. Top-right rounded tier / synergy pill
            if (!string.IsNullOrEmpty(spec.BadgeLabel))
            {
                Color badgeCol = spec.IsSynergyBadge
                    ? new Color(1f, 0.86f, 0.28f, 1f)
                    : new Color(Mathf.Lerp(spec.Accent.r, 0.85f, 0.45f), Mathf.Lerp(spec.Accent.g, 0.94f, 0.45f), Mathf.Lerp(spec.Accent.b, 1f, 0.45f), 1f);
                float badgeW = spec.IsSynergyBadge ? 140f : 118f;
                Rect badgeRect = new Rect(rect.xMax - pad - badgeW, rect.y + 15f, badgeW, 24f);
                DrawPill(
                    badgeRect,
                    new Color(badgeCol.r, badgeCol.g, badgeCol.b, (spec.IsSynergyBadge ? 0.22f : 0.12f) * alpha),
                    new Color(badgeCol.r, badgeCol.g, badgeCol.b, (spec.IsSynergyBadge ? 0.88f : 0.44f) * alpha));
                GUI.color = new Color(badgeCol.r, badgeCol.g, badgeCol.b, alpha);
                GUI.Label(badgeRect, spec.BadgeLabel, _tierBadgeStyle);
            }

            // 10. Luminous emblem medallion with radial bloom behind it
            float iconBaseSize = 86f;
            float iconSize = Mathf.Lerp(iconBaseSize, iconBaseSize + 8f, smoothHover);
            float iconCenterX = rect.x + rect.width * 0.5f;
            float iconCenterY = rect.y + 88f;

            // Soft colored halo behind medallion
            float haloSize = iconSize * (1.72f + smoothHover * 0.22f + pulse * 0.08f);
            GUI.color = new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.34f + smoothHover * 0.28f + pulse * 0.06f) * alpha);
            GUI.DrawTexture(
                new Rect(iconCenterX - haloSize * 0.5f, iconCenterY - haloSize * 0.5f, haloSize, haloSize),
                _softGlowTex,
                ScaleMode.StretchToFill,
                true);

            // Crisp 128x128 transparent SDF emblem
            Texture2D iconTex = GetOrCreateIcon(spec.Icon);
            GUI.color = new Color(
                Mathf.Lerp(spec.Accent.r, 1f, 0.35f + smoothHover * 0.25f),
                Mathf.Lerp(spec.Accent.g, 1f, 0.35f + smoothHover * 0.25f),
                Mathf.Lerp(spec.Accent.b, 1f, 0.35f + smoothHover * 0.25f),
                alpha);
            GUI.DrawTexture(
                new Rect(iconCenterX - iconSize * 0.5f, iconCenterY - iconSize * 0.5f, iconSize, iconSize),
                iconTex,
                ScaleMode.ScaleToFit,
                true);

            // 11. Card Title (with subtle dark drop-shadow for crisp readability)
            Rect titleRect = new Rect(rect.x + pad, rect.y + 136f, rect.width - pad * 2f, 32f);
            GUI.color = new Color(0f, 0.02f, 0.06f, 0.72f * alpha);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 1.5f, titleRect.width, titleRect.height), spec.Title, _titleStyle);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(titleRect, spec.Title, _titleStyle);

            // 12. Tapered luminous glass divider with center diamond spark
            GUI.color = new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.65f + smoothHover * 0.30f) * alpha);
            GUI.DrawTexture(
                new Rect(rect.x + pad * 1.4f, rect.y + 170f, rect.width - pad * 2.8f, 7f),
                _dividerTex,
                ScaleMode.StretchToFill,
                true);

            // 13. Punchy headline effect
            GUI.color = new Color(
                Mathf.Lerp(spec.Accent.r, 1f, 0.58f),
                Mathf.Lerp(spec.Accent.g, 1f, 0.58f),
                Mathf.Lerp(spec.Accent.b, 1f, 0.58f),
                alpha);
            GUI.Label(
                new Rect(rect.x + pad, rect.y + 182f, rect.width - pad * 2f, 58f),
                spec.HeadlineEffect,
                _headlineStyle);

            // 14. Tactical flavor note
            GUI.color = new Color(0.76f, 0.87f, 0.96f, 0.88f * alpha);
            GUI.Label(
                new Rect(rect.x + pad + 4f, rect.yMax - 92f, rect.width - (pad + 4f) * 2f, 48f),
                spec.TacticalNote,
                _noteStyle);

            // 15. Bottom tactile CTA pill (illuminates smoothly on hover)
            Rect ctaRect = new Rect(rect.x + (rect.width - 136f) * 0.5f, rect.yMax - 36f, 136f, 22f);
            DrawPill(
                ctaRect,
                new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.07f + smoothHover * 0.24f) * alpha),
                new Color(spec.Accent.r, spec.Accent.g, spec.Accent.b, (0.24f + smoothHover * 0.68f) * alpha));
            GUI.color = new Color(
                Mathf.Lerp(0.72f, 1f, smoothHover),
                Mathf.Lerp(0.84f, 1f, smoothHover),
                Mathf.Lerp(0.94f, 1f, smoothHover),
                (0.68f + smoothHover * 0.32f) * alpha);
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
            _dividerTex = CreateDividerTexture(128, 12);
        }

        private static void BuildCardTextures()
        {
            const int w = 256;
            const int h = 360;
            const float radius = 20f;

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

                    float sd = SignedDistRoundedBox(px, py, halfW, halfH, radius);
                    float mask = 1f - SmoothStep01(-1.2f, 1.0f, sd);
                    int idx = y * w + x;

                    if (mask <= 0.001f)
                    {
                        shellPixels[idx] = Color.clear;
                        rimPixels[idx] = Color.clear;
                        washPixels[idx] = Color.clear;
                        continue;
                    }

                    // Rich frosted midnight-glass vertical gradient
                    Color bottomCol = new Color(0.032f, 0.060f, 0.112f, 0.94f);
                    Color midCol = new Color(0.052f, 0.096f, 0.165f, 0.92f);
                    Color topCol = new Color(0.088f, 0.155f, 0.245f, 0.90f);
                    Color body = v < 0.55f
                        ? Color.Lerp(bottomCol, midCol, v / 0.55f)
                        : Color.Lerp(midCol, topCol, (v - 0.55f) / 0.45f);

                    // Subtle curved glass diagonal reflection near upper-left
                    float diag = u * 0.72f + (1f - v) * 1.15f;
                    float sheenBand = Mathf.Exp(-Mathf.Pow((diag - 0.34f) * 7.5f, 2f)) * 0.095f;
                    float sheenBand2 = Mathf.Exp(-Mathf.Pow((diag - 0.52f) * 16f, 2f)) * 0.045f;

                    // Inner crisp glass bevel highlight along top & left rim
                    float innerRim = SmoothStep01(-3.2f, -0.8f, sd) * (1f - SmoothStep01(-0.8f, 0.6f, sd));
                    float rimLight = Mathf.Clamp01(0.28f + v * 0.45f + (1f - u) * 0.22f);

                    // Subtle arched glass specular curve in top header zone
                    float arcDist = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 1.38f));
                    float topArcHighlight = Mathf.Exp(-Mathf.Pow((arcDist - 0.55f) * 18f, 2f)) * 0.06f * SmoothStep01(0.55f, 0.78f, v);

                    float add = sheenBand + sheenBand2 + topArcHighlight + innerRim * rimLight * 0.20f;
                    shellPixels[idx] = new Color(
                        Mathf.Clamp01(body.r + add),
                        Mathf.Clamp01(body.g + add * 1.08f),
                        Mathf.Clamp01(body.b + add * 1.15f),
                        body.a * mask);

                    // Accent rim: strong luminous top crown + sleek side outline fading softly at bottom
                    float borderBand = SmoothStep01(-2.6f, -1.0f, sd) * (1f - SmoothStep01(-0.5f, 0.8f, sd));
                    float topCrown = SmoothStep01(0.92f, 0.995f, v) * SmoothStep01(-5.5f, -0.8f, sd);
                    float cornerAccent = SmoothStep01(0.18f, 0.95f, v) * 0.72f + 0.28f;
                    float rimAlpha = Mathf.Clamp01(borderBand * cornerAccent + topCrown * 0.85f) * mask;
                    rimPixels[idx] = new Color(1f, 1f, 1f, rimAlpha);

                    // Smooth radial/vertical top light wash inside the rounded card
                    float radialTop = Mathf.Exp(-(Mathf.Pow((u - 0.5f) * 1.9f, 2f) + Mathf.Pow((v - 0.84f) * 2.5f, 2f)));
                    float linearTop = SmoothStep01(0.42f, 1.0f, v) * 0.35f;
                    washPixels[idx] = new Color(1f, 1f, 1f, Mathf.Clamp01(radialTop * 0.75f + linearTop) * mask);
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
