using UnityEngine;

namespace Glassfall.Presentation
{
    internal static class GlassUiTheme
    {
        private static Texture2D _panelShellTex;
        private static Texture2D _panelRimTex;
        private static Texture2D _pillShellTex;
        private static Texture2D _pillRimTex;
        private static Texture2D _barFillTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _cardNormalTexture;
        private static Texture2D _cardHoverTexture;
        private static Texture2D _cardActiveTexture;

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

        /// <summary>
        /// Draws a sleek rounded frosted-glass HUD card with soft drop shadow,
        /// subtle diagonal glass sheen, and luminous rim accent (no harsh flat stripes).
        /// </summary>
        public static void DrawGlassPanel(
            Rect rect,
            Color accentColor,
            bool topAccent = false)
        {
            EnsureResources();
            Color prev = GUI.color;
            float alpha = prev.a;

            // Soft ambient drop shadow
            GUI.color = new Color(0f, 0.015f, 0.04f, 0.48f * alpha);
            GUI.DrawTexture(
                new Rect(rect.x - 10f, rect.y - 4f, rect.width + 20f, rect.height + 16f),
                _softGlowTex,
                ScaleMode.StretchToFill,
                true);

            // Subtle accent aura behind card
            if (accentColor.a > 0.01f)
            {
                GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.14f * accentColor.a * alpha);
                GUI.DrawTexture(
                    new Rect(rect.x - 14f, rect.y - 10f, rect.width + 28f, rect.height + 20f),
                    _softGlowTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            // Rounded frosted midnight-glass body
            GUI.color = new Color(1f, 1f, 1f, 0.94f * alpha);
            GUI.DrawTexture(rect, _panelShellTex, ScaleMode.StretchToFill, true);

            // Crisp glowing rounded accent rim
            Color rimCol = accentColor.a > 0.01f
                ? new Color(accentColor.r, accentColor.g, accentColor.b, (topAccent ? 0.78f : 0.68f) * alpha)
                : new Color(0.55f, 0.88f, 1f, 0.36f * alpha);
            GUI.color = rimCol;
            GUI.DrawTexture(rect, _panelRimTex, ScaleMode.StretchToFill, true);

            GUI.color = prev;
        }

        /// <summary>
        /// Draws a sleek full-capsule frosted-glass pill (for stage badges, event alerts, edge pointers).
        /// </summary>
        public static void DrawGlassPill(
            Rect rect,
            Color accentColor,
            float alpha = 1f,
            float accentFillStrength = 0.14f)
        {
            EnsureResources();
            Color prev = GUI.color;
            float a = prev.a * alpha;

            // Soft shadow
            GUI.color = new Color(0f, 0.015f, 0.04f, 0.45f * a);
            GUI.DrawTexture(
                new Rect(rect.x - 8f, rect.y - 2f, rect.width + 16f, rect.height + 10f),
                _softGlowTex,
                ScaleMode.StretchToFill,
                true);

            // Frosted glass pill base
            GUI.color = new Color(1f, 1f, 1f, 0.93f * a);
            GUI.DrawTexture(rect, _pillShellTex, ScaleMode.StretchToFill, true);

            // Soft colored glass tint wash inside pill
            if (accentFillStrength > 0.005f)
            {
                GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, accentFillStrength * a);
                GUI.DrawTexture(rect, _barFillTex, ScaleMode.StretchToFill, true);
            }

            // Glowing capsule outline
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.78f * a);
            GUI.DrawTexture(rect, _pillRimTex, ScaleMode.StretchToFill, true);

            GUI.color = prev;
        }

        /// <summary>
        /// Draws a glossy rounded liquid progress bar with subtle specular highlight.
        /// </summary>
        public static void DrawGlassBar(
            Rect rect,
            float fill01,
            Color fillColor)
        {
            EnsureResources();
            Color prev = GUI.color;
            float a = prev.a;

            // Dark recessed glass track
            GUI.color = new Color(0.50f, 0.80f, 1f, 0.15f * a);
            GUI.DrawTexture(rect, _barFillTex, ScaleMode.StretchToFill, true);

            float clamped = Mathf.Clamp01(fill01);
            if (clamped > 0.004f)
            {
                float fillW = Mathf.Max(rect.height * 0.85f, rect.width * clamped);
                fillW = Mathf.Min(fillW, rect.width);
                Rect fillRect = new Rect(rect.x, rect.y, fillW, rect.height);

                // Soft liquid glow behind fill
                GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.30f * a);
                GUI.DrawTexture(
                    new Rect(fillRect.x - 4f, fillRect.y - 4f, fillRect.width + 8f, fillRect.height + 8f),
                    _softGlowTex,
                    ScaleMode.StretchToFill,
                    true);

                // Glossy rounded liquid bar
                GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.95f * a);
                GUI.DrawTexture(fillRect, _barFillTex, ScaleMode.StretchToFill, true);

                // Crisp top glass highlight strip
                GUI.color = new Color(1f, 1f, 1f, 0.34f * a);
                GUI.DrawTexture(
                    new Rect(fillRect.x + 3f, fillRect.y + 1f, Mathf.Max(0f, fillRect.width - 6f), Mathf.Max(1.5f, fillRect.height * 0.32f)),
                    _barFillTex,
                    ScaleMode.StretchToFill,
                    true);
            }

            GUI.color = prev;
        }

        private static void EnsureResources()
        {
            if (_panelShellTex != null)
                return;

            BuildRoundedRectPair(256, 128, 18f, out _panelShellTex, out _panelRimTex);
            BuildRoundedRectPair(256, 64, 30f, out _pillShellTex, out _pillRimTex);
            _barFillTex = CreateCapsuleFillTexture(128, 32);
            _softGlowTex = CreateSoftGlowTexture(96);

            _cardNormalTexture = _panelShellTex;
            _cardHoverTexture = _panelShellTex;
            _cardActiveTexture = _panelShellTex;

            _panelStyle = new GUIStyle
            {
                border = new RectOffset(14, 14, 14, 14),
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            _panelStyle.normal.background = _panelShellTex;

            _cardButtonStyle = new GUIStyle
            {
                border = new RectOffset(14, 14, 14, 14),
                alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            _cardButtonStyle.normal.background = _cardNormalTexture;
            _cardButtonStyle.hover.background = _cardHoverTexture;
            _cardButtonStyle.active.background = _cardActiveTexture;
            _cardButtonStyle.focused.background = _cardHoverTexture;
        }

        private static void BuildRoundedRectPair(
            int w,
            int h,
            float radius,
            out Texture2D shellTex,
            out Texture2D rimTex)
        {
            shellTex = CreateTex($"Glassfall_HudShell_{w}x{h}", w, h);
            rimTex = CreateTex($"Glassfall_HudRim_{w}x{h}", w, h);

            Color[] shell = new Color[w * h];
            Color[] rim = new Color[w * h];
            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;
            float r = Mathf.Min(radius, Mathf.Min(halfW, halfH));

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float px = x - w * 0.5f + 0.5f;
                    float sd = SignedDistRoundedBox(px, py, halfW, halfH, r);
                    float mask = 1f - SmoothStep01(-1.1f, 1.0f, sd);
                    int idx = y * w + x;

                    if (mask <= 0.001f)
                    {
                        shell[idx] = Color.clear;
                        rim[idx] = Color.clear;
                        continue;
                    }

                    // Frosted midnight-glass vertical gradient + soft diagonal sheen
                    Color body = Color.Lerp(
                        new Color(0.025f, 0.052f, 0.098f, 0.88f),
                        new Color(0.068f, 0.128f, 0.210f, 0.84f),
                        v);
                    float diag = u * 0.65f + (1f - v) * 1.1f;
                    float sheen = Mathf.Exp(-Mathf.Pow((diag - 0.36f) * 8f, 2f)) * 0.085f;
                    float topSpec = SmoothStep01(0.84f, 0.99f, v) * 0.07f;

                    shell[idx] = new Color(
                        Mathf.Clamp01(body.r + sheen + topSpec),
                        Mathf.Clamp01(body.g + (sheen + topSpec) * 1.08f),
                        Mathf.Clamp01(body.b + (sheen + topSpec) * 1.15f),
                        body.a * mask);

                    // Sleek glowing rounded rim (stronger on top edge, tapering gracefully along sides)
                    float border = SmoothStep01(-2.4f, -0.9f, sd) * (1f - SmoothStep01(-0.4f, 0.85f, sd));
                    float rimWeight = Mathf.Lerp(0.32f, 1.0f, SmoothStep01(0.10f, 0.96f, v));
                    rim[idx] = new Color(1f, 1f, 1f, border * rimWeight * mask);
                }
            }

            shellTex.SetPixels(shell);
            shellTex.Apply(false, true);

            rimTex.SetPixels(rim);
            rimTex.Apply(false, true);
        }

        private static Texture2D CreateCapsuleFillTexture(int w, int h)
        {
            Texture2D tex = CreateTex("Glassfall_LiquidBarFill", w, h);
            Color[] px = new Color[w * h];
            float halfW = w * 0.5f - 1f;
            float halfH = h * 0.5f - 1f;
            float r = halfH;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float py = y - h * 0.5f + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float pxC = x - w * 0.5f + 0.5f;
                    float sd = SignedDistRoundedBox(pxC, py, halfW, halfH, r);
                    float mask = 1f - SmoothStep01(-1.0f, 0.9f, sd);
                    float grad = Mathf.Lerp(0.82f, 1.08f, v);
                    px[y * w + x] = new Color(grad, grad, grad, mask);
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

        private static float SignedDistRoundedBox(float px, float py, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(px) - (halfW - radius);
            float qy = Mathf.Abs(py) - (halfH - radius);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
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
