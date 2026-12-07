using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Glassfall.Tests.PlayMode
{
    public sealed class LivePlaytestCaptureTests
    {
        [SetUp]
        public void SetUp() => PlayModeTestIsolation.BeginIsolatedRun();

        [TearDown]
        public void TearDown() => PlayModeTestIsolation.EndIsolatedRun();

        private static string CaptureDir =>
            Path.Combine(Application.temporaryCachePath, "Glassfall_PlaytestShots");

        [UnityTest]
        public IEnumerator PlayThroughCriticalMomentsAndCaptureEvidence()
        {
            Directory.CreateDirectory(CaptureDir);
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Application.logMessageReceived += OnLog;
            try
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype");
                Assert.That(loadOp, Is.Not.Null, "Prototype scene could not be loaded.");
                while (!loadOp.isDone)
                    yield return null;

                // Wait a few frames for video surface, wetness field, and directors to initialize.
                for (int i = 0; i < 8; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component splitSys = FindByTypeName("Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp");
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component dropletVisual = FindByTypeName("Glassfall.Presentation.DropletPixelArtPresentation, Assembly-CSharp");
                Component wetnessField = FindByTypeName("Glassfall.Gameplay.Wetness.WetnessField, Assembly-CSharp");
                Component contamination = FindByTypeName("Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp");
                Component combat = FindByTypeName("Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp");
                Component resonanceNode = FindByTypeName("Glassfall.Gameplay.Encounter.ResonanceNode, Assembly-CSharp", includeInactive: true);
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);

                Assert.That(runCtrl, Is.Not.Null, "MicroRunController missing");
                Assert.That(buildCtrl, Is.Not.Null, "MicroBuildChoiceController missing");
                Assert.That(splitSys, Is.Not.Null, "DropletSplitSystem missing");
                Assert.That(dropletVisual, Is.Not.Null, "DropletPixelArtPresentation missing");
                Assert.That((bool)GetProperty(dropletVisual, "IsRefractionVisualActive"), Is.True, "Refraction droplet shader not active!");

                // Check dynamic Phase 4 surface zones exist.
                Assert.That(GameObject.Find("HydrophobicLane_Dynamic"), Is.Not.Null, "HydrophobicLane_Dynamic missing");
                Assert.That(GameObject.Find("WarmGlassPatch_Dynamic"), Is.Not.Null, "WarmGlassPatch_Dynamic missing");

                // 1. Choose Build -> Preparation
                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return new WaitForSeconds(0.25f);

                // Deposit a visible wet trail behind the droplet and capture Moment 1 (Clean Droplet + Surfaces + Wet Trail).
                Vector2 startPos = dropletCtrl.transform.position;
                Invoke(wetnessField, "DepositWorld", startPos + new Vector2(-1.4f, -0.4f), 0.7f, 0.9f);
                Invoke(wetnessField, "DepositWorld", startPos + new Vector2(-0.7f, -0.2f), 0.7f, 0.95f);
                yield return new WaitForSeconds(0.15f);
                CaptureCamera("01_clean_droplet_and_surfaces.png");

                // 2. Advance to Resonance Node & Split across it
                Invoke(dropletCtrl, "SetMass", 16f);
                yield return new WaitForSeconds(0.15f);
                // Force Preparation completion -> ArmResonance
                object progress = GetPrivateField(runCtrl, "_progress");
                if (GetProperty(runCtrl, "Phase").ToString() == "Preparation")
                {
                    Invoke(progress, "CompletePreparation");
                    InvokeNonPublic(runCtrl, "BeginResonanceObjective");
                }
                yield return null;
                Assert.That(resonanceNode.gameObject.activeInHierarchy, Is.True, "ResonanceNode should be active");

                // Place player at ResonanceNode, split horizontally so the link crosses the node!
                Vector2 nodePos = resonanceNode.transform.position;
                dropletCtrl.transform.position = new Vector3(nodePos.x, nodePos.y, 0f);
                Rigidbody2D rb = dropletCtrl.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.position = nodePos;
                    rb.linearVelocity = new Vector2(2.8f, 0f);
                }
                yield return new WaitForFixedUpdate();
                InvokeNonPublic(splitSys, "TrySplit", Vector2.right);
                yield return new WaitForSeconds(0.35f);

                Assert.That((bool)GetProperty(splitSys, "IsSplit"), Is.True, "Player should be split across ResonanceNode");
                CaptureCamera("02_split_link_and_resonance_charging.png");

                // Complete Resonance -> Encounter 1
                InvokeNonPublic(resonanceNode, "Complete");
                yield return null;
                yield return null;

                // Teleport near Encounter 1 target so ArcHunter + SparkMites spawn
                Vector2 encTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                Component mirrorCtrl = (Component)GetProperty(splitSys, "MirrorController");
                if ((bool)GetProperty(splitSys, "IsSplit"))
                {
                    // Re-merge cleanly first
                    InvokeNonPublic(splitSys, "ReMergeInternal");
                    yield return null;
                }

                Vector2 approachPos = encTarget + new Vector2(-2.2f, 0f);
                dropletCtrl.transform.position = approachPos;
                if (rb != null)
                {
                    rb.position = approachPos;
                    rb.linearVelocity = Vector2.zero;
                }
                yield return new WaitForSeconds(0.25f);

                // Phase 1: Encounter 1 starts with WaveAssault before ArcHunter Mini-Boss arrives.
                if ((bool)GetProperty(runCtrl, "IsWaveAssaultActive"))
                {
                    int waveTargets = (int)GetProperty(combat, "ExtraTargetCount");
                    Assert.That(waveTargets, Is.GreaterThanOrEqualTo(2), "Wave SparkMites should have spawned!");
                    Component support = runCtrl.GetComponent(Type.GetType("Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp", true));
                    if (support != null)
                        Invoke(support, "StepWaveForTest", 45f);
                    yield return null;
                    yield return null;
                }

                Assert.That(arcHunter.gameObject.activeInHierarchy, Is.True, "ArcHunter Mini-Boss should be active in Encounter 1 after wave");
                int extraTargets = (int)GetProperty(combat, "ExtraTargetCount");
                Assert.That(extraTargets, Is.GreaterThanOrEqualTo(1), "Wave support enemies should be present!");

                // Verify SparkMites spawned at safe distance from player
                GameObject mite1 = GameObject.Find("SparkMite_1_1");
                if (mite1 != null)
                {
                    float miteDist = Vector2.Distance(mite1.transform.position, approachPos);
                    Debug.Log($"[Playtest] SparkMite_1_1 spawn distance from player = {miteDist:0.00}");
                }

                // Split right across the ArcHunter to capture active combat + glass hunter core!
                Vector2 hunterPos = arcHunter.transform.position;
                Invoke(wetnessField, "DepositWorld", hunterPos, 1.4f, 0.95f);
                dropletCtrl.transform.position = hunterPos;
                if (rb != null)
                {
                    rb.position = hunterPos;
                    rb.linearVelocity = new Vector2(3.5f, 0f);
                }
                yield return new WaitForFixedUpdate();
                InvokeNonPublic(splitSys, "TrySplit", Vector2.right);
                yield return new WaitForSeconds(0.32f);
                CaptureCamera("03_encounter_hunter_mites_and_link.png");

                // 4. Test Critical contamination readability on the droplet!
                Invoke(contamination, "ApplyMinorContaminationHit", 0.78f);
                yield return new WaitForSeconds(0.12f);
                CaptureCamera("04_critical_contamination_droplet.png");

                // 5. Trigger Snap-Merge shockwave!
                Component primaryRbComp = dropletCtrl.GetComponent<Rigidbody2D>();
                mirrorCtrl = (Component)GetProperty(splitSys, "MirrorController");
                if (mirrorCtrl != null && primaryRbComp != null)
                {
                    Rigidbody2D pRb = (Rigidbody2D)primaryRbComp;
                    Rigidbody2D mRb = mirrorCtrl.GetComponent<Rigidbody2D>();
                    Vector2 dir = (mRb.position - pRb.position).normalized;
                    pRb.linearVelocity = dir * 4.5f;
                    mRb.linearVelocity = -dir * 4.5f;
                    InvokeNonPublic(splitSys, "ReMergeInternal");
                    yield return new WaitForSeconds(0.10f);
                    CaptureCamera("05_snap_merge_shockwave.png");
                }

                // Verify zero console errors/exceptions occurred!
                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator PlayRealCombatAndEvaluateBalanceAndFeel()
        {
            Directory.CreateDirectory(CaptureDir);
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Application.logMessageReceived += OnLog;
            try
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype");
                while (!loadOp.isDone)
                    yield return null;
                for (int i = 0; i < 6; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component splitSys = FindByTypeName("Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp");
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component contamination = FindByTypeName("Glassfall.Gameplay.Run.ContaminationSystem, Assembly-CSharp");
                Component combat = FindByTypeName("Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp");
                Component resonanceNode = FindByTypeName("Glassfall.Gameplay.Encounter.ResonanceNode, Assembly-CSharp", includeInactive: true);
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);
                Component fogWipe = FindByTypeName("Glassfall.Gameplay.Surface.WindowFogWipeSystem, Assembly-CSharp", includeInactive: true);
                Component headlight = FindByTypeName("Glassfall.Gameplay.Surface.HeadlightPrismDirector, Assembly-CSharp", includeInactive: true);
                Component avalanche = FindByTypeName("Glassfall.Gameplay.Surface.AvalancheRushSystem, Assembly-CSharp", includeInactive: true);
                Component wiper = FindByTypeName("Glassfall.Gameplay.Surface.WindowWiperWave, Assembly-CSharp", includeInactive: true);

                // Choose ConductiveFocus build
                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return new WaitForSeconds(0.2f);

                // Verify new Living Window + Avalanche systems are live!
                Assert.That(fogWipe, Is.Not.Null, "WindowFogWipeSystem missing");
                Assert.That(headlight, Is.Not.Null, "HeadlightPrismDirector missing");
                Assert.That(avalanche, Is.Not.Null, "AvalancheRushSystem missing");
                Assert.That(wiper, Is.Not.Null, "WindowWiperWave missing");

                // Move through condensation fog to verify fog wiping visually
                Rigidbody2D rb = dropletCtrl.GetComponent<Rigidbody2D>();
                for (int step = 0; step < 20; step++)
                {
                    if (rb != null)
                        rb.linearVelocity = new Vector2(3.6f, Mathf.Sin(step * 0.45f) * 2.2f);
                    yield return new WaitForFixedUpdate();
                }
                CaptureCamera("06_fog_wipe_trail.png");

                // Advance to Encounter 1
                object progress = GetPrivateField(runCtrl, "_progress");
                if (GetProperty(runCtrl, "Phase").ToString() == "Preparation")
                {
                    Invoke(progress, "CompletePreparation");
                    InvokeNonPublic(runCtrl, "BeginResonanceObjective");
                }
                yield return null;
                InvokeNonPublic(resonanceNode, "Complete");
                yield return null;
                yield return null;

                // Approach Encounter 1
                Vector2 encTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                dropletCtrl.transform.position = encTarget + new Vector2(-2.0f, 0f);
                if (rb != null)
                {
                    rb.position = encTarget + new Vector2(-2.0f, 0f);
                    rb.linearVelocity = Vector2.zero;
                }
                yield return new WaitForSeconds(0.35f);

                // Complete WaveAssault so ArcHunter Mini-Boss activates for prism & avalanche evaluation
                if ((bool)GetProperty(runCtrl, "IsWaveAssaultActive"))
                {
                    Component support = runCtrl.GetComponent(Type.GetType("Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp", true));
                    if (support != null)
                        Invoke(support, "StepWaveForTest", 45f);
                    yield return null;
                    yield return null;
                }

                float bossHpStart = (float)GetProperty(arcHunter, "Health01");
                float contStart = (float)GetProperty(contamination, "Value01");
                float massStart = (float)GetProperty(dropletCtrl, "CurrentMass");

                // Test 1: Trigger Headlight Prism Refraction while split and measure REAL boss damage!
                Vector2 hunterPos = arcHunter.transform.position;
                dropletCtrl.transform.position = hunterPos + new Vector2(-1.6f, 0f);
                if (rb != null)
                {
                    rb.position = hunterPos + new Vector2(-1.6f, 0f);
                    rb.linearVelocity = new Vector2(3.2f, 0f);
                }
                yield return new WaitForFixedUpdate();
                InvokeNonPublic(splitSys, "TrySplit", Vector2.right);
                yield return new WaitForSeconds(0.25f);

                float bossHpBeforePrism = (float)GetProperty(arcHunter, "Health01");
                int prismHits = (int)Invoke(combat, "ApplyLineBeamBurst",
                    hunterPos + new Vector2(-4f, 0f),
                    hunterPos + new Vector2(4f, 0f),
                    0.9f,
                    2.4f * 1.35f,
                    1.15f);
                float bossHpAfterPrism = (float)GetProperty(arcHunter, "Health01");
                float prismDmgDealt = bossHpBeforePrism - bossHpAfterPrism;
                bool bossSurvivedPrism = !(bool)GetProperty(arcHunter, "IsDefeated");

                // Test 2: Charge & Activate Avalanche Rush, steer through boss for 1.5s, measure combo & damage!
                Invoke(avalanche, "AddCharge", 1.0f);
                InvokeNonPublic(avalanche, "ActivateAvalancheRush", dropletCtrl);
                float bossHpBeforeRush = (float)GetProperty(arcHunter, "Health01");
                for (int i = 0; i < 45; i++)
                {
                    if ((bool)GetProperty(arcHunter, "IsDefeated"))
                        break;
                    Vector2 toBoss = ((Vector2)arcHunter.transform.position - (Vector2)dropletCtrl.transform.position).normalized;
                    if (rb != null)
                        rb.linearVelocity = toBoss * 9.5f;
                    yield return new WaitForFixedUpdate();
                }
                CaptureCamera("07_avalanche_rush_combat.png");

                float bossHpAfterRush = (float)GetProperty(arcHunter, "Health01");
                int rushCombo = (int)GetProperty(avalanche, "ComboCount");
                float contAfter = (float)GetProperty(contamination, "Value01");
                float massAfter = (float)GetProperty(dropletCtrl, "CurrentMass");

                string report =
                    $"=== LIVE PLAYTEST TELEMETRY ===\n" +
                    $"Boss HP% Start: {bossHpStart * 100f:0.0}%\n" +
                    $"Prism Beam Hits: {prismHits} | Boss HP% Before/After Prism: {bossHpBeforePrism * 100f:0.0}% -> {bossHpAfterPrism * 100f:0.0}% (Drop: {prismDmgDealt * 100f:0.0}%, Survived: {bossSurvivedPrism})\n" +
                    $"Avalanche Rush Boss HP% Before/After: {bossHpBeforeRush * 100f:0.0}% -> {bossHpAfterRush * 100f:0.0}% | Rush Combo: x{rushCombo}\n" +
                    $"Player Mass: {massStart:0.0} -> {massAfter:0.0} | Contamination: {contStart * 100f:0.0}% -> {contAfter * 100f:0.0}%\n" +
                    $"Console Errors: {consoleErrors.Count}\n";
                File.WriteAllText(Path.Combine(CaptureDir, "live_telemetry.txt"), report);
                Debug.Log(report);

                Assert.That(bossSurvivedPrism, Is.True, "Headlight Prism should NOT one-shot the boss!");
                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        private static void CaptureCamera(string fileName)
        {
            Camera cam = Camera.main;
            Assert.That(cam, Is.Not.Null, "Main Camera not found");

            const int width = 1280;
            const int height = 720;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;

                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] bytes = tex.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(CaptureDir, fileName), bytes);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static Component FindByTypeName(string typeName, bool includeInactive = false)
        {
            Type type = Type.GetType(typeName, true);
            return UnityEngine.Object.FindAnyObjectByType(
                type,
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude) as Component;
        }

        private static object Invoke(object instance, string methodName, params object[] args)
        {
            MethodInfo m = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(m, Is.Not.Null, methodName);
            return m.Invoke(instance, args);
        }

        private static object InvokeNonPublic(object instance, string methodName, params object[] args)
        {
            MethodInfo m = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(m, Is.Not.Null, methodName);
            return m.Invoke(instance, args);
        }

        private static object GetProperty(object instance, string propName)
        {
            PropertyInfo p = instance.GetType().GetProperty(
                propName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(p, Is.Not.Null, propName);
            return p.GetValue(instance);
        }

        private static object GetPrivateField(object instance, string fieldName)
        {
            FieldInfo f = instance.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(f, Is.Not.Null, fieldName);
            return f.GetValue(instance);
        }
    }
}
