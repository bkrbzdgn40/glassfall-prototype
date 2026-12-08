using System;
using System.Collections.Generic;
using Glassfall.Gameplay.Rewards;
using UnityEngine;

namespace Glassfall.Gameplay.Builds
{
    public enum SynergyEvolutionId
    {
        None = 0,
        PrismTempest = 1,
        CryoPrison = 2,
        ChainFuse = 3,
        SteamSupernova = 4,
        HyperRicochet = 5,
        VortexBlade = 6
    }

    public readonly struct SynergyEvolutionSpec
    {
        public SynergyEvolutionSpec(
            SynergyEvolutionId id,
            LinkMorphId requiredMorph,
            MidRunReward requiredReward,
            string displayNameTr,
            string summaryTr,
            Color accentColor)
        {
            Id = id;
            RequiredMorph = requiredMorph;
            RequiredReward = requiredReward;
            DisplayNameTr = displayNameTr;
            SummaryTr = summaryTr;
            AccentColor = accentColor;
        }

        public SynergyEvolutionId Id { get; }
        public LinkMorphId RequiredMorph { get; }
        public MidRunReward RequiredReward { get; }
        public string DisplayNameTr { get; }
        public string SummaryTr { get; }
        public Color AccentColor { get; }
    }

    public static class SynergyEvolutionRules
    {
        public const int EvolutionCount = 6;

        private static readonly SynergyEvolutionSpec[] Specs =
        {
            new SynergyEvolutionSpec(
                SynergyEvolutionId.PrismTempest,
                LinkMorphId.TriPrismAnchor,
                MidRunReward.ArcSpill,
                "PRİZMA FIRTINASI",
                "Üçgen Kafes içindeki hedefler 4.2m çevredeki tüm düşmanlara %65 zincirleme şimşek sıçratır.",
                new Color(0.55f, 0.94f, 1.00f, 1f)),
            new SynergyEvolutionSpec(
                SynergyEvolutionId.CryoPrison,
                LinkMorphId.TriPrismAnchor,
                MidRunReward.SlowEvaporation,
                "BUZUL KAFES",
                "Üçgen Kafes merkezine sürekli ıslaklık bırakır ve içindeki düşmanları %40 yavaşlatır.",
                new Color(0.36f, 0.84f, 1.00f, 1f)),
            new SynergyEvolutionSpec(
                SynergyEvolutionId.ChainFuse,
                LinkMorphId.VolatileTrail,
                MidRunReward.ConductiveResidue,
                "ZİNCİRLEME FÜNYE",
                "Simya İzi 7 ıslak cebe kadar sıçrar, tutuşma eşiği düşer ve patlama çapı +%30 büyür.",
                new Color(0.34f, 1.00f, 0.72f, 1f)),
            new SynergyEvolutionSpec(
                SynergyEvolutionId.SteamSupernova,
                LinkMorphId.VolatileTrail,
                MidRunReward.HydroSnap,
                "BUHAR PATLAMASI",
                "Simya İzi patlamaları +%35 hasar verir ve arındırıcı buhar (-%2.5 kirlilik) yayar.",
                new Color(1.00f, 0.84f, 0.36f, 1f)),
            new SynergyEvolutionSpec(
                SynergyEvolutionId.HyperRicochet,
                LinkMorphId.SlingshotTether,
                MidRunReward.DenseCore,
                "ÇİFTE LANGIRT",
                "Sapan fırlaması cam duvarlardan 2 kez seker; langırt hasarı ve itme gücü +%40 artar.",
                new Color(1.00f, 0.64f, 0.24f, 1f)),
            new SynergyEvolutionSpec(
                SynergyEvolutionId.VortexBlade,
                LinkMorphId.EchoOrbit,
                MidRunReward.ElasticMembrane,
                "GİRDAP BIÇAĞI",
                "Yörünge aynası +%35 hızlı döner ve çevredeki düşmanları bağ hattına doğru vakumlar.",
                new Color(0.90f, 0.54f, 1.00f, 1f))
        };

        public static SynergyEvolutionSpec[] GetAllSpecs()
        {
            SynergyEvolutionSpec[] copy = new SynergyEvolutionSpec[Specs.Length];
            Array.Copy(Specs, copy, Specs.Length);
            return copy;
        }

        public static SynergyEvolutionSpec GetSpec(SynergyEvolutionId id)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].Id == id)
                    return Specs[i];
            }

            return Specs[0];
        }

        public static int GetMaskBit(SynergyEvolutionId id)
        {
            int idx = (int)id - 1;
            return idx >= 0 && idx < EvolutionCount ? (1 << idx) : 0;
        }

        public static bool HasEvolution(int mask, SynergyEvolutionId id)
        {
            int bit = GetMaskBit(id);
            return bit != 0 && (mask & bit) != 0;
        }

        public static int EvaluateUnlockedMask(
            LinkMorphId primaryMorph,
            LinkMorphId secondaryMorph,
            IReadOnlyList<MidRunReward> selectedRewards)
        {
            if (selectedRewards == null || selectedRewards.Count == 0)
                return 0;

            int mask = 0;
            for (int i = 0; i < Specs.Length; i++)
            {
                SynergyEvolutionSpec spec = Specs[i];
                bool hasMorph = primaryMorph == spec.RequiredMorph || secondaryMorph == spec.RequiredMorph;
                if (!hasMorph)
                    continue;

                if (ContainsReward(selectedRewards, spec.RequiredReward))
                    mask |= GetMaskBit(spec.Id);
            }

            return mask;
        }

        private static bool ContainsReward(IReadOnlyList<MidRunReward> list, MidRunReward target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target)
                    return true;
            }
            return false;
        }
    }
}
