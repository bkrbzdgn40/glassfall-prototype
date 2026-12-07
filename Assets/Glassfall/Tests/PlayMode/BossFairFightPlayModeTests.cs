using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Glassfall.Tests.PlayMode
{
    public sealed class BossFairFightPlayModeTests
    {
        [SetUp]
        public void SetUp() => PlayModeTestIsolation.BeginIsolatedRun();

        [TearDown]
        public void TearDown() => PlayModeTestIsolation.EndIsolatedRun();

        [UnityTest]
        public IEnumerator WorldBossRunsFairPatternCoreCritsAndStaggerBreakCleanly()
        {
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Application.logMessageReceived += OnLog;
            try
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                Assert.That(loadOp, Is.Not.Null);
                while (!loadOp.isDone)
                    yield return null;

                for (int i = 0; i < 5; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");

                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;

                object progress = GetPrivateField(runCtrl, "_progress");
                Invoke(progress, "CompletePreparation");
                Invoke(progress, "CompleteResonance");
                AdvanceOneEncounter(progress);
                AdvanceOneEncounter(progress); // Encounter 3 = World 1 Boss (Fog Warden)

                InvokeNonPublic(runCtrl, "BeginCurrentEncounter");
                yield return null;

                Vector2 bossTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                dropletCtrl.transform.position = bossTarget + new Vector2(-2.4f, -1.2f);
                for (int i = 0; i < 4; i++)
                    yield return null;

                // Skip intro into ActiveFight so we test the live Fair Boss Fight loop directly
                Component director = FindByTypeName("Glassfall.Presentation.BossEncounterDirector, Assembly-CSharp");
                Assert.That(director, Is.Not.Null);
                Invoke(director, "SkipIntroToActiveFight");
                yield return null;

                bool sawWindup = false;
                bool sawExecute = false;
                float deadline = Time.realtimeSinceStartup + 4.5f;
                while (Time.realtimeSinceStartup < deadline)
                {
                    string state = GetProperty(arcHunter, "BossState").ToString();
                    if (state == "Windup") sawWindup = true;
                    if (state == "Execute") sawExecute = true;
                    if (sawWindup && sawExecute) break;
                    yield return null;
                }

                Assert.That(sawWindup, Is.True, "Live boss should enter Windup telegraph");
                Assert.That(sawExecute, Is.True, "Live boss should execute first pattern move");

                // Land Core Crit hits to trigger live Stagger Break (W1 Boss = 120 HP, Stagger = 100)!
                Type hitZoneType = Type.GetType("Glassfall.Gameplay.Combat.BossHitZone, Assembly-CSharp", true);
                object coreZone = Enum.Parse(hitZoneType, "CoreCrit");
                Vector2 corePos = (Vector2)GetProperty(arcHunter, "BossCoreWorldPosition");

                for (int i = 0; i < 4; i++)
                {
                    Invoke(arcHunter, "ApplyBossPrecisionDamage", 6.0f, coreZone, corePos, false);
                    yield return null;
                }

                Assert.That((bool)GetProperty(arcHunter, "IsBossStaggered"), Is.True, "Core Crits should trigger live Stagger Break");
                Assert.That(GetProperty(arcHunter, "BossState").ToString(), Is.EqualTo("Staggered"));

                // Defeat cleanly
                Invoke(arcHunter, "ApplyLinkDamage", 999f);
                yield return null;
                yield return null;

                Assert.That((bool)GetProperty(arcHunter, "IsDefeated"), Is.True);
                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        private static void AdvanceOneEncounter(object progress)
        {
            Invoke(progress, "DefeatEncounter");
            Invoke(progress, "CompleteRewardChoice");
            Invoke(progress, "CompleteRecovery");
            Invoke(progress, "FinishIntermission");
        }

        private static Component FindByTypeName(string typeName, bool includeInactive = false)
        {
            Type type = Type.GetType(typeName, true);
            return UnityEngine.Object.FindAnyObjectByType(
                type,
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude) as Component;
        }

        private static object Invoke(object instance, string methodName, params object[] args)
        {
            MethodInfo m = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(m, Is.Not.Null, methodName);
            return m.Invoke(instance, args);
        }

        private static object InvokeNonPublic(object instance, string methodName, params object[] args)
        {
            MethodInfo m = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(m, Is.Not.Null, methodName);
            return m.Invoke(instance, args);
        }

        private static object GetProperty(object instance, string propName)
        {
            PropertyInfo p = instance.GetType().GetProperty(propName, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(p, Is.Not.Null, propName);
            return p.GetValue(instance);
        }

        private static object GetPrivateField(object instance, string fieldName)
        {
            FieldInfo f = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(f, Is.Not.Null, fieldName);
            return f.GetValue(instance);
        }
    }
}
