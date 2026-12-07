using Glassfall.Gameplay.Meta;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Procedurally renders 5 high-resolution 128x128 preview orb textures matching each
    /// Liquid Form's WaterDroplet.shader aesthetic (Pure Water, Liquid Mercury, Neon Ink,
    /// Cryo Crystal, and Storm Plasma). Cached once with zero per-frame allocations.
    /// </summary>
    internal static class LiquidFormTextures
    {
        private static Texture2D[] _previewOrbs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (_previewOrbs != null)
            {
                for (int i = 0; i < _previewOrbs.Length; i++)
                {
                    if (_previewOrbs[i] != null)
                        Object.DestroyImmediate(_previewOrbs[i]);
                }
                _previewOrbs = null;
            }
        }

        public static Texture2D GetPreviewOrb(LiquidFormId id)
        {
            if (_previewOrbs == null || _previewOrbs.Length != LiquidFormRules.FormCount || _previewOrbs[0] == null)
            {
                _previewOrbs = new Texture2D[LiquidFormRules.FormCount];
                for (int i = 0; i < LiquidFormRules.FormCount; i++)
                    _previewOrbs[i] = CreateOrbTexture((LiquidFormId)i);
            }

            int idx = (int)id;
            return idx >= 0 && idx < _previewOrbs.Length ? _previewOrbs[idx] : _previewOrbs[0];
        }

        private static Texture2D CreateOrbTexture(LiquidFormId id)
        {
            const int s = 128;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color[] px = new Color[s * s];
            Vector2 lightDir = new Vector2(-0.55f, 0.83f).normalized;
            Vector3 lightVec = new Vector3(lightDir.x * 0.62f, lightDir.y * 0.62f, 0.78f).normalized;
            Vector3 halfVec = (lightVec + Vector3.forward).normalized;

            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float mask = 1f - SmoothStep(0.76f, 0.84f, dist);
                    if (mask <= 0.001f)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    Vector2 nxy = new Vector2(nx, ny) / 0.82f;
                    float r2 = Mathf.Clamp01(Vector2.Dot(nxy, nxy));
                    float nz = Mathf.Sqrt(Mathf.Clamp01(1f - r2));
                    Vector3 normal = new Vector3(nxy.x, nxy.y, nz).normalized;
                    float fresnel = Mathf.Pow(Mathf.Clamp01(1f - nz), 2.5f);
                    float spec = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(normal, halfVec)), 32f);
                    float angle = Mathf.Atan2(ny, nx);

                    Color col = EvaluateOrbColor(id, nxy, normal, dist, angle, nz, fresnel, spec, lightDir);
                    col.a = mask;
                    px[y * s + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Color EvaluateOrbColor(
            LiquidFormId id,
            Vector2 nxy,
            Vector3 normal,
            float dist,
            float angle,
            float nz,
            float fresnel,
            float spec,
            Vector2 lightDir)
        {
            float caustic = SmoothStep(0.55f, 0f, Vector2.Distance(nxy, -lightDir * 0.40f));

            switch (id)
            {
                case LiquidFormId.Mercury:
                {
                    float horizon = normal.y + Mathf.Sin(normal.x * 3.2f) * 0.08f;
                    Color dark = new Color(0.14f, 0.17f, 0.24f);
                    Color silver = new Color(0.78f, 0.84f, 0.92f);
                    float band = SmoothStep(-0.22f, 0.18f, horizon);
                    float glint = Mathf.Exp(-Mathf.Pow((horizon - 0.24f) * 7.2f, 2f));
                    Color body = Color.Lerp(dark, silver, band) + new Color(0.95f, 0.98f, 1f) * glint * 0.55f;
                    body += new Color(0.88f, 0.94f, 1f) * fresnel * 0.85f;
                    body += Color.white * spec * 1.45f;
                    return ClampColor(body);
                }
                case LiquidFormId.NeonInk:
                {
                    float swirl = 0.5f + 0.5f * Mathf.Sin(nxy.x * 4.2f - nxy.y * 3.4f + Mathf.Cos(nxy.y * 5.0f) * 1.2f);
                    Color cyan = new Color(0.10f, 0.88f, 1.0f);
                    Color magenta = new Color(1.0f, 0.22f, 0.92f);
                    Color body = Color.Lerp(cyan, magenta, swirl) * (0.34f + nz * 0.52f);
                    body += Color.Lerp(cyan, magenta, 0.55f) * fresnel * 1.10f;
                    body += cyan * caustic * 0.45f;
                    body += Color.white * spec * 1.15f;
                    return ClampColor(body);
                }
                case LiquidFormId.CryoCrystal:
                {
                    float hex = Mathf.Abs(Mathf.Sin(angle * 3f + 0.52f));
                    float facet = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(dist * 9.5f + hex * 2.1f)), 9f);
                    Color body = new Color(0.24f, 0.54f, 0.72f) * (0.45f + nz * 0.45f);
                    body += new Color(0.78f, 0.96f, 1f) * (facet * 0.55f + hex * 0.22f + fresnel * 1.05f);
                    body += new Color(0.85f, 0.98f, 1f) * caustic * 0.45f;
                    body += Color.white * spec * 1.35f;
                    return ClampColor(body);
                }
                case LiquidFormId.StormPlasma:
                {
                    float arc = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(angle * 3f + Mathf.Sin(nxy.x * 6f + nxy.y * 5f) * 1.8f)), 8f)
                                * SmoothStep(0.92f, 0.18f, dist);
                    Color violet = new Color(0.42f, 0.18f, 0.88f);
                    Color gold = new Color(1.0f, 0.82f, 0.28f);
                    Color body = violet * (0.36f + nz * 0.48f);
                    body += Color.Lerp(violet * 1.3f, gold, SmoothStep(0.30f, 0.85f, arc)) * arc * 1.15f;
                    body += Color.Lerp(violet, gold, 0.48f) * fresnel * 1.05f;
                    body += Color.white * spec * 1.15f;
                    return ClampColor(body);
                }
                default: // PureWater
                {
                    Color body = new Color(0.08f, 0.34f, 0.52f) * (0.45f + nz * 0.55f);
                    body += new Color(0.28f, 0.92f, 1f) * (fresnel * 1.05f + caustic * 0.58f);
                    body += Color.white * spec * 1.20f;
                    return ClampColor(body);
                }
            }
        }

        private static Color ClampColor(Color c)
        {
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(0.0001f, e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
