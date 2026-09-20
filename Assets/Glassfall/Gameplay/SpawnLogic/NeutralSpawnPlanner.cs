using System;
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
    }
}
