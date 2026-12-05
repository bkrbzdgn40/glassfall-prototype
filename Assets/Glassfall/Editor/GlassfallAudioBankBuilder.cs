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

            bool dirty = created;
            dirty |= AssignClip(ref bank.rainOnGlassLoop, "rain_on_glass_loop");
            dirty |= AssignClip(ref bank.collectPlips[0], "collect_plip_1");
            dirty |= AssignClip(ref bank.collectPlips[1], "collect_plip_2");
            dirty |= AssignClip(ref bank.collectPlips[2], "collect_plip_3");
            dirty |= AssignClip(ref bank.dropletPop, "droplet_pop");
            dirty |= AssignClip(ref bank.splitZap, "split_zap");
            dirty |= AssignClip(ref bank.remergeBlob, "remerge_blob");
            dirty |= AssignClip(ref bank.snapMergeBoom, "snap_merge_boom");
            dirty |= AssignClip(ref bank.avalancheRush, "avalanche_rush");
            dirty |= AssignClip(ref bank.wiperThunkSweep, "wiper_thunk_sweep");
            dirty |= AssignClip(ref bank.prismBeamRefract, "prism_beam_refract");
            dirty |= AssignClip(ref bank.enemyShatter, "enemy_shatter");
            dirty |= AssignClip(ref bank.linkConductionLoop, "link_conduction_loop");
            dirty |= AssignClip(ref bank.hunterTelegraph, "hunter_telegraph");
            dirty |= AssignClip(ref bank.hunterCommit, "hunter_commit");
            dirty |= AssignClip(ref bank.contaminationHit, "contamination_hit");
            dirty |= AssignClip(ref bank.cleanseResonance, "cleanse_resonance");
            dirty |= AssignClip(ref bank.encounterClear, "encounter_clear");
            dirty |= AssignClip(ref bank.windowStabilized, "window_stabilized");
            dirty |= AssignClip(ref bank.cardHover, "card_hover");
            dirty |= AssignClip(ref bank.cardSelect, "card_select");

            if (dirty)
            {
                EditorUtility.SetDirty(bank);
                AssetDatabase.SaveAssets();
            }

            if (logSummary)
                Debug.Log($"[Glassfall] Synced all 21 audio clips to {BankAssetPath}.");
        }

        private static bool AssignClip(ref AudioClip target, string baseName)
        {
            AudioClip found = FindClip(baseName);
            if (found == null || target == found)
                return false;

            target = found;
            return true;
        }

        private static AudioClip FindClip(string baseName)
        {
            string[] exts = { ".wav", ".mp3", ".ogg" };
            for (int i = 0; i < exts.Length; i++)
            {
                string path = $"{AudioFolder}/{baseName}{exts[i]}";
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                    return clip;
            }
            return null;
        }
    }
}
