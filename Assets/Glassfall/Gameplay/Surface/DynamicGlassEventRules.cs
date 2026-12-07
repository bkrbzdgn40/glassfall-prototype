using UnityEngine;

namespace Glassfall.Gameplay.Surface
{
    public enum DynamicGlassEventType
    {
        None = 0,
        GoldenDownpour = 1,
        PressureFracture = 2,
        GridSurge = 3,
        CryoGale = 4
    }

    public readonly struct DynamicGlassEventSpec
    {
        public readonly DynamicGlassEventType Type;
        public readonly string TitleTr;
        public readonly string SubtitleTr;
        public readonly float DurationSeconds;
        public readonly Color AccentColor;

        public DynamicGlassEventSpec(
            DynamicGlassEventType type,
            string titleTr,
            string subtitleTr,
            float durationSeconds,
            Color accentColor)
        {
            Type = type;
            TitleTr = titleTr;
            SubtitleTr = subtitleTr;
            DurationSeconds = durationSeconds;
            AccentColor = accentColor;
        }
    }

    public static class DynamicGlassEventRules
    {
        public static bool IsEncounterEligible(int encounterIndex, bool isWorldBoss)
        {
            if (isWorldBoss)
                return false;

            // Encounter 1 stays a clean onboarding wave without overlapping glass events.
            return encounterIndex >= 2;
        }

        public static DynamicGlassEventSpec GetSpec(DynamicGlassEventType type)
        {
            return type switch
            {
                DynamicGlassEventType.GoldenDownpour => new DynamicGlassEventSpec(
                    DynamicGlassEventType.GoldenDownpour,
                    "ALTIN SAĞANAK",
                    "Altın damlaları topla  ·  Kütle + Çığ + XP",
                    8.0f,
                    new Color(1f, 0.84f, 0.28f, 1f)),
                DynamicGlassEventType.PressureFracture => new DynamicGlassEventSpec(
                    DynamicGlassEventType.PressureFracture,
                    "BASINÇ ÇATLAĞI",
                    "Bağ geçir ya da düşmanı çek  ·  Zırh kırıcı patlama",
                    12.0f,
                    new Color(1f, 0.52f, 0.24f, 1f)),
                DynamicGlassEventType.GridSurge => new DynamicGlassEventSpec(
                    DynamicGlassEventType.GridSurge,
                    "AŞIRI AKIM",
                    "Bağ +%40 hasar  ·  Düşmanlar +%25 hızlı",
                    10.0f,
                    new Color(0.76f, 0.48f, 1f, 1f)),
                DynamicGlassEventType.CryoGale => new DynamicGlassEventSpec(
                    DynamicGlassEventType.CryoGale,
                    "BUZUL RÜZGÂRI",
                    "Rüzgâr yönünde hızlan  ·  Düşmanları savur",
                    8.0f,
                    new Color(0.45f, 0.90f, 1f, 1f)),
                _ => new DynamicGlassEventSpec(
                    DynamicGlassEventType.None,
                    string.Empty,
                    string.Empty,
                    0f,
                    Color.white)
            };
        }

        public static DynamicGlassEventType PickEventForEncounter(
            int runSeed,
            int encounterIndex,
            DynamicGlassEventType previous)
        {
            int hash = unchecked(runSeed * 486187739 + encounterIndex * 265443576);
            int idx = (hash & 0x7FFFFFFF) % 4;
            DynamicGlassEventType candidate = (DynamicGlassEventType)(idx + 1);
            if (candidate == previous)
                candidate = (DynamicGlassEventType)(((idx + 1) % 4) + 1);
            return candidate;
        }
    }
}
