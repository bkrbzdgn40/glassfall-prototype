using System;
using UnityEngine;

namespace Glassfall.Gameplay.Meta
{
    public enum StormPactId
    {
        ShortCircuit = 0,
        RelentlessEvents = 1,
        TwinWardens = 2,
        FragileGlass = 3,
        HyperStorm = 4,
        AridPane = 5
    }

    public readonly struct StormPactSpec
    {
        public StormPactSpec(
            StormPactId id,
            int pressureCost,
            string displayNameTr,
            string effectTr,
            string riskTr,
            Color accentColor)
        {
            Id = id;
            PressureCost = pressureCost;
            DisplayNameTr = displayNameTr;
            EffectTr = effectTr;
            RiskTr = riskTr;
            AccentColor = accentColor;
        }

        public StormPactId Id { get; }
        public int PressureCost { get; }
        public string DisplayNameTr { get; }
        public string EffectTr { get; }
        public string RiskTr { get; }
        public Color AccentColor { get; }
    }

    public readonly struct StormPactModifiers
    {
        public StormPactModifiers(
            int totalPressure,
            float xpMultiplier,
            float scoreMultiplier,
            float splitSeparationMultiplier,
            float linkDamageMultiplier,
            bool relentlessEvents,
            bool twinWardens,
            float incomingContaminationMultiplier,
            float cleanseRecoveryMultiplier,
            float enemySpeedMultiplier,
            float spawnIntervalMultiplier,
            float wetnessEvaporationMultiplier)
        {
            TotalPressure = totalPressure;
            XpMultiplier = xpMultiplier;
            ScoreMultiplier = scoreMultiplier;
            SplitSeparationMultiplier = splitSeparationMultiplier;
            LinkDamageMultiplier = linkDamageMultiplier;
            RelentlessEvents = relentlessEvents;
            TwinWardens = twinWardens;
            IncomingContaminationMultiplier = incomingContaminationMultiplier;
            CleanseRecoveryMultiplier = cleanseRecoveryMultiplier;
            EnemySpeedMultiplier = enemySpeedMultiplier;
            SpawnIntervalMultiplier = spawnIntervalMultiplier;
            WetnessEvaporationMultiplier = wetnessEvaporationMultiplier;
        }

        public int TotalPressure { get; }
        public float XpMultiplier { get; }
        public float ScoreMultiplier { get; }
        public float SplitSeparationMultiplier { get; }
        public float LinkDamageMultiplier { get; }
        public bool RelentlessEvents { get; }
        public bool TwinWardens { get; }
        public float IncomingContaminationMultiplier { get; }
        public float CleanseRecoveryMultiplier { get; }
        public float EnemySpeedMultiplier { get; }
        public float SpawnIntervalMultiplier { get; }
        public float WetnessEvaporationMultiplier { get; }

        public static StormPactModifiers Default => new StormPactModifiers(
            totalPressure: 0,
            xpMultiplier: 1f,
            scoreMultiplier: 1f,
            splitSeparationMultiplier: 1f,
            linkDamageMultiplier: 1f,
            relentlessEvents: false,
            twinWardens: false,
            incomingContaminationMultiplier: 1f,
            cleanseRecoveryMultiplier: 1f,
            enemySpeedMultiplier: 1f,
            spawnIntervalMultiplier: 1f,
            wetnessEvaporationMultiplier: 1f);
    }

    public static class StormPactRules
    {
        public const int PactCount = 6;
        public const int MaxPressure = 10;
        public const int ValidMask = (1 << PactCount) - 1;

        private static readonly StormPactSpec[] Specs =
        {
            new StormPactSpec(
                StormPactId.ShortCircuit,
                1,
                "KISA DEVRE",
                "Bağ temel hasarı +%20 artar",
                "Azami bölünme mesafesi -%22 kısalır",
                new Color(0.55f, 0.88f, 1.00f, 1f)),
            new StormPactSpec(
                StormPactId.RelentlessEvents,
                2,
                "AŞIRI YAĞIŞ",
                "1. bölümde de olay başlar; dalga başına 2 cam olayı",
                "Savaş temposu kesintisiz olaylarla yoğunlaşır",
                new Color(1.00f, 0.82f, 0.28f, 1f)),
            new StormPactSpec(
                StormPactId.TwinWardens,
                2,
                "ÇİFTE NÖBETÇİ",
                "Yüksek basınç ustalık mührü",
                "Mini-Boss’lar +%25 can ve 2 eşzamanlı mutasyonla gelir",
                new Color(1.00f, 0.44f, 0.62f, 1f)),
            new StormPactSpec(
                StormPactId.FragileGlass,
                2,
                "KIRILGAN CAM",
                "Arınma ve temizleme etkileri +%20 güçlenir",
                "Alınan kirlilik hasarı +%30 artar",
                new Color(1.00f, 0.56f, 0.24f, 1f)),
            new StormPactSpec(
                StormPactId.HyperStorm,
                1,
                "HIZLI FIRTINA",
                "Daha hızlı dalga akışı",
                "Düşmanlar +%18 hızlı, çıkış aralığı -%15 kısa",
                new Color(0.80f, 0.52f, 1.00f, 1f)),
            new StormPactSpec(
                StormPactId.AridPane,
                2,
                "KURU YÜZEY",
                "Hassas ıslak rota ustalık testi",
                "Islaklık buharlaşması +%35 hızlanır",
                new Color(1.00f, 0.68f, 0.30f, 1f))
        };

        public static StormPactSpec[] GetAllSpecs()
        {
            StormPactSpec[] copy = new StormPactSpec[Specs.Length];
            Array.Copy(Specs, copy, Specs.Length);
            return copy;
        }

        public static StormPactSpec GetSpec(StormPactId id)
        {
            int idx = (int)id;
            if (idx >= 0 && idx < Specs.Length)
                return Specs[idx];
            return Specs[0];
        }

        public static int GetMaskBit(StormPactId id)
        {
            int idx = (int)id;
            return idx >= 0 && idx < PactCount ? (1 << idx) : 0;
        }

        public static int SanitizeMask(int mask) => mask & ValidMask;

        public static bool HasPact(int mask, StormPactId id)
        {
            int bit = GetMaskBit(id);
            return bit != 0 && (mask & bit) != 0;
        }

        public static int ComputeTotalPressure(int mask)
        {
            int clean = SanitizeMask(mask);
            int total = 0;
            for (int i = 0; i < Specs.Length; i++)
            {
                if ((clean & (1 << i)) != 0)
                    total += Specs[i].PressureCost;
            }
            return Mathf.Clamp(total, 0, MaxPressure);
        }

        public static StormPactModifiers EvaluateModifiers(int mask)
        {
            int clean = SanitizeMask(mask);
            int pressure = ComputeTotalPressure(clean);
            bool shortCircuit = HasPact(clean, StormPactId.ShortCircuit);
            bool relentless = HasPact(clean, StormPactId.RelentlessEvents);
            bool twinWardens = HasPact(clean, StormPactId.TwinWardens);
            bool fragileGlass = HasPact(clean, StormPactId.FragileGlass);
            bool hyperStorm = HasPact(clean, StormPactId.HyperStorm);
            bool aridPane = HasPact(clean, StormPactId.AridPane);

            return new StormPactModifiers(
                totalPressure: pressure,
                xpMultiplier: 1f + pressure * 0.12f,
                scoreMultiplier: 1f + pressure * 0.15f,
                splitSeparationMultiplier: shortCircuit ? 0.78f : 1f,
                linkDamageMultiplier: shortCircuit ? 1.20f : 1f,
                relentlessEvents: relentless,
                twinWardens: twinWardens,
                incomingContaminationMultiplier: fragileGlass ? 1.30f : 1f,
                cleanseRecoveryMultiplier: fragileGlass ? 1.20f : 1f,
                enemySpeedMultiplier: hyperStorm ? 1.18f : 1f,
                spawnIntervalMultiplier: hyperStorm ? 0.85f : 1f,
                wetnessEvaporationMultiplier: aridPane ? 1.35f : 1f);
        }
    }
}
