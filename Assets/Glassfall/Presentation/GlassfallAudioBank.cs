using System;
using Glassfall.Gameplay.Meta;
using UnityEngine;

namespace Glassfall.Presentation
{
    [Serializable]
    public struct LiquidFormAudioSet
    {
        public AudioClip collect;
        public AudioClip split;
        public AudioClip remerge;
        public AudioClip snapMergeBoom;
        public AudioClip conductionLoop;
    }

    [CreateAssetMenu(menuName = "Glassfall/Audio Bank", fileName = "GlassfallAudioBank")]
    public sealed class GlassfallAudioBank : ScriptableObject
    {
        [Header("Ambience")]
        public AudioClip rainOnGlassLoop;

        [Header("Music")]
        public AudioClip mainMenuMusic;
        public AudioClip[] worldGameplayMusic = new AudioClip[3];
        public AudioClip[] worldBossMusic = new AudioClip[3];

        [Header("Droplet Core SFX (Pure Water Default)")]
        public AudioClip[] collectPlips = new AudioClip[3];
        public AudioClip dropletPop;
        public AudioClip splitZap;
        public AudioClip remergeBlob;
        public AudioClip snapMergeBoom;

        [Header("Liquid Form Skin SFX (Indexed by LiquidFormId 0..4)")]
        public LiquidFormAudioSet[] skinAudioSets = new LiquidFormAudioSet[LiquidFormRules.FormCount];

        [Header("Living Window & Signature SFX")]
        public AudioClip avalancheRush;
        public AudioClip wiperThunkSweep;
        public AudioClip prismBeamRefract;
        public AudioClip enemyShatter;
        public AudioClip enemyShatterSpark;
        public AudioClip enemyShatterHeat;
        public AudioClip heatDryerCharge;
        public AudioClip heatDryerSizzle;
        public AudioClip heatDryerPulse;
        public AudioClip frostShellDeflect;
        public AudioClip frostShellCrack;
        public AudioClip prismSniperCharge;
        public AudioClip prismSniperFire;
        public AudioClip splitLeechDivide;
        public AudioClip splitLeechVaporize;
        public AudioClip eventGoldenDownpour;
        public AudioClip eventPressureFracture;
        public AudioClip eventGridSurge;
        public AudioClip eventCryoGale;
        public AudioClip morphTriCageHum;
        public AudioClip morphVolatileIgnite;
        public AudioClip morphSlingshotLaunch;
        public AudioClip morphOrbitSpin;
        public AudioClip synergyEvolutionUnlock;
        public AudioClip endlessLoopShatter;
        public AudioClip worldIntroSlide;
        public AudioClip worldIntroAwaken;
        public AudioClip symbolicKeyUnlock;
        public AudioClip lightningTelegraph;
        public AudioClip lightningStrike;

        [Header("Combat & Run Feedback SFX")]
        public AudioClip linkConductionLoop;
        public AudioClip hunterTelegraph;
        public AudioClip hunterCommit;
        public AudioClip contaminationHit;
        public AudioClip cleanseResonance;
        public AudioClip encounterClear;
        public AudioClip windowStabilized;
        public AudioClip defeatSting;

        [Header("Boss Signature & Elemental Barrier SFX")]
        public AudioClip bossSealSlam;
        public AudioClip[] bossSealWorldClips = new AudioClip[3];
        public AudioClip bossBarrierLoop;
        public AudioClip bossBarrierBounce;
        public AudioClip bossBarrierShatter;
        public AudioClip bossNameSlam;
        public AudioClip bossRoar;
        public AudioClip bossSlamImpact;
        public AudioClip bossSweepWhoosh;
        public AudioClip bossMeteorImpact;
        public AudioClip bossCoreBeam;
        public AudioClip bossStaggerBreak;
        public AudioClip bossPhaseCrack;
        public AudioClip bossFinalHitBoom;
        public AudioClip bossVictoryFanfare;

        [Header("UI & Main Menu Aquatic SFX")]
        public AudioClip[] menuBubblePops = new AudioClip[3];
        public AudioClip menuGlassRipple;
        public AudioClip menuUiWaterClick;
        public AudioClip menuUiWaterHover;
        public AudioClip cardHover;
        public AudioClip cardSelect;

        public LiquidFormAudioSet GetSkinAudioSet(LiquidFormId formId)
        {
            int idx = (int)formId;
            if (skinAudioSets != null && idx >= 0 && idx < skinAudioSets.Length)
                return skinAudioSets[idx];

            return default;
        }
    }
}
