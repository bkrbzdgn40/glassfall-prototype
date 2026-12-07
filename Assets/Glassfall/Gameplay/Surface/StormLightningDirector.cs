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
        private const int RingSegments = 40;
        private const int MainBoltSegments = 16;
        private const int BranchCount = 4;
        private const int BranchSegments = 6;
        private const float StrikeFlashDuration = 0.44f;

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
        private LineRenderer _innerChargeRing;
        private LineRenderer _boltGlowLine;
        private LineRenderer _boltCoreLine;
        private LineRenderer[] _branchLines;
        private Material _lineMat;

        private bool _stormActive;
        private bool _telegraphing;
        private float _nextStrikeAt;
        private float _telegraphElapsed;
        private float _nextPreSparkTime;
        private float _flashElapsed;
        private bool _flashActive;
        private bool _reFlickerTriggered;
        private float _screenFlashAlpha;
        private Vector2 _strikePos;
        private Texture2D _radialFlashTex;

        public event Action<int> LightningStruckEnemies;

        public float CurrentScreenFlashAlpha => _screenFlashAlpha;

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
            _flashActive = false;
            _flashElapsed = 0f;
            _reFlickerTriggered = false;
            _screenFlashAlpha = 0f;
            _nextStrikeAt = Time.time + strikeIntervalSeconds * 0.65f;
            HideStrikeVisuals();
            HideTelegraphVisuals();
        }

        private void OnDestroy()
        {
            if (_lineMat != null)
                Destroy(_lineMat);
            if (_radialFlashTex != null)
                Destroy(_radialFlashTex);
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused || Time.timeScale <= 0.001f)
                return;

            UpdateActiveStrikeFlash(Time.unscaledDeltaTime);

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
            float flicker = 0.65f + 0.35f * Mathf.Sin(Time.time * Mathf.Lerp(14f, 34f, progress));
            Color outerCol = Color.Lerp(
                new Color(0.45f, 0.72f, 1f, 0.32f),
                new Color(0.85f, 0.98f, 1f, 0.92f * flicker),
                progress);
            DrawTelegraph(_strikePos, progress, outerCol);

            // Crackling static pre-sparks dancing inside the warning zone as charge peaks
            if (progress > 0.25f && Time.time >= _nextPreSparkTime)
            {
                _nextPreSparkTime = Time.time + Mathf.Lerp(0.24f, 0.075f, progress);
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * (strikeRadius * 0.75f);
                CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                    _strikePos + jitter,
                    new Color(0.68f, 0.95f, 1.45f, 1f),
                    2,
                    0.75f);
            }

            if (progress >= 1f)
            {
                ExecuteStrike();
            }
        }

        private void UpdateActiveStrikeFlash(float dt)
        {
            if (!_flashActive)
            {
                _screenFlashAlpha = 0f;
                return;
            }

            _flashElapsed += dt;
            if (_flashElapsed >= StrikeFlashDuration)
            {
                _flashActive = false;
                _screenFlashAlpha = 0f;
                HideStrikeVisuals();
                return;
            }

            // Realistic double-strike lightning envelope:
            // Primary blinding hit (0..0.065s) -> brief dip (0.065..0.115s) -> sharp re-strike flicker (0.115..0.175s) -> ionized afterglow decay
            float e = _flashElapsed;
            float boltIntensity;
            if (e < 0.055f)
            {
                boltIntensity = 1.0f;
                _screenFlashAlpha = Mathf.Lerp(0.46f, 0.30f, e / 0.055f);
            }
            else if (e < 0.110f)
            {
                float u = (e - 0.055f) / 0.055f;
                boltIntensity = Mathf.Lerp(0.55f, 0.22f, u);
                _screenFlashAlpha = Mathf.Lerp(0.18f, 0.06f, u);
            }
            else if (e < 0.185f)
            {
                if (!_reFlickerTriggered)
                {
                    _reFlickerTriggered = true;
                    DrawLightningBolt(_strikePos, secondaryFlicker: true);
                }
                float u = (e - 0.110f) / 0.075f;
                boltIntensity = Mathf.Lerp(0.95f, 0.50f, u);
                _screenFlashAlpha = Mathf.Lerp(0.28f, 0.10f, u);
            }
            else
            {
                float u = Mathf.Clamp01((e - 0.185f) / (StrikeFlashDuration - 0.185f));
                float fade = (1f - u) * (1f - u);
                boltIntensity = fade * 0.55f;
                _screenFlashAlpha = fade * 0.10f;
            }

            if (_boltCoreLine != null)
            {
                _boltCoreLine.enabled = boltIntensity > 0.02f;
                _boltCoreLine.startWidth = Mathf.Lerp(0.03f, 0.19f, boltIntensity);
                _boltCoreLine.endWidth = Mathf.Lerp(0.015f, 0.09f, boltIntensity);
                Color coreCol = new Color(0.95f, 0.99f, 1.0f, Mathf.Clamp01(boltIntensity * 1.15f));
                _boltCoreLine.startColor = coreCol;
                _boltCoreLine.endColor = coreCol;
            }

            if (_boltGlowLine != null)
            {
                _boltGlowLine.enabled = boltIntensity > 0.02f;
                _boltGlowLine.startWidth = Mathf.Lerp(0.18f, 0.92f, boltIntensity);
                _boltGlowLine.endWidth = Mathf.Lerp(0.10f, 0.48f, boltIntensity);
                Color glowCol = Color.Lerp(
                    new Color(0.38f, 0.58f, 1.0f, boltIntensity * 0.45f),
                    new Color(0.65f, 0.92f, 1.0f, boltIntensity * 0.62f),
                    boltIntensity);
                _boltGlowLine.startColor = glowCol;
                _boltGlowLine.endColor = new Color(glowCol.r, glowCol.g, glowCol.b, glowCol.a * 0.6f);
            }

            if (_branchLines != null)
            {
                for (int i = 0; i < _branchLines.Length; i++)
                {
                    LineRenderer br = _branchLines[i];
                    if (br == null)
                        continue;
                    float brAlpha = Mathf.Clamp01(boltIntensity * 0.88f);
                    br.enabled = brAlpha > 0.04f;
                    br.startWidth = Mathf.Lerp(0.015f, 0.085f, boltIntensity);
                    br.endWidth = 0.008f;
                    br.startColor = new Color(0.86f, 0.96f, 1.0f, brAlpha);
                    br.endColor = new Color(0.45f, 0.78f, 1.0f, brAlpha * 0.25f);
                }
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
            _nextPreSparkTime = Time.time + 0.15f;
            GlassfallAudioDirector.PlayLightningTelegraph();
        }

        private void ExecuteStrike()
        {
            _telegraphing = false;
            HideTelegraphVisuals();

            float interval = _runController != null && _runController.IsRunFinalEncounter
                ? strikeIntervalSeconds * 0.72f
                : strikeIntervalSeconds;
            _nextStrikeAt = Time.time + interval;

            // Multi-branch realistic jagged lightning bolt + double-flicker full-screen storm flash
            DrawLightningBolt(_strikePos, secondaryFlicker: false);
            _flashActive = true;
            _flashElapsed = 0f;
            _reFlickerTriggered = false;
            _screenFlashAlpha = 0.46f;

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
                vfx.PlayHitSparks(_strikePos, new Color(0.75f, 0.96f, 1.45f, 1f), 14, 1.25f);
                vfx.PlayWaterSplashDroplets(_strikePos, 10, 1.35f);
                if (hits > 0)
                    vfx.TriggerHitstop(0.032f);
            }

            GlassfallAudioDirector.PlayLightningStrike();
            CameraFeedbackTarget cam = FindAnyObjectByType<CameraFeedbackTarget>();
            cam?.PlayBossShake(0.20f, 0.28f, 44f);
            cam?.PlayCombatImpact(0.95f);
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
            if (_screenFlashAlpha <= 0.004f || PauseMenuOverlay.IsPaused)
                return;

            EnsureRadialFlashTexture();
            Color prev = GUI.color;

            // 1. Brief full-screen atmospheric storm illumination flash (sells the raw power of lightning!)
            GUI.color = new Color(0.84f, 0.94f, 1.0f, Mathf.Clamp01(_screenFlashAlpha));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            // 2. Concentrated electric bloom centered right on the strike impact point
            Camera cam = Camera.main;
            if (cam != null && _radialFlashTex != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(_strikePos.x, _strikePos.y, 0f));
                if (sp.z > 0f)
                {
                    float guiX = sp.x;
                    float guiY = Screen.height - sp.y;
                    float bloomSize = Mathf.Max(Screen.width, Screen.height) * 0.72f;
                    GUI.color = new Color(0.75f, 0.95f, 1.0f, Mathf.Clamp01(_screenFlashAlpha * 1.45f));
                    GUI.DrawTexture(
                        new Rect(guiX - bloomSize * 0.5f, guiY - bloomSize * 0.5f, bloomSize, bloomSize),
                        _radialFlashTex);
                }
            }

            GUI.color = prev;
        }

        private void EnsureVisuals()
        {
            if (_ringLine != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            _lineMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            _ringLine = CreateLine("StormLightningTelegraphRing", RingSegments, loop: true, order: 4);
            _innerChargeRing = CreateLine("StormLightningInnerCharge", RingSegments, loop: true, order: 4);
            _boltGlowLine = CreateLine("StormLightningBolt_Glow", MainBoltSegments, loop: false, order: 9);
            _boltCoreLine = CreateLine("StormLightningBolt_Core", MainBoltSegments, loop: false, order: 11);

            _branchLines = new LineRenderer[BranchCount];
            for (int i = 0; i < BranchCount; i++)
                _branchLines[i] = CreateLine($"StormLightningBranch_{i}", BranchSegments, loop: false, order: 10);
        }

        private LineRenderer CreateLine(string objName, int count, bool loop, int order)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.sharedMaterial = _lineMat;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                lr.sortingLayerName = DropletsSortingLayerName;
                lr.sortingOrder = order;
            }
            else
            {
                lr.sortingOrder = 6 + order;
            }
            lr.enabled = false;
            return lr;
        }

        private void HideTelegraphVisuals()
        {
            if (_ringLine != null)
                _ringLine.enabled = false;
            if (_innerChargeRing != null)
                _innerChargeRing.enabled = false;
        }

        private void HideStrikeVisuals()
        {
            if (_boltGlowLine != null)
                _boltGlowLine.enabled = false;
            if (_boltCoreLine != null)
                _boltCoreLine.enabled = false;
            if (_branchLines != null)
            {
                for (int i = 0; i < _branchLines.Length; i++)
                {
                    if (_branchLines[i] != null)
                        _branchLines[i].enabled = false;
                }
            }
        }

        private void DrawTelegraph(Vector2 center, float progress, Color outerColor)
        {
            if (_ringLine == null)
                return;

            // Crackling organic outer ring (slight electric jitter increases as strike approaches!)
            _ringLine.enabled = true;
            float outerW = Mathf.Lerp(0.04f, 0.11f, progress);
            _ringLine.startWidth = outerW;
            _ringLine.endWidth = outerW;
            _ringLine.startColor = outerColor;
            _ringLine.endColor = outerColor;

            float jitterAmp = Mathf.Lerp(0.015f, 0.085f, progress * progress);
            float t = Time.time * 24f;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                float jag = Mathf.Sin(a * 9f + t) * 0.55f + Mathf.Cos(a * 17f - t * 1.4f) * 0.45f;
                float r = strikeRadius + jag * jitterAmp;
                _ringLine.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r, -0.06f));
            }

            // Contracting inner static charge ring converging toward the exact impact center
            if (_innerChargeRing != null)
            {
                _innerChargeRing.enabled = true;
                float innerR = Mathf.Lerp(strikeRadius * 0.96f, 0.16f, progress * progress);
                float innerW = Mathf.Lerp(0.025f, 0.09f, progress);
                Color innerCol = new Color(0.72f, 0.96f, 1.0f, Mathf.Lerp(0.22f, 0.85f, progress));
                _innerChargeRing.startWidth = innerW;
                _innerChargeRing.endWidth = innerW;
                _innerChargeRing.startColor = innerCol;
                _innerChargeRing.endColor = innerCol;

                for (int i = 0; i < RingSegments; i++)
                {
                    float a = (i / (float)RingSegments) * Mathf.PI * 2f;
                    float jag = Mathf.Sin(a * 11f - t * 1.3f) * jitterAmp * 0.65f;
                    float r = Mathf.Max(0.05f, innerR + jag);
                    _innerChargeRing.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r, -0.06f));
                }
            }
        }

        private void DrawLightningBolt(Vector2 target, bool secondaryFlicker)
        {
            if (_boltCoreLine == null || _boltGlowLine == null || _playableBounds == null)
                return;

            // Angled natural entry from storm sky down to impact point
            float topY = _playableBounds.bounds.max.y + 2.4f;
            float skySkewX = UnityEngine.Random.Range(-1.45f, 1.45f);
            Vector2 start = new Vector2(target.x + skySkewX, topY);

            Vector3[] mainPts = new Vector3[MainBoltSegments];
            float lateralSpread = secondaryFlicker ? 0.52f : 0.78f;
            Vector2 prevDrift = Vector2.zero;

            for (int i = 0; i < MainBoltSegments; i++)
            {
                float u = i / (float)(MainBoltSegments - 1);
                Vector2 basePt = Vector2.Lerp(start, target, u);
                if (i > 0 && i < MainBoltSegments - 1)
                {
                    float envelope = Mathf.Sin(u * Mathf.PI);
                    float stepX = UnityEngine.Random.Range(-lateralSpread, lateralSpread) * envelope;
                    prevDrift.x = Mathf.Lerp(prevDrift.x, stepX, 0.68f);
                    basePt.x += prevDrift.x;
                }
                mainPts[i] = new Vector3(basePt.x, basePt.y, -0.15f);
            }

            _boltCoreLine.enabled = true;
            _boltGlowLine.enabled = true;
            _boltCoreLine.SetPositions(mainPts);
            _boltGlowLine.SetPositions(mainPts);

            // Organic forked sub-branches splitting downward from mid-bolt
            if (_branchLines != null)
            {
                for (int b = 0; b < _branchLines.Length; b++)
                {
                    LineRenderer br = _branchLines[b];
                    if (br == null)
                        continue;

                    int anchorIdx = Mathf.Clamp(3 + b * 3 + UnityEngine.Random.Range(-1, 2), 2, MainBoltSegments - 4);
                    Vector2 origin = mainPts[anchorIdx];
                    float side = (b % 2 == 0 ? 1f : -1f) * UnityEngine.Random.Range(0.7f, 1.25f);
                    float branchLen = UnityEngine.Random.Range(1.35f, 2.85f);
                    Vector2 dir = new Vector2(side, -UnityEngine.Random.Range(1.1f, 1.85f)).normalized;

                    Vector2 cursor = origin;
                    br.enabled = true;
                    br.SetPosition(0, new Vector3(cursor.x, cursor.y, -0.14f));
                    for (int s = 1; s < BranchSegments; s++)
                    {
                        float step = branchLen / (BranchSegments - 1);
                        cursor += dir * step + new Vector2(UnityEngine.Random.Range(-0.28f, 0.28f), UnityEngine.Random.Range(-0.14f, 0.08f));
                        br.SetPosition(s, new Vector3(cursor.x, cursor.y, -0.14f));
                    }
                }
            }
        }

        private void EnsureRadialFlashTexture()
        {
            if (_radialFlashTex != null)
                return;

            const int size = 128;
            _radialFlashTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "StormLightning_RadialBloom",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * a;
                    byte alpha = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            _radialFlashTex.SetPixels32(pixels);
            _radialFlashTex.Apply(false, true);
        }
    }
}
