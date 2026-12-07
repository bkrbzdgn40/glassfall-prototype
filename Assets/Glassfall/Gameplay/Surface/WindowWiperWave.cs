using System;
using System.Collections.Generic;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    [DisallowMultipleComponent]
    public sealed class WindowWiperWave : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";

        private sealed class WaveBead
        {
            public GameObject Go;
            public SpriteRenderer Renderer;
            public float NormalizedY;
            public float LeadOffset;
            public float WobblePhase;
            public bool Collected;
        }

        [Header("Timing")]
        [Min(4f)] [SerializeField] private float intervalSeconds = 18.5f;
        [Min(0.5f)] [SerializeField] private float telegraphSeconds = 1.9f;
        [Min(0.8f)] [SerializeField] private float sweepSeconds = 2.65f;

        [Header("Physics & Wetness")]
        [Min(0.2f)] [SerializeField] private float bladeBandHalfWidth = 1.05f;
        [Min(0f)] [SerializeField] private float playerPushAcceleration = 9.5f;

        [Header("Tsunami Surfing")]
        [Range(4, 12)] [SerializeField] private int trappedBeadCount = 7;
        [Min(0.1f)] [SerializeField] private float beadMassReward = 0.85f;
        [Min(0f)] [SerializeField] private float waveEnemyDamagePerSecond = 2.6f;

        private readonly List<WaveBead> _beads = new List<WaveBead>(12);

        private MicroRunController _runController;
        private DropletSplitSystem _splitSystem;
        private WetnessField _wetnessField;
        private SplitLinkCombat _combat;
        private ContaminationSystem _contamination;
        private WindowFogWipeSystem _fogWipe;
        private Collider2D _playableBounds;

        private LineRenderer _bladeLine;
        private LineRenderer _waveCrestLine;
        private Material _bladeMaterial;
        private Sprite _beadSprite;

        private enum WiperState { Idle, Telegraph, Sweeping }
        private WiperState _state = WiperState.Idle;
        private float _stateTimer;
        private float _nextWaveAt;
        private int _direction = 1; // +1 left->right, -1 right->left
        private float _currentX;
        private float _enemyDamageTickCooldown;
        private GUIStyle _wiperBannerStyle;

        public event Action<Vector2> WaveBeadScooped;

        public void Configure(
            MicroRunController run,
            DropletSplitSystem split,
            WetnessField wetness,
            Collider2D bounds,
            SplitLinkCombat combat = null,
            ContaminationSystem contamination = null,
            WindowFogWipeSystem fogWipe = null)
        {
            _runController = run;
            _splitSystem = split;
            _wetnessField = wetness;
            _playableBounds = bounds;
            _combat = combat;
            _contamination = contamination;
            _fogWipe = fogWipe;
            _nextWaveAt = Time.time + intervalSeconds * 0.78f;
            EnsureBladeVisual();
        }

        public void SetNeonWorldPacing(bool isNeonWorld)
        {
            intervalSeconds = isNeonWorld ? 14.5f : 18.5f;
            sweepSeconds = isNeonWorld ? 2.25f : 2.65f;
            trappedBeadCount = isNeonWorld ? 9 : 7;
        }

        public void ResetWave()
        {
            _state = WiperState.Idle;
            _stateTimer = 0f;
            _enemyDamageTickCooldown = 0f;
            _nextWaveAt = Time.time + intervalSeconds;
            if (_bladeLine != null)
                _bladeLine.enabled = false;
            if (_waveCrestLine != null)
                _waveCrestLine.enabled = false;
            ClearBeads();
        }

        private void OnDestroy()
        {
            ClearBeads();
            if (_bladeMaterial != null)
            {
                Destroy(_bladeMaterial);
                _bladeMaterial = null;
            }
            if (_beadSprite != null)
            {
                if (_beadSprite.texture != null)
                    Destroy(_beadSprite.texture);
                Destroy(_beadSprite);
                _beadSprite = null;
            }
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f)
                return;

            if (!CanRunWiper())
            {
                if (_state != WiperState.Idle)
                    ResetWave();
                return;
            }

            Bounds b = _playableBounds.bounds;
            switch (_state)
            {
                case WiperState.Idle:
                    if (Time.time >= _nextWaveAt)
                    {
                        _state = WiperState.Telegraph;
                        _stateTimer = 0f;
                        _currentX = _direction > 0 ? b.min.x : b.max.x;
                    }
                    break;

                case WiperState.Telegraph:
                {
                    _stateTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(_stateTimer / Mathf.Max(telegraphSeconds, 0.1f));
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
                    Color c = new Color(0.55f, 1.25f, 1.55f, Mathf.Lerp(0.18f, 0.72f, t) * (0.65f + pulse * 0.35f));
                    DrawLine(_bladeLine, _currentX, b.min.y, b.max.y, 0.28f, c);
                    if (_waveCrestLine != null)
                        _waveCrestLine.enabled = false;

                    if (t >= 1f)
                    {
                        _state = WiperState.Sweeping;
                        _stateTimer = 0f;
                        SpawnWaveBeads();

                        // Heavy rubber wiper slam feedback!
                        GlassfallAudioDirector.PlayWiperThunkSweep();
                        CameraFeedbackTarget cam = FindAnyObjectByType<CameraFeedbackTarget>();
                        cam?.PlayCombatImpact(0.75f);
                    }
                    break;
                }

                case WiperState.Sweeping:
                {
                    _stateTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(_stateTimer / Mathf.Max(sweepSeconds, 0.1f));
                    float startX = _direction > 0 ? b.min.x : b.max.x;
                    float endX = _direction > 0 ? b.max.x : b.min.x;
                    _currentX = Mathf.Lerp(startX, endX, t);

                    // Sleek dark rubber blade + luminous cyan tsunami water crest ahead of it
                    DrawLine(_bladeLine, _currentX, b.min.y, b.max.y, 0.32f, new Color(0.08f, 0.14f, 0.22f, 0.88f));
                    float crestX = _currentX + _direction * 0.48f;
                    DrawLine(_waveCrestLine, crestX, b.min.y, b.max.y, 0.78f, new Color(0.45f, 1.35f, 1.65f, 0.68f));

                    // Physically wipe condensation fog clean right behind the blade
                    _fogWipe?.WipeVerticalBand(_currentX, 1.05f);

                    UpdateAndCollectWaveBeads(b, crestX);

                    // Tidal crest pushes & chips enemies caught in the wave
                    _enemyDamageTickCooldown -= Time.deltaTime;
                    if (_enemyDamageTickCooldown <= 0f && _combat != null)
                    {
                        _enemyDamageTickCooldown = 0.22f;
                        _combat.ApplyAmbientLineBeamBurst(
                            new Vector2(crestX, b.min.y),
                            new Vector2(crestX, b.max.y),
                            0.65f,
                            waveEnemyDamagePerSecond * 0.22f,
                            0.55f);
                    }

                    if (t >= 1f)
                    {
                        _direction *= -1;
                        ResetWave();
                    }
                    break;
                }
            }
        }

        private void FixedUpdate()
        {
            if (_state != WiperState.Sweeping || _playableBounds == null)
                return;

            Bounds b = _playableBounds.bounds;
            float dt = Time.fixedDeltaTime;

            // Surfable push on player droplets caught in the tsunami crest
            ApplyPushToDroplet(_splitSystem != null ? _splitSystem.PrimaryController : null, dt);
            if (_splitSystem != null && _splitSystem.IsSplit)
                ApplyPushToDroplet(_splitSystem.MirrorController, dt);

            // Clear stale wetness right behind the blade and leave a fresh surging wave ahead.
            if (_wetnessField != null)
            {
                const int samples = 8;
                float trailX = _currentX - _direction * 0.65f;
                float leadX = _currentX + _direction * 0.55f;
                for (int i = 0; i < samples; i++)
                {
                    float y = Mathf.Lerp(b.min.y + 0.5f, b.max.y - 0.5f, i / (float)(samples - 1));
                    _wetnessField.EvaporateWorld(new Vector2(trailX, y), 0.80f, 0.75f);
                    _wetnessField.DepositWorld(new Vector2(leadX, y), 0.65f, 0.42f);
                }
            }
        }

        private void SpawnWaveBeads()
        {
            ClearBeads();
            EnsureBeadSprite();

            for (int i = 0; i < trappedBeadCount; i++)
            {
                GameObject go = new GameObject($"WiperTsunamiBead_{i}");
                go.transform.SetParent(transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _beadSprite;
                sr.color = new Color(0.58f, 0.98f, 1.0f, 0.94f);
                if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
                {
                    sr.sortingLayerName = DropletsSortingLayerName;
                    sr.sortingOrder = 5;
                }

                float scale = UnityEngine.Random.Range(0.28f, 0.44f);
                go.transform.localScale = new Vector3(scale, scale, 1f);

                _beads.Add(new WaveBead
                {
                    Go = go,
                    Renderer = sr,
                    NormalizedY = (i + 0.5f) / trappedBeadCount + UnityEngine.Random.Range(-0.04f, 0.04f),
                    LeadOffset = UnityEngine.Random.Range(0.30f, 0.95f),
                    WobblePhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                    Collected = false
                });
            }
        }

        private void UpdateAndCollectWaveBeads(Bounds b, float crestX)
        {
            DropletController primary = _splitSystem != null ? _splitSystem.PrimaryController : null;
            DropletController mirror = _splitSystem != null && _splitSystem.IsSplit ? _splitSystem.MirrorController : null;

            for (int i = 0; i < _beads.Count; i++)
            {
                WaveBead bead = _beads[i];
                if (bead.Collected || bead.Go == null)
                    continue;

                float y = Mathf.Lerp(b.min.y + 0.8f, b.max.y - 0.8f, Mathf.Clamp01(bead.NormalizedY))
                    + Mathf.Sin(Time.time * 6f + bead.WobblePhase) * 0.22f;
                float x = crestX + _direction * bead.LeadOffset;
                Vector2 pos = new Vector2(x, y);
                bead.Go.transform.position = new Vector3(pos.x, pos.y, -0.04f);

                bool scooped = IsDropletTouching(primary, pos) || IsDropletTouching(mirror, pos);
                if (scooped)
                {
                    bead.Collected = true;
                    bead.Go.SetActive(false);

                    if (primary != null)
                        primary.SetMass(primary.CurrentMass + beadMassReward);
                    _contamination?.ApplyNeutralCleanse();

                    CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                    vfx?.PlayWaterSplashDroplets(pos, 6, 1.05f);
                    GlassfallAudioDirector.PlayDropletPop(0.68f, 1.12f);

                    WaveBeadScooped?.Invoke(pos);
                }
            }
        }

        private static bool IsDropletTouching(DropletController droplet, Vector2 point)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return false;

            float pickupR = droplet.CurrentRadius + 0.52f;
            return ((Vector2)droplet.transform.position - point).sqrMagnitude <= pickupR * pickupR;
        }

        private void ClearBeads()
        {
            for (int i = 0; i < _beads.Count; i++)
            {
                if (_beads[i].Go != null)
                    Destroy(_beads[i].Go);
            }
            _beads.Clear();
        }

        private void ApplyPushToDroplet(DropletController droplet, float dt)
        {
            if (droplet == null)
                return;

            float dx = Mathf.Abs(droplet.transform.position.x - _currentX);
            if (dx > bladeBandHalfWidth + droplet.CurrentRadius)
                return;

            Rigidbody2D body = droplet.GetComponent<Rigidbody2D>();
            if (body == null)
                return;

            body.linearVelocity += new Vector2(_direction * playerPushAcceleration * dt, 0f);
        }

        private bool CanRunWiper()
        {
            return _runController != null &&
                   _playableBounds != null &&
                   _runController.Phase == MicroRunPhase.Encounter &&
                   !_runController.IsAwaitingEncounterArrival &&
                   !BossEncounterDirector.IsBossIntroActive &&
                   _runController.CurrentEncounter >= 2;
        }

        private void OnGUI()
        {
            // Glowing wiper blade edge telegraph communicates incoming waves diegetically.
        }

        private void EnsureBladeVisual()
        {
            if (_bladeLine != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _bladeMaterial = new Material(shader) { name = "WindowWiper_BladeMat" };

            _bladeLine = CreateLine("WindowWiperBladeVisual", 2);
            _waveCrestLine = CreateLine("WindowWiperTsunamiCrest", 1);
        }

        private LineRenderer CreateLine(string objName, int order)
        {
            GameObject obj = new GameObject(objName);
            obj.transform.SetParent(transform, false);
            LineRenderer lr = obj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            if (_bladeMaterial != null)
                lr.sharedMaterial = _bladeMaterial;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                lr.sortingLayerName = DropletsSortingLayerName;
                lr.sortingOrder = order;
            }
            else
            {
                lr.sortingOrder = 4 + order;
            }
            lr.enabled = false;
            return lr;
        }

        private void EnsureBeadSprite()
        {
            if (_beadSprite != null)
                return;

            const int s = 32;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - Mathf.Clamp01((d - 0.72f) / 0.22f));
                    float spec = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.3f, 0.35f)) * 4.5f, 2f));
                    float lum = Mathf.Clamp01(0.75f + spec * 0.6f);
                    px[y * s + x] = new Color(lum, lum, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _beadSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }

        private static void DrawLine(LineRenderer lr, float x, float minY, float maxY, float width, Color color)
        {
            if (lr == null)
                return;

            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;
            lr.SetPosition(0, new Vector3(x, minY, -0.05f));
            lr.SetPosition(1, new Vector3(x, maxY, -0.05f));
        }
    }
}
