using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class UiCleanupAndDamageFeedbackTests
    {
        private const string PauseOverlayTypeName =
            "Glassfall.Presentation.PauseMenuOverlay, Assembly-CSharp";
        private const string RewardEnumTypeName =
            "Glassfall.Gameplay.Rewards.MidRunReward, Assembly-CSharp";
        private const string ContaminationTypeName =
            "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string PulseMathTypeName =
            "Glassfall.Presentation.PresentationPulseMath, Assembly-CSharp";

        [Test]
        public void PauseMenuGroupsCollectedUpgradesPreservingOrderAndStacks()
        {
            Type pauseType = Type.GetType(PauseOverlayTypeName, true);
            Type rewardEnum = Type.GetType(RewardEnumTypeName, true);

            Array input = Array.CreateInstance(rewardEnum, 5);
            input.SetValue(Enum.Parse(rewardEnum, "HydroSnap"), 0);
            input.SetValue(Enum.Parse(rewardEnum, "None"), 1);
            input.SetValue(Enum.Parse(rewardEnum, "ArcSpill"), 2);
            input.SetValue(Enum.Parse(rewardEnum, "HydroSnap"), 3);
            input.SetValue(Enum.Parse(rewardEnum, "TidalRecoil"), 4);

            MethodInfo group = pauseType.GetMethod(
                "GroupCollectedUpgrades",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(group, Is.Not.Null);

            Array grouped = (Array)group.Invoke(null, new object[] { input });
            Assert.That(grouped.Length, Is.EqualTo(3));

            object first = grouped.GetValue(0);
            object second = grouped.GetValue(1);
            object third = grouped.GetValue(2);

            Assert.That(first.GetType().GetField("Reward").GetValue(first).ToString(), Is.EqualTo("HydroSnap"));
            Assert.That((int)first.GetType().GetField("StackCount").GetValue(first), Is.EqualTo(2));
            Assert.That(second.GetType().GetField("Reward").GetValue(second).ToString(), Is.EqualTo("ArcSpill"));
            Assert.That((int)second.GetType().GetField("StackCount").GetValue(second), Is.EqualTo(1));
            Assert.That(third.GetType().GetField("Reward").GetValue(third).ToString(), Is.EqualTo("TidalRecoil"));
            Assert.That((int)third.GetType().GetField("StackCount").GetValue(third), Is.EqualTo(1));
        }

        [Test]
        public void ContaminationSystemFiresDamageHitEventUnlessShielded()
        {
            GameObject go = new GameObject("ContaminationHitEventTest");
            try
            {
                Type contType = Type.GetType(ContaminationTypeName, true);
                Component cont = go.AddComponent(contType);

                int firedCount = 0;
                float lastGain = 0f;
                float lastValue = 0f;
                string lastState = string.Empty;

                EventInfo ev = contType.GetEvent("ContaminationHitApplied", BindingFlags.Public | BindingFlags.Instance);
                Assert.That(ev, Is.Not.Null);

                Type handlerType = ev.EventHandlerType;
                Type stateType = Type.GetType("Glassfall.Gameplay.Run.ContaminationState, Assembly-CSharp", true);
                MethodInfo cbMethod = typeof(UiCleanupAndDamageFeedbackTests).GetMethod(
                    nameof(CaptureHitCallback),
                    BindingFlags.NonPublic | BindingFlags.Static);

                _capturedCount = 0;
                _capturedGain = 0f;
                _capturedVal = 0f;
                _capturedState = string.Empty;

                Delegate del = Delegate.CreateDelegate(handlerType, cbMethod.MakeGenericMethod(stateType));
                ev.AddEventHandler(cont, del);

                MethodInfo applyHit = contType.GetMethod("ApplyMinorContaminationHit", BindingFlags.Public | BindingFlags.Instance);
                PropertyInfo isShielded = contType.GetProperty("IsShielded", BindingFlags.Public | BindingFlags.Instance);
                PropertyInfo hitFlash = contType.GetProperty("HitFlash01", BindingFlags.Public | BindingFlags.Instance);

                applyHit.Invoke(cont, new object[] { 0.25f });
                firedCount = _capturedCount;
                lastGain = _capturedGain;
                lastValue = _capturedVal;
                lastState = _capturedState;

                Assert.That(firedCount, Is.EqualTo(1));
                Assert.That(lastGain, Is.EqualTo(0.25f).Within(0.0001f));
                Assert.That(lastValue, Is.EqualTo(0.25f).Within(0.0001f));
                Assert.That(lastState, Is.EqualTo("Tainted"));
                Assert.That((float)hitFlash.GetValue(cont), Is.EqualTo(1f).Within(0.0001f));

                isShielded.SetValue(cont, true);
                applyHit.Invoke(cont, new object[] { 0.30f });
                Assert.That(_capturedCount, Is.EqualTo(1), "Shielded droplet should not trigger hit event");

                ev.RemoveEventHandler(cont, del);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DamageHitPulseCompressesReboundsAndSettlesCleanly()
        {
            Type pulseType = Type.GetType(PulseMathTypeName, true);
            MethodInfo eval = pulseType.GetMethod("EvaluateDamageHit", BindingFlags.Public | BindingFlags.Static);
            Assert.That(eval, Is.Not.Null);

            float at0 = (float)eval.Invoke(null, new object[] { 0f, 0.64f, 1.28f });
            float atCrush = (float)eval.Invoke(null, new object[] { 0.20f, 0.64f, 1.28f });
            float atRebound = (float)eval.Invoke(null, new object[] { 0.48f, 0.64f, 1.28f });
            float atEnd = (float)eval.Invoke(null, new object[] { 1f, 0.64f, 1.28f });

            Assert.That(at0, Is.EqualTo(1f).Within(0.001f));
            Assert.That(atCrush, Is.EqualTo(0.64f).Within(0.01f));
            Assert.That(atRebound, Is.EqualTo(1.28f).Within(0.01f));
            Assert.That(atEnd, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ImmediateArrivalAtEncounterKeepsCombatActiveForBurstDamage()
        {
            GameObject root = new GameObject("ImmediateEncounterCombatTest");
            GameObject player = new GameObject("Player");
            GameObject hunterObj = new GameObject("Hunter");
            try
            {
                player.AddComponent<Rigidbody2D>();
                player.AddComponent<CircleCollider2D>();
                player.AddComponent(Type.GetType("Glassfall.Input.UnityInputAdapter, Assembly-CSharp", true));
                player.AddComponent(Type.GetType("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp", true));
                Component split = player.AddComponent(Type.GetType("Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp", true));
                Component link = root.AddComponent(Type.GetType("Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp", true));
                link.GetType().GetMethod("Configure").Invoke(link, new object[] { split });

                Component hunter = hunterObj.AddComponent(Type.GetType("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", true));
                hunter.GetType().GetMethod("Configure").Invoke(hunter, new object[] { link });

                Component combat = root.AddComponent(Type.GetType("Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp", true));
                combat.GetType().GetMethod("Configure").Invoke(combat, new object[] { link, hunter });

                Component run = root.AddComponent(Type.GetType("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp", true));
                run.GetType().GetMethod("Configure").Invoke(run, new object[] { null, null, hunter, combat });
                run.GetType().GetMethod("ConfigureMicroRunV2").Invoke(run, new object[] { split, 2f, 4f, 3.5f, 5f, 1f });

                // Position player directly on Encounter 1's target so IsPlayerNearEncounterTarget() is immediately true!
                Vector2 targetPos = (Vector2)run.GetType().GetProperty("CurrentEncounterTargetPosition").GetValue(run);
                player.transform.position = targetPos;

                object progress = Activator.CreateInstance(
                    Type.GetType("Glassfall.Gameplay.Run.MicroRunProgress, Assembly-CSharp", true),
                    6);
                progress.GetType().GetMethod("SelectBuild").Invoke(progress, null);
                progress.GetType().GetMethod("CompletePreparation").Invoke(progress, null);
                progress.GetType().GetMethod("CompleteResonance").Invoke(progress, null);
                run.GetType().GetField("_progress", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(run, progress);

                MethodInfo beginEnc = run.GetType().GetMethod("BeginCurrentEncounter", BindingFlags.Instance | BindingFlags.NonPublic);
                beginEnc.Invoke(run, null);

                bool encounterActive = (bool)combat.GetType().GetProperty("IsEncounterActive").GetValue(combat);
                Assert.That(encounterActive, Is.True, "Combat must stay active when player is already near encounter spawn!");

                int hits = (int)combat.GetType().GetMethod("ApplyBurstInRadius").Invoke(combat, new object[] { targetPos, 2.5f, 1.5f, 0.5f });
                Assert.That(hits, Is.GreaterThanOrEqualTo(1), "Avalanche Rush burst must be able to hit immediately-spawned enemies!");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hunterObj);
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static int _capturedCount;
        private static float _capturedGain;
        private static float _capturedVal;
        private static string _capturedState;

        private static void CaptureHitCallback<TState>(float gain, float val, TState state)
        {
            _capturedCount++;
            _capturedGain = gain;
            _capturedVal = val;
            _capturedState = state != null ? state.ToString() : string.Empty;
        }
    }
}
