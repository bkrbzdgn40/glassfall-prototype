using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    public static class EndlessLoopRules
    {
        public static float GetEnemyHealthMultiplier(int loopIndex)
        {
            int safeLoop = Mathf.Max(1, loopIndex);
            return 1f + (safeLoop - 1) * 0.45f;
        }

        public static float GetEnemySpeedMultiplier(int loopIndex)
        {
            int safeLoop = Mathf.Max(1, loopIndex);
            return Mathf.Min(1.45f, 1f + (safeLoop - 1) * 0.12f);
        }

        public static int GetWaveKillTargetBonus(int loopIndex)
        {
            int safeLoop = Mathf.Max(1, loopIndex);
            return Mathf.Min(10, (safeLoop - 1) * 3);
        }

        public static float GetLoopXpAndScoreMultiplier(int loopIndex)
        {
            int safeLoop = Mathf.Max(1, loopIndex);
            return 1f + (safeLoop - 1) * 0.50f;
        }

        public static float GetMorphOverdriveMultiplier(int overdriveStacks)
        {
            int safeStacks = Mathf.Max(0, overdriveStacks);
            return 1f + safeStacks * 0.25f;
        }
    }
}
