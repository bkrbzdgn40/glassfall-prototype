using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class BossEntranceDirectorTests
    {
        private const string TimelineTypeName =
            "Glassfall.Presentation.BossEntranceTimeline, Assembly-CSharp";
        private const string DirectorTypeName =
            "Glassfall.Presentation.BossEncounterDirector, Assembly-CSharp";
        private const string SynthTypeName =
            "Glassfall.Presentation.BossAudioSynthesizer, Assembly-CSharp";
        private const string HunterTypeName =
            "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";

        [Test]
        public void TimelineAdvancesMonotonicallyThroughAllEightBossStages()
        {
            Type timeline = Type.GetType(TimelineTypeName, true);
            MethodInfo eval = timeline.GetMethod(
                "EvaluateStage",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(eval, Is.Not.Null);

            string[] expectedOrder =
            {
                "NoWayBack",
                "BuildUp",
                "Reveal",
                "NameCard",
                "BossBarFill",
                "ScaleAdvance",
                "Roar",
                "ActiveFight"
            };

            int seenIndex = -1;
            float totalDur = (float)timeline.GetField("TotalIntroDuration").GetRawConstantValue();
            float musicKick = (float)timeline.GetField("MusicKickTime").GetRawConstantValue();

            Assert.That(totalDur, Is.GreaterThan(5.0f));
            Assert.That(musicKick, Is.GreaterThan(3.5f).And.LessThan(totalDur));

            for (float t = 0f; t <= totalDur + 0.25f; t += 0.05f)
            {
                object[] args = { t, 0f };
                string stageName = eval.Invoke(null, args).ToString();
                float stageT = (float)args[1];

                Assert.That(stageT, Is.InRange(0f, 1f));

                int idx = Array.IndexOf(expectedOrder, stageName);
                Assert.That(idx, Is.GreaterThanOrEqualTo(0), $"Unexpected stage {stageName}");
                Assert.That(idx, Is.GreaterThanOrEqualTo(seenIndex), "Timeline regressed backwards");
                seenIndex = idx;
            }

            Assert.That(seenIndex, Is.EqualTo(expectedOrder.Length - 1),
                "Timeline did not reach ActiveFight after TotalIntroDuration");
        }

        [Test]
        public void NameCardSlamStartsHugeAndSettlesToUnityScale()
        {
            Type timeline = Type.GetType(TimelineTypeName, true);
            MethodInfo slamScale = timeline.GetMethod(
                "EvaluateNameCardSlamScale",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(slamScale, Is.Not.Null);

            float atStart = (float)slamScale.Invoke(null, new object[] { 0f });
            float atImpact = (float)slamScale.Invoke(null, new object[] { 0.16f });
            float atHold = (float)slamScale.Invoke(null, new object[] { 0.50f });

            Assert.That(atStart, Is.GreaterThan(2.0f));
            Assert.That(atImpact, Is.LessThan(1.0f));
            Assert.That(atHold, Is.EqualTo(1.0f).Within(0.001f));
        }

        [Test]
        public void BossBarFillStartsEmptyAndFillsCompletelyToFull()
        {
            Type timeline = Type.GetType(TimelineTypeName, true);
            MethodInfo barFill = timeline.GetMethod(
                "EvaluateBarFill01",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(barFill, Is.Not.Null);

            float atStart = (float)barFill.Invoke(null, new object[] { 0.05f });
            float mid = (float)barFill.Invoke(null, new object[] { 0.50f });
            float atEnd = (float)barFill.Invoke(null, new object[] { 0.95f });

            Assert.That(atStart, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(mid, Is.GreaterThan(0.25f).And.LessThan(0.95f));
            Assert.That(atEnd, Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void ProceduralBossAudioSynthesizerGeneratesValidNonSilentClips()
        {
            Type synth = Type.GetType(SynthTypeName, true);

            string[] zeroArgClips =
            {
                "GetSealSlamClip",
                "GetRumbleLoopClip",
                "GetRevealRiseClip",
                "GetNameSlamClip",
                "GetBarTickClip",
                "GetBarLockClip",
                "GetFootstepThudClip"
            };

            for (int i = 0; i < zeroArgClips.Length; i++)
            {
                MethodInfo m = synth.GetMethod(zeroArgClips[i], BindingFlags.Public | BindingFlags.Static);
                Assert.That(m, Is.Not.Null, zeroArgClips[i]);
                AudioClip clip = (AudioClip)m.Invoke(null, null);
                AssertValidClip(clip, zeroArgClips[i]);
            }

            MethodInfo roarM = synth.GetMethod("GetBossRoarClip", BindingFlags.Public | BindingFlags.Static);
            MethodInfo musicM = synth.GetMethod("GetBossMusicLoopClip", BindingFlags.Public | BindingFlags.Static);
            for (int w = 0; w < 3; w++)
            {
                AssertValidClip((AudioClip)roarM.Invoke(null, new object[] { w }), $"Roar_W{w}");
                AssertValidClip((AudioClip)musicM.Invoke(null, new object[] { w }), $"Music_W{w}");
            }
        }

        [Test]
        public void BossDirectorLocksBossDuringIntroAndReleasesOnSkipOrFinish()
        {
            GameObject bossGo = new GameObject("BossEntranceTest_Boss");
            GameObject directorGo = new GameObject("BossEntranceTest_Director");
            try
            {
                Component hunter = bossGo.AddComponent(Type.GetType(HunterTypeName, true));
                MethodInfo cfgBoss = hunter.GetType().GetMethod("ConfigureBossTier", BindingFlags.Public | BindingFlags.Instance);
                cfgBoss.Invoke(hunter, new object[] { true, "BUĞU KORUYUCUSU", 1.6f, 1.38f, 0 });

                Component director = directorGo.AddComponent(Type.GetType(DirectorTypeName, true));
                MethodInfo begin = director.GetType().GetMethod("BeginBossEntrance", BindingFlags.Public | BindingFlags.Instance);
                bool callbackFired = false;
                Action onComplete = () => callbackFired = true;

                begin.Invoke(director, new object[] { hunter, null, null, 0, onComplete });

                Assert.That((bool)GetProp(hunter, "IsBossIntroLocked"), Is.True);
                Assert.That((bool)GetProp(director, "IsSealActive"), Is.True);
                Assert.That((bool)GetProp(director, "ShouldShowBossBar"), Is.False);
                Assert.That(GetProp(director, "CurrentStage").ToString(), Is.EqualTo("NoWayBack"));

                // Boss cannot take damage while locked in intro
                float hpBefore = (float)GetProp(hunter, "Health01");
                MethodInfo dmg = hunter.GetType().GetMethod("ApplyLinkDamage", BindingFlags.Public | BindingFlags.Instance);
                dmg.Invoke(hunter, new object[] { 5f });
                Assert.That((float)GetProp(hunter, "Health01"), Is.EqualTo(hpBefore).Within(0.0001f));

                // Skip intro cleanly unlocks boss, shows boss bar, and invokes callback
                MethodInfo skip = director.GetType().GetMethod("SkipIntroToActiveFight", BindingFlags.Public | BindingFlags.Instance);
                skip.Invoke(director, null);

                Assert.That(callbackFired, Is.True);
                Assert.That((bool)GetProp(hunter, "IsBossIntroLocked"), Is.False);
                Assert.That((bool)GetProp(director, "ShouldShowBossBar"), Is.True);
                Assert.That(GetProp(director, "CurrentStage").ToString(), Is.EqualTo("ActiveFight"));

                // Ending encounter clears seal cleanly
                MethodInfo end = director.GetType().GetMethod("EndBossEncounter", BindingFlags.Public | BindingFlags.Instance);
                end.Invoke(director, new object[] { true });
                Assert.That((bool)GetProp(director, "IsSealActive"), Is.False);
                Assert.That(GetProp(director, "CurrentStage").ToString(), Is.EqualTo("Inactive"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(directorGo);
                UnityEngine.Object.DestroyImmediate(bossGo);
            }
        }

        private static void AssertValidClip(AudioClip clip, string label)
        {
            Assert.That(clip, Is.Not.Null, $"{label} was null");
            Assert.That(clip.samples, Is.GreaterThan(100), $"{label} had too few samples");
            float[] buf = new float[Mathf.Min(clip.samples, 4096)];
            clip.GetData(buf, 0);
            float peak = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float a = Mathf.Abs(buf[i]);
                if (a > peak) peak = a;
                Assert.That(float.IsNaN(buf[i]) || float.IsInfinity(buf[i]), Is.False, $"{label} contains NaN/Inf");
            }
            Assert.That(peak, Is.GreaterThan(0.01f).And.LessThanOrEqualTo(1.01f), $"{label} peak amplitude out of range: {peak}");
        }

        private static object GetProp(object instance, string name)
        {
            PropertyInfo p = instance.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, name);
            return p.GetValue(instance);
        }
    }
}
