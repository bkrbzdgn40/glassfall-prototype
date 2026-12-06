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
    /// World 3 (STORM_WINDOW) signature hazard: high-altitude lightning strikes telegraph
    /// on the glass, then crash down — damaging enemies caught in the blast (big Avalanche Rush
    /// reward if you lure foes in!) while zapping careless players.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StormLightningDirector : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const int RingSegments = 36;

        [Header("Storm Pacing")]
        [Min(2f)] [SerializeField] private float strikeIntervalSeconds = 6.2f;
        [Min(0.5f)] [SerializeField] private float telegraphSeconds = 1.45f;
        [Min(0.5f)] [SerializeField] private float strikeRadius = 1.85f;
        [Min(0.5f)] [SerializeField] private float enemyStrikeDamage = 2.8f;
        [Range(0f, 0.4f)] [SerializeField] private float playerContaminationHit = 0.12f;

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private SplitLinkCombat _combat;
        private WetnessField _wetnessField;
        private ContaminationSystem _contamination;
        private WindowFogWipeSystem _fogWipe;
        private Collider2D _playableBounds;

        private LineRenderer _ringLine;
        private LineRenderer _boltLine;
        private Material _lineMat;

        private bool _stormActive;
        private bool _telegraphing;
        private float _nextStrikeAt;
        private float _telegraphElapsed;
        private float _flashRemaining;
        private Vector2 _strikePos;
        private GUIStyle _bannerStyle;

        public event Action<int> LightningStruckEnemies;

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            SplitLinkCombat combat,
            WetnessField wetness,
            ContaminationSystem contamination,
            WindowFogWipeSystem fogWipe,
            Collider2D bounds)
        {
            _runController = run;
            _splitSystem = split;
            _combat = combat;
            _wetnessField = wetness;
            _contamination = contamination;
            _fogWipe = fogWipe;
            _playableBounds = bounds;
            EnsureVisuals();
            ResetStorm();
        }

        public void SetStormWorldActive(bool active)
        {
            _stormActive = active;
            ResetStorm();
        }

        public void ResetStorm()
        {
            _telegraphing = false;
            _telegraphElapsed = 0f;
            _flashRemaining = 0f;
            _nextStrikeAt = Time.time + strikeIntervalSeconds * 0.65f;
            if (_ringLine != null)
                _ringLine.enabled = false;
            if (_boltLine != null)
                _boltLine.enabled = false;
        }

        private void OnDestroy()
        {
            if (_lineMat != null)
                Destroy(_lineMat);
        }

        private void Update()
        {
            if (_flashRemaining > 0f)
            {
                _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.deltaTime);
                float t = _flashRemaining / 0.28f;
                if (_boltLine != null)
                {
                    _boltLine.enabled = _flashRemaining > 0f;
                    _boltLine.startWidth = Mathf.Lerp(0.06f, 0.42f, t);
                    _boltLine.endWidth = Mathf.Lerp(0.04f, 0.26f, t);
                    Color c = new Color(0.75f, 0.96f, 1f, t);
                    _boltLine.startColor = c;
                    _boltLine.endColor = c;
                }
            }

            if (!CanStrike())
            {
                if (_telegraphing)
                    ResetStorm();
                return;
            }

            if (!_telegraphing)
            {
                if (Time.time >= _nextStrikeAt)
                {
                    BeginTelegraph();
                }
                return;
            }

            _telegraphElapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(_telegraphElapsed / Mathf.Max(0.1f, telegraphSeconds));
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 20f);
            Color ringCol = Color.Lerp(
                new Color(0.55f, 0.72f, 1f, 0.42f),
                new Color(0.85f, 0.98f, 1f, 0.95f * pulse),
                progress);
            DrawRing(_strikePos, Mathf.Lerp(strikeRadius * 1.15f, strikeRadius, progress), Mathf.Lerp(0.05f, 0.14f, progress), ringCol);

            if (progress >= 1f)
            {
                ExecuteStrike();
            }
        }

        private void BeginTelegraph()
        {
            Bounds b = _playableBounds.bounds;
            Vector2 focus = _splitSystem != null && _splitSystem.PrimaryController != null
                ? (Vector2)_splitSystem.PrimaryController.transform.position
                : (Vector2)b.center;

            // Pick a strike spot near the action so the player can either dodge or lure enemies in!
            Vector2 offset = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(1.4f, 3.6f);
            _strikePos = new Vector2(
                Mathf.Clamp(focus.x + offset.x, b.min.x + 1.4f, b.max.x - 1.4f),
                Mathf.Clamp(focus.y + offset.y, b.min.y + 1.2f, b.max.y - 1.2f));
            _telegraphing = true;
            _telegraphElapsed = 0f;
            GlassfallAudioDirector.PlayLightningTelegraph();
        }

        private void ExecuteStrike()
        {
            _telegraphing = false;
            if (_ringLine != null)
                _ringLine.enabled = false;

            float interval = _runController != null && _runController.IsRunFinalEncounter
                ? strikeIntervalSeconds * 0.72f
                : strikeIntervalSeconds;
            _nextStrikeAt = Time.time + interval;

            // Visual jagged lightning bolt from top of window down to _strikePos
            DrawLightningBolt(_strikePos);
            _flashRemaining = 0.28f;

            // Deposit heavy storm wetness & clear fog at impact
            _wetnessField?.DepositWorld(_strikePos, strikeRadius * 1.15f, 0.85f);
            _fogWipe?.WipeWorldCircle(_strikePos, strikeRadius * 1.35f, 1.0f);

            // Blast any enemies lured into the strike zone
            int hits = _combat != null
                ? _combat.ApplyBurstInRadius(_strikePos, strikeRadius, enemyStrikeDamage, 1.25f)
                : 0;
            if (hits > 0)
                LightningStruckEnemies?.Invoke(hits);

            // Zap player if they stayed inside the strike ring
            if (_splitSystem != null && IsPlayerInside(_strikePos, strikeRadius * 0.92f))
            {
                _contamination?.ApplyMinorContaminationHit(playerContaminationHit);
            }

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            if (vfx != null)
            {
                vfx.PlayResonanceCompleteWave(_strikePos);
                vfx.PlayHitSparks(_strikePos, new Color(0.68f, 0.95f, 1f, 1f), 12);
                vfx.PlayWaterSplashDroplets(_strikePos, 10, 1.3f);
            }

            GlassfallAudioDirector.PlayLightningStrike();
            FindAnyObjectByType<CameraFeedbackTarget>()?.PlayCombatImpact(0.85f);
        }

        private bool IsPlayerInside(Vector2 center, float radius)
        {
            if (_splitSystem.PrimaryController != null &&
                Vector2.Distance(_splitSystem.PrimaryController.transform.position, center) <= radius)
                return true;

            if (_splitSystem.IsSplit &&
                _splitSystem.MirrorController != null &&
                Vector2.Distance(_splitSystem.MirrorController.transform.position, center) <= radius)
                return true;

            return false;
        }

        private bool CanStrike()
        {
            return _stormActive &&
                   _runController != null &&
                   _playableBounds != null &&
                   _runController.Phase == MicroRunPhase.Encounter &&
                   !_runController.IsAwaitingEncounterArrival &&
                   !BossEncounterDirector.IsBossIntroActive;
        }

        private void OnGUI()
        {
            // Crackling ground telegraph ring communicates lightning strikes diegetically on the glass.
        }

        private void EnsureVisuals()
        {
            if (_ringLine != null)
                return;

            Shader shader = Shader.Find("Sprites/Default");
            _lineMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            GameObject ringGo = new GameObject("StormLightningTelegraphRing");
            ringGo.transform.SetParent(transform, false);
            _ringLine = ringGo.AddComponent<LineRenderer>();
            _ringLine.useWorldSpace = true;
            _ringLine.loop = true;
            _ringLine.positionCount = RingSegments;
            _ringLine.sharedMaterial = _lineMat;
            _ringLine.sortingLayerName = DropletsSortingLayerName;
            _ringLine.sortingOrder = 4;
            _ringLine.enabled = false;

            GameObject boltGo = new GameObject("StormLightningBolt");
            boltGo.transform.SetParent(transform, false);
            _boltLine = boltGo.AddComponent<LineRenderer>();
            _boltLine.useWorldSpace = true;
            _boltLine.positionCount = 7;
            _boltLine.sharedMaterial = _lineMat;
            _boltLine.sortingLayerName = DropletsSortingLayerName;
            _boltLine.sortingOrder = 10;
            _boltLine.enabled = false;
        }

        private void DrawRing(Vector2 center, float radius, float width, Color color)
        {
            if (_ringLine == null)
                return;

            _ringLine.enabled = true;
            _ringLine.startWidth = width;
            _ringLine.endWidth = width;
            _ringLine.startColor = color;
            _ringLine.endColor = color;

            for (int i = 0; i < RingSegments; i++)
            {
                float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                _ringLine.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, -0.06f));
            }
        }

        private void DrawLightningBolt(Vector2 target)
        {
            if (_boltLine == null || _playableBounds == null)
                return;

            float topY = _playableBounds.bounds.max.y + 1.5f;
            _boltLine.enabled = true;
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                float x = target.x + (i == 0 || i == 6 ? 0f : UnityEngine.Random.Range(-0.55f, 0.55f));
                float y = Mathf.Lerp(topY, target.y, t);
                _boltLine.SetPosition(i, new Vector3(x, y, -0.15f));
            }
        }
    }
}
