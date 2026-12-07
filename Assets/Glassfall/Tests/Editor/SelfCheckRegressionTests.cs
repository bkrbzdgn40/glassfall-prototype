using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests.Editor
{
    public sealed class SelfCheckRegressionTests
    {
        private Type _arbiterType;
        private Type _layerEnumType;
        private Type _storeType;
        private Type _profileType;
        private Type _rulesType;

        [SetUp]
        public void SetUp()
        {
            _arbiterType = Type.GetType("Glassfall.Gameplay.Run.TimeScaleArbiter, Assembly-CSharp", true);
            _layerEnumType = Type.GetType("Glassfall.Gameplay.Run.TimeScaleLayer, Assembly-CSharp", true);
            _storeType = Type.GetType("Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp", true);
            _profileType = Type.GetType("Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp", true);
            _rulesType = Type.GetType("Glassfall.Gameplay.Meta.MetaSkillTreeRules, Assembly-CSharp", true);

            _arbiterType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
        }

        [TearDown]
        public void TearDown()
        {
            _arbiterType?.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
            _storeType?.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
        }

        [Test]
        public void PauseOverlayDestroyClearsPauseLayerPreventingNextRunSoftLock()
        {
            Type pauseType = Type.GetType("Glassfall.Presentation.PauseMenuOverlay, Assembly-CSharp", true);
            GameObject go = new GameObject("TestPauseOverlay");
            try
            {
                Component pause = go.AddComponent(pauseType);
                pauseType.GetMethod("SetPaused", BindingFlags.Public | BindingFlags.Instance)
                    ?.Invoke(pause, new object[] { true });
                Assert.That(Time.timeScale, Is.EqualTo(0f).Within(0.001f));

                // Simulate scene reload clearing _isPaused before OnDestroy runs (EditMode doesn't auto-invoke MonoBehaviour.OnDestroy)
                FieldInfo pausedField = pauseType.GetField("_isPaused", BindingFlags.NonPublic | BindingFlags.Instance);
                pausedField?.SetValue(pause, false);
                pauseType.GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.Invoke(pause, null);
                UnityEngine.Object.DestroyImmediate(go);
                go = null;

                // Next scene's hitstop set/clear must NOT snap back to Pause = 0f!
                object hitstopLayer = Enum.Parse(_layerEnumType, "Hitstop");
                _arbiterType.GetMethod("SetLayer", BindingFlags.Public | BindingFlags.Static)
                    ?.Invoke(null, new object[] { hitstopLayer, 0.25f });
                _arbiterType.GetMethod("ClearLayer", BindingFlags.Public | BindingFlags.Static)
                    ?.Invoke(null, new object[] { hitstopLayer });

                Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.001f));
            }
            finally
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MetaProgressionCorruptJsonRecoversFromBackupJson()
        {
            object backupProfile = Activator.CreateInstance(_profileType);
            _profileType.GetField("TotalXp").SetValue(backupProfile, 650);
            _profileType.GetField("BossesDefeatedMask").SetValue(backupProfile, 3);
            _profileType.GetMethod("EnsureValid").Invoke(backupProfile, null);
            string backupJson = JsonUtility.ToJson(backupProfile);

            MethodInfo deserialize = _storeType.GetMethod(
                "DeserializeOrDefaultWithBackup",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(deserialize, Is.Not.Null);

            object recovered = deserialize.Invoke(null, new object[] { "{not valid json!!!", backupJson });
            int totalXp = (int)_profileType.GetField("TotalXp").GetValue(recovered);
            int mask = (int)_profileType.GetField("BossesDefeatedMask").GetValue(recovered);

            Assert.That(totalXp, Is.EqualTo(650));
            Assert.That(mask, Is.EqualTo(3));
        }

        [Test]
        public void MetaProfileEnsureValidEnforcesPrerequisitesAndBossMask()
        {
            object profile = Activator.CreateInstance(_profileType);
            _profileType.GetField("TotalXp").SetValue(profile, 5000);
            _profileType.GetField("BossesDefeatedMask").SetValue(profile, 0xFF);
            int[] ranks = new int[12];
            // Put rank 1 into Tier 4 Keystone (index 3) while its Tier 1-3 prerequisites are 0
            ranks[3] = 1;
            // Put valid Tier 1 (index 0) + Tier 2 (index 1)
            ranks[0] = 1;
            ranks[1] = 1;
            _profileType.GetField("NodeRanks").SetValue(profile, ranks);

            _profileType.GetMethod("EnsureValid").Invoke(profile, null);

            int[] validatedRanks = (int[])_profileType.GetField("NodeRanks").GetValue(profile);
            int validatedMask = (int)_profileType.GetField("BossesDefeatedMask").GetValue(profile);

            Assert.That(validatedRanks[0], Is.EqualTo(1), "Valid Tier 1 rank should be preserved.");
            Assert.That(validatedRanks[1], Is.EqualTo(1), "Valid Tier 2 rank with Tier 1 prereq should be preserved.");
            Assert.That(validatedRanks[3], Is.EqualTo(0), "Orphaned Tier 4 rank without prerequisite must be cleared.");
            Assert.That(validatedMask, Is.EqualTo(0b111), "BossesDefeatedMask must be masked to 3 world bosses.");
        }

        [Test]
        public void MetaAwardXpAtMaxLevelReturnsZeroAndDoesNotInflateRunXp()
        {
            int maxLevel = (int)_rulesType.GetField("MaxLevel", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            int maxXp = (int)_rulesType.GetMethod("GetTotalXpForLevel", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { maxLevel });

            object profile = Activator.CreateInstance(_profileType);
            _profileType.GetField("TotalXp").SetValue(profile, maxXp);
            _storeType.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new[] { profile });

            int added = (int)_storeType.GetMethod("AwardXp", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { 120, false });
            int runXp = (int)_storeType.GetProperty("RunXpEarned", BindingFlags.Public | BindingFlags.Static)
                .GetValue(null);

            Assert.That(added, Is.EqualTo(0));
            Assert.That(runXp, Is.EqualTo(0));
        }

        [Test]
        public void CoreShadersAvoidDx11NegativePowAndBuildIncludesAllRuntimeShaders()
        {
            string[] shaders =
            {
                "Assets/Glassfall/Presentation/BossArenaBarrier.shader",
                "Assets/Glassfall/Presentation/UiPrismBladeLiquid.shader",
                "Assets/Glassfall/Presentation/WaterDroplet.shader",
                "Assets/Glassfall/Presentation/GlassEntityCore.shader"
            };

            foreach (string relPath in shaders)
            {
                string src = File.ReadAllText(relPath);
                Assert.That(src, Does.Not.Contain("exp(-pow("), $"{relPath} must not use exp(-pow(x, 2.0)) (DX11 negative-base NaN).");
            }

            string gfxSettings = File.ReadAllText("ProjectSettings/GraphicsSettings.asset");
            Assert.That(gfxSettings, Does.Contain("cce6383fc544b9e42a4d6e55b48df19b"), "BossRevealSprite.shader must be in AlwaysIncludedShaders.");
            Assert.That(gfxSettings, Does.Contain("72ee300197ab4034bb5d6de49783848e"), "NeonVideoBackground.shader must be in AlwaysIncludedShaders.");
            Assert.That(gfxSettings, Does.Contain("eb5ec9e0fb8646e479885ef450788708"), "BossArenaBarrier.shader must be in AlwaysIncludedShaders.");
            Assert.That(gfxSettings, Does.Contain("0c4d46941458c21438e47eb3f24efcee"), "UiPrismBladeLiquid.shader must be in AlwaysIncludedShaders.");
        }
    }
}
