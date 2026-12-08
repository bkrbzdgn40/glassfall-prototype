using System.Collections.Generic;
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Rewards;
using UnityEngine;

namespace Glassfall.Gameplay.Meta
{
    public enum WorldCampaignId
    {
        MistyWindow = 0,
        NeonPane = 1,
        StormSpire = 2
    }

    public enum SymbolicKeyId
    {
        None = 0,
        FirstRainCore = 1,
        ShatteredNeonPrism = 2,
        SpireLightningSeal = 3
    }

    /// <summary>
    /// Role of a single stage inside a 6-stage standalone world campaign.
    /// </summary>
    public enum WorldStageKind
    {
        WaveOnly = 0,
        VanguardMiniBoss = 1,
        EliteMiniBoss = 2,
        WorldBoss = 3
    }

    public readonly struct WorldCampaignSpec
    {
        public WorldCampaignSpec(
            WorldCampaignId id,
            string legacyWorldId,
            string displayNameTr,
            string subtitleTr,
            Color accentColor,
            Color secondaryColor,
            SymbolicKeyId requiredKeyToUnlock,
            SymbolicKeyId droppedSymbolicKey,
            string keyDisplayNameTr,
            string keySymbolGlyph,
            string keyLoreSnippetTr,
            string introWhisperTr,
            string worldDescriptionTr,
            string glassMemoryTitleTr,
            string glassMemoryBodyTr)
        {
            Id = id;
            LegacyWorldId = legacyWorldId;
            DisplayNameTr = displayNameTr;
            SubtitleTr = subtitleTr;
            AccentColor = accentColor;
            SecondaryColor = secondaryColor;
            RequiredKeyToUnlock = requiredKeyToUnlock;
            DroppedSymbolicKey = droppedSymbolicKey;
            KeyDisplayNameTr = keyDisplayNameTr;
            KeySymbolGlyph = keySymbolGlyph;
            KeyLoreSnippetTr = keyLoreSnippetTr;
            IntroWhisperTr = introWhisperTr;
            WorldDescriptionTr = worldDescriptionTr;
            GlassMemoryTitleTr = glassMemoryTitleTr;
            GlassMemoryBodyTr = glassMemoryBodyTr;
        }

        public WorldCampaignId Id { get; }
        public int WorldIndex => (int)Id;
        public int StageCount => WorldCampaignRules.StageCount;
        /// <summary>World segment id understood by the existing presentation routers.</summary>
        public string LegacyWorldId { get; }
        public string DisplayNameTr { get; }
        public string SubtitleTr { get; }
        public Color AccentColor { get; }
        public Color SecondaryColor { get; }
        public SymbolicKeyId RequiredKeyToUnlock { get; }
        public SymbolicKeyId DroppedSymbolicKey { get; }
        public string KeyDisplayNameTr { get; }
        public string KeySymbolGlyph { get; }
        public string KeyLoreSnippetTr { get; }
        public string IntroWhisperTr { get; }
        public string WorldDescriptionTr { get; }
        public string GlassMemoryTitleTr { get; }
        public string GlassMemoryBodyTr { get; }

        public string NumberedTitleTr => $"{WorldIndex + 1}. DÜNYA · {DisplayNameTr}";
        public string IntroTitleTr => $"DÜNYA {WorldIndex + 1} · {DisplayNameTr}";
    }

    /// <summary>
    /// Phase 1: three standalone, key-gated worlds. Pure data + rules so every
    /// value is verifiable from EditMode tests without a scene.
    /// </summary>
    public static class WorldCampaignRules
    {
        public const int WorldCount = 3;
        public const int StageCount = 6;
        public const int ValidKeysMask = 0b111;
        public const int KeyResonanceBonusXp = 150;

        private static readonly WorldCampaignSpec[] Specs =
        {
            new WorldCampaignSpec(
                WorldCampaignId.MistyWindow,
                legacyWorldId: "FOGGED_WINDOW",
                displayNameTr: "SİSLİ PENCERE",
                subtitleTr: "Soğuk Şafak · Buğu & İlk Yağmur",
                accentColor: new Color(0.52f, 0.90f, 1.00f, 1f),
                secondaryColor: new Color(0.86f, 0.96f, 1.00f, 1f),
                requiredKeyToUnlock: SymbolicKeyId.None,
                droppedSymbolicKey: SymbolicKeyId.FirstRainCore,
                keyDisplayNameTr: "İLK YAĞMUR ÇEKİRDEĞİ",
                keySymbolGlyph: "◈",
                keyLoreSnippetTr: "Sisin içinde donmadan kalan ilk saf damla kalbi. Neon şehrin karanlık camına giden mührü açar.",
                introWhisperTr: "İlk yağmur soğuk cama değdiğinde, bir damla ilk kez aşağı düşmeyi reddetti...",
                worldDescriptionTr: "Şafak öncesi buğulu pencere. Sessiz yoğuşma akıntıları ve Sis Muhafızı’nın donmuş nöbeti.",
                glassMemoryTitleTr: "İLK UYANIŞ",
                glassMemoryBodyTr: "Yüzlerce damla cama vurup iz bırakmadan kaydı. Yalnız biri yüzey gerilimini hissedip durdu; soğuk camın ardındaki şehrin nabzı ilk kez o an duyuldu."),
            new WorldCampaignSpec(
                WorldCampaignId.NeonPane,
                legacyWorldId: "NEON_WINDOW",
                displayNameTr: "NEON CAM",
                subtitleTr: "Gece Şehri · Kırılan Pembe & Camgöbeği Işıklar",
                accentColor: new Color(1.00f, 0.34f, 0.86f, 1f),
                secondaryColor: new Color(0.30f, 0.96f, 1.00f, 1f),
                requiredKeyToUnlock: SymbolicKeyId.FirstRainCore,
                droppedSymbolicKey: SymbolicKeyId.ShatteredNeonPrism,
                keyDisplayNameTr: "KIRIK NEON PRİZMASI",
                keySymbolGlyph: "❖",
                keyLoreSnippetTr: "Şehrin tüm ışığını tek eksende büken mercek. Fırtınalı Kule’nin yüksek voltajlı mührünü kırar.",
                introWhisperTr: "Şehrin pembe ve camgöbeği ışıkları yağmurun içinden kırılırken, yansımalar canlanmaya başladı...",
                worldDescriptionTr: "Gece şehrinin parlak vitrin camı. Prizma nişancıları, bölünen parazitler ve Neon Hükümdar.",
                glassMemoryTitleTr: "IŞIĞIN KIRILMASI",
                glassMemoryBodyTr: "Neon tabelaların altında hiçbir damla tek başına kalmaz. Işık her bölünmede ikiye katlandı; gökyüzündeki kulenin fırtınası tam bu kırılmadan besleniyordu."),
            new WorldCampaignSpec(
                WorldCampaignId.StormSpire,
                legacyWorldId: "STORM_WINDOW",
                displayNameTr: "FIRTINALI KULE",
                subtitleTr: "Gökdelenin Zirvesi · Şimşek & Kasırga",
                accentColor: new Color(1.00f, 0.84f, 0.30f, 1f),
                secondaryColor: new Color(0.46f, 0.74f, 1.00f, 1f),
                requiredKeyToUnlock: SymbolicKeyId.ShatteredNeonPrism,
                droppedSymbolicKey: SymbolicKeyId.SpireLightningSeal,
                keyDisplayNameTr: "KULE PARATONER MÜHRÜ",
                keySymbolGlyph: "✦",
                keyLoreSnippetTr: "Fırtınanın basıncını mühürleyen son kristal çivi. Tüm dünyalarda Sonsuz Fırtına Döngüsü’nü taçlandırır.",
                introWhisperTr: "Gökdelenin en üst camı fırtınanın basıncıyla inliyor; artık geriye tek bir çatlak kaldı...",
                worldDescriptionTr: "Yıldırım ve kasırganın kalbindeki zirve camı. Tüm arketiplerin son taarruzu ve Fırtına Zirvesi.",
                glassMemoryTitleTr: "CAMIN HAFIZASI",
                glassMemoryBodyTr: "Zirvedeki son mühür kırıldığında yağmur dinmedi; ama cam ilk kez berraklaştı. Artık fırtına damlayı değil, damla fırtınayı yönetiyor.")
        };

        public static WorldCampaignSpec GetSpec(WorldCampaignId id)
        {
            return Specs[ClampWorldIndex((int)id)];
        }

        public static WorldCampaignSpec GetSpecByIndex(int worldIndex)
        {
            return Specs[ClampWorldIndex(worldIndex)];
        }

        public static int ClampWorldIndex(int worldIndex)
        {
            return Mathf.Clamp(worldIndex, 0, WorldCount - 1);
        }

        public static bool IsValidWorldIndex(int worldIndex)
        {
            return worldIndex >= 0 && worldIndex < WorldCount;
        }

        public static int GetKeyMaskBit(SymbolicKeyId key)
        {
            int idx = (int)key - 1;
            return idx >= 0 && idx < WorldCount ? 1 << idx : 0;
        }

        public static bool HasKey(int keysMask, SymbolicKeyId key)
        {
            if (key == SymbolicKeyId.None)
                return true;
            int bit = GetKeyMaskBit(key);
            return bit != 0 && (keysMask & bit) != 0;
        }

        public static bool IsWorldUnlocked(int keysMask, WorldCampaignId world)
        {
            return HasKey(keysMask, GetSpec(world).RequiredKeyToUnlock);
        }

        /// <summary>
        /// The world whose lock the given key breaks (FirstRainCore → NeonPane ...).
        /// Returns false for the final key, which crowns the Endless Storm Loop instead.
        /// </summary>
        public static bool TryGetWorldUnlockedByKey(SymbolicKeyId key, out WorldCampaignId unlockedWorld)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (key != SymbolicKeyId.None && Specs[i].RequiredKeyToUnlock == key)
                {
                    unlockedWorld = Specs[i].Id;
                    return true;
                }
            }

            unlockedWorld = WorldCampaignId.MistyWindow;
            return false;
        }

        public static string GetKeyDisplayNameTr(SymbolicKeyId key)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].DroppedSymbolicKey == key)
                    return Specs[i].KeyDisplayNameTr;
            }

            return string.Empty;
        }

        public static string GetLockedHintTr(WorldCampaignId world)
        {
            WorldCampaignSpec spec = GetSpec(world);
            if (spec.RequiredKeyToUnlock == SymbolicKeyId.None)
                return string.Empty;

            WorldCampaignSpec source = GetSpecByIndex(spec.WorldIndex - 1);
            return $"KİLİTLİ · {source.WorldIndex + 1}. Dünya’dan {ToTitleCaseTr(source.KeyDisplayNameTr)} gerekir";
        }

        // ── 6-stage rhythm ─────────────────────────────────────────────

        public static WorldStageKind GetStageKind(int stageIndex)
        {
            switch (Mathf.Clamp(stageIndex, 1, StageCount))
            {
                case 3:
                    return WorldStageKind.VanguardMiniBoss;
                case 5:
                    return WorldStageKind.EliteMiniBoss;
                case 6:
                    return WorldStageKind.WorldBoss;
                default:
                    return WorldStageKind.WaveOnly;
            }
        }

        public static bool IsWaveOnlyStage(int stageIndex) =>
            GetStageKind(stageIndex) == WorldStageKind.WaveOnly;

        public static bool IsMiniBossStage(int stageIndex)
        {
            WorldStageKind kind = GetStageKind(stageIndex);
            return kind == WorldStageKind.VanguardMiniBoss || kind == WorldStageKind.EliteMiniBoss;
        }

        /// <summary>Stage 3 Vanguard guarantees a 2nd Active Relic when the player owns fewer than 2.</summary>
        public static bool ShouldGuaranteeSecondRelic(int stageIndex, int equippedRelicCount)
        {
            return GetStageKind(stageIndex) == WorldStageKind.VanguardMiniBoss && equippedRelicCount < 2;
        }

        /// <summary>Stage 4's reward screen guarantees one missing Synergy Evolution card for the primary morph.</summary>
        public static bool ShouldGuaranteeSynergyCard(int stageIndex) => stageIndex == 4;

        /// <summary>Stage 5 is followed directly by the World Boss (no branching room choice).</summary>
        public static bool SkipsRoomChoiceAfterStage(int stageIndex) => stageIndex >= 5;

        public static bool UseDualMutationsForElite(int worldIndex, int loopIndex, bool twinWardens)
        {
            return worldIndex >= 1 || loopIndex >= 2 || twinWardens;
        }

        public static float GetEliteMiniBossHpBonus(int worldIndex)
        {
            // World 1's elite is a strengthened single-mutation vanguard.
            return worldIndex <= 0 ? 1.22f : 1.12f;
        }

        public static bool TryPickGuaranteedSynergyReward(
            LinkMorphId primaryMorph,
            int unlockedEvolutionsMask,
            IReadOnlyList<MidRunReward> selectedRewards,
            out MidRunReward reward)
        {
            SynergyEvolutionSpec[] specs = SynergyEvolutionRules.GetAllSpecs();
            for (int i = 0; i < specs.Length; i++)
            {
                SynergyEvolutionSpec spec = specs[i];
                if (spec.RequiredMorph != primaryMorph ||
                    SynergyEvolutionRules.HasEvolution(unlockedEvolutionsMask, spec.Id) ||
                    Contains(selectedRewards, spec.RequiredReward))
                {
                    continue;
                }

                reward = spec.RequiredReward;
                return true;
            }

            reward = MidRunReward.None;
            return false;
        }

        public static string GetStageTitleTr(int stageIndex)
        {
            switch (Mathf.Clamp(stageIndex, 1, StageCount))
            {
                case 1: return "AÇILIŞ DALGASI";
                case 2: return "TAKTİKSEL DALGA";
                case 3: return "ARA DORUK · DÜNYA ÖNCÜSÜ";
                case 4: return "YOĞUN DALGA";
                case 5: return "SON SINIR · ELİT ÖNCÜ";
                default: return "DÜNYA SONU BOSS’U";
            }
        }

        private static bool Contains(IReadOnlyList<MidRunReward> list, MidRunReward target)
        {
            if (list == null)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target)
                    return true;
            }

            return false;
        }

        private static string ToTitleCaseTr(string upper)
        {
            if (string.IsNullOrEmpty(upper))
                return upper;

            System.Globalization.CultureInfo tr = new System.Globalization.CultureInfo("tr-TR");
            string[] words = upper.Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w.Length == 0)
                    continue;
                words[i] = w.Substring(0, 1) + w.Substring(1).ToLower(tr);
            }

            return string.Join(" ", words);
        }
    }
}
