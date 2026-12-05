using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    public enum BossMoveKind
    {
        Slam = 0,
        Throw = 1,
        Sweep = 2
    }

    public enum BossBodyPart
    {
        FistsOrWings = 0,
        CrownOrTendrils = 1,
        Core = 2
    }

    public enum BossAnswerHint
    {
        SidestepOrSplit = 0,
        KeepMovingOut = 1,
        FlankOrSafeEye = 2
    }

    public enum BossFightState
    {
        Inactive = 0,
        Approach = 1,
        Windup = 2,
        Execute = 3,
        StepRecover = 4,
        PunishWindow = 5,
        Staggered = 6,
        PhaseTransition = 7,
        CoreBeam = 8,
        DesperationCharge = 9,
        Dying = 10
    }

    public enum BossHitZone
    {
        Armor = 0,
        CoreCrit = 1,
        StaggerCrit = 2
    }

    public enum BossPopupKind
    {
        ArmorChip = 0,
        CoreCrit = 1,
        StaggerCrit = 2,
        ClutchDodge = 3,
        StaggerBreak = 4,
        PunishOpen = 5,
        Immune = 6,
        CheckpointSaved = 7,
        DesperationInterrupted = 8
    }

    public readonly struct BossCoverPillar
    {
        public readonly Vector2 Position;
        public readonly float Radius;

        public BossCoverPillar(Vector2 position, float radius)
        {
            Position = position;
            Radius = Mathf.Max(0.35f, radius);
        }
    }

    public readonly struct BossHazardPatch
    {
        public readonly Vector2 Position;
        public readonly float Radius;
        public readonly float Remaining;
        public readonly float Duration;

        public BossHazardPatch(Vector2 position, float radius, float remaining, float duration)
        {
            Position = position;
            Radius = Mathf.Max(0.35f, radius);
            Remaining = Mathf.Max(0f, remaining);
            Duration = Mathf.Max(0.1f, duration);
        }

        public float Life01 => Mathf.Clamp01(Remaining / Duration);
    }

    public readonly struct BossFailureSnapshot
    {
        public readonly bool WasWorldBossFight;
        public readonly string BossDisplayName;
        public readonly float RemainingHp01;
        public readonly bool Phase2CheckpointReached;
        public readonly int WorldIndex;

        public BossFailureSnapshot(
            bool wasWorldBossFight,
            string bossDisplayName,
            float remainingHp01,
            bool phase2CheckpointReached,
            int worldIndex)
        {
            WasWorldBossFight = wasWorldBossFight;
            BossDisplayName = bossDisplayName ?? string.Empty;
            RemainingHp01 = Mathf.Clamp01(remainingHp01);
            Phase2CheckpointReached = phase2CheckpointReached;
            WorldIndex = worldIndex;
        }
    }

    public readonly struct BossCombatPopupEvent
    {
        public readonly Vector2 WorldPosition;
        public readonly string Text;
        public readonly BossPopupKind Kind;

        public BossCombatPopupEvent(Vector2 worldPosition, string text, BossPopupKind kind)
        {
            WorldPosition = worldPosition;
            Text = text;
            Kind = kind;
        }
    }

    public readonly struct BossMeteorStrike
    {
        public readonly Vector2 TargetPos;
        public readonly float DelayBeforeStart;
        public readonly float TelegraphDuration;
        public readonly float VisualRadius;
        public readonly float Elapsed;
        public readonly bool Detonated;

        public BossMeteorStrike(
            Vector2 targetPos,
            float delayBeforeStart,
            float telegraphDuration,
            float visualRadius,
            float elapsed,
            bool detonated)
        {
            TargetPos = targetPos;
            DelayBeforeStart = delayBeforeStart;
            TelegraphDuration = Mathf.Max(0.15f, telegraphDuration);
            VisualRadius = Mathf.Max(0.35f, visualRadius);
            Elapsed = elapsed;
            Detonated = detonated;
        }

        public bool IsStarted => Elapsed >= DelayBeforeStart;
        public float Progress01 => !IsStarted
            ? 0f
            : Mathf.Clamp01((Elapsed - DelayBeforeStart) / TelegraphDuration);
    }

    public readonly struct BossMoveSpec
    {
        public readonly BossMoveKind Kind;
        public readonly BossBodyPart SourceBodyPart;
        public readonly BossAnswerHint AnswerHint;
        public readonly string ShortLabel;
        public readonly float WindupSeconds;
        public readonly float ExecuteSeconds;
        public readonly float StepRecoverSeconds;
        public readonly float VisualRange;
        public readonly float VisualRadiusOrWidth;
        public readonly float SweepArcDegrees;
        public readonly int StrikeCount;
        public readonly float ContaminationDamage;
        public readonly float KnockbackSpeed;
        public readonly bool UsesCrossLaser;
        public readonly bool UsesHollowRing;

        public BossMoveSpec(
            BossMoveKind kind,
            BossBodyPart sourceBodyPart,
            BossAnswerHint answerHint,
            string shortLabel,
            float windupSeconds,
            float executeSeconds,
            float stepRecoverSeconds,
            float visualRange,
            float visualRadiusOrWidth,
            float sweepArcDegrees,
            int strikeCount,
            float contaminationDamage,
            float knockbackSpeed,
            bool usesCrossLaser = false,
            bool usesHollowRing = false)
        {
            Kind = kind;
            SourceBodyPart = sourceBodyPart;
            AnswerHint = answerHint;
            ShortLabel = shortLabel;
            WindupSeconds = windupSeconds;
            ExecuteSeconds = executeSeconds;
            StepRecoverSeconds = stepRecoverSeconds;
            VisualRange = visualRange;
            VisualRadiusOrWidth = visualRadiusOrWidth;
            SweepArcDegrees = sweepArcDegrees;
            StrikeCount = strikeCount;
            ContaminationDamage = contaminationDamage;
            KnockbackSpeed = knockbackSpeed;
            UsesCrossLaser = usesCrossLaser;
            UsesHollowRing = usesHollowRing;
        }
    }

    public readonly struct BossAnatomyLayout
    {
        public readonly Vector2 CoreLocalOffset;
        public readonly Vector2 LimbLocalOffset;
        public readonly Vector2 CrownLocalOffset;
        public readonly Color CoreGlowColor;
        public readonly Color TelegraphDangerColor;
        public readonly Color SafeZoneColor;

        public BossAnatomyLayout(
            Vector2 coreLocalOffset,
            Vector2 limbLocalOffset,
            Vector2 crownLocalOffset,
            Color coreGlowColor,
            Color telegraphDangerColor,
            Color safeZoneColor)
        {
            CoreLocalOffset = coreLocalOffset;
            LimbLocalOffset = limbLocalOffset;
            CrownLocalOffset = crownLocalOffset;
            CoreGlowColor = coreGlowColor;
            TelegraphDangerColor = telegraphDangerColor;
            SafeZoneColor = safeZoneColor;
        }
    }

    /// <summary>
    /// Pure deterministic ruleset adapting all 10 "Fair Boss Fight" principles
    /// to Glassfall's 3 World Bosses (Fog Warden, Neon Sovereign, Storm Apex):
    /// 1. The Move List (body-part mapped attacks per boss sprite)
    /// 2. The Tell (~0.85-1.10s readable wind-up)
    /// 3. The Warning (explicit ground danger zones)
    /// 4. New Answers (each attack demands a distinct player response)
    /// 5. The Spells (core glow beams/rings + growing shadows -> meteors)
    /// 6. The Pattern (repeatable 3-move learnable chain: SLAM -> THROW -> SWEEP)
    /// 7. The Dodge Window (forgiving 0.78x hitboxes + player split/merge i-frames)
    /// 8. The Punish (stuck recovery window after chain finisher)
    /// 9. The Weak Point (armored shell vs glowing core crits)
    /// 10. The Stagger (stagger bar -> boom -> collapsed free crit damage)
    /// </summary>
    public static class BossFairFightRules
    {
        // Step 7: Game is on the player's side — real hitboxes are smaller than visual tells.
        public const float ForgivingHitboxScale = 0.78f;
        public const float ForgivingPlayerHurtboxScale = 0.84f;
        public const float SplitDodgeSafeFramesSeconds = 0.34f;
        public const float SnapMergeDodgeSafeFramesSeconds = 0.26f;

        // Step 8: Punish Window after completing a 3-move pattern chain.
        public const float Phase1PunishDurationSeconds = 1.95f;
        public const float Phase2PunishDurationSeconds = 1.55f;
        public const float PunishBonusMultiplier = 1.25f;

        // Step 9: Weak Point (Core) vs Armored Outer Shell.
        public const float CoreWeakPointRadius = 0.56f;
        public const float CoreExposedPunishRadius = 0.98f;
        public const float ArmorDamageMultiplier = 0.40f;
        public const float CoreCritDamageMultiplier = 1.50f;
        public const float StaggerCritDamageMultiplier = 1.85f;
        public const float BossWetnessBonusScale = 0.50f;
        public const float BossBurstDamageScale = 0.55f;
        public const float BossSingleHitMaxHpFraction = 0.14f;

        // Step 10 (Part 2): Stagger bar tuning.
        public const float BaseStaggerThreshold = 100f;
        public const float StaggerThresholdStepPerBreak = 35f;
        public const float StaggerDurationSeconds = 3.25f;
        public const float StaggerDecayDelaySeconds = 4.5f;
        public const float StaggerDecayPerSecond = 8f;
        public const float CoreCritStaggerPerDamage = 3.0f;
        public const float ArmorStaggerPerDamage = 0.45f;
        public const float BurstCoreStaggerBonus = 18f;

        // Part 3 (The Finale — 11 steps) constants:
        // Step 1 & 2: Phase Marker (50% Checkpoint) + Immune Transition
        public const float Phase2HealthThreshold01 = 0.50f;
        public const float PhaseTransitionDurationSeconds = 2.15f;
        public const float CoverPillarRadius = 0.72f;

        // Step 3: Phase 2 Sweeping Core Beam (hide behind cover pillars!)
        public const float CoreBeamWindupSeconds = 0.95f;
        public const float CoreBeamSweepSeconds = 2.15f;
        public const float CoreBeamRange = 14.0f;
        public const float CoreBeamVisualHalfWidth = 0.44f;

        // Step 5: The Twist — Delayed Slam + Lingering Hazard Patches + Triple-Wave Throws
        public const float Phase2DelayedSlamExtraHoldSeconds = 0.42f;
        public const float LingeringHazardDurationSeconds = 4.0f;
        public const float LingeringHazardVisualRadius = 1.22f;

        // Step 6: Desperation — Low Health (<22%) Interruptible Big Attack
        public const float DesperationHealthThreshold01 = 0.22f;
        public const float DesperationChargeDurationSeconds = 4.5f;
        public const float DesperationInterruptRequiredHpFraction = 0.08f;
        public const float DesperationInterruptMinDamage = 2.6f;
        public const float DesperationBlastContamination = 0.28f;

        // Boss HP scaling per world (base maxHealth = 10 -> 120 / 155 / 195 HP for epic 35-70s fights!)
        public const float World1BossHpMultiplier = 12.0f;
        public const float World2BossHpMultiplier = 15.5f;
        public const float World3BossHpMultiplier = 19.5f;

        public static float GetWorldBossHpMultiplier(int worldIndex)
        {
            switch (Mathf.Clamp(worldIndex, 0, 2))
            {
                case 0: return World1BossHpMultiplier;
                case 1: return World2BossHpMultiplier;
                default: return World3BossHpMultiplier;
            }
        }

        public static float GetDesperationInterruptRequiredDamage(float effectiveMaxHealth)
        {
            return Mathf.Max(DesperationInterruptMinDamage, effectiveMaxHealth * DesperationInterruptRequiredHpFraction);
        }

        public static float ScaleWetnessMultiplierForBoss(float rawWetnessMultiplier)
        {
            return 1f + Mathf.Max(0f, rawWetnessMultiplier - 1f) * BossWetnessBonusScale;
        }

        // Step 8: Mercy — Last 20% health counts double!
        public const float MercyContaminationThreshold = 0.80f;
        public const float MercyDamageMultiplier = 0.50f;

        // Step 9 & 10: Final Hit (Slow-Mo -> Freeze -> Flash) + Piece-by-Piece Death + Core Out Last
        public const float FinalHitSlowMoDuration = 0.28f;
        public const float FinalHitFreezeDuration = 0.14f;
        public const float PieceByPieceCrumbleDuration = 1.18f;
        public const float CoreExtinguishDuration = 0.65f;
        public const float TotalDeathSequenceDuration =
            FinalHitSlowMoDuration +
            FinalHitFreezeDuration +
            PieceByPieceCrumbleDuration +
            CoreExtinguishDuration;

        public static string GetBossCoreRelicName(int worldIndex)
        {
            switch (Mathf.Clamp(worldIndex, 0, 2))
            {
                case 0: return "BUĞU ÇEKİRDEĞİ";
                case 1: return "NEON PRİZMA ÇEKİRDEĞİ";
                default: return "FIRTINA ÇEKİRDEĞİ";
            }
        }

        public static void ComputeCoverPillarPositions(
            Vector2 arenaCenter,
            float arenaRadius,
            out BossCoverPillar pillarLeft,
            out BossCoverPillar pillarRight)
        {
            float r = Mathf.Clamp(arenaRadius * 0.44f, 2.35f, 3.65f);
            pillarLeft = new BossCoverPillar(arenaCenter + new Vector2(-r, -0.35f), CoverPillarRadius);
            pillarRight = new BossCoverPillar(arenaCenter + new Vector2(r, 0.35f), CoverPillarRadius);
        }

        /// <summary>
        /// Step 3 (Part 3): Ray-circle occlusion for the Phase 2 sweeping Core Beam.
        /// If a solid Cover Pillar intersects the beam before maxRange, the beam stops
        /// cleanly at the pillar surface and shields anything hiding behind it!
        /// </summary>
        public static Vector2 EvaluateCoreBeamEndpointWithCover(
            Vector2 origin,
            Vector2 direction,
            float maxRange,
            BossCoverPillar[] pillars,
            int pillarCount,
            out bool blockedByCover)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            float bestDist = Mathf.Max(0.5f, maxRange);
            blockedByCover = false;

            if (pillars != null)
            {
                int n = Mathf.Min(pillarCount, pillars.Length);
                for (int i = 0; i < n; i++)
                {
                    BossCoverPillar p = pillars[i];
                    Vector2 toPillar = p.Position - origin;
                    float proj = Vector2.Dot(toPillar, dir);
                    if (proj <= 0.1f || proj >= bestDist)
                        continue;

                    Vector2 closest = origin + dir * proj;
                    float perpSq = (p.Position - closest).sqrMagnitude;
                    float r = p.Radius + 0.08f;
                    if (perpSq <= r * r)
                    {
                        float hitDist = Mathf.Max(0.25f, proj - Mathf.Sqrt(Mathf.Max(0f, r * r - perpSq)));
                        if (hitDist < bestDist)
                        {
                            bestDist = hitDist;
                            blockedByCover = true;
                        }
                    }
                }
            }

            return origin + dir * bestDist;
        }

        public static bool EvaluateCoreBeamHitOnPlayer(
            Vector2 playerPos,
            float playerRadius,
            Vector2 beamOrigin,
            Vector2 occludedBeamEnd,
            float visualHalfWidth)
        {
            float dist = Link.SplitLinkGeometry.DistancePointToSegment(playerPos, beamOrigin, occludedBeamEnd);
            float effectiveHalfW = Mathf.Max(0.12f, visualHalfWidth * ForgivingHitboxScale);
            float effectivePlayer = Mathf.Max(0.05f, playerRadius * ForgivingPlayerHurtboxScale);
            return dist <= effectiveHalfW + effectivePlayer;
        }

        private static readonly BossMoveSpec[][] BossPatterns =
        {
            // World 0: BUĞU KORUYUCUSU (Fog Warden) — Ice Mantis Scythes + Frost Wings + Amber Lantern Core
            new[]
            {
                new BossMoveSpec(
                    BossMoveKind.Slam,
                    BossBodyPart.FistsOrWings,
                    BossAnswerHint.SidestepOrSplit,
                    "TIRPAN ATILIMI",
                    windupSeconds: 0.95f,
                    executeSeconds: 0.42f,
                    stepRecoverSeconds: 0.62f,
                    visualRange: 4.35f,
                    visualRadiusOrWidth: 1.05f,
                    sweepArcDegrees: 0f,
                    strikeCount: 1,
                    contaminationDamage: 0.13f,
                    knockbackSpeed: 6.4f),
                new BossMoveSpec(
                    BossMoveKind.Throw,
                    BossBodyPart.CrownOrTendrils,
                    BossAnswerHint.KeepMovingOut,
                    "BUZ SAĞANAĞI",
                    windupSeconds: 0.92f,
                    executeSeconds: 1.25f,
                    stepRecoverSeconds: 0.55f,
                    visualRange: 5.4f,
                    visualRadiusOrWidth: 1.38f,
                    sweepArcDegrees: 0f,
                    strikeCount: 3,
                    contaminationDamage: 0.12f,
                    knockbackSpeed: 5.8f),
                new BossMoveSpec(
                    BossMoveKind.Sweep,
                    BossBodyPart.Core,
                    BossAnswerHint.FlankOrSafeEye,
                    "DON SÜPÜRÜŞÜ",
                    windupSeconds: 1.08f,
                    executeSeconds: 0.48f,
                    stepRecoverSeconds: 0.35f,
                    visualRange: 3.75f,
                    visualRadiusOrWidth: 3.75f,
                    sweepArcDegrees: 165f,
                    strikeCount: 1,
                    contaminationDamage: 0.15f,
                    knockbackSpeed: 7.2f)
            },

            // World 1: NEON HÜKÜMDARI (Neon Sovereign) — Mechanical Claws + Prism Crown + Star Core
            new[]
            {
                new BossMoveSpec(
                    BossMoveKind.Slam,
                    BossBodyPart.FistsOrWings,
                    BossAnswerHint.SidestepOrSplit,
                    "PENÇE ATILIMI",
                    windupSeconds: 0.90f,
                    executeSeconds: 0.40f,
                    stepRecoverSeconds: 0.58f,
                    visualRange: 4.65f,
                    visualRadiusOrWidth: 1.08f,
                    sweepArcDegrees: 0f,
                    strikeCount: 1,
                    contaminationDamage: 0.14f,
                    knockbackSpeed: 6.8f),
                new BossMoveSpec(
                    BossMoveKind.Throw,
                    BossBodyPart.CrownOrTendrils,
                    BossAnswerHint.KeepMovingOut,
                    "PRİZMA YAĞMURU",
                    windupSeconds: 0.88f,
                    executeSeconds: 1.40f,
                    stepRecoverSeconds: 0.52f,
                    visualRange: 5.8f,
                    visualRadiusOrWidth: 1.42f,
                    sweepArcDegrees: 0f,
                    strikeCount: 4,
                    contaminationDamage: 0.13f,
                    knockbackSpeed: 6.2f),
                new BossMoveSpec(
                    BossMoveKind.Sweep,
                    BossBodyPart.Core,
                    BossAnswerHint.FlankOrSafeEye,
                    "ÇAPRAZ LAZER",
                    windupSeconds: 1.12f,
                    executeSeconds: 0.56f,
                    stepRecoverSeconds: 0.35f,
                    visualRange: 14.0f,
                    visualRadiusOrWidth: 0.56f,
                    sweepArcDegrees: 0f,
                    strikeCount: 2,
                    contaminationDamage: 0.16f,
                    knockbackSpeed: 7.4f,
                    usesCrossLaser: true)
            },

            // World 2: FIRTINA ÇEKİRDEĞİ (Storm Apex) — Razor Crystal Wings + Tendrils + Singularity Core
            new[]
            {
                new BossMoveSpec(
                    BossMoveKind.Slam,
                    BossBodyPart.FistsOrWings,
                    BossAnswerHint.SidestepOrSplit,
                    "KANAT KESİŞİ",
                    windupSeconds: 0.88f,
                    executeSeconds: 0.38f,
                    stepRecoverSeconds: 0.55f,
                    visualRange: 4.95f,
                    visualRadiusOrWidth: 1.12f,
                    sweepArcDegrees: 0f,
                    strikeCount: 1,
                    contaminationDamage: 0.15f,
                    knockbackSpeed: 7.0f),
                new BossMoveSpec(
                    BossMoveKind.Throw,
                    BossBodyPart.CrownOrTendrils,
                    BossAnswerHint.KeepMovingOut,
                    "YILDIRIM SAĞANAĞI",
                    windupSeconds: 0.85f,
                    executeSeconds: 1.55f,
                    stepRecoverSeconds: 0.50f,
                    visualRange: 6.2f,
                    visualRadiusOrWidth: 1.48f,
                    sweepArcDegrees: 0f,
                    strikeCount: 4,
                    contaminationDamage: 0.14f,
                    knockbackSpeed: 6.8f),
                new BossMoveSpec(
                    BossMoveKind.Sweep,
                    BossBodyPart.Core,
                    BossAnswerHint.FlankOrSafeEye,
                    "ÇEKİRDEK DALGASI",
                    windupSeconds: 1.10f,
                    executeSeconds: 0.52f,
                    stepRecoverSeconds: 0.35f,
                    visualRange: 4.45f,
                    visualRadiusOrWidth: 1.75f, // inner safe eye radius!
                    sweepArcDegrees: 360f,
                    strikeCount: 1,
                    contaminationDamage: 0.16f,
                    knockbackSpeed: 7.6f,
                    usesHollowRing: true)
            }
        };

        public static BossMoveSpec[] GetPattern(int worldIndex)
        {
            int idx = Mathf.Clamp(worldIndex, 0, BossPatterns.Length - 1);
            return BossPatterns[idx];
        }

        public static BossMoveSpec GetPatternMove(int worldIndex, int stepIndex, bool isPhase2Enraged)
        {
            BossMoveSpec[] pattern = GetPattern(worldIndex);
            int safeStep = ((stepIndex % pattern.Length) + pattern.Length) % pattern.Length;
            BossMoveSpec baseSpec = pattern[safeStep];

            if (!isPhase2Enraged)
                return baseSpec;

            // Phase 2 stays 100% fair and readable (~0.75-0.96s wind-up), slightly snappier with +1 meteor drop.
            return new BossMoveSpec(
                baseSpec.Kind,
                baseSpec.SourceBodyPart,
                baseSpec.AnswerHint,
                baseSpec.ShortLabel,
                windupSeconds: Mathf.Max(0.74f, baseSpec.WindupSeconds * 0.86f),
                executeSeconds: baseSpec.ExecuteSeconds,
                stepRecoverSeconds: Mathf.Max(0.30f, baseSpec.StepRecoverSeconds * 0.84f),
                visualRange: baseSpec.VisualRange * 1.06f,
                visualRadiusOrWidth: baseSpec.VisualRadiusOrWidth,
                sweepArcDegrees: baseSpec.SweepArcDegrees,
                strikeCount: baseSpec.Kind == BossMoveKind.Throw ? baseSpec.StrikeCount + 1 : baseSpec.StrikeCount,
                contaminationDamage: Mathf.Min(0.20f, baseSpec.ContaminationDamage * 1.15f),
                knockbackSpeed: baseSpec.KnockbackSpeed * 1.08f,
                usesCrossLaser: baseSpec.UsesCrossLaser,
                usesHollowRing: baseSpec.UsesHollowRing);
        }

        public static BossAnatomyLayout GetAnatomyLayout(int worldIndex)
        {
            switch (Mathf.Clamp(worldIndex, 0, 2))
            {
                case 0: // Fog Warden: amber lantern chest core, wide ice scythes, frost antennae
                    return new BossAnatomyLayout(
                        coreLocalOffset: new Vector2(0f, -0.04f),
                        limbLocalOffset: new Vector2(0.72f, 0.12f),
                        crownLocalOffset: new Vector2(0f, 0.78f),
                        coreGlowColor: new Color(1f, 0.76f, 0.22f, 1f),
                        telegraphDangerColor: new Color(1f, 0.26f, 0.22f, 1f),
                        safeZoneColor: new Color(0.32f, 0.96f, 1f, 1f));
                case 1: // Neon Sovereign: bright star chest core, wide pauldrons/claws, floating prism crown
                    return new BossAnatomyLayout(
                        coreLocalOffset: new Vector2(0f, 0.04f),
                        limbLocalOffset: new Vector2(0.76f, -0.22f),
                        crownLocalOffset: new Vector2(0f, 0.86f),
                        coreGlowColor: new Color(0.36f, 0.98f, 1f, 1f),
                        telegraphDangerColor: new Color(1f, 0.20f, 0.42f, 1f),
                        safeZoneColor: new Color(0.34f, 0.98f, 0.86f, 1f));
                default: // Storm Apex: central blazing singularity core, razor crystal wings, crimson tendrils
                    return new BossAnatomyLayout(
                        coreLocalOffset: new Vector2(0f, 0.02f),
                        limbLocalOffset: new Vector2(0.84f, 0.28f),
                        crownLocalOffset: new Vector2(0f, -0.72f),
                        coreGlowColor: new Color(0.58f, 0.96f, 1f, 1f),
                        telegraphDangerColor: new Color(1f, 0.24f, 0.28f, 1f),
                        safeZoneColor: new Color(0.32f, 0.98f, 0.92f, 1f));
            }
        }

        public static float GetPunishDuration(bool isPhase2Enraged)
        {
            return isPhase2Enraged ? Phase2PunishDurationSeconds : Phase1PunishDurationSeconds;
        }

        public static float GetStaggerThresholdForBreakCount(int previousBreaks)
        {
            return BaseStaggerThreshold + Mathf.Max(0, previousBreaks) * StaggerThresholdStepPerBreak;
        }

        public static float GetForgivingHitRadius(float visualRadius)
        {
            return Mathf.Max(0.15f, visualRadius * ForgivingHitboxScale);
        }

        // Step 7: Forgiving circle hitbox check (smaller than visual warning circle).
        public static bool EvaluateForgivingCircleHit(
            Vector2 playerPos,
            float playerRadius,
            Vector2 hazardCenter,
            float visualRadius)
        {
            float effectiveHazardRadius = GetForgivingHitRadius(visualRadius);
            float effectivePlayerRadius = Mathf.Max(0.05f, playerRadius * ForgivingPlayerHurtboxScale);
            return Vector2.Distance(playerPos, hazardCenter) <= effectiveHazardRadius + effectivePlayerRadius;
        }

        // Step 7: Forgiving hollow ring check — inner eye is SAFE (encouraging diving inside!).
        public static bool EvaluateForgivingHollowRingHit(
            Vector2 playerPos,
            float playerRadius,
            Vector2 ringCenter,
            float innerSafeRadius,
            float outerVisualRadius)
        {
            float dist = Vector2.Distance(playerPos, ringCenter);
            float safeInner = Mathf.Max(0.4f, innerSafeRadius * 1.12f); // generous safe eye
            float effectiveOuter = GetForgivingHitRadius(outerVisualRadius);
            float effectivePlayer = Mathf.Max(0.05f, playerRadius * ForgivingPlayerHurtboxScale);
            return dist >= safeInner && dist <= effectiveOuter + effectivePlayer;
        }

        // Step 7: Forgiving crescent sweep check (for Frost Wing Sweep).
        public static bool EvaluateForgivingArcSweepHit(
            Vector2 playerPos,
            float playerRadius,
            Vector2 bossCenter,
            float sweepCenterAngleRad,
            float sweepArcDegrees,
            float visualRadius)
        {
            Vector2 delta = playerPos - bossCenter;
            float dist = delta.magnitude;
            float effectiveOuter = GetForgivingHitRadius(visualRadius);
            float effectivePlayer = Mathf.Max(0.05f, playerRadius * ForgivingPlayerHurtboxScale);
            if (dist > effectiveOuter + effectivePlayer)
                return false;

            // Very close behind/inside center is forgiving
            if (dist < 0.25f)
                return true;

            float angleToPlayer = Mathf.Atan2(delta.y, delta.x);
            float angleDeltaDeg = Mathf.Abs(Mathf.DeltaAngle(
                sweepCenterAngleRad * Mathf.Rad2Deg,
                angleToPlayer * Mathf.Rad2Deg));

            // Forgiving angular half-width (~86% of visual wedge)
            float effectiveHalfArc = (sweepArcDegrees * 0.5f) * 0.86f;
            return angleDeltaDeg <= effectiveHalfArc;
        }

        // Step 7: Forgiving cross-laser beam check.
        public static bool EvaluateForgivingCrossBeamHit(
            Vector2 playerPos,
            float playerRadius,
            Vector2 origin,
            float angleRad,
            float visualHalfWidth)
        {
            Vector2 dirA = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
            Vector2 dirB = new Vector2(-dirA.y, dirA.x);
            Vector2 rel = playerPos - origin;
            float distA = Mathf.Abs(rel.x * dirA.y - rel.y * dirA.x);
            float distB = Mathf.Abs(rel.x * dirB.y - rel.y * dirB.x);
            float effectiveHalfWidth = Mathf.Max(0.12f, visualHalfWidth * ForgivingHitboxScale);
            float effectivePlayer = Mathf.Max(0.05f, playerRadius * ForgivingPlayerHurtboxScale);
            return distA <= effectiveHalfWidth + effectivePlayer ||
                   distB <= effectiveHalfWidth + effectivePlayer;
        }

        // Step 9: Evaluate whether a Split-Link segment slices the exposed Core Weak Point or only the Armored Shell.
        public static BossHitZone EvaluateLinkHitZone(
            Vector2 linkStart,
            Vector2 linkEnd,
            Vector2 coreWorldPos,
            float extraPad,
            bool isPunishWindow,
            bool isStaggered)
        {
            if (isStaggered)
                return BossHitZone.StaggerCrit;

            float coreRadius = (isPunishWindow ? CoreExposedPunishRadius : CoreWeakPointRadius) + Mathf.Max(0f, extraPad);
            float distToCore = Link.SplitLinkGeometry.DistancePointToSegment(coreWorldPos, linkStart, linkEnd);
            return distToCore <= coreRadius ? BossHitZone.CoreCrit : BossHitZone.Armor;
        }

        public static BossHitZone EvaluateBurstHitZone(
            Vector2 burstCenter,
            float burstRadius,
            Vector2 coreWorldPos,
            bool isPunishWindow,
            bool isStaggered)
        {
            if (isStaggered)
                return BossHitZone.StaggerCrit;

            if (isPunishWindow)
                return BossHitZone.CoreCrit;

            float distToCore = Vector2.Distance(burstCenter, coreWorldPos);
            return distToCore <= burstRadius * 0.72f + CoreWeakPointRadius
                ? BossHitZone.CoreCrit
                : BossHitZone.Armor;
        }

        public static float CalculateDamageMultiplier(BossHitZone zone, bool isPunishWindow)
        {
            switch (zone)
            {
                case BossHitZone.StaggerCrit:
                    return StaggerCritDamageMultiplier;
                case BossHitZone.CoreCrit:
                    return CoreCritDamageMultiplier * (isPunishWindow ? PunishBonusMultiplier : 1f);
                default:
                    return ArmorDamageMultiplier;
            }
        }

        public static float CalculateStaggerGain(BossHitZone zone, float appliedDamage, bool isBurst)
        {
            if (zone == BossHitZone.StaggerCrit || appliedDamage <= 0f)
                return 0f;

            if (zone == BossHitZone.CoreCrit)
            {
                return appliedDamage * CoreCritStaggerPerDamage + (isBurst ? BurstCoreStaggerBonus : 0f);
            }

            return appliedDamage * ArmorStaggerPerDamage;
        }
    }
}
