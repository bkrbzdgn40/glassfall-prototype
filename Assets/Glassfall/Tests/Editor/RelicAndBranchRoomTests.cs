using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class RelicAndBranchRoomTests
    {
        private const string RelicIdTypeName = "Glassfall.Gameplay.Relics.RelicId, Assembly-CSharp";
        private const string RelicRulesTypeName = "Glassfall.Gameplay.Relics.RelicRules, Assembly-CSharp";
        private const string RelicCtrlTypeName = "Glassfall.Gameplay.Relics.ActiveRelicController, Assembly-CSharp";
        private const string RelicHudTypeName = "Glassfall.Presentation.ActiveRelicHudOverlay, Assembly-CSharp";
        private const string ContamTypeName = "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string BranchTypeName = "Glassfall.Gameplay.Run.BranchRoomType, Assembly-CSharp";
        private const string BranchRulesTypeName = "Glassfall.Gameplay.Run.BranchRoomRules, Assembly-CSharp";
        private const string CombatTypeName = "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";

        [Test]
        public void RelicCatalogDefinesSevenDistinctRelicsWithValidCooldownsAndBossCores()
        {
            Type relicIdType = Type.GetType(RelicIdTypeName, true);
            Type rules = Type.GetType(RelicRulesTypeName, true);
            Type hud = Type.GetType(RelicHudTypeName, true);

            Array all = (Array)InvokeStatic(rules, "GetAllSpecs");
            Assert.That(all.Length, Is.EqualTo(7));

            HashSet<string> ids = new HashSet<string>();
            HashSet<string> names = new HashSet<string>();
            int bossCores = 0;
            int standard = 0;

            for (int i = 0; i < all.Length; i++)
            {
                object spec = all.GetValue(i);
                object id = GetProp(spec, "Id");
                string displayName = (string)GetProp(spec, "DisplayNameTr");
                string desc = (string)GetProp(spec, "DescriptionTr");
                float cd = (float)GetProp(spec, "CooldownSeconds");
                bool isBoss = (bool)GetProp(spec, "IsBossCore");

                Assert.That(ids.Add(id.ToString()), Is.True);
                Assert.That(names.Add(displayName), Is.True);
                Assert.That(cd, Is.GreaterThanOrEqualTo(6f));
                Assert.That(string.IsNullOrWhiteSpace(desc), Is.False);
                if (isBoss)
                    bossCores++;
                else
                    standard++;

                MethodInfo getIcon = hud.GetMethod("GetRelicIcon", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(getIcon, Is.Not.Null);
                Texture2D icon = (Texture2D)getIcon.Invoke(null, new[] { id });
                Assert.That(icon, Is.Not.Null);
                Assert.That(icon.width, Is.EqualTo(64));
                Assert.That(icon.height, Is.EqualTo(64));
            }

            Assert.That(standard, Is.EqualTo(4));
            Assert.That(bossCores, Is.EqualTo(3));
            Assert.That(InvokeStatic(rules, "GetBossCoreForWorld", 0), Is.EqualTo(Enum.Parse(relicIdType, "FogWardenCore")));
            Assert.That(InvokeStatic(rules, "GetBossCoreForWorld", 1), Is.EqualTo(Enum.Parse(relicIdType, "NeonSovereignCore")));
            Assert.That(InvokeStatic(rules, "GetBossCoreForWorld", 2), Is.EqualTo(Enum.Parse(relicIdType, "StormHeartCore")));
        }

        [Test]
        public void PickStandardRelicAvoidsAlreadyEquippedSlots()
        {
            Type relicIdType = Type.GetType(RelicIdTypeName, true);
            Type rules = Type.GetType(RelicRulesTypeName, true);
            object none = Enum.Parse(relicIdType, "None");
            object shield = Enum.Parse(relicIdType, "VaporShield");
            object magnet = Enum.Parse(relicIdType, "VortexMagnet");

            for (int seed = 1; seed <= 25; seed++)
            {
                object picked = InvokeStatic(rules, "PickStandardRelic", seed, shield, magnet);
                Assert.That(picked, Is.Not.EqualTo(none));
                Assert.That(picked, Is.Not.EqualTo(shield));
                Assert.That(picked, Is.Not.EqualTo(magnet));
                object spec = InvokeStatic(rules, "GetSpec", picked);
                Assert.That((bool)GetProp(spec, "IsBossCore"), Is.False);
            }
        }

        [Test]
        public void ActiveRelicControllerEquipsActivatesTriggersEffectsAndRecoversCooldown()
        {
            Type relicIdType = Type.GetType(RelicIdTypeName, true);
            Type rules = Type.GetType(RelicRulesTypeName, true);
            Type ctrlType = Type.GetType(RelicCtrlTypeName, true);
            Type contamType = Type.GetType(ContamTypeName, true);

            object shield = Enum.Parse(relicIdType, "VaporShield");
            object bossCore = Enum.Parse(relicIdType, "FogWardenCore");
            object cryoNova = Enum.Parse(relicIdType, "CryoNova");

            GameObject host = new GameObject("RelicControllerTestHost");
            try
            {
                Component ctrl = host.AddComponent(ctrlType);
                Component contamination = host.AddComponent(contamType);
                Invoke(contamination, "ResetForNewRun");
                Invoke(contamination, "ApplyMinorContaminationHit", 0.40f);

                Invoke(ctrl, "Configure", null, null, null, null, contamination, null);
                Invoke(ctrl, "ResetForNewRun");

                Assert.That((bool)GetProp(ctrl, "HasAnyRelic"), Is.False);
                Assert.That((bool)Invoke(ctrl, "TryEquipRelic", shield, -1), Is.True);
                Assert.That((bool)Invoke(ctrl, "TryEquipRelic", shield, -1), Is.False, "Duplicate equip must be rejected");
                Assert.That((bool)Invoke(ctrl, "TryEquipRelic", bossCore, -1), Is.True);
                Assert.That(Invoke(ctrl, "GetSlotRelic", 0), Is.EqualTo(shield));
                Assert.That(Invoke(ctrl, "GetSlotRelic", 1), Is.EqualTo(bossCore));
                Assert.That((bool)Invoke(ctrl, "IsSlotReady", 0), Is.True);

                float contamBefore = (float)GetProp(contamination, "Value01");
                Assert.That((bool)Invoke(ctrl, "TryActivateSlot", 0), Is.True);
                Assert.That((bool)Invoke(ctrl, "IsSlotReady", 0), Is.False);

                float shieldCd = (float)GetProp(InvokeStatic(rules, "GetSpec", shield), "CooldownSeconds");
                Assert.That((float)Invoke(ctrl, "GetCooldownRemaining", 0), Is.EqualTo(shieldCd).Within(0.01f));
                Assert.That((float)GetProp(contamination, "Value01"), Is.LessThan(contamBefore), "VaporShield must cleanse contamination");
                Assert.That((bool)GetProp(contamination, "IsInDodgeSafeFrames"), Is.True, "VaporShield must grant invulnerability frames");
                Assert.That((bool)Invoke(ctrl, "TryActivateSlot", 0), Is.False, "Cannot activate while on cooldown");

                Invoke(ctrl, "StepCooldownsForTest", shieldCd + 0.1f);
                Assert.That((bool)Invoke(ctrl, "IsSlotReady", 0), Is.True);

                // Equipping a third relic replaces non-Boss-Core slot 0 and preserves Boss Core in slot 1
                Assert.That((bool)Invoke(ctrl, "TryEquipRelic", cryoNova, -1), Is.True);
                Assert.That(Invoke(ctrl, "GetSlotRelic", 0), Is.EqualTo(cryoNova));
                Assert.That(Invoke(ctrl, "GetSlotRelic", 1), Is.EqualTo(bossCore));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BranchRoomRulesAlwaysRollTwoDistinctValidRoomsAcrossSeedsAndEncounters()
        {
            Type branchType = Type.GetType(BranchTypeName, true);
            Type rules = Type.GetType(BranchRulesTypeName, true);
            object none = Enum.Parse(branchType, "None");

            Array all = (Array)InvokeStatic(rules, "GetAllSpecs");
            Assert.That(all.Length, Is.EqualTo(4));

            MethodInfo roll = rules.GetMethod("RollTwoDistinctOptions", BindingFlags.Public | BindingFlags.Static);
            Assert.That(roll, Is.Not.Null);

            HashSet<string> seen = new HashSet<string>();
            for (int seed = 100; seed < 130; seed++)
            {
                for (int enc = 2; enc <= 8; enc++)
                {
                    object[] args = { seed, enc, null, null };
                    roll.Invoke(null, args);
                    object a = args[2];
                    object b = args[3];

                    Assert.That(a, Is.Not.EqualTo(none));
                    Assert.That(b, Is.Not.EqualTo(none));
                    Assert.That(a, Is.Not.EqualTo(b), $"Seed {seed} enc {enc} rolled duplicate room {a}");
                    seen.Add(a.ToString());
                    seen.Add(b.ToString());
                }
            }

            Assert.That(seen.Count, Is.EqualTo(4), "All 4 room types must appear across seeds");
        }

        [Test]
        public void SplitLinkCombatTemporaryDamageMultiplierScalesAndResetsCleanly()
        {
            Type combatType = Type.GetType(CombatTypeName, true);
            GameObject host = new GameObject("CombatTempMultHost");
            try
            {
                Component combat = host.AddComponent(combatType);
                float baseline = (float)GetProp(combat, "DamagePerSecond");
                Invoke(combat, "SetEncounterTemporaryDamageMultiplier", 1.15f);
                Assert.That((float)GetProp(combat, "DamagePerSecond"), Is.EqualTo(baseline * 1.15f).Within(0.001f));
                Invoke(combat, "SetEncounterTemporaryDamageMultiplier", 1f);
                Assert.That((float)GetProp(combat, "DamagePerSecond"), Is.EqualTo(baseline).Within(0.001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static object InvokeStatic(Type type, string method, params object[] args)
        {
            MethodInfo m = type.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
            Assert.That(m, Is.Not.Null, $"Static method {type.Name}.{method} not found");
            return m.Invoke(null, args);
        }

        private static object Invoke(object target, string method, params object[] args)
        {
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, $"Method {target.GetType().Name}.{method} not found");
            return m.Invoke(target, args);
        }

        private static object GetProp(object target, string prop)
        {
            PropertyInfo p = target.GetType().GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, $"Property {target.GetType().Name}.{prop} not found");
            return p.GetValue(target);
        }
    }
}
