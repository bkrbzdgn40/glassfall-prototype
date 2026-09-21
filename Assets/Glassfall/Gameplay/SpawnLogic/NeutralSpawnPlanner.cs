using System;
using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    public static class NeutralSpawnPlanner
    {
        public static bool TryFindPosition(
            int maxAttempts,
            Func<Vector2> candidateFactory,
            Func<Vector2, bool> validator,
            out Vector2 position)
        {
            position = Vector2.zero;

            if (maxAttempts <= 0 ||
                candidateFactory == null ||
                validator == null)
            {
                return false;
            }

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                Vector2 candidate = candidateFactory();
                if (!validator(candidate))
                    continue;

                position = candidate;
                return true;
            }

            return false;
        }

        public static Vector2 SamplePoint(System.Random random, Bounds bounds)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            return new Vector2(
                Mathf.Lerp(
                    bounds.min.x,
                    bounds.max.x,
                    (float)random.NextDouble()),
                Mathf.Lerp(
                    bounds.min.y,
                    bounds.max.y,
                    (float)random.NextDouble()));
        }

        public static bool IsInsideBounds(Vector2 point, Bounds bounds)
        {
            return point.x >= bounds.min.x &&
                point.x <= bounds.max.x &&
                point.y >= bounds.min.y &&
                point.y <= bounds.max.y;
        }

        public static bool IsFarEnough(
            Vector2 point,
            Vector2 other,
            float minimumDistance)
        {
            float distance = Mathf.Max(0f, minimumDistance);
            return (point - other).sqrMagnitude >= distance * distance;
        }

        public static bool IsFarEnoughFromAll(
            Vector2 point,
            IReadOnlyList<Vector2> others,
            float minimumDistance)
        {
            if (others == null)
                return true;

            for (int i = 0; i < others.Count; i++)
            {
                if (!IsFarEnough(point, others[i], minimumDistance))
                    return false;
            }

            return true;
        }

        public static int GetPopulationRefillRequest(
            int aliveCount,
            int targetAliveCount,
            int maxAliveCount,
            int spawnedThisRun,
            int runSpawnBudget)
        {
            int safeMax = Mathf.Max(0, maxAliveCount);
            int safeTarget = Mathf.Clamp(
                targetAliveCount,
                0,
                safeMax);
            int safeAlive = Mathf.Max(0, aliveCount);

            if (safeAlive >= safeTarget)
                return 0;

            return CanSpawn(
                    safeAlive,
                    safeMax,
                    spawnedThisRun,
                    runSpawnBudget)
                ? 1
                : 0;
        }

        public static bool CanSpawn(
            int aliveCount,
            int maxAliveCount,
            int spawnedThisRun,
            int runSpawnBudget)
        {
            return maxAliveCount > 0 &&
                runSpawnBudget > 0 &&
                Mathf.Max(0, aliveCount) < maxAliveCount &&
                Mathf.Max(0, spawnedThisRun) < runSpawnBudget;
        }
    }
}
