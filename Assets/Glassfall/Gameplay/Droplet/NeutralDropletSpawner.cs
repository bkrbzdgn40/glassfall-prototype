using System;
using System.Collections.Generic;
using UnityEngine;
using SystemRandom = System.Random;

namespace Glassfall.Gameplay.Droplet
{
    [DisallowMultipleComponent]
    public sealed class NeutralDropletSpawner : MonoBehaviour
    {
        [Header("Spawn")]
        [SerializeField] private NeutralDroplet neutralDropletPrefab;
        [SerializeField] private Collider2D spawnArea;

        [Min(0)]
        [SerializeField] private int initialSpawnCount = 8;

        [Min(0f)]
        [SerializeField] private float minimumSpacing = 0.25f;

        [Min(0.01f)]
        [SerializeField] private float minMass = 0.5f;

        [Min(0.01f)]
        [SerializeField] private float maxMass = 3.5f;

        [Min(1)]
        [SerializeField] private int maxSpawnAttemptsPerDroplet = 30;

        [SerializeField] private LayerMask blockingLayers = ~0;

        [Header("Mass Tiers")]
        [Min(0.01f)]
        [SerializeField] private float smallMassMin = 0.5f;

        [Min(0.01f)]
        [SerializeField] private float smallMassMax = 1.25f;

        [Min(0f)]
        [SerializeField] private float smallWeight = 0.65f;

        [Min(0.01f)]
        [SerializeField] private float mediumMassMin = 1.25f;

        [Min(0.01f)]
        [SerializeField] private float mediumMassMax = 2.25f;

        [Min(0f)]
        [SerializeField] private float mediumWeight = 0.25f;

        [Min(0.01f)]
        [SerializeField] private float largeMassMin = 2.25f;

        [Min(0.01f)]
        [SerializeField] private float largeMassMax = 3.5f;

        [Min(0f)]
        [SerializeField] private float largeWeight = 0.10f;

        [Header("Randomness")]
        [SerializeField] private bool useRandomSeed;
        [SerializeField] private int seed = 12345;

        [Header("Runtime")]
        [SerializeField] private int spawnedCount;

        private readonly List<NeutralDroplet> _spawnedDroplets =
            new List<NeutralDroplet>();
        private readonly List<OccupiedPoint> _occupiedPoints =
            new List<OccupiedPoint>();

        private SystemRandom _random;
        private bool _hasPopulated;

        public int SpawnedCount => spawnedCount;
        public bool HasPopulated => _hasPopulated;

        private void Start()
        {
            Populate();
        }

        public int Populate()
        {
            if (_hasPopulated)
                return spawnedCount;

            _hasPopulated = true;
            spawnedCount = 0;
            _spawnedDroplets.Clear();
            _occupiedPoints.Clear();

            if (!IsSetupValid())
                return 0;

            _random = useRandomSeed
                ? new SystemRandom()
                : new SystemRandom(seed);

            CacheExistingNeutralDroplets();
            Bounds bounds = spawnArea.bounds;
            float radius = GetWorldRadius(neutralDropletPrefab);

            for (int i = 0; i < initialSpawnCount; i++)
            {
                float mass = SampleMass();
                bool found = NeutralSpawnPlanner.TryFindPosition(
                    maxSpawnAttemptsPerDroplet,
                    () => GetRandomPoint(bounds),
                    candidate => IsCandidateClear(
                        candidate,
                        radius),
                    out Vector2 position);

                if (!found)
                {
                    Debug.LogWarning(
                        $"{name}: Could not find a valid neutral droplet " +
                        $"position after {maxSpawnAttemptsPerDroplet} " +
                        $"attempts for spawn {i + 1}/{initialSpawnCount}.",
                        this);
                    continue;
                }

                SpawnNeutralDroplet(position, mass, radius);
            }

            return spawnedCount;
        }

        private void OnValidate()
        {
            initialSpawnCount = Mathf.Max(0, initialSpawnCount);
            minimumSpacing = Mathf.Max(0f, minimumSpacing);
            minMass = Mathf.Max(0.01f, minMass);
            maxMass = Mathf.Max(minMass, maxMass);
            maxSpawnAttemptsPerDroplet = Mathf.Max(
                1,
                maxSpawnAttemptsPerDroplet);

            smallMassMin = Mathf.Max(0.01f, smallMassMin);
            smallMassMax = Mathf.Max(smallMassMin, smallMassMax);
            mediumMassMin = Mathf.Max(0.01f, mediumMassMin);
            mediumMassMax = Mathf.Max(mediumMassMin, mediumMassMax);
            largeMassMin = Mathf.Max(0.01f, largeMassMin);
            largeMassMax = Mathf.Max(largeMassMin, largeMassMax);
            smallWeight = Mathf.Max(0f, smallWeight);
            mediumWeight = Mathf.Max(0f, mediumWeight);
            largeWeight = Mathf.Max(0f, largeWeight);
        }

        private bool IsSetupValid()
        {
            if (neutralDropletPrefab == null)
            {
                Debug.LogWarning(
                    $"{name}: Neutral Droplet Prefab is not assigned.",
                    this);
                return false;
            }

            if (spawnArea == null || !spawnArea.enabled)
            {
                Debug.LogWarning(
                    $"{name}: Spawn Area must reference an enabled Collider2D.",
                    this);
                return false;
            }

            if (neutralDropletPrefab.GetComponent<CircleCollider2D>() == null)
            {
                Debug.LogWarning(
                    $"{name}: Neutral Droplet Prefab needs a CircleCollider2D.",
                    this);
                return false;
            }

            return true;
        }

        private void CacheExistingNeutralDroplets()
        {
            NeutralDroplet[] existing =
                FindObjectsByType<NeutralDroplet>();

            for (int i = 0; i < existing.Length; i++)
            {
                NeutralDroplet droplet = existing[i];
                if (droplet == null || droplet.IsConsumed)
                    continue;

                _occupiedPoints.Add(
                    new OccupiedPoint(
                        droplet.transform.position,
                        GetWorldRadius(droplet)));
            }
        }

        private float SampleMass()
        {
            return NeutralDropletMassDistribution.Sample(
                _random,
                minMass,
                maxMass,
                new NeutralMassTier(
                    smallMassMin,
                    smallMassMax,
                    smallWeight),
                new NeutralMassTier(
                    mediumMassMin,
                    mediumMassMax,
                    mediumWeight),
                new NeutralMassTier(
                    largeMassMin,
                    largeMassMax,
                    largeWeight));
        }

        private Vector2 GetRandomPoint(Bounds bounds)
        {
            return new Vector2(
                Mathf.Lerp(bounds.min.x, bounds.max.x, (float)_random.NextDouble()),
                Mathf.Lerp(bounds.min.y, bounds.max.y, (float)_random.NextDouble()));
        }

        private bool IsCandidateClear(Vector2 position, float radius)
        {
            if (!spawnArea.OverlapPoint(position))
                return false;

            Collider2D[] overlaps = Physics2D.OverlapCircleAll(
                position,
                radius,
                blockingLayers);

            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider2D overlap = overlaps[i];
                if (overlap == null ||
                    overlap == spawnArea ||
                    overlap.isTrigger)
                {
                    continue;
                }

                return false;
            }

            for (int i = 0; i < _occupiedPoints.Count; i++)
            {
                OccupiedPoint occupied = _occupiedPoints[i];
                float minimumDistance =
                    radius + occupied.Radius + minimumSpacing;
                if ((position - occupied.Position).sqrMagnitude <
                    minimumDistance * minimumDistance)
                {
                    return false;
                }
            }

            return true;
        }

        private void SpawnNeutralDroplet(
            Vector2 position,
            float mass,
            float radius)
        {
            NeutralDroplet instance = Instantiate(
                neutralDropletPrefab,
                position,
                Quaternion.identity,
                transform);
            instance.Initialize(mass);
            _spawnedDroplets.Add(instance);
            _occupiedPoints.Add(new OccupiedPoint(position, radius));
            spawnedCount++;
        }

        private static float GetWorldRadius(NeutralDroplet droplet)
        {
            CircleCollider2D circle =
                droplet.GetComponent<CircleCollider2D>();
            Vector3 scale = droplet.transform.lossyScale;
            float maxScale = Mathf.Max(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y));
            return Mathf.Max(
                0.01f,
                circle.radius * maxScale);
        }

        private readonly struct OccupiedPoint
        {
            public OccupiedPoint(Vector2 position, float radius)
            {
                Position = position;
                Radius = radius;
            }

            public Vector2 Position { get; }
            public float Radius { get; }
        }
    }
}
