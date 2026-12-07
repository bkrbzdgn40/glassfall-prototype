using System;
using UnityEngine;

namespace Glassfall.Presentation
{
    /// <summary>
    /// Synthesizes all 8-stage World Boss entrance and combat-feel audio clips
    /// procedurally at runtime (arena seal slam, sub-bass buildup rumble,
    /// bottom-to-top reveal drone, name-card slam, boss-bar fill ticks/lock,
    /// heavy slow low-drum boss music loop, ground-shaking footsteps, and boss roar).
    /// Cached cleanly in memory with zero external asset or image generation dependency.
    /// </summary>
    public static class BossAudioSynthesizer
    {
        private const int SampleRate = 44100;

        private static AudioClip _sealSlamClip;
        private static AudioClip _rumbleLoopClip;
        private static AudioClip _revealRiseClip;
        private static AudioClip _nameSlamClip;
        private static AudioClip _barTickClip;
        private static AudioClip _barLockClip;
        private static AudioClip _footstepThudClip;
        private static AudioClip _windupTellClip;
        private static AudioClip _slamImpactClip;
        private static AudioClip _sweepWhooshClip;
        private static AudioClip _meteorImpactClip;
        private static AudioClip _armorClinkClip;
        private static AudioClip _coreCritClip;
        private static AudioClip _staggerBreakClip;
        private static AudioClip _clutchDodgeClip;
        private static AudioClip _phaseTransitionCrackClip;
        private static AudioClip _immuneDeflectClip;
        private static AudioClip _coreBeamFireClip;
        private static AudioClip _desperationAlarmClip;
        private static AudioClip _finalHitBoomClip;
        private static AudioClip _deathCrumbleClip;
        private static AudioClip _coreExtinguishClip;
        private static AudioClip _victoryFanfareClip;
        private static readonly AudioClip[] BossRoarClips = new AudioClip[3];
        private static readonly AudioClip[] BossMusicClips = new AudioClip[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _sealSlamClip = null;
            _rumbleLoopClip = null;
            _revealRiseClip = null;
            _nameSlamClip = null;
            _barTickClip = null;
            _barLockClip = null;
            _footstepThudClip = null;
            _windupTellClip = null;
            _slamImpactClip = null;
            _sweepWhooshClip = null;
            _meteorImpactClip = null;
            _armorClinkClip = null;
            _coreCritClip = null;
            _staggerBreakClip = null;
            _clutchDodgeClip = null;
            _phaseTransitionCrackClip = null;
            _immuneDeflectClip = null;
            _coreBeamFireClip = null;
            _desperationAlarmClip = null;
            _finalHitBoomClip = null;
            _deathCrumbleClip = null;
            _coreExtinguishClip = null;
            _victoryFanfareClip = null;
            Array.Clear(BossRoarClips, 0, BossRoarClips.Length);
            Array.Clear(BossMusicClips, 0, BossMusicClips.Length);
        }

        public static AudioClip GetSealSlamClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossSealSlam != null)
                return bank.bossSealSlam;
            if (_sealSlamClip != null)
                return _sealSlamClip;

            const float duration = 0.88f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(101);

            float phase = 0f;
            float lpNoise = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;

                // Heavy sub-bass door/seal slam drop (115 Hz -> 34 Hz)
                float slamFreq = Mathf.Lerp(115f, 34f, Mathf.Pow(Mathf.Clamp01(t / 0.28f), 0.55f));
                phase += 2f * Mathf.PI * slamFreq / SampleRate;
                float slamEnv = Mathf.Exp(-t * 6.8f);
                float slam = Mathf.Sin(phase) * slamEnv * 0.78f;

                // Metallic glass lock clang
                float clangEnv = Mathf.Exp(-t * 14f);
                float clang = (Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.35f +
                               Mathf.Sin(2f * Mathf.PI * 527f * t) * 0.22f +
                               Mathf.Sin(2f * Mathf.PI * 842f * t) * 0.14f) * clangEnv;

                // Crumbling path / shattering glass debris cascade after impact
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise = Mathf.Lerp(lpNoise, white, 0.24f);
                float crumbleGate = t > 0.06f
                    ? Mathf.Exp(-(t - 0.06f) * 3.1f) * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 42f)))
                    : 0f;
                float crumble = (white - lpNoise) * crumbleGate * 0.36f + lpNoise * crumbleGate * 0.25f;

                float tailFade = 1f - SmoothStep(0.84f, 1f, u);
                data[i] = SoftClip((slam + clang + crumble) * tailFade);
            }

            _sealSlamClip = CreateClip("Boss_SealSlam", data);
            return _sealSlamClip;
        }

        public static AudioClip GetRumbleLoopClip()
        {
            if (_rumbleLoopClip != null)
                return _rumbleLoopClip;

            // Seamless 2.0s loop of deep ominous sub-bass rumble + subtle glass rattle
            const float duration = 2.0f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(202);

            float lp = 0f;
            float lp2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // Integer cycles over 2.0s for seamless looping!
                float sub = Mathf.Sin(2f * Mathf.PI * 42f * t) * 0.52f +
                            Mathf.Sin(2f * Mathf.PI * 63f * t) * 0.24f +
                            Mathf.Sin(2f * Mathf.PI * 28f * t) * 0.30f;
                float swell = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 1.0f * t);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.045f);
                lp2 = Mathf.Lerp(lp2, lp, 0.09f);
                float rattle = lp2 * 1.45f;

                data[i] = SoftClip((sub * swell + rattle) * 0.72f);
            }

            ApplyLoopCrossfade(data, 600);
            _rumbleLoopClip = CreateClip("Boss_BuildupRumble", data);
            return _rumbleLoopClip;
        }

        public static AudioClip GetRevealRiseClip()
        {
            if (_revealRiseClip != null)
                return _revealRiseClip;

            const float duration = 1.25f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];

            float phase1 = 0f;
            float phase2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;

                // Slowly climbing resonant bass/crystalline rise matching camera climb from feet to face
                float f1 = Mathf.Lerp(54f, 118f, u * u);
                float f2 = Mathf.Lerp(162f, 354f, u);
                phase1 += 2f * Mathf.PI * f1 / SampleRate;
                phase2 += 2f * Mathf.PI * f2 / SampleRate;

                float env = SmoothStep(0f, 0.14f, u) * (1f - SmoothStep(0.84f, 1f, u));
                float body = Mathf.Sin(phase1) * 0.56f + Mathf.Sin(phase1 * 2f) * 0.22f;
                float shimmer = Mathf.Sin(phase2) * (0.14f + 0.18f * u);
                data[i] = SoftClip((body + shimmer) * env * 0.85f);
            }

            _revealRiseClip = CreateClip("Boss_RevealRise", data);
            return _revealRiseClip;
        }

        public static AudioClip GetNameSlamClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossNameSlam != null)
                return bank.bossNameSlam;
            if (_nameSlamClip != null)
                return _nameSlamClip;

            const float duration = 0.78f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(404);

            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;

                // Cinema impact boom: punchy pitch drop + metallic brass overtone
                float f = Mathf.Lerp(165f, 38f, Mathf.Pow(Mathf.Clamp01(t / 0.18f), 0.45f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-t * 4.5f) * 0.92f;
                float brass = (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.28f +
                               Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.20f +
                               Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.14f) * Mathf.Exp(-t * 5.2f);

                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.35f);
                float transient = lp * Mathf.Exp(-t * 28f) * 0.55f;

                float tail = 1f - SmoothStep(0.82f, 1f, u);
                data[i] = SoftClip((boom + brass + transient) * tail);
            }

            _nameSlamClip = CreateClip("Boss_NameSlam", data);
            return _nameSlamClip;
        }

        public static AudioClip GetBarTickClip()
        {
            if (_barTickClip != null)
                return _barTickClip;

            const float duration = 0.055f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 62f);
                float tone = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * 1040f * t) * 0.28f;
                data[i] = SoftClip(tone * env * 0.72f);
            }

            _barTickClip = CreateClip("Boss_BarTick", data);
            return _barTickClip;
        }

        public static AudioClip GetBarLockClip()
        {
            if (_barLockClip != null)
                return _barLockClip;

            const float duration = 0.48f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float env = Mathf.Exp(-t * 6.5f) * (1f - SmoothStep(0.82f, 1f, u));
                float chord = Mathf.Sin(2f * Mathf.PI * 293.66f * t) * 0.42f +
                              Mathf.Sin(2f * Mathf.PI * 440.00f * t) * 0.30f +
                              Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.22f +
                              Mathf.Sin(2f * Mathf.PI * 73.42f * t) * 0.45f * Mathf.Exp(-t * 9f);
                data[i] = SoftClip(chord * env * 0.85f);
            }

            _barLockClip = CreateClip("Boss_BarLock", data);
            return _barLockClip;
        }

        public static AudioClip GetFootstepThudClip()
        {
            if (_footstepThudClip != null)
                return _footstepThudClip;

            const float duration = 0.36f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(707);

            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(92f, 34f, Mathf.Pow(Mathf.Clamp01(t / 0.16f), 0.5f));
                phase += 2f * Mathf.PI * f / SampleRate;

                float body = Mathf.Sin(phase) * Mathf.Exp(-t * 9.5f) * 0.88f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.12f);
                float grit = lp * Mathf.Exp(-t * 16f) * 0.42f;
                float tail = 1f - SmoothStep(0.80f, 1f, u);
                data[i] = SoftClip((body + grit) * tail);
            }

            _footstepThudClip = CreateClip("Boss_FootstepThud", data);
            return _footstepThudClip;
        }

        public static AudioClip GetBossRoarClip(int worldIndex)
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossRoar != null)
                return bank.bossRoar;

            int idx = Mathf.Clamp(worldIndex, 0, BossRoarClips.Length - 1);
            if (BossRoarClips[idx] != null)
                return BossRoarClips[idx];

            const float duration = 1.15f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(800 + idx * 37);

            float rootStart = idx == 0 ? 112f : idx == 1 ? 132f : 96f;
            float rootEnd = idx == 0 ? 44f : idx == 1 ? 52f : 36f;
            float crystalHz = idx == 0 ? 740f : idx == 1 ? 920f : 610f;

            float subPhase = 0f;
            float growlPhase = 0f;
            float lp = 0f;
            float bp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;

                float attack = SmoothStep(0f, 0.06f, u);
                float sustainDecay = Mathf.Exp(-Mathf.Max(0f, u - 0.12f) * 2.4f);
                float env = attack * sustainDecay * (1f - SmoothStep(0.85f, 1f, u));

                // Deep sub-bass roar drop + throaty modulation
                float fSub = Mathf.Lerp(rootStart, rootEnd, Mathf.Pow(u, 0.65f));
                float vibrato = 1f + 0.07f * Mathf.Sin(2f * Mathf.PI * 24f * t);
                subPhase += 2f * Mathf.PI * (fSub * vibrato) / SampleRate;
                growlPhase += 2f * Mathf.PI * (fSub * 2.02f) / SampleRate;

                float sub = Mathf.Sin(subPhase) * 0.70f;
                float growl = SoftClip(Mathf.Sin(growlPhase) * 1.55f + Mathf.Sin(subPhase * 3.01f) * 0.72f) * 0.32f;

                // Air blast + resonant crystal shriek overtone
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.18f);
                bp = Mathf.Lerp(bp, white - lp, 0.25f);
                float blast = (lp * 0.55f + bp * 0.45f) * (0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 19f * t));

                float crystal = Mathf.Sin(2f * Mathf.PI * crystalHz * (1f - 0.35f * u) * t) *
                                Mathf.Exp(-t * 3.2f) * 0.18f;

                data[i] = SoftClip((sub + growl + blast * 0.44f + crystal) * env * 0.96f);
            }

            BossRoarClips[idx] = CreateClip($"Boss_Roar_W{idx + 1}", data);
            return BossRoarClips[idx];
        }

        public static AudioClip GetBossMusicLoopClip(int worldIndex)
        {
            int idx = Mathf.Clamp(worldIndex, 0, BossMusicClips.Length - 1);
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null &&
                bank.worldBossMusic != null &&
                idx < bank.worldBossMusic.Length &&
                bank.worldBossMusic[idx] != null)
            {
                return bank.worldBossMusic[idx];
            }

            if (BossMusicClips[idx] != null)
                return BossMusicClips[idx];

            // Slow, heavy, imposing 68 BPM war-drum loop (16 beats = 4 bars = ~14.117s)
            const float bpm = 68f;
            const float beatDur = 60f / bpm;
            const int totalBeats = 16;
            float duration = beatDur * totalBeats;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(600 + idx * 53);

            // World-flavored minor root (D1 = 36.71Hz, C#1 = 34.65Hz, C1 = 32.70Hz)
            float droneRoot = idx == 0 ? 36.71f : idx == 1 ? 38.89f : 32.70f;
            float droneFifth = droneRoot * 1.5f;
            float droneMinor = droneRoot * 2.378f; // minor third an octave up

            // Step 1: Dark ominous bass drone bed with warm low-mid octave harmonics (73-147 Hz) audible on laptop speakers!
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float barLfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * (t / (beatDur * 4f)));
                float drone = Mathf.Sin(2f * Mathf.PI * droneRoot * t) * 0.18f +
                              Mathf.Sin(2f * Mathf.PI * droneRoot * 2f * t) * 0.20f +
                              Mathf.Sin(2f * Mathf.PI * droneFifth * 2f * t) * 0.12f +
                              Mathf.Sin(2f * Mathf.PI * droneRoot * 4f * t) * 0.065f +
                              Mathf.Sin(2f * Mathf.PI * droneMinor * 2f * t) * 0.042f * barLfo;
                data[i] = drone * barLfo;
            }

            // Step 2: Distinct per-world war drum patterns (World 1: Heavy Fog Taiko, World 2: Syncopated Neon Pulse, World 3: Storm Triplet Assault)
            for (int bar = 0; bar < 4; bar++)
            {
                float barStart = bar * 4f * beatDur;
                if (idx == 0)
                {
                    StampWarDrum(data, barStart + 0.0f * beatDur, 88f, 44f, 0.54f, 0.82f, rng);
                    StampWarDrum(data, barStart + 1.5f * beatDur, 76f, 46f, 0.34f, 0.46f, rng);
                    StampWarDrum(data, barStart + 2.0f * beatDur, 102f, 48f, 0.44f, 0.68f, rng);
                    StampWarDrum(data, barStart + 3.0f * beatDur, 80f, 44f, 0.36f, 0.50f, rng);
                    if (bar == 1 || bar == 3)
                        StampWarDrum(data, barStart + 3.5f * beatDur, 94f, 48f, 0.30f, 0.44f, rng);
                }
                else if (idx == 1)
                {
                    // World 2 Neon Sovereign: driving syncopated cyber-tom groove
                    StampWarDrum(data, barStart + 0.0f * beatDur, 104f, 48f, 0.42f, 0.80f, rng);
                    StampWarDrum(data, barStart + 0.75f * beatDur, 128f, 58f, 0.24f, 0.42f, rng);
                    StampWarDrum(data, barStart + 1.5f * beatDur, 96f, 46f, 0.32f, 0.58f, rng);
                    StampWarDrum(data, barStart + 2.5f * beatDur, 114f, 52f, 0.34f, 0.66f, rng);
                    StampWarDrum(data, barStart + 3.25f * beatDur, 134f, 60f, 0.24f, 0.46f, rng);
                }
                else
                {
                    // World 3 Storm Apex: relentless thunderous storm marches
                    StampWarDrum(data, barStart + 0.0f * beatDur, 92f, 40f, 0.56f, 0.86f, rng);
                    StampWarDrum(data, barStart + 1.0f * beatDur, 82f, 42f, 0.36f, 0.54f, rng);
                    StampWarDrum(data, barStart + 2.0f * beatDur, 108f, 44f, 0.48f, 0.76f, rng);
                    StampWarDrum(data, barStart + 2.66f * beatDur, 96f, 46f, 0.28f, 0.48f, rng);
                    StampWarDrum(data, barStart + 3.33f * beatDur, 112f, 48f, 0.28f, 0.54f, rng);
                }

                // Distant cold metallic anvil / glass chime accent on bar 1 & bar 3 downbeats
                if (bar == 0 || bar == 2)
                {
                    float chimePitch = bar == 0 ? droneRoot * 8f : droneFifth * 6f;
                    StampDarkChime(data, barStart, chimePitch, 1.35f, 0.16f);
                }
            }

            // Soft-clip master mix cleanly
            for (int i = 0; i < count; i++)
                data[i] = SoftClip(data[i] * 0.84f);

            ApplyLoopCrossfade(data, 2048);
            BossMusicClips[idx] = CreateClip($"Boss_WarDrums_W{idx + 1}", data);
            return BossMusicClips[idx];
        }

        public static AudioClip GetWindupTellClip()
        {
            if (_windupTellClip != null)
                return _windupTellClip;

            const float duration = 0.55f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(180f, 520f, u * u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = SmoothStep(0f, 0.12f, u) * (1f - SmoothStep(0.80f, 1f, u));
                float tone = Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 1.5f) * 0.24f;
                data[i] = SoftClip(tone * env * 0.72f);
            }

            _windupTellClip = CreateClip("Boss_WindupTell", data);
            return _windupTellClip;
        }

        public static AudioClip GetSlamImpactClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossSlamImpact != null)
                return bank.bossSlamImpact;
            if (_slamImpactClip != null)
                return _slamImpactClip;

            const float duration = 0.50f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(901);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(140f, 32f, Mathf.Pow(Mathf.Clamp01(t / 0.18f), 0.45f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 6.5f) * 0.92f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.28f);
                float crunch = lp * Mathf.Exp(-t * 16f) * 0.55f;
                float tail = 1f - SmoothStep(0.80f, 1f, u);
                data[i] = SoftClip((thud + crunch) * tail);
            }

            _slamImpactClip = CreateClip("Boss_SlamImpact", data);
            return _slamImpactClip;
        }

        public static AudioClip GetSweepWhooshClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossSweepWhoosh != null)
                return bank.bossSweepWhoosh;
            if (_sweepWhooshClip != null)
                return _sweepWhooshClip;

            const float duration = 0.44f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(902);
            float lp = 0f;
            float bp = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(u * Mathf.PI);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, Mathf.Lerp(0.06f, 0.34f, env));
                bp = Mathf.Lerp(bp, n - lp, 0.25f);
                float f = Mathf.Lerp(260f, 110f, u);
                phase += 2f * Mathf.PI * f / SampleRate;
                float air = (lp * 0.48f + bp * 0.52f) * 0.85f + Mathf.Sin(phase) * 0.25f;
                data[i] = SoftClip(air * env * 0.90f);
            }

            _sweepWhooshClip = CreateClip("Boss_SweepWhoosh", data);
            return _sweepWhooshClip;
        }

        public static AudioClip GetMeteorImpactClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossMeteorImpact != null)
                return bank.bossMeteorImpact;
            if (_meteorImpactClip != null)
                return _meteorImpactClip;

            const float duration = 0.34f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(903);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(240f, 52f, Mathf.Pow(Mathf.Clamp01(t / 0.11f), 0.5f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float punch = Mathf.Sin(phase) * Mathf.Exp(-t * 11f) * 0.78f;
                float crystal = Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-t * 24f) * 0.25f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.36f);
                float crack = (n - lp) * Mathf.Exp(-t * 22f) * 0.45f;
                float tail = 1f - SmoothStep(0.78f, 1f, u);
                data[i] = SoftClip((punch + crystal + crack) * tail);
            }

            _meteorImpactClip = CreateClip("Boss_MeteorImpact", data);
            return _meteorImpactClip;
        }

        public static AudioClip GetArmorClinkClip()
        {
            if (_armorClinkClip != null)
                return _armorClinkClip;

            const float duration = 0.14f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 34f);
                float dull = Mathf.Sin(2f * Mathf.PI * 245f * t) * 0.48f +
                             Mathf.Sin(2f * Mathf.PI * 391f * t) * 0.28f;
                data[i] = SoftClip(dull * env * 0.65f);
            }

            _armorClinkClip = CreateClip("Boss_ArmorClink", data);
            return _armorClinkClip;
        }

        public static AudioClip GetCoreCritClip()
        {
            if (_coreCritClip != null)
                return _coreCritClip;

            const float duration = 0.24f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 15f);
                float ping = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.50f +
                             Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.36f +
                             Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.22f;
                data[i] = SoftClip(ping * env * 0.85f);
            }

            _coreCritClip = CreateClip("Boss_CoreCrit", data);
            return _coreCritClip;
        }

        public static AudioClip GetStaggerBreakClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossStaggerBreak != null)
                return bank.bossStaggerBreak;
            if (_staggerBreakClip != null)
                return _staggerBreakClip;

            const float duration = 0.92f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(907);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(190f, 34f, Mathf.Pow(Mathf.Clamp01(t / 0.24f), 0.42f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-t * 3.8f) * 0.95f;
                float shatterChord = (Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.32f +
                                      Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.28f +
                                      Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * 0.22f) * Mathf.Exp(-t * 5.2f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.30f);
                float burst = (n - lp) * Mathf.Exp(-t * 11f) * 0.48f;
                float tail = 1f - SmoothStep(0.84f, 1f, u);
                data[i] = SoftClip((boom + shatterChord + burst) * tail * 1.05f);
            }

            _staggerBreakClip = CreateClip("Boss_StaggerBreak", data);
            return _staggerBreakClip;
        }

        public static AudioClip GetClutchDodgeClip()
        {
            if (_clutchDodgeClip != null)
                return _clutchDodgeClip;

            const float duration = 0.22f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(540f, 1280f, u);
                phase += 2f * Mathf.PI * f / SampleRate;
                float env = SmoothStep(0f, 0.14f, u) * Mathf.Exp(-t * 14f);
                float shimmer = Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 1.5f) * 0.25f;
                data[i] = SoftClip(shimmer * env * 0.78f);
            }

            _clutchDodgeClip = CreateClip("Boss_ClutchDodge", data);
            return _clutchDodgeClip;
        }

        public static AudioClip GetPhaseTransitionCrackClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossPhaseCrack != null)
                return bank.bossPhaseCrack;
            if (_phaseTransitionCrackClip != null)
                return _phaseTransitionCrackClip;

            const float duration = 1.25f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(1001);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(150f, 30f, Mathf.Pow(Mathf.Clamp01(t / 0.45f), 0.5f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float quake = Mathf.Sin(phase) * Mathf.Exp(-t * 2.2f) * 0.85f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.22f);
                float shatter = (n - lp) * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 28f))) * Mathf.Exp(-t * 1.9f) * 0.52f;
                float tail = 1f - SmoothStep(0.84f, 1f, u);
                data[i] = SoftClip((quake + shatter) * tail);
            }

            _phaseTransitionCrackClip = CreateClip("Boss_PhaseTransitionCrack", data);
            return _phaseTransitionCrackClip;
        }

        public static AudioClip GetImmuneDeflectClip()
        {
            if (_immuneDeflectClip != null)
                return _immuneDeflectClip;

            const float duration = 0.16f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 28f);
                float ping = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.45f +
                             Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.30f;
                data[i] = SoftClip(ping * env * 0.65f);
            }

            _immuneDeflectClip = CreateClip("Boss_ImmuneDeflect", data);
            return _immuneDeflectClip;
        }

        public static AudioClip GetCoreBeamFireClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossCoreBeam != null)
                return bank.bossCoreBeam;
            if (_coreBeamFireClip != null)
                return _coreBeamFireClip;

            const float duration = 1.40f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(1003);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float env = SmoothStep(0f, 0.06f, u) * (1f - SmoothStep(0.82f, 1f, u));
                float freq = 148f + 16f * Mathf.Sin(2f * Mathf.PI * 9f * t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float beam = SoftClip(Mathf.Sin(phase) * 1.45f + Mathf.Sin(phase * 3f) * 0.58f) * 0.55f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.30f);
                float sizzle = (n - lp) * 0.30f;
                data[i] = SoftClip((beam + sizzle) * env * 0.85f);
            }

            _coreBeamFireClip = CreateClip("Boss_CoreBeamFire", data);
            return _coreBeamFireClip;
        }

        public static AudioClip GetDesperationAlarmClip()
        {
            if (_desperationAlarmClip != null)
                return _desperationAlarmClip;

            const float duration = 0.85f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(260f, 760f, u * u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float pulse = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 10f * t);
                float env = SmoothStep(0f, 0.08f, u) * (1f - SmoothStep(0.84f, 1f, u));
                data[i] = SoftClip((Mathf.Sin(phase) * 0.60f + Mathf.Sin(phase * 1.5f) * 0.25f) * pulse * env * 0.85f);
            }

            _desperationAlarmClip = CreateClip("Boss_DesperationAlarm", data);
            return _desperationAlarmClip;
        }

        public static AudioClip GetFinalHitBoomClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossFinalHitBoom != null)
                return bank.bossFinalHitBoom;
            if (_finalHitBoomClip != null)
                return _finalHitBoomClip;

            const float duration = 1.10f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(1009);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(220f, 28f, Mathf.Pow(Mathf.Clamp01(t / 0.34f), 0.40f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float drop = Mathf.Sin(phase) * Mathf.Exp(-t * 2.9f) * 0.98f;
                float flashChime = (Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.28f +
                                    Mathf.Sin(2f * Mathf.PI * 1567.98f * t) * 0.20f) * Mathf.Exp(-t * 6.5f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.25f);
                float crack = (n - lp) * Mathf.Exp(-t * 14f) * 0.55f;
                float tail = 1f - SmoothStep(0.84f, 1f, u);
                data[i] = SoftClip((drop + flashChime + crack) * tail * 1.12f);
            }

            _finalHitBoomClip = CreateClip("Boss_FinalHitBoom", data);
            return _finalHitBoomClip;
        }

        public static AudioClip GetDeathCrumbleClip()
        {
            if (_deathCrumbleClip != null)
                return _deathCrumbleClip;

            const float duration = 0.42f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(1010);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(110f, 42f, u);
                phase += 2f * Mathf.PI * f / SampleRate;
                float rock = Mathf.Sin(phase) * Mathf.Exp(-t * 8.5f) * 0.72f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.30f);
                float shards = (n - lp) * Mathf.Exp(-t * 11f) * 0.52f;
                float tail = 1f - SmoothStep(0.76f, 1f, u);
                data[i] = SoftClip((rock + shards) * tail);
            }

            _deathCrumbleClip = CreateClip("Boss_DeathCrumble", data);
            return _deathCrumbleClip;
        }

        public static AudioClip GetCoreExtinguishClip()
        {
            if (_coreExtinguishClip != null)
                return _coreExtinguishClip;

            const float duration = 0.72f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float f = Mathf.Lerp(680f, 130f, Mathf.Pow(u, 0.72f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float env = SmoothStep(0f, 0.08f, u) * Mathf.Exp(-u * 2.8f) * (1f - SmoothStep(0.84f, 1f, u));
                float tone = Mathf.Sin(phase) * 0.62f + Mathf.Sin(phase * 2.0f) * 0.20f;
                data[i] = SoftClip(tone * env * 0.82f);
            }

            _coreExtinguishClip = CreateClip("Boss_CoreExtinguish", data);
            return _coreExtinguishClip;
        }

        public static AudioClip GetVictoryFanfareClip()
        {
            GlassfallAudioBank bank = GlassfallAudioDirector.ActiveBank;
            if (bank != null && bank.bossVictoryFanfare != null)
                return bank.bossVictoryFanfare;
            if (_victoryFanfareClip != null)
                return _victoryFanfareClip;

            const float duration = 1.60f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];

            // Warm triumphant major chord arpeggio swell (D4 - F#4 - A4 - D5)
            float[] freqs = { 293.66f, 369.99f, 440.00f, 587.33f };
            float[] starts = { 0.00f, 0.09f, 0.18f, 0.28f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float mix = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    if (t < starts[n]) continue;
                    float lt = t - starts[n];
                    float env = SmoothStep(0f, 0.03f, lt) * Mathf.Exp(-lt * 1.85f);
                    mix += (Mathf.Sin(2f * Mathf.PI * freqs[n] * lt) * 0.45f +
                            Mathf.Sin(2f * Mathf.PI * freqs[n] * 2f * lt) * 0.16f) * env;
                }
                float tail = 1f - SmoothStep(0.86f, 1f, u);
                data[i] = SoftClip(mix * tail * 0.80f);
            }

            _victoryFanfareClip = CreateClip("Boss_VictoryFanfare", data);
            return _victoryFanfareClip;
        }

        private static void StampWarDrum(
            float[] buffer,
            float startSec,
            float startFreq,
            float endFreq,
            float durationSec,
            float gain,
            System.Random rng)
        {
            int startSample = Mathf.FloorToInt(startSec * SampleRate);
            int length = Mathf.CeilToInt(durationSec * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < length; i++)
            {
                int idx = (startSample + i) % buffer.Length;
                if (idx < 0)
                    continue;

                float t = i / (float)SampleRate;
                float u = t / durationSec;
                float f = Mathf.Lerp(startFreq, endFreq, Mathf.Pow(Mathf.Clamp01(t / 0.14f), 0.48f));
                phase += 2f * Mathf.PI * f / SampleRate;

                float env = Mathf.Exp(-t * 5.8f) * (1f - SmoothStep(0.82f, 1f, u));
                float skin = Mathf.Sin(phase) + Mathf.Sin(phase * 1.52f) * 0.22f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.16f);
                float beater = lp * Mathf.Exp(-t * 36f) * 0.42f;

                buffer[idx] += (skin * env + beater) * gain * 0.72f;
            }
        }

        private static void StampDarkChime(
            float[] buffer,
            float startSec,
            float freq,
            float durationSec,
            float gain)
        {
            int startSample = Mathf.FloorToInt(startSec * SampleRate);
            int length = Mathf.CeilToInt(durationSec * SampleRate);
            for (int i = 0; i < length; i++)
            {
                int idx = (startSample + i) % buffer.Length;
                if (idx < 0)
                    continue;

                float t = i / (float)SampleRate;
                float env = SmoothStep(0f, 0.015f, t) * Mathf.Exp(-t * 2.6f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2.756f * t) * 0.28f;
                buffer[idx] += tone * env * gain;
            }
        }

        private static void ApplyLoopCrossfade(float[] data, int fadeSamples)
        {
            int n = Mathf.Min(fadeSamples, data.Length / 4);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float fadeIn = t;
                float fadeOut = 1f - t;
                int tailIdx = data.Length - n + i;
                float blended = data[i] * fadeIn + data[tailIdx] * fadeOut;
                data[i] = blended;
                data[tailIdx] = blended;
            }
        }

        private static AudioClip CreateClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float SoftClip(float x)
        {
            return (float)Math.Tanh(x);
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
