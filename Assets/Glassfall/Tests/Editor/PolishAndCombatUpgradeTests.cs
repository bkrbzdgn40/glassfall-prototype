using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class PolishAndCombatUpgradeTests
    {
        private const string HeatDryerTypeName = "Glassfall.Gameplay.Combat.HeatDryer, Assembly-CSharp";
        private const string ContaminationTypeName = "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string DropletTypeName = "Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp";
        private const string SplitSystemTypeName = "Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp";
        private const string LinkSystemTypeName = "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string AudioBankTypeName = "Glassfall.Presentation.GlassfallAudioBank, Assembly-CSharp";
        private const string FormIdTypeName = "Glassfall.Gameplay.Meta.LiquidFormId, Assembly-CSharp";
        private const string VfxTypeName = "Glassfall.Presentation.CombatVfxDirector, Assembly-CSharp";
        private const string EnemyVisualTypeName = "Glassfall.Presentation.PixelEnemySpriteVisual, Assembly-CSharp";
        private const string BossDirectorTypeName = "Glassfall.Presentation.BossEncounterDirector, Assembly-CSharp";
        private const string HunterTypeName = "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";

        [Test]
        public void HeatDryerScorchesPlayerAndDetonatesOverheatPulse()
        {
            GameObject root = new GameObject("HeatDryerTest_Root");
            try
            {
                GameObject playerGo = new GameObject("Player");
                playerGo.transform.SetParent(root.transform);
                playerGo.transform.position = Vector3.zero;
                playerGo.AddComponent<Rigidbody2D>();
                playerGo.AddComponent<CircleCollider2D>();
                Component droplet = playerGo.AddComponent(Type.GetType(DropletTypeName, true));
                droplet.GetType().GetMethod("SetMass").Invoke(droplet, new object[] { 10f });

                Component splitSys = playerGo.AddComponent(Type.GetType(SplitSystemTypeName, true));
                SetPrivateField(splitSys, "_primaryController", droplet);

                Component linkSys = playerGo.AddComponent(Type.GetType(LinkSystemTypeName, true));
                SetPrivateField(linkSys, "splitSystem", splitSys);

                Component contam = root.AddComponent(Type.GetType(ContaminationTypeName, true));

                GameObject dryerGo = new GameObject("HeatDryer");
                dryerGo.transform.SetParent(root.transform);
                dryerGo.transform.position = new Vector3(0.95f, 0f, 0f);
                Component dryer = dryerGo.AddComponent(Type.GetType(HeatDryerTypeName, true));

                MethodInfo configure = dryer.GetType().GetMethod("Configure");
                configure.Invoke(dryer, new object[] { linkSys, null, null, contam });

                // Bypass spawn grace in EditMode test so Time.time doesn't need to advance
                SetPrivateField(dryer, "_spawnedAtTime", -10f);
                SetPrivateField(dryer, "_nextContactTime", -10f);
                SetPrivateField(dryer, "_nextOverheatTime", -10f);

                MethodInfo step = dryer.GetType().GetMethod("StepCombatForTest");
                float startMass = (float)droplet.GetType().GetProperty("CurrentMass").GetValue(droplet);
                float startContam = (float)contam.GetType().GetProperty("Value01").GetValue(contam);

                // Step enough simulated time for aura burn + full overheat charge + detonation
                for (int i = 0; i < 20; i++)
                    step.Invoke(dryer, new object[] { 0.10f });

                float endMass = (float)droplet.GetType().GetProperty("CurrentMass").GetValue(droplet);
                float endContam = (float)contam.GetType().GetProperty("Value01").GetValue(contam);

                Assert.That(endContam, Is.GreaterThan(startContam + 0.08f),
                    "HeatDryer must deal measurable thermal contamination damage when near player");
                Assert.That(endMass, Is.LessThan(startMass - 0.1f),
                    "HeatDryer thermal aura/pulse must evaporate droplet mass");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AudioBankContainsAllElevenLabsSkinEnemyAndBossBarrierClips()
        {
            Type bankType = Type.GetType(AudioBankTypeName, true);
            Type formIdType = Type.GetType(FormIdTypeName, true);

            UnityEngine.Object bank = Resources.Load("GlassfallAudioBank", bankType);
            Assert.That(bank, Is.Not.Null, "GlassfallAudioBank.asset must load from Resources");

            MethodInfo getSkinSet = bankType.GetMethod("GetSkinAudioSet");
            Assert.That(getSkinSet, Is.Not.Null);

            string[] unlockableSkins = { "Mercury", "NeonInk", "CryoCrystal", "StormPlasma" };
            foreach (string skinName in unlockableSkins)
            {
                object formId = Enum.Parse(formIdType, skinName);
                object set = getSkinSet.Invoke(bank, new[] { formId });
                Assert.That(set.GetType().GetField("collect").GetValue(set), Is.Not.Null, $"{skinName} collect clip missing");
                Assert.That(set.GetType().GetField("split").GetValue(set), Is.Not.Null, $"{skinName} split clip missing");
                Assert.That(set.GetType().GetField("remerge").GetValue(set), Is.Not.Null, $"{skinName} remerge clip missing");
                Assert.That(set.GetType().GetField("snapMergeBoom").GetValue(set), Is.Not.Null, $"{skinName} snapMergeBoom clip missing");
                Assert.That(set.GetType().GetField("conductionLoop").GetValue(set), Is.Not.Null, $"{skinName} conductionLoop clip missing");
            }

            string[] requiredSingleFields =
            {
                "heatDryerCharge",
                "heatDryerSizzle",
                "heatDryerPulse",
                "enemyShatterSpark",
                "enemyShatterHeat",
                "bossBarrierLoop",
                "bossBarrierBounce",
                "bossBarrierShatter",
                "menuGlassRipple",
                "menuUiWaterClick",
                "menuUiWaterHover"
            };
            foreach (string fieldName in requiredSingleFields)
            {
                FieldInfo fi = bankType.GetField(fieldName);
                Assert.That(fi, Is.Not.Null, $"Field {fieldName} missing on GlassfallAudioBank");
                Assert.That(fi.GetValue(bank), Is.Not.Null, $"AudioClip {fieldName} must be synced in GlassfallAudioBank");
            }

            Array menuBubbles = (Array)bankType.GetField("menuBubblePops").GetValue(bank);
            Assert.That(menuBubbles, Is.Not.Null);
            Assert.That(menuBubbles.Length, Is.EqualTo(3));
            for (int b = 0; b < 3; b++)
                Assert.That(menuBubbles.GetValue(b), Is.Not.Null, $"menuBubblePops[{b}] missing");

            Array worldSeals = (Array)bankType.GetField("bossSealWorldClips").GetValue(bank);
            Assert.That(worldSeals, Is.Not.Null);
            Assert.That(worldSeals.Length, Is.EqualTo(3));
            for (int w = 0; w < 3; w++)
                Assert.That(worldSeals.GetValue(w), Is.Not.Null, $"bossSealWorldClips[{w}] missing");
        }

        [Test]
        public void EnemyDeathVfxHasOrganicProceduralSpritesAndFourChunkSpriteSlicing()
        {
            Type vfxType = Type.GetType(VfxTypeName, true);
            Type enemyVisType = Type.GetType(EnemyVisualTypeName, true);

            Sprite puff = (Sprite)vfxType.GetMethod("GetSoftPuffSprite").Invoke(null, null);
            Sprite shard = (Sprite)vfxType.GetMethod("GetGlassShardSprite").Invoke(null, null);
            Sprite glint = (Sprite)vfxType.GetMethod("GetStarGlintSprite").Invoke(null, null);

            Assert.That(puff, Is.Not.Null);
            Assert.That(shard, Is.Not.Null);
            Assert.That(glint, Is.Not.Null);

            Sprite dryerSprite = (Sprite)enemyVisType.GetMethod("LoadNormalizedSprite")
                .Invoke(null, new object[] { "Enemies/Enemy_HeatDryer" });
            Assert.That(dryerSprite, Is.Not.Null);

            Sprite[] chunks = (Sprite[])enemyVisType.GetMethod("GetShatterChunkSprites")
                .Invoke(null, new object[] { dryerSprite });
            Assert.That(chunks, Is.Not.Null);
            Assert.That(chunks.Length, Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
                Assert.That(chunks[i], Is.Not.Null);
        }

        [Test]
        public void BossArenaBarrierShaderLoadsAndDirectorUsesElementalBarrierQuad()
        {
            Shader barrierShader = Shader.Find("Glassfall/BossArenaBarrier");
            Assert.That(barrierShader, Is.Not.Null, "Glassfall/BossArenaBarrier shader must exist and compile");
            Assert.That(barrierShader.isSupported, Is.True, "Glassfall/BossArenaBarrier shader must be supported");

            GameObject bossGo = new GameObject("BarrierTest_Boss");
            GameObject dirGo = new GameObject("BarrierTest_Director");
            try
            {
                Component hunter = bossGo.AddComponent(Type.GetType(HunterTypeName, true));
                hunter.GetType().GetMethod("ConfigureBossTier")
                    .Invoke(hunter, new object[] { true, "FIRTINA ÇEKİRDEĞİ", 1.6f, 1.38f, 2 });

                Component director = dirGo.AddComponent(Type.GetType(BossDirectorTypeName, true));
                director.GetType().GetMethod("BeginBossEntrance")
                    .Invoke(director, new object[] { hunter, null, null, 2, null });

                FieldInfo quadField = director.GetType().GetField("_barrierQuad", BindingFlags.NonPublic | BindingFlags.Instance);
                SpriteRenderer quad = (SpriteRenderer)quadField.GetValue(director);
                Assert.That(quad, Is.Not.Null, "BossEncounterDirector must build the elemental barrier quad");
                Assert.That(quad.enabled, Is.True, "Elemental barrier quad must be enabled when seal activates");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dirGo);
                UnityEngine.Object.DestroyImmediate(bossGo);
            }
        }

        [Test]
        public void OptionBPrismUiThemeInitializesAllChamferedAndLiquidTexturesCleanly()
        {
            Type themeType = Type.GetType("Glassfall.Presentation.GlassUiTheme, Assembly-CSharp", true);
            Assert.That(themeType, Is.Not.Null);

            PropertyInfo beadProp = themeType.GetProperty("DropletBeadTexture", BindingFlags.Public | BindingFlags.Static);
            PropertyInfo glowProp = themeType.GetProperty("SoftGlowTexture", BindingFlags.Public | BindingFlags.Static);
            Assert.That(beadProp.GetValue(null), Is.Not.Null);
            Assert.That(glowProp.GetValue(null), Is.Not.Null);

            string[] requiredTextures =
            {
                "_panelShellTex",
                "_panelRimTex",
                "_panelFiligreeTex",
                "_bladeShellTex",
                "_bladeRimTex",
                "_bladeMaskTex",
                "_liquidWaveTex",
                "_diamondShellTex",
                "_diamondRimTex",
                "_dividerTex",
                "_rippleRingTex",
                "_dropletBeadTex",
                "_vialGlassTex"
            };
            foreach (string fieldName in requiredTextures)
            {
                FieldInfo fi = themeType.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(fi, Is.Not.Null, $"Missing static texture field {fieldName}");
                Assert.That(fi.GetValue(null), Is.Not.Null, $"Texture {fieldName} failed to initialize");
            }

            Texture2D waveTex = (Texture2D)themeType
                .GetField("_liquidWaveTex", BindingFlags.NonPublic | BindingFlags.Static)
                .GetValue(null);
            Assert.That(waveTex.wrapModeU, Is.EqualTo(TextureWrapMode.Repeat),
                "Liquid wave texture must use horizontal Repeat wrap mode for seamless infinite looping");
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(fi, Is.Not.Null, $"Private field {fieldName} not found on {target.GetType().Name}");
            fi.SetValue(target, value);
        }
    }
}
