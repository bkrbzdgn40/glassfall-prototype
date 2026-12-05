using UnityEngine;

namespace Glassfall.Presentation
{
    [CreateAssetMenu(menuName = "Glassfall/Audio Bank", fileName = "GlassfallAudioBank")]
    public sealed class GlassfallAudioBank : ScriptableObject
    {
        [Header("Ambience")]
        public AudioClip rainOnGlassLoop;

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

        [Header("Combat & Run Feedback SFX")]
        public AudioClip linkConductionLoop;
        public AudioClip hunterTelegraph;
        public AudioClip hunterCommit;
        public AudioClip contaminationHit;
        public AudioClip cleanseResonance;
        public AudioClip encounterClear;
        public AudioClip windowStabilized;

        [Header("UI SFX")]
        public AudioClip cardHover;
        public AudioClip cardSelect;
    }
}
