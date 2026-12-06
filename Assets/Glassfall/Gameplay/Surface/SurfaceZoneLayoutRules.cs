using System;
using System.Collections.Generic;
using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    public enum SurfaceShapeVariant
    {
        StraightCapsule = 0,
        CurvedRibbon = 1,
        OrganicBlob = 2
    }

    public readonly struct SurfaceZoneLayoutSpec
    {
        public SurfaceZoneLayoutSpec(
            string name,
            SurfaceType surfaceType,
            Vector2 position,
            Vector2 size,
            float rotationDegrees,
            SurfaceShapeVariant shapeVariant,
            float shapeSeed,
            Color primaryColor,
            Color highlightColor)
        {
            Name = name;
            SurfaceType = surfaceType;
            Position = position;
            Size = size;
            RotationDegrees = rotationDegrees;
            ShapeVariant = shapeVariant;
            ShapeSeed = shapeSeed;
            PrimaryColor = primaryColor;
            HighlightColor = highlightColor;
        }

        public string Name { get; }
        public SurfaceType SurfaceType { get; }
        public Vector2 Position { get; }
        public Vector2 Size { get; }
        public float RotationDegrees { get; }
        public SurfaceShapeVariant ShapeVariant { get; }
        public float ShapeSeed { get; }
        public Color PrimaryColor { get; }
        public Color HighlightColor { get; }

        public float BoundingRadius => 0.5f * Mathf.Sqrt(Size.x * Size.x + Size.y * Size.y);
        public float ApproxArea => Size.x * Size.y * 0.78f;
    }

    /// <summary>
    /// Seeded, controlled procedural generator for glass surface zones:
    /// - Variable zone counts per seed (never fixed)
    /// - Mixed organic, curved, and clean geometric shape variants + rotations
    /// - Hard area budgets per zone category so neither slow-downs nor speed pads overwhelm the arena
    /// - Guaranteed center spawn clearance and non-overlapping inter-zone spacing
    /// </summary>
    public static class SurfaceZoneLayoutRules
    {
        public const float CenterSpawnSafeRadius = 4.4f;
        public const float InterZonePadding = 2.0f;
        public const float MaxSpeedAreaFraction = 0.12f;
        public const float MaxSlowAreaFraction = 0.09f;
        public const float MaxWarmAreaFraction = 0.07f;

        public static SurfaceZoneLayoutSpec[] GenerateWorldLayout(
            int seed,
            Bounds playableBounds,
            int worldSegmentIndex)
        {
            float arenaArea = Mathf.Max(100f, playableBounds.size.x * playableBounds.size.y);
            bool isNeonWorld = worldSegmentIndex >= 1;
            System.Random rng = new System.Random(unchecked(
                seed * 73856093 ^ (worldSegmentIndex * 19349663) ^ 0x51F2A3));

            // Variable counts per seed (controlled ranges so every run feels fresh yet fair)
            int speedCount = isNeonWorld ? rng.Next(2, 4) : rng.Next(1, 3);  // W1: 1..2, W2/3: 2..3
            int slowCount = rng.Next(1, 4);                                  // 1..3 sticky slow-downs
            int warmCount = rng.Next(1, 3);                                  // 1..2 heated defrosters

            List<SurfaceZoneLayoutSpec> placed = new List<SurfaceZoneLayoutSpec>(speedCount + slowCount + warmCount);

            float speedAreaBudget = arenaArea * MaxSpeedAreaFraction;
            float slowAreaBudget = arenaArea * MaxSlowAreaFraction;
            float warmAreaBudget = arenaArea * MaxWarmAreaFraction;

            float speedAreaUsed = 0f;
            float slowAreaUsed = 0f;
            float warmAreaUsed = 0f;

            // Shuffle quadrant order so distribution spans the whole glass naturally
            int[] quadrants = { 0, 1, 2, 3 };
            for (int i = quadrants.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = quadrants[i];
                quadrants[i] = quadrants[j];
                quadrants[j] = tmp;
            }
            int quadCursor = 0;

            // 1. Place Speed-Up Zones (HydrophobicLane)
            for (int i = 0; i < speedCount; i++)
            {
                SurfaceShapeVariant variant = (SurfaceShapeVariant)rng.Next(0, 3);
                Vector2 size = PickSpeedSize(rng, variant, isNeonWorld);
                float estArea = size.x * size.y * 0.78f;
                if (i > 0 && speedAreaUsed + estArea > speedAreaBudget)
                    break;

                float rot = PickSpeedRotation(rng, variant);
                float shapeSeed = (float)(rng.NextDouble() * 100.0);
                if (!TryFindPlacement(rng, playableBounds, size, placed, quadrants[quadCursor % 4], out Vector2 pos))
                    continue;
                quadCursor++;

                bool magentaTint = isNeonWorld && (i % 2 == 1);
                Color primary = magentaTint
                    ? new Color(1.0f, 0.26f, 0.88f, 1f)
                    : isNeonWorld
                        ? new Color(0.18f, 0.96f, 1.15f, 1f)
                        : new Color(0.24f, 0.90f, 1.0f, 1f);
                Color highlight = magentaTint
                    ? new Color(1.0f, 0.80f, 0.98f, 1f)
                    : new Color(0.84f, 1.0f, 1.0f, 1f);

                string zoneName = i == 0
                    ? "HydrophobicLane_Dynamic"
                    : $"HydrophobicLane_Dynamic_{i + 1}";

                placed.Add(new SurfaceZoneLayoutSpec(
                    zoneName,
                    SurfaceType.HydrophobicLane,
                    pos,
                    size,
                    rot,
                    variant,
                    shapeSeed,
                    primary,
                    highlight));
                speedAreaUsed += estArea;
            }

            // 2. Place Slow-Down Zones (DirtyGlass — varied sticky smudges, streaks, splatters)
            for (int i = 0; i < slowCount; i++)
            {
                SurfaceShapeVariant variant = (SurfaceShapeVariant)rng.Next(0, 3);
                Vector2 size = PickSlowSize(rng, variant);
                float estArea = size.x * size.y * 0.78f;
                if (i > 0 && slowAreaUsed + estArea > slowAreaBudget)
                    break;

                float rot = PickSlowRotation(rng, variant);
                float shapeSeed = (float)(rng.NextDouble() * 100.0);
                if (!TryFindPlacement(rng, playableBounds, size, placed, quadrants[quadCursor % 4], out Vector2 pos))
                    continue;
                quadCursor++;

                Color primary = isNeonWorld
                    ? new Color(0.42f, 0.24f, 0.16f, 1f)
                    : new Color(0.38f, 0.24f, 0.14f, 1f);
                Color highlight = new Color(0.96f, 0.56f, 0.22f, 1f);

                string zoneName = i == 0
                    ? "StickyGrimeZone_Dynamic"
                    : $"StickyGrimeZone_Dynamic_{i + 1}";

                placed.Add(new SurfaceZoneLayoutSpec(
                    zoneName,
                    SurfaceType.DirtyGlass,
                    pos,
                    size,
                    rot,
                    variant,
                    shapeSeed,
                    primary,
                    highlight));
                slowAreaUsed += estArea;
            }

            // 3. Place Heated Defroster Zones (WarmPatch — wet-evap + thermal cleanse risk-reward)
            for (int i = 0; i < warmCount; i++)
            {
                SurfaceShapeVariant variant = rng.Next(0, 2) == 0
                    ? SurfaceShapeVariant.StraightCapsule
                    : SurfaceShapeVariant.CurvedRibbon;
                Vector2 size = PickWarmSize(rng, variant);
                float estArea = size.x * size.y * 0.78f;
                if (i > 0 && warmAreaUsed + estArea > warmAreaBudget)
                    break;

                float rot = Range(rng, -16f, 16f);
                float shapeSeed = (float)(rng.NextDouble() * 100.0);
                if (!TryFindPlacement(rng, playableBounds, size, placed, quadrants[quadCursor % 4], out Vector2 pos))
                    continue;
                quadCursor++;

                Color primary = isNeonWorld
                    ? new Color(1.0f, 0.38f, 0.16f, 1f)
                    : new Color(0.95f, 0.42f, 0.12f, 1f);
                Color highlight = new Color(1.0f, 0.78f, 0.36f, 1f);

                string zoneName = i == 0
                    ? "WarmGlassPatch_Dynamic"
                    : $"WarmGlassPatch_Dynamic_{i + 1}";

                placed.Add(new SurfaceZoneLayoutSpec(
                    zoneName,
                    SurfaceType.WarmPatch,
                    pos,
                    size,
                    rot,
                    variant,
                    shapeSeed,
                    primary,
                    highlight));
                warmAreaUsed += estArea;
            }

            return placed.ToArray();
        }

        private static Vector2 PickSpeedSize(System.Random rng, SurfaceShapeVariant variant, bool isNeon)
        {
            float bonus = isNeon ? 0.35f : 0f;
            switch (variant)
            {
                case SurfaceShapeVariant.CurvedRibbon:
                    return new Vector2(Range(rng, 4.8f, 6.0f) + bonus, Range(rng, 2.0f, 2.5f));
                case SurfaceShapeVariant.OrganicBlob:
                    return new Vector2(Range(rng, 3.6f, 4.6f), Range(rng, 2.3f, 2.9f));
                default:
                    return new Vector2(Range(rng, 4.6f, 5.8f) + bonus, Range(rng, 1.45f, 1.80f));
            }
        }

        private static float PickSpeedRotation(System.Random rng, SurfaceShapeVariant variant)
        {
            switch (variant)
            {
                case SurfaceShapeVariant.OrganicBlob:
                    return Range(rng, -45f, 45f);
                case SurfaceShapeVariant.CurvedRibbon:
                    return Range(rng, -28f, 28f);
                default:
                    return Range(rng, -34f, 34f);
            }
        }

        private static Vector2 PickSlowSize(System.Random rng, SurfaceShapeVariant variant)
        {
            switch (variant)
            {
                case SurfaceShapeVariant.CurvedRibbon:
                    return new Vector2(Range(rng, 3.6f, 4.6f), Range(rng, 1.7f, 2.2f));
                case SurfaceShapeVariant.OrganicBlob:
                    return new Vector2(Range(rng, 2.7f, 3.6f), Range(rng, 2.1f, 2.8f));
                default:
                    return new Vector2(Range(rng, 2.8f, 3.7f), Range(rng, 2.2f, 2.9f));
            }
        }

        private static float PickSlowRotation(System.Random rng, SurfaceShapeVariant variant)
        {
            return variant == SurfaceShapeVariant.CurvedRibbon
                ? Range(rng, -42f, 42f)
                : Range(rng, -180f, 180f);
        }

        private static Vector2 PickWarmSize(System.Random rng, SurfaceShapeVariant variant)
        {
            return variant == SurfaceShapeVariant.CurvedRibbon
                ? new Vector2(Range(rng, 3.4f, 4.2f), Range(rng, 2.3f, 2.9f))
                : new Vector2(Range(rng, 3.2f, 4.0f), Range(rng, 2.2f, 2.7f));
        }

        private static bool TryFindPlacement(
            System.Random rng,
            Bounds b,
            Vector2 size,
            List<SurfaceZoneLayoutSpec> existing,
            int preferredQuadrant,
            out Vector2 position)
        {
            float radius = 0.5f * Mathf.Sqrt(size.x * size.x + size.y * size.y);
            float marginX = Mathf.Min(b.extents.x - 0.5f, radius + 1.4f);
            float marginY = Mathf.Min(b.extents.y - 0.5f, radius + 1.4f);
            float minX = b.min.x + marginX;
            float maxX = b.max.x - marginX;
            float minY = b.min.y + marginY;
            float maxY = b.max.y - marginY;

            if (minX >= maxX || minY >= maxY)
            {
                position = b.center;
                return false;
            }

            Vector2 center = b.center;
            float centerClearance = CenterSpawnSafeRadius + radius * 0.45f;

            for (int attempt = 0; attempt < 42; attempt++)
            {
                float x;
                float y;
                // First 18 attempts bias into preferred quadrant for balanced map spread
                if (attempt < 18)
                {
                    bool rightHalf = (preferredQuadrant & 1) != 0;
                    bool topHalf = (preferredQuadrant & 2) != 0;
                    x = rightHalf
                        ? Range(rng, Mathf.Min(center.x + 1.0f, maxX), maxX)
                        : Range(rng, minX, Mathf.Max(center.x - 1.0f, minX));
                    y = topHalf
                        ? Range(rng, Mathf.Min(center.y + 0.8f, maxY), maxY)
                        : Range(rng, minY, Mathf.Max(center.y - 0.8f, minY));
                }
                else
                {
                    x = Range(rng, minX, maxX);
                    y = Range(rng, minY, maxY);
                }

                Vector2 candidate = new Vector2(x, y);
                if (Vector2.Distance(candidate, center) < centerClearance)
                    continue;

                bool overlaps = false;
                for (int i = 0; i < existing.Count; i++)
                {
                    float minSep = radius + existing[i].BoundingRadius + InterZonePadding;
                    if (Vector2.Distance(candidate, existing[i].Position) < minSep)
                    {
                        overlaps = true;
                        break;
                    }
                }

                if (!overlaps)
                {
                    position = candidate;
                    return true;
                }
            }

            position = Vector2.zero;
            return false;
        }

        private static float Range(System.Random rng, float min, float max)
        {
            if (max <= min)
                return min;
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
