using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class LiquidFormTests
    {
        private const string FormIdTypeName = "Glassfall.Gameplay.Meta.LiquidFormId, Assembly-CSharp";
        private const string FormRulesTypeName = "Glassfall.Gameplay.Meta.LiquidFormRules, Assembly-CSharp";
        private const string StoreTypeName = "Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp";
        private const string ProfileTypeName = "Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp";
        private const string SkillRulesTypeName = "Glassfall.Gameplay.Meta.MetaSkillTreeRules, Assembly-CSharp";

        [Test]
        public void AllFiveLiquidFormsExistWithDistinctModifiersAndDualUnlockPaths()
        {
            Type formIdType = Type.GetType(FormIdTypeName, true);
            Type rules = Type.GetType(FormRulesTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type skillRules = Type.GetType(SkillRulesTypeName, true);

            Array specs = (Array)InvokeStatic(rules, "GetAllSpecs");
            Assert.That(specs.Length, Is.EqualTo(5));

            object fresh = Activator.CreateInstance(profileType);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "PureWater")), Is.True);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "Mercury")), Is.False);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "NeonInk")), Is.False);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "CryoCrystal")), Is.False);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "StormPlasma")), Is.False);

            // Boss path: defeating World 1 unlocks Mercury; World 1+2 unlocks NeonInk + CryoCrystal; World 3 unlocks StormPlasma
            profileType.GetField("BossesDefeatedMask").SetValue(fresh, 1 << 0);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "Mercury")), Is.True);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "CryoCrystal")), Is.False);

            profileType.GetField("BossesDefeatedMask").SetValue(fresh, (1 << 0) | (1 << 1));
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "NeonInk")), Is.True);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "CryoCrystal")), Is.True);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "StormPlasma")), Is.False);

            profileType.GetField("BossesDefeatedMask").SetValue(fresh, 1 << 2);
            Assert.That((bool)InvokeStatic(rules, "IsUnlocked", fresh, Enum.Parse(formIdType, "StormPlasma")), Is.True);

            // Level path (with 0 bosses defeated): Level 3 / 6 / 9 / 12 unlock all 4 forms
            object leveled = Activator.CreateInstance(profileType);
            int xpForL12 = (int)InvokeStatic(skillRules, "GetTotalXpForLevel", 12);
            profileType.GetField("TotalXp").SetValue(leveled, xpForL12);
            InvokeStatic(skillRules, "SyncLevelFromTotalXp", leveled);
            foreach (object id in Enum.GetValues(formIdType))
                Assert.That((bool)InvokeStatic(rules, "IsUnlocked", leveled, id), Is.True, $"Level 12 must unlock {id}");

            // Exact balance modifiers
            object mercury = InvokeStatic(rules, "EvaluateModifiers", Enum.Parse(formIdType, "Mercury"));
            Assert.That((float)GetProp(mercury, "StartingMassBonus"), Is.EqualTo(2.5f).Within(0.001f));
            Assert.That((float)GetProp(mercury, "MoveSpeedMultiplier"), Is.EqualTo(0.92f).Within(0.001f));
            Assert.That((float)GetProp(mercury, "SnapMergeDamageMultiplier"), Is.EqualTo(1.28f).Within(0.001f));
            Assert.That((float)GetProp(mercury, "WarmMassEvaporationMultiplier"), Is.EqualTo(0.40f).Within(0.001f));

            object neon = InvokeStatic(rules, "EvaluateModifiers", Enum.Parse(formIdType, "NeonInk"));
            Assert.That((float)GetProp(neon, "TrailDepositMultiplier"), Is.EqualTo(1.45f).Within(0.001f));
            Assert.That((float)GetProp(neon, "TrailWidthMultiplier"), Is.EqualTo(1.25f).Within(0.001f));
            Assert.That((float)GetProp(neon, "SplitCostMultiplier"), Is.EqualTo(1.10f).Within(0.001f));

            object cryo = InvokeStatic(rules, "EvaluateModifiers", Enum.Parse(formIdType, "CryoCrystal"));
            Assert.That((float)GetProp(cryo, "ContaminationDamageMultiplier"), Is.EqualTo(0.86f).Within(0.001f));
            Assert.That((float)GetProp(cryo, "AvalancheChargeGainMultiplier"), Is.EqualTo(1.15f).Within(0.001f));
            Assert.That((float)GetProp(cryo, "WarmMassEvaporationMultiplier"), Is.EqualTo(1.60f).Within(0.001f));

            object plasma = InvokeStatic(rules, "EvaluateModifiers", Enum.Parse(formIdType, "StormPlasma"));
            Assert.That((float)GetProp(plasma, "LinkDamageMultiplier"), Is.EqualTo(1.18f).Within(0.001f));
            Assert.That((float)GetProp(plasma, "BossCoreCritAndStaggerMultiplier"), Is.EqualTo(1.15f).Within(0.001f));
            Assert.That((float)GetProp(plasma, "ContaminationDamageMultiplier"), Is.EqualTo(1.15f).Within(0.001f));
        }

        [Test]
        public void StoreRejectsLockedSelectionFiresUnlockEventAndFallsBackSafely()
        {
            Type formIdType = Type.GetType(FormIdTypeName, true);
            Type store = Type.GetType(StoreTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);

            try
            {
                object profile = Activator.CreateInstance(profileType);
                InvokeStatic(store, "SetInMemoryProfileForTests", profile);

                object mercuryId = Enum.Parse(formIdType, "Mercury");
                Assert.That((bool)InvokeStatic(store, "TrySelectLiquidForm", mercuryId), Is.False,
                    "Locked Mercury must not be selectable");
                Assert.That(store.GetProperty("SelectedLiquidForm", BindingFlags.Public | BindingFlags.Static).GetValue(null).ToString(),
                    Is.EqualTo("PureWater"));

                // Record World 1 Boss defeat -> unlocks Mercury & marks RunNewlyUnlockedFormsMask
                InvokeStatic(store, "RecordWorldBossDefeated", 0);
                int newlyMask = (int)store.GetProperty("RunNewlyUnlockedFormsMask", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                Assert.That((newlyMask & (1 << 1)) != 0, Is.True, "Mercury bit must be set in RunNewlyUnlockedFormsMask");

                Assert.That((bool)InvokeStatic(store, "TrySelectLiquidForm", mercuryId), Is.True);
                Assert.That(store.GetProperty("SelectedLiquidForm", BindingFlags.Public | BindingFlags.Static).GetValue(null).ToString(),
                    Is.EqualTo("Mercury"));
            }
            finally
            {
                InvokeStatic(store, "ClearTestOverride");
            }
        }

        [Test]
        public void PreviewOrbsGenerateCleanlyForAllFiveLiquidForms()
        {
            Type texType = Type.GetType("Glassfall.Presentation.LiquidFormTextures, Assembly-CSharp", true);
            Type formIdType = Type.GetType(FormIdTypeName, true);
            MethodInfo getOrb = texType.GetMethod("GetPreviewOrb", BindingFlags.Public | BindingFlags.Static);
            Assert.That(getOrb, Is.Not.Null);

            foreach (object id in Enum.GetValues(formIdType))
            {
                Texture2D orb = (Texture2D)getOrb.Invoke(null, new object[] { id });
                Assert.That(orb, Is.Not.Null, $"Preview orb missing for {id}");
                Assert.That(orb.width, Is.EqualTo(128));
                Assert.That(orb.height, Is.EqualTo(128));
            }
        }

        private static object InvokeStatic(Type type, string methodName, params object[] args)
        {
            MethodInfo m = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
            Assert.That(m, Is.Not.Null, $"{type.Name}.{methodName}");
            return m.Invoke(null, args);
        }

        private static object GetProp(object obj, string name)
        {
            PropertyInfo p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, name);
            return p.GetValue(obj);
        }
    }
}
