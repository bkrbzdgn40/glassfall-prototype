using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    public enum TimeScaleLayer
    {
        Hitstop = 0,
        BossDeathSlowMo = 1,
        BossDeathFreeze = 2,
        ModalReward = 3,
        RunSummary = 4,
        Pause = 5
    }

    /// <summary>
    /// Centralized priority-based Time.timeScale arbiter so Pause, RunSummary,
    /// MidRunReward, Boss Death Slow-Mo/Freeze, and Hitstop can never overwrite
    /// each other or leave the game permanently soft-locked at Time.timeScale == 0.
    /// Highest active layer always wins.
    /// </summary>
    public static class TimeScaleArbiter
    {
        private const int LayerCount = 6;
        private static readonly bool[] ActiveLayers = new bool[LayerCount];
        private static readonly float[] LayerScales = new float[LayerCount];
        private static float _baseTimeScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            for (int i = 0; i < LayerCount; i++)
            {
                ActiveLayers[i] = false;
                LayerScales[i] = 1f;
            }
            _baseTimeScale = 1f;
            Time.timeScale = 1f;
        }

        public static void SetLayer(TimeScaleLayer layer, float timeScale)
        {
            int idx = (int)layer;
            if (idx < 0 || idx >= LayerCount)
                return;

            if (!HasAnyActiveLayer())
                _baseTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;

            ActiveLayers[idx] = true;
            LayerScales[idx] = Mathf.Clamp(timeScale, 0f, 4f);
            ApplyEffectiveTimeScale();
        }

        public static void ClearLayer(TimeScaleLayer layer)
        {
            int idx = (int)layer;
            if (idx < 0 || idx >= LayerCount)
                return;

            if (!ActiveLayers[idx])
                return;

            ActiveLayers[idx] = false;
            LayerScales[idx] = 1f;
            ApplyEffectiveTimeScale();
            if (!HasAnyActiveLayer())
                _baseTimeScale = 1f;
        }

        public static bool IsLayerActive(TimeScaleLayer layer)
        {
            int idx = (int)layer;
            return idx >= 0 && idx < LayerCount && ActiveLayers[idx];
        }

        public static float ComputeEffectiveTimeScale()
        {
            for (int i = LayerCount - 1; i >= 0; i--)
            {
                if (ActiveLayers[i])
                    return LayerScales[i];
            }
            return _baseTimeScale;
        }

        private static bool HasAnyActiveLayer()
        {
            for (int i = 0; i < LayerCount; i++)
            {
                if (ActiveLayers[i])
                    return true;
            }
            return false;
        }

        private static void ApplyEffectiveTimeScale()
        {
            Time.timeScale = ComputeEffectiveTimeScale();
        }
    }
}
