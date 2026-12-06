using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Surface;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Diegetic, text-free visual & subtle audio feedback directly on the player droplet
    /// when traversing special glass surfaces:
    /// - HydrophobicLane (Speed Boost): crisp cyan-white aero V-wake chevron behind velocity
    /// - DirtyGlass (Slow-Down): heavy amber-tar viscous drag arc tugging opposite movement
    /// - WarmPatch (Defroster Heat): rising wavy translucent vapor wisp above droplet
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DropletSurfaceFeedback : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int WakePointCount = 7;

        private DropletController _controller;
        private DropletSurfaceSensor _surfaceSensor;
        private LineRenderer _line;
        private Material _lineMat;
        private Gradient _speedWakeGradient;
        private Gradient _dragArcGradient;
        private Gradient _vaporGradient;
        private SurfaceType _lastSurface = SurfaceType.NormalGlass;
        private Vector2 _lastMoveDir = Vector2.right;
        private float _lastEntrySfxTime = -10f;
        private float _blend01;

        public SurfaceType ActiveFeedbackSurface =>
            _surfaceSensor != null ? _surfaceSensor.CurrentSurface : SurfaceType.NormalGlass;

        public static DropletSurfaceFeedback EnsureInstalled(GameObject dropletObject)
        {
            if (dropletObject == null)
                return null;

            DropletSurfaceFeedback existing = dropletObject.GetComponent<DropletSurfaceFeedback>();
            return existing != null ? existing : dropletObject.AddComponent<DropletSurfaceFeedback>();
        }

        private void Awake()
        {
            _controller = GetComponent<DropletController>();
            _surfaceSensor = GetComponent<DropletSurfaceSensor>();
            EnsureLineRenderer();
        }

        private void OnDestroy()
        {
            if (_lineMat != null)
            {
                if (Application.isPlaying)
                    Destroy(_lineMat);
                else
                    DestroyImmediate(_lineMat);
                _lineMat = null;
            }
        }

        private void LateUpdate()
        {
            if (_controller == null)
                _controller = GetComponent<DropletController>();
            if (_surfaceSensor == null)
                _surfaceSensor = GetComponent<DropletSurfaceSensor>();
            if (_controller == null || _surfaceSensor == null)
                return;

            EnsureLineRenderer();
            if (_line == null)
                return;

            SurfaceType surface = _surfaceSensor.CurrentSurface;
            if (surface != _lastSurface)
            {
                if (surface != SurfaceType.NormalGlass &&
                    Application.isPlaying &&
                    !Application.isBatchMode &&
                    Time.unscaledTime - _lastEntrySfxTime >= 0.45f)
                {
                    _lastEntrySfxTime = Time.unscaledTime;
                    PlaySurfaceEntryCue(surface);
                }
                _lastSurface = surface;
            }

            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            float targetBlend = surface == SurfaceType.NormalGlass ? 0f : 1f;
            _blend01 = Mathf.MoveTowards(_blend01, targetBlend, dt * 7.5f);

            if (_blend01 <= 0.01f)
            {
                if (_line.enabled)
                    _line.enabled = false;
                return;
            }

            Vector2 vel = _controller.CurrentVelocity;
            float speed = vel.magnitude;
            if (speed > 0.15f)
                _lastMoveDir = vel / speed;

            float radius = Mathf.Max(0.22f, _controller.CurrentRadius);
            _line.enabled = true;

            switch (surface)
            {
                case SurfaceType.HydrophobicLane:
                    RenderSpeedBoostWake(radius, speed, _blend01);
                    break;
                case SurfaceType.DirtyGlass:
                    RenderStickySlowDrag(radius, speed, _blend01);
                    break;
                case SurfaceType.WarmPatch:
                    RenderWarmVaporWisp(radius, _blend01);
                    break;
                default:
                    _line.enabled = false;
                    break;
            }
        }

        private void RenderSpeedBoostWake(float radius, float speed, float alpha)
        {
            // Sleek supersonic V-chevron slipstream hugging the droplet aligned to velocity
            Vector2 fwd = _lastMoveDir;
            Vector2 right = new Vector2(-fwd.y, fwd.x);
            float stretch = Mathf.Clamp01(speed / 5.5f);
            float flutter = Mathf.Sin(Time.time * 28f) * 0.04f;

            float tipForward = radius * (1.18f + stretch * 0.25f);
            float wingBack = radius * (0.95f + stretch * 0.90f);
            float wingSpread = radius * (1.35f + stretch * 0.35f + flutter);

            Vector3 center = transform.position;
            for (int i = 0; i < WakePointCount; i++)
            {
                // u goes from -1 (left wing tip) -> 0 (leading aero nose) -> +1 (right wing tip)
                float u = (i / (float)(WakePointCount - 1)) * 2f - 1f;
                float au = Mathf.Abs(u);
                float along = Mathf.Lerp(tipForward, -wingBack, Mathf.Pow(au, 0.85f));
                float across = u * wingSpread;
                Vector2 pt = (Vector2)center + fwd * along + right * across;
                _line.SetPosition(i, new Vector3(pt.x, pt.y, 0f));
            }

            float w = Mathf.Lerp(0.045f, 0.085f, stretch);
            _line.widthMultiplier = w;
            EnsureGradients();
            UpdateGradientAlpha(_speedWakeGradient, 0.14f * alpha, 0.96f * alpha, 0.14f * alpha);
            _line.colorGradient = _speedWakeGradient;
        }

        private void RenderStickySlowDrag(float radius, float speed, float alpha)
        {
            // Heavy viscous amber-tar drag arc clinging behind the droplet opposite velocity
            Vector2 back = -_lastMoveDir;
            Vector2 right = new Vector2(-back.y, back.x);
            float pull = Mathf.Clamp01(speed / 3.0f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);

            Vector3 center = transform.position;
            float baseDist = radius * (1.10f + pull * 0.45f);
            for (int i = 0; i < WakePointCount; i++)
            {
                float u = (i / (float)(WakePointCount - 1)) * 2f - 1f;
                float au = Mathf.Abs(u);
                // Thick cupping drag curve behind the droplet with sticky sag at center
                float sag = (1f - au * au) * (0.22f + pull * 0.34f + pulse * 0.08f);
                float along = (baseDist * (1f - au * 0.45f)) + sag;
                float across = u * radius * 1.38f;
                Vector2 pt = (Vector2)center + back * along + right * across;
                _line.SetPosition(i, new Vector3(pt.x, pt.y, 0f));
            }

            _line.widthMultiplier = 0.11f;
            EnsureGradients();
            float a = (0.76f + pulse * 0.18f) * alpha;
            UpdateGradientAlpha(_dragArcGradient, a * 0.30f, a, a * 0.30f);
            _line.colorGradient = _dragArcGradient;
        }

        private void RenderWarmVaporWisp(float radius, float alpha)
        {
            // Rising translucent wavy steam curl lifting straight up off the droplet
            Vector3 center = transform.position;
            float t = Time.time;
            for (int i = 0; i < WakePointCount; i++)
            {
                float u = i / (float)(WakePointCount - 1);
                float y = radius * 0.55f + u * (radius * 2.15f);
                float sway = Mathf.Sin(u * 5.2f - t * 6.5f) * (radius * 0.34f * u);
                _line.SetPosition(i, new Vector3(center.x + sway, center.y + y, 0f));
            }

            _line.widthMultiplier = 0.075f;
            EnsureGradients();
            UpdateGradientAlpha(_vaporGradient, 0.65f * alpha, 0.48f * alpha, 0.05f * alpha);
            _line.colorGradient = _vaporGradient;
        }

        private void EnsureGradients()
        {
            if (_speedWakeGradient != null)
                return;

            _speedWakeGradient = new Gradient();
            _speedWakeGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.24f, 0.90f, 1f), 0f),
                    new GradientColorKey(new Color(0.86f, 1f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.24f, 0.90f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.14f, 0f),
                    new GradientAlphaKey(0.95f, 0.5f),
                    new GradientAlphaKey(0.14f, 1f)
                });

            _dragArcGradient = new Gradient();
            _dragArcGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.62f, 0.32f, 0.12f), 0f),
                    new GradientColorKey(new Color(0.96f, 0.56f, 0.20f), 0.5f),
                    new GradientColorKey(new Color(0.62f, 0.32f, 0.12f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.25f, 0f),
                    new GradientAlphaKey(0.85f, 0.5f),
                    new GradientAlphaKey(0.25f, 1f)
                });

            _vaporGradient = new Gradient();
            _vaporGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.78f, 0.44f), 0f),
                    new GradientColorKey(new Color(1f, 0.92f, 0.78f), 0.5f),
                    new GradientColorKey(new Color(1f, 0.96f, 0.90f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.65f, 0f),
                    new GradientAlphaKey(0.45f, 0.5f),
                    new GradientAlphaKey(0.05f, 1f)
                });
        }

        private static readonly GradientAlphaKey[] ReusableAlphaKeys = new GradientAlphaKey[3];

        private static void UpdateGradientAlpha(Gradient g, float a0, float aMid, float a1)
        {
            ReusableAlphaKeys[0] = new GradientAlphaKey(a0, 0f);
            ReusableAlphaKeys[1] = new GradientAlphaKey(aMid, 0.5f);
            ReusableAlphaKeys[2] = new GradientAlphaKey(a1, 1f);
            g.alphaKeys = ReusableAlphaKeys;
        }

        private static void PlaySurfaceEntryCue(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.HydrophobicLane:
                    GlassfallAudioDirector.PlayCollectPlip(1.24f, 0.34f);
                    break;
                case SurfaceType.DirtyGlass:
                    GlassfallAudioDirector.PlayDropletPop(0.42f, 0.58f);
                    break;
                case SurfaceType.WarmPatch:
                    GlassfallAudioDirector.PlayDropletPop(0.26f, 1.36f);
                    break;
            }
        }

        private void EnsureLineRenderer()
        {
            if (_line != null)
                return;

            GameObject child = new GameObject("SurfaceFeedbackWake");
            child.transform.SetParent(transform, false);
            _line = child.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.loop = false;
            _line.positionCount = WakePointCount;
            _line.numCapVertices = 4;
            _line.numCornerVertices = 3;
            _line.sortingLayerName = DropletsSortingLayerName;
            _line.sortingOrder = 4;
            _line.enabled = false;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _lineMat = new Material(shader) { name = "DropletSurfaceFeedback_Mat" };
                _line.sharedMaterial = _lineMat;
            }
        }
    }
}
