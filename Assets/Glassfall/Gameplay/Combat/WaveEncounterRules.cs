using Glassfall.Presentation;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    public enum MiniBossMutation
    {
        None = 0,
        Armored = 1,
        TwinDash = 2,
        ThermalWake = 3
    }

    public readonly struct WaveEncounterProfile
    {
        public WaveEncounterProfile(
            int killTarget,
            float maxDurationSeconds,
            int maxConcurrentAlive,
            float spawnIntervalSeconds,
            int initialBurstCount,
            float dryerChance01,
            int dryerUnlockKillCount)
            : this(
                killTarget,
                maxDurationSeconds,
                maxConcurrentAlive,
                spawnIntervalSeconds,
                initialBurstCount,
                dryerChance01,
                dryerUnlockKillCount,
                frostShellChance01: 0f,
                prismSniperChance01: 0f,
                splitLeechChance01: 0f)
        {
        }

        public WaveEncounterProfile(
            int killTarget,
            float maxDurationSeconds,
            int maxConcurrentAlive,
            float spawnIntervalSeconds,
            int initialBurstCount,
            float dryerChance01,
            int dryerUnlockKillCount,
            float frostShellChance01,
            float prismSniperChance01,
            float splitLeechChance01)
        {
            KillTarget = Mathf.Max(1, killTarget);
            MaxDurationSeconds = Mathf.Max(5f, maxDurationSeconds);
            MaxConcurrentAlive = Mathf.Max(1, maxConcurrentAlive);
            SpawnIntervalSeconds = Mathf.Max(0.25f, spawnIntervalSeconds);
            InitialBurstCount = Mathf.Clamp(initialBurstCount, 1, MaxConcurrentAlive);
            DryerChance01 = Mathf.Clamp01(dryerChance01);
            DryerUnlockKillCount = Mathf.Max(0, dryerUnlockKillCount);
            FrostShellChance01 = Mathf.Clamp01(frostShellChance01);
            PrismSniperChance01 = Mathf.Clamp01(prismSniperChance01);
            SplitLeechChance01 = Mathf.Clamp01(splitLeechChance01);
        }

        public int KillTarget { get; }
        public float MaxDurationSeconds { get; }
        public int MaxConcurrentAlive { get; }
        public float SpawnIntervalSeconds { get; }
        public int InitialBurstCount { get; }
        public float DryerChance01 { get; }
        public int DryerUnlockKillCount { get; }
        public float FrostShellChance01 { get; }
        public float PrismSniperChance01 { get; }
        public float SplitLeechChance01 { get; }
    }

    public static class WaveEncounterRules
    {
        public const int MiniBossTrickleMaxAlive = 2;
        public const float MiniBossTrickleIntervalSeconds = 6.0f;

        public static WaveEncounterProfile GetProfileForEncounter(int encounterIndex)
        {
            switch (encounterIndex)
            {
                case 1:
                    return new WaveEncounterProfile(
                        killTarget: 10,
                        maxDurationSeconds: 40f,
                        maxConcurrentAlive: 5,
                        spawnIntervalSeconds: 2.4f,
                        initialBurstCount: 3,
                        dryerChance01: 0.20f,
                        dryerUnlockKillCount: 6,
                        frostShellChance01: 0f,
                        prismSniperChance01: 0f,
                        splitLeechChance01: 0f);
                case 2:
                    return new WaveEncounterProfile(
                        killTarget: 14,
                        maxDurationSeconds: 48f,
                        maxConcurrentAlive: 6,
                        spawnIntervalSeconds: 2.1f,
                        initialBurstCount: 4,
                        dryerChance01: 0.20f,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: 0.18f,
                        prismSniperChance01: 0f,
                        splitLeechChance01: 0.14f);
                case 4:
                    return new WaveEncounterProfile(
                        killTarget: 16,
                        maxDurationSeconds: 52f,
                        maxConcurrentAlive: 7,
                        spawnIntervalSeconds: 1.9f,
                        initialBurstCount: 4,
                        dryerChance01: 0.20f,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: 0.20f,
                        prismSniperChance01: 0.18f,
                        splitLeechChance01: 0.18f);
                case 5:
                    return new WaveEncounterProfile(
                        killTarget: 18,
                        maxDurationSeconds: 55f,
                        maxConcurrentAlive: 8,
                        spawnIntervalSeconds: 1.75f,
                        initialBurstCount: 5,
                        dryerChance01: 0.20f,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: 0.20f,
                        prismSniperChance01: 0.22f,
                        splitLeechChance01: 0.18f);
                case 7:
                    return new WaveEncounterProfile(
                        killTarget: 20,
                        maxDurationSeconds: 58f,
                        maxConcurrentAlive: 9,
                        spawnIntervalSeconds: 1.6f,
                        initialBurstCount: 5,
                        dryerChance01: 0.20f,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: 0.22f,
                        prismSniperChance01: 0.22f,
                        splitLeechChance01: 0.20f);
                default:
                    return new WaveEncounterProfile(
                        killTarget: 22,
                        maxDurationSeconds: 60f,
                        maxConcurrentAlive: 10,
                        spawnIntervalSeconds: 1.45f,
                        initialBurstCount: 5,
                        dryerChance01: 0.20f,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: 0.22f,
                        prismSniperChance01: 0.22f,
                        splitLeechChance01: 0.20f);
            }
        }

        /// <summary>
        /// Phase 1 standalone world rhythm (6 stages, 45–70s each). World index scales density
        /// from the low end (World 1) to the high end (World 3) of each stage's spec range, and
        /// opens each world's archetype mix.
        /// </summary>
        public static WaveEncounterProfile GetProfileForWorldStage(int worldIndex, int stageIndex)
        {
            int w = Mathf.Clamp(worldIndex, 0, 2);
            int stage = Mathf.Clamp(stageIndex, 1, 6);
            float wT = w * 0.5f;

            // World archetype palettes
            float frost;
            float sniper;
            float leech;
            float dryer;
            switch (w)
            {
                case 0:
                    frost = 0.18f; sniper = 0.00f; leech = 0.08f; dryer = 0.16f;
                    break;
                case 1:
                    frost = 0.06f; sniper = 0.22f; leech = 0.20f; dryer = 0.12f;
                    break;
                default:
                    frost = 0.18f; sniper = 0.20f; leech = 0.18f; dryer = 0.18f;
                    break;
            }

            switch (stage)
            {
                case 1:
                    // Opening wave: SparkMite (W1) / +SplitLeech (W2) / +FrostShell+SplitLeech (W3)
                    return new WaveEncounterProfile(
                        killTarget: Mathf.RoundToInt(Mathf.Lerp(12f, 16f, wT)),
                        maxDurationSeconds: Mathf.Lerp(45f, 50f, wT),
                        maxConcurrentAlive: 5 + w,
                        spawnIntervalSeconds: Mathf.Lerp(2.3f, 1.95f, wT),
                        initialBurstCount: 3 + (w > 0 ? 1 : 0),
                        dryerChance01: 0f,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: w >= 2 ? 0.14f : 0f,
                        prismSniperChance01: 0f,
                        splitLeechChance01: w >= 1 ? 0.16f : 0f);
                case 2:
                    return new WaveEncounterProfile(
                        killTarget: Mathf.RoundToInt(Mathf.Lerp(16f, 22f, wT)),
                        maxDurationSeconds: Mathf.Lerp(55f, 60f, wT),
                        maxConcurrentAlive: 6 + w,
                        spawnIntervalSeconds: Mathf.Lerp(2.05f, 1.7f, wT),
                        initialBurstCount: 4,
                        dryerChance01: dryer * 0.8f,
                        dryerUnlockKillCount: w == 0 ? 4 : 0,
                        frostShellChance01: frost,
                        prismSniperChance01: sniper * 0.8f,
                        splitLeechChance01: leech);
                case 3:
                    // Vanguard pre-wave (Mini-Boss follows)
                    return new WaveEncounterProfile(
                        killTarget: Mathf.RoundToInt(Mathf.Lerp(14f, 20f, wT)),
                        maxDurationSeconds: Mathf.Lerp(48f, 55f, wT),
                        maxConcurrentAlive: 6 + w,
                        spawnIntervalSeconds: Mathf.Lerp(1.95f, 1.65f, wT),
                        initialBurstCount: 4,
                        dryerChance01: dryer,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: frost,
                        prismSniperChance01: sniper,
                        splitLeechChance01: leech);
                case 4:
                    return new WaveEncounterProfile(
                        killTarget: Mathf.RoundToInt(Mathf.Lerp(20f, 28f, wT)),
                        maxDurationSeconds: Mathf.Lerp(65f, 70f, wT),
                        maxConcurrentAlive: Mathf.Min(10, 7 + w),
                        spawnIntervalSeconds: Mathf.Lerp(1.75f, 1.45f, wT),
                        initialBurstCount: 5,
                        dryerChance01: dryer,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: frost + 0.02f,
                        prismSniperChance01: sniper + (w >= 1 ? 0.02f : 0f),
                        splitLeechChance01: leech + 0.02f);
                default:
                    // Stage 5 elite pre-wave (and a safe fallback for the boss stage)
                    return new WaveEncounterProfile(
                        killTarget: Mathf.RoundToInt(Mathf.Lerp(18f, 26f, wT)),
                        maxDurationSeconds: Mathf.Lerp(55f, 62f, wT),
                        maxConcurrentAlive: Mathf.Min(10, 8 + w),
                        spawnIntervalSeconds: Mathf.Lerp(1.6f, 1.35f, wT),
                        initialBurstCount: 5,
                        dryerChance01: dryer,
                        dryerUnlockKillCount: 0,
                        frostShellChance01: frost + 0.02f,
                        prismSniperChance01: sniper + (w >= 1 ? 0.03f : 0f),
                        splitLeechChance01: leech + 0.02f);
            }
        }

        public static PixelEnemyArchetype PickWaveEnemyArchetype(
            WaveEncounterProfile profile,
            int killsSoFar,
            float roll01)
        {
            if (killsSoFar < profile.DryerUnlockKillCount)
                return PixelEnemyArchetype.SparkMite;

            float r = Mathf.Clamp01(roll01);
            float cursor = profile.DryerChance01;
            if (r < cursor)
                return PixelEnemyArchetype.HeatDryer;

            cursor += profile.FrostShellChance01;
            if (r < cursor)
                return PixelEnemyArchetype.FrostShell;

            cursor += profile.PrismSniperChance01;
            if (r < cursor)
                return PixelEnemyArchetype.PrismSniper;

            cursor += profile.SplitLeechChance01;
            if (r < cursor)
                return PixelEnemyArchetype.SplitLeech;

            return PixelEnemyArchetype.SparkMite;
        }

        public static MiniBossMutation PickMiniBossMutation(
            int runSeed,
            int encounterIndex,
            MiniBossMutation previousMutation)
        {
            // Keep Encounter 1 clean for player onboarding.
            if (encounterIndex <= 1)
                return MiniBossMutation.None;

            MiniBossMutation[] pool =
            {
                MiniBossMutation.Armored,
                MiniBossMutation.TwinDash,
                MiniBossMutation.ThermalWake
            };

            int hash = unchecked((runSeed * 73856093) ^ (encounterIndex * 19349663) ^ 0x5A17);
            int idx = (hash & 0x7FFFFFFF) % pool.Length;
            MiniBossMutation chosen = pool[idx];
            if (chosen == previousMutation)
                chosen = pool[(idx + 1) % pool.Length];
            return chosen;
        }

        public static string GetMiniBossMutationLabelTr(MiniBossMutation mutation)
        {
            switch (mutation)
            {
                case MiniBossMutation.Armored: return "ZIRHLI";
                case MiniBossMutation.TwinDash: return "İKİZ HÜCUM";
                case MiniBossMutation.ThermalWake: return "TERMAL İZ";
                default: return string.Empty;
            }
        }

        public static Color GetMiniBossMutationAccent(MiniBossMutation mutation)
        {
            switch (mutation)
            {
                case MiniBossMutation.Armored: return new Color(0.54f, 0.92f, 1.0f, 1f);
                case MiniBossMutation.TwinDash: return new Color(1.0f, 0.42f, 0.78f, 1f);
                case MiniBossMutation.ThermalWake: return new Color(1.0f, 0.56f, 0.18f, 1f);
                default: return new Color(1.0f, 0.68f, 0.24f, 1f);
            }
        }

        public static float GetMiniBossHpMultiplier(int worldIndex)
        {
            switch (Mathf.Clamp(worldIndex, 0, 2))
            {
                case 0: return 1.35f;
                case 1: return 1.70f;
                default: return 2.10f;
            }
        }

        public static float GetMiniBossScaleMultiplier()
        {
            return 1.18f;
        }

        public static void GetCameraViewRect(
            Vector2 fallbackCenter,
            out Vector2 viewCenter,
            out float halfWidth,
            out float halfHeight)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                viewCenter = cam.transform.position;
                halfHeight = Mathf.Max(2f, cam.orthographicSize);
                halfWidth = halfHeight * Mathf.Max(1.0f, cam.aspect);
                return;
            }

            viewCenter = fallbackCenter;
            halfHeight = 5.8f;
            halfWidth = 10.3f;
        }

        public static Vector2 ComputeOffScreenSpawnPosition(
            Vector2 viewCenter,
            float viewHalfWidth,
            float viewHalfHeight,
            float angleRadians,
            float offScreenPadding)
        {
            float ex = Mathf.Max(2f, viewHalfWidth) + Mathf.Max(0.5f, offScreenPadding);
            float ey = Mathf.Max(2f, viewHalfHeight) + Mathf.Max(0.5f, offScreenPadding);
            Vector2 dir = new Vector2(Mathf.Cos(angleRadians), Mathf.Sin(angleRadians));
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector2.right;

            float tx = Mathf.Abs(dir.x) > 0.0001f ? ex / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.0001f ? ey / Mathf.Abs(dir.y) : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            return viewCenter + dir * t;
        }

        public static Vector2 ComputeOffScreenSpawnPositionWithBoundsPreference(
            Vector2 viewCenter,
            float viewHalfWidth,
            float viewHalfHeight,
            float preferredAngleRadians,
            float offScreenPadding,
            Collider2D playableBounds)
        {
            Vector2 primary = ComputeOffScreenSpawnPosition(
                viewCenter,
                viewHalfWidth,
                viewHalfHeight,
                preferredAngleRadians,
                offScreenPadding);

            if (playableBounds == null)
                return primary;

            Bounds b = playableBounds.bounds;
            if (IsInsideExpandedBounds(primary, b, 0.15f))
                return primary;

            // Try opposite and perpendicular screen edges so enemies prefer entering from open glass directions.
            float[] offsets = { Mathf.PI, Mathf.PI * 0.5f, -Mathf.PI * 0.5f };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector2 alt = ComputeOffScreenSpawnPosition(
                    viewCenter,
                    viewHalfWidth,
                    viewHalfHeight,
                    preferredAngleRadians + offsets[i],
                    offScreenPadding);
                if (IsInsideExpandedBounds(alt, b, 0.15f))
                    return alt;
            }

            // If all camera edges reach outside bounds, keep the strict off-screen point;
            // enemies glide smoothly into PlayableBounds before arena clamping activates.
            return primary;
        }

        public static bool IsOutsideViewRect(
            Vector2 point,
            Vector2 viewCenter,
            float viewHalfWidth,
            float viewHalfHeight)
        {
            return Mathf.Abs(point.x - viewCenter.x) > viewHalfWidth + 0.05f ||
                   Mathf.Abs(point.y - viewCenter.y) > viewHalfHeight + 0.05f;
        }

        private static bool IsInsideExpandedBounds(Vector2 point, Bounds b, float inset)
        {
            return point.x >= b.min.x + inset &&
                   point.x <= b.max.x - inset &&
                   point.y >= b.min.y + inset &&
                   point.y <= b.max.y - inset;
        }
    }
}
