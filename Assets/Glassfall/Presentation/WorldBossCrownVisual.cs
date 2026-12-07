using Glassfall.Gameplay.Combat;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Displays the custom high-craft 32-bit pixel-art World Boss sprites
    /// (Fog Warden, Neon Sovereign, Storm Apex) with 2-frame Idle/Attack animation,
    /// organic hover/breathing motion, directional lean, hit-flash, ambient aura,
    /// Phase-2 crimson enrage glow, and World-specific special attack visuals
    /// (Frost Nova, Neon Cross-Laser Grid, Storm Targeted Reticle).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldBossCrownVisual : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const string BossRevealShaderName = "Glassfall/BossRevealSprite";
        private const int NovaSegments = 44;
        private const int SweepArcSegments = 26;
        private const int MaxMeteorVisuals = 6;
        private const int MaxHazardVisuals = 6;
        private const int MaxCoverPillarVisuals = 2;
        private const int StaggerStarCount = 3;

        private static readonly int Reveal01Id = Shader.PropertyToID("_Reveal01");
        private static readonly int Silhouette01Id = Shader.PropertyToID("_Silhouette01");
        private static readonly int RoarFlash01Id = Shader.PropertyToID("_RoarFlash01");
        private static readonly int RevealEdgeColorId = Shader.PropertyToID("_RevealEdgeColor");

        private static readonly string[] BossIdlePaths =
        {
            "Bosses/Boss1_FogWarden",
            "Bosses/Boss2_NeonSovereign",
            "Bosses/Boss3_StormApex"
        };

        private static readonly string[] BossAttackPaths =
        {
            "Bosses/Boss1_FogWarden_Attack",
            "Bosses/Boss2_NeonSovereign_Attack",
            "Bosses/Boss3_StormApex_Attack"
        };

        private static Sprite _cachedAuraSprite;

        private ArcHunter _hunter;
        private GameObject _bossVisualRoot;
        private SpriteRenderer _bossSpriteRenderer;
        private SpriteRenderer _auraRenderer;
        private SpriteRenderer _groundShadowRenderer;
        private LineRenderer _novaRing;
        private LineRenderer _specialLineA;
        private LineRenderer _specialLineB;
        private LineRenderer _targetReticle;
        private LineRenderer _timingInnerRing;
        private LineRenderer _safeZoneRing;
        private LineRenderer _slamRailLeft;
        private LineRenderer _slamRailRight;
        private LineRenderer _sweepArcLine;
        private LineRenderer _coreWeakPointRing;
        private LineRenderer[] _meteorOuterRings;
        private LineRenderer[] _meteorInnerRings;
        private SpriteRenderer[] _meteorShadows;
        private LineRenderer[] _coverPillarRings;
        private SpriteRenderer[] _coverPillarFills;
        private LineRenderer[] _hazardPatchRings;
        private LineRenderer _coreBeamOuter;
        private LineRenderer _coreBeamInner;
        private SpriteRenderer _dyingCoreOrbRenderer;
        private SpriteRenderer _bodyPartFlareRenderer;
        private SpriteRenderer[] _staggerOrbitStars;
        private Material _unlitMat;
        private Material _revealMat;
        private bool _hasRevealShader;

        private Sprite _idleSprite;
        private Sprite _attackSprite;
        private int _loadedBossIndex = -1;
        private float _lastHealth01 = 1f;
        private float _hitFlashRemaining;
        private Vector3 _lastPosition;
        private float _leanAngle;
        private float _footstepBounceRemaining;
        private float _footstepBounceStrength;

        // Intro visual override driven by BossEncounterDirector (preserves untouched pixel-art sprites!)
        private bool _introOverrideActive;
        private float _introReveal01 = 1f;
        private float _introSilhouette01;
        private float _introRoarFlash01;
        private float _introScaleMultiplier = 1f;
        private bool _introForceAttackPose;
        private Vector2 _introShakeOffset;

        public void SetIntroVisualOverride(
            bool active,
            float reveal01,
            float silhouette01,
            float roarFlash01,
            float scaleMultiplier,
            bool forceAttackPose,
            Vector2 shakeOffset)
        {
            _introOverrideActive = active;
            _introReveal01 = Mathf.Clamp01(reveal01);
            _introSilhouette01 = Mathf.Clamp01(silhouette01);
            _introRoarFlash01 = Mathf.Clamp01(roarFlash01);
            _introScaleMultiplier = Mathf.Clamp(scaleMultiplier, 0.25f, 2.0f);
            _introForceAttackPose = forceAttackPose;
            _introShakeOffset = shakeOffset;
        }

        public void TriggerFootstepBounce(float strength01 = 0.8f)
        {
            _footstepBounceRemaining = 0.20f;
            _footstepBounceStrength = Mathf.Clamp01(strength01);
        }

        private void Awake()
        {
            _hunter = GetComponent<ArcHunter>();
            _lastPosition = transform.position;
            BuildRig();
        }

        private void OnDestroy()
        {
            if (_unlitMat != null)
                Destroy(_unlitMat);
            if (_revealMat != null)
                Destroy(_revealMat);
        }

        private void LateUpdate()
        {
            if (_hunter == null)
                _hunter = GetComponent<ArcHunter>();

            bool show = _hunter != null &&
                        _hunter.IsWorldBoss &&
                        !_hunter.IsDefeated &&
                        _hunter.gameObject.activeInHierarchy;

            if (_bossVisualRoot != null && _bossVisualRoot.activeSelf != show)
                _bossVisualRoot.SetActive(show);

            if (!show)
            {
                HideSpecialLines();
                _lastHealth01 = 1f;
                return;
            }

            int worldIdx = Mathf.Clamp(_hunter.BossWorldIndex, 0, BossIdlePaths.Length - 1);
            if (_loadedBossIndex != worldIdx)
            {
                _loadedBossIndex = worldIdx;
                // Always load full normalized Texture2D sprites (fixes multi-slice Boss 2 bug permanently!)
                _idleSprite = PixelEnemySpriteVisual.LoadNormalizedSprite(BossIdlePaths[worldIdx]);
                _attackSprite = PixelEnemySpriteVisual.LoadNormalizedSprite(BossAttackPaths[worldIdx]);
            }

            float dt = Time.deltaTime;
            float currentHp01 = _hunter.Health01;
            if (currentHp01 < _lastHealth01 - 0.001f)
                _hitFlashRemaining = 0.10f;
            _lastHealth01 = currentHp01;

            if (_hitFlashRemaining > 0f)
                _hitFlashRemaining = Mathf.Max(0f, _hitFlashRemaining - dt);
            if (_footstepBounceRemaining > 0f)
                _footstepBounceRemaining = Mathf.Max(0f, _footstepBounceRemaining - Time.unscaledDeltaTime);

            bool enraged = _hunter.IsPhase2Enraged;
            BossFightState bossState = _hunter.BossState;
            float state01 = _hunter.BossState01;
            bool isWindingUp = bossState == BossFightState.Windup;
            bool isExecuting = bossState == BossFightState.Execute;
            bool isPunish = bossState == BossFightState.PunishWindow;
            bool isStaggered = bossState == BossFightState.Staggered;
            bool isPhaseTrans = bossState == BossFightState.PhaseTransition;
            bool isCoreBeam = bossState == BossFightState.CoreBeam;
            bool isDesperation = bossState == BossFightState.DesperationCharge;
            bool isDying = bossState == BossFightState.Dying;
            bool telegraphing = isWindingUp || isExecuting || isCoreBeam || isDesperation || _hunter.BossLaserFireFlash01 > 0.01f;

            // 2-Frame Boss Animation: switch to dramatic Attack/Wing-Flare sprite during attacks, Phase 2 crack-open, beam, desperation, or roar!
            bool showAttackFrame = _attackSprite != null &&
                (_introOverrideActive
                    ? _introForceAttackPose
                    : (!isPunish && !isStaggered && ((isWindingUp && state01 >= 0.45f) || isExecuting || isPhaseTrans || isCoreBeam || isDesperation || isDying || _hunter.BossLaserFireFlash01 > 0.01f || (enraged && Mathf.Sin(Time.time * 5.2f) > 0.45f))));
            if (_bossSpriteRenderer != null)
                _bossSpriteRenderer.sprite = showAttackFrame ? _attackSprite : _idleSprite;

            // Organic hover bob + subtle squash/stretch breathing + heavy footstep squash + Step 2/8/10/Finale poses
            float hoverSpeed = isStaggered ? 1.4f : isPunish ? 1.8f : (enraged ? 4.8f : 2.6f);
            float bobY = _introOverrideActive
                ? 0f
                : (isDying
                    ? -0.20f * _hunter.BossDeathCrumble01
                    : isPhaseTrans
                        ? 0.22f * Mathf.Sin(state01 * Mathf.PI)
                        : isStaggered
                            ? -0.24f + Mathf.Sin(Time.time * 9f) * 0.025f
                            : isPunish
                                ? -0.13f + Mathf.Sin(Time.time * 2.2f) * 0.03f
                                : Mathf.Sin(Time.time * hoverSpeed) * (enraged ? 0.11f : 0.075f));
            float breath = Mathf.Sin(Time.unscaledTime * (hoverSpeed * 1.15f)) * (enraged ? 0.06f : 0.035f);

            // Step 2: Readable wind-up anticipation recoil + Finale shake during PhaseTransition / Desperation / Dying
            Vector2 anticipationOffset = Vector2.zero;
            float anticipationTilt = 0f;
            float anticipationScaleX = 1f;
            float anticipationScaleY = 1f;
            if (!_introOverrideActive && isDying)
            {
                float vib = (1f - _hunter.BossDeathCrumble01) * 0.14f;
                anticipationOffset = new Vector2(
                    Mathf.Sin(Time.unscaledTime * 84f) * vib,
                    Mathf.Cos(Time.unscaledTime * 96f) * vib);
                anticipationTilt = -12f * _hunter.BossDeathCrumble01;
            }
            else if (!_introOverrideActive && isPhaseTrans)
            {
                float vib = 0.10f * Mathf.Sin(state01 * Mathf.PI);
                anticipationOffset = new Vector2(
                    Mathf.Sin(Time.time * 72f) * vib,
                    Mathf.Cos(Time.time * 82f) * vib);
                float swell = 1f + 0.14f * Mathf.Sin(state01 * Mathf.PI);
                anticipationScaleX = swell;
                anticipationScaleY = swell;
            }
            else if (!_introOverrideActive && isDesperation)
            {
                float vib = 0.07f * state01;
                anticipationOffset = new Vector2(Mathf.Sin(Time.time * 66f) * vib, Mathf.Cos(Time.time * 74f) * vib);
                float swell = 1f + 0.10f * state01 + 0.04f * Mathf.Sin(Time.time * 20f);
                anticipationScaleX = swell;
                anticipationScaleY = swell;
            }
            else if (!_introOverrideActive && isWindingUp)
            {
                BossMoveKind moveKind = _hunter.CurrentBossMove.Kind;
                float ease = state01 * state01;
                if (moveKind == BossMoveKind.Slam)
                {
                    Vector2 dir = _hunter.CommittedAttackDirection.sqrMagnitude > 0.001f
                        ? _hunter.CommittedAttackDirection.normalized
                        : Vector2.down;
                    anticipationOffset = -dir * (0.28f * ease);
                    anticipationScaleX = 1f + 0.08f * ease;
                    anticipationScaleY = 1f - 0.06f * ease;
                }
                else if (moveKind == BossMoveKind.Throw)
                {
                    anticipationOffset = new Vector2(0f, 0.20f * ease);
                    anticipationScaleX = 1f - 0.05f * ease;
                    anticipationScaleY = 1f + 0.09f * ease;
                }
                else
                {
                    anticipationTilt = -16f * ease;
                    anticipationScaleX = 1f + 0.07f * ease;
                    anticipationScaleY = 1f + 0.04f * ease;
                }
            }
            else if (!_introOverrideActive && isStaggered)
            {
                anticipationTilt = -15f + Mathf.Sin(Time.time * 14f) * 2.5f;
                anticipationScaleX = 1.06f;
                anticipationScaleY = 0.90f;
            }
            else if (!_introOverrideActive && isPunish)
            {
                anticipationTilt = -6f;
                anticipationScaleX = 1.03f;
                anticipationScaleY = 0.95f;
            }

            float stompSquash = 0f;
            if (_footstepBounceRemaining > 0f)
            {
                float u = 1f - (_footstepBounceRemaining / 0.20f);
                stompSquash = Mathf.Sin(u * Mathf.PI) * 0.13f * _footstepBounceStrength;
            }

            // Smooth banking/tilt into movement velocity
            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            float targetLean = _introOverrideActive ? 0f : Mathf.Clamp(-delta.x * 160f, -14f, 14f) + anticipationTilt;
            _leanAngle = Mathf.Lerp(_leanAngle, targetLean, Mathf.Clamp01(dt * 9f));

            // Stage 7 (SCALE): imposing heroic boss world size next to the small player droplet
            float parentScale = Mathf.Max(0.25f, transform.localScale.x);
            float baseHeroicSize = enraged ? 3.05f : 2.82f;
            float desiredWorldSize = (baseHeroicSize * (_introOverrideActive ? _introScaleMultiplier : 1f)) / parentScale;

            Vector2 shakeOffset = _introOverrideActive ? _introShakeOffset : anticipationOffset;
            if (_bossVisualRoot != null)
            {
                _bossVisualRoot.transform.localPosition = new Vector3(
                    shakeOffset.x / parentScale,
                    (bobY + shakeOffset.y) / parentScale,
                    -0.06f);
                _bossVisualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, _leanAngle);
                _bossVisualRoot.transform.localScale = new Vector3(
                    desiredWorldSize * (1f + breath + stompSquash) * anticipationScaleX,
                    desiredWorldSize * (1f - breath * 0.8f - stompSquash * 0.75f) * anticipationScaleY,
                    1f);
            }

            // Part 3 Step 9 & 10: Drive shader reveal downward during Piece-by-Piece Death!
            float revealVis = _introOverrideActive
                ? _introReveal01
                : (isDying ? Mathf.Clamp01(1f - _hunter.BossDeathCrumble01) : 1f);
            float deathFlash01 = isDying
                ? (_hunter.BossDeathElapsed < BossFairFightRules.FinalHitSlowMoDuration + BossFairFightRules.FinalHitFreezeDuration
                    ? 1f
                    : (1f - _hunter.BossDeathCrumble01) * 0.55f)
                : (isPhaseTrans ? Mathf.Sin(state01 * Mathf.PI) * 0.72f : 0f);
            Color edgeCol = isDying || isPhaseTrans
                ? new Color(1f, 0.88f, 0.36f, 1f)
                : (worldIdx == 0
                    ? new Color(0.55f, 0.95f, 1f, 1f)
                    : worldIdx == 1
                        ? new Color(1f, 0.35f, 0.92f, 1f)
                        : new Color(0.62f, 0.88f, 1f, 1f));

            if (_hasRevealShader && _revealMat != null)
            {
                _revealMat.SetFloat(Reveal01Id, revealVis);
                _revealMat.SetFloat(Silhouette01Id, _introOverrideActive ? _introSilhouette01 : 0f);
                _revealMat.SetFloat(RoarFlash01Id, _introOverrideActive ? _introRoarFlash01 : deathFlash01);
                _revealMat.SetColor(RevealEdgeColorId, edgeCol);
            }

            if (_bossSpriteRenderer != null)
            {
                _bossSpriteRenderer.enabled = revealVis > 0.004f;
                Color baseTint = Color.white;
                if (isStaggered)
                {
                    float stunPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
                    baseTint = Color.Lerp(new Color(0.86f, 0.84f, 0.78f, 1f), new Color(1.18f, 1.06f, 0.72f, 1f), stunPulse * 0.55f);
                }
                else if (isPunish)
                {
                    baseTint = new Color(0.92f, 0.96f, 1f, 1f);
                }
                else if (enraged)
                {
                    float ragePulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                    baseTint = Color.Lerp(new Color(1f, 0.80f, 0.82f, 1f), new Color(1f, 0.50f, 0.58f, 1f), ragePulse * 0.65f);
                }
                else if (telegraphing)
                {
                    baseTint = new Color(1.12f, 1.04f, 0.90f, 1f);
                }

                if (_hitFlashRemaining > 0f)
                {
                    Color flashCol = _hunter.LastBossHitZone == BossHitZone.Armor
                        ? new Color(1.12f, 1.12f, 1.18f, 1f)
                        : new Color(1.75f, 1.52f, 0.82f, 1f);
                    baseTint = Color.Lerp(baseTint, flashCol, _hitFlashRemaining / 0.10f);
                }

                if (!_hasRevealShader && _introOverrideActive)
                {
                    baseTint = Color.Lerp(baseTint, new Color(0.10f, 0.14f, 0.22f, 1f), _introSilhouette01);
                    baseTint.a *= revealVis;
                }

                _bossSpriteRenderer.color = baseTint;
            }

            if (_groundShadowRenderer != null)
            {
                _groundShadowRenderer.enabled = revealVis > 0.02f;
                _groundShadowRenderer.color = new Color(0.01f, 0.02f, 0.05f, 0.52f * revealVis);
                float shadowScale = 1.24f + stompSquash * 0.9f;
                _groundShadowRenderer.transform.localScale = new Vector3(shadowScale, shadowScale * 0.42f, 1f);
            }

            if (_auraRenderer != null)
            {
                Color auraCol = worldIdx == 0
                    ? new Color(0.50f, 0.92f, 1f, 0.34f)
                    : worldIdx == 1
                        ? new Color(1f, 0.28f, 0.88f, 0.38f)
                        : new Color(0.45f, 0.75f, 1f, 0.42f);
                if (enraged)
                    auraCol = new Color(1f, 0.22f, 0.36f, 0.48f + 0.14f * Mathf.Sin(Time.time * 11f));
                auraCol.a *= revealVis;
                if (_introOverrideActive && _introRoarFlash01 > 0.01f)
                    auraCol = Color.Lerp(auraCol, new Color(1f, 0.96f, 0.90f, 0.78f), _introRoarFlash01 * 0.7f);
                _auraRenderer.color = auraCol;
                float auraScale = 1.62f + Mathf.Sin(Time.unscaledTime * 3.5f) * 0.10f + (_introOverrideActive ? _introRoarFlash01 * 0.45f : 0f);
                _auraRenderer.transform.localScale = new Vector3(auraScale, auraScale, 1f);
            }

            RenderBossSpecialVisuals(worldIdx);
        }

        private void RenderBossSpecialVisuals(int worldIdx)
        {
            HideSpecialLines();
            if (_introOverrideActive || _hunter.IsBossIntroLocked)
                return;

            Vector3 center = transform.position;
            BossAnatomyLayout layout = BossFairFightRules.GetAnatomyLayout(worldIdx);
            BossFightState state = _hunter.BossState;
            BossMoveSpec move = _hunter.CurrentBossMove;
            float state01 = _hunter.BossState01;

            // Part 3 Step 2 & 3: Always render solid Cover Pillars once the Arena breaks!
            RenderCoverPillars(layout);

            // Part 3 Step 5: Always render lingering Phase 2 hazard patches!
            RenderHazardPatches(layout);

            // Part 3 Step 10: Dying Core Orb ("and the core goes out last!")
            if (state == BossFightState.Dying)
            {
                RenderDyingCoreOrb(layout);
                return;
            }

            // Step 9 (Part 2): Always display subtle Weak-Point Core Reticle over the boss's chest core!
            RenderCoreWeakPointReticle(layout, state);

            // Step 10 (Part 2): Orbiting golden stun stars when Staggered!
            RenderStaggerOrbitStars(center, state == BossFightState.Staggered);

            // Part 3 Step 2: Phase Transition crack-open flare!
            if (state == BossFightState.PhaseTransition)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
                DrawCircle(_novaRing, center, Mathf.Lerp(1.2f, 2.9f, state01), 0.14f, new Color(1f, 0.72f, 0.24f, 0.88f * (1f - state01 * 0.3f)));
                DrawCircle(_safeZoneRing, center, 1.45f + pulse * 0.25f, 0.09f, new Color(1f, 0.94f, 0.78f, 0.85f));
                return;
            }

            // Part 3 Step 3: Sweeping Core Beam (blocked cleanly by Cover Pillars!)
            if (state == BossFightState.CoreBeam)
            {
                RenderCoreBeamVisual(layout);
                return;
            }

            // Part 3 Step 6: Desperation Low-Health Mega-Charge ("Hit the core before it blows!")
            if (state == BossFightState.DesperationCharge)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                Color redWarn = new Color(1f, 0.22f, 0.24f, Mathf.Lerp(0.45f, 0.98f, state01));
                DrawCircle(_novaRing, center, 6.2f, Mathf.Lerp(0.08f, 0.18f, state01), redWarn);
                DrawCircle(_timingInnerRing, center, Mathf.Lerp(0.95f, 6.2f, state01), 0.10f, new Color(1f, 0.78f, 0.24f, 0.88f));
                DrawCircle(_safeZoneRing, _hunter.BossCoreWorldPosition, 1.05f + pulse * 0.15f, 0.10f, new Color(1f, 0.94f, 0.36f, 0.96f));
                return;
            }

            // Step 1 & 2: Glowing Body-Part Tell Flare on the attacking limb/crown/core during Windup!
            RenderBodyPartTellFlare(center, layout, move, state, state01);

            // Step 8: Punish Window golden-cyan vulnerability ring ("It's stuck! Your turn!")
            if (state == BossFightState.PunishWindow)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                Color punishCol = Color.Lerp(layout.SafeZoneColor, new Color(1f, 0.86f, 0.28f, 1f), pulse);
                punishCol.a = 0.78f;
                DrawCircle(_safeZoneRing, center, 1.58f + pulse * 0.10f, 0.09f, punishCol);
                return;
            }

            if (state == BossFightState.Staggered)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
                Color stagCol = new Color(1f, 0.86f, 0.24f, 0.72f + pulse * 0.22f);
                DrawCircle(_safeZoneRing, center, 1.72f, 0.11f, stagCol);
                return;
            }

            if (state != BossFightState.Windup && state != BossFightState.Execute)
                return;

            // Step 3 & 5: Explicit Ground Danger Zones per Move Kind!
            if (move.Kind == BossMoveKind.Slam)
            {
                RenderSlamWarning(move, state, state01, layout);
            }
            else if (move.Kind == BossMoveKind.Throw)
            {
                RenderMeteorWarnings(layout);
            }
            else if (move.Kind == BossMoveKind.Sweep)
            {
                RenderSweepWarning(center, move, state, state01, layout);
            }
        }

        private void RenderCoreWeakPointReticle(BossAnatomyLayout layout, BossFightState state)
        {
            if (_coreWeakPointRing == null)
                return;

            Vector2 corePos = _hunter.BossCoreWorldPosition;
            bool exposed = state == BossFightState.PunishWindow || state == BossFightState.Staggered;
            bool recentCrit = (Time.time - _hunter.LastBossHitTime) < 0.24f && _hunter.LastBossHitZone != BossHitZone.Armor;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (exposed ? 11f : 4.5f));
            float radius = exposed
                ? BossFairFightRules.CoreExposedPunishRadius * (0.94f + pulse * 0.08f)
                : BossFairFightRules.CoreWeakPointRadius * (0.92f + pulse * 0.08f);

            Color col = recentCrit
                ? new Color(1f, 0.95f, 0.45f, 0.96f)
                : exposed
                    ? Color.Lerp(layout.CoreGlowColor, new Color(1f, 0.94f, 0.42f, 1f), pulse)
                    : new Color(layout.CoreGlowColor.r, layout.CoreGlowColor.g, layout.CoreGlowColor.b, 0.46f + pulse * 0.18f);

            float width = recentCrit ? 0.095f : (exposed ? 0.075f : 0.042f);
            DrawCircle(_coreWeakPointRing, corePos, radius, width, col);
        }

        private void RenderBodyPartTellFlare(
            Vector3 bossCenter,
            BossAnatomyLayout layout,
            BossMoveSpec move,
            BossFightState state,
            float state01)
        {
            if (_bodyPartFlareRenderer == null)
                return;

            bool active = state == BossFightState.Windup;
            _bodyPartFlareRenderer.enabled = active;
            if (!active)
                return;

            Vector2 localAnchor = move.SourceBodyPart == BossBodyPart.Core
                ? layout.CoreLocalOffset
                : move.SourceBodyPart == BossBodyPart.CrownOrTendrils
                    ? layout.CrownLocalOffset
                    : layout.LimbLocalOffset * (_hunter.CommittedAttackDirection.x < 0f ? new Vector2(-1f, 1f) : Vector2.one);

            _bodyPartFlareRenderer.transform.position = new Vector3(
                bossCenter.x + localAnchor.x,
                bossCenter.y + localAnchor.y,
                -0.12f);

            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 22f);
            float scale = Mathf.Lerp(0.65f, 1.55f, state01) * pulse;
            _bodyPartFlareRenderer.transform.localScale = new Vector3(scale, scale, 1f);
            Color c = Color.Lerp(layout.CoreGlowColor, Color.white, state01 * 0.55f);
            c.a = Mathf.Lerp(0.35f, 0.92f, state01);
            _bodyPartFlareRenderer.color = c;
        }

        private void RenderStaggerOrbitStars(Vector3 bossCenter, bool staggered)
        {
            if (_staggerOrbitStars == null)
                return;

            for (int i = 0; i < _staggerOrbitStars.Length; i++)
            {
                SpriteRenderer sr = _staggerOrbitStars[i];
                if (sr == null) continue;
                sr.enabled = staggered;
                if (!staggered) continue;

                float a = Time.time * 4.2f + (i * Mathf.PI * 2f / _staggerOrbitStars.Length);
                Vector3 pos = new Vector3(
                    bossCenter.x + Mathf.Cos(a) * 0.92f,
                    bossCenter.y + 0.92f + Mathf.Sin(a) * 0.32f,
                    -0.14f);
                sr.transform.position = pos;
                float s = 0.34f + 0.08f * Mathf.Sin(Time.time * 12f + i);
                sr.transform.localScale = new Vector3(s, s, 1f);
                sr.color = new Color(1f, 0.90f, 0.32f, 0.95f);
            }
        }

        private void RenderSlamWarning(BossMoveSpec move, BossFightState state, float state01, BossAnatomyLayout layout)
        {
            Vector2 origin = _hunter.BossSlamOrigin;
            Vector2 dest = _hunter.BossSlamDestination;
            Vector2 seg = dest - origin;
            Vector2 dir = seg.sqrMagnitude > 0.001f ? seg.normalized : Vector2.down;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float halfW = move.VisualRadiusOrWidth * 0.72f;

            float alpha = state == BossFightState.Windup
                ? Mathf.Lerp(0.38f, 0.94f, state01)
                : Mathf.Lerp(0.92f, 0.15f, state01);
            // Part 3 Step 5: Delayed Slam hold flashes bright white-gold during the tricky wait beat!
            Color danger = _hunter.IsBossDelayedSlamHold
                ? Color.Lerp(layout.TelegraphDangerColor, new Color(1f, 0.95f, 0.45f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 28f))
                : layout.TelegraphDangerColor;
            danger.a = alpha;

            DrawLineSegment(_slamRailLeft, origin + perp * halfW, dest + perp * halfW, 0.075f, danger);
            DrawLineSegment(_slamRailRight, origin - perp * halfW, dest - perp * halfW, 0.075f, danger);

            // Endpoint landing red circle + converging inner timing ring ("a red circle, then the rock")
            float landR = move.VisualRadiusOrWidth * 1.15f;
            DrawCircle(_novaRing, dest, landR, 0.095f, danger);

            if (state == BossFightState.Windup)
            {
                Color fillCol = new Color(1f, 0.78f, 0.28f, Mathf.Lerp(0.28f, 0.92f, state01));
                DrawCircle(_timingInnerRing, dest, Mathf.Lerp(0.18f, landR, state01), 0.06f, fillCol);
            }
        }

        private void RenderMeteorWarnings(BossAnatomyLayout layout)
        {
            int count = Mathf.Min(_hunter.ActiveMeteorCount, MaxMeteorVisuals);
            for (int i = 0; i < count; i++)
            {
                BossMeteorStrike m = _hunter.GetActiveMeteor(i);
                if (m.Detonated || !m.IsStarted)
                    continue;

                float p = m.Progress01;
                Color redRing = layout.TelegraphDangerColor;
                redRing.a = Mathf.Lerp(0.45f, 0.98f, p);
                DrawCircle(_meteorOuterRings[i], m.TargetPos, m.VisualRadius, Mathf.Lerp(0.06f, 0.12f, p), redRing);

                Color timingCol = new Color(1f, 0.82f, 0.30f, Mathf.Lerp(0.26f, 0.92f, p));
                DrawCircle(_meteorInnerRings[i], m.TargetPos, Mathf.Lerp(0.14f, m.VisualRadius, p), 0.055f, timingCol);

                // Step 5: "Shadows grow... then the meteors."
                if (_meteorShadows[i] != null)
                {
                    float parentScale = Mathf.Max(0.25f, transform.localScale.x);
                    _meteorShadows[i].enabled = true;
                    _meteorShadows[i].transform.position = new Vector3(m.TargetPos.x, m.TargetPos.y, -0.02f);
                    float shadowSize = Mathf.Lerp(0.35f, m.VisualRadius * 2.0f, p) / parentScale;
                    _meteorShadows[i].transform.localScale = new Vector3(shadowSize, shadowSize * 0.78f, 1f);
                    _meteorShadows[i].color = new Color(0.04f, 0.02f, 0.06f, Mathf.Lerp(0.18f, 0.68f, p));
                }
            }
        }

        private void RenderSweepWarning(
            Vector3 center,
            BossMoveSpec move,
            BossFightState state,
            float state01,
            BossAnatomyLayout layout)
        {
            if (move.UsesCrossLaser)
            {
                float laserFlash = _hunter.BossLaserFireFlash01;
                if (laserFlash > 0.01f || state == BossFightState.Execute)
                {
                    float w = Mathf.Lerp(0.14f, 0.78f, Mathf.Max(laserFlash, 1f - state01));
                    DrawCrossBeam(center, _hunter.BossLaserAngleRad, 16f, w, new Color(1f, 0.24f, 0.92f, 0.95f), new Color(0.24f, 0.98f, 1f, 0.95f));
                }
                else
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 18f);
                    float w = Mathf.Lerp(0.04f, 0.15f, state01);
                    Color cA = new Color(1f, 0.26f, 0.48f, Mathf.Lerp(0.35f, 0.95f, state01) * pulse);
                    Color cB = new Color(1f, 0.34f, 0.88f, Mathf.Lerp(0.35f, 0.95f, state01) * pulse);
                    DrawCrossBeam(center, _hunter.BossLaserAngleRad, 15f, w, cA, cB);
                }
                return;
            }

            if (move.UsesHollowRing)
            {
                // World 3 Storm Singularity Ring: RED outer danger ring + CYAN safe inner eye!
                float outerR = move.VisualRange;
                float safeInnerR = move.VisualRadiusOrWidth;
                float alpha = state == BossFightState.Windup ? Mathf.Lerp(0.45f, 0.98f, state01) : Mathf.Lerp(0.95f, 0.15f, state01);
                Color danger = layout.TelegraphDangerColor;
                danger.a = alpha;
                Color safeCol = layout.SafeZoneColor;
                safeCol.a = alpha;

                DrawCircle(_novaRing, center, outerR, 0.11f, danger);
                DrawCircle(_safeZoneRing, center, safeInnerR, 0.09f, safeCol);
                if (state == BossFightState.Windup)
                {
                    DrawCircle(_timingInnerRing, center, Mathf.Lerp(safeInnerR, outerR, state01), 0.06f, new Color(1f, 0.78f, 0.30f, alpha * 0.85f));
                }
                return;
            }

            // World 1 Fog Warden Crescent Arc Sweep!
            if (_sweepArcLine != null)
            {
                float r = move.VisualRange;
                float centerRad = _hunter.BossSweepAngleRad;
                float halfRad = (move.SweepArcDegrees * 0.5f) * Mathf.Deg2Rad;
                float alpha = state == BossFightState.Windup
                    ? Mathf.Lerp(0.42f, 0.96f, state01)
                    : Mathf.Lerp(0.95f, 0.15f, state01);
                Color col = state == BossFightState.Execute
                    ? new Color(0.75f, 0.98f, 1f, alpha)
                    : new Color(layout.TelegraphDangerColor.r, layout.TelegraphDangerColor.g, layout.TelegraphDangerColor.b, alpha);

                _sweepArcLine.enabled = true;
                _sweepArcLine.startWidth = state == BossFightState.Execute ? 0.16f : Mathf.Lerp(0.06f, 0.13f, state01);
                _sweepArcLine.endWidth = _sweepArcLine.startWidth;
                _sweepArcLine.startColor = col;
                _sweepArcLine.endColor = col;

                // Point 0 = center, points 1..SweepArcSegments-2 = arc rim, last point = center
                int count = _sweepArcLine.positionCount;
                _sweepArcLine.SetPosition(0, new Vector3(center.x, center.y, -0.05f));
                int arcSteps = count - 2;
                for (int i = 0; i < arcSteps; i++)
                {
                    float u = i / (float)Mathf.Max(1, arcSteps - 1);
                    float a = Mathf.Lerp(centerRad - halfRad, centerRad + halfRad, u);
                    _sweepArcLine.SetPosition(i + 1, new Vector3(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r, -0.05f));
                }
                _sweepArcLine.SetPosition(count - 1, new Vector3(center.x, center.y, -0.05f));

                if (state == BossFightState.Windup)
                {
                    float sweepProgressR = Mathf.Lerp(0.55f, r, state01);
                    Vector2 leadDir = new Vector2(Mathf.Cos(centerRad), Mathf.Sin(centerRad));
                    DrawLineSegment(_slamRailLeft, center, (Vector2)center + leadDir * sweepProgressR, 0.08f, new Color(1f, 0.85f, 0.32f, alpha));
                }
            }
        }

        private void DrawCrossBeam(Vector3 center, float angleRad, float halfLength, float width, Color colA, Color colB)
        {
            Vector3 dA = new Vector3(Mathf.Cos(angleRad), Mathf.Sin(angleRad), 0f) * halfLength;
            Vector3 dB = new Vector3(-Mathf.Sin(angleRad), Mathf.Cos(angleRad), 0f) * halfLength;
            DrawLineSegment(_specialLineA, center - dA, center + dA, width, colA);
            DrawLineSegment(_specialLineB, center - dB, center + dB, width, colB);
        }

        private void HideSpecialLines()
        {
            if (_novaRing != null) _novaRing.enabled = false;
            if (_specialLineA != null) _specialLineA.enabled = false;
            if (_specialLineB != null) _specialLineB.enabled = false;
            if (_targetReticle != null) _targetReticle.enabled = false;
            if (_timingInnerRing != null) _timingInnerRing.enabled = false;
            if (_safeZoneRing != null) _safeZoneRing.enabled = false;
            if (_slamRailLeft != null) _slamRailLeft.enabled = false;
            if (_slamRailRight != null) _slamRailRight.enabled = false;
            if (_sweepArcLine != null) _sweepArcLine.enabled = false;
            if (_coreWeakPointRing != null) _coreWeakPointRing.enabled = false;
            if (_bodyPartFlareRenderer != null) _bodyPartFlareRenderer.enabled = false;
            if (_meteorOuterRings != null)
            {
                for (int i = 0; i < _meteorOuterRings.Length; i++)
                {
                    if (_meteorOuterRings[i] != null) _meteorOuterRings[i].enabled = false;
                    if (_meteorInnerRings != null && _meteorInnerRings[i] != null) _meteorInnerRings[i].enabled = false;
                    if (_meteorShadows != null && _meteorShadows[i] != null) _meteorShadows[i].enabled = false;
                }
            }
            if (_staggerOrbitStars != null)
            {
                for (int i = 0; i < _staggerOrbitStars.Length; i++)
                {
                    if (_staggerOrbitStars[i] != null) _staggerOrbitStars[i].enabled = false;
                }
            }
            if (_coverPillarRings != null)
            {
                for (int i = 0; i < _coverPillarRings.Length; i++)
                {
                    if (_coverPillarRings[i] != null) _coverPillarRings[i].enabled = false;
                    if (_coverPillarFills != null && _coverPillarFills[i] != null) _coverPillarFills[i].enabled = false;
                }
            }
            if (_hazardPatchRings != null)
            {
                for (int i = 0; i < _hazardPatchRings.Length; i++)
                {
                    if (_hazardPatchRings[i] != null) _hazardPatchRings[i].enabled = false;
                }
            }
            if (_coreBeamOuter != null) _coreBeamOuter.enabled = false;
            if (_coreBeamInner != null) _coreBeamInner.enabled = false;
            if (_dyingCoreOrbRenderer != null) _dyingCoreOrbRenderer.enabled = false;
        }

        private void RenderCoverPillars(BossAnatomyLayout layout)
        {
            if (_coverPillarRings == null)
                return;

            int count = Mathf.Min(_hunter.CoverPillarCount, MaxCoverPillarVisuals);
            float parentScale = Mathf.Max(0.25f, transform.localScale.x);

            for (int i = 0; i < count; i++)
            {
                BossCoverPillar p = _hunter.GetCoverPillar(i);
                LineRenderer ring = _coverPillarRings[i];
                if (ring != null)
                {
                    ring.enabled = true;
                    // Distinct emerald-gold safe cover rim so shelter pillars read immediately against crimson danger!
                    bool beamThreat = _hunter.BossState == BossFightState.CoreBeam;
                    float pulse = beamThreat ? 0.5f + 0.5f * Mathf.Sin(Time.time * 12f) : 0f;
                    Color rim = Color.Lerp(new Color(0.26f, 0.96f, 0.72f, 0.95f), new Color(1f, 0.92f, 0.48f, 1f), 0.24f + pulse * 0.45f);
                    ring.startColor = rim;
                    ring.endColor = rim;
                    ring.startWidth = beamThreat ? 0.135f : 0.105f;
                    ring.endWidth = ring.startWidth;
                    int segs = ring.positionCount;
                    for (int s = 0; s < segs; s++)
                    {
                        float a = (s / (float)segs) * Mathf.PI * 2f + 0.52f;
                        ring.SetPosition(s, new Vector3(
                            p.Position.x + Mathf.Cos(a) * p.Radius,
                            p.Position.y + Mathf.Sin(a) * p.Radius,
                            -0.06f));
                    }
                }

                if (_coverPillarFills != null && _coverPillarFills[i] != null)
                {
                    SpriteRenderer sr = _coverPillarFills[i];
                    sr.enabled = true;
                    sr.transform.position = new Vector3(p.Position.x, p.Position.y, -0.05f);
                    float sz = (p.Radius * 2.05f) / parentScale;
                    sr.transform.localScale = new Vector3(sz, sz, 1f);
                    sr.color = new Color(0.14f, 0.22f, 0.32f, 0.92f);
                }
            }
        }

        private void RenderHazardPatches(BossAnatomyLayout layout)
        {
            if (_hazardPatchRings == null)
                return;

            int count = Mathf.Min(_hunter.HazardPatchCount, MaxHazardVisuals);
            for (int i = 0; i < count; i++)
            {
                BossHazardPatch patch = _hunter.GetHazardPatch(i);
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 10f + i);
                Color col = Color.Lerp(layout.TelegraphDangerColor, new Color(0.95f, 0.54f, 0.18f, 1f), pulse * 0.35f);
                col.a = Mathf.Clamp01(patch.Life01 * 1.25f) * 0.58f;
                DrawCircle(_hazardPatchRings[i], patch.Position, patch.Radius, 0.065f, col);
            }
        }

        private void RenderCoreBeamVisual(BossAnatomyLayout layout)
        {
            Vector2 origin = _hunter.BossCoreWorldPosition;
            Vector2 end = _hunter.BossCoreBeamEnd;
            bool firing = _hunter.IsBossCoreBeamFiring;

            if (firing)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 38f);
                Color outer = Color.Lerp(layout.TelegraphDangerColor, layout.CoreGlowColor, 0.45f);
                outer.a = 0.94f;
                DrawLineSegment(_coreBeamOuter, origin, end, BossFairFightRules.CoreBeamVisualHalfWidth * 1.85f * pulse, outer);
                DrawLineSegment(_coreBeamInner, origin, end, BossFairFightRules.CoreBeamVisualHalfWidth * 0.72f * pulse, new Color(1f, 0.98f, 0.88f, 0.98f));

                if (_hunter.IsBossCoreBeamBlockedByCover && _bodyPartFlareRenderer != null)
                {
                    _bodyPartFlareRenderer.enabled = true;
                    _bodyPartFlareRenderer.transform.position = new Vector3(end.x, end.y, -0.14f);
                    float sp = 0.95f + 0.25f * Mathf.Sin(Time.time * 32f);
                    _bodyPartFlareRenderer.transform.localScale = new Vector3(sp, sp, 1f);
                    _bodyPartFlareRenderer.color = new Color(1f, 0.94f, 0.62f, 0.95f);
                }
            }
            else
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 22f);
                Color warn = layout.TelegraphDangerColor;
                warn.a = 0.45f + pulse * 0.48f;
                DrawLineSegment(_coreBeamOuter, origin, end, 0.11f, warn);
            }
        }

        private void RenderDyingCoreOrb(BossAnatomyLayout layout)
        {
            if (_dyingCoreOrbRenderer == null)
                return;

            float fadeOut = _hunter.BossDeathCoreFade01;
            float crumble = _hunter.BossDeathCrumble01;
            float parentScale = Mathf.Max(0.25f, transform.localScale.x);

            // Core remains blazing brightly after the body crumbles, then drops & dims last!
            _dyingCoreOrbRenderer.enabled = true;
            Vector2 corePos = _hunter.BossCoreWorldPosition + new Vector2(0f, -0.35f * fadeOut);
            _dyingCoreOrbRenderer.transform.position = new Vector3(corePos.x, corePos.y, -0.15f);
            float flicker = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 28f);
            float sz = (Mathf.Lerp(0.85f, 1.35f, crumble) * Mathf.Lerp(1f, 0.35f, fadeOut) * flicker) / parentScale;
            _dyingCoreOrbRenderer.transform.localScale = new Vector3(sz, sz, 1f);
            Color c = Color.Lerp(Color.white, layout.CoreGlowColor, 0.45f + fadeOut * 0.5f);
            c.a = Mathf.Lerp(0.98f, 0.25f, fadeOut);
            _dyingCoreOrbRenderer.color = c;
        }

        private void BuildRig()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            _unlitMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            Shader revealShader = Shader.Find(BossRevealShaderName);
            _hasRevealShader = revealShader != null;
            if (_hasRevealShader)
                _revealMat = new Material(revealShader) { hideFlags = HideFlags.HideAndDontSave };

            _bossVisualRoot = new GameObject("WorldBossArtRoot");
            _bossVisualRoot.transform.SetParent(transform, false);

            GameObject shadowGo = new GameObject("BossGroundShadow");
            shadowGo.transform.SetParent(_bossVisualRoot.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, -0.34f, 0.02f);
            _groundShadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
            _groundShadowRenderer.sprite = GetOrCreateAuraSprite();
            _groundShadowRenderer.sharedMaterial = _unlitMat;
            ApplySorting(_groundShadowRenderer, 2);

            GameObject auraGo = new GameObject("BossAura");
            auraGo.transform.SetParent(_bossVisualRoot.transform, false);
            _auraRenderer = auraGo.AddComponent<SpriteRenderer>();
            _auraRenderer.sprite = GetOrCreateAuraSprite();
            _auraRenderer.sharedMaterial = _unlitMat;
            ApplySorting(_auraRenderer, 3);

            GameObject spriteGo = new GameObject("BossSprite");
            spriteGo.transform.SetParent(_bossVisualRoot.transform, false);
            _bossSpriteRenderer = spriteGo.AddComponent<SpriteRenderer>();
            _bossSpriteRenderer.sharedMaterial = _hasRevealShader ? _revealMat : _unlitMat;
            ApplySorting(_bossSpriteRenderer, 5);

            _novaRing = CreateLine("BossNovaTelegraph", NovaSegments, loop: true, order: 2);
            _specialLineA = CreateLine("BossCrossLaserA", 2, loop: false, order: 6);
            _specialLineB = CreateLine("BossCrossLaserB", 2, loop: false, order: 6);
            _targetReticle = CreateLine("BossTargetedLightningReticle", NovaSegments, loop: true, order: 6);
            _timingInnerRing = CreateLine("BossTimingInnerRing", NovaSegments, loop: true, order: 3);
            _safeZoneRing = CreateLine("BossSafeZoneRing", NovaSegments, loop: true, order: 3);
            _slamRailLeft = CreateLine("BossSlamRailLeft", 2, loop: false, order: 3);
            _slamRailRight = CreateLine("BossSlamRailRight", 2, loop: false, order: 3);
            _sweepArcLine = CreateLine("BossSweepArc", SweepArcSegments, loop: false, order: 3);
            _coreWeakPointRing = CreateLine("BossCoreWeakPointRing", NovaSegments, loop: true, order: 7);

            _meteorOuterRings = new LineRenderer[MaxMeteorVisuals];
            _meteorInnerRings = new LineRenderer[MaxMeteorVisuals];
            _meteorShadows = new SpriteRenderer[MaxMeteorVisuals];
            for (int i = 0; i < MaxMeteorVisuals; i++)
            {
                _meteorOuterRings[i] = CreateLine($"BossMeteorOuter_{i}", NovaSegments, loop: true, order: 3);
                _meteorInnerRings[i] = CreateLine($"BossMeteorInner_{i}", NovaSegments, loop: true, order: 3);

                GameObject shGo = new GameObject($"BossMeteorShadow_{i}");
                shGo.transform.SetParent(transform, false);
                SpriteRenderer sr = shGo.AddComponent<SpriteRenderer>();
                sr.sprite = GetOrCreateAuraSprite();
                sr.sharedMaterial = _unlitMat;
                ApplySorting(sr, 1);
                sr.enabled = false;
                _meteorShadows[i] = sr;
            }

            GameObject flareGo = new GameObject("BossBodyPartTellFlare");
            flareGo.transform.SetParent(transform, false);
            _bodyPartFlareRenderer = flareGo.AddComponent<SpriteRenderer>();
            _bodyPartFlareRenderer.sprite = GetOrCreateAuraSprite();
            _bodyPartFlareRenderer.sharedMaterial = _unlitMat;
            ApplySorting(_bodyPartFlareRenderer, 7);
            _bodyPartFlareRenderer.enabled = false;

            _staggerOrbitStars = new SpriteRenderer[StaggerStarCount];
            for (int i = 0; i < StaggerStarCount; i++)
            {
                GameObject stGo = new GameObject($"BossStaggerStar_{i}");
                stGo.transform.SetParent(transform, false);
                SpriteRenderer sr = stGo.AddComponent<SpriteRenderer>();
                sr.sprite = GetOrCreateAuraSprite();
                sr.sharedMaterial = _unlitMat;
                ApplySorting(sr, 8);
                sr.enabled = false;
                _staggerOrbitStars[i] = sr;
            }

            // Part 3 Step 2 & 3: Solid Cover Pillars (6-sided hexagonal monoliths) + Core Beam + Hazard Patches + Dying Core Orb
            _coverPillarRings = new LineRenderer[MaxCoverPillarVisuals];
            _coverPillarFills = new SpriteRenderer[MaxCoverPillarVisuals];
            for (int i = 0; i < MaxCoverPillarVisuals; i++)
            {
                _coverPillarRings[i] = CreateLine($"BossCoverPillarRim_{i}", 6, loop: true, order: 5);
                GameObject fillGo = new GameObject($"BossCoverPillarBody_{i}");
                fillGo.transform.SetParent(transform, false);
                SpriteRenderer sr = fillGo.AddComponent<SpriteRenderer>();
                sr.sprite = GetOrCreateAuraSprite();
                sr.sharedMaterial = _unlitMat;
                ApplySorting(sr, 4);
                sr.enabled = false;
                _coverPillarFills[i] = sr;
            }

            _hazardPatchRings = new LineRenderer[MaxHazardVisuals];
            for (int i = 0; i < MaxHazardVisuals; i++)
            {
                _hazardPatchRings[i] = CreateLine($"BossHazardPatch_{i}", NovaSegments, loop: true, order: 2);
            }

            _coreBeamOuter = CreateLine("BossCoreBeamOuter", 2, loop: false, order: 7);
            _coreBeamInner = CreateLine("BossCoreBeamInner", 2, loop: false, order: 8);

            GameObject orbGo = new GameObject("BossDyingCoreOrb");
            orbGo.transform.SetParent(transform, false);
            _dyingCoreOrbRenderer = orbGo.AddComponent<SpriteRenderer>();
            _dyingCoreOrbRenderer.sprite = GetOrCreateAuraSprite();
            _dyingCoreOrbRenderer.sharedMaterial = _unlitMat;
            ApplySorting(_dyingCoreOrbRenderer, 9);
            _dyingCoreOrbRenderer.enabled = false;

            _bossVisualRoot.SetActive(false);
        }

        private LineRenderer CreateLine(string objName, int count, bool loop, int order)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.sharedMaterial = _unlitMat;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                lr.sortingLayerName = DropletsSortingLayerName;
                lr.sortingOrder = order;
            }
            lr.enabled = false;
            return lr;
        }

        private static Sprite GetOrCreateAuraSprite()
        {
            if (_cachedAuraSprite != null)
                return _cachedAuraSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Exp(-r2 * 4.5f) * Mathf.Clamp01(1f - Mathf.Clamp01((Mathf.Sqrt(r2) - 0.72f) / 0.28f));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            _cachedAuraSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _cachedAuraSprite.hideFlags = HideFlags.HideAndDontSave;
            return _cachedAuraSprite;
        }

        private static void ApplySorting(SpriteRenderer sr, int order)
        {
            if (sr == null)
                return;
            if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
            {
                sr.sortingLayerName = DropletsSortingLayerName;
                sr.sortingOrder = order;
            }
            else
            {
                sr.sortingOrder = 10 + order;
            }
        }

        private static void DrawCircle(LineRenderer lr, Vector3 center, float radius, float width, Color col)
        {
            if (lr == null)
                return;

            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = col;
            lr.endColor = col;

            for (int i = 0; i < NovaSegments; i++)
            {
                float a = (i / (float)NovaSegments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, -0.05f));
            }
        }

        private static void DrawLineSegment(LineRenderer lr, Vector3 a, Vector3 b, float width, Color col)
        {
            if (lr == null)
                return;

            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = col;
            lr.endColor = col;
            lr.SetPosition(0, new Vector3(a.x, a.y, -0.10f));
            lr.SetPosition(1, new Vector3(b.x, b.y, -0.10f));
        }
    }
}
