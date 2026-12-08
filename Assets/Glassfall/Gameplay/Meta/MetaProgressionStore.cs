using System;
using UnityEngine;

namespace Glassfall.Gameplay.Meta
{
    public static class MetaProgressionStore
    {
        public const string PlayerPrefsKey = "Glassfall_MetaProfile_V1";
        public const string BackupPlayerPrefsKey = "Glassfall_MetaProfile_V1_Backup";
        public const string CorruptRawPlayerPrefsKey = "Glassfall_MetaProfile_V1_CorruptRaw";

        private static MetaProgressionProfile _cachedProfile;
        private static bool _usingTestOverride;
        private static bool _hasUnsavedChanges;
        private static bool _quittingHookRegistered;
        private static int _runXpEarned;
        private static int _runLevelsGained;
        private static int _runNewlyUnlockedFormsMask;

        public static event Action<int, int> LevelUpOccurred;
        public static event Action<LiquidFormId> LiquidFormUnlocked;
        public static event Action<SymbolicKeyId> SymbolicKeyGranted;

        public static int RunXpEarned => _runXpEarned;
        public static int RunLevelsGained => _runLevelsGained;
        public static int RunNewlyUnlockedFormsMask => _runNewlyUnlockedFormsMask;
        public static LiquidFormId SelectedLiquidForm => LiquidFormRules.ResolveSelectedFormId(Current);

        public static MetaProgressionProfile Current
        {
            get
            {
                if (_cachedProfile == null)
                    _cachedProfile = LoadFromDisk();
                _cachedProfile.EnsureValid();
                return _cachedProfile;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (_quittingHookRegistered)
            {
                Application.quitting -= FlushUnsavedChangesOnQuit;
                _quittingHookRegistered = false;
            }
            _cachedProfile = null;
            _usingTestOverride = false;
            _hasUnsavedChanges = false;
            _runXpEarned = 0;
            _runLevelsGained = 0;
            _runNewlyUnlockedFormsMask = 0;
            LevelUpOccurred = null;
            LiquidFormUnlocked = null;
            SymbolicKeyGranted = null;
        }

        private static void EnsureQuittingHook()
        {
            if (_quittingHookRegistered || _usingTestOverride)
                return;

            _quittingHookRegistered = true;
            Application.quitting += FlushUnsavedChangesOnQuit;
        }

        private static void FlushUnsavedChangesOnQuit()
        {
            if (_hasUnsavedChanges && !_usingTestOverride && _cachedProfile != null)
                Save();
        }

        public static void ResetRunTracking()
        {
            _runXpEarned = 0;
            _runLevelsGained = 0;
            _runNewlyUnlockedFormsMask = 0;
        }

        public static int AwardXp(int baseXp, bool flushToDisk = false)
        {
            if (baseXp <= 0)
                return 0;

            MetaProgressionProfile profile = Current;
            int unlockedBefore = LiquidFormRules.ComputeUnlockedMask(profile);
            MetaSkillModifiers mods = MetaSkillTreeRules.EvaluateModifiers(profile);
            int scaledXp = Mathf.Max(1, Mathf.RoundToInt(baseXp * mods.XpGainMultiplier));

            int levelBefore = profile.Level;
            int maxUsefulXp = MetaSkillTreeRules.GetTotalXpForLevel(MetaSkillTreeRules.MaxLevel);
            int xpBefore = profile.TotalXp;
            profile.TotalXp = Mathf.Min(maxUsefulXp, profile.TotalXp + scaledXp);
            int actualAdded = Mathf.Max(0, profile.TotalXp - xpBefore);
            MetaSkillTreeRules.SyncLevelFromTotalXp(profile);

            if (actualAdded > 0)
            {
                _runXpEarned += actualAdded;
                _hasUnsavedChanges = true;
                EnsureQuittingHook();
            }

            int levelsGained = Mathf.Max(0, profile.Level - levelBefore);
            if (levelsGained > 0)
            {
                _runLevelsGained += levelsGained;
                LevelUpOccurred?.Invoke(profile.Level, levelsGained);
            }

            NotifyNewlyUnlockedForms(profile, unlockedBefore);

            if (flushToDisk && actualAdded > 0)
                Save();

            return actualAdded;
        }

        public static void RecordWorldBossDefeated(int worldIndex)
        {
            MetaProgressionProfile profile = Current;
            int unlockedBefore = LiquidFormRules.ComputeUnlockedMask(profile);
            int bit = 1 << Mathf.Clamp(worldIndex, 0, 7);
            profile.BossesDefeatedMask |= bit;
            NotifyNewlyUnlockedForms(profile, unlockedBefore);
            Save();
        }

        public static int SymbolicKeysMask => Current.SymbolicKeysMask & WorldCampaignRules.ValidKeysMask;
        public static WorldCampaignId SelectedWorld => (WorldCampaignId)WorldCampaignRules.ClampWorldIndex(Current.SelectedWorldIndex);

        public static bool HasSymbolicKey(SymbolicKeyId key)
        {
            return WorldCampaignRules.HasKey(SymbolicKeysMask, key);
        }

        public static bool IsWorldUnlocked(WorldCampaignId world)
        {
            return WorldCampaignRules.IsWorldUnlocked(SymbolicKeysMask, world);
        }

        /// <summary>
        /// Permanently grants a Symbolic Key. Returns true only when the key was newly granted
        /// (then raises <see cref="SymbolicKeyGranted"/> and saves).
        /// </summary>
        public static bool GrantSymbolicKey(SymbolicKeyId key)
        {
            int bit = WorldCampaignRules.GetKeyMaskBit(key);
            if (bit == 0)
                return false;

            MetaProgressionProfile profile = Current;
            if ((profile.SymbolicKeysMask & bit) != 0)
                return false;

            profile.SymbolicKeysMask |= bit;
            Save();
            SymbolicKeyGranted?.Invoke(key);
            return true;
        }

        public static bool TrySelectWorld(WorldCampaignId world)
        {
            if (!WorldCampaignRules.IsValidWorldIndex((int)world) || !IsWorldUnlocked(world))
                return false;

            MetaProgressionProfile profile = Current;
            if (profile.SelectedWorldIndex != (int)world)
            {
                profile.SelectedWorldIndex = (int)world;
                Save();
            }

            return true;
        }

        public static bool TrySelectLiquidForm(LiquidFormId id)
        {
            if (!LiquidFormRules.TrySelectForm(Current, id))
                return false;

            Save();
            return true;
        }

        public static int SelectedStormPactsMask => StormPactRules.SanitizeMask(Current.SelectedStormPactsMask);
        public static int SelectedStormPressure => StormPactRules.ComputeTotalPressure(SelectedStormPactsMask);

        public static void ToggleStormPact(StormPactId id)
        {
            MetaProgressionProfile profile = Current;
            int bit = StormPactRules.GetMaskBit(id);
            if (bit == 0)
                return;

            profile.SelectedStormPactsMask = StormPactRules.SanitizeMask(profile.SelectedStormPactsMask ^ bit);
            Save();
        }

        public static void SetStormPactsMask(int mask)
        {
            MetaProgressionProfile profile = Current;
            profile.SelectedStormPactsMask = StormPactRules.SanitizeMask(mask);
            Save();
        }

        public static void RecordLoopCompleted(int loopIndex, int stormPressure)
        {
            MetaProgressionProfile profile = Current;
            int safeLoop = Mathf.Max(1, loopIndex);
            int safePressure = Mathf.Clamp(stormPressure, 0, StormPactRules.MaxPressure);
            bool changed = false;

            if (safeLoop > profile.HighestLoopReached)
            {
                profile.HighestLoopReached = safeLoop;
                changed = true;
            }
            if (safePressure > profile.HighestPressureCleared)
            {
                profile.HighestPressureCleared = safePressure;
                changed = true;
            }

            if (changed)
                Save();
        }

        private static void NotifyNewlyUnlockedForms(MetaProgressionProfile profile, int unlockedBefore)
        {
            int unlockedAfter = LiquidFormRules.ComputeUnlockedMask(profile);
            int newlyUnlocked = unlockedAfter & ~unlockedBefore;
            if (newlyUnlocked == 0)
                return;

            _runNewlyUnlockedFormsMask |= newlyUnlocked;
            for (int i = 0; i < LiquidFormRules.FormCount; i++)
            {
                if ((newlyUnlocked & (1 << i)) != 0)
                    LiquidFormUnlocked?.Invoke((LiquidFormId)i);
            }
        }

        public static bool TryInvestPoint(MetaSkillNodeId id)
        {
            if (!MetaSkillTreeRules.TryInvestPoint(Current, id))
                return false;

            Save();
            return true;
        }

        public static void RespecAll()
        {
            MetaSkillTreeRules.RespecAll(Current);
            Save();
        }

        public static void Save()
        {
            if (_usingTestOverride || _cachedProfile == null)
                return;

            try
            {
                _cachedProfile.EnsureValid();
                string json = JsonUtility.ToJson(_cachedProfile);
                if (PlayerPrefs.HasKey(PlayerPrefsKey))
                {
                    string prev = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
                    if (!string.IsNullOrWhiteSpace(prev))
                        PlayerPrefs.SetString(BackupPlayerPrefsKey, prev);
                }
                PlayerPrefs.SetString(PlayerPrefsKey, json);
                PlayerPrefs.Save();
                _hasUnsavedChanges = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MetaProgressionStore] Failed to save profile: {ex.Message}");
            }
        }

        public static MetaProgressionProfile DeserializeOrDefault(string json)
        {
            return DeserializeOrDefaultWithBackup(json, null);
        }

        public static MetaProgressionProfile DeserializeOrDefaultWithBackup(string json, string backupJson)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                MetaProgressionProfile fresh = new MetaProgressionProfile();
                fresh.EnsureValid();
                return fresh;
            }

            try
            {
                MetaProgressionProfile parsed = JsonUtility.FromJson<MetaProgressionProfile>(json);
                if (parsed == null)
                    parsed = new MetaProgressionProfile();
                parsed.EnsureValid();
                return parsed;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MetaProgressionStore] Corrupted profile JSON encountered ({ex.Message}); attempting backup recovery.");
                if (!string.IsNullOrWhiteSpace(backupJson))
                {
                    try
                    {
                        MetaProgressionProfile recovered = JsonUtility.FromJson<MetaProgressionProfile>(backupJson);
                        if (recovered != null)
                        {
                            recovered.EnsureValid();
                            return recovered;
                        }
                    }
                    catch
                    {
                        // Fall through to clean default below
                    }
                }

                MetaProgressionProfile fallback = new MetaProgressionProfile();
                fallback.EnsureValid();
                return fallback;
            }
        }

        public static void SetInMemoryProfileForTests(MetaProgressionProfile profile)
        {
            _usingTestOverride = true;
            _cachedProfile = profile ?? new MetaProgressionProfile();
            _cachedProfile.EnsureValid();
            _runXpEarned = 0;
            _runLevelsGained = 0;
            _runNewlyUnlockedFormsMask = 0;
        }

        public static void ClearTestOverride()
        {
            _usingTestOverride = false;
            _cachedProfile = null;
            _runXpEarned = 0;
            _runLevelsGained = 0;
            _runNewlyUnlockedFormsMask = 0;
        }

        private static MetaProgressionProfile LoadFromDisk()
        {
            string raw = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
            string backup = PlayerPrefs.GetString(BackupPlayerPrefsKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    MetaProgressionProfile parsed = JsonUtility.FromJson<MetaProgressionProfile>(raw);
                    if (parsed != null)
                    {
                        parsed.EnsureValid();
                        return parsed;
                    }
                }
                catch
                {
                    // Preserve raw corrupted payload for diagnostics before attempting backup recovery.
                    PlayerPrefs.SetString(CorruptRawPlayerPrefsKey, raw);
                    PlayerPrefs.Save();
                }
            }
            return DeserializeOrDefaultWithBackup(raw, backup);
        }
    }
}
