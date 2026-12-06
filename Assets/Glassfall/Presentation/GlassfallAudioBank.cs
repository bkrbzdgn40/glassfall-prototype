using UnityEngine;

namespace Glassfall.Presentation
{
    [CreateAssetMenu(menuName = "Glassfall/Audio Bank", fileName = "GlassfallAudioBank")]
    public sealed class GlassfallAudioBank : ScriptableObject
    {
        [Header("Ambience")]
        public AudioClip rainOnGlassLoop;

        [Header("Music")]
        public AudioClip mainMenuMusic;
        public AudioClip[] worldGameplayMusic = new AudioClip[3];
        public AudioClip[] worldBossMusic = new AudioClip[3];

        [Header("Droplet Core SFX")]
        public AudioClip[] collectPlips = new AudioClip[3];
        public AudioClip dropletPop;
        public AudioClip splitZap;
        public AudioClip remergeBlob;
        public AudioClip snapMergeBoom;

        [Header("Living Window & Signature SFX")]
        public AudioClip avalancheRush;
        public AudioClip wiperThunkSweep;
        public AudioClip prismBeamRefract;
        public AudioClip enemyShatter;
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

        [Header("Boss Signature SFX")]
        public AudioClip bossSealSlam;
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

        [Header("UI SFX")]
        public AudioClip cardHover;
        public AudioClip cardSelect;
    }
}
