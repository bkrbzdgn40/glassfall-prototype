using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class BossFairFightTests
    {
        private const string RulesTypeName =
            "Glassfall.Gameplay.Combat.BossFairFightRules, Assembly-CSharp";
        private const string HunterTypeName =
            "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string ContamTypeName =
            "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string SynthTypeName =
            "Glassfall.Presentation.BossAudioSynthesizer, Assembly-CSharp";
        private const string HitZoneTypeName =
            "Glassfall.Gameplay.Combat.BossHitZone, Assembly-CSharp";

        [Test]
        public void AllThreeWorldBossesDefineThreeMoveBodyMappedPatternsWithReadableWindups()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            MethodInfo getPattern = rules.GetMethod("GetPattern", BindingFlags.Public | BindingFlags.Static);
            Assert.That(getPattern, Is.Not.Null);

            string[] expectedKinds = { "Slam", "Throw", "Sweep" };

            for (int w = 0; w < 3; w++)
            {
                Array pattern = (Array)getPattern.Invoke(null, new object[] { w });
                Assert.That(pattern.Length, Is.EqualTo(3), $"World {w} boss should have 3-move chain");

                HashSet<string> answers = new HashSet<string>();
                HashSet<string> bodyParts = new HashSet<string>();

                for (int i = 0; i < 3; i++)
                {
                    object move = pattern.GetValue(i);
                    string kind = move.GetType().GetField("Kind").GetValue(move).ToString();
                    string bodyPart = move.GetType().GetField("SourceBodyPart").GetValue(move).ToString();
                    string answer = move.GetType().GetField("AnswerHint").GetValue(move).ToString();
                    float windup = (float)move.GetType().GetField("WindupSeconds").GetValue(move);

                    Assert.That(kind, Is.EqualTo(expectedKinds[i]), $"World {w} step {i} pattern order");
                    Assert.That(windup, Is.InRange(0.75f, 1.25f), $"World {w} step {i} windup must be ~1s fair tell");

                    answers.Add(answer);
                    bodyParts.Add(bodyPart);
                }

                // Step 1 & Step 4: Distinct body parts and distinct player answers per move!
                Assert.That(answers.Count, Is.EqualTo(3), $"World {w} moves should require 3 distinct player answers");
                Assert.That(bodyParts.Count, Is.EqualTo(3), $"World {w} moves should map to 3 distinct body parts");
            }
        }

        [Test]
        public void ForgivingHitboxesAreSmallerThanVisualWarningsAndHollowRingHasSafeEye()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            MethodInfo evalCircle = rules.GetMethod("EvaluateForgivingCircleHit", BindingFlags.Public | BindingFlags.Static);
            MethodInfo evalRing = rules.GetMethod("EvaluateForgivingHollowRingHit", BindingFlags.Public | BindingFlags.Static);
            MethodInfo evalArc = rules.GetMethod("EvaluateForgivingArcSweepHit", BindingFlags.Public | BindingFlags.Static);

            // Visual radius 2.0 -> grazing right at distance 1.98 (inside visual rim) is SAFE for the player!
            bool grazedEdge = (bool)evalCircle.Invoke(null, new object[] { new Vector2(1.98f, 0f), 0.30f, Vector2.zero, 2.0f });
            bool deadCenter = (bool)evalCircle.Invoke(null, new object[] { new Vector2(0.50f, 0f), 0.30f, Vector2.zero, 2.0f });
            Assert.That(grazedEdge, Is.False, "Outer edge graze should favor the player (Step 7)");
            Assert.That(deadCenter, Is.True, "Standing inside center of red warning should hit");

            // Hollow Storm Ring: inner safe eye (distance 1.1) is SAFE, outer ring (distance 2.8) hits!
            bool insideEye = (bool)evalRing.Invoke(null, new object[] { new Vector2(1.1f, 0f), 0.30f, Vector2.zero, 1.75f, 4.45f });
            bool insideRing = (bool)evalRing.Invoke(null, new object[] { new Vector2(2.8f, 0f), 0.30f, Vector2.zero, 1.75f, 4.45f });
            Assert.That(insideEye, Is.False, "Inner eye of Storm Ring must be safe (Step 4)");
            Assert.That(insideRing, Is.True, "Danger band of Storm Ring must hit");

            // Crescent Sweep: flanking behind boss (angle PI) is SAFE, standing in front (angle 0) hits!
            bool behindBoss = (bool)evalArc.Invoke(null, new object[] { new Vector2(-2.0f, 0f), 0.30f, Vector2.zero, 0f, 165f, 3.75f });
            bool inFront = (bool)evalArc.Invoke(null, new object[] { new Vector2(2.0f, 0f), 0.30f, Vector2.zero, 0f, 165f, 3.75f });
            Assert.That(behindBoss, Is.False, "Flanking behind crescent sweep must be safe (Step 4)");
            Assert.That(inFront, Is.True, "Standing directly in front of sweep must hit");
        }

        [Test]
        public void DodgeSafeFramesProtectPlayerFromContaminationDamage()
        {
            GameObject go = new GameObject("DodgeSafeFramesTest");
            try
            {
                Component contam = go.AddComponent(Type.GetType(ContamTypeName, true));
                MethodInfo grant = contam.GetType().GetMethod("GrantDodgeSafeFrames", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo hit = contam.GetType().GetMethod("ApplyMinorContaminationHit", BindingFlags.Public | BindingFlags.Instance);

                grant.Invoke(contam, new object[] { 0.34f });
                Assert.That((bool)GetProp(contam, "IsInDodgeSafeFrames"), Is.True);

                float val = (float)hit.Invoke(contam, new object[] { 0.25f });
                Assert.That(val, Is.EqualTo(0f).Within(0.0001f), "Safe frames must negate damage (Step 7)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WorldBossExecutesDeterministicPatternChainThenOpensPunishWindow()
        {
            GameObject go = new GameObject("BossPatternTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfg = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo step = hunter.GetType().GetMethod("StepBossFairFightForTest", BindingFlags.Public | BindingFlags.Instance);

                cfg.Invoke(hunter, new object[] { true, "BUĞU KORUYUCUSU", 2.0f, 1.38f, 0 });

                List<string> executedMoveKinds = new List<string>();
                string lastRecordedKey = string.Empty;
                bool sawWindup = false;
                bool sawMeteors = false;
                bool sawPunish = false;

                for (int i = 0; i < 400; i++)
                {
                    step.Invoke(hunter, new object[] { 0.05f, new Vector2(3.0f, -1.5f) });
                    string state = GetProp(hunter, "BossState").ToString();
                    int patternIdx = (int)GetProp(hunter, "BossPatternIndex");
                    object move = GetProp(hunter, "CurrentBossMove");
                    string moveKind = move.GetType().GetField("Kind").GetValue(move).ToString();

                    if (state == "Windup")
                    {
                        sawWindup = true;
                        if (moveKind == "Throw" && (int)GetProp(hunter, "ActiveMeteorCount") >= 3)
                            sawMeteors = true;
                    }
                    else if (state == "Execute")
                    {
                        string key = $"{patternIdx}:{moveKind}";
                        if (key != lastRecordedKey)
                        {
                            lastRecordedKey = key;
                            executedMoveKinds.Add(moveKind);
                        }
                    }
                    else if (state == "PunishWindow")
                    {
                        sawPunish = true;
                        break;
                    }
                }

                Assert.That(sawWindup, Is.True, "Boss must telegraph with Windup (Step 2)");
                Assert.That(sawMeteors, Is.True, "Throw phase must schedule multiple meteor strikes (Step 3 & 5)");
                Assert.That(executedMoveKinds, Is.EqualTo(new[] { "Slam", "Throw", "Sweep" }), "Pattern must execute in deterministic Slam -> Throw -> Sweep order (Step 6)");
                Assert.That(sawPunish, Is.True, "Boss must enter PunishWindow after chain finisher (Step 8)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WeakPointCoreCritsOutdamageArmorAndTriggerStaggerBreakForFreeDamage()
        {
            GameObject go = new GameObject("BossWeakPointStaggerTest");
            try
            {
                Component hunter = go.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfg = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo precisionDmg = hunter.GetType().GetMethod("ApplyBossPrecisionDamage", BindingFlags.Public | BindingFlags.Instance);
                Type hitZoneType = Type.GetType(HitZoneTypeName, true);
                object armorZone = Enum.Parse(hitZoneType, "Armor");
                object coreZone = Enum.Parse(hitZoneType, "CoreCrit");

                cfg.Invoke(hunter, new object[] { true, "NEON HÜKÜMDARI", 12.0f, 1.44f, 1 });

                float hpStart = (float)GetProp(hunter, "CurrentHealth");
                precisionDmg.Invoke(hunter, new object[] { 4.0f, armorZone, Vector2.zero, true });
                float armorLoss = hpStart - (float)GetProp(hunter, "CurrentHealth");
                float staggerAfterArmor = (float)GetProp(hunter, "BossStaggerCurrent");

                float hpBeforeCore = (float)GetProp(hunter, "CurrentHealth");
                precisionDmg.Invoke(hunter, new object[] { 4.0f, coreZone, Vector2.zero, true });
                float coreLoss = hpBeforeCore - (float)GetProp(hunter, "CurrentHealth");
                float staggerAfterCore = (float)GetProp(hunter, "BossStaggerCurrent");

                // Step 9: Core crits deal dramatically more damage and stagger than Armor hits
                Assert.That(coreLoss, Is.GreaterThan(armorLoss * 3.0f), "Core Crit must far outdamage Armored shell hit");
                Assert.That(staggerAfterCore, Is.GreaterThan(staggerAfterArmor + 20f), "Core Crit burst must significantly fill Stagger bar");

                // Step 10: Fill the rest of the Stagger bar -> BOOM -> Staggered state + free crit damage!
                precisionDmg.Invoke(hunter, new object[] { 6.0f, coreZone, Vector2.zero, true });
                precisionDmg.Invoke(hunter, new object[] { 6.0f, coreZone, Vector2.zero, true });
                precisionDmg.Invoke(hunter, new object[] { 6.0f, coreZone, Vector2.zero, true });
                Assert.That((bool)GetProp(hunter, "IsBossStaggered"), Is.True, "Filling stagger bar must trigger Staggered collapse");

                // Even an Armor-zone hit while Staggered deals guaranteed StaggerCrit free damage!
                float hpBeforeStaggerHit = (float)GetProp(hunter, "CurrentHealth");
                precisionDmg.Invoke(hunter, new object[] { 4.0f, armorZone, Vector2.zero, true });
                float staggerFreeLoss = hpBeforeStaggerHit - (float)GetProp(hunter, "CurrentHealth");
                Assert.That(staggerFreeLoss, Is.GreaterThan(coreLoss), "Staggered hits must deal guaranteed StaggerCrit free damage");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FairBossFightAudioClipsAreGeneratedAndNonSilent()
        {
            Type synth = Type.GetType(SynthTypeName, true);
            string[] clips =
            {
                "GetWindupTellClip",
                "GetSlamImpactClip",
                "GetSweepWhooshClip",
                "GetMeteorImpactClip",
                "GetArmorClinkClip",
                "GetCoreCritClip",
                "GetStaggerBreakClip",
                "GetClutchDodgeClip"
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

        private static object GetProp(object instance, string name)
        {
            PropertyInfo p = instance.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, name);
            return p.GetValue(instance);
        }
    }
}
