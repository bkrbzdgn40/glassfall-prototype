using System;
using UnityEngine;

namespace Glassfall.Gameplay.Builds
{
    public enum LinkMorphId
    {
        None = 0,
        TriPrismAnchor = 1,
        VolatileTrail = 2,
        SlingshotTether = 3,
        EchoOrbit = 4
    }

    public readonly struct LinkMorphSpec
    {
        public LinkMorphSpec(
            LinkMorphId id,
            string displayNameTr,
            string taglineTr,
            string detailTr,
            Color accentColor,
            string badgeSymbol)
        {
            Id = id;
            DisplayNameTr = displayNameTr;
            TaglineTr = taglineTr;
            DetailTr = detailTr;
            AccentColor = accentColor;
            BadgeSymbol = badgeSymbol;
        }

        public LinkMorphId Id { get; }
        public string DisplayNameTr { get; }
        public string TaglineTr { get; }
        public string DetailTr { get; }
        public Color AccentColor { get; }
        public string BadgeSymbol { get; }
    }

    public static class LinkMorphRules
    {
        public const int MorphCount = 4;

        private static readonly LinkMorphSpec[] Specs =
        {
            new LinkMorphSpec(
                LinkMorphId.TriPrismAnchor,
                "ÜÇGEN KAFES",
                "3. Kristal Çapa · Kapalı Alan",
                "Bölündüğünde eski noktada sabit bir çapa bırakır. Üçgenin içine hapsedilen düşmanlar şok alır; kapanış birleşmesi ağır patlama yapar.",
                new Color(0.42f, 0.88f, 1.00f, 1f),
                "△"),
            new LinkMorphSpec(
                LinkMorphId.VolatileTrail,
                "SİMYA İZİ",
                "Islak İzi Zincirleme Patlat",
                "Bağ kendi ıslak izinden geçtiğinde bağlı tüm ıslak cepler zincirleme ağır elektrik patlamasına tutuşur.",
                new Color(0.28f, 0.98f, 0.74f, 1f),
                "⚡"),
            new LinkMorphSpec(
                LinkMorphId.SlingshotTether,
                "SAPAN GERİLİMİ",
                "Gerilimli Langırt Fırlaması",
                "Geniş mesafeden hızlı birleştiğinde damla sapan gibi fırlar, çarptığı düşmanları cam kenarına savuran ağır darbe vurur.",
                new Color(1.00f, 0.76f, 0.26f, 1f),
                "➤"),
            new LinkMorphSpec(
                LinkMorphId.EchoOrbit,
                "YANKI AYNA",
                "Hızlanan Yörünge Bıçağı",
                "Ayna damlası zıt gitmek yerine ana damlanın etrafında döner; durunca açılır, hızlanınca daralıp bıçak gibi etrafı biçer.",
                new Color(0.84f, 0.48f, 1.00f, 1f),
                "◎")
        };

        public static LinkMorphSpec[] GetAllSpecs()
        {
            LinkMorphSpec[] copy = new LinkMorphSpec[Specs.Length];
            Array.Copy(Specs, copy, Specs.Length);
            return copy;
        }

        public static LinkMorphSpec GetSpec(LinkMorphId id)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].Id == id)
                    return Specs[i];
            }

            return Specs[0];
        }

        public static LinkMorphId PickDefaultForSeed(int runSeed)
        {
            int hash = unchecked(runSeed * 265443576 ^ 0x4F1BBCD);
            int idx = (hash & 0x7FFFFFFF) % Specs.Length;
            return Specs[idx].Id;
        }
    }
}
