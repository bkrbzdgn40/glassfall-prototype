using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class WaveEncounterTests
    {
        private const string RulesTypeName =
            "Glassfall.Gameplay.Combat.WaveEncounterRules, Assembly-CSharp";
        private const string SupportTypeName =
            "Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp";
        private const string HunterTypeName =
            "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string CombatTypeName =
            "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string LinkTypeName =
            "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string MiteTypeName =
            "Glassfall.Gameplay.Combat.SparkMite, Assembly-CSharp";

        [Test]
        public void WaveProfilesMatchSpecTableAcrossAllThreeWorlds()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            MethodInfo getProfile = rules.GetMethod("GetProfileForEncounter", BindingFlags.Public | BindingFlags.Static);
            Assert.That(getProfile, Is.Not.Null);

            object p1 = getProfile.Invoke(null, new object[] { 1 });
            Assert.That((int)GetProp(p1, "KillTarget"), Is.EqualTo(10));
            Assert.That((float)GetProp(p1, "MaxDurationSeconds"), Is.EqualTo(40f).Within(0.01f));
            Assert.That((int)GetProp(p1, "MaxConcurrentAlive"), Is.EqualTo(5));

            object p2 = getProfile.Invoke(null, new object[] { 2 });
            Assert.That((int)GetProp(p2, "KillTarget"), Is.EqualTo(14));
            Assert.That((int)GetProp(p2, "MaxConcurrentAlive"), Is.EqualTo(6));

            object p4 = getProfile.Invoke(null, new object[] { 4 });
            Assert.That((int)GetProp(p4, "KillTarget"), Is.EqualTo(16));
            Assert.That((int)GetProp(p4, "MaxConcurrentAlive"), Is.EqualTo(7));

            object p8 = getProfile.Invoke(null, new object[] { 8 });
            Assert.That((int)GetProp(p8, "KillTarget"), Is.EqualTo(22));
            Assert.That((float)GetProp(p8, "MaxDurationSeconds"), Is.EqualTo(60f).Within(0.01f));
            Assert.That((int)GetProp(p8, "MaxConcurrentAlive"), Is.EqualTo(10));

            MethodInfo mbHp = rules.GetMethod("GetMiniBossHpMultiplier", BindingFlags.Public | BindingFlags.Static);
            Assert.That((float)mbHp.Invoke(null, new object[] { 0 }), Is.EqualTo(1.35f).Within(0.001f));
            Assert.That((float)mbHp.Invoke(null, new object[] { 1 }), Is.EqualTo(1.70f).Within(0.001f));
            Assert.That((float)mbHp.Invoke(null, new object[] { 2 }), Is.EqualTo(2.10f).Within(0.001f));
        }

        [Test]
        public void WaveAssaultSpawnsOpeningPackAndCompletesOnKillTargetOrFallbackTimer()
        {
            GameObject root = new GameObject("WaveAssaultTestRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(36f, 20f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component support = root.AddComponent(Type.GetType(SupportTypeName, true));

                int killCallbacks = 0;
                EventInfo ev = support.GetType().GetEvent("SupportEnemyDefeated", BindingFlags.Public | BindingFlags.Instance);
                Assert.That(ev, Is.Not.Null);
                Action<bool> handler = _ => killCallbacks++;
                ev.AddEventHandler(support, handler);

                MethodInfo beginWave = support.GetType().GetMethod("BeginWaveAssault", BindingFlags.Public | BindingFlags.Instance);
                Assert.That(beginWave, Is.Not.Null);
                Func<Vector2> playerPos = () => Vector2.zero;

                beginWave.Invoke(support, new object[] { 1, Vector2.zero, playerPos, combat, link, null, null, bounds });
                Assert.That((bool)GetProp(support, "IsWaveActive"), Is.True);
                Assert.That((int)GetProp(support, "WaveKillTarget"), Is.EqualTo(10));

                // Opening pack should exist and be at safe distance from player
                Type miteType = Type.GetType(MiteTypeName, true);
                Component[] mites = root.GetComponentsInChildren(miteType);
                Assert.That(mites.Length, Is.GreaterThanOrEqualTo(3));

                // Kill all spawned mites and step wave until kill target met
                MethodInfo step = support.GetType().GetMethod("StepWaveForTest", BindingFlags.Public | BindingFlags.Instance);
                for (int iter = 0; iter < 30 && !(bool)GetProp(support, "IsWaveComplete"); iter++)
                {
                    Component[] currentMites = root.GetComponentsInChildren(miteType);
                    for (int m = 0; m < currentMites.Length; m++)
                    {
                        if (!(bool)GetProp(currentMites[m], "IsDefeated"))
                            currentMites[m].GetType().GetMethod("ApplyBurstDamage").Invoke(currentMites[m], new object[] { 99f, Vector2.zero });
                    }
                    step.Invoke(support, new object[] { 2.6f });
                }

                Assert.That((bool)GetProp(support, "IsWaveComplete"), Is.True);
                Assert.That((int)GetProp(support, "WaveKills"), Is.GreaterThanOrEqualTo(10));
                Assert.That(killCallbacks, Is.GreaterThanOrEqualTo(10));

                // Separate case: fallback timer completes wave even with 0 kills!
                beginWave.Invoke(support, new object[] { 1, Vector2.zero, playerPos, combat, link, null, null, bounds });
                Assert.That((bool)GetProp(support, "IsWaveComplete"), Is.False);
                step.Invoke(support, new object[] { 40.5f });
                Assert.That((bool)GetProp(support, "IsWaveComplete"), Is.True, "Fallback timer must complete WaveAssault");

                ev.RemoveEventHandler(support, handler);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ArcHunterMiniBossTierScalesHealthWithoutTriggeringWorldBossStateMachine()
        {
            GameObject go = new GameObject("MiniBossHunterTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                float baseHp = (float)GetProp(hunter, "EffectiveMaxHealth");

                MethodInfo cfgMini = hunter.GetType().GetMethod("ConfigureMiniBossTier", BindingFlags.Public | BindingFlags.Instance);
                Assert.That(cfgMini, Is.Not.Null);
                cfgMini.Invoke(hunter, new object[] { true, 1.70f, 1.18f });

                Assert.That((bool)GetProp(hunter, "IsMiniBoss"), Is.True);
                Assert.That((bool)GetProp(hunter, "IsWorldBoss"), Is.False);
                Assert.That((float)GetProp(hunter, "EffectiveMaxHealth"), Is.EqualTo(baseHp * 1.70f).Within(0.01f));

                hunter.GetType().GetMethod("ResetHunter").Invoke(hunter, null);
                Assert.That((bool)GetProp(hunter, "IsMiniBoss"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OffScreenSpawnPositionsAlwaysLandStrictlyOutsideCameraViewport()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            MethodInfo compute = rules.GetMethod(
                "ComputeOffScreenSpawnPositionWithBoundsPreference",
                BindingFlags.Public | BindingFlags.Static);
            MethodInfo isOutside = rules.GetMethod(
                "IsOutsideViewRect",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(compute, Is.Not.Null);
            Assert.That(isOutside, Is.Not.Null);

            GameObject boundsObj = new GameObject("OffScreenBounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(42f, 24f);

                Vector2[] testViewCenters =
                {
                    Vector2.zero,
                    new Vector2(10.5f, 6.0f),
                    new Vector2(-10.5f, -6.0f)
                };

                const float halfW = 10.3f;
                const float halfH = 5.8f;

                for (int c = 0; c < testViewCenters.Length; c++)
                {
                    Vector2 center = testViewCenters[c];
                    for (int step = 0; step < 12; step++)
                    {
                        float angle = step * (Mathf.PI * 2f / 12f);
                        Vector2 pos = (Vector2)compute.Invoke(
                            null,
                            new object[] { center, halfW, halfH, angle, 1.4f, bounds });
                        bool outside = (bool)isOutside.Invoke(
                            null,
                            new object[] { pos, center, halfW, halfH });
                        Assert.That(outside, Is.True,
                            $"Spawn {pos} must be strictly outside view center {center} ({halfW}x{halfH})");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
            }
        }

        private static object GetProp(object obj, string name)
        {
            PropertyInfo p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, name);
            return p.GetValue(obj);
        }
    }
}
