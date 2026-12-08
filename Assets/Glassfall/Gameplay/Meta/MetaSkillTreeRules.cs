using System;
using UnityEngine;

namespace Glassfall.Gameplay.Meta
{
    public enum MetaSkillBranch
    {
        FlowAndMass = 0,
        ArcAndResonance = 1,
        GlassMastery = 2
    }

    public enum MetaSkillNodeId
    {
        StartingMass = 0,
        SurfaceSpeed = 1,
        PurifiedMembrane = 2,
        AvalancheStart = 3,

        KeenLink = 4,
        EfficientCell = 5,
        CoreBreaker = 6,
        ShockwaveMaster = 7,

        WisdomDew = 8,
        WideAttraction = 9,
        DoubleChance = 10,
        LiquidAlchemy = 11
    }

    public readonly struct MetaSkillNodeSpec
    {
        public MetaSkillNodeSpec(
            MetaSkillNodeId id,
            MetaSkillBranch branch,
            int tier,
            int maxRank,
            MetaSkillNodeId? prerequisite,
            string displayNameTr,
            string effectSummaryTr,
            string detailTr)
        {
            Id = id;
            Branch = branch;
            Tier = tier;
            MaxRank = maxRank;
            Prerequisite = prerequisite;
            DisplayNameTr = displayNameTr;
            EffectSummaryTr = effectSummaryTr;
            DetailTr = detailTr;
        }

        public MetaSkillNodeId Id { get; }
        public MetaSkillBranch Branch { get; }
        public int Tier { get; }
        public int MaxRank { get; }
        public MetaSkillNodeId? Prerequisite { get; }
        public string DisplayNameTr { get; }
        public string EffectSummaryTr { get; }
        public string DetailTr { get; }
    }

    [Serializable]
    public sealed class MetaProgressionProfile
    {
        public int Version = 1;
        public int TotalXp;
        public int Level = 1;
        public int[] NodeRanks = new int[MetaSkillTreeRules.NodeCount];
        public int BossesDefeatedMask;
        public string SelectedLiquidFormId = "pure_water";
        public int SelectedStormPactsMask;
        public int HighestLoopReached;
        public int HighestPressureCleared;
        // Phase 1 Worlds: bit 0 = FirstRainCore, bit 1 = ShatteredNeonPrism, bit 2 = SpireLightningSeal
        public int SymbolicKeysMask;
        public int SelectedWorldIndex;

        public int TotalSkillPoints => Mathf.Clamp(Level - 1, 0, MetaSkillTreeRules.MaxSkillPoints);

        public int SpentSkillPoints
        {
            get
            {
                if (NodeRanks == null)
                    return 0;

                int sum = 0;
                for (int i = 0; i < NodeRanks.Length; i++)
                    sum += Mathf.Max(0, NodeRanks[i]);
                return sum;
            }
        }

        public int AvailableSkillPoints => Mathf.Max(0, TotalSkillPoints - SpentSkillPoints);

        public int GetRank(MetaSkillNodeId id)
        {
            EnsureValid();
            int idx = (int)id;
            return idx >= 0 && idx < NodeRanks.Length ? NodeRanks[idx] : 0;
        }

        public void EnsureValid()
        {
            if (Version <= 0)
                Version = 1;
            if (TotalXp < 0)
                TotalXp = 0;
            // Only bits 0..2 correspond to World 1..3 bosses
            BossesDefeatedMask &= 0b111;
            // Backwards-compatible migration: any boss already defeated in an older save
            // automatically owns the matching Symbolic Key (and therefore the next world's unlock).
            SymbolicKeysMask &= WorldCampaignRules.ValidKeysMask;
            SymbolicKeysMask |= BossesDefeatedMask;
            SelectedWorldIndex = WorldCampaignRules.ClampWorldIndex(SelectedWorldIndex);
            if (!WorldCampaignRules.IsWorldUnlocked(SymbolicKeysMask, (WorldCampaignId)SelectedWorldIndex))
                SelectedWorldIndex = 0;
            SelectedStormPactsMask = StormPactRules.SanitizeMask(SelectedStormPactsMask);
            if (HighestLoopReached < 0)
                HighestLoopReached = 0;
            HighestPressureCleared = Mathf.Clamp(HighestPressureCleared, 0, StormPactRules.MaxPressure);
            if (string.IsNullOrEmpty(SelectedLiquidFormId))
                SelectedLiquidFormId = "pure_water";

            if (NodeRanks == null || NodeRanks.Length != MetaSkillTreeRules.NodeCount)
            {
                int[] resized = new int[MetaSkillTreeRules.NodeCount];
                if (NodeRanks != null)
                {
                    int copyLen = Mathf.Min(NodeRanks.Length, resized.Length);
                    Array.Copy(NodeRanks, resized, copyLen);
                }
                NodeRanks = resized;
            }

            MetaSkillTreeRules.SyncLevelFromTotalXp(this);

            // Clamp individual ranks to spec max ranks
            MetaSkillNodeSpec[] specs = MetaSkillTreeRules.GetAllNodeSpecs();
            for (int i = 0; i < specs.Length; i++)
            {
                NodeRanks[i] = Mathf.Clamp(NodeRanks[i], 0, specs[i].MaxRank);
            }

            // Enforce prerequisite chain integrity (top-down by tier so orphaned higher-tier ranks are cleared)
            for (int tier = 2; tier <= 4; tier++)
            {
                for (int i = 0; i < specs.Length; i++)
                {
                    if (specs[i].Tier != tier || NodeRanks[i] <= 0)
                        continue;
                    if (specs[i].Prerequisite.HasValue && NodeRanks[(int)specs[i].Prerequisite.Value] <= 0)
                        NodeRanks[i] = 0;
                }
            }

            // If spent points somehow exceed total points (corrupted save), trim from highest tiers down
            int overflow = SpentSkillPoints - TotalSkillPoints;
            if (overflow > 0)
            {
                for (int tier = 4; tier >= 1 && overflow > 0; tier--)
                {
                    for (int i = 0; i < specs.Length && overflow > 0; i++)
                    {
                        if (specs[i].Tier != tier || NodeRanks[i] <= 0)
                            continue;
                        int cut = Mathf.Min(NodeRanks[i], overflow);
                        NodeRanks[i] -= cut;
                        overflow -= cut;
                    }
                }
            }
        }
    }

    public readonly struct MetaSkillModifiers
    {
        public static MetaSkillModifiers Default => new MetaSkillModifiers(
            startingMassBonus: 0f,
            moveSpeedMultiplier: 1f,
            contaminationDamageMultiplier: 1f,
            worldStartAvalancheCharge01: 0f,
            avalancheDurationBonusSeconds: 0f,
            linkDamageMultiplier: 1f,
            splitCostMultiplier: 1f,
            bossCoreCritAndStaggerMultiplier: 1f,
            snapMergeDamageMultiplier: 1f,
            snapMergeRadiusMultiplier: 1f,
            xpGainMultiplier: 1f,
            mergedAttractionAndCollectionMultiplier: 1f,
            rewardRerollCharges: 0,
            grantStarterPassiveReward: false);

        public MetaSkillModifiers(
            float startingMassBonus,
            float moveSpeedMultiplier,
            float contaminationDamageMultiplier,
            float worldStartAvalancheCharge01,
            float avalancheDurationBonusSeconds,
            float linkDamageMultiplier,
            float splitCostMultiplier,
            float bossCoreCritAndStaggerMultiplier,
            float snapMergeDamageMultiplier,
            float snapMergeRadiusMultiplier,
            float xpGainMultiplier,
            float mergedAttractionAndCollectionMultiplier,
            int rewardRerollCharges,
            bool grantStarterPassiveReward)
        {
            StartingMassBonus = startingMassBonus;
            MoveSpeedMultiplier = moveSpeedMultiplier;
            ContaminationDamageMultiplier = contaminationDamageMultiplier;
            WorldStartAvalancheCharge01 = worldStartAvalancheCharge01;
            AvalancheDurationBonusSeconds = avalancheDurationBonusSeconds;
            LinkDamageMultiplier = linkDamageMultiplier;
            SplitCostMultiplier = splitCostMultiplier;
            BossCoreCritAndStaggerMultiplier = bossCoreCritAndStaggerMultiplier;
            SnapMergeDamageMultiplier = snapMergeDamageMultiplier;
            SnapMergeRadiusMultiplier = snapMergeRadiusMultiplier;
            XpGainMultiplier = xpGainMultiplier;
            MergedAttractionAndCollectionMultiplier = mergedAttractionAndCollectionMultiplier;
            RewardRerollCharges = rewardRerollCharges;
            GrantStarterPassiveReward = grantStarterPassiveReward;
        }

        public float StartingMassBonus { get; }
        public float MoveSpeedMultiplier { get; }
        public float ContaminationDamageMultiplier { get; }
        public float WorldStartAvalancheCharge01 { get; }
        public float AvalancheDurationBonusSeconds { get; }
        public float LinkDamageMultiplier { get; }
        public float SplitCostMultiplier { get; }
        public float BossCoreCritAndStaggerMultiplier { get; }
        public float SnapMergeDamageMultiplier { get; }
        public float SnapMergeRadiusMultiplier { get; }
        public float XpGainMultiplier { get; }
        public float MergedAttractionAndCollectionMultiplier { get; }
        public int RewardRerollCharges { get; }
        public bool GrantStarterPassiveReward { get; }
    }

    public static class MetaSkillTreeRules
    {
        public const int MaxLevel = 30;
        public const int MaxSkillPoints = MaxLevel - 1; // 29 total ranks across 12 Phase 1 nodes
        public const int NodeCount = 12;

        private static readonly MetaSkillNodeSpec[] Specs =
        {
            // Branch 1: Flow & Mass (Akış & Kütle)
            new MetaSkillNodeSpec(
                MetaSkillNodeId.StartingMass,
                MetaSkillBranch.FlowAndMass,
                tier: 1,
                maxRank: 3,
                prerequisite: null,
                displayNameTr: "BAŞLANGIÇ KÜTLESİ",
                effectSummaryTr: "+1.5 başlangıç kütlesi / seviye",
                detailTr: "Her koşuya daha büyük bir damla olarak başlarsın (+1.5 / +3.0 / +4.5 kütle)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.SurfaceSpeed,
                MetaSkillBranch.FlowAndMass,
                tier: 2,
                maxRank: 3,
                prerequisite: MetaSkillNodeId.StartingMass,
                displayNameTr: "YÜZEY HIZI",
                effectSummaryTr: "+%5 hareket hızı / seviye",
                detailTr: "Cam yüzeyindeki maksimum kayma hızın artar (+%5 / +%10 / +%15)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.PurifiedMembrane,
                MetaSkillBranch.FlowAndMass,
                tier: 3,
                maxRank: 3,
                prerequisite: MetaSkillNodeId.SurfaceSpeed,
                displayNameTr: "ARINMIŞ ZAR",
                effectSummaryTr: "-%6 kirlilik hasarı / seviye",
                detailTr: "Düşman ve boss saldırılarından alınan kirlilik hasarını azaltır (-%6 / -%12 / -%18)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.AvalancheStart,
                MetaSkillBranch.FlowAndMass,
                tier: 4,
                maxRank: 1,
                prerequisite: MetaSkillNodeId.PurifiedMembrane,
                displayNameTr: "ÇIĞ BAŞLANGICI",
                effectSummaryTr: "Dünya başı %60 Çığ +0.75s",
                detailTr: "Her yeni dünyada Yüzey Gerilimi %60 dolu başlar ve Çığ Akışı +0.75 sn daha uzun sürer."),

            // Branch 2: Arc & Resonance (Ark & Rezonans)
            new MetaSkillNodeSpec(
                MetaSkillNodeId.KeenLink,
                MetaSkillBranch.ArcAndResonance,
                tier: 1,
                maxRank: 3,
                prerequisite: null,
                displayNameTr: "KESKİN BAĞ",
                effectSummaryTr: "+%6 temel bağ hasarı / seviye",
                detailTr: "Bölünmüş elektrik bağının temel kesme gücünü artırır (+%6 / +%12 / +%18)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.EfficientCell,
                MetaSkillBranch.ArcAndResonance,
                tier: 2,
                maxRank: 3,
                prerequisite: MetaSkillNodeId.KeenLink,
                displayNameTr: "VERİMLİ HÜCRE",
                effectSummaryTr: "-%10 bölünme maliyeti / seviye",
                detailTr: "İkiye bölünürken harcanan kütle maliyetini düşürür (-%10 / -%20 / -%30)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.CoreBreaker,
                MetaSkillBranch.ArcAndResonance,
                tier: 3,
                maxRank: 3,
                prerequisite: MetaSkillNodeId.EfficientCell,
                displayNameTr: "ÇEKİRDEK KIRICI",
                effectSummaryTr: "+%8 Boss kritik & sersemletme",
                detailTr: "World Boss çekirdek kritik hasarını ve sersemletme birikimini artırır (+%8 / +%16 / +%24)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.ShockwaveMaster,
                MetaSkillBranch.ArcAndResonance,
                tier: 4,
                maxRank: 1,
                prerequisite: MetaSkillNodeId.CoreBreaker,
                displayNameTr: "ŞOK DALGA USTASI",
                effectSummaryTr: "Snap-Merge +%30 hasar +%25 alan",
                detailTr: "Hızlı birleşme (Snap-Merge) şok dalgası +%30 daha fazla hasar verir ve +%25 genişler."),

            // Branch 3: Glass Mastery (Cam Hakimiyeti)
            new MetaSkillNodeSpec(
                MetaSkillNodeId.WisdomDew,
                MetaSkillBranch.GlassMastery,
                tier: 1,
                maxRank: 3,
                prerequisite: null,
                displayNameTr: "BİLGELİK ÇİYİ",
                effectSummaryTr: "+%12 XP kazancı / seviye",
                detailTr: "Düşmanlardan, Mini-Boss ve World Boss'lardan kazanılan tüm XP artar (+%12 / +%24 / +%36)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.WideAttraction,
                MetaSkillBranch.GlassMastery,
                tier: 2,
                maxRank: 3,
                prerequisite: MetaSkillNodeId.WisdomDew,
                displayNameTr: "GENİŞ ÇEKİM",
                effectSummaryTr: "+%10 çekim & toplama verimi",
                detailTr: "Birleşik formda nötr damla çekim alanı ve toplanan kütle verimi artar (+%10 / +%20 / +%30)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.DoubleChance,
                MetaSkillBranch.GlassMastery,
                tier: 3,
                maxRank: 2,
                prerequisite: MetaSkillNodeId.WideAttraction,
                displayNameTr: "ÇİFTE ŞANS",
                effectSummaryTr: "Koşu başı +1 kart yenileme",
                detailTr: "Ödül ekranında beğenmediğin prizma kartlarını ücretsiz yenileme hakkı verir (1 / 2 hak)."),
            new MetaSkillNodeSpec(
                MetaSkillNodeId.LiquidAlchemy,
                MetaSkillBranch.GlassMastery,
                tier: 4,
                maxRank: 1,
                prerequisite: MetaSkillNodeId.DoubleChance,
                displayNameTr: "SIVI SİMYASI",
                effectSummaryTr: "Koşu başı +1 rastgele yükseltme",
                detailTr: "Her yeni koşuya 1 ücretsiz pasif yükseltme ile başlarsın.")
        };

        public static int GetXpRequiredForLevel(int level)
        {
            int safeLevel = Mathf.Max(1, level);
            if (safeLevel >= MaxLevel)
                return 0;
            return 100 + (safeLevel - 1) * 65;
        }

        public static int GetTotalXpForLevel(int targetLevel)
        {
            int clamped = Mathf.Clamp(targetLevel, 1, MaxLevel);
            int total = 0;
            for (int lv = 1; lv < clamped; lv++)
                total += GetXpRequiredForLevel(lv);
            return total;
        }

        public static int ComputeLevelFromTotalXp(
            int totalXp,
            out int xpIntoLevel,
            out int xpForNextLevel)
        {
            int remaining = Mathf.Max(0, totalXp);
            int level = 1;
            while (level < MaxLevel)
            {
                int req = GetXpRequiredForLevel(level);
                if (remaining < req)
                {
                    xpIntoLevel = remaining;
                    xpForNextLevel = req;
                    return level;
                }

                remaining -= req;
                level++;
            }

            xpIntoLevel = 0;
            xpForNextLevel = 0;
            return MaxLevel;
        }

        public static void SyncLevelFromTotalXp(MetaProgressionProfile profile)
        {
            if (profile == null)
                return;

            int maxUsefulXp = GetTotalXpForLevel(MaxLevel);
            if (profile.TotalXp > maxUsefulXp)
                profile.TotalXp = maxUsefulXp;
            if (profile.TotalXp < 0)
                profile.TotalXp = 0;

            profile.Level = ComputeLevelFromTotalXp(profile.TotalXp, out _, out _);
        }

        public static MetaSkillNodeSpec GetNodeSpec(MetaSkillNodeId id)
        {
            int idx = (int)id;
            return idx >= 0 && idx < Specs.Length ? Specs[idx] : Specs[0];
        }

        public static MetaSkillNodeSpec[] GetAllNodeSpecs()
        {
            MetaSkillNodeSpec[] copy = new MetaSkillNodeSpec[Specs.Length];
            Array.Copy(Specs, copy, Specs.Length);
            return copy;
        }

        public static string GetBranchTitleTr(MetaSkillBranch branch)
        {
            switch (branch)
            {
                case MetaSkillBranch.FlowAndMass:
                    return "AKIŞ & KÜTLE";
                case MetaSkillBranch.ArcAndResonance:
                    return "ARK & REZONANS";
                default:
                    return "CAM HAKİMİYETİ";
            }
        }

        public static bool CanInvestPoint(MetaProgressionProfile profile, MetaSkillNodeId id)
        {
            if (profile == null)
                return false;

            profile.EnsureValid();
            if (profile.AvailableSkillPoints <= 0)
                return false;

            MetaSkillNodeSpec spec = GetNodeSpec(id);
            int currentRank = profile.GetRank(id);
            if (currentRank >= spec.MaxRank)
                return false;

            if (spec.Prerequisite.HasValue && profile.GetRank(spec.Prerequisite.Value) <= 0)
                return false;

            return true;
        }

        public static bool TryInvestPoint(MetaProgressionProfile profile, MetaSkillNodeId id)
        {
            if (!CanInvestPoint(profile, id))
                return false;

            profile.NodeRanks[(int)id]++;
            return true;
        }

        public static void RespecAll(MetaProgressionProfile profile)
        {
            if (profile == null)
                return;

            profile.EnsureValid();
            for (int i = 0; i < profile.NodeRanks.Length; i++)
                profile.NodeRanks[i] = 0;
        }

        public static MetaSkillModifiers EvaluateModifiers(MetaProgressionProfile profile)
        {
            if (profile == null)
                return MetaSkillModifiers.Default;

            profile.EnsureValid();

            int rMass = profile.GetRank(MetaSkillNodeId.StartingMass);
            int rSpeed = profile.GetRank(MetaSkillNodeId.SurfaceSpeed);
            int rMembrane = profile.GetRank(MetaSkillNodeId.PurifiedMembrane);
            int rAvalanche = profile.GetRank(MetaSkillNodeId.AvalancheStart);

            int rLink = profile.GetRank(MetaSkillNodeId.KeenLink);
            int rCell = profile.GetRank(MetaSkillNodeId.EfficientCell);
            int rBreaker = profile.GetRank(MetaSkillNodeId.CoreBreaker);
            int rShock = profile.GetRank(MetaSkillNodeId.ShockwaveMaster);

            int rWisdom = profile.GetRank(MetaSkillNodeId.WisdomDew);
            int rAttract = profile.GetRank(MetaSkillNodeId.WideAttraction);
            int rChance = profile.GetRank(MetaSkillNodeId.DoubleChance);
            int rAlchemy = profile.GetRank(MetaSkillNodeId.LiquidAlchemy);

            return new MetaSkillModifiers(
                startingMassBonus: rMass * 1.5f,
                moveSpeedMultiplier: 1f + rSpeed * 0.05f,
                contaminationDamageMultiplier: Mathf.Max(0.5f, 1f - rMembrane * 0.06f),
                worldStartAvalancheCharge01: rAvalanche > 0 ? 0.60f : 0f,
                avalancheDurationBonusSeconds: rAvalanche > 0 ? 0.75f : 0f,
                linkDamageMultiplier: 1f + rLink * 0.06f,
                splitCostMultiplier: Mathf.Max(0.4f, 1f - rCell * 0.10f),
                bossCoreCritAndStaggerMultiplier: 1f + rBreaker * 0.08f,
                snapMergeDamageMultiplier: rShock > 0 ? 1.30f : 1f,
                snapMergeRadiusMultiplier: rShock > 0 ? 1.25f : 1f,
                xpGainMultiplier: 1f + rWisdom * 0.12f,
                mergedAttractionAndCollectionMultiplier: 1f + rAttract * 0.10f,
                rewardRerollCharges: rChance,
                grantStarterPassiveReward: rAlchemy > 0);
        }

        public static int GetXpRewardForEnemy(
            bool isHeatDryer,
            bool isMiniBoss,
            bool isWorldBoss,
            int worldIndex)
        {
            if (isWorldBoss)
            {
                switch (Mathf.Clamp(worldIndex, 0, 2))
                {
                    case 0: return 250;
                    case 1: return 375;
                    default: return 550;
                }
            }

            if (isMiniBoss)
                return 85;

            return isHeatDryer ? 28 : 12;
        }

        public const int RunVictoryBonusXp = 300;
    }
}
