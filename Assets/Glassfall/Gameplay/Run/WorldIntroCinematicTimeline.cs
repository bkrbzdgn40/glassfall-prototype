using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    public enum WorldIntroStage
    {
        Inactive = 0,
        DarkGlassHold = 1,
        SeedSlideDown = 2,
        AwakeningPulse = 3,
        DropletManifest = 4,
        ControlHandoff = 5,
        Complete = 6
    }

    /// <summary>
    /// Deterministic pure-math timeline for the 4.4s "droplet birth" world intro
    /// (mirrors the BossEntranceTimeline pattern so EditMode tests can verify every
    /// stage boundary, curve and the skip guarantee without a scene).
    /// </summary>
    public static class WorldIntroCinematicTimeline
    {
        public const float DarkGlassHoldEnd = 0.55f;
        public const float SeedSlideDownEnd = 2.05f;
        public const float AwakeningPulseEnd = 3.05f;
        public const float DropletManifestEnd = 3.95f;
        public const float ControlHandoffEnd = 4.40f;
        public const float TotalDuration = ControlHandoffEnd;

        public const float SeedStartHeight = 5.2f;
        public const float SeedStartScale = 0.24f;
        public const float SeedEndScale = 0.34f;
        public const float SeedCurveAmplitude = 0.32f;
        public const float ManifestStartScale = 0.28f;
        public const float ManifestEndScale = 1.00f;

        public static WorldIntroStage EvaluateStage(float elapsed, out float stageProgress01)
        {
            if (elapsed < 0f)
            {
                stageProgress01 = 0f;
                return WorldIntroStage.Inactive;
            }

            if (elapsed < DarkGlassHoldEnd)
            {
                stageProgress01 = Progress(elapsed, 0f, DarkGlassHoldEnd);
                return WorldIntroStage.DarkGlassHold;
            }

            if (elapsed < SeedSlideDownEnd)
            {
                stageProgress01 = Progress(elapsed, DarkGlassHoldEnd, SeedSlideDownEnd);
                return WorldIntroStage.SeedSlideDown;
            }

            if (elapsed < AwakeningPulseEnd)
            {
                stageProgress01 = Progress(elapsed, SeedSlideDownEnd, AwakeningPulseEnd);
                return WorldIntroStage.AwakeningPulse;
            }

            if (elapsed < DropletManifestEnd)
            {
                stageProgress01 = Progress(elapsed, AwakeningPulseEnd, DropletManifestEnd);
                return WorldIntroStage.DropletManifest;
            }

            if (elapsed < ControlHandoffEnd)
            {
                stageProgress01 = Progress(elapsed, DropletManifestEnd, ControlHandoffEnd);
                return WorldIntroStage.ControlHandoff;
            }

            stageProgress01 = 1f;
            return WorldIntroStage.Complete;
        }

        /// <summary>Elapsed time the director jumps to when the player skips (always lands on Complete).</summary>
        public static float GetSkipTargetElapsed() => TotalDuration + 0.001f;

        public static bool IsPlayerInputLocked(float elapsed)
        {
            WorldIntroStage stage = EvaluateStage(elapsed, out _);
            return stage != WorldIntroStage.Inactive && stage != WorldIntroStage.Complete;
        }

        /// <summary>
        /// Seed droplet world position: slides from spawn + (0, 5.2) down to spawn with an organic
        /// S-curve (sin(t·2.5π)·0.32) that fades out as friction brings it to rest at the centre.
        /// </summary>
        public static Vector2 EvaluateSeedPosition(Vector2 spawnPos, float elapsed)
        {
            if (elapsed <= DarkGlassHoldEnd)
                return spawnPos + new Vector2(0f, SeedStartHeight);
            if (elapsed >= SeedSlideDownEnd)
                return spawnPos;

            float t = Progress(elapsed, DarkGlassHoldEnd, SeedSlideDownEnd);
            float eased = EaseOutFriction(t);
            float y = Mathf.Lerp(SeedStartHeight, 0f, eased);
            float x = Mathf.Sin(t * 2.5f * Mathf.PI) * SeedCurveAmplitude * (1f - t);
            return spawnPos + new Vector2(x, y);
        }

        public static float EvaluateSeedScale(float elapsed)
        {
            if (elapsed <= DarkGlassHoldEnd)
                return SeedStartScale;
            if (elapsed >= SeedSlideDownEnd)
            {
                if (elapsed < AwakeningPulseEnd)
                {
                    // Surface-tension tremble while consciousness awakens.
                    float a = Progress(elapsed, SeedSlideDownEnd, AwakeningPulseEnd);
                    return SeedEndScale * (1f + Mathf.Sin(a * Mathf.PI * 6f) * 0.06f * (1f - a));
                }

                return SeedEndScale;
            }

            float t = Progress(elapsed, DarkGlassHoldEnd, SeedSlideDownEnd);
            return Mathf.Lerp(SeedStartScale, SeedEndScale, SmoothStep(t));
        }

        /// <summary>Seed alpha: visible during slide/awaken, dissolves into the real droplet during manifest.</summary>
        public static float EvaluateSeedAlpha(float elapsed)
        {
            if (elapsed < DarkGlassHoldEnd)
                return 0f;
            if (elapsed < DarkGlassHoldEnd + 0.18f)
                return Progress(elapsed, DarkGlassHoldEnd, DarkGlassHoldEnd + 0.18f) * 0.85f;
            if (elapsed < AwakeningPulseEnd)
                return 0.85f;
            if (elapsed < DropletManifestEnd)
                return Mathf.Lerp(0.85f, 0f, SmoothStep(Progress(elapsed, AwakeningPulseEnd, DropletManifestEnd)));
            return 0f;
        }

        /// <summary>
        /// Real player droplet presentation scale: hidden (0) until manifest, then an elastic
        /// meniscus settle 0.28 → 1.00 (small overshoot, always exactly 1 once complete).
        /// </summary>
        public static float EvaluatePlayerDropletScale(float elapsed)
        {
            if (elapsed < AwakeningPulseEnd)
                return 0f;
            if (elapsed >= DropletManifestEnd)
                return ManifestEndScale;

            float t = Progress(elapsed, AwakeningPulseEnd, DropletManifestEnd);
            float baseCurve = SmoothStep(t);
            float overshoot = Mathf.Sin(t * Mathf.PI) * 0.10f * t;
            float scale = Mathf.Lerp(ManifestStartScale, ManifestEndScale, baseCurve) + overshoot;
            return Mathf.Clamp(scale, ManifestStartScale, 1.12f);
        }

        /// <summary>Meniscus light ring radius for ring 0/1 during the awakening pulse (0 when hidden).</summary>
        public static float EvaluateAwakeningRingRadius(float elapsed, int ringIndex)
        {
            float start = SeedSlideDownEnd + Mathf.Clamp(ringIndex, 0, 1) * 0.32f;
            float end = start + 0.68f;
            if (elapsed < start || elapsed > end)
                return 0f;

            float t = Progress(elapsed, start, end);
            return Mathf.Lerp(0.18f, 2.1f, 1f - (1f - t) * (1f - t));
        }

        public static float EvaluateAwakeningRingAlpha(float elapsed, int ringIndex)
        {
            float start = SeedSlideDownEnd + Mathf.Clamp(ringIndex, 0, 1) * 0.32f;
            float end = start + 0.68f;
            if (elapsed < start || elapsed > end)
                return 0f;
            return 1f - Progress(elapsed, start, end);
        }

        /// <summary>Title/whisper + vignette overlay alpha: fades in during the hold, out during handoff.</summary>
        public static float EvaluateOverlayAlpha(float elapsed)
        {
            if (elapsed < 0f)
                return 0f;
            if (elapsed < DarkGlassHoldEnd)
                return SmoothStep(Progress(elapsed, 0f, DarkGlassHoldEnd));
            if (elapsed < DropletManifestEnd)
                return 1f;
            if (elapsed < ControlHandoffEnd)
                return 1f - SmoothStep(Progress(elapsed, DropletManifestEnd, ControlHandoffEnd));
            return 0f;
        }

        /// <summary>Max fraction of the screen width each black side bar covers when fully closed.</summary>
        public const float SideBarMaxCoverage = 0.17f;
        public const float SideBarCloseStart = 0.10f;
        public const float SideBarCloseEnd = 0.95f;
        public const float SideBarOpenEnd = 4.25f;

        /// <summary>
        /// Cinematic side bars (0 = open, 1 = fully narrowed): they close in from the left and
        /// right while the seed falls, hold through the awakening and widen back out as the real
        /// droplet manifests and control is handed over.
        /// </summary>
        public static float EvaluateSideBarClosure01(float elapsed)
        {
            if (elapsed <= SideBarCloseStart || elapsed >= SideBarOpenEnd)
                return 0f;
            if (elapsed < SideBarCloseEnd)
                return SmoothStep(Progress(elapsed, SideBarCloseStart, SideBarCloseEnd));
            if (elapsed < AwakeningPulseEnd)
                return 1f;
            return 1f - SmoothStep(Progress(elapsed, AwakeningPulseEnd, SideBarOpenEnd));
        }

        /// <summary>
        /// Camera focus: starts high on the seed and pans top→bottom with it during the slide
        /// (x stays on the spawn so the S-curve doesn't wobble the frame), then rests on spawn.
        /// </summary>
        public static Vector2 EvaluateCameraFocus(Vector2 spawnPos, float elapsed)
        {
            Vector2 seed = EvaluateSeedPosition(spawnPos, elapsed);
            return new Vector2(spawnPos.x, seed.y);
        }

        /// <summary>Camera ortho-size multiplier: slightly tighter during the fall, a soft punch-in on awakening, back to 1.</summary>
        public static float EvaluateCameraZoom(float elapsed)
        {
            const float fallZoom = 0.80f;
            const float awakenZoom = 0.72f;
            if (elapsed < SeedSlideDownEnd)
                return fallZoom;
            if (elapsed < AwakeningPulseEnd)
                return Mathf.Lerp(fallZoom, awakenZoom, SmoothStep(Progress(elapsed, SeedSlideDownEnd, AwakeningPulseEnd)));
            if (elapsed < ControlHandoffEnd)
                return Mathf.Lerp(awakenZoom, 1f, SmoothStep(Progress(elapsed, AwakeningPulseEnd, ControlHandoffEnd)));
            return 1f;
        }

        private static float Progress(float elapsed, float start, float end)
        {
            return Mathf.Clamp01((elapsed - start) / Mathf.Max(0.0001f, end - start));
        }

        private static float EaseOutFriction(float t)
        {
            float u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        private static float SmoothStep(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }
    }
}
