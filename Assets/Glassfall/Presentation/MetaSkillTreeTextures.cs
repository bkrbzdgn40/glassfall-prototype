using Glassfall.Gameplay.Meta;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Procedurally generates crisp, cached water-constellation UI textures for MetaSkillTreeOverlay:
    /// - Bevelled liquid-glass circular node medallions
    /// - 12-point crystalline starburst frames for Tier 4 Keystones
    /// - Ornate central Origin Droplet mandala
    /// - Glowing tapered liquid conduit beam & soft radial caustic glow
    /// - 12 bespoke water/glass iconography textures (one per MetaSkillNodeId)
    /// </summary>
    internal static class MetaSkillTreeTextures
    {
        private static Texture2D _nodeRingTex;
        private static Texture2D _nodeFillTex;
        private static Texture2D _keystoneFrameTex;
        private static Texture2D _originMandalaTex;
        private static Texture2D _conduitTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _dropletBeadTex;
        private static Texture2D[] _nodeIcons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            DestroyStaticTex(ref _nodeRingTex);
            DestroyStaticTex(ref _nodeFillTex);
            DestroyStaticTex(ref _keystoneFrameTex);
            DestroyStaticTex(ref _originMandalaTex);
            DestroyStaticTex(ref _conduitTex);
            DestroyStaticTex(ref _softGlowTex);
            DestroyStaticTex(ref _dropletBeadTex);
            if (_nodeIcons != null)
            {
                for (int i = 0; i < _nodeIcons.Length; i++)
                {
                    if (_nodeIcons[i] != null)
                        Object.DestroyImmediate(_nodeIcons[i]);
                }
                _nodeIcons = null;
            }
        }

        private static void DestroyStaticTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Object.DestroyImmediate(tex);
                tex = null;
            }
        }

        public static Texture2D NodeRing => EnsureAndGet(ref _nodeRingTex, CreateNodeRingTex);
        public static Texture2D NodeFill => EnsureAndGet(ref _nodeFillTex, CreateNodeFillTex);
        public static Texture2D KeystoneFrame => EnsureAndGet(ref _keystoneFrameTex, CreateKeystoneFrameTex);
        public static Texture2D OriginMandala => EnsureAndGet(ref _originMandalaTex, CreateOriginMandalaTex);
        public static Texture2D Conduit => EnsureAndGet(ref _conduitTex, CreateConduitTex);
        public static Texture2D SoftGlow => EnsureAndGet(ref _softGlowTex, CreateSoftGlowTex);
        public static Texture2D DropletBead => EnsureAndGet(ref _dropletBeadTex, CreateDropletBeadTex);

        public static Texture2D GetNodeIcon(MetaSkillNodeId id)
        {
            if (_nodeIcons == null || _nodeIcons.Length != MetaSkillTreeRules.NodeCount || _nodeIcons[0] == null)
            {
                _nodeIcons = new Texture2D[MetaSkillTreeRules.NodeCount];
                for (int i = 0; i < MetaSkillTreeRules.NodeCount; i++)
                    _nodeIcons[i] = CreateIconTexture((MetaSkillNodeId)i);
            }

            int idx = (int)id;
            return idx >= 0 && idx < _nodeIcons.Length ? _nodeIcons[idx] : _nodeIcons[0];
        }

        private static Texture2D EnsureAndGet(ref Texture2D slot, System.Func<Texture2D> factory)
        {
            if (slot == null)
                slot = factory();
            return slot;
        }

        private static Texture2D CreateTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        private static Texture2D CreateNodeFillTex()
        {
            const int s = 128;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float mask = 1f - SmoothStep(0.76f, 0.84f, r);
                    if (mask <= 0.001f)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    // Deep liquid-glass inner concave shading + subtle top-left wet specular sheen
                    float shade = Mathf.Lerp(0.16f, 0.05f, Mathf.Clamp01(r / 0.80f));
                    float spec = Mathf.Exp(-((nx + 0.28f) * (nx + 0.28f) + (ny - 0.30f) * (ny - 0.30f)) * 9f) * 0.28f;
                    px[y * s + x] = new Color(
                        shade * 0.65f + spec * 0.85f,
                        shade * 1.05f + spec * 0.95f,
                        shade * 1.45f + spec,
                        0.95f * mask);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateNodeRingTex()
        {
            const int s = 128;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    // Crisp outer bevel ring + delicate inner water rim + 4 subtle cardinal jewel pips
                    float mainRing = SmoothStep(0.70f, 0.76f, r) * (1f - SmoothStep(0.86f, 0.92f, r));
                    float innerHairline = SmoothStep(0.62f, 0.65f, r) * (1f - SmoothStep(0.66f, 0.69f, r)) * 0.55f;
                    float cardinal = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2f)), 18f);
                    float pip = cardinal * SmoothStep(0.84f, 0.88f, r) * (1f - SmoothStep(0.95f, 0.99f, r)) * 0.90f;

                    float alpha = Mathf.Clamp01(mainRing + innerHairline + pip);
                    float sheen = 0.82f + 0.18f * Mathf.Clamp01(ny * 0.7f - nx * 0.5f + 0.5f);
                    px[y * s + x] = new Color(sheen, sheen, sheen, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateKeystoneFrameTex()
        {
            // Ornate 12-point crystalline water-starburst frame (signature Tier 4 Keystone silhouette!)
            const int s = 160;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    // 12 crystalline sun/water spikes alternating tall & short
                    float spike12 = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 12f), 2.2f);
                    float spike6 = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 6f), 2.5f);
                    float outerR = 0.74f + spike12 * 0.14f + spike6 * 0.10f;

                    float starOuter = SmoothStep(0.64f, 0.71f, r) * (1f - SmoothStep(outerR - 0.04f, outerR + 0.02f, r));
                    float innerRing = SmoothStep(0.58f, 0.62f, r) * (1f - SmoothStep(0.66f, 0.70f, r));
                    float rimHighlight = SmoothStep(outerR - 0.08f, outerR - 0.02f, r) * (1f - SmoothStep(outerR - 0.01f, outerR + 0.025f, r));

                    float alpha = Mathf.Clamp01(starOuter * 0.92f + innerRing * 0.85f);
                    float bright = Mathf.Clamp01(0.78f + rimHighlight * 0.35f + innerRing * 0.20f);
                    px[y * s + x] = new Color(bright, bright, bright, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateOriginMandalaTex()
        {
            // Ornate concentric water-mandala for the central Origin Droplet core
            const int s = 192;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    float outerRing = SmoothStep(0.84f, 0.88f, r) * (1f - SmoothStep(0.92f, 0.96f, r));
                    float midRing = SmoothStep(0.66f, 0.69f, r) * (1f - SmoothStep(0.73f, 0.77f, r)) * 0.85f;
                    float notches = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 24f), 6f) *
                                    SmoothStep(0.74f, 0.77f, r) * (1f - SmoothStep(0.83f, 0.86f, r)) * 0.75f;
                    float petalWave = 0.5f + 0.5f * Mathf.Cos(angle * 6f);
                    float innerCore = 1f - SmoothStep(0.50f + petalWave * 0.05f, 0.58f + petalWave * 0.05f, r);

                    // Teardrop silhouette inside the center!
                    float dy = ny - 0.04f;
                    float widthScale = Mathf.Lerp(0.88f, 1.55f, Mathf.Clamp01((dy + 0.36f) / 0.72f));
                    float dropR = Mathf.Sqrt((nx * widthScale) * (nx * widthScale) + dy * dy);
                    float dropMask = 1f - SmoothStep(0.28f, 0.33f, dropR);
                    float dropSpec = Mathf.Exp(-((nx + 0.08f) * (nx + 0.08f) + (ny - 0.12f) * (ny - 0.12f)) * 90f);

                    float alpha = Mathf.Clamp01(outerRing + midRing + notches + innerCore * 0.30f + dropMask * 0.95f);
                    float lum = Mathf.Clamp01(0.70f + outerRing * 0.30f + dropMask * 0.25f + dropSpec * 0.60f);
                    px[y * s + x] = new Color(lum, lum, lum, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateConduitTex()
        {
            const int w = 64;
            const int h = 24;
            Texture2D tex = CreateTex(w, h);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float core = 1f - SmoothStep(0.10f, 0.32f, ny);
                float glow = Mathf.Exp(-ny * ny * 5.2f) * 0.58f;
                float a = Mathf.Clamp01(core + glow);
                float bright = Mathf.Lerp(0.75f, 1.0f, core);
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color(bright, bright, bright, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateSoftGlowTex()
        {
            const int s = 128;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Exp(-r2 * 4.4f) * (1f - SmoothStep(0.78f, 1.0f, Mathf.Sqrt(r2)));
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateDropletBeadTex()
        {
            const int s = 48;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float mask = 1f - SmoothStep(0.62f, 0.92f, r);
                    float spec = Mathf.Exp(-((nx + 0.25f) * (nx + 0.25f) + (ny - 0.25f) * (ny - 0.25f)) * 12f) * 0.55f;
                    float rim = SmoothStep(0.45f, 0.72f, r) * mask * 0.45f;
                    float lum = Mathf.Clamp01(0.72f + spec + rim);
                    px[y * s + x] = new Color(lum, lum, lum, mask);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateIconTexture(MetaSkillNodeId id)
        {
            const int s = 64;
            Texture2D tex = CreateTex(s, s);
            Color[] px = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    float a = EvaluateIconAlpha(id, p);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float EvaluateIconAlpha(MetaSkillNodeId id, Vector2 p)
        {
            switch (id)
            {
                case MetaSkillNodeId.StartingMass:
                {
                    // Full water teardrop with inner specular arc
                    float dy = p.y - 0.05f;
                    float w = Mathf.Lerp(0.85f, 1.85f, Mathf.Clamp01((dy + 0.55f) / 1.15f));
                    float d = Mathf.Sqrt((p.x * w) * (p.x * w) + dy * dy);
                    float fill = 1f - SmoothStep(0.48f, 0.56f, d);
                    float hole = 1f - SmoothStep(0.10f, 0.16f, Vector2.Distance(p, new Vector2(-0.14f, -0.14f)));
                    return Mathf.Clamp01(fill - hole * 0.45f);
                }
                case MetaSkillNodeId.SurfaceSpeed:
                {
                    // Double sleek forward water chevrons >>
                    float d1 = Min(SdSeg(p, new Vector2(-0.42f, 0.36f), new Vector2(-0.04f, 0f)),
                                   SdSeg(p, new Vector2(-0.42f, -0.36f), new Vector2(-0.04f, 0f)));
                    float d2 = Min(SdSeg(p, new Vector2(0.02f, 0.36f), new Vector2(0.42f, 0f)),
                                   SdSeg(p, new Vector2(0.02f, -0.36f), new Vector2(0.42f, 0f)));
                    return 1f - SmoothStep(0.07f, 0.13f, Min(d1, d2));
                }
                case MetaSkillNodeId.PurifiedMembrane:
                {
                    // Bubble shield ring + droplet core
                    float r = p.magnitude;
                    float shield = SmoothStep(0.44f, 0.52f, r) * (1f - SmoothStep(0.60f, 0.68f, r));
                    float core = 1f - SmoothStep(0.20f, 0.27f, r);
                    return Mathf.Clamp01(shield + core * 0.85f);
                }
                case MetaSkillNodeId.AvalancheStart:
                {
                    // Surging tidal wave crest + triple speed streaks
                    float arc = Mathf.Abs(Vector2.Distance(p, new Vector2(0.08f, -0.16f)) - 0.48f);
                    float wave = (1f - SmoothStep(0.07f, 0.13f, arc)) * SmoothStep(-0.18f, 0.05f, p.y);
                    float baseLine = 1f - SmoothStep(0.06f, 0.11f, SdSeg(p, new Vector2(-0.52f, -0.28f), new Vector2(0.52f, -0.28f)));
                    float crest = 1f - SmoothStep(0.10f, 0.16f, Vector2.Distance(p, new Vector2(0.44f, 0.18f)));
                    return Mathf.Clamp01(wave + baseLine + crest);
                }
                case MetaSkillNodeId.KeenLink:
                {
                    // Twin droplets bridged by a sharp electric lightning tether
                    float left = 1f - SmoothStep(0.18f, 0.24f, Vector2.Distance(p, new Vector2(-0.46f, 0f)));
                    float right = 1f - SmoothStep(0.18f, 0.24f, Vector2.Distance(p, new Vector2(0.46f, 0f)));
                    float z1 = SdSeg(p, new Vector2(-0.32f, 0f), new Vector2(-0.08f, 0.20f));
                    float z2 = SdSeg(p, new Vector2(-0.08f, 0.20f), new Vector2(0.08f, -0.20f));
                    float z3 = SdSeg(p, new Vector2(0.08f, -0.20f), new Vector2(0.32f, 0f));
                    float bolt = 1f - SmoothStep(0.055f, 0.105f, Min(z1, Min(z2, z3)));
                    return Mathf.Clamp01(left + right + bolt);
                }
                case MetaSkillNodeId.EfficientCell:
                {
                    // Mitosis splitting twin cells with thin neck
                    float c1 = 1f - SmoothStep(0.28f, 0.34f, Vector2.Distance(p, new Vector2(-0.28f, 0f)));
                    float c2 = 1f - SmoothStep(0.28f, 0.34f, Vector2.Distance(p, new Vector2(0.28f, 0f)));
                    float hole1 = 1f - SmoothStep(0.10f, 0.16f, Vector2.Distance(p, new Vector2(-0.28f, 0f)));
                    float hole2 = 1f - SmoothStep(0.10f, 0.16f, Vector2.Distance(p, new Vector2(0.28f, 0f)));
                    return Mathf.Clamp01((c1 - hole1 * 0.55f) + (c2 - hole2 * 0.55f));
                }
                case MetaSkillNodeId.CoreBreaker:
                {
                    // Diamond core pierced by crosshair fracture lines
                    float diamond = Mathf.Abs(p.x) + Mathf.Abs(p.y);
                    float core = (1f - SmoothStep(0.44f, 0.52f, diamond)) * SmoothStep(0.20f, 0.28f, diamond);
                    float slash1 = 1f - SmoothStep(0.05f, 0.095f, SdSeg(p, new Vector2(-0.55f, -0.55f), new Vector2(0.55f, 0.55f)));
                    float slash2 = 1f - SmoothStep(0.05f, 0.095f, SdSeg(p, new Vector2(-0.55f, 0.55f), new Vector2(0.55f, -0.55f)));
                    return Mathf.Clamp01(core + slash1 + slash2);
                }
                case MetaSkillNodeId.ShockwaveMaster:
                {
                    // Triple expanding concentric shockwave rings + impact core
                    float r = p.magnitude;
                    float core = 1f - SmoothStep(0.14f, 0.20f, r);
                    float r1 = SmoothStep(0.28f, 0.33f, r) * (1f - SmoothStep(0.38f, 0.43f, r));
                    float r2 = SmoothStep(0.52f, 0.57f, r) * (1f - SmoothStep(0.62f, 0.68f, r));
                    return Mathf.Clamp01(core + r1 + r2);
                }
                case MetaSkillNodeId.WisdomDew:
                {
                    // Four-point radiant wisdom star crystal
                    float star = Min(
                        Mathf.Abs(p.x) * 2.2f + Mathf.Abs(p.y) * 0.62f,
                        Mathf.Abs(p.y) * 2.2f + Mathf.Abs(p.x) * 0.62f);
                    float sFill = 1f - SmoothStep(0.36f, 0.44f, star);
                    float center = 1f - SmoothStep(0.14f, 0.22f, p.magnitude);
                    return Mathf.Clamp01(sFill + center);
                }
                case MetaSkillNodeId.WideAttraction:
                {
                    // Magnetic swirl / orbiting dew beads drawn to center
                    float r = p.magnitude;
                    float a = Mathf.Atan2(p.y, p.x);
                    float spiral = Mathf.Abs(Mathf.Sin(a * 2f + r * 6.5f));
                    float arms = (1f - SmoothStep(0.12f, 0.35f, spiral)) * SmoothStep(0.14f, 0.26f, r) * (1f - SmoothStep(0.56f, 0.68f, r));
                    float core = 1f - SmoothStep(0.16f, 0.22f, r);
                    return Mathf.Clamp01(arms * 0.85f + core);
                }
                case MetaSkillNodeId.DoubleChance:
                {
                    // Circular reroll arrows around a prism center
                    float r = p.magnitude;
                    float a = Mathf.Atan2(p.y, p.x);
                    float ring = SmoothStep(0.38f, 0.44f, r) * (1f - SmoothStep(0.50f, 0.56f, r));
                    float gap = SmoothStep(0.18f, 0.34f, Mathf.Abs(Mathf.Sin(a)));
                    float arrowTop = 1f - SmoothStep(0.06f, 0.11f, SdSeg(p, new Vector2(0.06f, 0.48f), new Vector2(0.24f, 0.62f)));
                    float arrowBot = 1f - SmoothStep(0.06f, 0.11f, SdSeg(p, new Vector2(-0.06f, -0.48f), new Vector2(-0.24f, -0.62f)));
                    float dot = 1f - SmoothStep(0.12f, 0.18f, r);
                    return Mathf.Clamp01(ring * gap + arrowTop + arrowBot + dot);
                }
                default: // LiquidAlchemy
                {
                    // Glowing alchemical glass prism + inner luminous drop
                    float tri = Max(
                        -(p.y + 0.44f),
                        Max((p.x * 0.866f + p.y * 0.5f) - 0.30f, (-p.x * 0.866f + p.y * 0.5f) - 0.30f));
                    float rim = (1f - SmoothStep(0.0f, 0.08f, Mathf.Abs(tri)));
                    float innerDrop = 1f - SmoothStep(0.14f, 0.20f, Vector2.Distance(p, new Vector2(0f, -0.06f)));
                    return Mathf.Clamp01(rim + innerDrop);
                }
            }
        }

        private static float SdSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(Vector2.Dot(ba, ba), 0.0001f));
            return (pa - ba * h).magnitude;
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(0.0001f, e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float Min(float a, float b) => a < b ? a : b;
        private static float Max(float a, float b) => a > b ? a : b;
    }
}
