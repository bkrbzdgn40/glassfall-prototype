using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class CombatVarietyEnemyTests
    {
        private const string RulesTypeName = "Glassfall.Gameplay.Combat.WaveEncounterRules, Assembly-CSharp";
        private const string SupportTypeName = "Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp";
        private const string CombatTypeName = "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string LinkTypeName = "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string SplitTypeName = "Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp";
        private const string DropletTypeName = "Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp";
        private const string ContamTypeName = "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string WetnessTypeName = "Glassfall.Gameplay.Wetness.WetnessField, Assembly-CSharp";
        private const string FrostTypeName = "Glassfall.Gameplay.Combat.FrostShell, Assembly-CSharp";
        private const string SniperTypeName = "Glassfall.Gameplay.Combat.PrismSniper, Assembly-CSharp";
        private const string LeechTypeName = "Glassfall.Gameplay.Combat.SplitLeech, Assembly-CSharp";
        private const string HunterTypeName = "Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp";
        private const string MutationEnumName = "Glassfall.Gameplay.Combat.MiniBossMutation, Assembly-CSharp";

        [Test]
        public void FrostShell_ResistsLinkDamage_AndCracksOnlyOnHeavyBurst_NotAmbientBurst()
        {
            GameObject root = new GameObject("FrostShellTestRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(24f, 16f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component frost = root.AddComponent(Type.GetType(FrostTypeName, true));

                InvokeMethod(frost, "Configure", link, null, contam, bounds);
                InvokeMethod(combat, "RegisterTarget", frost);

                float initialHp = (float)GetProp(frost, "Health");
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.True);

                // Standard link damage is reduced by 60% (only 40% goes through)
                InvokeMethod(frost, "ApplyLinkDamage", 1.0f);
                Assert.That((float)GetProp(frost, "Health"), Is.EqualTo(initialHp - 0.40f).Within(0.02f));
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.True);

                // Ambient raindrop/wiper burst (ApplyAmbientBurstInRadius) must NOT crack Frost Armor!
                InvokeMethod(combat, "ApplyAmbientBurstInRadius", Vector2.zero, 5.0f, 0.75f, 0f);
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.True, "Ambient ticks must not shatter FrostShell armor");

                // Heavy player burst (ApplyBurstInRadius) MUST crack armor & stagger!
                InvokeMethod(combat, "ApplyBurstInRadius", Vector2.zero, 5.0f, 1.0f, 0f);
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.False, "Heavy burst must shatter FrostShell armor");
                Assert.That((bool)GetProp(frost, "IsStaggered"), Is.True, "Armor shatter must stagger FrostShell");

                // Cracked FrostShell takes 1.75x link vulnerability!
                float postCrackHp = (float)GetProp(frost, "Health");
                InvokeMethod(frost, "ApplyLinkDamage", 1.0f);
                Assert.That((float)GetProp(frost, "Health"), Is.EqualTo(Mathf.Max(0f, postCrackHp - 1.75f)).Within(0.02f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FrostShell_AppliesExternalSlowInsideAura_AndClearsOnCrack()
        {
            GameObject root = new GameObject("FrostSlowRoot");
            GameObject playerObj = new GameObject("PlayerDroplet");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(24f, 16f);

                Component droplet = playerObj.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = playerObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);

                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component frost = root.AddComponent(Type.GetType(FrostTypeName, true));
                root.transform.position = new Vector3(0.8f, 0f, 0f);
                playerObj.transform.position = Vector3.zero;

                InvokeMethod(frost, "Configure", link, null, contam, bounds);

                // Step past spawn grace so aura activates
                for (int i = 0; i < 12; i++)
                    InvokeMethod(frost, "StepCombatForTest", 0.1f);

                float slowMult = (float)GetProp(droplet, "ExternalSlowMultiplier");
                Assert.That(slowMult, Is.LessThan(0.90f), "FrostShell chill aura must slow nearby droplet");

                // Heavy burst shatters armor and clears external slow immediately
                InvokeMethod(frost, "ApplyBurstDamage", 1.5f, Vector2.zero);
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.False);
                Assert.That((float)GetProp(droplet, "ExternalSlowMultiplier"), Is.EqualTo(1f).Within(0.01f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(playerObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PrismSniper_CyclesAimLockFire_AndRespectsDodgeSafeFrames()
        {
            GameObject root = new GameObject("PrismSniperRoot");
            GameObject playerObj = new GameObject("PlayerDroplet");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(30f, 18f);

                playerObj.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = playerObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component sniper = root.AddComponent(Type.GetType(SniperTypeName, true));

                playerObj.transform.position = Vector3.zero;
                root.transform.position = new Vector3(5.0f, 0f, 0f);
                InvokeMethod(sniper, "Configure", link, combat, contam, bounds, 0.5f);

                // Advance until Aiming starts
                bool sawAiming = false;
                bool sawLocked = false;
                bool sawFiring = false;
                Vector2 lockedAimDir = Vector2.zero;

                for (int i = 0; i < 60; i++)
                {
                    InvokeMethod(sniper, "StepCombatForTest", 0.08f);
                    string stateName = GetProp(sniper, "State").ToString();
                    if (stateName == "Aiming")
                        sawAiming = true;
                    if (stateName == "Locked")
                    {
                        if (!sawLocked)
                        {
                            sawLocked = true;
                            lockedAimDir = (Vector2)GetProp(sniper, "AimDirection");
                            // Move player slightly perpendicular during lock — aim must stay frozen!
                            playerObj.transform.position = new Vector3(0f, 2.5f, 0f);
                        }
                        else
                        {
                            Vector2 stillLocked = (Vector2)GetProp(sniper, "AimDirection");
                            Assert.That(Vector2.Distance(lockedAimDir, stillLocked), Is.LessThan(0.01f), "Aim must stay locked during Lock window");
                        }
                    }
                    if (stateName == "Firing")
                    {
                        sawFiring = true;
                        break;
                    }
                }

                Assert.That(sawAiming, Is.True, "PrismSniper must enter Aiming state");
                Assert.That(sawLocked, Is.True, "PrismSniper must enter Locked state");
                Assert.That(sawFiring, Is.True, "PrismSniper must fire beam after Lock");
                // Player dodged perpendicular out of locked beam path -> 0 contamination
                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0f).Within(0.001f));

                // Now keep player in line-of-fire WITH dodge safe frames active -> must still take 0 contamination!
                playerObj.transform.position = Vector3.zero;
                root.transform.position = new Vector3(5.0f, 0f, 0f);
                InvokeMethod(sniper, "Configure", link, combat, contam, bounds, 0.5f);
                InvokeMethod(contam, "GrantDodgeSafeFrames", 5.0f);

                for (int i = 0; i < 60; i++)
                {
                    InvokeMethod(sniper, "StepCombatForTest", 0.08f);
                    if (GetProp(sniper, "State").ToString() == "Firing")
                        break;
                }
                Assert.That((float)GetProp(contam, "Value01"), Is.EqualTo(0f).Within(0.001f), "Beam must respect dodge i-frames");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(playerObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SplitLeech_LinkKillSplitsRespectingCap_ChildrenNeverSplit_HeavyBurstCleanKills()
        {
            GameObject root = new GameObject("SplitLeechRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(28f, 18f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component support = root.AddComponent(Type.GetType(SupportTypeName, true));

                // Begin Wave 2 (MaxConcurrentAlive = 6) so director cap is active
                Func<Vector2> playerPos = () => Vector2.zero;
                InvokeMethod(support, "BeginWaveAssault", 2, Vector2.zero, playerPos, combat, link, null, contam, bounds);
                int maxCap = (int)GetProp(support, "MaxConcurrentAlive");

                // 1) Test direct SplitLeech parent killed by link -> fires SplitRequested & WasCleanBurstKill == false
                GameObject leechObj = new GameObject("TestLeechParent");
                leechObj.transform.SetParent(root.transform, false);
                Component parent = leechObj.AddComponent(Type.GetType(LeechTypeName, true));
                InvokeMethod(parent, "Configure", link, contam, bounds, 1.0f, false);

                int splitRequests = 0;
                EventInfo splitEv = parent.GetType().GetEvent("SplitRequested", BindingFlags.Public | BindingFlags.Instance);
                Type leechType = Type.GetType(LeechTypeName, true);
                Delegate splitHandler = Delegate.CreateDelegate(
                    splitEv.EventHandlerType,
                    new SplitCounter(() => splitRequests++),
                    typeof(SplitCounter).GetMethod(nameof(SplitCounter.OnSplit)));
                splitEv.AddEventHandler(parent, splitHandler);

                InvokeMethod(parent, "ApplyLinkDamage", 10f);
                Assert.That((bool)GetProp(parent, "IsDefeated"), Is.True);
                Assert.That((bool)GetProp(parent, "WasCleanBurstKill"), Is.False);
                Assert.That(splitRequests, Is.EqualTo(1), "Link kill on parent SplitLeech must request split");

                // 2) Test parent killed by Heavy Burst -> Clean Vaporize (0 splits!)
                GameObject leechObj2 = new GameObject("TestLeechBurst");
                leechObj2.transform.SetParent(root.transform, false);
                Component parent2 = leechObj2.AddComponent(leechType);
                InvokeMethod(parent2, "Configure", link, contam, bounds, 2.0f, false);

                int splitRequests2 = 0;
                Delegate splitHandler2 = Delegate.CreateDelegate(
                    splitEv.EventHandlerType,
                    new SplitCounter(() => splitRequests2++),
                    typeof(SplitCounter).GetMethod(nameof(SplitCounter.OnSplit)));
                splitEv.AddEventHandler(parent2, splitHandler2);

                InvokeMethod(parent2, "ApplyBurstDamage", 4.0f, Vector2.zero);
                Assert.That((bool)GetProp(parent2, "IsDefeated"), Is.True);
                Assert.That((bool)GetProp(parent2, "WasCleanBurstKill"), Is.True);
                Assert.That(splitRequests2, Is.EqualTo(0), "Heavy burst kill must cleanly vaporize SplitLeech with 0 children");

                // 3) Test RegisterSplitLeechChild respects strict MaxConcurrentAlive cap, child never splits, and child kill does NOT increment WaveKills
                int killsBefore = (int)GetProp(support, "WaveKills");
                Component lastChild = null;
                for (int i = 0; i < maxCap + 3; i++)
                {
                    object spawned = InvokeMethod(support, "RegisterSplitLeechChild", new Vector2(i * 0.4f, 0f), i + 1);
                    if (spawned != null)
                        lastChild = (Component)spawned;
                }
                Assert.That((int)GetProp(support, "ActiveAliveCount"), Is.LessThanOrEqualTo(maxCap), "Split children must never exceed MaxConcurrentAlive");
                Assert.That(lastChild, Is.Not.Null);
                Assert.That((bool)GetProp(lastChild, "IsSplitChild"), Is.True);

                int childSplitReq = 0;
                Delegate childHandler = Delegate.CreateDelegate(
                    splitEv.EventHandlerType,
                    new SplitCounter(() => childSplitReq++),
                    typeof(SplitCounter).GetMethod(nameof(SplitCounter.OnSplit)));
                splitEv.AddEventHandler(lastChild, childHandler);
                InvokeMethod(lastChild, "ApplyLinkDamage", 10f);
                Assert.That(childSplitReq, Is.EqualTo(0), "Split child must NEVER split again");
                Assert.That((int)GetProp(support, "WaveKills"), Is.EqualTo(killsBefore), "Killing split child must NOT increment WaveKills");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MiniBossMutations_ArmoredShattersOnHeavyBurst_AndPickerAvoidsBackToBackRepeat()
        {
            GameObject root = new GameObject("MiniBossMutationRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(24f, 16f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                InvokeMethod(hunter, "Configure", link);
                InvokeMethod(hunter, "ConfigureArenaContainment", bounds, 0.2f);
                InvokeMethod(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);

                Type mutEnum = Type.GetType(MutationEnumName, true);
                object armored = Enum.Parse(mutEnum, "Armored");
                InvokeMethod(hunter, "ConfigureMiniBossMutation", armored);

                Assert.That((bool)GetProp(hunter, "IsMiniBossArmorIntact"), Is.True);
                float startHp = (float)GetProp(hunter, "CurrentHealth");

                // Link damage reduced by 55% (45% applied)
                InvokeMethod(hunter, "ApplyLinkDamage", 2.0f);
                Assert.That((float)GetProp(hunter, "CurrentHealth"), Is.EqualTo(startHp - 0.90f).Within(0.02f));
                Assert.That((bool)GetProp(hunter, "IsMiniBossArmorIntact"), Is.True);

                // Heavy burst shatters armor and enters Recover!
                InvokeMethod(hunter, "ApplyBurstDamage", 2.0f, Vector2.zero);
                Assert.That((bool)GetProp(hunter, "IsMiniBossArmorIntact"), Is.False);
                Assert.That(GetProp(hunter, "CombatState").ToString(), Is.EqualTo("Recover"));

                // Picker rules: E1 = None, E2+ never repeats previous back-to-back
                Type rules = Type.GetType(RulesTypeName, true);
                MethodInfo pickMut = rules.GetMethod("PickMiniBossMutation", BindingFlags.Public | BindingFlags.Static);
                object noneVal = Enum.Parse(mutEnum, "None");
                Assert.That(pickMut.Invoke(null, new object[] { 12345, 1, noneVal }), Is.EqualTo(noneVal));

                object prev = noneVal;
                int[] nonBossEncounters = { 2, 4, 5, 7, 8 };
                for (int i = 0; i < nonBossEncounters.Length; i++)
                {
                    object picked = pickMut.Invoke(null, new object[] { 98765, nonBossEncounters[i], prev });
                    Assert.That(picked, Is.Not.EqualTo(noneVal));
                    Assert.That(picked, Is.Not.EqualTo(prev), "Mutation must not repeat back-to-back");
                    prev = picked;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AmbientBurst_EvenAbove1_2Damage_NeverCracksArmorOrCleanKillsSplitLeech()
        {
            GameObject root = new GameObject("AmbientBurstGuardRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(24f, 16f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component frost = root.AddComponent(Type.GetType(FrostTypeName, true));
                Component leech = root.AddComponent(Type.GetType(LeechTypeName, true));
                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));

                InvokeMethod(frost, "Configure", link, null, contam, bounds);
                InvokeMethod(leech, "Configure", link, contam, bounds, 1.0f, false);
                InvokeMethod(hunter, "Configure", link);
                InvokeMethod(hunter, "ConfigureArenaContainment", bounds, 0.2f);
                InvokeMethod(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);
                Type mutEnum = Type.GetType(MutationEnumName, true);
                InvokeMethod(hunter, "ConfigureMiniBossMutation", Enum.Parse(mutEnum, "Armored"));

                InvokeMethod(combat, "RegisterTarget", frost);
                InvokeMethod(combat, "RegisterTarget", leech);
                InvokeMethod(combat, "RegisterTarget", hunter);

                // Even with GridSurge 1.4x + high base damage > 1.2f, AMBIENT burst must NEVER shatter armor or clean-kill SplitLeech!
                InvokeMethod(combat, "SetEventDamageMultiplier", 1.40f);
                InvokeMethod(combat, "ApplyAmbientBurstInRadius", Vector2.zero, 5.0f, 3.0f, 0f);

                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.True, "High-damage ambient burst must NOT shatter FrostShell armor");
                Assert.That((bool)GetProp(hunter, "IsMiniBossArmorIntact"), Is.True, "High-damage ambient burst must NOT shatter Armored Mini-Boss shield");
                Assert.That((bool)GetProp(leech, "IsDefeated"), Is.True);
                Assert.That((bool)GetProp(leech, "WasCleanBurstKill"), Is.False, "Ambient burst must NOT grant SplitLeech clean-vaporize");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MiniBossMutations_ThermalWakeEvaporatesWetness_AndConfigureMiniBossTierResetsStaleMutation()
        {
            GameObject root = new GameObject("ThermalWakeTestRoot");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                Component wetness = root.AddComponent(Type.GetType(WetnessTypeName, true));
                InvokeMethod(wetness, "ConfigureWorldBounds", bounds);
                wetness.GetType().GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wetness, null);
                InvokeMethod(wetness, "DepositWorld", Vector2.zero, 2.0f, 1.0f);
                float wetBefore = (float)InvokeMethod(wetness, "SampleWorld", Vector2.zero);
                Assert.That(wetBefore, Is.GreaterThan(0.5f));

                Component hunter = root.AddComponent(Type.GetType(HunterTypeName, true));
                InvokeMethod(hunter, "Configure", link);
                InvokeMethod(hunter, "ConfigureWetness", wetness);
                InvokeMethod(hunter, "ConfigureArenaContainment", bounds, 0.2f);
                InvokeMethod(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);

                Type mutEnum = Type.GetType(MutationEnumName, true);
                InvokeMethod(hunter, "ConfigureMiniBossMutation", Enum.Parse(mutEnum, "ThermalWake"));

                for (int i = 0; i < 6; i++)
                    InvokeMethod(hunter, "StepMiniBossForTest", 0.2f);

                float wetAfter = (float)InvokeMethod(wetness, "SampleWorld", Vector2.zero);
                Assert.That(wetAfter, Is.LessThan(wetBefore), "ThermalWake Mini-Boss must evaporate wetness underneath");

                // Re-calling ConfigureMiniBossTier(true) resets stale mutation cleanly
                InvokeMethod(hunter, "ConfigureMiniBossTier", true, 1.35f, 1.18f);
                Assert.That(GetProp(hunter, "ActiveMiniBossMutation").ToString(), Is.EqualTo("None"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WaveProfiles_Encounter1IsSparkMiteOnly_AndEncounters2PlusUnlockNewArchetypes()
        {
            Type rules = Type.GetType(RulesTypeName, true);
            MethodInfo getProfile = rules.GetMethod("GetProfileForEncounter", BindingFlags.Public | BindingFlags.Static);
            MethodInfo pickArchetype = rules.GetMethod("PickWaveEnemyArchetype", BindingFlags.Public | BindingFlags.Static);

            object p1 = getProfile.Invoke(null, new object[] { 1 });
            for (int i = 0; i < 10; i++)
            {
                string picked = pickArchetype.Invoke(null, new object[] { p1, 5, i * 0.1f }).ToString();
                Assert.That(picked, Is.EqualTo("SparkMite"), "Encounter 1 must remain SparkMite-only");
            }

            object p7 = getProfile.Invoke(null, new object[] { 7 });
            bool sawDryer = false, sawFrost = false, sawSniper = false, sawLeech = false;
            for (int i = 0; i < 20; i++)
            {
                string picked = pickArchetype.Invoke(null, new object[] { p7, 5, i / 20f }).ToString();
                if (picked == "HeatDryer") sawDryer = true;
                if (picked == "FrostShell") sawFrost = true;
                if (picked == "PrismSniper") sawSniper = true;
                if (picked == "SplitLeech") sawLeech = true;
            }
            Assert.That(sawDryer && sawFrost && sawSniper && sawLeech, Is.True, "Encounter 7 must spawn all 4 specialist archetypes");
        }

        [Test]
        public void NewEnemySprites_LoadFromResourcesWithExpectedDimensions()
        {
            string[] paths =
            {
                "Enemies/Enemy_FrostShell",
                "Enemies/Enemy_PrismSniper",
                "Enemies/Enemy_SplitLeech"
            };

            for (int i = 0; i < paths.Length; i++)
            {
                Texture2D tex = Resources.Load<Texture2D>(paths[i]);
                Assert.That(tex, Is.Not.Null, $"Expected sprite texture at Resources/{paths[i]}");
                Assert.That(tex.width, Is.GreaterThanOrEqualTo(64));
                Assert.That(tex.height, Is.GreaterThanOrEqualTo(64));
            }
        }

        private sealed class SplitCounter
        {
            private readonly Action _onSplit;
            public SplitCounter(Action onSplit) => _onSplit = onSplit;
            public void OnSplit(object _, Vector2 __) => _onSplit?.Invoke();
        }

        private static object GetProp(object target, string name)
        {
            PropertyInfo p = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            Assert.That(p, Is.Not.Null, $"Property {name} missing on {target.GetType().Name}");
            return p.GetValue(target);
        }

        private static object InvokeMethod(object target, string name, params object[] args)
        {
            MethodInfo m = target.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, $"Method {name} missing on {target.GetType().Name}");
            return m.Invoke(target, args);
        }
    }
}
