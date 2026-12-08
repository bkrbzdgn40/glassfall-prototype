using System.IO;
using Glassfall.Gameplay.Meta;
using Glassfall.Presentation;
using UnityEditor;
using UnityEngine;

namespace Glassfall.Editor
{
    [InitializeOnLoad]
    public static class GlassfallAudioBankBuilder
    {
        private const string AudioFolder = "Assets/Glassfall/Audio";
        private const string MusicFolder = "Assets/Glassfall/Audio/Music";
        private const string BossFolder = "Assets/Glassfall/Audio/Boss";
        private const string SkinsFolder = "Assets/Glassfall/Audio/Skins";
        private const string EnemiesFolder = "Assets/Glassfall/Audio/Enemies";
        private const string EventsFolder = "Assets/Glassfall/Audio/Events";
        private const string MorphsFolder = "Assets/Glassfall/Audio/Morphs";
        private const string MenuFolder = "Assets/Glassfall/Audio/Menu";
        private const string WorldsFolder = "Assets/Glassfall/Audio/Worlds";
        private const string ResourcesFolder = "Assets/Glassfall/Resources";
        private const string BankAssetPath = ResourcesFolder + "/GlassfallAudioBank.asset";

        static GlassfallAudioBankBuilder()
        {
            EditorApplication.delayCall += SyncAudioBankSilent;
        }

        private static void SyncAudioBankSilent()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            SyncAudioBank(logSummary: false);
        }

        [MenuItem("Glassfall/Setup/Sync Audio Bank")]
        public static void SyncAudioBankFromMenu()
        {
            SyncAudioBank(logSummary: true);
        }

        public static void SyncAudioBank(bool logSummary)
        {
            if (!Directory.Exists(ResourcesFolder))
            {
                Directory.CreateDirectory(ResourcesFolder);
                AssetDatabase.Refresh();
            }

            GlassfallAudioBank bank = AssetDatabase.LoadAssetAtPath<GlassfallAudioBank>(BankAssetPath);
            bool created = false;
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<GlassfallAudioBank>();
                AssetDatabase.CreateAsset(bank, BankAssetPath);
                created = true;
            }

            if (bank.collectPlips == null || bank.collectPlips.Length != 3)
                bank.collectPlips = new AudioClip[3];
            if (bank.worldGameplayMusic == null || bank.worldGameplayMusic.Length != 3)
                bank.worldGameplayMusic = new AudioClip[3];
            if (bank.worldBossMusic == null || bank.worldBossMusic.Length != 3)
                bank.worldBossMusic = new AudioClip[3];
            if (bank.bossSealWorldClips == null || bank.bossSealWorldClips.Length != 3)
                bank.bossSealWorldClips = new AudioClip[3];
            if (bank.menuBubblePops == null || bank.menuBubblePops.Length != 3)
                bank.menuBubblePops = new AudioClip[3];
            if (bank.skinAudioSets == null || bank.skinAudioSets.Length != LiquidFormRules.FormCount)
                bank.skinAudioSets = new LiquidFormAudioSet[LiquidFormRules.FormCount];

            bool dirty = created;
            dirty |= AssignClip(ref bank.rainOnGlassLoop, AudioFolder, "rain_on_glass_loop", isStreamingLoop: true);

            // Music tracks (Streaming + LoadInBackground + Vorbis)
            dirty |= AssignClip(ref bank.mainMenuMusic, MusicFolder, "music_main_menu", isStreamingLoop: true);
            dirty |= AssignClip(ref bank.worldGameplayMusic[0], MusicFolder, "music_world1_fog", isStreamingLoop: true);
            dirty |= AssignClip(ref bank.worldGameplayMusic[1], MusicFolder, "music_world2_neon", isStreamingLoop: true);
            dirty |= AssignClip(ref bank.worldGameplayMusic[2], MusicFolder, "music_world3_storm", isStreamingLoop: true);
            dirty |= AssignClip(ref bank.worldBossMusic[0], MusicFolder, "music_boss_w1_fog", isStreamingLoop: true);
            dirty |= AssignClip(ref bank.worldBossMusic[1], MusicFolder, "music_boss_w2_neon", isStreamingLoop: true);
            dirty |= AssignClip(ref bank.worldBossMusic[2], MusicFolder, "music_boss_w3_storm", isStreamingLoop: true);

            // Core, Living Window & Combat SFX
            dirty |= AssignClip(ref bank.collectPlips[0], AudioFolder, "collect_plip_1");
            dirty |= AssignClip(ref bank.collectPlips[1], AudioFolder, "collect_plip_2");
            dirty |= AssignClip(ref bank.collectPlips[2], AudioFolder, "collect_plip_3");
            dirty |= AssignClip(ref bank.dropletPop, AudioFolder, "droplet_pop");
            dirty |= AssignClip(ref bank.splitZap, AudioFolder, "split_zap");
            dirty |= AssignClip(ref bank.remergeBlob, AudioFolder, "remerge_blob");
            dirty |= AssignClip(ref bank.snapMergeBoom, AudioFolder, "snap_merge_boom");
            dirty |= AssignClip(ref bank.avalancheRush, AudioFolder, "avalanche_rush");
            dirty |= AssignClip(ref bank.wiperThunkSweep, AudioFolder, "wiper_thunk_sweep");
            dirty |= AssignClip(ref bank.prismBeamRefract, AudioFolder, "prism_beam_refract");
            dirty |= AssignClip(ref bank.enemyShatter, AudioFolder, "enemy_shatter");
            dirty |= AssignClip(ref bank.enemyShatterSpark, EnemiesFolder, "enemy_shatter_spark");
            dirty |= AssignClip(ref bank.enemyShatterHeat, EnemiesFolder, "enemy_shatter_heat");
            dirty |= AssignClip(ref bank.heatDryerCharge, EnemiesFolder, "heat_dryer_charge");
            dirty |= AssignClip(ref bank.heatDryerSizzle, EnemiesFolder, "heat_dryer_sizzle");
            dirty |= AssignClip(ref bank.heatDryerPulse, EnemiesFolder, "heat_dryer_pulse");
            dirty |= AssignClip(ref bank.frostShellDeflect, EnemiesFolder, "frost_shell_deflect");
            dirty |= AssignClip(ref bank.frostShellCrack, EnemiesFolder, "frost_shell_crack");
            dirty |= AssignClip(ref bank.prismSniperCharge, EnemiesFolder, "prism_sniper_charge");
            dirty |= AssignClip(ref bank.prismSniperFire, EnemiesFolder, "prism_sniper_fire");
            dirty |= AssignClip(ref bank.splitLeechDivide, EnemiesFolder, "split_leech_divide");
            dirty |= AssignClip(ref bank.splitLeechVaporize, EnemiesFolder, "split_leech_vaporize");
            dirty |= AssignClip(ref bank.eventGoldenDownpour, EventsFolder, "event_golden_downpour");
            dirty |= AssignClip(ref bank.eventPressureFracture, EventsFolder, "event_pressure_fracture");
            dirty |= AssignClip(ref bank.eventGridSurge, EventsFolder, "event_grid_surge");
            dirty |= AssignClip(ref bank.eventCryoGale, EventsFolder, "event_cryo_gale");
            dirty |= AssignClip(ref bank.morphTriCageHum, MorphsFolder, "morph_tri_cage_hum");
            dirty |= AssignClip(ref bank.morphVolatileIgnite, MorphsFolder, "morph_volatile_ignite");
            dirty |= AssignClip(ref bank.morphSlingshotLaunch, MorphsFolder, "morph_slingshot_launch");
            dirty |= AssignClip(ref bank.morphOrbitSpin, MorphsFolder, "morph_orbit_spin");
            dirty |= AssignClip(ref bank.synergyEvolutionUnlock, MorphsFolder, "synergy_evolution_unlock");
            dirty |= AssignClip(ref bank.endlessLoopShatter, MorphsFolder, "endless_loop_shatter");
            dirty |= AssignClip(ref bank.worldIntroSlide, WorldsFolder, "world_intro_slide");
            dirty |= AssignClip(ref bank.worldIntroAwaken, WorldsFolder, "world_intro_awaken");
            dirty |= AssignClip(ref bank.symbolicKeyUnlock, WorldsFolder, "symbolic_key_unlock");
            dirty |= AssignClip(ref bank.lightningTelegraph, AudioFolder, "lightning_telegraph");
            dirty |= AssignClip(ref bank.lightningStrike, AudioFolder, "lightning_strike");
            dirty |= AssignClip(ref bank.linkConductionLoop, AudioFolder, "link_conduction_loop", isMediumLoop: true);
            dirty |= AssignClip(ref bank.hunterTelegraph, AudioFolder, "hunter_telegraph");
            dirty |= AssignClip(ref bank.hunterCommit, AudioFolder, "hunter_commit");
            dirty |= AssignClip(ref bank.contaminationHit, AudioFolder, "contamination_hit");
            dirty |= AssignClip(ref bank.cleanseResonance, AudioFolder, "cleanse_resonance");
            dirty |= AssignClip(ref bank.encounterClear, AudioFolder, "encounter_clear");
            dirty |= AssignClip(ref bank.windowStabilized, AudioFolder, "window_stabilized");
            dirty |= AssignClip(ref bank.defeatSting, AudioFolder, "defeat_sting");
            dirty |= AssignClip(ref bank.cardHover, AudioFolder, "card_hover");
            dirty |= AssignClip(ref bank.cardSelect, AudioFolder, "card_select");
            dirty |= AssignClip(ref bank.menuBubblePops[0], MenuFolder, "menu_bubble_pop_1");
            dirty |= AssignClip(ref bank.menuBubblePops[1], MenuFolder, "menu_bubble_pop_2");
            dirty |= AssignClip(ref bank.menuBubblePops[2], MenuFolder, "menu_bubble_pop_3");
            dirty |= AssignClip(ref bank.menuGlassRipple, MenuFolder, "menu_glass_ripple");
            dirty |= AssignClip(ref bank.menuUiWaterClick, MenuFolder, "menu_ui_water_click");
            dirty |= AssignClip(ref bank.menuUiWaterHover, MenuFolder, "menu_ui_water_hover");

            // Liquid Form Skin Audio Sets (ElevenLabs generated per-form SFX)
            dirty |= AssignSkinAudioSet(bank, LiquidFormId.Mercury, "mercury");
            dirty |= AssignSkinAudioSet(bank, LiquidFormId.NeonInk, "neon_ink");
            dirty |= AssignSkinAudioSet(bank, LiquidFormId.CryoCrystal, "cryo_crystal");
            dirty |= AssignSkinAudioSet(bank, LiquidFormId.StormPlasma, "storm_plasma");

            // Boss Signature & Elemental Arena Barrier SFX
            dirty |= AssignClip(ref bank.bossSealSlam, BossFolder, "boss_seal_slam");
            dirty |= AssignClip(ref bank.bossSealWorldClips[0], BossFolder, "boss_seal_w1_frost");
            dirty |= AssignClip(ref bank.bossSealWorldClips[1], BossFolder, "boss_seal_w2_neon");
            dirty |= AssignClip(ref bank.bossSealWorldClips[2], BossFolder, "boss_seal_w3_firestorm");
            dirty |= AssignClip(ref bank.bossBarrierLoop, BossFolder, "boss_barrier_loop", isMediumLoop: true);
            dirty |= AssignClip(ref bank.bossBarrierBounce, BossFolder, "boss_barrier_bounce");
            dirty |= AssignClip(ref bank.bossBarrierShatter, BossFolder, "boss_barrier_shatter");
            dirty |= AssignClip(ref bank.bossNameSlam, BossFolder, "boss_name_slam");
            dirty |= AssignClip(ref bank.bossRoar, BossFolder, "boss_roar");
            dirty |= AssignClip(ref bank.bossSlamImpact, BossFolder, "boss_slam_impact");
            dirty |= AssignClip(ref bank.bossSweepWhoosh, BossFolder, "boss_sweep_whoosh");
            dirty |= AssignClip(ref bank.bossMeteorImpact, BossFolder, "boss_meteor_impact");
            dirty |= AssignClip(ref bank.bossCoreBeam, BossFolder, "boss_core_beam");
            dirty |= AssignClip(ref bank.bossStaggerBreak, BossFolder, "boss_stagger_break");
            dirty |= AssignClip(ref bank.bossPhaseCrack, BossFolder, "boss_phase_crack");
            dirty |= AssignClip(ref bank.bossFinalHitBoom, BossFolder, "boss_final_hit_boom");
            dirty |= AssignClip(ref bank.bossVictoryFanfare, BossFolder, "boss_victory_fanfare");

            if (dirty)
            {
                EditorUtility.SetDirty(bank);
                AssetDatabase.SaveAssets();
            }

            EnsureShaderAlwaysIncluded("Glassfall/BossArenaBarrier");
            EnsureShaderAlwaysIncluded("Glassfall/UiPrismBladeLiquid");
            EnsureShaderAlwaysIncluded("Glassfall/BossRevealSprite");
            EnsureShaderAlwaysIncluded("Glassfall/NeonVideoBackground");
            EnsureShaderAlwaysIncluded("Glassfall/DirtyGlass");
            EnsureShaderAlwaysIncluded("Glassfall/VideoBackgroundBlur");
            EnsureShaderAlwaysIncluded("Glassfall/WetnessTrail");

            if (logSummary)
                Debug.Log($"[Glassfall] Synced all audio clips (SFX + Skins + Enemies + Music + Boss) to {BankAssetPath}.");
        }

        private static void EnsureShaderAlwaysIncluded(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
                return;

            Object graphicsSettingsObj = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettingsObj == null)
                return;

            SerializedObject serialized = new SerializedObject(graphicsSettingsObj);
            SerializedProperty arrayProp = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (arrayProp == null || !arrayProp.isArray)
                return;

            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                if (arrayProp.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    return;
            }

            int nextIdx = arrayProp.arraySize;
            arrayProp.InsertArrayElementAtIndex(nextIdx);
            arrayProp.GetArrayElementAtIndex(nextIdx).objectReferenceValue = shader;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static bool AssignSkinAudioSet(GlassfallAudioBank bank, LiquidFormId formId, string key)
        {
            int idx = (int)formId;
            if (bank == null || bank.skinAudioSets == null || idx < 0 || idx >= bank.skinAudioSets.Length)
                return false;

            LiquidFormAudioSet set = bank.skinAudioSets[idx];
            bool changed = false;
            changed |= AssignClip(ref set.collect, SkinsFolder, $"skin_{key}_collect");
            changed |= AssignClip(ref set.split, SkinsFolder, $"skin_{key}_split");
            changed |= AssignClip(ref set.remerge, SkinsFolder, $"skin_{key}_remerge");
            changed |= AssignClip(ref set.snapMergeBoom, SkinsFolder, $"skin_{key}_snap_boom");
            changed |= AssignClip(ref set.conductionLoop, SkinsFolder, $"skin_{key}_conduction_loop", isMediumLoop: true);
            if (changed)
                bank.skinAudioSets[idx] = set;
            return changed;
        }

        private static bool AssignClip(
            ref AudioClip target,
            string folder,
            string baseName,
            bool isStreamingLoop = false,
            bool isMediumLoop = false)
        {
            AudioClip found = FindClip(folder, baseName, out string foundPath);
            if (found == null)
                return false;

            EnsureOptimalImportSettings(foundPath, isStreamingLoop, isMediumLoop);

            if (target == found)
                return false;

            target = found;
            return true;
        }

        private static AudioClip FindClip(string folder, string baseName, out string foundPath)
        {
            string[] exts = { ".mp3", ".wav", ".ogg" };
            for (int i = 0; i < exts.Length; i++)
            {
                string path = $"{folder}/{baseName}{exts[i]}";
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                {
                    foundPath = path;
                    return clip;
                }
            }
            foundPath = null;
            return null;
        }

        private static void EnsureOptimalImportSettings(
            string assetPath,
            bool isStreamingLoop,
            bool isMediumLoop)
        {
            if (string.IsNullOrEmpty(assetPath))
                return;

            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null)
                return;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            AudioClipLoadType desiredLoadType = isStreamingLoop
                ? AudioClipLoadType.Streaming
                : isMediumLoop
                    ? AudioClipLoadType.CompressedInMemory
                    : AudioClipLoadType.DecompressOnLoad;
            AudioCompressionFormat desiredFormat = AudioCompressionFormat.Vorbis;
            float desiredQuality = isStreamingLoop ? 0.72f : 0.78f;
            bool desiredLoadInBg = isStreamingLoop;

            bool changed = false;
            if (settings.loadType != desiredLoadType)
            {
                settings.loadType = desiredLoadType;
                changed = true;
            }
            if (settings.compressionFormat != desiredFormat)
            {
                settings.compressionFormat = desiredFormat;
                changed = true;
            }
            if (Mathf.Abs(settings.quality - desiredQuality) > 0.01f)
            {
                settings.quality = desiredQuality;
                changed = true;
            }
            if (importer.loadInBackground != desiredLoadInBg)
            {
                importer.loadInBackground = desiredLoadInBg;
                changed = true;
            }

            if (changed)
            {
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }
}
