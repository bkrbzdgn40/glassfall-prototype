using System;
using UnityEngine;

namespace Glassfall.Gameplay.Run
{
    public enum BranchRoomType
    {
        None = 0,
        EliteStormWave = 1,
        PurifyingSpring = 2,
        RelicVault = 3,
        PrismSurge = 4
    }

    public readonly struct BranchRoomSpec
    {
        public BranchRoomSpec(
            BranchRoomType type,
            string displayNameTr,
            string badgeTr,
            string rewardSummaryTr,
            string riskSummaryTr,
            string hudBadgeTr,
            Color accentColor,
            bool isHighRisk)
        {
            Type = type;
            DisplayNameTr = displayNameTr;
            BadgeTr = badgeTr;
            RewardSummaryTr = rewardSummaryTr;
            RiskSummaryTr = riskSummaryTr;
            HudBadgeTr = hudBadgeTr;
            AccentColor = accentColor;
            IsHighRisk = isHighRisk;
        }

        public BranchRoomType Type { get; }
        public string DisplayNameTr { get; }
        public string BadgeTr { get; }
        public string RewardSummaryTr { get; }
        public string RiskSummaryTr { get; }
        public string HudBadgeTr { get; }
        public Color AccentColor { get; }
        public bool IsHighRisk { get; }
    }

    /// <summary>
    /// Deterministic 2-door glass route branching rules offered between regular encounters.
    /// </summary>
    public static class BranchRoomRules
    {
        public const int RoomTypeCount = 4;

        private static readonly BranchRoomSpec[] Specs =
        {
            new BranchRoomSpec(
                BranchRoomType.EliteStormWave,
                "ELİT FIRTINA DALGASI",
                "⚡ YÜKSEK RİSK · 2x XP",
                "2x Meta XP  ·  Kesin Yadigâr Düşüşü  ·  +1 Kart Yenileme",
                "Sonraki dalga +%30 daha yoğun ve hızlı akar",
                "⚡ ELİT DALGA · 2x XP",
                new Color(1.00f, 0.56f, 0.18f, 1f),
                isHighRisk: true),

            new BranchRoomSpec(
                BranchRoomType.PurifyingSpring,
                "ARINMA KAYNAĞI",
                "💧 GÜVENLİ ROTA",
                "%35 kirlilik anında temizlenir  ·  +3.0 kütle  ·  +6 nötr damla",
                "Risk yok — toparlanma ve arınma odası",
                "💧 ARINMA KAYNAĞI",
                new Color(0.24f, 0.96f, 0.78f, 1f),
                isHighRisk: false),

            new BranchRoomSpec(
                BranchRoomType.RelicVault,
                "YADİGÂR MAHZENİ",
                "✦ AKTİF EŞYA",
                "Anında yeni bir [Q]/[E] Aktif Yadigâr kazan  ·  +%20 Çığ şarjı",
                "Standart dalga zorluğu",
                "✦ YADİGÂR MAHZENİ",
                new Color(1.00f, 0.84f, 0.28f, 1f),
                isHighRisk: false),

            new BranchRoomSpec(
                BranchRoomType.PrismSurge,
                "PRİZMA AKIMI",
                "◈ TEMPO & GÜÇ",
                "+%55 Çığ şarjı  ·  Sonraki savaşta +%15 Bağ Hasarı  ·  Ek hız şeridi",
                "Standart dalga zorluğu",
                "◈ PRİZMA AKIMI · +%15 HASAR",
                new Color(0.56f, 0.82f, 1.00f, 1f),
                isHighRisk: false)
        };

        public static BranchRoomSpec GetSpec(BranchRoomType type)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].Type == type)
                    return Specs[i];
            }

            return Specs[0];
        }

        public static BranchRoomSpec[] GetAllSpecs()
        {
            BranchRoomSpec[] copy = new BranchRoomSpec[Specs.Length];
            Array.Copy(Specs, copy, Specs.Length);
            return copy;
        }

        public static void RollTwoDistinctOptions(
            int seed,
            int nextEncounterIndex,
            out BranchRoomType first,
            out BranchRoomType second)
        {
            int hash = unchecked(seed * 73856093 ^ (nextEncounterIndex * 19349663) ^ 0x3D17B5);
            System.Random rng = new System.Random(hash);

            int firstIdx = rng.Next(0, Specs.Length);
            int offset = rng.Next(1, Specs.Length);
            int secondIdx = (firstIdx + offset) % Specs.Length;

            first = Specs[firstIdx].Type;
            second = Specs[secondIdx].Type;
        }
    }
}
