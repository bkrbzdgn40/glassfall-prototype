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
    }
}
