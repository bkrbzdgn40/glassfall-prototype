using Glassfall.Gameplay.Run;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Renders an unmistakable crimson-orange DANGER BREACH warning (rotating hazard triangle,
    /// exclamation glyph, spiked crimson rift ring, dark red danger glow, and floating warning pill)
    /// at the exact point where enemies or a World Boss are about to erupt — so players clearly
    /// read it as a threat zone rather than a friendly pickup/heal pad.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EncounterBeaconVisual : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int OuterSegments = 36;

        private MicroRunController _runController;
        private LineRenderer _spikedOuterRing;
        private LineRenderer _warningTriangle;
        private LineRenderer _exclStem;
        private LineRenderer _exclDot;
        private SpriteRenderer _dangerGlow;
        private Material _mat;
        private Sprite _glowSprite;

        private bool _isVisible;
        private bool _isBossTarget;
        private Vector2 _activeTargetPos;
        private GUIStyle _tagStyle;
        private float _nextRunLookupTime;

        public static EncounterBeaconVisual EnsureInstalled(MicroRunController run)
        {
            EncounterBeaconVisual existing = FindAnyObjectByType<EncounterBeaconVisual>();
            if (existing != null)
            {
                if (existing._runController == null)
                    existing._runController = run;
                return existing;
            }

            GameObject host = run != null ? run.gameObject : new GameObject("EncounterBeaconVisual");
            EncounterBeaconVisual beacon = host.AddComponent<EncounterBeaconVisual>();
            beacon._runController = run;
            return beacon;
        }

        private void Awake()
        {
            if (_runController == null)
                _runController = GetComponent<MicroRunController>() ?? FindAnyObjectByType<MicroRunController>();
            BuildVisuals();
        }

        private void OnDestroy()
        {
            if (_mat != null)
                Destroy(_mat);
            if (_glowSprite != null)
            {
                if (_glowSprite.texture != null)
                    Destroy(_glowSprite.texture);
                Destroy(_glowSprite);
            }
        }

        private void Update()
        {
            if (_runController == null && Time.unscaledTime >= _nextRunLookupTime)
            {
                _nextRunLookupTime = Time.unscaledTime + 0.5f;
                _runController = FindAnyObjectByType<MicroRunController>();
            }

            if (_runController == null || BossEncounterDirector.IsBossIntroActive)
            {
                SetVisible(false);
                return;
            }

            Vector2 targetPos;
            bool isImminent;
            bool isBossTarget;

            if (_runController.Phase == MicroRunPhase.Encounter && _runController.IsAwaitingEncounterArrival)
            {
                targetPos = _runController.CurrentEncounterTargetPosition;
                isImminent = true;
                isBossTarget = _runController.IsCurrentWorldFinalEncounter;
            }
            else if ((_runController.Phase == MicroRunPhase.Recovery || _runController.Phase == MicroRunPhase.Intermission) &&
                     _runController.TryGetNextEncounterTargetPosition(out targetPos))
            {
                isImminent = false;
                isBossTarget = _runController.CurrentWorldEncounter >= _runController.CurrentWorldEncounterCount - 1;
            }
            else
            {
                SetVisible(false);
                return;
            }

            _isVisible = true;
            _isBossTarget = isBossTarget;
            _activeTargetPos = targetPos;

            float speed = isImminent ? 10.5f : 5.5f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * speed);

            // Unmistakable crimson-red / molten-orange danger palette
            Color crimson = isBossTarget
                ? new Color(1f, 0.14f, 0.24f, 1f)
                : new Color(1f, 0.24f, 0.18f, 1f);
            Color hotAmber = new Color(1f, 0.62f, 0.14f, 1f);
            Color primary = Color.Lerp(crimson, hotAmber, pulse * (isImminent ? 0.45f : 0.25f));
            float intensity = isImminent ? 0.96f : 0.68f;

            // Pulsing dark-crimson danger zone glow underneath
            if (_dangerGlow != null)
            {
                _dangerGlow.enabled = true;
                _dangerGlow.transform.position = new Vector3(targetPos.x, targetPos.y, -0.03f);
                float glowScale = (isBossTarget ? 3.5f : 2.8f) * (0.94f + pulse * 0.14f);
                _dangerGlow.transform.localScale = new Vector3(glowScale, glowScale, 1f);
                _dangerGlow.color = new Color(crimson.r, crimson.g * 0.6f, crimson.b, (isImminent ? 0.34f : 0.20f) + pulse * 0.12f);
            }

            // Rotating jagged crimson breach ring
            float outerRadius = (isBossTarget ? 1.50f : 1.22f) * Mathf.Lerp(0.95f, 1.08f, pulse);
            DrawSpikedRing(
                _spikedOuterRing,
                targetPos,
                outerRadius,
                Time.time * (isImminent ? -1.4f : -0.7f),
                isImminent ? 0.085f : 0.06f,
                new Color(primary.r, primary.g, primary.b, intensity));

            // Sharp upright hazard warning triangle (▲)
            float triRadius = (isBossTarget ? 0.88f : 0.72f) * (0.96f + pulse * 0.06f);
            DrawWarningTriangle(
                _warningTriangle,
                targetPos,
                triRadius,
                isImminent ? 0.075f : 0.055f,
                new Color(1f, 0.84f, 0.32f, intensity));

            // Crisp exclamation mark (!) inside the hazard triangle
            Color exclCol = new Color(1f, 0.92f, 0.65f, intensity);
            float scale = isBossTarget ? 1.15f : 0.95f;
            DrawSegment(_exclStem, targetPos + new Vector2(0f, 0.26f * scale), targetPos + new Vector2(0f, -0.06f * scale), 0.085f, exclCol);
            DrawSegment(_exclDot, targetPos + new Vector2(0f, -0.18f * scale), targetPos + new Vector2(0f, -0.25f * scale), 0.095f, exclCol);
        }

        private void OnGUI()
        {
            // World-space spiked crimson breach ring & hazard triangle communicate threat diegetically
            // without floating text pills cluttering the glass.
        }

        private void BuildVisuals()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            _mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            _spikedOuterRing = CreateLine("DangerBreachRing", OuterSegments, loop: true, order: 2);
            _warningTriangle = CreateLine("DangerWarningTriangle", 3, loop: true, order: 3);
            _exclStem = CreateLine("DangerExclStem", 2, loop: false, order: 4);
            _exclDot = CreateLine("DangerExclDot", 2, loop: false, order: 4);

            GameObject glowGo = new GameObject("DangerBreachGlow");
            glowGo.transform.SetParent(transform, false);
            _dangerGlow = glowGo.AddComponent<SpriteRenderer>();
            _dangerGlow.sprite = CreateDangerGlowSprite();
            _dangerGlow.sharedMaterial = _mat;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                _dangerGlow.sortingLayerName = DropletsSortingLayerName;
                _dangerGlow.sortingOrder = 1;
            }
            _dangerGlow.enabled = false;

            SetVisible(false);
        }

        private Sprite CreateDangerGlowSprite()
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
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Exp(-r * r * 3.8f) * Mathf.Clamp01(1f - Mathf.Clamp01((r - 0.72f) / 0.28f));
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            _glowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            return _glowSprite;
        }

        private LineRenderer CreateLine(string objName, int count, bool loop, int order)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.sharedMaterial = _mat;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                lr.sortingLayerName = DropletsSortingLayerName;
                lr.sortingOrder = order;
            }
            lr.enabled = false;
            return lr;
        }

        private void SetVisible(bool visible)
        {
            _isVisible = visible;
            if (_spikedOuterRing != null) _spikedOuterRing.enabled = visible;
            if (_warningTriangle != null) _warningTriangle.enabled = visible;
            if (_exclStem != null) _exclStem.enabled = visible;
            if (_exclDot != null) _exclDot.enabled = visible;
            if (_dangerGlow != null) _dangerGlow.enabled = visible;
        }

        private static void DrawSpikedRing(LineRenderer lr, Vector2 center, float radius, float angleOffset, float width, Color col)
        {
            if (lr == null)
                return;

            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = col;
            lr.endColor = col;

            for (int i = 0; i < OuterSegments; i++)
            {
                float a = angleOffset + (i / (float)OuterSegments) * Mathf.PI * 2f;
                float spike = (i % 3 == 0) ? 1.12f : 0.94f;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius * spike, center.y + Mathf.Sin(a) * radius * spike, -0.05f));
            }
        }

        private static void DrawWarningTriangle(LineRenderer lr, Vector2 center, float radius, float width, Color col)
        {
            if (lr == null)
                return;

            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = col;
            lr.endColor = col;

            // Upright equilateral hazard triangle (tip pointing straight up!)
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.PI * 0.5f + i * (Mathf.PI * 2f / 3f);
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, -0.06f));
            }
        }

        private static void DrawSegment(LineRenderer lr, Vector2 a, Vector2 b, float width, Color col)
        {
            if (lr == null)
                return;

            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = col;
            lr.endColor = col;
            lr.SetPosition(0, new Vector3(a.x, a.y, -0.07f));
            lr.SetPosition(1, new Vector3(b.x, b.y, -0.07f));
        }
    }
}
