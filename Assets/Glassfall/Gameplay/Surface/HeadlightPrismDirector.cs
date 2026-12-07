using System;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    /// <summary>
    /// Sweeps dramatic outside-world car headlight beams across the window.
    /// Catching the beam with your droplet (especially while split!) refracts it
    /// into a blinding multi-spectrum Prism Laser that slices across the arena.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeadlightPrismDirector : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";

        [Header("Headlight Timing")]
        [Min(4f)] [SerializeField] private float intervalSeconds = 13.5f;
        [Min(0.4f)] [SerializeField] private float telegraphSeconds = 1.35f;
        [Min(1.0f)] [SerializeField] private float sweepSeconds = 2.75f;

        [Header("Prism Refraction")]
        [Min(0.3f)] [SerializeField] private float beamHalfWidth = 1.15f;
        [Min(0.5f)] [SerializeField] private float prismLaserDamage = 2.4f;
        [Min(0.3f)] [SerializeField] private float prismLaserHalfWidth = 0.72f;

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private SplitLinkCombat _combat;
        private WetnessField _wetnessField;
        private WindowFogWipeSystem _fogWipe;
        private Collider2D _playableBounds;

        private LineRenderer _headlightBand;
        private LineRenderer _prismCoreBeam;
        private LineRenderer _prismCyanBeam;
        private LineRenderer _prismMagentaBeam;
        private Material _beamMaterial;

        private enum BeamState { Idle, Telegraph, Sweeping }
        private BeamState _state = BeamState.Idle;
        private float _stateTimer;
        private float _nextSweepAt;
        private int _sweepDir = 1;
        private float _beamCenterX;
        private bool _refractTriggeredThisSweep;
        private float _prismFlashRemaining;
        private float _calloutRemaining;
        private string _calloutText;
        private GUIStyle _calloutStyle;
        private Vector2 _prismOrigin;
        private Vector2 _prismEnd;

        public event Action<int> PrismBeamRefracted;

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkCombat combat,
            WetnessField wetness,
            WindowFogWipeSystem fog,
            Collider2D bounds)
        {
            _runController = run;
            _splitSystem = split;
            _combat = combat;
            _wetnessField = wetness;
            _fogWipe = fog;
            _playableBounds = bounds;
            _nextSweepAt = Time.time + intervalSeconds * 0.65f;
            EnsureVisuals();
        }

        public void SetWorldPacing(bool isNeonWorld)
        {
            intervalSeconds = isNeonWorld ? 10.5f : 14.0f;
            sweepSeconds = isNeonWorld ? 2.4f : 2.8f;
        }

        public void ResetEvent()
        {
            _state = BeamState.Idle;
            _stateTimer = 0f;
            _refractTriggeredThisSweep = false;
            _prismFlashRemaining = 0f;
            _nextSweepAt = Time.time + intervalSeconds * 0.7f;
            SetBeamsVisible(false, false);
        }

        private void OnDestroy()
        {
            if (_beamMaterial != null)
                Destroy(_beamMaterial);
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f)
                return;

            UpdatePrismFlashVisual(Time.deltaTime);

            if (!CanRunEvent())
            {
                if (_state != BeamState.Idle)
                    ResetEvent();
                return;
            }

            Bounds b = _playableBounds.bounds;
            switch (_state)
            {
                case BeamState.Idle:
                    if (Time.time >= _nextSweepAt)
                    {
                        _state = BeamState.Telegraph;
                        _stateTimer = 0f;
                        _refractTriggeredThisSweep = false;
                        _beamCenterX = _sweepDir > 0 ? b.min.x - 0.5f : b.max.x + 0.5f;
                    }
                    break;

                case BeamState.Telegraph:
                {
                    _stateTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, telegraphSeconds));
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 16f);
                    DrawHeadlightBand(
                        _beamCenterX,
                        b,
                        Mathf.Lerp(0.45f, 0.95f, t),
                        new Color(1.0f, 0.92f, 0.62f, Mathf.Lerp(0.10f, 0.34f, t) * pulse));

                    if (t >= 1f)
                    {
                        _state = BeamState.Sweeping;
                        _stateTimer = 0f;
                    }
                    break;
                }

                case BeamState.Sweeping:
                {
                    _stateTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, sweepSeconds));
                    float startX = _sweepDir > 0 ? b.min.x - 0.6f : b.max.x + 0.6f;
                    float endX = _sweepDir > 0 ? b.max.x + 0.6f : b.min.x - 0.6f;
                    _beamCenterX = Mathf.Lerp(startX, endX, t);

                    float edgeAlpha = Mathf.Sin(t * Mathf.PI);
                    DrawHeadlightBand(
                        _beamCenterX,
                        b,
                        beamHalfWidth * 2.0f,
                        new Color(1.0f, 0.94f, 0.72f, 0.28f * Mathf.Clamp01(edgeAlpha * 1.4f)));

                    if (!_refractTriggeredThisSweep)
                    {
                        TryTriggerPrismRefraction(b);
                    }

                    if (t >= 1f)
                    {
                        _sweepDir *= -1;
                        ResetEvent();
                    }
                    break;
                }
            }
        }

        private void TryTriggerPrismRefraction(Bounds bounds)
        {
            if (_splitSystem == null || _splitSystem.PrimaryController == null)
                return;

            Vector2 primaryPos = _splitSystem.PrimaryController.transform.position;
            bool primaryInBeam = IsPointInDiagonalBeam(primaryPos, _beamCenterX, bounds, beamHalfWidth);

            bool isSplit = _splitSystem.IsSplit && _splitSystem.MirrorController != null;
            Vector2 mirrorPos = isSplit ? (Vector2)_splitSystem.MirrorController.transform.position : primaryPos;
            bool mirrorInBeam = isSplit && IsPointInDiagonalBeam(mirrorPos, _beamCenterX, bounds, beamHalfWidth);

            if (!primaryInBeam && !mirrorInBeam)
                return;

            _refractTriggeredThisSweep = true;

            Vector2 origin;
            Vector2 dir;
            float damageMultiplier = 1f;

            if (isSplit)
            {
                // Split droplets form a full optical prism lens — huge rainbow laser!
                origin = (primaryPos + mirrorPos) * 0.5f;
                Vector2 linkAxis = mirrorPos - primaryPos;
                dir = linkAxis.sqrMagnitude > 0.04f
                    ? new Vector2(-linkAxis.y, linkAxis.x).normalized
                    : Vector2.right * _sweepDir;
                if (Vector2.Dot(dir, new Vector2(_sweepDir, 0f)) < 0f)
                    dir = -dir;
                damageMultiplier = 1.35f;
            }
            else
            {
                // Single droplet acts as a focused crystal bead
                origin = primaryPos;
                Vector2 vel = _splitSystem.PrimaryController.CurrentVelocity;
                dir = vel.sqrMagnitude > 0.25f ? vel.normalized : new Vector2(_sweepDir, 0.2f).normalized;
                damageMultiplier = 1.0f;
            }

            float beamLength = bounds.size.magnitude * 0.95f;
            _prismOrigin = origin - dir * (isSplit ? beamLength * 0.35f : 0.4f);
            _prismEnd = origin + dir * beamLength;
            _prismFlashRemaining = 0.52f;
            _calloutRemaining = 1.45f;
            _calloutText = isSplit ? "✦ FAR PRİZMASI KIRILDI! (İKİZ MERCEK)" : "✦ FAR PRİZMASI KIRILDI!";

            // Slice every enemy along the refracted rainbow prism beam!
            int hits = 0;
            if (_combat != null)
            {
                hits = _combat.ApplyLineBeamBurst(
                    _prismOrigin,
                    _prismEnd,
                    prismLaserHalfWidth * (isSplit ? 1.25f : 0.95f),
                    prismLaserDamage * damageMultiplier,
                    1.15f);
            }

            // Deposit luminous wetness and wipe condensation fog along the beam path
            const int samples = 9;
            for (int i = 0; i < samples; i++)
            {
                Vector2 pt = Vector2.Lerp(_prismOrigin, _prismEnd, i / (float)(samples - 1));
                _wetnessField?.DepositWorld(pt, 0.95f, 0.55f);
                _fogWipe?.WipeWorldCircle(pt, 1.4f, 1.0f);
            }

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            GlassfallAudioDirector.PlayPrismBeamRefract();
            if (vfx != null)
            {
                vfx.PlayResonanceCompleteWave(origin);
                vfx.PlayHitSparks(origin, new Color(1f, 0.95f, 0.60f, 1f), 10);
                if (hits > 0)
                    vfx.TriggerHitstop(0.055f);
            }

            CameraFeedbackTarget cam = FindAnyObjectByType<CameraFeedbackTarget>();
            cam?.PlayCombatImpact(isSplit ? 1.0f : 0.65f);

            PrismBeamRefracted?.Invoke(hits);
        }

        private static bool IsPointInDiagonalBeam(Vector2 point, float centerX, Bounds b, float halfWidth)
        {
            float normalizedY = Mathf.InverseLerp(b.min.y, b.max.y, point.y) - 0.5f;
            float slantedX = centerX + normalizedY * 3.4f;
            return Mathf.Abs(point.x - slantedX) <= halfWidth;
        }

        private void DrawHeadlightBand(float centerX, Bounds b, float width, Color color)
        {
            if (_headlightBand == null)
                return;

            _headlightBand.enabled = true;
            _headlightBand.startWidth = width * 0.78f;
            _headlightBand.endWidth = width * 1.28f;
            _headlightBand.startColor = color;
            _headlightBand.endColor = new Color(color.r, color.g, color.b, color.a * 0.55f);
            _headlightBand.SetPosition(0, new Vector3(centerX + 1.7f, b.max.y + 0.8f, -0.06f));
            _headlightBand.SetPosition(1, new Vector3(centerX - 1.7f, b.min.y - 0.8f, -0.06f));
        }

        private void UpdatePrismFlashVisual(float dt)
        {
            if (_calloutRemaining > 0f)
                _calloutRemaining = Mathf.Max(0f, _calloutRemaining - dt);

            if (_prismFlashRemaining <= 0f)
            {
                SetBeamsVisible(_state != BeamState.Idle, false);
                return;
            }

            _prismFlashRemaining = Mathf.Max(0f, _prismFlashRemaining - dt);
            float t = Mathf.Clamp01(_prismFlashRemaining / 0.52f);
            float width = Mathf.Lerp(0.08f, 0.72f, t * t);

            Vector2 dir = (_prismEnd - _prismOrigin).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float spread = Mathf.Lerp(0.45f, 0.14f, t);

            DrawPrismLine(_prismCoreBeam, _prismOrigin, _prismEnd, width * 0.65f, new Color(1f, 0.98f, 0.84f, 0.95f * t));
            DrawPrismLine(_prismCyanBeam, _prismOrigin + perp * spread, _prismEnd + perp * spread, width * 0.52f, new Color(0.18f, 0.98f, 1f, 0.85f * t));
            DrawPrismLine(_prismMagentaBeam, _prismOrigin - perp * spread, _prismEnd - perp * spread, width * 0.52f, new Color(1f, 0.34f, 0.88f, 0.82f * t));
        }

        private static void DrawPrismLine(LineRenderer line, Vector2 a, Vector2 b, float width, Color col)
        {
            if (line == null)
                return;

            line.enabled = true;
            line.startWidth = width;
            line.endWidth = width * 0.85f;
            line.startColor = col;
            line.endColor = new Color(col.r, col.g, col.b, col.a * 0.35f);
            line.SetPosition(0, new Vector3(a.x, a.y, -0.18f));
            line.SetPosition(1, new Vector3(b.x, b.y, -0.18f));
        }

        private void SetBeamsVisible(bool headlightVisible, bool prismVisible)
        {
            if (_headlightBand != null)
                _headlightBand.enabled = headlightVisible;
            if (_prismCoreBeam != null)
                _prismCoreBeam.enabled = prismVisible;
            if (_prismCyanBeam != null)
                _prismCyanBeam.enabled = prismVisible;
            if (_prismMagentaBeam != null)
                _prismMagentaBeam.enabled = prismVisible;
        }

        private bool CanRunEvent()
        {
            return _runController != null &&
                   _playableBounds != null &&
                   _runController.Phase == MicroRunPhase.Encounter &&
                   !_runController.IsAwaitingEncounterArrival &&
                   !BossEncounterDirector.IsBossIntroActive;
        }

        private void OnGUI()
        {
            // Headlight beam & prism refraction visuals communicate the event diegetically on the glass.
        }

        private void EnsureVisuals()
        {
            if (_headlightBand != null)
                return;

            Shader shader = Shader.Find("Sprites/Default");
            _beamMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            _headlightBand = CreateLine("HeadlightSweepBand", 2);
            _prismCoreBeam = CreateLine("PrismCoreBeam", 9);
            _prismCyanBeam = CreateLine("PrismCyanBeam", 8);
            _prismMagentaBeam = CreateLine("PrismMagentaBeam", 8);
            SetBeamsVisible(false, false);
        }

        private LineRenderer CreateLine(string goName, int sortingOrder)
        {
            GameObject go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.numCapVertices = 4;
            lr.sharedMaterial = _beamMaterial;
            lr.sortingLayerName = DropletsSortingLayerName;
            lr.sortingOrder = sortingOrder;
            lr.enabled = false;
            return lr;
        }
    }
}
