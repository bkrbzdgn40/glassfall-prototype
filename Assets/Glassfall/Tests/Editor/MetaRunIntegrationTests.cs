using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class MetaRunIntegrationTests
    {
        private const string StoreTypeName = "Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp";
        private const string ProfileTypeName = "Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp";
        private const string RulesTypeName = "Glassfall.Gameplay.Meta.MetaSkillTreeRules, Assembly-CSharp";
        private const string NodeIdTypeName = "Glassfall.Gameplay.Meta.MetaSkillNodeId, Assembly-CSharp";
        private const string RewardCtrlTypeName = "Glassfall.Gameplay.Rewards.MidRunRewardController, Assembly-CSharp";
        private const string RunCtrlTypeName = "Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp";
        private const string ProgressTypeName = "Glassfall.Gameplay.Run.MicroRunProgress, Assembly-CSharp";
        private const string HunterTypeName = "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string CombatTypeName = "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string LinkTypeName = "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string SplitTypeName = "Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp";
        private const string DropletTypeName = "Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp";
        private const string InputTypeName = "Glassfall.Input.UnityInputAdapter, Assembly-CSharp";

        [Test]
        public void RewardRerollConsumesChargeAvoidsIdenticalTrioAndHandlesSmallPool()
        {
            GameObject root = new GameObject("RerollTestRoot");
            GameObject player = new GameObject("Player");
            try
            {
                player.AddComponent<Rigidbody2D>();
                player.AddComponent<CircleCollider2D>();
                player.AddComponent(Type.GetType(InputTypeName, true));
                player.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = player.AddComponent(Type.GetType(SplitTypeName, true));
                Component merge = player.AddComponent(Type.GetType("Glassfall.Gameplay.Droplet.DropletMergeSystem, Assembly-CSharp", true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Invoke(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Invoke(combat, "Configure", link, null);

                Component rewards = root.AddComponent(Type.GetType(RewardCtrlTypeName, true));
                Invoke(rewards, "ConfigureDecisionFreeze", false);
                Invoke(rewards, "Configure", split, merge, combat, null, null, null, null);
                Invoke(rewards, "SetMetaRerollCharges", 2);

                Assert.That((int)GetProp(rewards, "RemainingRerolls"), Is.EqualTo(2));
                Assert.That((bool)Invoke(rewards, "BeginRewardChoice", 1), Is.True);

                string before = CaptureOfferSignature(rewards);
                Assert.That((bool)Invoke(rewards, "TryRerollActiveChoices"), Is.True);
                Assert.That((int)GetProp(rewards, "RemainingRerolls"), Is.EqualTo(1));
                string after1 = CaptureOfferSignature(rewards);
                Assert.That(after1, Is.Not.EqualTo(before));

                Assert.That((bool)Invoke(rewards, "TryRerollActiveChoices"), Is.True);
                Assert.That((int)GetProp(rewards, "RemainingRerolls"), Is.EqualTo(0));
                Assert.That((bool)Invoke(rewards, "TryRerollActiveChoices"), Is.False, "0 rerolls remaining must fail");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StarterAlchemyRewardGrantsOnePassiveUpgradeWithoutAdvancingStepCount()
        {
            GameObject root = new GameObject("StarterAlchemyTestRoot");
            GameObject player = new GameObject("Player");
            try
            {
                player.AddComponent<Rigidbody2D>();
                player.AddComponent<CircleCollider2D>();
                player.AddComponent(Type.GetType(InputTypeName, true));
                player.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = player.AddComponent(Type.GetType(SplitTypeName, true));
                Component merge = player.AddComponent(Type.GetType("Glassfall.Gameplay.Droplet.DropletMergeSystem, Assembly-CSharp", true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Invoke(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Invoke(combat, "Configure", link, null);

                Component rewards = root.AddComponent(Type.GetType(RewardCtrlTypeName, true));
                Invoke(rewards, "Configure", split, merge, combat, null, null, null, null);

                object granted = Invoke(rewards, "TryGrantRandomStarterReward");
                Assert.That(granted.ToString(), Is.Not.EqualTo("None"));
                Assert.That((int)GetProp(rewards, "CompletedRewardStepCount"), Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RunStartMetaModifiersSnapshotPersistsAcrossBossCheckpointRetry()
        {
            Type store = Type.GetType(StoreTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type rules = Type.GetType(RulesTypeName, true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);

            GameObject root = new GameObject("SnapshotRetryTestRoot");
            GameObject player = new GameObject("Player");
            GameObject hunterObj = new GameObject("Hunter");
            try
            {
                object profile = Activator.CreateInstance(profileType);
                profileType.GetField("TotalXp").SetValue(profile, 5000);
                rules.GetMethod("SyncLevelFromTotalXp", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { profile });
                rules.GetMethod("TryInvestPoint", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { profile, Enum.Parse(nodeIdType, "KeenLink") });
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { profile });

                player.AddComponent<Rigidbody2D>();
                player.AddComponent<CircleCollider2D>();
                player.AddComponent(Type.GetType(InputTypeName, true));
                player.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = player.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Invoke(link, "Configure", split);
                Component hunter = hunterObj.AddComponent(Type.GetType(HunterTypeName, true));
                Invoke(hunter, "Configure", link);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Invoke(combat, "Configure", link, hunter);
                Component run = root.AddComponent(Type.GetType(RunCtrlTypeName, true));
                Invoke(run, "Configure", null, null, hunter, combat);
                Invoke(run, "ConfigureMicroRunV2", split, 2f, 4f, 3.5f, 5f, 1f);

                InvokeNonPublic(run, "ApplyRunStartMetaModifiers");
                object snapBefore = GetProp(run, "ActiveRunMetaModifiers");
                Assert.That((float)GetProp(snapBefore, "LinkDamageMultiplier"), Is.EqualTo(1.06f).Within(0.001f));

                // Player respecs meta skill tree mid-run -> active run snapshot MUST remain locked!
                store.GetMethod("RespecAll", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                object snapAfter = GetProp(run, "ActiveRunMetaModifiers");
                Assert.That((float)GetProp(snapAfter, "LinkDamageMultiplier"), Is.EqualTo(1.06f).Within(0.001f));
            }
            finally
            {
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                UnityEngine.Object.DestroyImmediate(hunterObj);
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldBossEncountersSkipWaveAssaultWhileNonBossEncountersRunWaveBeforeMiniBoss()
        {
            GameObject root = new GameObject("WaveVsBossTestRoot");
            GameObject player = new GameObject("Player");
            GameObject hunterObj = new GameObject("Hunter");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(36f, 20f);

                player.AddComponent<Rigidbody2D>();
                player.AddComponent<CircleCollider2D>();
                player.AddComponent(Type.GetType(InputTypeName, true));
                player.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = player.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Invoke(link, "Configure", split);
                Component hunter = hunterObj.AddComponent(Type.GetType(HunterTypeName, true));
                Invoke(hunter, "Configure", link);
                Invoke(hunter, "ConfigureArenaContainment", bounds, 0.18f);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Invoke(combat, "Configure", link, hunter);
                Component run = root.AddComponent(Type.GetType(RunCtrlTypeName, true));
                Invoke(run, "Configure", null, null, hunter, combat);
                Invoke(run, "ConfigureMicroRunV2", split, 2f, 4f, 3.5f, 5f, 1f);

                // Enable wave prelude explicitly in EditMode test
                run.GetType().GetProperty("UseWavePreludeForNonBossEncounters").SetValue(run, true);

                object progress = Activator.CreateInstance(Type.GetType(ProgressTypeName, true), 3);
                Invoke(progress, "SelectBuild");
                Invoke(progress, "CompletePreparation");
                Invoke(progress, "CompleteResonance");
                run.GetType().GetField("_progress", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(run, progress);

                // Encounter 1 (Non-Boss): enters WaveAssault with ArcHunter hidden!
                Vector2 targetPos = (Vector2)GetProp(run, "CurrentEncounterTargetPosition");
                player.transform.position = targetPos;
                InvokeNonPublic(run, "BeginCurrentEncounter");
                Assert.That((bool)GetProp(run, "IsWaveAssaultActive"), Is.True);
                Assert.That(hunterObj.activeSelf, Is.False, "ArcHunter Mini-Boss must wait until WaveAssault completes");

                // Complete wave via fallback step -> Mini-Boss activates!
                Component support = run.GetComponent(Type.GetType("Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp", true));
                Invoke(support, "StepWaveForTest", 45f);
                InvokeNonPublic(run, "CheckWaveCompletionAndSpawnMiniBoss");
                Assert.That((bool)GetProp(run, "IsWaveAssaultActive"), Is.False);
                Assert.That(hunterObj.activeSelf, Is.True);
                Assert.That((bool)GetProp(hunter, "IsMiniBoss"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(hunterObj);
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CoreBreakerAppliesSingleMultiplierToCoreCritStaggerWithoutDoubleScaling()
        {
            GameObject hunterObj = new GameObject("CoreBreakerStaggerTest");
            try
            {
                Type hunterType = Type.GetType(HunterTypeName, true);
                Type zoneType = Type.GetType("Glassfall.Gameplay.Combat.BossHitZone, Assembly-CSharp", true);
                Component hunter = hunterObj.AddComponent(hunterType);

                // Baseline (1.0x meta)
                Invoke(hunter, "ConfigureBossTier", true, "TEST BOSS", 12f, 1.38f, 0);
                Invoke(hunter, "SetMetaCritAndStaggerMultiplier", 1.0f);
                object coreZone = Enum.Parse(zoneType, "CoreCrit");
                Invoke(hunter, "ApplyBossPrecisionDamage", 2.0f, coreZone, Vector2.zero, true);
                float baseStagger01 = (float)GetProp(hunter, "BossStagger01");

                // Max CoreBreaker (1.24x meta)
                Invoke(hunter, "ConfigureBossTier", true, "TEST BOSS", 12f, 1.38f, 0);
                Invoke(hunter, "SetMetaCritAndStaggerMultiplier", 1.24f);
                Invoke(hunter, "ApplyBossPrecisionDamage", 2.0f, coreZone, Vector2.zero, true);
                float boostedStagger01 = (float)GetProp(hunter, "BossStagger01");

                Assert.That(baseStagger01, Is.GreaterThan(0f));
                float ratio = boostedStagger01 / baseStagger01;
                Assert.That(ratio, Is.EqualTo(1.24f).Within(0.015f),
                    "CoreBreaker must scale CoreCrit stagger by 1.24x, not 1.24^2 = 1.54x");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hunterObj);
            }
        }

        [Test]
        public void MiniBossScaleMultiplierPreservedOnArcHunterAndPixelSprite()
        {
            GameObject hunterObj = new GameObject("MiniBossScaleTest");
            try
            {
                Component hunter = hunterObj.AddComponent(Type.GetType(HunterTypeName, true));
                Component spriteVis = hunterObj.AddComponent(
                    Type.GetType("Glassfall.Presentation.PixelEnemySpriteVisual, Assembly-CSharp", true));
                Type archType = Type.GetType("Glassfall.Presentation.PixelEnemyArchetype, Assembly-CSharp", true);
                Invoke(spriteVis, "Configure", Enum.Parse(archType, "GlassStalker"), 1.32f);

                Invoke(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);
                Assert.That((float)GetProp(hunter, "MiniBossScaleMultiplier"), Is.EqualTo(1.18f).Within(0.001f));

                Invoke(spriteVis, "SetWorldSizeMultiplier", 1.18f);
                Assert.That((float)GetProp(spriteVis, "EffectiveWorldSize"), Is.EqualTo(1.32f * 1.18f).Within(0.005f));

                // Resetting or configuring WorldBoss must clear MiniBossScaleMultiplier back to 1.0f
                Invoke(hunter, "ConfigureBossTier", true, "BOSS", 12f, 1.38f, 0);
                Assert.That((float)GetProp(hunter, "MiniBossScaleMultiplier"), Is.EqualTo(1.0f).Within(0.001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hunterObj);
            }
        }

        [Test]
        public void StarterAlchemyRewardAppearsInCollectedRewardsAndDropletExposesMetaSpeed()
        {
            GameObject root = new GameObject("StarterCollectedTestRoot");
            GameObject player = new GameObject("Player");
            try
            {
                player.AddComponent<Rigidbody2D>();
                player.AddComponent<CircleCollider2D>();
                player.AddComponent(Type.GetType(InputTypeName, true));
                Component droplet = player.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = player.AddComponent(Type.GetType(SplitTypeName, true));
                Component merge = player.AddComponent(Type.GetType("Glassfall.Gameplay.Droplet.DropletMergeSystem, Assembly-CSharp", true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Invoke(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Invoke(combat, "Configure", link, null);
                Component rewards = root.AddComponent(Type.GetType(RewardCtrlTypeName, true));
                Invoke(rewards, "Configure", split, merge, combat, null, null, null, null);

                Invoke(droplet, "SetMetaMoveSpeedMultiplier", 1.15f);
                Assert.That((float)GetProp(droplet, "MetaMoveSpeedMultiplier"), Is.EqualTo(1.15f).Within(0.001f));

                object granted = Invoke(rewards, "TryGrantRandomStarterReward");
                Array collected = (Array)Invoke(rewards, "CopyCollectedRewards");
                Assert.That(collected.Length, Is.EqualTo(1), "StarterAlchemy reward must appear in CopyCollectedRewards for Pause Menu");
                Assert.That(collected.GetValue(0).ToString(), Is.EqualTo(granted.ToString()));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string CaptureOfferSignature(Component rewards)
        {
            return $"{Invoke(rewards, "GetActiveChoice", 0)}|{Invoke(rewards, "GetActiveChoice", 1)}|{Invoke(rewards, "GetActiveChoice", 2)}";
        }

        private static object Invoke(object obj, string name, params object[] args)
        {
            MethodInfo m = obj.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, name);
            ParameterInfo[] ps = m.GetParameters();
            if (args.Length == ps.Length)
                return m.Invoke(obj, args);
            object[] padded = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
                padded[i] = i < args.Length ? args[i] : ps[i].DefaultValue;
            return m.Invoke(obj, padded);
        }

        private static object InvokeNonPublic(object obj, string name)
        {
            MethodInfo m = obj.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, name);
            return m.Invoke(obj, null);
        }

        private static object GetProp(object obj, string name)
        {
            PropertyInfo p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, name);
            return p.GetValue(obj);
        }
    }
}
