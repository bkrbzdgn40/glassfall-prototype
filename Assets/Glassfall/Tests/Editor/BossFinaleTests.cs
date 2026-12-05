using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class BossFinaleTests
    {
        private const string RulesTypeName =
            "Glassfall.Gameplay.Combat.BossFairFightRules, Assembly-CSharp";
        private const string PillarTypeName =
            "Glassfall.Gameplay.Combat.BossCoverPillar, Assembly-CSharp";
        private const string HunterTypeName =
            "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string HitZoneTypeName =
            "Glassfall.Gameplay.Combat.BossHitZone, Assembly-CSharp";
        private const string ContamTypeName =
            "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string ProgressTypeName =
            "Glassfall.Gameplay.Run.MicroRunProgress, Assembly-CSharp";
        private const string SynthTypeName =
            "Glassfall.Presentation.BossAudioSynthesizer, Assembly-CSharp";

        [Test]
        public void PhaseTransitionClampsAtHalfHpBecomesImmuneSpawnsCoverAndSavesCheckpoint()
        {
            GameObject go = new GameObject("BossFinaleTransitionTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfg = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo dmg = hunter.GetType().GetMethod("ApplyBossPrecisionDamage", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo step = hunter.GetType().GetMethod("StepBossFairFightForTest", BindingFlags.Public | BindingFlags.Instance);
                object coreZone = Enum.Parse(Type.GetType(HitZoneTypeName, true), "CoreCrit");

                // 20 HP boss -> 50% threshold = 10 HP
                cfg.Invoke(hunter, new object[] { true, "BUĞU KORUYUCUSU", 2.0f, 1.38f, 0 });

                // Huge link hit crossing 50% must clamp cleanly at 50% and trigger Immune PhaseTransition!
                dmg.Invoke(hunter, new object[] { 8.0f, coreZone, Vector2.zero, false });

                Assert.That((float)GetProp(hunter, "Health01"), Is.EqualTo(0.50f).Within(0.001f), "HP must clamp at 50% notch");
                Assert.That((bool)GetProp(hunter, "IsBossInPhaseTransition"), Is.True, "Boss must enter PhaseTransition");
                Assert.That((bool)GetProp(hunter, "IsBossImmune"), Is.True, "Boss must be IMMUNE during transition (Step 2)");
                Assert.That((bool)GetProp(hunter, "IsPhase2CheckpointSaved"), Is.True, "Phase 2 Checkpoint must be saved (Step 2)");
                Assert.That((bool)GetProp(hunter, "IsBossArenaBroken"), Is.True, "Arena must break (Step 2)");
                Assert.That((int)GetProp(hunter, "CoverPillarCount"), Is.EqualTo(2), "2 solid cover pillars must erupt (Step 2 & 3)");

                // Hitting while IMMUNE deals zero damage!
                dmg.Invoke(hunter, new object[] { 5.0f, coreZone, Vector2.zero, true });
                Assert.That((float)GetProp(hunter, "Health01"), Is.EqualTo(0.50f).Within(0.001f), "Immune boss cannot take damage");

                // Advance past PhaseTransition duration -> enters Phase 2 Enraged!
                for (int i = 0; i < 60; i++)
                    step.Invoke(hunter, new object[] { 0.05f, new Vector2(3f, 0f) });

                Assert.That((bool)GetProp(hunter, "IsBossInPhaseTransition"), Is.False);
                Assert.That((bool)GetProp(hunter, "IsPhase2Enraged"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CoreBeamIsBlockedByCoverPillarProtectingPlayerHidingBehindIt()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            Type pillarType = Type.GetType(PillarTypeName, true);
            MethodInfo evalEnd = rules.GetMethod("EvaluateCoreBeamEndpointWithCover", BindingFlags.Public | BindingFlags.Static);
            MethodInfo evalHit = rules.GetMethod("EvaluateCoreBeamHitOnPlayer", BindingFlags.Public | BindingFlags.Static);

            Array pillars = Array.CreateInstance(pillarType, 1);
            pillars.SetValue(Activator.CreateInstance(pillarType, new object[] { new Vector2(3.0f, 0f), 0.72f }), 0);

            object[] args = { Vector2.zero, Vector2.right, 14f, pillars, 1, false };
            Vector2 endPoint = (Vector2)evalEnd.Invoke(null, args);
            bool blocked = (bool)args[5];

            Assert.That(blocked, Is.True, "Beam aimed through pillar must be blocked by cover (Step 3)");
            Assert.That(endPoint.x, Is.LessThan(2.5f), "Beam must stop at front edge of cover pillar");

            // Player hiding behind the rock at x = 5.0 is SAFE; player standing in front at x = 1.2 is HIT!
            bool behindRockHit = (bool)evalHit.Invoke(null, new object[] { new Vector2(5.0f, 0f), 0.30f, Vector2.zero, endPoint, 0.44f });
            bool inFrontHit = (bool)evalHit.Invoke(null, new object[] { new Vector2(1.2f, 0f), 0.30f, Vector2.zero, endPoint, 0.44f });

            Assert.That(behindRockHit, Is.False, "Hiding behind a rock must shield player from Core Beam (Step 3)");
            Assert.That(inFrontHit, Is.True, "Standing in front of pillar in beam must hit");
        }

        [Test]
        public void Phase2EnablesDelayedSlamLingeringHazardsAndCoreBeamCycle()
        {
            GameObject go = new GameObject("BossPhase2TwistTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfg = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo restore = hunter.GetType().GetMethod("RestoreBossToPhase2Checkpoint", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo step = hunter.GetType().GetMethod("StepBossFairFightForTest", BindingFlags.Public | BindingFlags.Instance);

                cfg.Invoke(hunter, new object[] { true, "NEON HÜKÜMDARI", 2.0f, 1.44f, 1 });
                restore.Invoke(hunter, new object[] { Vector2.zero, 6.5f });

                bool sawDelayedSlamHold = false;
                bool sawHazardPatch = false;
                bool sawCoreBeam = false;

                for (int i = 0; i < 420; i++)
                {
                    step.Invoke(hunter, new object[] { 0.05f, new Vector2(2.8f, -1.2f) });
                    if ((bool)GetProp(hunter, "IsBossDelayedSlamHold")) sawDelayedSlamHold = true;
                    if ((int)GetProp(hunter, "HazardPatchCount") > 0) sawHazardPatch = true;
                    if ((bool)GetProp(hunter, "IsBossCoreBeamActive"))
                    {
                        sawCoreBeam = true;
                        break;
                    }
                }

                Assert.That(sawDelayedSlamHold, Is.True, "Phase 2 Slam must include the delayed fake-out hold (Step 5)");
                Assert.That(sawHazardPatch, Is.True, "Phase 2 Slam/Sweep must leave lingering hazard patches (Step 5)");
                Assert.That(sawCoreBeam, Is.True, "Phase 2 must fire the new Core Beam move (Step 3)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LowHealthDesperationCanBeInterruptedByCoreCritsForInstantStagger()
        {
            GameObject go = new GameObject("BossDesperationTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfg = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo restore = hunter.GetType().GetMethod("RestoreBossToPhase2Checkpoint", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo dmg = hunter.GetType().GetMethod("ApplyBossPrecisionDamage", BindingFlags.Public | BindingFlags.Instance);
                object coreZone = Enum.Parse(Type.GetType(HitZoneTypeName, true), "CoreCrit");

                // 40 HP boss -> Phase 2 starts at 20 HP; 22% threshold = 8.8 HP
                cfg.Invoke(hunter, new object[] { true, "FIRTINA ÇEKİRDEĞİ", 4.0f, 1.50f, 2 });
                restore.Invoke(hunter, new object[] { Vector2.zero, 6.5f });

                // Drop into <=22% HP -> clamps cleanly at 22% & triggers DesperationCharge!
                dmg.Invoke(hunter, new object[] { 9.0f, coreZone, Vector2.zero, false });
                Assert.That((bool)GetProp(hunter, "IsBossDesperationActive"), Is.True, "Dropping below 22% must trigger Desperation (Step 6)");

                // Hit the Core during Desperation (required = 40 * 0.08 = 3.2 HP) -> interrupts into instant Stagger Break!
                dmg.Invoke(hunter, new object[] { 2.5f, coreZone, Vector2.zero, false });
                Assert.That((bool)GetProp(hunter, "IsBossStaggered"), Is.True, "Core damage during Desperation must interrupt into Stagger (Step 6)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BossMercyMakesLastTwentyPercentHealthCountDouble()
        {
            GameObject go = new GameObject("BossMercyTest");
            try
            {
                Component contam = go.AddComponent(Type.GetType(ContamTypeName, true));
                MethodInfo setMercy = contam.GetType().GetMethod("SetBossMercyActive", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo hit = contam.GetType().GetMethod("ApplyMinorContaminationHit", BindingFlags.Public | BindingFlags.Instance);

                setMercy.Invoke(contam, new object[] { true });

                // Take 0.80 contamination (20% health remaining)
                hit.Invoke(contam, new object[] { 0.80f });
                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0.80f).Within(0.001f));
                Assert.That((bool)GetProp(contam, "IsInMercyZone"), Is.True);

                // A normally lethal 0.20 hit only deals half (0.10 -> 0.90), so player JUST survives!
                hit.Invoke(contam, new object[] { 0.20f });
                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0.90f).Within(0.001f), "Last 20% health must count double (Step 8)");
                Assert.That((bool)GetProp(contam, "HasFailed"), Is.False, "Player should survive clutch hit with Mercy");

                // Another 0.20 hit finishes the doubled final 20% (0.90 + 0.10 -> 1.00)
                hit.Invoke(contam, new object[] { 0.20f });
                Assert.That((bool)GetProp(contam, "HasFailed"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FinalHitTriggersPieceByPieceDeathAndCoreGoesOutLast()
        {
            GameObject go = new GameObject("BossDeathSequenceTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfg = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo restore = hunter.GetType().GetMethod("RestoreBossToPhase2Checkpoint", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo dmg = hunter.GetType().GetMethod("ApplyBossPrecisionDamage", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo step = hunter.GetType().GetMethod("StepBossFairFightForTest", BindingFlags.Public | BindingFlags.Instance);
                object coreZone = Enum.Parse(Type.GetType(HitZoneTypeName, true), "CoreCrit");

                cfg.Invoke(hunter, new object[] { true, "BUĞU KORUYUCUSU", 2.0f, 1.38f, 0 });
                restore.Invoke(hunter, new object[] { Vector2.zero, 6.5f });

                // Cross 22% Desperation gate, interrupt it, then deliver lethal precision hit -> enters Dying!
                dmg.Invoke(hunter, new object[] { 6.0f, coreZone, Vector2.zero, false });
                dmg.Invoke(hunter, new object[] { 2.0f, coreZone, Vector2.zero, false });
                dmg.Invoke(hunter, new object[] { 20.0f, coreZone, Vector2.zero, false });
                Assert.That((bool)GetProp(hunter, "IsBossDying"), Is.True, "Final hit must start dramatic Dying sequence (Step 9 & 10)");
                Assert.That((bool)GetProp(hunter, "IsDefeated"), Is.False, "Boss should crumble before finalizing defeat");

                bool observedMidCrumbleWithCoreAlive = false;
                bool observedCoreFadingAfterBodyGone = false;

                for (int i = 0; i < 80; i++)
                {
                    step.Invoke(hunter, new object[] { 0.05f, Vector2.zero });
                    if ((bool)GetProp(hunter, "IsDefeated"))
                        break;

                    float crumble = (float)GetProp(hunter, "BossDeathCrumble01");
                    float coreFade = (float)GetProp(hunter, "BossDeathCoreFade01");
                    if (crumble > 0.25f && crumble < 0.95f && coreFade <= 0.001f)
                        observedMidCrumbleWithCoreAlive = true;
                    if (crumble >= 0.99f && coreFade > 0.1f)
                        observedCoreFadingAfterBodyGone = true;
                }

                Assert.That(observedMidCrumbleWithCoreAlive, Is.True, "Body must crumble piece-by-piece first (Step 10)");
                Assert.That(observedCoreFadingAfterBodyGone, Is.True, "Core must go out LAST after body crumbles (Step 10)");
                Assert.That((bool)GetProp(hunter, "IsDefeated"), Is.True, "Boss must finalize defeat after death sequence");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ProgressSupportsCheckpointRetryWithoutRestartingRun()
        {
            Type progType = Type.GetType(ProgressTypeName, true);
            object progress = Activator.CreateInstance(progType, new object[] { 3 });
            Invoke(progress, "SelectBuild");
            Invoke(progress, "CompletePreparation");
            Invoke(progress, "CompleteResonance");
            Invoke(progress, "FailRun");

            Assert.That(GetProp(progress, "Phase").ToString(), Is.EqualTo("Failed"));
            Assert.That((bool)Invoke(progress, "RetryCurrentEncounterFromCheckpoint"), Is.True);
            Assert.That(GetProp(progress, "Phase").ToString(), Is.EqualTo("Encounter"));
            Assert.That((int)GetProp(progress, "CurrentEncounter"), Is.EqualTo(1));
        }

        [Test]
        public void TimeScaleArbiterPreventsPauseRewardSoftLockAndPreservesPriority()
        {
            Type arbiter = Type.GetType("Glassfall.Gameplay.Run.TimeScaleArbiter, Assembly-CSharp", true);
            Type layerEnum = Type.GetType("Glassfall.Gameplay.Run.TimeScaleLayer, Assembly-CSharp", true);
            MethodInfo resetAll = arbiter.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.Static);
            MethodInfo setLayer = arbiter.GetMethod("SetLayer", BindingFlags.Public | BindingFlags.Static);
            MethodInfo clearLayer = arbiter.GetMethod("ClearLayer", BindingFlags.Public | BindingFlags.Static);
            MethodInfo compute = arbiter.GetMethod("ComputeEffectiveTimeScale", BindingFlags.Public | BindingFlags.Static);

            try
            {
                resetAll.Invoke(null, null);
                object modal = Enum.Parse(layerEnum, "ModalReward");
                object pause = Enum.Parse(layerEnum, "Pause");
                object slowMo = Enum.Parse(layerEnum, "BossDeathSlowMo");

                // Reward freezes to 0, then Pause opens (0), then Reward finishes while paused -> stays 0 until Pause closes -> returns to 1!
                setLayer.Invoke(null, new[] { modal, (object)0f });
                setLayer.Invoke(null, new[] { pause, (object)0f });
                clearLayer.Invoke(null, new[] { modal });
                Assert.That((float)compute.Invoke(null, null), Is.EqualTo(0f).Within(0.0001f));

                clearLayer.Invoke(null, new[] { pause });
                Assert.That((float)compute.Invoke(null, null), Is.EqualTo(1f).Within(0.0001f), "Closing pause must restore 1.0 instead of soft-locking at 0");

                // Pause overrides SlowMo cleanly and restores SlowMo when unpaused!
                setLayer.Invoke(null, new[] { slowMo, (object)0.18f });
                setLayer.Invoke(null, new[] { pause, (object)0f });
                Assert.That((float)compute.Invoke(null, null), Is.EqualTo(0f).Within(0.0001f));
                clearLayer.Invoke(null, new[] { pause });
                Assert.That((float)compute.Invoke(null, null), Is.EqualTo(0.18f).Within(0.0001f));
            }
            finally
            {
                resetAll.Invoke(null, null);
            }
        }

        [Test]
        public void ClearContaminationPreservesPurifyingResonanceReward()
        {
            GameObject go = new GameObject("ClearContamRewardTest");
            try
            {
                Component contam = go.AddComponent(Type.GetType(ContamTypeName, true));
                Invoke(contam, "ApplyPurifyingResonanceReward", 1.15f);
                float boosted = (float)GetProp(contam, "RecoveryCleanseAmount");

                Invoke(contam, "ApplyMinorContaminationHit", 0.50f);
                Invoke(contam, "ClearContamination");

                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0f).Within(0.0001f));
                Assert.That((float)GetProp(contam, "RecoveryCleanseAmount"), Is.EqualTo(boosted).Within(0.0001f), "ClearContamination must preserve earned mid-run rewards");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FinaleProceduralAudioClipsAreValidAndNonSilent()
        {
            Type synth = Type.GetType(SynthTypeName, true);
            string[] clips =
            {
                "GetPhaseTransitionCrackClip",
                "GetImmuneDeflectClip",
                "GetCoreBeamFireClip",
                "GetDesperationAlarmClip",
                "GetFinalHitBoomClip",
                "GetDeathCrumbleClip",
                "GetCoreExtinguishClip",
                "GetVictoryFanfareClip"
            };

            for (int i = 0; i < clips.Length; i++)
            {
                MethodInfo m = synth.GetMethod(clips[i], BindingFlags.Public | BindingFlags.Static);
                Assert.That(m, Is.Not.Null, clips[i]);
                AudioClip clip = (AudioClip)m.Invoke(null, null);
                Assert.That(clip, Is.Not.Null, clips[i]);
                Assert.That(clip.samples, Is.GreaterThan(100), clips[i]);

                float[] buf = new float[Mathf.Min(clip.samples, 2048)];
                clip.GetData(buf, 0);
                float peak = 0f;
                for (int s = 0; s < buf.Length; s++)
                    peak = Mathf.Max(peak, Mathf.Abs(buf[s]));
                Assert.That(peak, Is.GreaterThan(0.01f).And.LessThanOrEqualTo(1.01f), clips[i]);
            }
        }

        private static object Invoke(object instance, string method, params object[] args)
        {
            MethodInfo m = instance.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, method);
            return m.Invoke(instance, args);
        }

        private static object GetProp(object instance, string name)
        {
            PropertyInfo p = instance.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, name);
            return p.GetValue(instance);
        }
    }
}
