using System;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Surface;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glassfall.Presentation
{
    public enum BossEntranceStage
    {
        Inactive = 0,
        NoWayBack = 1,
        BuildUp = 2,
        Reveal = 3,
        NameCard = 4,
        BossBarFill = 5,
        ScaleAdvance = 6,
        Roar = 7,
        ActiveFight = 8
    }

    public readonly struct BossThemePalette
    {
        public readonly string DisplayName;
        public readonly string Subtitle;
        public readonly string BadgeText;
        public readonly Color PrimaryColor;
        public readonly Color AccentColor;
        public readonly Color DustColor;

        public BossThemePalette(
            string displayName,
            string subtitle,
            string badgeText,
            Color primaryColor,
            Color accentColor,
            Color dustColor)
        {
            DisplayName = displayName;
            Subtitle = subtitle;
            BadgeText = badgeText;
            PrimaryColor = primaryColor;
            AccentColor = accentColor;
            DustColor = dustColor;
        }
    }

    /// <summary>
    /// Deterministic pure-math timeline for the 8-stage boss entrance sequence.
    /// Kept pure so EditMode unit tests can verify every stage boundary and curve cleanly.
    /// </summary>
    public static class BossEntranceTimeline
    {
        public const float NoWayBackDuration = 0.65f;
        public const float BuildUpDuration = 0.85f;
        public const float RevealDuration = 1.25f;
        public const float NameCardDuration = 0.80f;
        public const float BossBarFillDuration = 0.90f;
        public const float ScaleAdvanceDuration = 1.00f;
        public const float RoarDuration = 1.00f;

        public const float TotalIntroDuration =
            NoWayBackDuration +
            BuildUpDuration +
            RevealDuration +
            NameCardDuration +
            BossBarFillDuration +
            ScaleAdvanceDuration +
            RoarDuration;

        public const float MusicKickTime =
            NoWayBackDuration +
            BuildUpDuration +
            RevealDuration +
            NameCardDuration +
            BossBarFillDuration * 0.88f;

        public static BossEntranceStage EvaluateStage(float elapsed, out float stageProgress01)
        {
            if (elapsed < 0f)
            {
                stageProgress01 = 0f;
                return BossEntranceStage.Inactive;
            }

            float cursor = 0f;
            if (elapsed < (cursor += NoWayBackDuration))
            {
                stageProgress01 = Mathf.Clamp01(elapsed / NoWayBackDuration);
                return BossEntranceStage.NoWayBack;
            }

            float stageStart = cursor;
            if (elapsed < (cursor += BuildUpDuration))
            {
                stageProgress01 = Mathf.Clamp01((elapsed - stageStart) / BuildUpDuration);
                return BossEntranceStage.BuildUp;
            }

            stageStart = cursor;
            if (elapsed < (cursor += RevealDuration))
            {
                stageProgress01 = Mathf.Clamp01((elapsed - stageStart) / RevealDuration);
                return BossEntranceStage.Reveal;
            }

            stageStart = cursor;
            if (elapsed < (cursor += NameCardDuration))
            {
                stageProgress01 = Mathf.Clamp01((elapsed - stageStart) / NameCardDuration);
                return BossEntranceStage.NameCard;
            }

            stageStart = cursor;
            if (elapsed < (cursor += BossBarFillDuration))
            {
                stageProgress01 = Mathf.Clamp01((elapsed - stageStart) / BossBarFillDuration);
                return BossEntranceStage.BossBarFill;
            }

            stageStart = cursor;
            if (elapsed < (cursor += ScaleAdvanceDuration))
            {
                stageProgress01 = Mathf.Clamp01((elapsed - stageStart) / ScaleAdvanceDuration);
                return BossEntranceStage.ScaleAdvance;
            }

            stageStart = cursor;
            if (elapsed < (cursor += RoarDuration))
            {
                stageProgress01 = Mathf.Clamp01((elapsed - stageStart) / RoarDuration);
                return BossEntranceStage.Roar;
            }

            stageProgress01 = 1f;
            return BossEntranceStage.ActiveFight;
        }

        public static float EvaluateNameCardSlamScale(float stageT)
        {
            float t = Mathf.Clamp01(stageT);
            if (t < 0.16f)
            {
                float u = t / 0.16f;
                float easeIn = u * u * u;
                return Mathf.Lerp(2.45f, 0.92f, easeIn);
            }

            if (t < 0.30f)
            {
                float u = (t - 0.16f) / 0.14f;
                return Mathf.Lerp(0.92f, 1.0f, SmoothStep(u));
            }

            return 1.0f;
        }

        public static float EvaluateBarFill01(float stageT)
        {
            // Brief empty beat so player sees "0 / MAX", then dramatic fill to 100%.
            const float emptyBeat = 0.12f;
            const float fillEnd = 0.88f;
            if (stageT <= emptyBeat)
                return 0f;
            if (stageT >= fillEnd)
                return 1f;

            float u = (stageT - emptyBeat) / (fillEnd - emptyBeat);
            return 1f - Mathf.Pow(1f - u, 2.2f);
        }

        public static BossThemePalette GetPalette(int worldIndex)
        {
            switch (Mathf.Clamp(worldIndex, 0, 2))
            {
                case 0:
                    return new BossThemePalette(
                        "BUĞU KORUYUCUSU",
                        "BUZUL CAMIN NÖBETÇİSİ",
                        "BOSS",
                        new Color(0.45f, 0.92f, 1f, 1f),
                        new Color(1f, 0.78f, 0.28f, 1f),
                        new Color(0.75f, 0.94f, 1f, 0.82f));
                case 1:
                    return new BossThemePalette(
                        "NEON HÜKÜMDARI",
                        "PRİZMA AĞININ EFENDİSİ",
                        "BOSS",
                        new Color(1f, 0.28f, 0.88f, 1f),
                        new Color(0.28f, 0.98f, 1f, 1f),
                        new Color(0.95f, 0.48f, 1f, 0.82f));
                default:
                    return new BossThemePalette(
                        "FIRTINA ÇEKİRDEĞİ",
                        "SON PARÇALANMANIN ZİRVESİ",
                        "FİNAL BOSS",
                        new Color(0.42f, 0.78f, 1f, 1f),
                        new Color(1f, 0.28f, 0.42f, 1f),
                        new Color(0.72f, 0.88f, 1f, 0.85f));
            }
        }

        private static float SmoothStep(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>
    /// Orchestrates all 8 stages of an epic World Boss entrance and ongoing combat weight
    /// without altering the existing pixel-art boss sprites:
    /// 1. No Way Back (Arena Seal & path crumble)
    /// 2. The Build-Up (Empty arena wait, low rumble, loose dust)
    /// 3. The Reveal (Slow feet-to-face camera climb & bottom-to-top sprite reveal)
    /// 4. The Name Card (Big slamming boss title overlay)
    /// 5. The Boss Bar (Huge segmented bar filling from 0 to MAX)
    /// 6. The Music (Heavy, slow low-drum war-drum boss music)
    /// 7. Scale (Low-angle camera framing + ground-shaking boss footsteps)
    /// 8. The Roar (Screen shake, radial dust blast, whole arena & player reaction)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossEncounterDirector : MonoBehaviour
    {
        private const string DropletsSortingLayerName = "Droplets";
        private const string BarrierShaderName = "Glassfall/BossArenaBarrier";
        private const float BarrierRadiusUv = 0.72f;
        private const int SealSegments = 56;
        private const int SealRuneCount = 12;
        private const int ArenaCrackCount = 6;
        private const int ExitSteppingStoneCount = 4;
        private const float DefaultArenaRadius = 7.4f;

        private static readonly int BarrierThemeModeId = Shader.PropertyToID("_ThemeMode");
        private static readonly int BarrierPrimaryColorId = Shader.PropertyToID("_PrimaryColor");
        private static readonly int BarrierAccentColorId = Shader.PropertyToID("_AccentColor");
        private static readonly int BarrierSealProgressId = Shader.PropertyToID("_SealProgress");
        private static readonly int BarrierSealStartAngleId = Shader.PropertyToID("_SealStartAngle");
        private static readonly int BarrierEnrage01Id = Shader.PropertyToID("_Enrage01");
        private static readonly int BarrierHitAngleId = Shader.PropertyToID("_HitAngle");
        private static readonly int BarrierHitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int BarrierPlayerAngleId = Shader.PropertyToID("_PlayerAngle");
        private static readonly int BarrierPlayerProximityId = Shader.PropertyToID("_PlayerProximity");
        private static readonly int BarrierOpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int BarrierRadiusUvId = Shader.PropertyToID("_BoundaryRadiusUV");

        private static BossEncounterDirector _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        public static BossEncounterDirector Instance => _instance;
        public static bool IsBossIntroActive =>
            _instance != null && _instance.IsInIntroSequence;
        public static bool IsPlayerInputLocked =>
            _instance != null && _instance.IsInIntroSequence;

        private ArcHunter _boss;
        private WorldBossCrownVisual _bossVisual;
        private DropletSplitSystem _splitSystem;
        private WorldCameraFollow _cameraFollow;
        private CameraFeedbackTarget _cameraFeedback;
        private Collider2D _playableBounds;
        private Action _onIntroComplete;

        private BossEntranceStage _stage = BossEntranceStage.Inactive;
        private BossEntranceStage _lastStage = BossEntranceStage.Inactive;
        private BossThemePalette _palette;
        private int _worldIndex;
        private float _introElapsed;
        private bool _musicStarted;
        private bool _barLockFired;
        private bool _nameSlamImpactFired;
        private bool _revealApexFlashed;
        private bool _roarFired;
        private int _introStepsFired;
        private int _totalFootstepsFired;
        private float _nextDustBurstTime;
        private float _nextBarTickTime;
        private float _barLockFlashRemaining;
        private float _screenFlashAlpha;
        private Color _screenFlashColor = Color.white;
        private float _letterbox01;
        private float _vignette01;

        private bool _sealActive;
        private Vector2 _arenaCenter;
        private float _arenaRadius = DefaultArenaRadius;
        private float _sealPulseFlash;
        private float _sealOpenAnim01;
        private float _sealBounceSfxCooldown;

        private Vector2 _bossStartPos;
        private Vector2 _playerStandPos;
        private float _combatStepAccum;
        private Vector2 _lastBossPosForSteps;
        private bool _wasBossEnraged;

        // Procedural arena seal visuals
        private Material _sealMat;
        private Material _barrierMat;
        private SpriteRenderer _barrierQuad;
        private float _sealStartAngle = -Mathf.PI * 0.5f;
        private float _barrierHitAngle;
        private float _barrierHitFlash;
        private float _barrierEnrageSmooth;
        private float _nextPerimeterEmberTime;
        private LineRenderer _sealOuterRing;
        private LineRenderer _sealInnerRing;
        private LineRenderer[] _sealRunes;
        private LineRenderer _buildupCrackRing;
        private LineRenderer[] _arenaCrackLines;
        private LineRenderer[] _exitSteppingStones;
        private bool _arenaBrokenVisualActive;

        // Part 3 Step 11: Victory Celebration ("BOSS DEFEATED" + Core Obtained + Way Out Opens!)
        private float _victoryBannerRemaining;
        private string _victoryBossName;
        private string _victoryRelicName;
        private Color _victoryAccentColor = new Color(1f, 0.84f, 0.28f, 1f);
        private Vector2 _exitPathOrigin;
        private Vector2 _exitPathDirection = Vector2.up;
        private float _exitPathRemaining;
        private bool _bossCoreCollected;

        // Cached OnGUI resources
        private GUIStyle _badgeStyle;
        private GUIStyle _bigTitleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _skipHintStyle;
        private Texture2D _vignetteTex;

        public BossEntranceStage CurrentStage => _stage;
        public bool IsInIntroSequence =>
            _stage != BossEntranceStage.Inactive &&
            _stage != BossEntranceStage.ActiveFight;
        public bool IsBossFightOrIntroActive => _stage != BossEntranceStage.Inactive;
        public float IntroElapsedSeconds => _introElapsed;
        public bool IsSealActive => _sealActive;
        public Vector2 ArenaCenter => _arenaCenter;
        public float ArenaRadius => _arenaRadius;
        public bool IsBossMusicStarted => _musicStarted;
        public int FootstepsTriggeredCount => _totalFootstepsFired;
        public bool RoarTriggered => _roarFired;
        public BossThemePalette ActivePalette => _palette;
        public bool IsArenaBrokenVisualActive => _arenaBrokenVisualActive;
        public bool IsVictoryBannerActive => _victoryBannerRemaining > 0.01f;
        public bool IsBossCoreCollected => _bossCoreCollected;
        public bool IsWayOutOpen => _exitPathRemaining > 0.01f;

        public bool ShouldShowBossBar =>
            _stage == BossEntranceStage.BossBarFill ||
            _stage == BossEntranceStage.ScaleAdvance ||
            _stage == BossEntranceStage.Roar ||
            _stage == BossEntranceStage.ActiveFight;

        public float BossBarFillOverride01
        {
            get
            {
                if (_stage == BossEntranceStage.BossBarFill)
                {
                    BossEntranceTimeline.EvaluateStage(_introElapsed, out float stageT);
                    return BossEntranceTimeline.EvaluateBarFill01(stageT);
                }

                if (_stage == BossEntranceStage.ScaleAdvance ||
                    _stage == BossEntranceStage.Roar)
                {
                    return 1f;
                }

                return -1f;
            }
        }

        public float BossBarLockFlash01 => Mathf.Clamp01(_barLockFlashRemaining / 0.35f);

        public static BossEncounterDirector EnsureInstalled(MicroRunController runController = null)
        {
            if (_instance != null)
                return _instance;

            _instance = FindAnyObjectByType<BossEncounterDirector>();
            if (_instance != null)
                return _instance;

            GameObject host = runController != null
                ? runController.gameObject
                : new GameObject("Glassfall_BossEncounterDirector");
            _instance = host.AddComponent<BossEncounterDirector>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }

            _instance = this;
            BuildSealVisuals();
        }

        private void OnDestroy()
        {
            EndBossEncounter(bossDefeated: false);
            if (_instance == this)
                _instance = null;

            if (_sealMat != null)
                Destroy(_sealMat);
            if (_barrierMat != null)
                Destroy(_barrierMat);
            if (_vignetteTex != null)
                Destroy(_vignetteTex);
        }

        public void BeginBossEntrance(
            ArcHunter boss,
            DropletSplitSystem splitSystem,
            Collider2D playableBounds,
            int worldIndex,
            Action onIntroComplete = null)
        {
            if (boss == null)
                return;

            CacheSceneRefs(splitSystem, playableBounds);
            _boss = boss;
            _bossVisual = boss.GetComponent<WorldBossCrownVisual>();
            _worldIndex = Mathf.Clamp(worldIndex, 0, 2);
            _palette = BossEntranceTimeline.GetPalette(_worldIndex);
            _onIntroComplete = onIntroComplete;

            _introElapsed = 0f;
            _stage = BossEntranceStage.NoWayBack;
            _lastStage = BossEntranceStage.Inactive;
            _musicStarted = false;
            _barLockFired = false;
            _nameSlamImpactFired = false;
            _revealApexFlashed = false;
            _roarFired = false;
            _introStepsFired = 0;
            _totalFootstepsFired = 0;
            _nextDustBurstTime = 0f;
            _nextBarTickTime = 0f;
            _barLockFlashRemaining = 0f;
            _screenFlashAlpha = 0f;
            _letterbox01 = 0f;
            _vignette01 = 0f;
            _combatStepAccum = 0f;
            _wasBossEnraged = false;
            _arenaBrokenVisualActive = false;
            _victoryBannerRemaining = 0f;
            _exitPathRemaining = 0f;
            _bossCoreCollected = false;
            HideArenaCracks();
            HideExitSteppingStones();

            // Part 3 Step 8 (The Mercy): Enable hidden last-20% survival buffer during World Boss fights!
            FindAnyObjectByType<ContaminationSystem>()?.SetBossMercyActive(true);

            // Compute a well-framed circular boss arena around boss & player inside playableBounds.
            _bossStartPos = boss.transform.position;
            _playerStandPos = GetPlayerFocusPosition();
            ComputeArenaSealGeometry(_bossStartPos, _playerStandPos, _playableBounds, out _arenaCenter, out _arenaRadius);

            // Position Boss clearly above/across from the player so Stage 7's low-angle framing reads heroically.
            Vector2 playerToBoss = _bossStartPos - _playerStandPos;
            if (playerToBoss.magnitude < 3.4f)
            {
                Vector2 dir = playerToBoss.sqrMagnitude > 0.01f ? playerToBoss.normalized : Vector2.up;
                Vector2 nudgedBoss = ClampInsideArena(_playerStandPos + dir * 4.2f, _arenaCenter, _arenaRadius - 1.4f);
                _bossStartPos = nudgedBoss;
                boss.transform.position = new Vector3(_bossStartPos.x, _bossStartPos.y, boss.transform.position.z);
            }

            _lastBossPosForSteps = _bossStartPos;

            // Lock boss combat & apply circular arena seal immediately (Stage 1: NO WAY BACK).
            _boss.SetBossIntroLocked(true);
            _boss.ConfigureBossArenaSeal(_arenaCenter, _arenaRadius - 0.95f);

            // Hide boss pixel art initially so Stage 2 is genuinely an EMPTY ARENA!
            _bossVisual?.SetIntroVisualOverride(
                active: true,
                reveal01: 0f,
                silhouette01: 1f,
                roarFlash01: 0f,
                scaleMultiplier: 1f,
                forceAttackPose: false,
                shakeOffset: Vector2.zero);

            ActivateArenaSeal();
            EnterStage(BossEntranceStage.NoWayBack);
        }

        public void SkipIntroToActiveFight()
        {
            if (!IsInIntroSequence)
                return;

            if (!_musicStarted)
            {
                _musicStarted = true;
                GlassfallAudioDirector.StartBossMusic(_worldIndex);
            }

            GlassfallAudioDirector.StopBossRumble();
            _cameraFeedback?.SetContinuousRumble(0f);
            _cameraFollow?.ClearBossCinematicOverride();
            _bossVisual?.SetIntroVisualOverride(false, 1f, 0f, 0f, 1f, false, Vector2.zero);

            _introElapsed = BossEntranceTimeline.TotalIntroDuration;
            _letterbox01 = 0f;
            _vignette01 = 0f;
            TransitionToActiveFight();
        }

        /// <summary>
        /// Part 3 Step 7 (The Retry): Resumes directly into ActiveFight at the Phase 2
        /// Checkpoint (broken arena, enraged music, no intro replay!).
        /// </summary>
        public void ResumeBossFromCheckpoint(
            ArcHunter boss,
            DropletSplitSystem splitSystem,
            Collider2D playableBounds,
            int worldIndex,
            bool phase2BrokenArena)
        {
            if (boss == null)
                return;

            CacheSceneRefs(splitSystem, playableBounds);
            _boss = boss;
            _bossVisual = boss.GetComponent<WorldBossCrownVisual>();
            _worldIndex = Mathf.Clamp(worldIndex, 0, 2);
            _palette = BossEntranceTimeline.GetPalette(_worldIndex);
            _onIntroComplete = null;

            _bossStartPos = boss.transform.position;
            _playerStandPos = GetPlayerFocusPosition();
            ComputeArenaSealGeometry(_bossStartPos, _playerStandPos, _playableBounds, out _arenaCenter, out _arenaRadius);

            _boss.ConfigureBossArenaSeal(_arenaCenter, _arenaRadius - 0.95f);
            _boss.SetBossIntroLocked(false);
            _bossVisual?.SetIntroVisualOverride(false, 1f, 0f, 0f, 1f, false, Vector2.zero);

            _stage = BossEntranceStage.ActiveFight;
            _lastStage = BossEntranceStage.ActiveFight;
            _sealActive = true;
            _sealOpenAnim01 = 1f;
            _wasBossEnraged = phase2BrokenArena;
            _letterbox01 = 0f;
            _vignette01 = 0f;
            _lastBossPosForSteps = _boss.transform.position;
            _combatStepAccum = 0f;

            ActivateArenaSeal();
            if (phase2BrokenArena)
                TriggerArenaBreakVisuals(_arenaCenter, _arenaRadius);
            else
                HideArenaCracks();

            FindAnyObjectByType<ContaminationSystem>()?.SetBossMercyActive(true);
            _musicStarted = true;
            GlassfallAudioDirector.StartBossMusic(_worldIndex);
            GlassfallAudioDirector.SetBossMusicEnraged(phase2BrokenArena);
            _cameraFollow?.SetBossCombatFraming(true, _boss.transform.position, lowBiasY: -0.48f, extraOrthoSize: 0.55f);
        }

        public void TriggerArenaBreakVisuals(Vector2 center, float radius)
        {
            _arenaBrokenVisualActive = true;
            _sealPulseFlash = 1.15f;
            if (_arenaCrackLines == null)
                return;

            for (int i = 0; i < _arenaCrackLines.Length; i++)
            {
                LineRenderer lr = _arenaCrackLines[i];
                if (lr == null) continue;
                lr.enabled = true;
                float baseAngle = (i / (float)_arenaCrackLines.Length) * Mathf.PI * 2f + 0.28f;
                // Soft desaturated amber-slate floor cracks so active telegraphs & core beams dominate foreground
                Color crackCol = new Color(0.86f, 0.56f, 0.34f, 0.34f);
                lr.startColor = crackCol;
                lr.endColor = new Color(crackCol.r, crackCol.g, crackCol.b, 0.05f);
                lr.startWidth = 0.055f;
                lr.endWidth = 0.018f;

                int pts = lr.positionCount;
                for (int p = 0; p < pts; p++)
                {
                    float u = p / (float)Mathf.Max(1, pts - 1);
                    float jag = (p > 0 && p < pts - 1) ? ((p % 2 == 0 ? 1f : -1f) * 0.24f) : 0f;
                    float a = baseAngle + jag * 0.14f;
                    float dist = Mathf.Lerp(0.65f, radius * 0.92f, u);
                    lr.SetPosition(p, new Vector3(center.x + Mathf.Cos(a) * dist, center.y + Mathf.Sin(a) * dist, -0.02f));
                }
            }
        }

        public void TriggerFinalHitFlash(bool stronger = false)
        {
            TriggerScreenFlash(new Color(1f, 0.97f, 0.86f, 1f), stronger ? 0.86f : 0.56f);
        }

        /// <summary>
        /// Part 3 Step 11 (The Reward): Displays "BOSS YENİLDİ!", grants the Boss Core
        /// relic to the player (full cleanse + full Avalanche charge + celebratory VFX),
        /// and opens the stepping-stone exit path out of the shattered arena!
        /// </summary>
        public void TriggerBossVictoryCelebration(Vector2 coreDropPos, int worldIndex)
        {
            BossThemePalette pal = BossEntranceTimeline.GetPalette(worldIndex);
            _victoryBossName = pal.DisplayName;
            _victoryRelicName = BossFairFightRules.GetBossCoreRelicName(worldIndex);
            _victoryAccentColor = pal.AccentColor;
            _victoryBannerRemaining = 3.2f;
            _bossCoreCollected = true;

            // Open the Way Out stepping-stone path!
            _exitPathOrigin = _arenaCenter;
            _exitPathDirection = Vector2.up;
            _exitPathRemaining = 4.2f;
            RenderExitSteppingStones();

            // Grant the Core to the player droplet: Full Cleanse (keeping earned rewards!) + Full Avalanche Rush + Magnetic Orb VFX!
            FindAnyObjectByType<ContaminationSystem>()?.ClearContamination();
            FindAnyObjectByType<AvalancheRushSystem>()?.AddCharge(1.0f);

            if (Application.isPlaying)
            {
                GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetVictoryFanfareClip(), 0.96f, 0.99f, 1.01f);
                CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
                if (vfx != null)
                {
                    vfx.PlayResonanceCompleteWave(coreDropPos);
                    if (_splitSystem != null && _splitSystem.PrimaryTransform != null)
                        vfx.PlayMassOrbsToTarget(coreDropPos, _splitSystem.PrimaryTransform, 8);
                }
            }
        }

        public void EndBossEncounter(bool bossDefeated)
        {
            if (_stage == BossEntranceStage.Inactive && !_sealActive)
                return;

            if (bossDefeated && _sealActive)
            {
                CombatVfxDirector.GetOrCreate()?.PlayBossSealCrumble(
                    _arenaCenter,
                    _arenaRadius,
                    _palette.AccentColor,
                    count: 24);
                GlassfallAudioDirector.PlayBossBarrierShatter();
            }
            else
            {
                GlassfallAudioDirector.StopBossBarrierLoop();
            }

            _stage = BossEntranceStage.Inactive;
            _lastStage = BossEntranceStage.Inactive;
            _sealActive = false;
            _arenaBrokenVisualActive = false;
            _letterbox01 = 0f;
            _vignette01 = 0f;
            _screenFlashAlpha = 0f;
            _onIntroComplete = null;

            FindAnyObjectByType<ContaminationSystem>()?.SetBossMercyActive(false);

            if (_boss != null)
            {
                _boss.SetBossIntroLocked(false);
                _boss.ClearBossArenaSeal();
            }

            _bossVisual?.SetIntroVisualOverride(false, 1f, 0f, 0f, 1f, false, Vector2.zero);
            _cameraFeedback?.SetContinuousRumble(0f);
            _cameraFollow?.ClearBossCinematicOverride();
            _cameraFollow?.SetBossCombatFraming(false, Vector2.zero);

            GlassfallAudioDirector.StopBossRumble();
            GlassfallAudioDirector.StopBossMusic(bossDefeated ? 1.4f : 0.6f);

            HideSealVisuals();
            HideArenaCracks();
        }

        private void Update()
        {
            if (PauseMenuOverlay.IsPaused)
                return;

            float unscaledDt = Time.unscaledDeltaTime;
            if (_victoryBannerRemaining > 0f)
                _victoryBannerRemaining = Mathf.Max(0f, _victoryBannerRemaining - unscaledDt);
            if (_exitPathRemaining > 0f)
            {
                _exitPathRemaining = Mathf.Max(0f, _exitPathRemaining - unscaledDt);
                if (_exitPathRemaining <= 0f)
                    HideExitSteppingStones();
                else
                    RenderExitSteppingStones();
            }

            if (_stage == BossEntranceStage.Inactive)
                return;

            if (_boss == null || !_boss.gameObject.activeInHierarchy || _boss.IsDefeated)
            {
                EndBossEncounter(bossDefeated: _boss != null && _boss.IsDefeated);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _barLockFlashRemaining = Mathf.Max(0f, _barLockFlashRemaining - dt);
            _screenFlashAlpha = Mathf.MoveTowards(_screenFlashAlpha, 0f, dt * 2.8f);
            _sealPulseFlash = Mathf.MoveTowards(_sealPulseFlash, 0f, dt * 2.2f);
            _barrierHitFlash = Mathf.MoveTowards(_barrierHitFlash, 0f, dt * 2.6f);
            _sealBounceSfxCooldown = Mathf.Max(0f, _sealBounceSfxCooldown - dt);

            if (IsInIntroSequence)
            {
                // Allow skipping after 0.30s with Enter/Return (or Space after 0.55s) so repeats stay snappy!
                if (_introElapsed > 0.30f &&
                    Keyboard.current != null &&
                    (Keyboard.current.enterKey.wasPressedThisFrame ||
                     Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
                     (_introElapsed > 0.55f && Keyboard.current.spaceKey.wasPressedThisFrame)))
                {
                    SkipIntroToActiveFight();
                    return;
                }

                UpdateIntroSequence(dt);
            }
            else if (_stage == BossEntranceStage.ActiveFight)
            {
                UpdateActiveFightFeel(dt);
            }

            EnforceArenaSealOnPlayer();
            RenderSealVisuals(dt);
        }

        private void UpdateIntroSequence(float dt)
        {
            _introElapsed += dt;
            BossEntranceStage evalStage = BossEntranceTimeline.EvaluateStage(_introElapsed, out float stageT);

            if (!_musicStarted && _introElapsed >= BossEntranceTimeline.MusicKickTime)
            {
                _musicStarted = true;
                GlassfallAudioDirector.StartBossMusic(_worldIndex);
            }

            if (evalStage != _stage)
            {
                if (evalStage == BossEntranceStage.ActiveFight)
                {
                    TransitionToActiveFight();
                    return;
                }

                _stage = evalStage;
                EnterStage(_stage);
            }

            float baseOrtho = _cameraFollow != null ? _cameraFollow.BaseOrthoSize : 5.4f;
            Vector2 bossPos = _boss.transform.position;

            switch (_stage)
            {
                case BossEntranceStage.NoWayBack:
                {
                    _sealOpenAnim01 = Mathf.Clamp01(stageT * 1.4f);
                    _letterbox01 = Mathf.MoveTowards(_letterbox01, 0.55f, dt * 1.6f);
                    _vignette01 = Mathf.MoveTowards(_vignette01, 0.42f, dt * 1.4f);

                    Vector2 mid = Vector2.Lerp(_playerStandPos, _arenaCenter, 0.55f);
                    _cameraFollow?.SetBossCinematicOverride(mid, baseOrtho * 1.06f, sharpness: 4.5f, clampToBounds: true);
                    break;
                }

                case BossEntranceStage.BuildUp:
                {
                    _sealOpenAnim01 = 1f;
                    _letterbox01 = Mathf.MoveTowards(_letterbox01, 0.85f, dt * 1.5f);
                    _vignette01 = Mathf.MoveTowards(_vignette01, 0.68f, dt * 1.2f);

                    // Escalating low rumble + trembling arena dust
                    float rumble01 = Mathf.Lerp(0.28f, 0.92f, stageT);
                    GlassfallAudioDirector.SetBossRumbleIntensity(rumble01);
                    _cameraFeedback?.SetContinuousRumble(Mathf.Lerp(0.018f, 0.068f, stageT * stageT));

                    // Pull camera slowly toward the empty boss arena focal point
                    Vector2 focus = Vector2.Lerp(_arenaCenter, bossPos, SmoothStep(stageT) * 0.65f);
                    _cameraFollow?.SetBossCinematicOverride(focus, Mathf.Lerp(baseOrtho * 1.04f, baseOrtho * 0.88f, stageT), sharpness: 3.4f, clampToBounds: true);

                    if (_introElapsed >= _nextDustBurstTime)
                    {
                        _nextDustBurstTime = _introElapsed + Mathf.Lerp(0.18f, 0.09f, stageT);
                        CombatVfxDirector.GetOrCreate()?.PlayBossArenaLooseDust(
                            _arenaCenter,
                            _arenaRadius * 0.92f,
                            _palette.DustColor,
                            count: 4);
                    }

                    // Pulsing ground fissure ring at the empty spawn point before boss rises
                    DrawBuildupFissure(bossPos, stageT);
                    break;
                }

                case BossEntranceStage.Reveal:
                {
                    HideBuildupFissure();
                    _letterbox01 = Mathf.MoveTowards(_letterbox01, 1f, dt * 2.2f);
                    _vignette01 = Mathf.MoveTowards(_vignette01, 0.72f, dt * 1.4f);

                    // Stage 3: "Reveal it slowly. Start at the feet... and climb up to the face."
                    float climbT = SmoothStep(stageT);
                    Vector2 feetTarget = bossPos + new Vector2(0f, -1.18f);
                    Vector2 faceTarget = bossPos + new Vector2(0f, 0.58f);
                    Vector2 camTarget = Vector2.Lerp(feetTarget, faceTarget, climbT);
                    float revealOrtho = Mathf.Lerp(baseOrtho * 0.66f, baseOrtho * 0.72f, climbT);
                    _cameraFollow?.SetBossCinematicOverride(camTarget, revealOrtho, sharpness: 5.5f, clampToBounds: false);

                    // Reveal the exact untouched pixel-art sprite from bottom (0) to top (1)
                    float reveal01 = Mathf.Clamp01(stageT / 0.84f);
                    float silhouette01 = 1f - SmoothStep(Mathf.Clamp01((stageT - 0.35f) / 0.55f));
                    float apexFlash = stageT > 0.82f ? Mathf.Sin(((stageT - 0.82f) / 0.18f) * Mathf.PI) * 0.65f : 0f;
                    bool apexPose = stageT >= 0.82f;

                    _bossVisual?.SetIntroVisualOverride(
                        active: true,
                        reveal01: reveal01,
                        silhouette01: silhouette01,
                        roarFlash01: apexFlash,
                        scaleMultiplier: Mathf.Lerp(0.92f, 1.04f, climbT),
                        forceAttackPose: apexPose,
                        shakeOffset: Vector2.zero);

                    _cameraFeedback?.SetContinuousRumble(Mathf.Lerp(0.055f, 0.015f, stageT));
                    GlassfallAudioDirector.SetBossRumbleIntensity(Mathf.Lerp(0.75f, 0.20f, stageT));

                    if (stageT >= 0.82f && !_revealApexFlashed)
                    {
                        _revealApexFlashed = true;
                        _cameraFeedback?.PlayBossShake(0.11f, 0.22f, 36f);
                        CombatVfxDirector.GetOrCreate()?.PlayHitSparks(
                            bossPos + new Vector2(0f, 0.55f),
                            _palette.AccentColor,
                            count: 8,
                            speedScale: 1.1f);
                    }
                    break;
                }

                case BossEntranceStage.NameCard:
                {
                    _letterbox01 = Mathf.MoveTowards(_letterbox01, 0.92f, dt * 2f);
                    _vignette01 = Mathf.MoveTowards(_vignette01, 0.58f, dt * 1.4f);
                    _cameraFeedback?.SetContinuousRumble(0f);
                    GlassfallAudioDirector.StopBossRumble();

                    // Frame boss heroically while Name Card slams in
                    _cameraFollow?.SetBossCinematicOverride(
                        bossPos + new Vector2(0f, 0.18f),
                        baseOrtho * 0.86f,
                        sharpness: 5.0f,
                        clampToBounds: true);

                    _bossVisual?.SetIntroVisualOverride(
                        active: true,
                        reveal01: 1f,
                        silhouette01: 0f,
                        roarFlash01: stageT < 0.25f ? (1f - stageT / 0.25f) * 0.35f : 0f,
                        scaleMultiplier: 1.04f,
                        forceAttackPose: stageT < 0.45f,
                        shakeOffset: Vector2.zero);

                    // Impact beat right when the big Name Card lands at t=0.15
                    if (stageT >= 0.15f && !_nameSlamImpactFired)
                    {
                        _nameSlamImpactFired = true;
                        _cameraFeedback?.PlayBossShake(0.20f, 0.30f, 40f);
                        TriggerScreenFlash(_palette.AccentColor, 0.28f);
                        GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetNameSlamClip(), 0.98f, 0.98f, 1.02f);
                    }
                    break;
                }

                case BossEntranceStage.BossBarFill:
                {
                    _letterbox01 = Mathf.MoveTowards(_letterbox01, 0.78f, dt * 1.5f);
                    _vignette01 = Mathf.MoveTowards(_vignette01, 0.48f, dt * 1.2f);

                    Vector2 wideFrame = Vector2.Lerp(_playerStandPos, bossPos, 0.62f) + new Vector2(0f, -0.35f);
                    _cameraFollow?.SetBossCinematicOverride(wideFrame, baseOrtho * 0.98f, sharpness: 4.0f, clampToBounds: true);

                    float fill01 = BossEntranceTimeline.EvaluateBarFill01(stageT);
                    _bossVisual?.SetIntroVisualOverride(
                        active: true,
                        reveal01: 1f,
                        silhouette01: 0f,
                        roarFlash01: fill01 * 0.16f,
                        scaleMultiplier: Mathf.Lerp(1.02f, 1.08f, fill01),
                        forceAttackPose: false,
                        shakeOffset: Vector2.zero);

                    if (fill01 > 0.01f && fill01 < 0.99f && _introElapsed >= _nextBarTickTime)
                    {
                        _nextBarTickTime = _introElapsed + 0.105f;
                        float pitch = Mathf.Lerp(0.84f, 1.42f, fill01);
                        GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetBarTickClip(), 0.36f, pitch, pitch + 0.02f);
                    }

                    if (fill01 >= 0.995f && !_barLockFired)
                    {
                        _barLockFired = true;
                        _barLockFlashRemaining = 0.35f;
                        _cameraFeedback?.PlayBossShake(0.10f, 0.18f, 32f);
                        GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetBarLockClip(), 0.82f, 0.99f, 1.01f);
                    }
                    break;
                }

                case BossEntranceStage.ScaleAdvance:
                {
                    _letterbox01 = Mathf.MoveTowards(_letterbox01, 0.72f, dt * 1.6f);
                    _vignette01 = Mathf.MoveTowards(_vignette01, 0.44f, dt * 1.2f);

                    // Stage 7: "Now sell the size. Keep the camera low, and make every step shake the ground."
                    Vector2 lowFraming = Vector2.Lerp(_playerStandPos, bossPos, 0.45f) + new Vector2(0f, -0.82f);
                    _cameraFollow?.SetBossCinematicOverride(lowFraming, baseOrtho * 1.09f, sharpness: 4.5f, clampToBounds: true);

                    // 2 heavy advancing boss steps toward the player
                    Vector2 toPlayer = _playerStandPos - _bossStartPos;
                    Vector2 stepDir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector2.down;
                    float totalAdvance = Mathf.Min(1.35f, Mathf.Max(0.45f, toPlayer.magnitude - 3.0f));

                    // Stepped heavy gait curve (two distinct stomps at stageT=0.32 and stageT=0.78)
                    float stride1 = SmoothStep(Mathf.Clamp01(stageT / 0.32f));
                    float stride2 = SmoothStep(Mathf.Clamp01((stageT - 0.46f) / 0.32f));
                    float advance01 = (stride1 + stride2) * 0.5f;
                    Vector2 steppedPos = ClampInsideArena(_bossStartPos + stepDir * (totalAdvance * advance01), _arenaCenter, _arenaRadius - 1.1f);
                    _boss.transform.position = new Vector3(steppedPos.x, steppedPos.y, _boss.transform.position.z);

                    // Subtle lift & stomp weight animation
                    float lift1 = stageT < 0.32f ? Mathf.Sin((stageT / 0.32f) * Mathf.PI) : 0f;
                    float lift2 = (stageT >= 0.46f && stageT < 0.78f) ? Mathf.Sin(((stageT - 0.46f) / 0.32f) * Mathf.PI) : 0f;
                    float lift = Mathf.Max(lift1, lift2);
                    _bossVisual?.SetIntroVisualOverride(
                        active: true,
                        reveal01: 1f,
                        silhouette01: 0f,
                        roarFlash01: 0f,
                        scaleMultiplier: 1.08f + lift * 0.07f,
                        forceAttackPose: false,
                        shakeOffset: new Vector2(0f, lift * 0.22f));

                    if (_introStepsFired == 0 && stageT >= 0.32f)
                    {
                        _introStepsFired = 1;
                        TriggerHeavyBossFootstep(steppedPos, strength01: 0.95f);
                    }
                    else if (_introStepsFired == 1 && stageT >= 0.78f)
                    {
                        _introStepsFired = 2;
                        TriggerHeavyBossFootstep(steppedPos, strength01: 1.05f);
                    }
                    break;
                }

                case BossEntranceStage.Roar:
                {
                    // Stage 8: "And the ROAR! Shake the screen, blast the dust out... and let the whole arena react."
                    const float recoilEnd = 0.20f;
                    Vector2 roarFrame = Vector2.Lerp(_playerStandPos, bossPos, 0.50f) + new Vector2(0f, -0.58f);

                    if (stageT < recoilEnd)
                    {
                        // Recoil coil-in anticipation
                        float u = stageT / recoilEnd;
                        _cameraFollow?.SetBossCinematicOverride(roarFrame, Mathf.Lerp(baseOrtho * 1.09f, baseOrtho * 0.96f, u), sharpness: 7.5f, clampToBounds: true);
                        _bossVisual?.SetIntroVisualOverride(
                            active: true,
                            reveal01: 1f,
                            silhouette01: 0f,
                            roarFlash01: u * 0.35f,
                            scaleMultiplier: Mathf.Lerp(1.08f, 0.88f, SmoothStep(u)),
                            forceAttackPose: false,
                            shakeOffset: new Vector2(0f, -0.14f * u));
                    }
                    else
                    {
                        float u = (stageT - recoilEnd) / (1f - recoilEnd);
                        if (!_roarFired)
                        {
                            _roarFired = true;
                            ExecuteClimacticBossRoar(bossPos);
                        }

                        // Retract letterbox and vignette smoothly during the second half of the roar
                        float openT = Mathf.Clamp01((u - 0.35f) / 0.65f);
                        _letterbox01 = Mathf.Lerp(0.72f, 0f, SmoothStep(openT));
                        _vignette01 = Mathf.Lerp(0.50f, 0f, SmoothStep(openT));

                        // Camera punches wider with the shockwave then eases into combat framing
                        float punchOrtho = baseOrtho * Mathf.Lerp(1.16f, 1.08f, SmoothStep(u));
                        _cameraFollow?.SetBossCinematicOverride(roarFrame, punchOrtho, sharpness: 6.5f, clampToBounds: true);

                        float roarDecay = 1f - SmoothStep(u);
                        float vibX = Mathf.Sin(_introElapsed * 74f) * 0.11f * roarDecay;
                        float vibY = Mathf.Cos(_introElapsed * 88f) * 0.08f * roarDecay;
                        _bossVisual?.SetIntroVisualOverride(
                            active: true,
                            reveal01: 1f,
                            silhouette01: 0f,
                            roarFlash01: roarDecay * 0.88f,
                            scaleMultiplier: Mathf.Lerp(1.24f, 1.04f, SmoothStep(u)),
                            forceAttackPose: true,
                            shakeOffset: new Vector2(vibX, vibY));
                    }
                    break;
                }
            }
        }

        private void EnterStage(BossEntranceStage stage)
        {
            if (stage == _lastStage)
                return;
            _lastStage = stage;

            switch (stage)
            {
                case BossEntranceStage.NoWayBack:
                    _sealPulseFlash = 1f;
                    _cameraFeedback?.PlayBossShake(0.18f, 0.34f, 36f);
                    GlassfallAudioDirector.PlayBossArenaSealForWorld(_worldIndex);
                    GlassfallAudioDirector.StartBossBarrierLoop(0.75f);
                    CombatVfxDirector.GetOrCreate()?.PlayBossSealCrumble(
                        _arenaCenter,
                        _arenaRadius,
                        _palette.PrimaryColor,
                        count: 20);
                    break;

                case BossEntranceStage.BuildUp:
                    _nextDustBurstTime = _introElapsed + 0.06f;
                    GlassfallAudioDirector.StartBossRumble(0.32f);
                    break;

                case BossEntranceStage.Reveal:
                    GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetRevealRiseClip(), 0.74f, 0.99f, 1.01f);
                    break;

                case BossEntranceStage.NameCard:
                    _nameSlamImpactFired = false;
                    break;

                case BossEntranceStage.BossBarFill:
                    _barLockFired = false;
                    _nextBarTickTime = _introElapsed + 0.12f;
                    break;

                case BossEntranceStage.ScaleAdvance:
                    _bossStartPos = _boss.transform.position;
                    _introStepsFired = 0;
                    break;

                case BossEntranceStage.Roar:
                    _roarFired = false;
                    break;
            }
        }

        private void ExecuteClimacticBossRoar(Vector2 bossPos)
        {
            // 1. Massive procedural roar audio + heavy screen shake + bright edge flash
            GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetBossRoarClip(_worldIndex), 1.0f, 0.98f, 1.02f);
            _cameraFeedback?.PlayBossShake(0.34f, 0.68f, 44f);
            TriggerScreenFlash(_palette.AccentColor, 0.42f);

            // 2. Blast the dust & triple shockwave rings across the whole arena!
            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            vfx?.PlayBossRoarBlast(bossPos, _palette.PrimaryColor, _palette.AccentColor, _arenaRadius);

            // 3. Whole arena reacts: Arena Seal flares brightly!
            _sealPulseFlash = 1.25f;

            // 4. Player droplet physically feels the roar's wind shockwave (zero damage!)
            if (_splitSystem != null && _splitSystem.PrimaryController != null)
            {
                DropletController primary = _splitSystem.PrimaryController;
                Vector2 rel = (Vector2)primary.transform.position - bossPos;
                Vector2 pushDir = rel.sqrMagnitude > 0.01f ? rel.normalized : Vector2.down;
                Rigidbody2D rb = primary.GetComponent<Rigidbody2D>();
                if (rb != null)
                    rb.linearVelocity = pushDir * 4.4f;
                vfx?.PlayWaterSplashDroplets(primary.transform.position, 8, 1.2f);
            }

            // 5. Living window reacts: ripple condensation fog on World 1!
            if (_worldIndex == 0)
            {
                WindowFogWipeSystem fog = FindAnyObjectByType<WindowFogWipeSystem>();
                fog?.ResetFog(0.38f);
            }
        }

        private void TransitionToActiveFight()
        {
            _stage = BossEntranceStage.ActiveFight;
            _lastStage = BossEntranceStage.ActiveFight;
            _letterbox01 = 0f;
            _vignette01 = 0f;
            HideBuildupFissure();

            GlassfallAudioDirector.StopBossRumble();
            _cameraFeedback?.SetContinuousRumble(0f);
            _cameraFollow?.ClearBossCinematicOverride();

            if (_boss != null)
            {
                _boss.SetBossIntroLocked(false);
                _lastBossPosForSteps = _boss.transform.position;
                _cameraFollow?.SetBossCombatFraming(true, _boss.transform.position, lowBiasY: -0.52f, extraOrthoSize: 0.55f);
            }

            _bossVisual?.SetIntroVisualOverride(false, 1f, 0f, 0f, 1f, false, Vector2.zero);

            Action cb = _onIntroComplete;
            _onIntroComplete = null;
            cb?.Invoke();
        }

        private void UpdateActiveFightFeel(float dt)
        {
            if (_boss == null)
                return;

            Vector2 bossPos = _boss.transform.position;

            // Keep low-angle scale framing gently tracking the boss throughout combat (Stage 7)
            _cameraFollow?.SetBossCombatFraming(true, bossPos, lowBiasY: -0.48f, extraOrthoSize: 0.55f);

            // Escalate boss music on Phase 2 Enrage!
            if (_boss.IsPhase2Enraged && !_wasBossEnraged)
            {
                _wasBossEnraged = true;
                GlassfallAudioDirector.SetBossMusicEnraged(true);
                GlassfallAudioDirector.PlayBossOneShot(BossAudioSynthesizer.GetBossRoarClip(_worldIndex), 0.92f, 1.08f, 1.12f);
                _cameraFeedback?.PlayBossShake(0.28f, 0.50f, 44f);
                _sealPulseFlash = 1.15f;
                CombatVfxDirector.GetOrCreate()?.PlayBossRoarBlast(
                    bossPos,
                    new Color(1f, 0.24f, 0.42f, 1f),
                    _palette.AccentColor,
                    _arenaRadius * 0.92f);
            }

            // Stage 7 ongoing combat weight: every heavy boss stride shakes the ground!
            float moved = Vector2.Distance(bossPos, _lastBossPosForSteps);
            _lastBossPosForSteps = bossPos;
            _combatStepAccum += moved;

            const float stepStrideWorldUnits = 1.65f;
            if (_combatStepAccum >= stepStrideWorldUnits)
            {
                _combatStepAccum -= stepStrideWorldUnits;
                float distToPlayer = Vector2.Distance(bossPos, GetPlayerFocusPosition());
                float proximity01 = Mathf.Clamp01(1f - distToPlayer / (_arenaRadius * 1.45f));
                float strength = Mathf.Lerp(0.32f, 0.72f, proximity01);
                TriggerHeavyBossFootstep(bossPos, strength);
            }
        }

        private void TriggerHeavyBossFootstep(Vector2 bossPos, float strength01)
        {
            _totalFootstepsFired++;
            Vector2 footPos = bossPos + new Vector2(0f, -0.78f);

            _bossVisual?.TriggerFootstepBounce(strength01);
            _cameraFeedback?.PlayBossShake(
                amplitude: Mathf.Lerp(0.055f, 0.145f, Mathf.Clamp01(strength01)),
                duration: 0.19f,
                frequency: 28f);
            CombatVfxDirector.GetOrCreate()?.PlayBossFootstepRipple(
                footPos,
                _palette.DustColor,
                scale: Mathf.Lerp(0.85f, 1.25f, Mathf.Clamp01(strength01)));
            GlassfallAudioDirector.PlayBossOneShot(
                BossAudioSynthesizer.GetFootstepThudClip(),
                Mathf.Lerp(0.42f, 0.86f, Mathf.Clamp01(strength01)),
                0.86f,
                0.98f);
        }

        private void ActivateArenaSeal()
        {
            BuildSealVisuals();
            _sealActive = true;
            _sealOpenAnim01 = 0f;
            _barrierHitFlash = 0f;
            _barrierEnrageSmooth = _wasBossEnraged ? 1f : 0f;
            _nextPerimeterEmberTime = 0f;

            Vector2 relPlayer = _playerStandPos - _arenaCenter;
            _sealStartAngle = relPlayer.sqrMagnitude > 0.01f
                ? Mathf.Atan2(relPlayer.y, relPlayer.x)
                : -Mathf.PI * 0.5f;

            bool useShaderBarrier = _barrierQuad != null && _barrierMat != null;
            if (useShaderBarrier)
            {
                _barrierQuad.enabled = true;
                UpdateBarrierQuadTransformAndUniforms(0f);
            }

            // Use procedural LineRenderers only as fallback if custom shader is unavailable
            if (_sealOuterRing != null) _sealOuterRing.enabled = !useShaderBarrier;
            if (_sealInnerRing != null) _sealInnerRing.enabled = !useShaderBarrier;
            if (_sealRunes != null)
            {
                for (int i = 0; i < _sealRunes.Length; i++)
                {
                    if (_sealRunes[i] != null)
                        _sealRunes[i].enabled = !useShaderBarrier;
                }
            }
        }

        private void HideSealVisuals()
        {
            if (_barrierQuad != null) _barrierQuad.enabled = false;
            if (_sealOuterRing != null) _sealOuterRing.enabled = false;
            if (_sealInnerRing != null) _sealInnerRing.enabled = false;
            if (_sealRunes != null)
            {
                for (int i = 0; i < _sealRunes.Length; i++)
                {
                    if (_sealRunes[i] != null)
                        _sealRunes[i].enabled = false;
                }
            }
            HideBuildupFissure();
        }

        private void HideBuildupFissure()
        {
            if (_buildupCrackRing != null)
                _buildupCrackRing.enabled = false;
        }

        private void DrawBuildupFissure(Vector2 center, float stageT)
        {
            if (_buildupCrackRing == null)
                return;

            _buildupCrackRing.enabled = true;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 16f);
            float radius = Mathf.Lerp(1.65f, 0.85f, stageT) + pulse * 0.12f;
            Color col = Color.Lerp(_palette.PrimaryColor, _palette.AccentColor, stageT);
            col.a = Mathf.Lerp(0.28f, 0.92f, stageT);
            _buildupCrackRing.startColor = col;
            _buildupCrackRing.endColor = col;
            _buildupCrackRing.startWidth = Mathf.Lerp(0.04f, 0.14f, stageT);
            _buildupCrackRing.endWidth = _buildupCrackRing.startWidth;

            int count = _buildupCrackRing.positionCount;
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + Time.unscaledTime * 1.4f;
                float jag = (i % 2 == 0) ? 1.14f : 0.86f;
                _buildupCrackRing.SetPosition(i, new Vector3(
                    center.x + Mathf.Cos(a) * radius * jag,
                    center.y + Mathf.Sin(a) * radius * jag,
                    -0.04f));
            }
        }

        private void RenderSealVisuals(float dt)
        {
            if (!_sealActive)
                return;

            if (_barrierQuad != null && _barrierMat != null)
            {
                _barrierQuad.enabled = true;
                UpdateBarrierQuadTransformAndUniforms(dt);
                EmitAmbientBarrierParticles();
                return;
            }

            if (_sealOuterRing == null || _sealInnerRing == null)
                return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (_wasBossEnraged ? 6.5f : 3.2f));
            float radiusScale = Mathf.Lerp(1.18f, 1.0f, SmoothStep(_sealOpenAnim01));
            float rOuter = _arenaRadius * radiusScale;
            float rInner = (rOuter - 0.18f);

            Color baseCol = _wasBossEnraged
                ? new Color(0.92f, 0.32f, 0.42f, 1f)
                : _palette.PrimaryColor;
            Color outerCol = Color.Lerp(baseCol, Color.white, Mathf.Clamp01(_sealPulseFlash * 0.65f));
            outerCol.a = Mathf.Clamp01(0.42f + pulse * 0.18f + _sealPulseFlash * 0.42f);

            Color innerCol = Color.Lerp(_palette.AccentColor, Color.white, Mathf.Clamp01(_sealPulseFlash * 0.5f));
            innerCol.a = Mathf.Clamp01(0.16f + pulse * 0.10f + _sealPulseFlash * 0.30f);

            float outerW = 0.10f + _sealPulseFlash * 0.12f;
            float innerW = 0.045f + _sealPulseFlash * 0.05f;

            _sealOuterRing.startColor = outerCol;
            _sealOuterRing.endColor = outerCol;
            _sealOuterRing.startWidth = outerW;
            _sealOuterRing.endWidth = outerW;

            _sealInnerRing.startColor = innerCol;
            _sealInnerRing.endColor = innerCol;
            _sealInnerRing.startWidth = innerW;
            _sealInnerRing.endWidth = innerW;

            for (int i = 0; i < SealSegments; i++)
            {
                float a = (i / (float)SealSegments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);
                _sealOuterRing.SetPosition(i, new Vector3(_arenaCenter.x + cos * rOuter, _arenaCenter.y + sin * rOuter, -0.04f));
                _sealInnerRing.SetPosition(i, new Vector3(_arenaCenter.x + cos * rInner, _arenaCenter.y + sin * rInner, -0.04f));
            }

            // Perimeter crystalline lock-gates ("NO WAY BACK" runes)
            if (_sealRunes != null)
            {
                float spin = Time.unscaledTime * 0.14f;
                for (int i = 0; i < _sealRunes.Length; i++)
                {
                    LineRenderer rune = _sealRunes[i];
                    if (rune == null) continue;
                    float a = spin + (i / (float)_sealRunes.Length) * Mathf.PI * 2f;
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 p0 = _arenaCenter + dir * (rOuter - 0.36f);
                    Vector2 p1 = _arenaCenter + dir * (rOuter + 0.24f);
                    rune.startWidth = 0.085f + _sealPulseFlash * 0.06f;
                    rune.endWidth = 0.03f;
                    rune.startColor = outerCol;
                    rune.endColor = innerCol;
                    rune.SetPosition(0, new Vector3(p0.x, p0.y, -0.05f));
                    rune.SetPosition(1, new Vector3(p1.x, p1.y, -0.05f));
                }
            }
        }

        private void EnforceArenaSealOnPlayer()
        {
            if (!_sealActive || _splitSystem == null)
                return;

            EnforceSealOnDroplet(_splitSystem.PrimaryController);
            if (_splitSystem.IsSplit)
                EnforceSealOnDroplet(_splitSystem.MirrorController);
        }

        private void EnforceSealOnDroplet(DropletController droplet)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            Vector2 pos = droplet.transform.position;
            Vector2 rel = pos - _arenaCenter;
            float dist = rel.magnitude;
            float maxDist = Mathf.Max(1.5f, _arenaRadius - Mathf.Max(0.35f, droplet.CurrentRadius + 0.15f));
            if (dist <= maxDist)
                return;

            Vector2 normalOut = dist > 0.001f ? rel / dist : Vector2.right;
            Vector2 clamped = _arenaCenter + normalOut * maxDist;
            droplet.transform.position = new Vector3(clamped.x, clamped.y, droplet.transform.position.z);

            Rigidbody2D rb = droplet.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = clamped;
                float outVel = Vector2.Dot(rb.linearVelocity, normalOut);
                if (outVel > 0f)
                    rb.linearVelocity -= normalOut * (outVel * 1.45f + 1.2f);
            }

            if (_sealBounceSfxCooldown <= 0f && _stage == BossEntranceStage.ActiveFight)
            {
                _sealBounceSfxCooldown = 0.28f;
                _sealPulseFlash = Mathf.Max(_sealPulseFlash, 0.72f);
                _barrierHitAngle = Mathf.Atan2(normalOut.y, normalOut.x);
                _barrierHitFlash = 1.0f;

                Color sparkPrimary = _worldIndex == 2
                    ? new Color(1.65f, 0.52f, 0.14f, 1f)
                    : _palette.PrimaryColor;
                Color sparkAccent = _worldIndex == 2
                    ? new Color(1.75f, 1.35f, 0.45f, 1f)
                    : _palette.AccentColor;
                CombatVfxDirector.GetOrCreate()?.PlayBarrierContactSparks(
                    _arenaCenter + normalOut * _arenaRadius,
                    -normalOut,
                    sparkPrimary,
                    sparkAccent);
                GlassfallAudioDirector.PlayBossBarrierBounce();
            }
        }

        private void UpdateBarrierQuadTransformAndUniforms(float dt)
        {
            if (_barrierQuad == null || _barrierMat == null)
                return;

            float worldDiam = (_arenaRadius / BarrierRadiusUv) * 2.0f;
            _barrierQuad.transform.position = new Vector3(_arenaCenter.x, _arenaCenter.y, -0.045f);
            _barrierQuad.transform.localScale = new Vector3(worldDiam, worldDiam, 1f);

            float targetEnrage = _wasBossEnraged ? 1f : 0f;
            _barrierEnrageSmooth = Mathf.MoveTowards(_barrierEnrageSmooth, targetEnrage, dt * 1.4f);

            // Compute closest player droplet proximity & angle so the barrier reacts locally as you approach
            float playerProximity = 0f;
            float playerAngle = _sealStartAngle;
            if (_splitSystem != null)
            {
                EvaluateDropletBarrierProximity(_splitSystem.PrimaryController, ref playerProximity, ref playerAngle);
                if (_splitSystem.IsSplit)
                    EvaluateDropletBarrierProximity(_splitSystem.MirrorController, ref playerProximity, ref playerAngle);
            }

            float sealProg = _stage == BossEntranceStage.NoWayBack
                ? SmoothStep(_sealOpenAnim01)
                : 1f;

            _barrierMat.SetFloat(BarrierThemeModeId, _worldIndex);
            _barrierMat.SetColor(BarrierPrimaryColorId, _palette.PrimaryColor);
            _barrierMat.SetColor(BarrierAccentColorId, _palette.AccentColor);
            _barrierMat.SetFloat(BarrierSealProgressId, sealProg);
            _barrierMat.SetFloat(BarrierSealStartAngleId, _sealStartAngle);
            _barrierMat.SetFloat(BarrierEnrage01Id, _barrierEnrageSmooth);
            _barrierMat.SetFloat(BarrierHitAngleId, _barrierHitAngle);
            _barrierMat.SetFloat(BarrierHitFlashId, Mathf.Max(_barrierHitFlash, _sealPulseFlash * 0.45f));
            _barrierMat.SetFloat(BarrierPlayerAngleId, playerAngle);
            _barrierMat.SetFloat(BarrierPlayerProximityId, playerProximity);
            _barrierMat.SetFloat(BarrierOpacityId, 1f);
            _barrierMat.SetFloat(BarrierRadiusUvId, BarrierRadiusUv);
        }

        private void EvaluateDropletBarrierProximity(
            DropletController droplet,
            ref float bestProx,
            ref float bestAngle)
        {
            if (droplet == null || !droplet.gameObject.activeInHierarchy)
                return;

            Vector2 rel = (Vector2)droplet.transform.position - _arenaCenter;
            float dist = rel.magnitude;
            float distToWall = Mathf.Max(0f, _arenaRadius - dist);
            float prox = Mathf.Clamp01(1f - distToWall / 2.25f);
            if (prox > bestProx)
            {
                bestProx = prox;
                if (dist > 0.001f)
                    bestAngle = Mathf.Atan2(rel.y, rel.x);
            }
        }

        private void EmitAmbientBarrierParticles()
        {
            if (!Application.isPlaying || Time.unscaledTime < _nextPerimeterEmberTime)
                return;

            CombatVfxDirector vfx = CombatVfxDirector.GetOrCreate();
            if (vfx == null)
                return;

            bool igniting = _stage == BossEntranceStage.NoWayBack && _sealOpenAnim01 < 0.98f;
            _nextPerimeterEmberTime = Time.unscaledTime + (igniting ? 0.055f : (_wasBossEnraged ? 0.13f : 0.20f));

            Color emberCol = _worldIndex == 0
                ? new Color(0.75f, 1.38f, 1.65f, 0.92f)
                : _worldIndex == 1
                    ? (UnityEngine.Random.value > 0.5f ? new Color(1.55f, 0.36f, 1.35f, 0.92f) : new Color(0.32f, 1.48f, 1.65f, 0.92f))
                    : (UnityEngine.Random.value > 0.35f ? new Color(1.68f, 0.62f, 0.14f, 0.95f) : new Color(0.65f, 1.15f, 1.75f, 0.92f));

            if (igniting)
            {
                // Sparks blazing right at the twin closing ignition heads!
                float sweepAngle = SmoothStep(_sealOpenAnim01) * Mathf.PI;
                for (int side = -1; side <= 1; side += 2)
                {
                    float headA = _sealStartAngle + side * sweepAngle;
                    Vector2 headPos = _arenaCenter + new Vector2(Mathf.Cos(headA), Mathf.Sin(headA)) * _arenaRadius;
                    vfx.PlayHitSparks(headPos, emberCol, 2, 0.95f);
                }
            }
            else
            {
                // Gentle living perimeter sparks / frost flakes / flames around the circle
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 pos = _arenaCenter + dir * (_arenaRadius + UnityEngine.Random.Range(-0.12f, 0.28f));
                vfx.PlayHitSparks(pos, emberCol, 1, 0.55f);
            }
        }

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (PauseMenuOverlay.IsPaused || RunSummaryOverlay.IsSummaryOpen)
                return;

            EnsureGuiStyles();

            // Part 3 Step 11: Celebratory "BOSS YENİLDİ! + ÇEKİRDEK KAZANILDI!" banner (persists briefly after boss defeat!)
            if (_victoryBannerRemaining > 0.01f)
            {
                DrawBossVictoryBanner();
            }

            if (_stage == BossEntranceStage.Inactive)
                return;

            // Subtle atmospheric vignette during buildup/reveal/roar
            if (_vignette01 > 0.01f && _vignetteTex != null)
            {
                Color prev = GUI.color;
                GUI.color = new Color(0.01f, 0.02f, 0.05f, _vignette01 * 0.72f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignetteTex, ScaleMode.StretchToFill, true);
                GUI.color = prev;
            }

            // Sleek cinematic letterbox bars during intro
            if (_letterbox01 > 0.005f)
            {
                float barH = Mathf.Round(Screen.height * 0.088f * _letterbox01);
                Color prev = GUI.color;
                GUI.color = new Color(0.01f, 0.02f, 0.04f, 0.94f * _letterbox01);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, barH), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - barH, Screen.width, barH), Texture2D.whiteTexture);

                // Thin glowing accent hairline along inner letterbox edge
                GUI.color = new Color(_palette.PrimaryColor.r, _palette.PrimaryColor.g, _palette.PrimaryColor.b, 0.35f * _letterbox01);
                GUI.DrawTexture(new Rect(0f, barH - 1.5f, Screen.width, 1.5f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - barH, Screen.width, 1.5f), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            // Stage 4: BIG slamming Boss Name Card!
            if (_stage == BossEntranceStage.NameCard)
            {
                BossEntranceTimeline.EvaluateStage(_introElapsed, out float stageT);
                DrawBigBossNameCard(stageT);
            }

            // Stage 1 subtle sealed-arena callout
            if (_stage == BossEntranceStage.NoWayBack)
            {
                BossEntranceTimeline.EvaluateStage(_introElapsed, out float stageT);
                DrawArenaSealedTag(stageT);
            }

            // Impact / Roar screen flash
            if (_screenFlashAlpha > 0.005f)
            {
                Color prev = GUI.color;
                GUI.color = new Color(_screenFlashColor.r, _screenFlashColor.g, _screenFlashColor.b, _screenFlashAlpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            // Unobtrusive skip hint after 1.0s of intro
            if (IsInIntroSequence && _introElapsed > 1.0f)
            {
                Color prev = GUI.color;
                GUI.color = new Color(0.85f, 0.92f, 1f, 0.55f);
                GUI.Label(
                    new Rect(Screen.width - 170f, Screen.height - 32f, 154f, 22f),
                    "[Enter] Geç",
                    _skipHintStyle);
                GUI.color = prev;
            }
        }

        private void DrawBossVictoryBanner()
        {
            float alpha = _victoryBannerRemaining < 0.65f
                ? Mathf.Clamp01(_victoryBannerRemaining / 0.65f)
                : 1f;
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.24f;
            float cardW = Mathf.Min(640f, Screen.width * 0.78f);
            const float cardH = 112f;
            Rect card = new Rect(cx - cardW * 0.5f, cy - cardH * 0.5f, cardW, cardH);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.94f);
            GlassUiTheme.DrawGlassPanel(card, _victoryAccentColor, topAccent: true);

            Rect titleR = new Rect(card.x + 14f, card.y + 12f, card.width - 28f, 44f);
            GUI.color = new Color(0f, 0f, 0f, 0.80f * alpha);
            GUI.Label(new Rect(titleR.x + 2f, titleR.y + 2f, titleR.width, titleR.height), "BOSS YENİLDİ!", _bigTitleStyle);
            GUI.color = new Color(1f, 0.92f, 0.42f, alpha);
            GUI.Label(titleR, "BOSS YENİLDİ!", _bigTitleStyle);

            Rect relicPill = new Rect(cx - 185f, card.y + 58f, 370f, 24f);
            GlassUiTheme.DrawGlassPill(relicPill, _victoryAccentColor, alpha, 0.34f);
            GUI.color = new Color(1f, 0.98f, 0.90f, alpha);
            GUI.Label(relicPill, $"★ {_victoryRelicName} KAZANILDI!", _badgeStyle);

            Rect exitR = new Rect(card.x + 14f, card.y + 84f, card.width - 28f, 20f);
            GUI.color = new Color(0.55f, 0.98f, 0.92f, 0.92f * alpha);
            GUI.Label(exitR, "ÇIKIŞ YOLU AÇILDI  ·  TAM ARINMA & ÇIĞ AKIŞI DOLDU", _subtitleStyle);
            GUI.color = prev;
        }

        private void HideArenaCracks()
        {
            if (_arenaCrackLines == null) return;
            for (int i = 0; i < _arenaCrackLines.Length; i++)
            {
                if (_arenaCrackLines[i] != null)
                    _arenaCrackLines[i].enabled = false;
            }
        }

        private void HideExitSteppingStones()
        {
            if (_exitSteppingStones == null) return;
            for (int i = 0; i < _exitSteppingStones.Length; i++)
            {
                if (_exitSteppingStones[i] != null)
                    _exitSteppingStones[i].enabled = false;
            }
        }

        private void RenderExitSteppingStones()
        {
            if (_exitSteppingStones == null) return;
            float fade = Mathf.Clamp01(_exitPathRemaining / 1.0f);
            for (int i = 0; i < _exitSteppingStones.Length; i++)
            {
                LineRenderer lr = _exitSteppingStones[i];
                if (lr == null) continue;
                lr.enabled = true;
                Vector2 stoneCenter = _exitPathOrigin + _exitPathDirection * (_arenaRadius * 0.45f + i * 1.45f);
                float r = Mathf.Lerp(0.75f, 0.52f, i / (float)_exitSteppingStones.Length);
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f - i * 0.9f);
                Color c = new Color(0.35f, 0.98f, 0.88f, 0.85f * fade * pulse);
                lr.startColor = c;
                lr.endColor = c;
                lr.startWidth = 0.08f;
                lr.endWidth = 0.08f;
                int segs = lr.positionCount;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    lr.SetPosition(s, new Vector3(stoneCenter.x + Mathf.Cos(a) * r, stoneCenter.y + Mathf.Sin(a) * r, -0.03f));
                }
            }
        }

        private void DrawArenaSealedTag(float stageT)
        {
            float alpha = Mathf.Sin(Mathf.Clamp01(stageT) * Mathf.PI);
            if (alpha <= 0.02f)
                return;

            const float w = 290f;
            const float h = 32f;
            Rect pill = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.15f, w, h);
            Color prev = GUI.color;
            GlassUiTheme.DrawGlassPill(pill, _palette.AccentColor, alpha, 0.20f);
            GUI.color = new Color(1f, 0.94f, 0.86f, alpha);
            GUI.Label(pill, "ARENA MÜHÜRLENDİ  ·  KAÇIŞ YOK", _badgeStyle);
            GUI.color = prev;
        }

        private void DrawBigBossNameCard(float stageT)
        {
            float scale = BossEntranceTimeline.EvaluateNameCardSlamScale(stageT);
            float alpha = stageT < 0.10f
                ? stageT / 0.10f
                : stageT > 0.80f
                    ? 1f - (stageT - 0.80f) / 0.20f
                    : 1f;
            alpha = Mathf.Clamp01(alpha);

            // Smoothly rise toward top HUD boss bar position during exit fade
            float dockT = stageT > 0.72f ? SmoothStep((stageT - 0.72f) / 0.28f) : 0f;
            float centerX = Screen.width * 0.5f;
            float centerY = Mathf.Lerp(Screen.height * 0.34f, 52f, dockT);

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            // Horizontal sweeping energy slash line behind the title
            float slashWidth = Screen.width * Mathf.Lerp(0.10f, 0.74f, SmoothStep(Mathf.Clamp01(stageT / 0.30f)));
            GUI.color = new Color(_palette.AccentColor.r, _palette.AccentColor.g, _palette.AccentColor.b, 0.65f * alpha);
            GUI.DrawTexture(new Rect(centerX - slashWidth * 0.5f, centerY + 18f, slashWidth, 3f), Texture2D.whiteTexture);
            GUI.color = new Color(_palette.PrimaryColor.r, _palette.PrimaryColor.g, _palette.PrimaryColor.b, 0.35f * alpha);
            GUI.DrawTexture(new Rect(centerX - slashWidth * 0.62f, centerY - 40f, slashWidth * 1.24f, 2f), Texture2D.whiteTexture);

            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(centerX, centerY));

            // Dramatic dark frosted backdrop strip behind the big title
            float cardW = Mathf.Min(760f, Screen.width * 0.84f);
            float cardH = 114f;
            Rect cardRect = new Rect(centerX - cardW * 0.5f, centerY - cardH * 0.5f, cardW, cardH);
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.92f);
            GlassUiTheme.DrawGlassPanel(cardRect, _palette.AccentColor, topAccent: true);

            // Bold "BOSS" / "FİNAL BOSS" badge pill
            float badgeW = _palette.BadgeText.Length > 5 ? 128f : 86f;
            Rect badgeRect = new Rect(centerX - badgeW * 0.5f, cardRect.y + 10f, badgeW, 24f);
            GlassUiTheme.DrawGlassPill(badgeRect, _palette.AccentColor, alpha, 0.38f);
            GUI.color = new Color(1f, 0.98f, 0.92f, alpha);
            GUI.Label(badgeRect, _palette.BadgeText, _badgeStyle);

            // HUGE Boss Title with crisp drop shadow
            Rect titleRect = new Rect(cardRect.x + 12f, cardRect.y + 34f, cardRect.width - 24f, 52f);
            GUI.color = new Color(0f, 0f, 0f, 0.82f * alpha);
            GUI.Label(new Rect(titleRect.x + 3f, titleRect.y + 3f, titleRect.width, titleRect.height), _palette.DisplayName, _bigTitleStyle);
            GUI.color = new Color(1f, 0.98f, 0.95f, alpha);
            GUI.Label(titleRect, _palette.DisplayName, _bigTitleStyle);

            // Subtitle beneath
            Rect subRect = new Rect(cardRect.x + 16f, cardRect.y + 84f, cardRect.width - 32f, 22f);
            GUI.color = new Color(_palette.PrimaryColor.r, _palette.PrimaryColor.g, _palette.PrimaryColor.b, 0.95f * alpha);
            GUI.Label(subRect, _palette.Subtitle, _subtitleStyle);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private void TriggerScreenFlash(Color color, float alpha)
        {
            _screenFlashColor = color;
            _screenFlashAlpha = Mathf.Max(_screenFlashAlpha, Mathf.Clamp01(alpha));
        }

        private void CacheSceneRefs(DropletSplitSystem splitSystem, Collider2D playableBounds)
        {
            _splitSystem = splitSystem != null ? splitSystem : FindAnyObjectByType<DropletSplitSystem>();
            _playableBounds = playableBounds;

            Camera cam = Camera.main;
            if (cam != null)
            {
                _cameraFollow = cam.GetComponent<WorldCameraFollow>();
                _cameraFeedback = cam.GetComponent<CameraFeedbackTarget>();
            }
            if (_cameraFollow == null)
                _cameraFollow = FindAnyObjectByType<WorldCameraFollow>();
            if (_cameraFeedback == null)
                _cameraFeedback = FindAnyObjectByType<CameraFeedbackTarget>();
        }

        private Vector2 GetPlayerFocusPosition()
        {
            if (_splitSystem == null || _splitSystem.PrimaryTransform == null)
                return Vector2.zero;

            Vector2 pos = _splitSystem.PrimaryTransform.position;
            if (_splitSystem.IsSplit && _splitSystem.MirrorTransform != null)
                pos = Vector2.Lerp(pos, _splitSystem.MirrorTransform.position, 0.5f);
            return pos;
        }

        public static void ComputeArenaSealGeometry(
            Vector2 bossPos,
            Vector2 playerPos,
            Collider2D playableBounds,
            out Vector2 arenaCenter,
            out float arenaRadius)
        {
            Vector2 mid = Vector2.Lerp(bossPos, playerPos, 0.42f);
            float dist = Vector2.Distance(bossPos, playerPos);
            arenaRadius = Mathf.Clamp(Mathf.Max(DefaultArenaRadius, dist * 0.72f + 2.6f), 6.2f, 9.2f);
            arenaCenter = mid;

            if (playableBounds != null)
            {
                Bounds b = playableBounds.bounds;
                float maxAllowedR = Mathf.Min(b.extents.x, b.extents.y) - 0.35f;
                if (maxAllowedR > 1.8f)
                    arenaRadius = Mathf.Min(arenaRadius, maxAllowedR);

                float minX = b.min.x + arenaRadius * 0.55f;
                float maxX = b.max.x - arenaRadius * 0.55f;
                float minY = b.min.y + arenaRadius * 0.55f;
                float maxY = b.max.y - arenaRadius * 0.55f;

                arenaCenter.x = minX <= maxX ? Mathf.Clamp(arenaCenter.x, minX, maxX) : b.center.x;
                arenaCenter.y = minY <= maxY ? Mathf.Clamp(arenaCenter.y, minY, maxY) : b.center.y;
            }
        }

        private static Vector2 ClampInsideArena(Vector2 pos, Vector2 center, float maxRadius)
        {
            Vector2 rel = pos - center;
            float d = rel.magnitude;
            if (d <= maxRadius || d <= 0.0001f)
                return pos;
            return center + (rel / d) * maxRadius;
        }

        private void BuildSealVisuals()
        {
            if (_sealOuterRing != null || _barrierQuad != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            _sealMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            Shader barrierShader = Shader.Find(BarrierShaderName);
            if (barrierShader != null && barrierShader.isSupported)
            {
                _barrierMat = new Material(barrierShader) { hideFlags = HideFlags.HideAndDontSave };
                GameObject barrierObj = new GameObject("BossArenaBarrier_ElementalWall");
                barrierObj.transform.SetParent(transform, false);
                _barrierQuad = barrierObj.AddComponent<SpriteRenderer>();
                _barrierQuad.sprite = DropletPixelArtPresentation.GetOrCreateSharedQuadSprite();
                _barrierQuad.sharedMaterial = _barrierMat;
                if (SortingLayer.NameToID(DropletsSortingLayerName) != 0)
                {
                    _barrierQuad.sortingLayerName = DropletsSortingLayerName;
                    _barrierQuad.sortingOrder = 2;
                }
                else
                {
                    _barrierQuad.sortingOrder = 8;
                }
                _barrierQuad.enabled = false;
            }

            _sealOuterRing = CreateSealLine("BossArenaSeal_Outer", SealSegments, loop: true, order: 2);
            _sealInnerRing = CreateSealLine("BossArenaSeal_Inner", SealSegments, loop: true, order: 1);
            _buildupCrackRing = CreateSealLine("BossBuildUp_Fissure", 24, loop: true, order: 2);

            _sealRunes = new LineRenderer[SealRuneCount];
            for (int i = 0; i < SealRuneCount; i++)
                _sealRunes[i] = CreateSealLine($"BossArenaSeal_Gate_{i}", 2, loop: false, order: 3);

            _arenaCrackLines = new LineRenderer[ArenaCrackCount];
            for (int i = 0; i < ArenaCrackCount; i++)
                _arenaCrackLines[i] = CreateSealLine($"BossArenaBreakCrack_{i}", 5, loop: false, order: 1);

            _exitSteppingStones = new LineRenderer[ExitSteppingStoneCount];
            for (int i = 0; i < ExitSteppingStoneCount; i++)
                _exitSteppingStones[i] = CreateSealLine($"BossExitSteppingStone_{i}", 24, loop: true, order: 2);

            HideSealVisuals();
            HideArenaCracks();
            HideExitSteppingStones();
        }

        private LineRenderer CreateSealLine(string objName, int count, bool loop, int order)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.numCornerVertices = 2;
            lr.sharedMaterial = _sealMat;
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

        private void EnsureGuiStyles()
        {
            if (_bigTitleStyle == null)
            {
                _bigTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 38,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _bigTitleStyle.normal.textColor = Color.white;

                _badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _badgeStyle.normal.textColor = Color.white;

                _subtitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _subtitleStyle.normal.textColor = Color.white;

                _skipHintStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleRight
                };
                _skipHintStyle.normal.textColor = Color.white;
            }

            if (_vignetteTex == null)
                _vignetteTex = CreateVignetteTexture(128);
        }

        private static Texture2D CreateVignetteTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "BossCinematicVignette",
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
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.Clamp01((r - 0.52f) / 0.86f);
                    px[y * size + x] = new Color(1f, 1f, 1f, edge * edge);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float SmoothStep(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }
    }
}
