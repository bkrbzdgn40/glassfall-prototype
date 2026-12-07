using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class DynamicGlassEventTests
    {
        private const string EventRulesTypeName = "Glassfall.Gameplay.Surface.DynamicGlassEventRules, Assembly-CSharp";
        private const string EventDirectorTypeName = "Glassfall.Gameplay.Surface.DynamicGlassEventDirector, Assembly-CSharp";
        private const string EventTypeEnumName = "Glassfall.Gameplay.Surface.DynamicGlassEventType, Assembly-CSharp";
        private const string CombatTypeName = "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string LinkTypeName = "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string SplitTypeName = "Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp";
        private const string DropletTypeName = "Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp";
        private const string SupportTypeName = "Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp";
        private const string HunterTypeName = "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string FrostTypeName = "Glassfall.Gameplay.Combat.FrostShell, Assembly-CSharp";
        private const string ContamTypeName = "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";

        [Test]
        public void EventRules_Encounter1AndWorldBossIneligible_AndPickerNeverRepeatsBackToBack()
        {
            Type rules = Type.GetType(EventRulesTypeName, true);
            Type evtEnum = Type.GetType(EventTypeEnumName, true);

            MethodInfo eligible = rules.GetMethod("IsEncounterEligible", BindingFlags.Public | BindingFlags.Static);
            Assert.That((bool)eligible.Invoke(null, new object[] { 1, false }), Is.False, "Encounter 1 must be exempt");
            Assert.That((bool)eligible.Invoke(null, new object[] { 3, true }), Is.False, "World Boss encounters must be exempt");
            Assert.That((bool)eligible.Invoke(null, new object[] { 2, false }), Is.True);
            Assert.That((bool)eligible.Invoke(null, new object[] { 5, false }), Is.True);

            MethodInfo pick = rules.GetMethod("PickEventForEncounter", BindingFlags.Public | BindingFlags.Static);
            object noneVal = Enum.Parse(evtEnum, "None");
            object prev = noneVal;
            int[] encounters = { 2, 4, 5, 7, 8 };
            for (int i = 0; i < encounters.Length; i++)
            {
                object picked = pick.Invoke(null, new object[] { 424242, encounters[i], prev });
                Assert.That(picked, Is.Not.EqualTo(noneVal));
                Assert.That(picked, Is.Not.EqualTo(prev), "Dynamic Glass Event must not repeat back-to-back");
                prev = picked;
            }
        }

        [Test]
        public void GridSurge_SetsEventDamageMultiplierSeparatelyFromRoomBuff_AndRestoresOnClear()
        {
            GameObject root = new GameObject("GridSurgeTestRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component support = root.AddComponent(Type.GetType(SupportTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                Component director = root.AddComponent(Type.GetType(EventDirectorTypeName, true));

                InvokeMethod(director, "Configure", null, null, null, combat, support, hunter, null, bounds);

                // Simulate PrismSurge room buff (1.20x) active before GridSurge starts
                float baseDps = (float)GetProp(combat, "EffectiveBaseDamagePerSecond");
                InvokeMethod(combat, "SetEncounterTemporaryDamageMultiplier", 1.20f);
                float prismDps = (float)GetProp(combat, "EffectiveBaseDamagePerSecond");
                Assert.That(prismDps, Is.EqualTo(baseDps * 1.20f).Within(0.02f));

                Type evtEnum = Type.GetType(EventTypeEnumName, true);
                object gridSurge = Enum.Parse(evtEnum, "GridSurge");
                InvokeMethod(director, "TriggerEventForTest", gridSurge);

                Assert.That((float)GetProp(combat, "EventDamageMultiplier"), Is.EqualTo(1.40f).Within(0.01f));
                Assert.That((float)GetProp(combat, "EffectiveBaseDamagePerSecond"), Is.EqualTo(prismDps * 1.40f).Within(0.05f));
                Assert.That((float)GetProp(support, "EventSpeedMultiplier"), Is.EqualTo(1.25f).Within(0.01f));
                Assert.That((float)GetProp(hunter, "EventSpeedMultiplier"), Is.EqualTo(1.25f).Within(0.01f));

                // Expire GridSurge -> event multipliers reset cleanly to 1.0f without clobbering PrismSurge room buff!
                InvokeMethod(director, "StepForTest", 10.5f);
                Assert.That((bool)GetProp(director, "IsEventActive"), Is.False);
                Assert.That((float)GetProp(combat, "EventDamageMultiplier"), Is.EqualTo(1.0f).Within(0.01f));
                Assert.That((float)GetProp(combat, "EffectiveBaseDamagePerSecond"), Is.EqualTo(prismDps).Within(0.02f));
                Assert.That((float)GetProp(support, "EventSpeedMultiplier"), Is.EqualTo(1.0f).Within(0.01f));
                Assert.That((float)GetProp(hunter, "EventSpeedMultiplier"), Is.EqualTo(1.0f).Within(0.01f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CryoGale_SetsWindDriftAndClearsDropletTailwindOnEnd()
        {
            GameObject root = new GameObject("CryoGaleTestRoot");
            GameObject playerObj = new GameObject("PlayerDroplet");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component droplet = playerObj.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = playerObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component support = root.AddComponent(Type.GetType(SupportTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                Component director = root.AddComponent(Type.GetType(EventDirectorTypeName, true));

                InvokeMethod(director, "Configure", null, split, null, null, support, hunter, null, bounds);

                Type evtEnum = Type.GetType(EventTypeEnumName, true);
                InvokeMethod(director, "TriggerEventForTest", Enum.Parse(evtEnum, "CryoGale"));

                Vector2 windDir = (Vector2)GetProp(director, "ActiveWindDirection");
                Assert.That(Mathf.Abs(windDir.x), Is.EqualTo(1f).Within(0.01f));
                Vector2 supportWind = (Vector2)GetProp(support, "EventWindVelocity");
                Assert.That(Mathf.Abs(supportWind.x), Is.EqualTo(1.65f).Within(0.02f));

                // Move player WITH the wind -> tailwind boost activates
                Rigidbody2D rb = playerObj.GetComponent<Rigidbody2D>();
                rb.linearVelocity = windDir * 3.0f;
                InvokeMethod(director, "StepForTest", 0.2f);
                Assert.That((float)GetProp(droplet, "ExternalWindBoostMultiplier"), Is.EqualTo(1.18f).Within(0.01f));

                // Clear event -> wind & tailwind reset cleanly to zero/1.0
                InvokeMethod(director, "ClearActiveEvent");
                Assert.That(((Vector2)GetProp(support, "EventWindVelocity")).sqrMagnitude, Is.EqualTo(0f).Within(0.001f));
                Assert.That((float)GetProp(droplet, "ExternalWindBoostMultiplier"), Is.EqualTo(1.0f).Within(0.01f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(playerObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GoldenDownpour_Spawns7Droplets_AndPressureFractureSpawns2FaultLines()
        {
            GameObject root = new GameObject("DownpourFaultRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component director = root.AddComponent(Type.GetType(EventDirectorTypeName, true));
                InvokeMethod(director, "Configure", null, null, null, combat, null, null, null, bounds);

                Type evtEnum = Type.GetType(EventTypeEnumName, true);
                InvokeMethod(director, "TriggerEventForTest", Enum.Parse(evtEnum, "GoldenDownpour"));
                Assert.That((int)GetProp(director, "ActiveGoldenDropletCount"), Is.EqualTo(7));

                InvokeMethod(director, "TriggerEventForTest", Enum.Parse(evtEnum, "PressureFracture"));
                Assert.That((int)GetProp(director, "ActiveGoldenDropletCount"), Is.EqualTo(0), "Previous event droplets must clean up");
                Assert.That((int)GetProp(director, "ArmedFaultLineCount"), Is.EqualTo(2));

                InvokeMethod(director, "ClearActiveEvent");
                Assert.That((int)GetProp(director, "ArmedFaultLineCount"), Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CryoGale_DriftsMiniBossAtHalfEnemyWindSpeed()
        {
            GameObject root = new GameObject("CryoMiniBossRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(24f, 16f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                InvokeMethod(hunter, "Configure", link);
                InvokeMethod(hunter, "ConfigureArenaContainment", bounds, 0.2f);
                InvokeMethod(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);

                root.transform.position = Vector3.zero;
                InvokeMethod(hunter, "SetEventModifiers", 1.0f, new Vector2(1.65f, 0f));
                InvokeMethod(hunter, "StepMiniBossForTest", 1.0f);

                // Mini-Boss drifts at 50% of wind speed (+0.825 m/s)
                Assert.That(root.transform.position.x, Is.EqualTo(0.825f).Within(0.05f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PressureFracture_HeavyBurstShattersFrostShellArmor()
        {
            GameObject root = new GameObject("FaultFrostRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(4f, 4f); // small bounds so fault line spawns right near origin

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component support = root.AddComponent(Type.GetType(SupportTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                Component frost = root.AddComponent(Type.GetType(FrostTypeName, true));
                Component director = root.AddComponent(Type.GetType(EventDirectorTypeName, true));

                root.transform.position = Vector3.zero;
                InvokeMethod(frost, "Configure", link, null, contam, bounds);
                InvokeMethod(combat, "RegisterTarget", frost);
                InvokeMethod(hunter, "Configure", link);
                InvokeMethod(hunter, "ConfigureArenaContainment", bounds, 0.1f);
                InvokeMethod(director, "Configure", null, null, link, combat, support, hunter, null, bounds);

                Type evtEnum = Type.GetType(EventTypeEnumName, true);
                InvokeMethod(director, "TriggerEventForTest", Enum.Parse(evtEnum, "PressureFracture"));

                // Position ArcHunter (active non-World-Boss) at origin to trigger fault line near center
                InvokeMethod(director, "StepForTest", 0.1f);
                Assert.That((int)GetProp(director, "DetonatedFaultLineCount"), Is.GreaterThanOrEqualTo(1));
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.False, "PressureFracture detonation must shatter FrostShell armor");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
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
