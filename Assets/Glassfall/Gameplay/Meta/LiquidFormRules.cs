using System;
using UnityEngine;

namespace Glassfall.Gameplay.Meta
{
    public enum LiquidFormId
    {
        PureWater = 0,
        Mercury = 1,
        NeonInk = 2,
        CryoCrystal = 3,
        StormPlasma = 4
    }

    public readonly struct LiquidFormSpec
    {
        public LiquidFormSpec(
            LiquidFormId id,
            string key,
            string displayNameTr,
            string taglineTr,
            string bonusSummaryTr,
            string tradeoffSummaryTr,
            string unlockRequirementTr,
            int shaderStyleIndex,
            Color baseTint,
            Color primaryRimColor,
            Color mirrorRimColor,
            Color mergedRimColor,
            Color accentColor,
            float refractionStrength,
            float chromaticSpread,
            float bodyOpacity,
            float specularIntensity,
            float wobbleAmplitude)
        {
            Id = id;
            Key = key;
            DisplayNameTr = displayNameTr;
            TaglineTr = taglineTr;
            BonusSummaryTr = bonusSummaryTr;
            TradeoffSummaryTr = tradeoffSummaryTr;
            UnlockRequirementTr = unlockRequirementTr;
            ShaderStyleIndex = shaderStyleIndex;
            BaseTint = baseTint;
            PrimaryRimColor = primaryRimColor;
            MirrorRimColor = mirrorRimColor;
            MergedRimColor = mergedRimColor;
            AccentColor = accentColor;
            RefractionStrength = refractionStrength;
            ChromaticSpread = chromaticSpread;
            BodyOpacity = bodyOpacity;
            SpecularIntensity = specularIntensity;
            WobbleAmplitude = wobbleAmplitude;
        }

        public LiquidFormId Id { get; }
        public string Key { get; }
        public string DisplayNameTr { get; }
        public string TaglineTr { get; }
        public string BonusSummaryTr { get; }
        public string TradeoffSummaryTr { get; }
        public string UnlockRequirementTr { get; }
        public int ShaderStyleIndex { get; }
        public Color BaseTint { get; }
        public Color PrimaryRimColor { get; }
        public Color MirrorRimColor { get; }
        public Color MergedRimColor { get; }
        public Color AccentColor { get; }
        public float RefractionStrength { get; }
        public float ChromaticSpread { get; }
        public float BodyOpacity { get; }
        public float SpecularIntensity { get; }
        public float WobbleAmplitude { get; }
    }

    public readonly struct LiquidFormModifiers
    {
        public static LiquidFormModifiers Default => new LiquidFormModifiers(
            startingMassBonus: 0f,
            moveSpeedMultiplier: 1f,
            contaminationDamageMultiplier: 1f,
            linkDamageMultiplier: 1f,
            splitCostMultiplier: 1f,
            bossCoreCritAndStaggerMultiplier: 1f,
            snapMergeDamageMultiplier: 1f,
            snapMergeRadiusMultiplier: 1f,
            trailDepositMultiplier: 1f,
            trailWidthMultiplier: 1f,
            avalancheChargeGainMultiplier: 1f,
            warmMassEvaporationMultiplier: 1f);

        public LiquidFormModifiers(
            float startingMassBonus,
            float moveSpeedMultiplier,
            float contaminationDamageMultiplier,
            float linkDamageMultiplier,
            float splitCostMultiplier,
            float bossCoreCritAndStaggerMultiplier,
            float snapMergeDamageMultiplier,
            float snapMergeRadiusMultiplier,
            float trailDepositMultiplier,
            float trailWidthMultiplier,
            float avalancheChargeGainMultiplier,
            float warmMassEvaporationMultiplier)
        {
            StartingMassBonus = startingMassBonus;
            MoveSpeedMultiplier = moveSpeedMultiplier;
            ContaminationDamageMultiplier = contaminationDamageMultiplier;
            LinkDamageMultiplier = linkDamageMultiplier;
            SplitCostMultiplier = splitCostMultiplier;
            BossCoreCritAndStaggerMultiplier = bossCoreCritAndStaggerMultiplier;
            SnapMergeDamageMultiplier = snapMergeDamageMultiplier;
            SnapMergeRadiusMultiplier = snapMergeRadiusMultiplier;
            TrailDepositMultiplier = trailDepositMultiplier;
            TrailWidthMultiplier = trailWidthMultiplier;
            AvalancheChargeGainMultiplier = avalancheChargeGainMultiplier;
            WarmMassEvaporationMultiplier = warmMassEvaporationMultiplier;
        }

        public float StartingMassBonus { get; }
        public float MoveSpeedMultiplier { get; }
        public float ContaminationDamageMultiplier { get; }
        public float LinkDamageMultiplier { get; }
        public float SplitCostMultiplier { get; }
        public float BossCoreCritAndStaggerMultiplier { get; }
        public float SnapMergeDamageMultiplier { get; }
        public float SnapMergeRadiusMultiplier { get; }
        public float TrailDepositMultiplier { get; }
        public float TrailWidthMultiplier { get; }
        public float AvalancheChargeGainMultiplier { get; }
        public float WarmMassEvaporationMultiplier { get; }
    }

    public static class LiquidFormRules
    {
        public const int FormCount = 5;

        private static readonly LiquidFormSpec[] Specs =
        {
            new LiquidFormSpec(
                id: LiquidFormId.PureWater,
                key: "pure_water",
                displayNameTr: "SAF SU",
                taglineTr: "Kristal berrak yağmur damlası",
                bonusSummaryTr: "Dengeli temel akış ve kontrol",
                tradeoffSummaryTr: "Dezavantaj yok",
                unlockRequirementTr: "Başlangıçtan açık",
                shaderStyleIndex: 0,
                baseTint: new Color(0.76f, 0.95f, 1.0f, 1f),
                primaryRimColor: new Color(0.35f, 1.35f, 1.55f, 1f),
                mirrorRimColor: new Color(0.85f, 0.72f, 1.55f, 1f),
                mergedRimColor: new Color(0.58f, 1.25f, 1.45f, 1f),
                accentColor: new Color(0.28f, 0.92f, 1.0f, 1f),
                refractionStrength: 0.026f,
                chromaticSpread: 0.0035f,
                bodyOpacity: 0.20f,
                specularIntensity: 1.45f,
                wobbleAmplitude: 0.014f),

            new LiquidFormSpec(
                id: LiquidFormId.Mercury,
                key: "mercury",
                displayNameTr: "CIVA",
                taglineTr: "Ağır sıvı metal · dev şok darbesi",
                bonusSummaryTr: "+2.5 kütle · +%28 Şok hasarı & +%20 alan · -%60 ısı erimesi",
                tradeoffSummaryTr: "-%8 hareket hızı",
                unlockRequirementTr: "Dünya 1 Boss'u veya Seviye 3",
                shaderStyleIndex: 1,
                baseTint: new Color(0.84f, 0.88f, 0.95f, 1f),
                primaryRimColor: new Color(1.15f, 1.24f, 1.38f, 1f),
                mirrorRimColor: new Color(0.95f, 1.08f, 1.32f, 1f),
                mergedRimColor: new Color(1.08f, 1.18f, 1.32f, 1f),
                accentColor: new Color(0.82f, 0.88f, 0.98f, 1f),
                refractionStrength: 0.012f,
                chromaticSpread: 0.0015f,
                bodyOpacity: 0.62f,
                specularIntensity: 2.35f,
                wobbleAmplitude: 0.006f),

            new LiquidFormSpec(
                id: LiquidFormId.NeonInk,
                key: "neon_ink",
                displayNameTr: "NEON MÜREKKEP",
                taglineTr: "Parlayan biyolüminesans iz ustası",
                bonusSummaryTr: "+%45 ıslak iz yoğunluğu · +%25 iz genişliği · +%10 bağ hasarı",
                tradeoffSummaryTr: "+%10 bölünme kütle maliyeti",
                unlockRequirementTr: "Dünya 2 Boss'u veya Seviye 6",
                shaderStyleIndex: 2,
                baseTint: new Color(0.26f, 0.92f, 1.0f, 1f),
                primaryRimColor: new Color(0.24f, 1.48f, 1.65f, 1f),
                mirrorRimColor: new Color(1.48f, 0.36f, 1.35f, 1f),
                mergedRimColor: new Color(0.92f, 0.56f, 1.60f, 1f),
                accentColor: new Color(0.96f, 0.36f, 0.92f, 1f),
                refractionStrength: 0.032f,
                chromaticSpread: 0.0095f,
                bodyOpacity: 0.38f,
                specularIntensity: 1.70f,
                wobbleAmplitude: 0.017f),

            new LiquidFormSpec(
                id: LiquidFormId.CryoCrystal,
                key: "cryo_crystal",
                displayNameTr: "BUZ KRİSTALİ",
                taglineTr: "Kaygan buzul zırhı · hızlı Çığ",
                bonusSummaryTr: "-%14 kirlilik hasarı · +%10 hız · +%15 Çığ şarjı",
                tradeoffSummaryTr: "Isıtıcı alanda 1.6x hızlı erime",
                unlockRequirementTr: "Dünya 1 + 2 Boss'u veya Seviye 9",
                shaderStyleIndex: 3,
                baseTint: new Color(0.84f, 0.97f, 1.0f, 1f),
                primaryRimColor: new Color(0.75f, 1.45f, 1.68f, 1f),
                mirrorRimColor: new Color(0.90f, 1.30f, 1.65f, 1f),
                mergedRimColor: new Color(0.85f, 1.42f, 1.65f, 1f),
                accentColor: new Color(0.68f, 0.95f, 1.0f, 1f),
                refractionStrength: 0.034f,
                chromaticSpread: 0.0065f,
                bodyOpacity: 0.34f,
                specularIntensity: 2.15f,
                wobbleAmplitude: 0.004f),

            new LiquidFormSpec(
                id: LiquidFormId.StormPlasma,
                key: "storm_plasma",
                displayNameTr: "FIRTINA PLAZMASI",
                taglineTr: "Yüksek voltajlı elektrik çekirdeği",
                bonusSummaryTr: "+%18 bağ hasarı · +%15 Boss kritik/sersemletme · -%15 bölünme maliyeti",
                tradeoffSummaryTr: "+%15 alınan kirlilik hasarı",
                unlockRequirementTr: "Final Boss veya Seviye 12",
                shaderStyleIndex: 4,
                baseTint: new Color(0.66f, 0.42f, 1.0f, 1f),
                primaryRimColor: new Color(1.42f, 0.96f, 0.32f, 1f),
                mirrorRimColor: new Color(1.18f, 0.48f, 1.65f, 1f),
                mergedRimColor: new Color(1.22f, 0.68f, 1.62f, 1f),
                accentColor: new Color(1.0f, 0.76f, 0.28f, 1f),
                refractionStrength: 0.028f,
                chromaticSpread: 0.0080f,
                bodyOpacity: 0.40f,
                specularIntensity: 1.95f,
                wobbleAmplitude: 0.020f)
        };

        public static LiquidFormSpec GetSpec(LiquidFormId id)
        {
            int idx = (int)id;
            return idx >= 0 && idx < Specs.Length ? Specs[idx] : Specs[0];
        }

        public static LiquidFormSpec[] GetAllSpecs()
        {
            LiquidFormSpec[] copy = new LiquidFormSpec[Specs.Length];
            Array.Copy(Specs, copy, Specs.Length);
            return copy;
        }

        public static LiquidFormId ParseKeyOrDefault(string key)
        {
            if (string.IsNullOrEmpty(key))
                return LiquidFormId.PureWater;

            for (int i = 0; i < Specs.Length; i++)
            {
                if (string.Equals(Specs[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    return Specs[i].Id;
            }

            return LiquidFormId.PureWater;
        }

        public static bool IsUnlocked(MetaProgressionProfile profile, LiquidFormId id)
        {
            if (id == LiquidFormId.PureWater)
                return true;

            if (profile == null)
                return false;

            profile.EnsureValid();
            int level = profile.Level;
            int mask = profile.BossesDefeatedMask;

            switch (id)
            {
                case LiquidFormId.Mercury:
                    return level >= 3 || (mask & (1 << 0)) != 0;
                case LiquidFormId.NeonInk:
                    return level >= 6 || (mask & (1 << 1)) != 0;
                case LiquidFormId.CryoCrystal:
                    return level >= 9 || (mask & ((1 << 0) | (1 << 1))) == ((1 << 0) | (1 << 1));
                case LiquidFormId.StormPlasma:
                    return level >= 12 || (mask & (1 << 2)) != 0;
                default:
                    return true;
            }
        }

        public static int ComputeUnlockedMask(MetaProgressionProfile profile)
        {
            int result = 0;
            for (int i = 0; i < FormCount; i++)
            {
                if (IsUnlocked(profile, (LiquidFormId)i))
                    result |= (1 << i);
            }
            return result;
        }

        public static LiquidFormId ResolveSelectedFormId(MetaProgressionProfile profile)
        {
            if (profile == null)
                return LiquidFormId.PureWater;

            LiquidFormId parsed = ParseKeyOrDefault(profile.SelectedLiquidFormId);
            return IsUnlocked(profile, parsed) ? parsed : LiquidFormId.PureWater;
        }

        public static bool TrySelectForm(MetaProgressionProfile profile, LiquidFormId id)
        {
            if (profile == null || !IsUnlocked(profile, id))
                return false;

            profile.SelectedLiquidFormId = GetSpec(id).Key;
            return true;
        }

        public static LiquidFormModifiers EvaluateModifiers(LiquidFormId id)
        {
            switch (id)
            {
                case LiquidFormId.Mercury:
                    return new LiquidFormModifiers(
                        startingMassBonus: 2.5f,
                        moveSpeedMultiplier: 0.92f,
                        contaminationDamageMultiplier: 1.0f,
                        linkDamageMultiplier: 1.0f,
                        splitCostMultiplier: 1.0f,
                        bossCoreCritAndStaggerMultiplier: 1.0f,
                        snapMergeDamageMultiplier: 1.28f,
                        snapMergeRadiusMultiplier: 1.20f,
                        trailDepositMultiplier: 1.0f,
                        trailWidthMultiplier: 1.0f,
                        avalancheChargeGainMultiplier: 1.0f,
                        warmMassEvaporationMultiplier: 0.40f);

                case LiquidFormId.NeonInk:
                    return new LiquidFormModifiers(
                        startingMassBonus: 0f,
                        moveSpeedMultiplier: 1.0f,
                        contaminationDamageMultiplier: 1.0f,
                        linkDamageMultiplier: 1.10f,
                        splitCostMultiplier: 1.10f,
                        bossCoreCritAndStaggerMultiplier: 1.0f,
                        snapMergeDamageMultiplier: 1.0f,
                        snapMergeRadiusMultiplier: 1.0f,
                        trailDepositMultiplier: 1.45f,
                        trailWidthMultiplier: 1.25f,
                        avalancheChargeGainMultiplier: 1.0f,
                        warmMassEvaporationMultiplier: 1.0f);

                case LiquidFormId.CryoCrystal:
                    return new LiquidFormModifiers(
                        startingMassBonus: 0f,
                        moveSpeedMultiplier: 1.10f,
                        contaminationDamageMultiplier: 0.86f,
                        linkDamageMultiplier: 1.0f,
                        splitCostMultiplier: 1.0f,
                        bossCoreCritAndStaggerMultiplier: 1.0f,
                        snapMergeDamageMultiplier: 1.0f,
                        snapMergeRadiusMultiplier: 1.0f,
                        trailDepositMultiplier: 1.0f,
                        trailWidthMultiplier: 1.0f,
                        avalancheChargeGainMultiplier: 1.15f,
                        warmMassEvaporationMultiplier: 1.60f);

                case LiquidFormId.StormPlasma:
                    return new LiquidFormModifiers(
                        startingMassBonus: 0f,
                        moveSpeedMultiplier: 1.0f,
                        contaminationDamageMultiplier: 1.15f,
                        linkDamageMultiplier: 1.18f,
                        splitCostMultiplier: 0.85f,
                        bossCoreCritAndStaggerMultiplier: 1.15f,
                        snapMergeDamageMultiplier: 1.0f,
                        snapMergeRadiusMultiplier: 1.0f,
                        trailDepositMultiplier: 1.0f,
                        trailWidthMultiplier: 1.0f,
                        avalancheChargeGainMultiplier: 1.0f,
                        warmMassEvaporationMultiplier: 1.0f);

                default:
                    return LiquidFormModifiers.Default;
            }
        }
    }
}
