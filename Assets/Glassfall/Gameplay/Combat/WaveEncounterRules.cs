using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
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
        {
            KillTarget = Mathf.Max(1, killTarget);
            MaxDurationSeconds = Mathf.Max(5f, maxDurationSeconds);
            MaxConcurrentAlive = Mathf.Max(1, maxConcurrentAlive);
            SpawnIntervalSeconds = Mathf.Max(0.25f, spawnIntervalSeconds);
            InitialBurstCount = Mathf.Clamp(initialBurstCount, 1, MaxConcurrentAlive);
            DryerChance01 = Mathf.Clamp01(dryerChance01);
            DryerUnlockKillCount = Mathf.Max(0, dryerUnlockKillCount);
        }

        public int KillTarget { get; }
        public float MaxDurationSeconds { get; }
        public int MaxConcurrentAlive { get; }
        public float SpawnIntervalSeconds { get; }
        public int InitialBurstCount { get; }
        public float DryerChance01 { get; }
        public int DryerUnlockKillCount { get; }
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
                        dryerUnlockKillCount: 6);
                case 2:
                    return new WaveEncounterProfile(
                        killTarget: 14,
                        maxDurationSeconds: 48f,
                        maxConcurrentAlive: 6,
                        spawnIntervalSeconds: 2.1f,
                        initialBurstCount: 4,
                        dryerChance01: 0.25f,
                        dryerUnlockKillCount: 0);
                case 4:
                    return new WaveEncounterProfile(
                        killTarget: 16,
                        maxDurationSeconds: 52f,
                        maxConcurrentAlive: 7,
                        spawnIntervalSeconds: 1.9f,
                        initialBurstCount: 4,
                        dryerChance01: 0.30f,
                        dryerUnlockKillCount: 0);
                case 5:
                    return new WaveEncounterProfile(
                        killTarget: 18,
                        maxDurationSeconds: 55f,
                        maxConcurrentAlive: 8,
                        spawnIntervalSeconds: 1.75f,
                        initialBurstCount: 5,
                        dryerChance01: 0.35f,
                        dryerUnlockKillCount: 0);
                case 7:
                    return new WaveEncounterProfile(
                        killTarget: 20,
                        maxDurationSeconds: 58f,
                        maxConcurrentAlive: 9,
                        spawnIntervalSeconds: 1.6f,
                        initialBurstCount: 5,
                        dryerChance01: 0.40f,
                        dryerUnlockKillCount: 0);
                default:
                    return new WaveEncounterProfile(
                        killTarget: 22,
                        maxDurationSeconds: 60f,
                        maxConcurrentAlive: 10,
                        spawnIntervalSeconds: 1.45f,
                        initialBurstCount: 5,
                        dryerChance01: 0.40f,
                        dryerUnlockKillCount: 0);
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
