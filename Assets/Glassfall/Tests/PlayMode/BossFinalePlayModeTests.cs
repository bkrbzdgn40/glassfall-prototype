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
    public sealed class BossFinalePlayModeTests
    {
        [SetUp]
        public void SetUp() => PlayModeTestIsolation.BeginIsolatedRun();

        [TearDown]
        public void TearDown() => PlayModeTestIsolation.EndIsolatedRun();

        [UnityTest]
        public IEnumerator WorldBossFinalePlaysPhase2CheckpointRetryMercyAndDramaticKillCleanly()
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
                Component contam = FindByTypeName("Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp");

                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;

                object progress = GetPrivateField(runCtrl, "_progress");
                Invoke(progress, "CompletePreparation");
                Invoke(progress, "CompleteResonance");
                AdvanceOneEncounter(progress);
                AdvanceOneEncounter(progress); // Encounter 3 = World 1 Boss

                InvokeNonPublic(runCtrl, "BeginCurrentEncounter");
                yield return null;

                Vector2 bossTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                dropletCtrl.transform.position = bossTarget + new Vector2(-2.2f, -1.2f);
                for (int i = 0; i < 4; i++)
                    yield return null;

                Component director = FindByTypeName("Glassfall.Presentation.BossEncounterDirector, Assembly-CSharp");
                Assert.That(director, Is.Not.Null);
                Invoke(director, "SkipIntroToActiveFight");
                yield return null;

                // Step 8: Boss Mercy must be active during World Boss fight!
                Assert.That((bool)GetProperty(contam, "IsBossMercyActive"), Is.True, "Boss Mercy should be active");

                // Step 2: Drive Boss (120 HP) to 50% -> Immune PhaseTransition + Broken Arena + Cover Pillars + Checkpoint!
                Type hitZoneType = Type.GetType("Glassfall.Gameplay.Combat.BossHitZone, Assembly-CSharp", true);
                object coreZone = Enum.Parse(hitZoneType, "CoreCrit");
                Vector2 corePos = (Vector2)GetProperty(arcHunter, "BossCoreWorldPosition");
                Invoke(arcHunter, "ApplyBossPrecisionDamage", 45.0f, coreZone, corePos, false);
                yield return null;

                Assert.That((bool)GetProperty(arcHunter, "IsBossInPhaseTransition"), Is.True);
                Assert.That((bool)GetProperty(arcHunter, "IsBossImmune"), Is.True);
                Assert.That((bool)GetProperty(arcHunter, "IsPhase2CheckpointSaved"), Is.True);
                Assert.That((bool)GetProperty(director, "IsArenaBrokenVisualActive"), Is.True);
                Assert.That((int)GetProperty(arcHunter, "CoverPillarCount"), Is.EqualTo(2));

                // Step 7: Simulate player dying in Phase 2 -> verify Snapshot & Retry back to Phase 2 Checkpoint!
                Invoke(contam, "ApplyMinorContaminationHit", 0.80f);
                Invoke(contam, "ApplyMinorContaminationHit", 0.50f);
                yield return null;
                yield return null;

                Assert.That(GetProperty(runCtrl, "Phase").ToString(), Is.EqualTo("Failed"));
                Assert.That((bool)GetProperty(runCtrl, "CanRetryBossFromCheckpoint"), Is.True);

                Assert.That((bool)Invoke(runCtrl, "TryRetryBossFromCheckpoint"), Is.True);
                yield return null;

                Assert.That(GetProperty(runCtrl, "Phase").ToString(), Is.EqualTo("Encounter"));
                Assert.That((float)GetProperty(arcHunter, "Health01"), Is.EqualTo(0.50f).Within(0.01f), "Retry must resume at 50% Phase 2 checkpoint");
                Assert.That((bool)GetProperty(arcHunter, "IsPhase2Enraged"), Is.True);
                Assert.That((int)GetProperty(arcHunter, "CoverPillarCount"), Is.EqualTo(2));

                // Steps 6, 9, 10, 11: Trigger Desperation (<=22%), interrupt it, then deliver killing blow -> Dying -> Victory!
                Invoke(arcHunter, "ApplyBossPrecisionDamage", 30.0f, coreZone, corePos, false);
                yield return null;
                Assert.That((bool)GetProperty(arcHunter, "IsBossDesperationActive"), Is.True, "Dropping to 22% should trigger Desperation");

                Invoke(arcHunter, "ApplyBossPrecisionDamage", 8.0f, coreZone, corePos, false);
                yield return null;
                Assert.That((bool)GetProperty(arcHunter, "IsBossStaggered"), Is.True, "Core damage should interrupt Desperation into Stagger");

                Invoke(arcHunter, "ApplyBossPrecisionDamage", 30.0f, coreZone, corePos, false);
                yield return null;
                Assert.That((bool)GetProperty(arcHunter, "IsBossDying"), Is.True, "Killing blow must start Dying sequence");

                float deadline = Time.realtimeSinceStartup + 4.5f;
                while (Time.realtimeSinceStartup < deadline && !(bool)GetProperty(arcHunter, "IsDefeated"))
                {
                    yield return null;
                }

                Assert.That((bool)GetProperty(arcHunter, "IsDefeated"), Is.True, "Boss must finish Dying and become Defeated");
                Assert.That((bool)GetProperty(director, "IsVictoryBannerActive"), Is.True, "Step 11 Victory Banner should be showing");
                Assert.That((bool)GetProperty(director, "IsBossCoreCollected"), Is.True, "Step 11 Boss Core should be obtained");
                Assert.That((bool)GetProperty(director, "IsWayOutOpen"), Is.True, "Step 11 Way Out stepping-stone path should be open");
                Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.01f), "Time.timeScale must cleanly return to 1.0");
                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Time.timeScale = 1f;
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
