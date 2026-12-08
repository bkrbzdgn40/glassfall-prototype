using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    /// <summary>
    /// Phase 1: 3 standalone worlds, 6-stage campaign, droplet-birth intro, Symbolic Keys & lore.
    /// Reflection only (Glassfall.EditorTests does not reference Assembly-CSharp).
    /// </summary>
    public sealed class WorldCampaignAndIntroCinematicTests
    {
        private const string RulesTypeName = "Glassfall.Gameplay.Meta.WorldCampaignRules, Assembly-CSharp";
        private const string WorldEnumName = "Glassfall.Gameplay.Meta.WorldCampaignId, Assembly-CSharp";
        private const string KeyEnumName = "Glassfall.Gameplay.Meta.SymbolicKeyId, Assembly-CSharp";
        private const string StoreTypeName = "Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp";
        private const string ProfileTypeName = "Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp";
        private const string TimelineTypeName = "Glassfall.Gameplay.Run.WorldIntroCinematicTimeline, Assembly-CSharp";
        private const string SessionTypeName = "Glassfall.Gameplay.Run.WorldCampaignSession, Assembly-CSharp";
        private const string RunCtrlTypeName = "Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp";
        private const string WaveRulesTypeName = "Glassfall.Gameplay.Combat.WaveEncounterRules, Assembly-CSharp";
        private const string RewardCtrlTypeName = "Glassfall.Gameplay.Rewards.MidRunRewardController, Assembly-CSharp";
        private const string RewardEnumName = "Glassfall.Gameplay.Rewards.MidRunReward, Assembly-CSharp";
        private const string KeyDirectorTypeName = "Glassfall.Presentation.SymbolicKeyDropDirector, Assembly-CSharp";
        private const string IntroDirectorTypeName = "Glassfall.Presentation.WorldIntroCinematicDirector, Assembly-CSharp";

        private static Type Rules => Type.GetType(RulesTypeName, true);
        private static object World(string name) => Enum.Parse(Type.GetType(WorldEnumName, true), name);
        private static object Key(string name) => Enum.Parse(Type.GetType(KeyEnumName, true), name);

        [Test]
        public void WorldCampaignRules_ThreeWorlds_HaveTurkishLoreAndKeyChain()
        {
            Assert.That((int)Rules.GetField("WorldCount").GetValue(null), Is.EqualTo(3));
            Assert.That((int)Rules.GetField("StageCount").GetValue(null), Is.EqualTo(6));

            object w0 = StaticCall(Rules, "GetSpec", World("MistyWindow"));
            object w1 = StaticCall(Rules, "GetSpec", World("NeonPane"));
            object w2 = StaticCall(Rules, "GetSpec", World("StormSpire"));

            Assert.That(GetProp(w0, "LegacyWorldId"), Is.EqualTo("FOGGED_WINDOW"));
            Assert.That(GetProp(w1, "LegacyWorldId"), Is.EqualTo("NEON_WINDOW"));
            Assert.That(GetProp(w2, "LegacyWorldId"), Is.EqualTo("STORM_WINDOW"));

            Assert.That(GetProp(w0, "RequiredKeyToUnlock").ToString(), Is.EqualTo("None"));
            Assert.That(GetProp(w1, "RequiredKeyToUnlock").ToString(), Is.EqualTo("FirstRainCore"));
            Assert.That(GetProp(w2, "RequiredKeyToUnlock").ToString(), Is.EqualTo("ShatteredNeonPrism"));
            Assert.That(GetProp(w0, "DroppedSymbolicKey").ToString(), Is.EqualTo("FirstRainCore"));
            Assert.That(GetProp(w2, "DroppedSymbolicKey").ToString(), Is.EqualTo("SpireLightningSeal"));

            foreach (object spec in new[] { w0, w1, w2 })
            {
                foreach (string field in new[] { "DisplayNameTr", "KeyDisplayNameTr", "KeyLoreSnippetTr", "IntroWhisperTr", "WorldDescriptionTr", "GlassMemoryTitleTr", "GlassMemoryBodyTr", "KeySymbolGlyph" })
                    Assert.That((string)GetProp(spec, field), Is.Not.Null.And.Not.Empty, field);
            }

            Assert.That((string)GetProp(w0, "IntroTitleTr"), Does.StartWith("DÜNYA 1 · "));
            Assert.That((string)GetProp(w2, "NumberedTitleTr"), Does.StartWith("3. DÜNYA · "));
        }

        [Test]
        public void WorldCampaignRules_KeyMaskUnlocksWorldsInOrder()
        {
            Assert.That((bool)StaticCall(Rules, "IsWorldUnlocked", 0, World("MistyWindow")), Is.True);
            Assert.That((bool)StaticCall(Rules, "IsWorldUnlocked", 0, World("NeonPane")), Is.False);
            int firstBit = (int)StaticCall(Rules, "GetKeyMaskBit", Key("FirstRainCore"));
            int prismBit = (int)StaticCall(Rules, "GetKeyMaskBit", Key("ShatteredNeonPrism"));
            Assert.That(firstBit, Is.EqualTo(1));
            Assert.That(prismBit, Is.EqualTo(2));
            Assert.That((int)StaticCall(Rules, "GetKeyMaskBit", Key("None")), Is.EqualTo(0));
            Assert.That((bool)StaticCall(Rules, "IsWorldUnlocked", firstBit, World("NeonPane")), Is.True);
            Assert.That((bool)StaticCall(Rules, "IsWorldUnlocked", firstBit, World("StormSpire")), Is.False);
            Assert.That((bool)StaticCall(Rules, "IsWorldUnlocked", firstBit | prismBit, World("StormSpire")), Is.True);

            string hint = (string)StaticCall(Rules, "GetLockedHintTr", World("NeonPane"));
            Assert.That(hint, Does.StartWith("KİLİTLİ"));
        }

        [Test]
        public void WorldCampaignRules_StageKindsAndGuarantees()
        {
            string[] expected = { "WaveOnly", "WaveOnly", "VanguardMiniBoss", "WaveOnly", "EliteMiniBoss", "WorldBoss" };
            for (int stage = 1; stage <= 6; stage++)
                Assert.That(StaticCall(Rules, "GetStageKind", stage).ToString(), Is.EqualTo(expected[stage - 1]), $"Stage {stage}");

            Assert.That((bool)StaticCall(Rules, "ShouldGuaranteeSecondRelic", 3, 1), Is.True);
            Assert.That((bool)StaticCall(Rules, "ShouldGuaranteeSecondRelic", 3, 2), Is.False);
            Assert.That((bool)StaticCall(Rules, "ShouldGuaranteeSecondRelic", 2, 0), Is.False);
            Assert.That((bool)StaticCall(Rules, "ShouldGuaranteeSynergyCard", 4), Is.True);
            Assert.That((bool)StaticCall(Rules, "ShouldGuaranteeSynergyCard", 3), Is.False);
            Assert.That((bool)StaticCall(Rules, "SkipsRoomChoiceAfterStage", 5), Is.True);
            Assert.That((bool)StaticCall(Rules, "SkipsRoomChoiceAfterStage", 4), Is.False);

            Assert.That((bool)StaticCall(Rules, "UseDualMutationsForElite", 0, 1, false), Is.False);
            Assert.That((bool)StaticCall(Rules, "UseDualMutationsForElite", 1, 1, false), Is.True);
            Assert.That((bool)StaticCall(Rules, "UseDualMutationsForElite", 0, 2, false), Is.True);
            Assert.That((bool)StaticCall(Rules, "UseDualMutationsForElite", 0, 1, true), Is.True);
        }

        [Test]
        public void MetaProfile_LegacyJsonMigratesBossesIntoKeys_AndLockedSelectionResets()
        {
            Type store = Type.GetType(StoreTypeName, true);
            string legacyJson = "{\"Version\":1,\"TotalXp\":120,\"Level\":1,\"BossesDefeatedMask\":1,\"SelectedWorldIndex\":2}";
            object parsed = store.GetMethod("DeserializeOrDefault", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { legacyJson });
            Assert.That((int)GetField(parsed, "SymbolicKeysMask") & 1, Is.EqualTo(1), "World 1 boss kill must migrate into First Rain Core");
            Assert.That((int)GetField(parsed, "SelectedWorldIndex"), Is.EqualTo(0), "Locked World 3 selection must fall back to World 1");

            object empty = store.GetMethod("DeserializeOrDefault", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { "{\"Version\":1}" });
            Assert.That((int)GetField(empty, "SymbolicKeysMask"), Is.EqualTo(0));
        }

        [Test]
        public void MetaProgressionStore_GrantSymbolicKey_IsIdempotentAndUnlocksSelection()
        {
            Type store = Type.GetType(StoreTypeName, true);
            try
            {
                SetTestProfile(store);
                Assert.That((bool)StaticCall(store, "TrySelectWorld", World("NeonPane")), Is.False);
                Assert.That((bool)StaticCall(store, "GrantSymbolicKey", Key("FirstRainCore")), Is.True);
                Assert.That((bool)StaticCall(store, "GrantSymbolicKey", Key("FirstRainCore")), Is.False, "Second grant must be a no-op");
                Assert.That((bool)StaticCall(store, "HasSymbolicKey", Key("FirstRainCore")), Is.True);
                Assert.That((bool)StaticCall(store, "TrySelectWorld", World("NeonPane")), Is.True);
                Assert.That(store.GetProperty("SelectedWorld").GetValue(null).ToString(), Is.EqualTo("NeonPane"));
            }
            finally
            {
                StaticCall(store, "ClearTestOverride");
            }
        }

        [Test]
        public void SymbolicKeyCeremony_FirstGrantUnlocksNextWorld_RepeatGivesResonanceXp()
        {
            Type store = Type.GetType(StoreTypeName, true);
            Type director = Type.GetType(KeyDirectorTypeName, true);
            try
            {
                object profile = SetTestProfile(store);
                object spec0 = StaticCall(Rules, "GetSpec", World("MistyWindow"));

                object first = StaticCall(director, "ResolveCeremonyOutcome", spec0, false);
                Assert.That((bool)GetProp(first, "NewlyGranted"), Is.True);
                Assert.That((bool)GetProp(first, "UnlockedNewWorld"), Is.True);
                Assert.That(GetProp(first, "UnlockedWorld").ToString(), Is.EqualTo("NeonPane"));

                object repeat = StaticCall(director, "ResolveCeremonyOutcome", spec0, true);
                Assert.That((bool)GetProp(repeat, "NewlyGranted"), Is.False);
                Assert.That((bool)GetProp(repeat, "UnlockedNewWorld"), Is.False);
                Assert.That((int)GetProp(repeat, "BonusXp"), Is.EqualTo(150));

                // EditMode/batch: BeginCeremony resolves instantly and never stays active.
                object outcome = StaticCall(director, "BeginCeremony", null, spec0, Vector2.zero, false, null);
                Assert.That((bool)GetProp(outcome, "UnlockedNewWorld"), Is.True);
                Assert.That((bool)director.GetProperty("IsCeremonyActive").GetValue(null), Is.False);
                Assert.That((bool)StaticCall(store, "HasSymbolicKey", Key("FirstRainCore")), Is.True);

                int xpBefore = (int)GetField(profile, "TotalXp");
                StaticCall(director, "BeginCeremony", null, spec0, Vector2.zero, true, null);
                Assert.That((int)GetField(profile, "TotalXp"), Is.GreaterThan(xpBefore), "Repeat kill must award resonance XP");

                object spec2 = StaticCall(Rules, "GetSpec", World("StormSpire"));
                object last = StaticCall(director, "ResolveCeremonyOutcome", spec2, false);
                Assert.That((bool)GetProp(last, "NewlyGranted"), Is.True);
                Assert.That((bool)GetProp(last, "UnlockedNewWorld"), Is.False, "World 3 key unlocks no further world");
            }
            finally
            {
                StaticCall(store, "ClearTestOverride");
            }
        }

        [Test]
        public void IntroTimeline_StageBoundariesAndSkip()
        {
            Type t = Type.GetType(TimelineTypeName, true);
            Assert.That((float)t.GetField("TotalDuration").GetValue(null), Is.EqualTo(4.40f).Within(0.0001f));
            Assert.That(EvalStage(t, 0.1f), Is.EqualTo("DarkGlassHold"));
            Assert.That(EvalStage(t, 1.0f), Is.EqualTo("SeedSlideDown"));
            Assert.That(EvalStage(t, 2.5f), Is.EqualTo("AwakeningPulse"));
            Assert.That(EvalStage(t, 3.5f), Is.EqualTo("DropletManifest"));
            Assert.That(EvalStage(t, 4.2f), Is.EqualTo("ControlHandoff"));
            Assert.That(EvalStage(t, 4.5f), Is.EqualTo("Complete"));

            float skip = (float)StaticCall(t, "GetSkipTargetElapsed");
            Assert.That(EvalStage(t, skip), Is.EqualTo("Complete"));
            Assert.That((bool)StaticCall(t, "IsPlayerInputLocked", 1.0f), Is.True);
            Assert.That((bool)StaticCall(t, "IsPlayerInputLocked", skip), Is.False);
        }

        [Test]
        public void IntroTimeline_SeedSlidesToSpawnAndDropletManifestsToFullScale()
        {
            Type t = Type.GetType(TimelineTypeName, true);
            Vector2 spawn = new Vector2(2f, -1f);
            Vector2 start = (Vector2)StaticCall(t, "EvaluateSeedPosition", spawn, 0f);
            Vector2 end = (Vector2)StaticCall(t, "EvaluateSeedPosition", spawn, 2.05f);
            Assert.That(start.y - spawn.y, Is.EqualTo(5.2f).Within(0.05f), "Seed starts high above spawn");
            Assert.That(Vector2.Distance(end, spawn), Is.LessThan(0.02f), "Seed stops exactly at spawn");

            Assert.That((float)StaticCall(t, "EvaluatePlayerDropletScale", 1.0f), Is.EqualTo(0f));
            float mid = (float)StaticCall(t, "EvaluatePlayerDropletScale", 3.5f);
            Assert.That(mid, Is.InRange(0.28f, 1.12f));
            Assert.That((float)StaticCall(t, "EvaluatePlayerDropletScale", 3.95f), Is.EqualTo(1f).Within(0.0001f));
            Assert.That((float)StaticCall(t, "EvaluatePlayerDropletScale", 4.4f), Is.EqualTo(1f).Within(0.0001f));

            for (float e = 0f; e <= 4.5f; e += 0.05f)
            {
                float s = (float)StaticCall(t, "EvaluatePlayerDropletScale", e);
                Assert.That(float.IsNaN(s), Is.False);
                Assert.That((float)StaticCall(t, "EvaluateOverlayAlpha", e), Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void IntroTimeline_SideBarsCloseDuringFall_CameraPansTopToBottom_ThenReopen()
        {
            Type t = Type.GetType(TimelineTypeName, true);
            Assert.That((float)StaticCall(t, "EvaluateSideBarClosure01", 0f), Is.EqualTo(0f));
            Assert.That((float)StaticCall(t, "EvaluateSideBarClosure01", 1.5f), Is.EqualTo(1f).Within(0.0001f), "Bars fully narrowed while the seed falls");
            Assert.That((float)StaticCall(t, "EvaluateSideBarClosure01", 3.6f), Is.InRange(0.01f, 0.99f), "Bars widen during manifest");
            Assert.That((float)StaticCall(t, "EvaluateSideBarClosure01", 4.4f), Is.EqualTo(0f), "Bars fully open at handoff");

            Vector2 spawn = new Vector2(3f, -2f);
            float prevY = float.MaxValue;
            for (float e = 0f; e <= 2.05f; e += 0.05f)
            {
                Vector2 focus = (Vector2)StaticCall(t, "EvaluateCameraFocus", spawn, e);
                Assert.That(focus.x, Is.EqualTo(spawn.x).Within(0.0001f), "Pan is purely vertical");
                Assert.That(focus.y, Is.LessThanOrEqualTo(prevY + 0.0001f), "Camera only moves downward");
                prevY = focus.y;
            }

            Vector2 start = (Vector2)StaticCall(t, "EvaluateCameraFocus", spawn, 0f);
            Vector2 rest = (Vector2)StaticCall(t, "EvaluateCameraFocus", spawn, 3f);
            Assert.That(start.y - spawn.y, Is.GreaterThan(5f));
            Assert.That(Vector2.Distance(rest, spawn), Is.LessThan(0.001f));
            Assert.That((float)StaticCall(t, "EvaluateCameraZoom", 1f), Is.LessThan(1f));
            Assert.That((float)StaticCall(t, "EvaluateCameraZoom", 4.4f), Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void IntroDirector_IsInactiveAndIgnoresRequestsOutsidePlayMode()
        {
            Type director = Type.GetType(IntroDirectorTypeName, true);
            StaticCall(director, "RequestIntro", null, World("MistyWindow"));
            Assert.That((bool)director.GetProperty("IsIntroActive").GetValue(null), Is.False,
                "EditMode/batch must never block on the intro");
        }

        [Test]
        public void WorldCampaignSession_PendingLaunchIsConsumedOnce()
        {
            Type session = Type.GetType(SessionTypeName, true);
            try
            {
                StaticCall(session, "RequestLaunch", World("StormSpire"));
                Assert.That((bool)session.GetProperty("HasPendingLaunch").GetValue(null), Is.True);
                object[] args = { null };
                Assert.That((bool)session.GetMethod("TryConsumePendingLaunch").Invoke(null, args), Is.True);
                Assert.That(args[0].ToString(), Is.EqualTo("StormSpire"));
                Assert.That((bool)session.GetMethod("TryConsumePendingLaunch").Invoke(null, args), Is.False);
            }
            finally
            {
                StaticCall(session, "ClearPendingLaunch");
            }
        }

        [Test]
        public void WaveRules_WorldStageProfilesScaleByStageAndWorld()
        {
            Type rules = Type.GetType(WaveRulesTypeName, true);
            for (int w = 0; w < 3; w++)
            {
                object s1 = StaticCall(rules, "GetProfileForWorldStage", w, 1);
                object s4 = StaticCall(rules, "GetProfileForWorldStage", w, 4);
                int k1 = (int)GetProp(s1, "KillTarget");
                int k4 = (int)GetProp(s4, "KillTarget");
                Assert.That(k1, Is.InRange(12, 16), $"W{w} stage 1 kills");
                Assert.That(k4, Is.InRange(20, 28), $"W{w} stage 4 kills");
                Assert.That(k4, Is.GreaterThan(k1));
                Assert.That((float)GetProp(s1, "MaxDurationSeconds"), Is.InRange(45f, 50f));
                Assert.That((float)GetProp(s4, "MaxDurationSeconds"), Is.InRange(65f, 70f));
            }

            int w0 = (int)GetProp(StaticCall(rules, "GetProfileForWorldStage", 0, 2), "KillTarget");
            int w2 = (int)GetProp(StaticCall(rules, "GetProfileForWorldStage", 2, 2), "KillTarget");
            Assert.That(w2, Is.GreaterThanOrEqualTo(w0), "Later worlds are never easier");
        }

        [Test]
        public void MidRunReward_InjectGuaranteedChoice_ReplacesLastOnlyWhenMissing()
        {
            Type ctrl = Type.GetType(RewardCtrlTypeName, true);
            Type rewardEnum = Type.GetType(RewardEnumName, true);
            Array choices = Array.CreateInstance(rewardEnum, 3);
            choices.SetValue(Enum.Parse(rewardEnum, "EfficientDivision"), 0);
            choices.SetValue(Enum.Parse(rewardEnum, "AbsorbentCore"), 1);
            choices.SetValue(Enum.Parse(rewardEnum, "StableLink"), 2);

            Array injected = (Array)StaticCall(ctrl, "InjectGuaranteedChoice", choices, Enum.Parse(rewardEnum, "ConductiveResidue"));
            Assert.That(injected.Length, Is.EqualTo(3));
            Assert.That(injected.GetValue(2).ToString(), Is.EqualTo("ConductiveResidue"));
            Assert.That(injected.GetValue(0).ToString(), Is.EqualTo("EfficientDivision"));

            Array unchanged = (Array)StaticCall(ctrl, "InjectGuaranteedChoice", choices, Enum.Parse(rewardEnum, "AbsorbentCore"));
            Assert.That(unchanged.GetValue(2).ToString(), Is.EqualTo("StableLink"), "Already offered reward must not duplicate");
        }

        [Test]
        public void MicroRunController_StandaloneWorld_HasSixStagesAndRoutesToWorldPresentation()
        {
            Type runType = Type.GetType(RunCtrlTypeName, true);
            string[] legacyIds = { "FOGGED_WINDOW", "NEON_WINDOW", "STORM_WINDOW" };
            for (int w = 0; w < 3; w++)
            {
                GameObject root = new GameObject("StandaloneWorldRunTest");
                try
                {
                    Component run = root.AddComponent(runType);
                    object world = Enum.ToObject(Type.GetType(WorldEnumName, true), w);
                    Assert.That((bool)InvokeInstance(run, "ConfigureStandaloneWorldCampaign", world), Is.True);

                    Assert.That((bool)GetProp(run, "IsStandaloneWorldCampaign"), Is.True);
                    Assert.That((int)GetProp(run, "EncounterCount"), Is.EqualTo(6));
                    Assert.That((int)GetProp(run, "CurrentWorldSegmentIndex"), Is.EqualTo(w));
                    Assert.That((string)GetProp(run, "CurrentWorldId"), Is.EqualTo(legacyIds[w]));
                    Assert.That((int)GetProp(run, "CurrentWorldIndex"), Is.EqualTo(w));
                    Assert.That(GetProp(run, "StandaloneWorld").ToString(), Is.EqualTo(world.ToString()));
                    Assert.That((bool)GetProp(run, "IsHoldingWorldCompletion"), Is.False);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void MicroRunController_StandaloneProgress_AdvancesThroughSixStagesAndLoop2()
        {
            Type runType = Type.GetType(RunCtrlTypeName, true);
            GameObject root = new GameObject("StandaloneProgressTest");
            try
            {
                Component run = root.AddComponent(runType);
                Assert.That((bool)InvokeInstance(run, "ConfigureStandaloneWorldCampaign", World("NeonPane")), Is.True);
                object progress = runType.GetField("_progress", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(run);
                Assert.That((int)GetProp(progress, "EncounterCount"), Is.EqualTo(6));

                InvokeInstance(progress, "SelectBuild");
                InvokeInstance(progress, "CompletePreparation");
                InvokeInstance(progress, "CompleteResonance");
                for (int stage = 1; stage <= 6; stage++)
                {
                    Assert.That((int)GetProp(progress, "CurrentEncounter"), Is.EqualTo(stage));
                    Assert.That(GetProp(run, "CurrentStageKind").ToString(),
                        Is.EqualTo(StaticCall(Rules, "GetStageKind", stage).ToString()), $"Stage {stage}");
                    InvokeInstance(progress, "DefeatEncounter");
                    if (stage < 6)
                    {
                        InvokeInstance(progress, "CompleteRewardChoice");
                        InvokeInstance(progress, "CompleteRecovery");
                        InvokeInstance(progress, "FinishIntermission");
                    }
                }

                Assert.That(GetProp(progress, "Phase").ToString(), Is.EqualTo("Complete"));
                Assert.That((bool)InvokeInstance(progress, "BeginNextEndlessLoop"), Is.True);
                Assert.That((int)GetProp(progress, "LoopIndex"), Is.EqualTo(2));
                Assert.That((int)GetProp(progress, "CurrentEncounter"), Is.EqualTo(1));

                // Re-configuring mid-run must be refused (legacy path stays untouched).
                Assert.That((bool)InvokeInstance(run, "ConfigureStandaloneWorldCampaign", World("MistyWindow")), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static object SetTestProfile(Type store)
        {
            object profile = Activator.CreateInstance(Type.GetType(ProfileTypeName, true));
            store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static).Invoke(null, new[] { profile });
            return profile;
        }

        private static string EvalStage(Type timeline, float elapsed)
        {
            object[] args = { elapsed, 0f };
            return timeline.GetMethod("EvaluateStage", BindingFlags.Public | BindingFlags.Static).Invoke(null, args).ToString();
        }

        private static object StaticCall(Type type, string name, params object[] args)
        {
            MethodInfo m = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            Assert.That(m, Is.Not.Null, $"Static method {name} missing on {type.Name}");
            return m.Invoke(null, args);
        }

        private static object InvokeInstance(object target, string name, params object[] args)
        {
            MethodInfo m = target.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, $"Method {name} missing on {target.GetType().Name}");
            return m.Invoke(target, args);
        }

        private static object GetProp(object target, string name)
        {
            PropertyInfo p = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, $"Property {name} missing on {target.GetType().Name}");
            return p.GetValue(target);
        }

        private static object GetField(object target, string name)
        {
            FieldInfo f = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, $"Field {name} missing on {target.GetType().Name}");
            return f.GetValue(target);
        }
    }
}
