using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class LinkMorphAndSynergyTests
    {
        private const string MorphRulesTypeName = "Glassfall.Gameplay.Builds.LinkMorphRules, Assembly-CSharp";
        private const string MorphEnumName = "Glassfall.Gameplay.Builds.LinkMorphId, Assembly-CSharp";
        private const string MorphCtrlTypeName = "Glassfall.Gameplay.Builds.LinkMorphController, Assembly-CSharp";
        private const string SynergyRulesTypeName = "Glassfall.Gameplay.Builds.SynergyEvolutionRules, Assembly-CSharp";
        private const string SynergyEnumName = "Glassfall.Gameplay.Builds.SynergyEvolutionId, Assembly-CSharp";
        private const string RewardEnumName = "Glassfall.Gameplay.Rewards.MidRunReward, Assembly-CSharp";
        private const string SplitTypeName = "Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp";
        private const string DropletTypeName = "Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp";
        private const string LinkTypeName = "Glassfall.Gameplay.Link.SplitLinkSystem, Assembly-CSharp";
        private const string CombatTypeName = "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string SnapBurstTypeName = "Glassfall.Gameplay.Combat.SnapMergeBurstSystem, Assembly-CSharp";
        private const string WetnessTypeName = "Glassfall.Gameplay.Wetness.WetnessField, Assembly-CSharp";
        private const string ContamTypeName = "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string FrostTypeName = "Glassfall.Gameplay.Combat.FrostShell, Assembly-CSharp";
        private const string MiteTypeName = "Glassfall.Gameplay.Combat.SparkMite, Assembly-CSharp";

        [Test]
        public void LinkMorphRules_All4MorphsHaveTurkishCopy_AndPickDefaultDeterministically()
        {
            Type rules = Type.GetType(MorphRulesTypeName, true);
            Array specs = (Array)rules.GetMethod("GetAllSpecs", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            Assert.That(specs.Length, Is.EqualTo(4));

            foreach (object spec in specs)
            {
                Assert.That((string)GetProp(spec, "DisplayNameTr"), Is.Not.Empty);
                Assert.That((string)GetProp(spec, "TaglineTr"), Is.Not.Empty);
                Assert.That((string)GetProp(spec, "DetailTr"), Is.Not.Empty);
            }

            MethodInfo pick = rules.GetMethod("PickDefaultForSeed", BindingFlags.Public | BindingFlags.Static);
            object a = pick.Invoke(null, new object[] { 20261208 });
            object b = pick.Invoke(null, new object[] { 20261208 });
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a.ToString(), Is.Not.EqualTo("None"));
        }

        [Test]
        public void SynergyEvolutions_UnlockIdempotentlyAndSupportDualMorphStacking()
        {
            GameObject root = new GameObject("SynergyTestRoot");
            try
            {
                Component ctrl = root.AddComponent(Type.GetType(MorphCtrlTypeName, true));
                Type morphEnum = Type.GetType(MorphEnumName, true);
                Type rewardEnum = Type.GetType(RewardEnumName, true);
                Type synEnum = Type.GetType(SynergyEnumName, true);

                InvokeMethod(ctrl, "SelectPrimaryMorph", Enum.Parse(morphEnum, "TriPrismAnchor"));
                InvokeMethod(ctrl, "SelectSecondaryMorph", Enum.Parse(morphEnum, "SlingshotTether"));

                int unlockEvents = 0;
                EventInfo ev = ctrl.GetType().GetEvent("SynergyEvolutionUnlocked", BindingFlags.Public | BindingFlags.Instance);
                Delegate handler = Delegate.CreateDelegate(
                    ev.EventHandlerType,
                    new UnlockCounter(() => unlockEvents++),
                    typeof(UnlockCounter).GetMethod(nameof(UnlockCounter.OnUnlock)));
                ev.AddEventHandler(ctrl, handler);

                Type listType = typeof(List<>).MakeGenericType(rewardEnum);
                object rewards = Activator.CreateInstance(listType);
                MethodInfo add = listType.GetMethod("Add");
                add.Invoke(rewards, new[] { Enum.Parse(rewardEnum, "ArcSpill") });
                add.Invoke(rewards, new[] { Enum.Parse(rewardEnum, "DenseCore") });

                InvokeMethod(ctrl, "RefreshSynergyEvolutionsFromRewards", rewards, false);
                Assert.That((bool)InvokeMethod(ctrl, "HasEvolution", Enum.Parse(synEnum, "PrismTempest")), Is.True);
                Assert.That((bool)InvokeMethod(ctrl, "HasEvolution", Enum.Parse(synEnum, "HyperRicochet")), Is.True);
                Assert.That(unlockEvents, Is.EqualTo(2));

                // Calling again with same rewards must NOT fire duplicate unlock events!
                InvokeMethod(ctrl, "RefreshSynergyEvolutionsFromRewards", rewards, false);
                Assert.That(unlockEvents, Is.EqualTo(2), "Synergy evolutions must unlock idempotently");

                // Overdrive scaling checks
                Assert.That((float)GetProp(ctrl, "MorphPowerMultiplier"), Is.EqualTo(1.0f).Within(0.001f));
                InvokeMethod(ctrl, "AddLoopOverdriveStack");
                Assert.That((float)GetProp(ctrl, "MorphPowerMultiplier"), Is.EqualTo(1.25f).Within(0.001f));
                InvokeMethod(ctrl, "AddLoopOverdriveStack");
                Assert.That((float)GetProp(ctrl, "MorphPowerMultiplier"), Is.EqualTo(1.50f).Within(0.001f));

                ev.RemoveEventHandler(ctrl, handler);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SlingshotTether_SuppressesSnapPush_HitsEachEnemyOnceViaHeavyBurst_AndBouncesInBounds()
        {
            GameObject root = new GameObject("SlingshotRoot");
            GameObject playerObj = new GameObject("Player");
            GameObject enemyObj = new GameObject("FrostTarget");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(10f, 8f);

                Component droplet = playerObj.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = playerObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component snap = root.AddComponent(Type.GetType(SnapBurstTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component morph = root.AddComponent(Type.GetType(MorphCtrlTypeName, true));

                InvokeMethod(snap, "Configure", split, combat, null);
                InvokeMethod(morph, "Configure", split, link, combat, snap, null, contam, null, null, bounds);

                Type morphEnum = Type.GetType(MorphEnumName, true);
                InvokeMethod(morph, "SelectPrimaryMorph", Enum.Parse(morphEnum, "SlingshotTether"));

                // SnapMergeBurstSystem radial push MUST be suppressed while SlingshotTether is active!
                Assert.That((bool)GetProp(snap, "SuppressKnockbackPush"), Is.True);

                // Place armored FrostShell directly along launch path
                Component frost = enemyObj.AddComponent(Type.GetType(FrostTypeName, true));
                enemyObj.transform.position = new Vector3(1.8f, 0f, 0f);
                playerObj.transform.position = Vector3.zero;
                InvokeMethod(frost, "Configure", link, null, contam, bounds);
                InvokeMethod(combat, "RegisterTarget", frost);

                InvokeMethod(morph, "TriggerSlingshotForTest", Vector2.right);
                Assert.That((bool)GetProp(morph, "IsSlingshotActive"), Is.True);
                Assert.That((bool)GetProp(droplet, "ExternalVelocityOverride"), Is.True);
                Assert.That((bool)GetProp(contam, "IsInDodgeSafeFrames"), Is.True, "Slingshot must grant brief dodge safe frames");

                // Step through enemy and toward right wall
                float hpAfterFirstHit = -1f;
                for (int i = 0; i < 12; i++)
                {
                    InvokeMethod(morph, "StepForTest", 0.05f);
                    if (!(bool)GetProp(frost, "HasFrostArmor") && hpAfterFirstHit < 0f)
                        hpAfterFirstHit = (float)GetProp(frost, "Health");
                }

                // Heavy Burst pinball impact must crack FrostShell armor AND only hit once per launch!
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.False, "Slingshot pinball impact must shatter FrostShell armor");
                Assert.That((float)GetProp(frost, "Health"), Is.EqualTo(hpAfterFirstHit).Within(0.01f), "Same enemy must only be hit once per slingshot launch");

                // Bounds clamping check: player must never escape playableBounds even after wall ricochet
                Assert.That(playerObj.transform.position.x, Is.InRange(-5f, 5f));

                // Expire slingshot -> ExternalVelocityOverride must cleanly restore to false
                for (int i = 0; i < 10; i++)
                    InvokeMethod(morph, "StepForTest", 0.10f);
                Assert.That((bool)GetProp(morph, "IsSlingshotActive"), Is.False);
                Assert.That((bool)GetProp(droplet, "ExternalVelocityOverride"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(enemyObj);
                UnityEngine.Object.DestroyImmediate(playerObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VolatileTrail_IgnitesConnectedWetPathIntoHeavyBursts_AndCracksFrostArmor()
        {
            GameObject root = new GameObject("VolatileTrailRoot");
            GameObject primaryObj = new GameObject("Primary");
            GameObject mirrorObj = new GameObject("Mirror");
            GameObject enemyObj = new GameObject("Frost");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component wetness = root.AddComponent(Type.GetType(WetnessTypeName, true));
                InvokeMethod(wetness, "ConfigureWorldBounds", bounds);
                wetness.GetType().GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wetness, null);

                // Paint a wet line across (0,0) -> (1.5,0) -> (3.0,0)
                InvokeMethod(wetness, "DepositWorld", new Vector2(0f, 0f), 1.4f, 0.9f);
                InvokeMethod(wetness, "DepositWorld", new Vector2(1.5f, 0f), 1.4f, 0.9f);
                InvokeMethod(wetness, "DepositWorld", new Vector2(3.0f, 0f), 1.4f, 0.9f);

                Component split = primaryObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component morph = root.AddComponent(Type.GetType(MorphCtrlTypeName, true));

                // Simulate active split segment spanning across (0, -2) to (0, 2) intersecting the wet trail at (0,0)
                primaryObj.transform.position = new Vector3(0f, -2f, 0f);
                mirrorObj.transform.position = new Vector3(0f, 2f, 0f);
                Component mirrorDroplet = mirrorObj.AddComponent(Type.GetType(DropletTypeName, true));
                SetField(split, "_splitActive", true);
                SetField(split, "_mirrorObject", mirrorObj);
                SetField(split, "_mirrorController", mirrorDroplet);

                Component frost = enemyObj.AddComponent(Type.GetType(FrostTypeName, true));
                enemyObj.transform.position = new Vector3(1.5f, 0f, 0f);
                InvokeMethod(frost, "Configure", link, wetness, contam, bounds);
                InvokeMethod(combat, "RegisterTarget", frost);

                InvokeMethod(morph, "Configure", split, link, combat, null, wetness, contam, null, null, bounds);
                Type morphEnum = Type.GetType(MorphEnumName, true);
                InvokeMethod(morph, "SelectPrimaryMorph", Enum.Parse(morphEnum, "VolatileTrail"));

                InvokeMethod(morph, "StepForTest", 0.1f);

                Assert.That((int)GetProp(morph, "LastVolatileChainCount"), Is.GreaterThanOrEqualTo(2), "VolatileTrail must chain across connected wet nodes");
                Assert.That((bool)GetProp(frost, "HasFrostArmor"), Is.False, "VolatileTrail heavy burst must shatter FrostShell armor along the wet trail");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(enemyObj);
                UnityEngine.Object.DestroyImmediate(mirrorObj);
                UnityEngine.Object.DestroyImmediate(primaryObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EchoOrbit_ExpandsWhenStationary_TightensWhenFast_AndClampsToBounds()
        {
            GameObject root = new GameObject("EchoOrbitRoot");
            GameObject primaryObj = new GameObject("Primary");
            GameObject mirrorObj = new GameObject("Mirror");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(10f, 8f);

                Component primaryDroplet = primaryObj.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = primaryObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component morph = root.AddComponent(Type.GetType(MorphCtrlTypeName, true));

                Component mirrorDroplet = mirrorObj.AddComponent(Type.GetType(DropletTypeName, true));
                primaryObj.transform.position = new Vector3(3.5f, 0f, 0f);
                mirrorObj.transform.position = new Vector3(1.5f, 0f, 0f);
                SetField(split, "_splitActive", true);
                SetField(split, "_mirrorObject", mirrorObj);
                SetField(split, "_mirrorController", mirrorDroplet);

                InvokeMethod(morph, "Configure", split, link, combat, null, null, null, null, null, bounds);
                Type morphEnum = Type.GetType(MorphEnumName, true);
                InvokeMethod(morph, "SelectPrimaryMorph", Enum.Parse(morphEnum, "EchoOrbit"));

                Assert.That((bool)GetProp(split, "OrbitMirrorModeEnabled"), Is.True);

                // Stationary -> expands toward 3.6m and stays clamped inside bounds (-5..5)
                primaryObj.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
                for (int i = 0; i < 12; i++)
                    InvokeMethod(morph, "StepForTest", 0.1f);
                float stationaryRadius = (float)GetProp(morph, "CurrentOrbitRadius");
                Assert.That(stationaryRadius, Is.GreaterThan(3.1f));
                Assert.That(mirrorObj.transform.position.x, Is.InRange(-5f, 5f));

                // Fast movement -> tightens toward 1.85m and speeds up angular spin + morph tick rate!
                primaryObj.GetComponent<Rigidbody2D>().linearVelocity = new Vector2(4.5f, 0f);
                for (int i = 0; i < 12; i++)
                    InvokeMethod(morph, "StepForTest", 0.1f);
                float fastRadius = (float)GetProp(morph, "CurrentOrbitRadius");
                float fastAng = (float)GetProp(morph, "CurrentOrbitAngularSpeed");
                Assert.That(fastRadius, Is.LessThan(2.2f));
                Assert.That(fastAng, Is.GreaterThan(4.5f));
                Assert.That((float)GetProp(combat, "MorphTickRateMultiplier"), Is.EqualTo(1.20f).Within(0.01f));

                // Switching morph / ResetForNewRun must cleanly release OrbitMirrorModeEnabled
                InvokeMethod(morph, "ResetForNewRun", Enum.Parse(morphEnum, "TriPrismAnchor"));
                Assert.That((bool)GetProp(split, "OrbitMirrorModeEnabled"), Is.False, "ResetForNewRun must clear EchoOrbit mirror mode");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(mirrorObj);
                UnityEngine.Object.DestroyImmediate(primaryObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TriPrismAnchor_DamagesInsideTriangle_AppliesCryoPrison40PercentSlow_AndRespectsWorldBossImmunity()
        {
            GameObject root = new GameObject("TriPrismTestRoot");
            GameObject primaryObj = new GameObject("Primary");
            GameObject mirrorObj = new GameObject("Mirror");
            GameObject frostObj = new GameObject("Frost");
            GameObject miteObj = new GameObject("OutsideMite");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component wetness = root.AddComponent(Type.GetType(WetnessTypeName, true));
                InvokeMethod(wetness, "ConfigureWorldBounds", bounds);
                wetness.GetType().GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wetness, null);

                Component split = primaryObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component morph = root.AddComponent(Type.GetType(MorphCtrlTypeName, true));

                // Form triangle (-3,-2), (3,-2), anchor (0,3) enclosing (0,0)
                primaryObj.transform.position = new Vector3(-3f, -2f, 0f);
                mirrorObj.transform.position = new Vector3(3f, -2f, 0f);
                Component mirrorDroplet = mirrorObj.AddComponent(Type.GetType(DropletTypeName, true));
                SetField(split, "_splitActive", true);
                SetField(split, "_mirrorObject", mirrorObj);
                SetField(split, "_mirrorController", mirrorDroplet);

                Component frost = frostObj.AddComponent(Type.GetType(FrostTypeName, true));
                frostObj.transform.position = new Vector3(0f, 0f, 0f);
                InvokeMethod(frost, "Configure", link, wetness, contam, bounds);
                InvokeMethod(combat, "RegisterTarget", frost);

                Component mite = miteObj.AddComponent(Type.GetType(MiteTypeName, true));
                miteObj.transform.position = new Vector3(2.8f, 0.5f, 0f); // within 4.2m for PrismTempest chain!
                InvokeMethod(mite, "Configure", link, contam, bounds, 1.0f);
                InvokeMethod(combat, "RegisterTarget", mite);

                InvokeMethod(morph, "Configure", split, link, combat, null, wetness, contam, null, null, bounds);
                Type morphEnum = Type.GetType(MorphEnumName, true);
                Type rewardEnum = Type.GetType(RewardEnumName, true);
                InvokeMethod(morph, "SelectPrimaryMorph", Enum.Parse(morphEnum, "TriPrismAnchor"));

                // Unlock both CryoPrison (SlowEvaporation) and PrismTempest (ArcSpill)
                Type listType = typeof(List<>).MakeGenericType(rewardEnum);
                object rewards = Activator.CreateInstance(listType);
                listType.GetMethod("Add").Invoke(rewards, new[] { Enum.Parse(rewardEnum, "SlowEvaporation") });
                listType.GetMethod("Add").Invoke(rewards, new[] { Enum.Parse(rewardEnum, "ArcSpill") });
                InvokeMethod(morph, "RefreshSynergyEvolutionsFromRewards", rewards, false);

                InvokeMethod(morph, "TriggerTriAnchorForTest", new Vector2(0f, 3f));
                float frostHpBefore = (float)GetProp(frost, "Health");

                InvokeMethod(morph, "StepForTest", 0.25f);

                Assert.That((float)GetProp(frost, "Health"), Is.LessThan(frostHpBefore), "TriPrismAnchor must shock trapped enemy");
                Assert.That((float)GetProp(frost, "MorphSlowMultiplier"), Is.EqualTo(0.60f).Within(0.01f), "CryoPrison must slow trapped enemies by 40%");
                float wetAtCentroid = (float)InvokeMethod(wetness, "SampleWorld", new Vector2(0f, -1f / 3f));
                Assert.That(wetAtCentroid, Is.GreaterThan(0.05f), "CryoPrison must deposit wetness at triangle centroid");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(miteObj);
                UnityEngine.Object.DestroyImmediate(frostObj);
                UnityEngine.Object.DestroyImmediate(mirrorObj);
                UnityEngine.Object.DestroyImmediate(primaryObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SlingshotTether_FalseTriggerGuardedByPeakSeparation_AndSteamSupernovaCleanses()
        {
            GameObject root = new GameObject("SlingshotGateRoot");
            GameObject playerObj = new GameObject("Player");
            GameObject mirrorObj = new GameObject("Mirror");
            GameObject boundsObj = new GameObject("Bounds");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(20f, 12f);

                Component wetness = root.AddComponent(Type.GetType(WetnessTypeName, true));
                InvokeMethod(wetness, "ConfigureWorldBounds", bounds);
                wetness.GetType().GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wetness, null);
                InvokeMethod(wetness, "DepositWorld", Vector2.zero, 1.8f, 0.9f);

                playerObj.AddComponent(Type.GetType(DropletTypeName, true));
                Component split = playerObj.AddComponent(Type.GetType(SplitTypeName, true));
                Component link = root.AddComponent(Type.GetType(LinkTypeName, true));
                InvokeMethod(link, "Configure", split);
                Component combat = root.AddComponent(Type.GetType(CombatTypeName, true));
                Component contam = root.AddComponent(Type.GetType(ContamTypeName, true));
                Component morph = root.AddComponent(Type.GetType(MorphCtrlTypeName, true));

                InvokeMethod(morph, "Configure", split, link, combat, null, wetness, contam, null, null, bounds);
                Type morphEnum = Type.GetType(MorphEnumName, true);
                Type rewardEnum = Type.GetType(RewardEnumName, true);
                InvokeMethod(morph, "SelectPrimaryMorph", Enum.Parse(morphEnum, "SlingshotTether"));

                // Simulate a tiny separation (< 2.2m) re-merge -> MUST NOT launch Slingshot!
                InvokeMethod(split, "SetLastPeakSplitSeparationForTest", 1.1f);
                Type remergeResultType = Type.GetType("Glassfall.Gameplay.Droplet.ReMergeResult, Assembly-CSharp", true);
                object fastTinyMerge = Activator.CreateInstance(remergeResultType, new object[] { 5f, 5f, 10f, Vector2.zero, 6.0f });
                MethodInfo handleReMerge = morph.GetType().GetMethod("HandleReMergePerformed", BindingFlags.NonPublic | BindingFlags.Instance);
                handleReMerge.Invoke(morph, new[] { fastTinyMerge });
                Assert.That((int)GetProp(morph, "SlingshotLaunchCount"), Is.EqualTo(0), "Tiny separation merge must not launch Slingshot");

                // Wide separation (>= 2.2m) + fast closing speed -> MUST launch!
                InvokeMethod(split, "SetLastPeakSplitSeparationForTest", 3.5f);
                handleReMerge.Invoke(morph, new[] { fastTinyMerge });
                Assert.That((int)GetProp(morph, "SlingshotLaunchCount"), Is.EqualTo(1));

                // Also test VolatileTrail + SteamSupernova cleanse (-2.5% contamination)
                InvokeMethod(morph, "SelectSecondaryMorph", Enum.Parse(morphEnum, "VolatileTrail"));
                Type listType = typeof(List<>).MakeGenericType(rewardEnum);
                object rewards = Activator.CreateInstance(listType);
                listType.GetMethod("Add").Invoke(rewards, new[] { Enum.Parse(rewardEnum, "HydroSnap") });
                InvokeMethod(morph, "RefreshSynergyEvolutionsFromRewards", rewards, false);

                // Reset dodge safe frames from the Slingshot launch above before testing SteamSupernova cleanse!
                InvokeMethod(contam, "ResetForNewRun");
                InvokeMethod(contam, "ApplyMinorContaminationHit", 0.30f);
                float contamBefore = (float)GetProp(contam, "Value01");
                Assert.That(contamBefore, Is.EqualTo(0.30f).Within(0.01f));

                playerObj.transform.position = new Vector3(0f, -2f, 0f);
                mirrorObj.transform.position = new Vector3(0f, 2f, 0f);
                Component mirrorDroplet = mirrorObj.AddComponent(Type.GetType(DropletTypeName, true));
                SetField(split, "_splitActive", true);
                SetField(split, "_mirrorObject", mirrorObj);
                SetField(split, "_mirrorController", mirrorDroplet);

                InvokeMethod(morph, "StepForTest", 0.1f);
                Assert.That((float)GetProp(contam, "Value01"), Is.LessThan(contamBefore), "SteamSupernova must cleanse contamination on VolatileTrail ignition");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(mirrorObj);
                UnityEngine.Object.DestroyImmediate(playerObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private sealed class UnlockCounter
        {
            private readonly Action _cb;
            public UnlockCounter(Action cb) => _cb = cb;
            public void OnUnlock(object _) => _cb?.Invoke();
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, $"Field {name} missing on {target.GetType().Name}");
            f.SetValue(target, value);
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
