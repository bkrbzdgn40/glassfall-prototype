using System;
using UnityEngine;

namespace Glassfall.Gameplay.Meta
{
    public static class MetaProgressionStore
    {
        public const string PlayerPrefsKey = "Glassfall_MetaProfile_V1";

        private static MetaProgressionProfile _cachedProfile;
        private static bool _usingTestOverride;
        private static int _runXpEarned;
        private static int _runLevelsGained;

        public static event Action<int, int> LevelUpOccurred;

        public static int RunXpEarned => _runXpEarned;
        public static int RunLevelsGained => _runLevelsGained;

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
            _cachedProfile = null;
            _usingTestOverride = false;
            _runXpEarned = 0;
            _runLevelsGained = 0;
            LevelUpOccurred = null;
        }

        public static void ResetRunTracking()
        {
            _runXpEarned = 0;
            _runLevelsGained = 0;
        }

        public static int AwardXp(int baseXp, bool flushToDisk = false)
        {
            if (baseXp <= 0)
                return 0;

            MetaProgressionProfile profile = Current;
            MetaSkillModifiers mods = MetaSkillTreeRules.EvaluateModifiers(profile);
            int scaledXp = Mathf.Max(1, Mathf.RoundToInt(baseXp * mods.XpGainMultiplier));

            int levelBefore = profile.Level;
            int maxUsefulXp = MetaSkillTreeRules.GetTotalXpForLevel(MetaSkillTreeRules.MaxLevel);
            int xpBefore = profile.TotalXp;
            profile.TotalXp = Mathf.Min(maxUsefulXp, profile.TotalXp + scaledXp);
            int actualAdded = Mathf.Max(0, profile.TotalXp - xpBefore);
            MetaSkillTreeRules.SyncLevelFromTotalXp(profile);

            _runXpEarned += scaledXp;

            int levelsGained = Mathf.Max(0, profile.Level - levelBefore);
            if (levelsGained > 0)
            {
                _runLevelsGained += levelsGained;
                LevelUpOccurred?.Invoke(profile.Level, levelsGained);
            }

            if (flushToDisk)
                Save();

            return actualAdded > 0 ? actualAdded : scaledXp;
        }

        public static void RecordWorldBossDefeated(int worldIndex)
        {
            int bit = 1 << Mathf.Clamp(worldIndex, 0, 7);
            Current.BossesDefeatedMask |= bit;
            Save();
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

            _cachedProfile.EnsureValid();
            string json = JsonUtility.ToJson(_cachedProfile);
            PlayerPrefs.SetString(PlayerPrefsKey, json);
            PlayerPrefs.Save();
        }

        public static MetaProgressionProfile DeserializeOrDefault(string json)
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
            catch
            {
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
        }

        public static void ClearTestOverride()
        {
            _usingTestOverride = false;
            _cachedProfile = null;
            _runXpEarned = 0;
            _runLevelsGained = 0;
        }

        private static MetaProgressionProfile LoadFromDisk()
        {
            string raw = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
            return DeserializeOrDefault(raw);
        }
    }
}
