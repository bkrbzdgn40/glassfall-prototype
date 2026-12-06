using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Surface;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Diegetic, text-free circular feedback hugging the player droplet's exact round silhouette
    /// (dynamically scaling with CurrentRadius as mass grows/shrinks or splits):
    /// - HydrophobicLane (Speed Boost): smooth circular cyan-white aerodynamic bow arc hugging the front
    /// - DirtyGlass (Slow-Down): smooth thick amber-tar viscous crescent clinging to the rear curve
    /// - WarmPatch (Defroster Heat): soft rising warm vapor halo cupping the upper curve of the droplet
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DropletSurfaceFeedback : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int ArcPointCount = 24;

        private static readonly GradientAlphaKey[] ReusableAlphaKeys = new GradientAlphaKey[3];

        private DropletController _controller;
        private DropletSurfaceSensor _surfaceSensor;
        private LineRenderer _line;
        private Material _lineMat;
        private Gradient _speedWakeGradient;
        private Gradient _dragArcGradient;
        private Gradient _vaporGradient;
        private AnimationCurve _featheredWidthCurve;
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
                _lastMoveDir = Vector2.Lerp(_lastMoveDir, vel / speed, Mathf.Clamp01(dt * 18f)).normalized;

            // Dynamically conform to the droplet's exact visual sphere radius at every mass!
            float radius = Mathf.Max(0.20f, _controller.CurrentRadius);
            _line.enabled = true;

            switch (surface)
            {
                case SurfaceType.HydrophobicLane:
                    RenderSpeedBoostCircularBow(radius, speed, _blend01);
                    break;
                case SurfaceType.DirtyGlass:
                    RenderStickySlowCircularCrescent(radius, speed, _blend01);
                    break;
                case SurfaceType.WarmPatch:
                    RenderWarmCircularVaporHalo(radius, _blend01);
                    break;
                default:
                    _line.enabled = false;
                    break;
            }
        }

        private void RenderSpeedBoostCircularBow(float radius, float speed, float alpha)
        {
            // Smooth circular aerodynamic bow arc cradling the leading front of the round droplet.
            // Zero pointy corners: pure polar curve hugging CurrentRadius * 1.14!
            float moveAngle = Mathf.Atan2(_lastMoveDir.y, _lastMoveDir.x);
            float speed01 = Mathf.Clamp01(speed / 5.8f);
            float halfSpanRad = Mathf.Lerp(58f, 78f, speed01) * Mathf.Deg2Rad;
            float shimmer = Mathf.Sin(Time.time * 22f) * (radius * 0.025f);
            Vector2 center = transform.position;

            for (int i = 0; i < ArcPointCount; i++)
            {
                float u = (i / (float)(ArcPointCount - 1)) * 2f - 1f; // -1..+1
                float theta = moveAngle + u * halfSpanRad;
                // Gentle circular wrap closely hugging the droplet sphere with soft aerodynamic flare at tips
                float r = radius * (1.13f + speed01 * 0.05f + u * u * (0.09f + speed01 * 0.08f)) + shimmer * (1f - u * u);
                float px = center.x + Mathf.Cos(theta) * r;
                float py = center.y + Mathf.Sin(theta) * r;
                _line.SetPosition(i, new Vector3(px, py, 0f));
            }

            EnsureVisualAssets();
            _line.widthCurve = _featheredWidthCurve;
            _line.widthMultiplier = Mathf.Clamp(radius * 0.20f, 0.055f, 0.13f) * (0.85f + speed01 * 0.30f);
            UpdateGradientAlpha(_speedWakeGradient, 0.08f * alpha, 0.94f * alpha, 0.08f * alpha);
            _line.colorGradient = _speedWakeGradient;
        }

        private void RenderStickySlowCircularCrescent(float radius, float speed, float alpha)
        {
            // Smooth viscous amber crescent hugging the rear circumference of the round droplet
            float rearAngle = Mathf.Atan2(-_lastMoveDir.y, -_lastMoveDir.x);
            float drag01 = Mathf.Clamp01(speed / 3.2f);
            float halfSpanRad = Mathf.Lerp(66f, 82f, drag01) * Mathf.Deg2Rad;
            float t = Time.time;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7.5f);
            Vector2 center = transform.position;

            for (int i = 0; i < ArcPointCount; i++)
            {
                float u = (i / (float)(ArcPointCount - 1)) * 2f - 1f;
                float theta = rearAngle + u * halfSpanRad;
                // Soft viscous bulge clinging smoothly around the back of the circular droplet
                float viscousRipple = Mathf.Sin(u * 4.5f + t * 5.2f) * (radius * 0.035f) * (1f - u * u);
                float rearSag = (1f - u * u) * radius * (0.08f + drag01 * 0.14f + pulse * 0.04f);
                float r = radius * 1.11f + rearSag + viscousRipple;
                float px = center.x + Mathf.Cos(theta) * r;
                float py = center.y + Mathf.Sin(theta) * r;
                _line.SetPosition(i, new Vector3(px, py, 0f));
            }

            EnsureVisualAssets();
            _line.widthCurve = _featheredWidthCurve;
            _line.widthMultiplier = Mathf.Clamp(radius * 0.28f, 0.075f, 0.17f);
            float a = (0.78f + pulse * 0.16f) * alpha;
            UpdateGradientAlpha(_dragArcGradient, a * 0.14f, a, a * 0.14f);
            _line.colorGradient = _dragArcGradient;
        }

        private void RenderWarmCircularVaporHalo(float radius, float alpha)
        {
            // Smooth circular rising steam halo cupping the upper curve of the droplet
            float topAngle = Mathf.PI * 0.5f;
            float halfSpanRad = 64f * Mathf.Deg2Rad;
            float t = Time.time;
            Vector2 center = transform.position;

            for (int i = 0; i < ArcPointCount; i++)
            {
                float u = (i / (float)(ArcPointCount - 1)) * 2f - 1f;
                float theta = topAngle + u * halfSpanRad;
                float riseWave = Mathf.Sin(u * 6.0f - t * 5.5f) * (radius * 0.055f) * (1f - u * u);
                float r = radius * 1.18f + (1f - u * u) * radius * 0.10f + riseWave;
                float px = center.x + Mathf.Cos(theta) * r;
                float py = center.y + Mathf.Sin(theta) * r;
                _line.SetPosition(i, new Vector3(px, py, 0f));
            }

            EnsureVisualAssets();
            _line.widthCurve = _featheredWidthCurve;
            _line.widthMultiplier = Mathf.Clamp(radius * 0.22f, 0.06f, 0.14f);
            UpdateGradientAlpha(_vaporGradient, 0.08f * alpha, 0.72f * alpha, 0.08f * alpha);
            _line.colorGradient = _vaporGradient;
        }

        private void EnsureVisualAssets()
        {
            if (_speedWakeGradient != null)
                return;

            _featheredWidthCurve = new AnimationCurve(
                new Keyframe(0f, 0.12f),
                new Keyframe(0.25f, 0.72f),
                new Keyframe(0.50f, 1.0f),
                new Keyframe(0.75f, 0.72f),
                new Keyframe(1f, 0.12f));

            _speedWakeGradient = new Gradient();
            _speedWakeGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.24f, 0.90f, 1f), 0f),
                    new GradientColorKey(new Color(0.88f, 1f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.24f, 0.90f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.10f, 0f),
                    new GradientAlphaKey(0.94f, 0.5f),
                    new GradientAlphaKey(0.10f, 1f)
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
                    new GradientAlphaKey(0.15f, 0f),
                    new GradientAlphaKey(0.86f, 0.5f),
                    new GradientAlphaKey(0.15f, 1f)
                });

            _vaporGradient = new Gradient();
            _vaporGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.76f, 0.42f), 0f),
                    new GradientColorKey(new Color(1f, 0.94f, 0.80f), 0.5f),
                    new GradientColorKey(new Color(1f, 0.76f, 0.42f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.10f, 0f),
                    new GradientAlphaKey(0.72f, 0.5f),
                    new GradientAlphaKey(0.10f, 1f)
                });
        }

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
            _line.positionCount = ArcPointCount;
            _line.numCapVertices = 6;
            _line.numCornerVertices = 4;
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
