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
    public sealed class BossEntrancePlayModeTests
    {
        [SetUp]
        public void SetUp() => PlayModeTestIsolation.BeginIsolatedRun();

        [TearDown]
        public void TearDown() => PlayModeTestIsolation.EndIsolatedRun();

        [UnityTest]
        public IEnumerator PrototypeWorldBossPlaysAllEightEntranceStagesCleanly()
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

                for (int i = 0; i < 6; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component combat = FindByTypeName("Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp");

                Assert.That(runCtrl, Is.Not.Null);
                Assert.That(buildCtrl, Is.Not.Null);
                Assert.That(arcHunter, Is.Not.Null);
                Assert.That(dropletCtrl, Is.Not.Null);

                // Select build and fast-forward MicroRunProgress directly to Encounter 3 (World 1 Boss!)
                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;

                object progress = GetPrivateField(runCtrl, "_progress");
                Invoke(progress, "CompletePreparation");
                Invoke(progress, "CompleteResonance"); // Encounter 1
                AdvanceOneEncounter(progress);          // Encounter 2
                AdvanceOneEncounter(progress);          // Encounter 3 (World 1 Boss: Fog Warden)

                InvokeNonPublic(runCtrl, "BeginCurrentEncounter");
                yield return null;

                Assert.That((bool)GetProperty(arcHunter, "IsWorldBoss"), Is.True, "Encounter 3 should be a World Boss");

                // Move player close to boss target so ActivateCurrentEncounter triggers the 8-stage boss entrance
                Vector2 bossTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                Vector2 playerSpot = bossTarget + new Vector2(-2.2f, -1.6f);
                dropletCtrl.transform.position = playerSpot;
                Rigidbody2D rb = dropletCtrl.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.position = playerSpot;
                    rb.linearVelocity = Vector2.zero;
                }

                // Wait a couple frames for arrival activation
                for (int i = 0; i < 4; i++)
                    yield return null;

                Component director = FindByTypeName("Glassfall.Presentation.BossEncounterDirector, Assembly-CSharp");
                Assert.That(director, Is.Not.Null, "BossEncounterDirector should be active");
                Assert.That((bool)GetProperty(director, "IsInIntroSequence"), Is.True, "Boss intro should have started");
                Assert.That((bool)GetProperty(director, "IsSealActive"), Is.True, "Stage 1 Arena Seal should be active");
                Assert.That((bool)GetProperty(arcHunter, "IsBossIntroLocked"), Is.True, "Boss should be locked during intro");
                Assert.That((bool)GetProperty(director, "ShouldShowBossBar"), Is.False, "Boss bar should stay hidden until Stage 5");

                HashSet<string> visitedStages = new HashSet<string>();
                bool observedBarReveal = false;
                bool observedMusic = false;
                float deadline = Time.realtimeSinceStartup + 10.5f;

                while (Time.realtimeSinceStartup < deadline)
                {
                    string stage = GetProperty(director, "CurrentStage").ToString();
                    visitedStages.Add(stage);

                    if ((bool)GetProperty(director, "ShouldShowBossBar"))
                        observedBarReveal = true;
                    if ((bool)GetProperty(director, "IsBossMusicStarted"))
                        observedMusic = true;

                    if (stage == "ActiveFight")
                        break;

                    yield return null;
                }

                Assert.That(visitedStages, Contains.Item("NoWayBack"), "Stage 1 NoWayBack missed");
                Assert.That(visitedStages, Contains.Item("BuildUp"), "Stage 2 BuildUp missed");
                Assert.That(visitedStages, Contains.Item("Reveal"), "Stage 3 Reveal missed");
                Assert.That(visitedStages, Contains.Item("NameCard"), "Stage 4 NameCard missed");
                Assert.That(visitedStages, Contains.Item("BossBarFill"), "Stage 5 BossBarFill missed");
                Assert.That(observedBarReveal, Is.True, "Stage 5 Boss Bar never appeared");
                Assert.That(observedMusic, Is.True, "Stage 6 Boss Music never started");
                Assert.That(visitedStages, Contains.Item("ScaleAdvance"), "Stage 7 ScaleAdvance missed");
                Assert.That((int)GetProperty(director, "FootstepsTriggeredCount"), Is.GreaterThanOrEqualTo(2), "Stage 7 Footsteps should fire");
                Assert.That(visitedStages, Contains.Item("Roar"), "Stage 8 Roar missed");
                Assert.That((bool)GetProperty(director, "RoarTriggered"), Is.True, "Stage 8 Roar event did not trigger");
                Assert.That(GetProperty(director, "CurrentStage").ToString(), Is.EqualTo("ActiveFight"), "Boss did not enter ActiveFight");
                Assert.That((bool)GetProperty(arcHunter, "IsBossIntroLocked"), Is.False, "Boss should be unlocked after Roar");
                Assert.That((bool)GetProperty(combat, "IsEncounterActive"), Is.True, "Combat should be active after Roar");
                Assert.That((bool)GetProperty(director, "IsSealActive"), Is.True, "Arena Seal should remain active during fight");

                // Defeat boss and verify Arena Seal & Boss Director clean up cleanly
                Invoke(arcHunter, "ApplyLinkDamage", 999f);
                yield return null;
                yield return null;

                Assert.That((bool)GetProperty(arcHunter, "IsDefeated"), Is.True);
                Assert.That((bool)GetProperty(director, "IsSealActive"), Is.False, "Arena Seal should shatter/clear on boss defeat");
                Assert.That(GetProperty(director, "CurrentStage").ToString(), Is.EqualTo("Inactive"));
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
            MethodInfo m = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(m, Is.Not.Null, methodName);
            return m.Invoke(instance, args);
        }

        private static object InvokeNonPublic(object instance, string methodName, params object[] args)
        {
            MethodInfo m = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(m, Is.Not.Null, methodName);
            return m.Invoke(instance, args);
        }

        private static object GetProperty(object instance, string propName)
        {
            PropertyInfo p = instance.GetType().GetProperty(
                propName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(p, Is.Not.Null, propName);
            return p.GetValue(instance);
        }

        private static object GetPrivateField(object instance, string fieldName)
        {
            FieldInfo f = instance.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(f, Is.Not.Null, fieldName);
            return f.GetValue(instance);
        }
    }
}
