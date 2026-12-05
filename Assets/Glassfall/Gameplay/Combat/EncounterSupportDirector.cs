using System.Collections.Generic;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using UnityEngine;

namespace Glassfall.Gameplay.Combat
{
    [DisallowMultipleComponent]
    public sealed class EncounterSupportDirector : MonoBehaviour
    {
        private readonly List<GameObject> _spawnedSupport = new List<GameObject>(8);

        public void SpawnSupportForEncounter(
            int encounterIndex,
            Vector2 encounterCenter,
            Vector2 playerPosition,
            SplitLinkCombat combat,
            SplitLinkSystem linkSystem,
            WetnessField wetnessField,
            ContaminationSystem contamination,
            Collider2D playableBounds)
        {
            ClearSupport(combat);

            if (combat == null || linkSystem == null)
                return;

            Vector2 awayFromPlayer = encounterCenter - playerPosition;
            float baseAngle = awayFromPlayer.sqrMagnitude > 0.001f
                ? Mathf.Atan2(awayFromPlayer.y, awayFromPlayer.x)
                : 0f;

            // World 1:
            //   E1: 2 SparkMites
            //   E2-E3: 3 SparkMites + 1 HeatDryer
            // World 2 (NEON_WINDOW — escalated pacing & distinct threat mixes):
            //   E4: 3 SparkMites + 1 HeatDryer
            //   E5: 2 SparkMites + 2 HeatDryers (crossfire drying pressure)
            //   E6: 4 SparkMites + 1 HeatDryer
            // World 3 (STORM_WINDOW — high-altitude finale):
            //   E7: 3 SparkMites + 2 HeatDryers
            //   E8: 4 SparkMites + 2 HeatDryers
            //   E9 (Storm Finale): 5 SparkMites + 2 HeatDryers
            int miteCount = encounterIndex <= 1 ? 2
                : encounterIndex == 5 ? 2
                : encounterIndex == 6 ? 4
                : encounterIndex == 7 ? 3
                : encounterIndex == 8 ? 4
                : encounterIndex >= 9 ? 5
                : 3;
            int dryerCount = encounterIndex < 2 ? 0
                : encounterIndex == 5 || encounterIndex >= 7 ? 2
                : 1;

            for (int i = 0; i < miteCount; i++)
            {
                float spread = miteCount > 1
                    ? Mathf.Lerp(-1.15f, 1.15f, i / (float)(miteCount - 1))
                    : 0f;
                float angle = baseAngle + spread;
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 2.45f;
                Vector2 spawnPos = EnsureSafeDistanceFromPlayer(
                    ClampToBounds(encounterCenter + offset, playableBounds, 0.55f),
                    playerPosition,
                    4.2f,
                    playableBounds,
                    0.55f);

                GameObject miteObj = new GameObject($"SparkMite_{encounterIndex}_{i + 1}");
                miteObj.transform.SetParent(transform, false);
                miteObj.transform.position = spawnPos;

                SparkMite mite = miteObj.AddComponent<SparkMite>();
                mite.Configure(linkSystem, contamination, playableBounds, i * 1.7f);

                combat.RegisterTarget(mite);
                _spawnedSupport.Add(miteObj);
            }

            if (dryerCount > 0 && wetnessField != null)
            {
                for (int d = 0; d < dryerCount; d++)
                {
                    float spread = dryerCount > 1
                        ? Mathf.Lerp(-0.9f, 0.9f, d / (float)(dryerCount - 1))
                        : 0.35f;
                    float dryerAngle = baseAngle + spread;
                    Vector2 dryerOffset = new Vector2(Mathf.Cos(dryerAngle), Mathf.Sin(dryerAngle)) * 3.2f;
                    Vector2 dryerPos = EnsureSafeDistanceFromPlayer(
                        ClampToBounds(encounterCenter + dryerOffset, playableBounds, 0.70f),
                        playerPosition,
                        4.6f,
                        playableBounds,
                        0.70f);

                    GameObject dryerObj = new GameObject($"HeatDryer_{encounterIndex}_{d + 1}");
                    dryerObj.transform.SetParent(transform, false);
                    dryerObj.transform.position = dryerPos;

                    HeatDryer dryer = dryerObj.AddComponent<HeatDryer>();
                    dryer.Configure(linkSystem, wetnessField, playableBounds);

                    combat.RegisterTarget(dryer);
                    _spawnedSupport.Add(dryerObj);
                }
            }
        }

        private static Vector2 EnsureSafeDistanceFromPlayer(
            Vector2 candidate,
            Vector2 playerPosition,
            float minimumDistance,
            Collider2D bounds,
            float margin)
        {
            Vector2 delta = candidate - playerPosition;
            float dist = delta.magnitude;
            if (dist >= minimumDistance)
                return candidate;

            Vector2 dir = dist > 0.001f ? delta / dist : Vector2.right;
            Vector2 pushed = playerPosition + dir * minimumDistance;
            return ClampToBounds(pushed, bounds, margin);
        }

        public void ClearSupport(SplitLinkCombat combat)
        {
            combat?.ClearExtraTargets();

            for (int i = 0; i < _spawnedSupport.Count; i++)
            {
                if (_spawnedSupport[i] != null)
                {
                    if (Application.isPlaying)
                        Destroy(_spawnedSupport[i]);
                    else
                        DestroyImmediate(_spawnedSupport[i]);
                }
            }

            _spawnedSupport.Clear();
        }

        private static Vector2 ClampToBounds(Vector2 pos, Collider2D bounds, float margin)
        {
            if (bounds == null)
                return pos;

            Bounds b = bounds.bounds;
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin),
                Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin));
        }
    }
}
