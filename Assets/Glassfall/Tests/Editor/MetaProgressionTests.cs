using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class MetaProgressionTests
    {
        private const string RulesTypeName =
            "Glassfall.Gameplay.Meta.MetaSkillTreeRules, Assembly-CSharp";
        private const string ProfileTypeName =
            "Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp";
        private const string NodeIdTypeName =
            "Glassfall.Gameplay.Meta.MetaSkillNodeId, Assembly-CSharp";
        private const string StoreTypeName =
            "Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp";

        [Test]
        public void XpCurveAdvancesLevelsAndHardCapsAtLevel30With29SkillPoints()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);

            MethodInfo xpReq = rules.GetMethod("GetXpRequiredForLevel", BindingFlags.Public | BindingFlags.Static);
            Assert.That((int)xpReq.Invoke(null, new object[] { 1 }), Is.EqualTo(100));
            Assert.That((int)xpReq.Invoke(null, new object[] { 2 }), Is.EqualTo(165));
            Assert.That((int)xpReq.Invoke(null, new object[] { 3 }), Is.EqualTo(230));

            Array allSpecs = (Array)rules.GetMethod("GetAllNodeSpecs", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            Assert.That(allSpecs.Length, Is.EqualTo(12));

            int sumMaxRanks = 0;
            for (int i = 0; i < allSpecs.Length; i++)
                sumMaxRanks += (int)GetProp(allSpecs.GetValue(i), "MaxRank");
            Assert.That(sumMaxRanks, Is.EqualTo(29), "12 Phase 1 nodes must sum to 29 total skill points");

            object profile = Activator.CreateInstance(profileType);
            Type store = Type.GetType(StoreTypeName, true);
            try
            {
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { profile });

                MethodInfo awardXp = store.GetMethod("AwardXp", BindingFlags.Public | BindingFlags.Static);
                awardXp.Invoke(null, new object[] { 999999, false });

                Assert.That((int)GetProp(profile, "Level"), Is.EqualTo(30));
                Assert.That((int)GetProp(profile, "TotalSkillPoints"), Is.EqualTo(29));
                Assert.That((int)GetProp(profile, "AvailableSkillPoints"), Is.EqualTo(29));

                // Max every single node across all 3 branches -> 0 leftover points!
                MethodInfo invest = rules.GetMethod("TryInvestPoint", BindingFlags.Public | BindingFlags.Static);
                Array nodeValues = Enum.GetValues(nodeIdType);
                for (int round = 0; round < 3; round++)
                {
                    foreach (object node in nodeValues)
                        invest.Invoke(null, new object[] { profile, node });
                }

                Assert.That((int)GetProp(profile, "SpentSkillPoints"), Is.EqualTo(29));
                Assert.That((int)GetProp(profile, "AvailableSkillPoints"), Is.EqualTo(0));
            }
            finally
            {
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            }
        }

        [Test]
        public void PrerequisitesBlockHigherTiersUntilPreviousTierHasAtLeastOneRank()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);

            object profile = Activator.CreateInstance(profileType);
            SetFieldOrProp(profile, "TotalXp", 5000);
            InvokeStatic(rules, "SyncLevelFromTotalXp", profile);

            object t1 = Enum.Parse(nodeIdType, "StartingMass");
            object t2 = Enum.Parse(nodeIdType, "SurfaceSpeed");
            object t3 = Enum.Parse(nodeIdType, "PurifiedMembrane");
            object t4 = Enum.Parse(nodeIdType, "AvalancheStart");

            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t2), Is.False, "T2 requires T1 >= 1");
            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t4), Is.False, "T4 requires T3 >= 1");

            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t1), Is.True);
            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t2), Is.True);
            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t3), Is.True);
            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t4), Is.True);
            // Capstone max rank is 1 -> second invest must fail
            Assert.That((bool)InvokeStatic(rules, "TryInvestPoint", profile, t4), Is.False);
        }

        [Test]
        public void RespecRefundsAllSpentPointsCleanly()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);

            object profile = Activator.CreateInstance(profileType);
            SetFieldOrProp(profile, "TotalXp", 2000);
            InvokeStatic(rules, "SyncLevelFromTotalXp", profile);

            int totalBefore = (int)GetProp(profile, "TotalSkillPoints");
            Assert.That(totalBefore, Is.GreaterThanOrEqualTo(5));

            InvokeStatic(rules, "TryInvestPoint", profile, Enum.Parse(nodeIdType, "StartingMass"));
            InvokeStatic(rules, "TryInvestPoint", profile, Enum.Parse(nodeIdType, "KeenLink"));
            InvokeStatic(rules, "TryInvestPoint", profile, Enum.Parse(nodeIdType, "WisdomDew"));
            Assert.That((int)GetProp(profile, "SpentSkillPoints"), Is.EqualTo(3));

            InvokeStatic(rules, "RespecAll", profile);
            Assert.That((int)GetProp(profile, "SpentSkillPoints"), Is.EqualTo(0));
            Assert.That((int)GetProp(profile, "AvailableSkillPoints"), Is.EqualTo(totalBefore));
        }

        [Test]
        public void EvaluateModifiersMatchesExactSpecValuesAtMaxRanks()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);

            object profile = Activator.CreateInstance(profileType);
            SetFieldOrProp(profile, "TotalXp", 999999);
            InvokeStatic(rules, "SyncLevelFromTotalXp", profile);

            Array nodeValues = Enum.GetValues(nodeIdType);
            for (int r = 0; r < 3; r++)
            {
                foreach (object n in nodeValues)
                    InvokeStatic(rules, "TryInvestPoint", profile, n);
            }

            object mods = InvokeStatic(rules, "EvaluateModifiers", profile);
            Assert.That((float)GetProp(mods, "StartingMassBonus"), Is.EqualTo(4.5f).Within(0.001f));
            Assert.That((float)GetProp(mods, "MoveSpeedMultiplier"), Is.EqualTo(1.15f).Within(0.001f));
            Assert.That((float)GetProp(mods, "ContaminationDamageMultiplier"), Is.EqualTo(0.82f).Within(0.001f));
            Assert.That((float)GetProp(mods, "WorldStartAvalancheCharge01"), Is.EqualTo(0.60f).Within(0.001f));
            Assert.That((float)GetProp(mods, "AvalancheDurationBonusSeconds"), Is.EqualTo(0.75f).Within(0.001f));
            Assert.That((float)GetProp(mods, "LinkDamageMultiplier"), Is.EqualTo(1.18f).Within(0.001f));
            Assert.That((float)GetProp(mods, "SplitCostMultiplier"), Is.EqualTo(0.70f).Within(0.001f));
            Assert.That((float)GetProp(mods, "BossCoreCritAndStaggerMultiplier"), Is.EqualTo(1.24f).Within(0.001f));
            Assert.That((float)GetProp(mods, "SnapMergeDamageMultiplier"), Is.EqualTo(1.30f).Within(0.001f));
            Assert.That((float)GetProp(mods, "SnapMergeRadiusMultiplier"), Is.EqualTo(1.25f).Within(0.001f));
            Assert.That((float)GetProp(mods, "XpGainMultiplier"), Is.EqualTo(1.36f).Within(0.001f));
            Assert.That((float)GetProp(mods, "MergedAttractionAndCollectionMultiplier"), Is.EqualTo(1.30f).Within(0.001f));
            Assert.That((int)GetProp(mods, "RewardRerollCharges"), Is.EqualTo(2));
            Assert.That((bool)GetProp(mods, "GrantStarterPassiveReward"), Is.True);
        }

        [Test]
        public void CorruptedOrPartialJsonFallsBackToFreshLevel1Profile()
        {
            Type store = Type.GetType(StoreTypeName, true);
            MethodInfo parse = store.GetMethod("DeserializeOrDefault", BindingFlags.Public | BindingFlags.Static);
            Assert.That(parse, Is.Not.Null);

            object bad = parse.Invoke(null, new object[] { "{not valid json!!!" });
            Assert.That((int)GetProp(bad, "Level"), Is.EqualTo(1));
            Assert.That((int)GetProp(bad, "TotalXp"), Is.EqualTo(0));
            Assert.That(((int[])GetFieldOrProp(bad, "NodeRanks")).Length, Is.EqualTo(12));

            object partial = parse.Invoke(null, new object[] { "{\"Version\":1,\"TotalXp\":120,\"NodeRanks\":[2]}" });
            Assert.That((int)GetProp(partial, "Level"), Is.EqualTo(2));
            Assert.That(((int[])GetFieldOrProp(partial, "NodeRanks")).Length, Is.EqualTo(12));
        }

        [Test]
        public void ConstellationTexturesAndAllTwelveWaterIconsGenerateCleanly()
        {
            Type texType = Type.GetType("Glassfall.Presentation.MetaSkillTreeTextures, Assembly-CSharp", true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);

            string[] props = { "NodeRing", "NodeFill", "KeystoneFrame", "OriginMandala", "Conduit", "SoftGlow", "DropletBead" };
            for (int i = 0; i < props.Length; i++)
            {
                Texture2D tex = (Texture2D)texType.GetProperty(props[i], BindingFlags.Public | BindingFlags.Static).GetValue(null);
                Assert.That(tex, Is.Not.Null, props[i]);
                Assert.That(tex.width, Is.GreaterThanOrEqualTo(48));
            }

            MethodInfo getIcon = texType.GetMethod("GetNodeIcon", BindingFlags.Public | BindingFlags.Static);
            Assert.That(getIcon, Is.Not.Null);
            foreach (object id in Enum.GetValues(nodeIdType))
            {
                Texture2D icon = (Texture2D)getIcon.Invoke(null, new object[] { id });
                Assert.That(icon, Is.Not.Null, $"Icon missing for {id}");
                Assert.That(icon.width, Is.EqualTo(64));
                Assert.That(icon.height, Is.EqualTo(64));
            }
        }

        private static object InvokeStatic(Type type, string name, params object[] args)
        {
            MethodInfo m = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            Assert.That(m, Is.Not.Null, name);
            return m.Invoke(null, args);
        }

        private static object GetProp(object obj, string name)
        {
            return GetFieldOrProp(obj, name);
        }

        private static object GetFieldOrProp(object obj, string name)
        {
            PropertyInfo p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) return p.GetValue(obj);
            FieldInfo f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, name);
            return f.GetValue(obj);
        }

        private static void SetFieldOrProp(object obj, string name, object value)
        {
            PropertyInfo p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(obj, value); return; }
            FieldInfo f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, name);
            f.SetValue(obj, value);
        }
    }
}
