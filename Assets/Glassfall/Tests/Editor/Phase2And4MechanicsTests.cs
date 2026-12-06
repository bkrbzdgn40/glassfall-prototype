using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Glassfall.Tests
{
    public sealed class Phase2And4MechanicsTests
    {
        private const string WetnessGridTypeName =
            "Glassfall.Gameplay.Wetness.WetnessGrid, Assembly-CSharp";
        private const string SurfaceZoneTypeName =
            "Glassfall.Gameplay.Surface.SurfaceZone, Assembly-CSharp";
        private const string SurfaceTypeName =
            "Glassfall.Gameplay.Surface.SurfaceType, Assembly-CSharp";
        private const string ContaminationTypeName =
            "Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp";
        private const string CombatTypeName =
            "Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp";
        private const string SparkMiteTypeName =
            "Glassfall.Gameplay.Combat.SparkMite, Assembly-CSharp";
        private const string SnapMergeTypeName =
            "Glassfall.Gameplay.Combat.SnapMergeBurstSystem, Assembly-CSharp";
        private const string RewardTypeName =
            "Glassfall.Gameplay.Rewards.MidRunReward, Assembly-CSharp";
        private const string RewardRulesTypeName =
            "Glassfall.Gameplay.Rewards.MidRunRewardRules, Assembly-CSharp";

        [Test]
        public void WetnessGridEvaporateReducesLocalWetnessWithoutAffectingDistantCells()
        {
            Type gridType = Type.GetType(WetnessGridTypeName, true);
            object grid = Activator.CreateInstance(
                gridType,
                64,
                64,
                new Vector2(20f, 20f),
                Vector2.zero);

            Invoke(grid, "Deposit", Vector2.zero, 2f, 0.9f);
            Invoke(grid, "Deposit", new Vector2(6f, 0f), 2f, 0.9f);

            Invoke(grid, "Evaporate", Vector2.zero, 2.2f, 0.5f);

            float centerAfter = (float)Invoke(grid, "Sample", Vector2.zero);
            float distantAfter = (float)Invoke(grid, "Sample", new Vector2(6f, 0f));

            Assert.That(centerAfter, Is.EqualTo(0.4f).Within(0.02f));
            Assert.That(distantAfter, Is.EqualTo(0.9f).Within(0.02f));
        }

        [Test]
        public void SurfaceZoneHydrophobicAndWarmModifiersMatchDesign()
        {
            GameObject go = new GameObject("SurfaceZoneTest");
            try
            {
                Component zone = go.AddComponent(Type.GetType(SurfaceZoneTypeName, true));
                Type surfaceEnum = Type.GetType(SurfaceTypeName, true);

                Invoke(
                    zone,
                    "ConfigureRuntimeSurface",
                    Enum.Parse(surfaceEnum, "HydrophobicLane"),
                    new Vector2(5f, 1.5f),
                    null);
                object hydroMods = GetProperty(zone, "Modifiers");
                Assert.That((float)GetProperty(hydroMods, "Speed"), Is.GreaterThan(1.2f));
                Assert.That((float)GetProperty(hydroMods, "Drag"), Is.LessThan(0.7f));

                Invoke(
                    zone,
                    "ConfigureRuntimeSurface",
                    Enum.Parse(surfaceEnum, "WarmPatch"),
                    new Vector2(3f, 2f),
                    null);
                object warmMods = GetProperty(zone, "Modifiers");
                Assert.That((float)GetProperty(warmMods, "Speed"), Is.GreaterThanOrEqualTo(1f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DynamicSurfaceZonesConfigureAspectAndDistinctDiegeticShaderModes()
        {
            GameObject dirObj = new GameObject("SurfaceDirTest");
            GameObject boundsObj = new GameObject("BoundsTest");
            GameObject dropletObj = new GameObject("DropletTest");
            try
            {
                BoxCollider2D bounds = boundsObj.AddComponent<BoxCollider2D>();
                bounds.size = new Vector2(36f, 20f);

                Type dirType = Type.GetType("Glassfall.Gameplay.Surface.GlassEnvironmentDirector, Assembly-CSharp", true);
                Component dir = dirObj.AddComponent(dirType);
                Invoke(dir, "ApplyWorldTheme", 0, 12345, bounds, null, false);

                Transform hydro = dirObj.transform.Find("HydrophobicLane_Dynamic/SurfaceVisual");
                Transform warm = dirObj.transform.Find("WarmGlassPatch_Dynamic/SurfaceVisual");
                Transform sticky = dirObj.transform.Find("StickyGrimeZone_Dynamic/SurfaceVisual");

                Assert.That(hydro, Is.Not.Null, "HydrophobicLane_Dynamic visual missing");
                Assert.That(warm, Is.Not.Null, "WarmGlassPatch_Dynamic visual missing");
                Assert.That(sticky, Is.Not.Null, "StickyGrimeZone_Dynamic visual missing");

                Material hydroMat = hydro.GetComponent<SpriteRenderer>().sharedMaterial;
                Material warmMat = warm.GetComponent<SpriteRenderer>().sharedMaterial;
                Material stickyMat = sticky.GetComponent<SpriteRenderer>().sharedMaterial;

                Assert.That(hydroMat.GetFloat("_ZoneMode"), Is.EqualTo(0f).Within(0.01f));
                Assert.That(warmMat.GetFloat("_ZoneMode"), Is.EqualTo(1f).Within(0.01f));
                Assert.That(stickyMat.GetFloat("_ZoneMode"), Is.EqualTo(2f).Within(0.01f));
                Assert.That(hydroMat.GetFloat("_Aspect"), Is.GreaterThan(2.5f), "Speed lane must pass aspect ratio to avoid squashed chevrons");

                Type feedbackType = Type.GetType("Glassfall.Presentation.DropletSurfaceFeedback, Assembly-CSharp", true);
                MethodInfo ensure = feedbackType.GetMethod("EnsureInstalled", BindingFlags.Public | BindingFlags.Static);
                Component fb1 = (Component)ensure.Invoke(null, new object[] { dropletObj });
                Component fb2 = (Component)ensure.Invoke(null, new object[] { dropletObj });
                Assert.That(fb1, Is.Not.Null);
                Assert.That(fb2, Is.SameAs(fb1), "EnsureInstalled must be idempotent");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dropletObj);
                UnityEngine.Object.DestroyImmediate(boundsObj);
                UnityEngine.Object.DestroyImmediate(dirObj);
            }
        }

        [Test]
        public void ContaminationSystemMinorHitAppliesSmallChipWithoutOverkilling()
        {
            GameObject go = new GameObject("ContaminationMinorHitTest");
            try
            {
                Component contamination = go.AddComponent(Type.GetType(ContaminationTypeName, true));
                Invoke(contamination, "ResetForNewRun");

                float afterFirst = (float)Invoke(contamination, "ApplyMinorContaminationHit", 0.055f);
                float afterSecond = (float)Invoke(contamination, "ApplyMinorContaminationHit", 0.055f);

                Assert.That(afterFirst, Is.EqualTo(0.055f).Within(0.0001f));
                Assert.That(afterSecond, Is.EqualTo(0.11f).Within(0.0001f));
                Assert.That((bool)GetProperty(contamination, "HasFailed"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SplitLinkCombatMultiTargetBurstDamagesAndPushesRegisteredTargets()
        {
            GameObject combatObj = new GameObject("MultiTargetCombatTest");
            GameObject miteObj = new GameObject("BurstMiteTest");
            try
            {
                Component combat = combatObj.AddComponent(Type.GetType(CombatTypeName, true));
                Component mite = miteObj.AddComponent(Type.GetType(SparkMiteTypeName, true));
                miteObj.transform.position = new Vector3(1.0f, 0f, 0f);

                Invoke(combat, "RegisterTarget", mite);
                Assert.That((int)GetProperty(combat, "ExtraTargetCount"), Is.EqualTo(1));

                int hits = (int)Invoke(combat, "ApplyBurstInRadius", Vector2.zero, 2.2f, 5.0f, 0.8f);
                Assert.That(hits, Is.EqualTo(1));
                Assert.That((bool)GetProperty(mite, "IsDefeated"), Is.True);
                Assert.That(miteObj.transform.position.x, Is.GreaterThan(1.0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(miteObj);
                UnityEngine.Object.DestroyImmediate(combatObj);
            }
        }

        [Test]
        public void SplitLinkCombatArcSpillRewardEnablesAndResetsCleanly()
        {
            GameObject go = new GameObject("ArcSpillRewardTest");
            try
            {
                Component combat = go.AddComponent(Type.GetType(CombatTypeName, true));
                Assert.That((bool)GetProperty(combat, "ArcSpillRewardEnabled"), Is.False);

                Invoke(combat, "ApplyArcSpillReward", 3.6f, 0.45f);
                Assert.That((bool)GetProperty(combat, "ArcSpillRewardEnabled"), Is.True);

                Invoke(combat, "ResetRuntimeRewardTuning");
                Assert.That((bool)GetProperty(combat, "ArcSpillRewardEnabled"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SnapMergeBurstSystemRewardsToggleHydroSnapAndTidalRecoil()
        {
            GameObject go = new GameObject("SnapMergeRewardTest");
            try
            {
                Component burst = go.AddComponent(Type.GetType(SnapMergeTypeName, true));
                Assert.That((bool)GetProperty(burst, "HydroSnapEnabled"), Is.False);
                Assert.That((bool)GetProperty(burst, "TidalRecoilEnabled"), Is.False);

                Invoke(burst, "ApplyHydroSnapReward", 1.45f, 1.65f);
                Invoke(burst, "ApplyTidalRecoilReward");
                Assert.That((bool)GetProperty(burst, "HydroSnapEnabled"), Is.True);
                Assert.That((bool)GetProperty(burst, "TidalRecoilEnabled"), Is.True);

                Invoke(burst, "ResetRuntimeRewardTuning");
                Assert.That((bool)GetProperty(burst, "HydroSnapEnabled"), Is.False);
                Assert.That((bool)GetProperty(burst, "TidalRecoilEnabled"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MidRunRewardPoolIncludesBehaviorChangingRewardsInExpectedCategories()
        {
            Type rewardEnum = Type.GetType(RewardTypeName, true);
            Type rules = Type.GetType(RewardRulesTypeName, true);

            Assert.That(
                InvokeStatic(rules, "GetCategory", Enum.Parse(rewardEnum, "HydroSnap")).ToString(),
                Is.EqualTo("MergedMass"));
            Assert.That(
                InvokeStatic(rules, "GetCategory", Enum.Parse(rewardEnum, "ArcSpill")).ToString(),
                Is.EqualTo("WetnessConductivity"));
            Assert.That(
                InvokeStatic(rules, "GetCategory", Enum.Parse(rewardEnum, "TidalRecoil")).ToString(),
                Is.EqualTo("LinkSplit"));
        }

        private static object Invoke(
            object instance,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            return method.Invoke(instance, arguments);
        }

        private static object InvokeStatic(
            Type type,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = type.GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            return method.Invoke(null, arguments);
        }

        private static object GetProperty(
            object instance,
            string propertyName)
        {
            PropertyInfo prop = instance.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(prop, Is.Not.Null, propertyName);
            return prop.GetValue(instance);
        }
    }
}
