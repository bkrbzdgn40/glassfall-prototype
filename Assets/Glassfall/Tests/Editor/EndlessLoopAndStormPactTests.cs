using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class EndlessLoopAndStormPactTests
    {
        private const string ProgressTypeName = "Glassfall.Gameplay.Run.MicroRunProgress, Assembly-CSharp";
        private const string LoopRulesTypeName = "Glassfall.Gameplay.Run.EndlessLoopRules, Assembly-CSharp";
        private const string PactRulesTypeName = "Glassfall.Gameplay.Meta.StormPactRules, Assembly-CSharp";
        private const string PactEnumName = "Glassfall.Gameplay.Meta.StormPactId, Assembly-CSharp";
        private const string MetaStoreTypeName = "Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp";
        private const string MetaProfileTypeName = "Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp";
        private const string RewardCtrlTypeName = "Glassfall.Gameplay.Rewards.MidRunRewardController, Assembly-CSharp";
        private const string HunterTypeName = "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string MutationEnumName = "Glassfall.Gameplay.Combat.MiniBossMutation, Assembly-CSharp";
        private const string LinkTypeName = "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string WetnessTypeName = "Glassfall.Gameplay.Wetness.WetnessField, Assembly-CSharp";
        private const string EventDirTypeName = "Glassfall.Gameplay.Surface.DynamicGlassEventDirector, Assembly-CSharp";

        [Test]
        public void MicroRunProgress_BeginNextEndlessLoop_TransitionsCompleteToLoop2Encounter1()
        {
            Type progressType = Type.GetType(ProgressTypeName, true);
            object progress = Activator.CreateInstance(progressType, new object[] { 2 });

            Assert.That((int)GetProp(progress, "LoopIndex"), Is.EqualTo(1));
            Assert.That((bool)InvokeMethod(progress, "BeginNextEndlessLoop"), Is.False, "Cannot start Loop 2 before Complete");

            InvokeMethod(progress, "SelectBuild");
            InvokeMethod(progress, "CompletePreparation");
            InvokeMethod(progress, "CompleteResonance");
            InvokeMethod(progress, "DefeatEncounter"); // E1 -> RewardChoice
            InvokeMethod(progress, "CompleteRewardChoice");
            InvokeMethod(progress, "CompleteRecovery");
            InvokeMethod(progress, "FinishIntermission"); // E2
            InvokeMethod(progress, "DefeatEncounter"); // E2 -> Complete
            Assert.That(GetProp(progress, "Phase").ToString(), Is.EqualTo("Complete"));

            Assert.That((bool)InvokeMethod(progress, "BeginNextEndlessLoop"), Is.True);
            Assert.That((int)GetProp(progress, "LoopIndex"), Is.EqualTo(2));
            Assert.That((int)GetProp(progress, "CurrentEncounter"), Is.EqualTo(1));
            Assert.That(GetProp(progress, "Phase").ToString(), Is.EqualTo("Encounter"));
        }

        [Test]
        public void EndlessLoopRules_ScalesHealthSpeedKillsAndXpCleanly()
        {
            Type rules = Type.GetType(LoopRulesTypeName, true);
            MethodInfo hp = rules.GetMethod("GetEnemyHealthMultiplier", BindingFlags.Public | BindingFlags.Static);
            MethodInfo spd = rules.GetMethod("GetEnemySpeedMultiplier", BindingFlags.Public | BindingFlags.Static);
            MethodInfo kills = rules.GetMethod("GetWaveKillTargetBonus", BindingFlags.Public | BindingFlags.Static);
            MethodInfo xp = rules.GetMethod("GetLoopXpAndScoreMultiplier", BindingFlags.Public | BindingFlags.Static);

            Assert.That((float)hp.Invoke(null, new object[] { 1 }), Is.EqualTo(1.0f).Within(0.001f));
            Assert.That((float)hp.Invoke(null, new object[] { 2 }), Is.EqualTo(1.45f).Within(0.001f));
            Assert.That((float)hp.Invoke(null, new object[] { 3 }), Is.EqualTo(1.90f).Within(0.001f));

            Assert.That((float)spd.Invoke(null, new object[] { 2 }), Is.EqualTo(1.12f).Within(0.001f));
            Assert.That((float)spd.Invoke(null, new object[] { 10 }), Is.EqualTo(1.45f).Within(0.001f), "Loop speed must cap cleanly at 1.45x");

            Assert.That((int)kills.Invoke(null, new object[] { 1 }), Is.EqualTo(0));
            Assert.That((int)kills.Invoke(null, new object[] { 2 }), Is.EqualTo(3));
            Assert.That((float)xp.Invoke(null, new object[] { 2 }), Is.EqualTo(1.50f).Within(0.001f));
        }

        [Test]
        public void StormPactRules_All6PactsTotalPressure10_AndLegacyJsonDeserializesSafely()
        {
            Type rules = Type.GetType(PactRulesTypeName, true);
            Type store = Type.GetType(MetaStoreTypeName, true);

            int validMask = (int)rules.GetField("ValidMask", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            int totalPressure = (int)rules.GetMethod("ComputeTotalPressure", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { validMask });
            Assert.That(totalPressure, Is.EqualTo(10), "All 6 Storm Pacts must sum to exactly 10 Pressure");

            object mods = rules.GetMethod("EvaluateModifiers", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { validMask });
            Assert.That((float)GetProp(mods, "XpMultiplier"), Is.EqualTo(2.20f).Within(0.01f));
            Assert.That((float)GetProp(mods, "ScoreMultiplier"), Is.EqualTo(2.50f).Within(0.01f));
            Assert.That((float)GetProp(mods, "SplitSeparationMultiplier"), Is.EqualTo(0.78f).Within(0.01f));
            Assert.That((float)GetProp(mods, "LinkDamageMultiplier"), Is.EqualTo(1.20f).Within(0.01f));
            Assert.That((bool)GetProp(mods, "RelentlessEvents"), Is.True);
            Assert.That((bool)GetProp(mods, "TwinWardens"), Is.True);

            // Legacy V1 profile JSON (without StormPacts/HighestLoop fields) must deserialize with clean 0 defaults
            string legacyJson = "{\"Version\":1,\"TotalXp\":200,\"Level\":2,\"BossesDefeatedMask\":1,\"SelectedLiquidFormId\":\"mercury\"}";
            object parsed = store.GetMethod("DeserializeOrDefault", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { legacyJson });
            Assert.That((int)GetFieldVal(parsed, "SelectedStormPactsMask"), Is.EqualTo(0));
            Assert.That((int)GetFieldVal(parsed, "HighestLoopReached"), Is.EqualTo(0));
            Assert.That((int)GetFieldVal(parsed, "HighestPressureCleared"), Is.EqualTo(0));
        }

        [Test]
        public void MetaProgressionStore_RecordLoopCompletedAndTogglePact_WorkIdempotently()
        {
            Type store = Type.GetType(MetaStoreTypeName, true);
            Type profileType = Type.GetType(MetaProfileTypeName, true);
            Type pactEnum = Type.GetType(PactEnumName, true);
            try
            {
                object profile = Activator.CreateInstance(profileType);
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static).Invoke(null, new[] { profile });

                MethodInfo toggle = store.GetMethod("ToggleStormPact", BindingFlags.Public | BindingFlags.Static);
                toggle.Invoke(null, new[] { Enum.Parse(pactEnum, "ShortCircuit") });
                toggle.Invoke(null, new[] { Enum.Parse(pactEnum, "TwinWardens") });
                int pressure = (int)store.GetProperty("SelectedStormPressure", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                Assert.That(pressure, Is.EqualTo(3));

                MethodInfo record = store.GetMethod("RecordLoopCompleted", BindingFlags.Public | BindingFlags.Static);
                record.Invoke(null, new object[] { 1, 3 });
                Assert.That((int)GetFieldVal(profile, "HighestLoopReached"), Is.EqualTo(1));
                Assert.That((int)GetFieldVal(profile, "HighestPressureCleared"), Is.EqualTo(3));

                // Lower values must never overwrite higher records
                record.Invoke(null, new object[] { 2, 1 });
                Assert.That((int)GetFieldVal(profile, "HighestLoopReached"), Is.EqualTo(2));
                Assert.That((int)GetFieldVal(profile, "HighestPressureCleared"), Is.EqualTo(3));
            }
            finally
            {
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            }
        }

        [Test]
        public void MidRunRewardController_LoopScopedStepKeysSeparateLoop1FromLoop2()
        {
            Type ctrlType = Type.GetType(RewardCtrlTypeName, true);
            MethodInfo keyFn = ctrlType.GetMethod("GetLoopScopedStepKey", BindingFlags.Public | BindingFlags.Static);
            Assert.That((int)keyFn.Invoke(null, new object[] { 1, 1 }), Is.EqualTo(1), "Loop 1 step keys must remain identical to encounter index");
            Assert.That((int)keyFn.Invoke(null, new object[] { 1, 8 }), Is.EqualTo(8));
            Assert.That((int)keyFn.Invoke(null, new object[] { 2, 1 }), Is.EqualTo(101));
            Assert.That((int)keyFn.Invoke(null, new object[] { 3, 1 }), Is.EqualTo(201));
        }

        [Test]
        public void ArcHunter_DualMiniBossMutations_RunArmoredAndThermalWakeSimultaneously()
        {
            GameObject root = new GameObject("DualMutRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component wetness = root.AddComponent(Type.GetType(WetnessTypeName, true));
                InvokeMethod(wetness, "ConfigureWorldBounds", bounds);
                wetness.GetType().GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wetness, null);
                InvokeMethod(wetness, "DepositWorld", Vector2.zero, 2.0f, 1.0f);
                float wetBefore = (float)InvokeMethod(wetness, "SampleWorld", Vector2.zero);

                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                InvokeMethod(hunter, "Configure", link);
                InvokeMethod(hunter, "ConfigureWetness", wetness);
                InvokeMethod(hunter, "ConfigureArenaContainment", bounds, 0.2f);
                InvokeMethod(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);

                Type mutEnum = Type.GetType(MutationEnumName, true);
                InvokeMethod(hunter, "ConfigureMiniBossMutation", Enum.Parse(mutEnum, "Armored"));
                InvokeMethod(hunter, "ConfigureMiniBossSecondaryMutation", Enum.Parse(mutEnum, "ThermalWake"));

                Assert.That((bool)GetProp(hunter, "IsMiniBossArmorIntact"), Is.True);
                Assert.That((bool)InvokeMethod(hunter, "HasMiniBossMutation", Enum.Parse(mutEnum, "ThermalWake")), Is.True);

                // Both Armored damage reduction AND ThermalWake evaporation must operate simultaneously!
                float startHp = (float)GetProp(hunter, "CurrentHealth");
                InvokeMethod(hunter, "ApplyLinkDamage", 2.0f);
                Assert.That((float)GetProp(hunter, "CurrentHealth"), Is.EqualTo(startHp - 0.90f).Within(0.02f));

                for (int i = 0; i < 5; i++)
                    InvokeMethod(hunter, "StepMiniBossForTest", 0.2f);
                float wetAfter = (float)InvokeMethod(wetness, "SampleWorld", Vector2.zero);
                Assert.That(wetAfter, Is.LessThan(wetBefore));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DynamicGlassEventDirector_RelentlessEventsFlagTogglesCleanly()
        {
            GameObject root = new GameObject("RelentlessRoot");
            try
            {
                Component dir = root.AddComponent(Type.GetType(EventDirTypeName, true));
                Assert.That((bool)GetProp(dir, "RelentlessEventsEnabled"), Is.False);
                InvokeMethod(dir, "SetRelentlessEventsEnabled", true);
                Assert.That((bool)GetProp(dir, "RelentlessEventsEnabled"), Is.True);
                InvokeMethod(dir, "SetRelentlessEventsEnabled", false);
                Assert.That((bool)GetProp(dir, "RelentlessEventsEnabled"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StormPacts_ModifyContaminationWetnessAndMiniBossSpeed_AndResetCleanly()
        {
            GameObject root = new GameObject("StormPactRuntimeRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Type contamType = Type.GetType("Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp", true);
                Component contam = root.AddComponent(contamType);
                Component wetness = root.AddComponent(Type.GetType(WetnessTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));

                // FragileGlass (+30% incoming contamination)
                InvokeMethod(contam, "SetPactContaminationModifiers", 1.30f, 1.20f);
                InvokeMethod(contam, "ApplyMinorContaminationHit", 0.10f);
                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0.13f).Within(0.005f));

                // ResetForNewRun must reset pact multipliers cleanly back to 1.0
                InvokeMethod(contam, "ResetForNewRun");
                InvokeMethod(contam, "ApplyMinorContaminationHit", 0.10f);
                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0.10f).Within(0.005f));

                // AridPane (+35% wetness evaporation rate)
                float baseDecay = (float)GetProp(wetness, "DecayRate");
                InvokeMethod(wetness, "SetPactEvaporationMultiplier", 1.35f);
                Assert.That((float)GetProp(wetness, "DecayRate"), Is.EqualTo(baseDecay * 1.35f).Within(0.001f));

                // Loop + HyperStorm Mini-Boss speed scaling
                InvokeMethod(hunter, "SetLoopAndPactSpeedMultiplier", 1.32f);
                Assert.That((float)GetProp(hunter, "LoopPactSpeedMultiplier"), Is.EqualTo(1.32f).Within(0.005f));
                InvokeMethod(hunter, "ResetHunter");
                Assert.That((float)GetProp(hunter, "LoopPactSpeedMultiplier"), Is.EqualTo(1.0f).Within(0.005f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static object GetFieldVal(object target, string name)
        {
            FieldInfo f = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, $"Field {name} missing on {target.GetType().Name}");
            return f.GetValue(target);
        }

        private static object GetProp(object target, string name)
        {
            PropertyInfo p = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            Assert.That(p, Is.Not.Null, $"Property {name} missing on {target.GetType().Name}");
            return p.GetValue(target);
        }

        private static object InvokeMethod(object target, string name, params object[] args)
        {
            MethodInfo m = target.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, $"Method {name} missing on {target.GetType().Name}");
            return m.Invoke(target, args);
        }
    }
}
