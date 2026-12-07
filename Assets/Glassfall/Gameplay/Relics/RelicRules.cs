using System;
using UnityEngine;

namespace Glassfall.Gameplay.Relics
{
    public enum RelicId
    {
        None = 0,
        VaporShield = 1,
        VortexMagnet = 2,
        PrismFlash = 3,
        CryoNova = 4,
        FogWardenCore = 5,
        NeonSovereignCore = 6,
        StormHeartCore = 7
    }

    public readonly struct RelicSpec
    {
        public RelicSpec(
            RelicId id,
            bool isBossCore,
            int bossWorldIndex,
            float cooldownSeconds,
            string displayNameTr,
            string shortBadgeTr,
            string descriptionTr,
            Color accentColor)
        {
            Id = id;
            IsBossCore = isBossCore;
            BossWorldIndex = bossWorldIndex;
            CooldownSeconds = Mathf.Max(1f, cooldownSeconds);
            DisplayNameTr = displayNameTr;
            ShortBadgeTr = shortBadgeTr;
            DescriptionTr = descriptionTr;
            AccentColor = accentColor;
        }

        public RelicId Id { get; }
        public bool IsBossCore { get; }
        public int BossWorldIndex { get; }
        public float CooldownSeconds { get; }
        public string DisplayNameTr { get; }
        public string ShortBadgeTr { get; }
        public string DescriptionTr { get; }
        public Color AccentColor { get; }
    }

    public static class RelicRules
    {
        public const int SlotCount = 2;

        private static readonly RelicSpec[] AllSpecs =
        {
            new RelicSpec(
                RelicId.VaporShield,
                isBossCore: false,
                bossWorldIndex: -1,
                cooldownSeconds: 14f,
                displayNameTr: "BUHAR KALKANI",
                shortBadgeTr: "SAVUNMA",
                descriptionTr: "2.4sn dokunulmazlık verir ve %12 kirliliği anında arındırır.",
                accentColor: new Color(0.32f, 0.96f, 0.88f, 1f)),

            new RelicSpec(
                RelicId.VortexMagnet,
                isBossCore: false,
                bossWorldIndex: -1,
                cooldownSeconds: 11f,
                displayNameTr: "GİRDAP ÇEKİCİ",
                shortBadgeTr: "KÜTLE & ÇIĞ",
                descriptionTr: "Yakındaki damlaları toplar, +2.0 kütle ve +%25 Çığ şarjı verir, yakına hasar vurur.",
                accentColor: new Color(0.36f, 0.78f, 1f, 1f)),

            new RelicSpec(
                RelicId.PrismFlash,
                isBossCore: false,
                bossWorldIndex: -1,
                cooldownSeconds: 10f,
                displayNameTr: "PRİZMA PARLAMASI",
                shortBadgeTr: "IŞIN",
                descriptionTr: "Yatay ve dikey çapraz prizma ışını ateşler, camda ıslak iz bırakır.",
                accentColor: new Color(1f, 0.78f, 0.28f, 1f)),

            new RelicSpec(
                RelicId.CryoNova,
                isBossCore: false,
                bossWorldIndex: -1,
                cooldownSeconds: 12f,
                displayNameTr: "BUZ PATLAMASI",
                shortBadgeTr: "ALAN KONTROLÜ",
                descriptionTr: "Geniş buzul şok dalgasıyla düşmanları savurur ve etrafı sırılsıklam eder.",
                accentColor: new Color(0.62f, 0.94f, 1f, 1f)),

            new RelicSpec(
                RelicId.FogWardenCore,
                isBossCore: true,
                bossWorldIndex: 0,
                cooldownSeconds: 15f,
                displayNameTr: "BUĞU ÇEKİRDEĞİ",
                shortBadgeTr: "★ BOSS ÇEKİRDEĞİ",
                descriptionTr: "Arındırıcı sis novası: 6.5m alan hasarı, %22 arınma, 1.6sn koruma ve ıslak zemin.",
                accentColor: new Color(0.28f, 0.98f, 0.84f, 1f)),

            new RelicSpec(
                RelicId.NeonSovereignCore,
                isBossCore: true,
                bossWorldIndex: 1,
                cooldownSeconds: 13f,
                displayNameTr: "NEON ÇEKİRDEĞİ",
                shortBadgeTr: "★ BOSS ÇEKİRDEĞİ",
                descriptionTr: "4 yönlü yüksek voltajlı neon çapraz ışını ateşler ve +%45 Çığ şarjı kazandırır.",
                accentColor: new Color(1f, 0.34f, 0.90f, 1f)),

            new RelicSpec(
                RelicId.StormHeartCore,
                isBossCore: true,
                bossWorldIndex: 2,
                cooldownSeconds: 14f,
                displayNameTr: "FIRTINA ÇEKİRDEĞİ",
                shortBadgeTr: "★ FİNAL ÇEKİRDEĞİ",
                descriptionTr: "Çifte fırtına şimşeği novası (7.5m ağır hasar), +3.0 kütle ve 2.0sn koruma sağlar.",
                accentColor: new Color(1f, 0.80f, 0.24f, 1f))
        };

        private static readonly RelicId[] StandardPool =
        {
            RelicId.VaporShield,
            RelicId.VortexMagnet,
            RelicId.PrismFlash,
            RelicId.CryoNova
        };

        public static RelicSpec GetSpec(RelicId id)
        {
            for (int i = 0; i < AllSpecs.Length; i++)
            {
                if (AllSpecs[i].Id == id)
                    return AllSpecs[i];
            }

            return default;
        }

        public static RelicSpec[] GetAllSpecs()
        {
            RelicSpec[] copy = new RelicSpec[AllSpecs.Length];
            Array.Copy(AllSpecs, copy, AllSpecs.Length);
            return copy;
        }

        public static RelicId GetBossCoreForWorld(int worldIndex)
        {
            switch (Mathf.Clamp(worldIndex, 0, 2))
            {
                case 0: return RelicId.FogWardenCore;
                case 1: return RelicId.NeonSovereignCore;
                default: return RelicId.StormHeartCore;
            }
        }

        public static RelicId PickStandardRelic(int seed, RelicId excludeA = RelicId.None, RelicId excludeB = RelicId.None)
        {
            System.Random rng = new System.Random(unchecked(seed * 486187739 ^ 0x3D91F5));
            int start = rng.Next(StandardPool.Length);
            for (int offset = 0; offset < StandardPool.Length; offset++)
            {
                RelicId candidate = StandardPool[(start + offset) % StandardPool.Length];
                if (candidate != excludeA && candidate != excludeB)
                    return candidate;
            }

            return StandardPool[start];
        }
    }
}
