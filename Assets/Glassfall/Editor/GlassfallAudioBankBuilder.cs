using System.IO;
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

            // Boss Signature SFX
            dirty |= AssignClip(ref bank.bossSealSlam, BossFolder, "boss_seal_slam");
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

            if (logSummary)
                Debug.Log($"[Glassfall] Synced all audio clips (SFX + Music + Boss) to {BankAssetPath}.");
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
