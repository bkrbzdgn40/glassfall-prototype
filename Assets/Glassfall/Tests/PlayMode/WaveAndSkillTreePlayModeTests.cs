using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Glassfall.Tests.PlayMode
{
    public sealed class WaveAndSkillTreePlayModeTests
    {
        private const string StoreTypeName = "Glassfall.Gameplay.Meta.MetaProgressionStore, Assembly-CSharp";
        private const string ProfileTypeName = "Glassfall.Gameplay.Meta.MetaProgressionProfile, Assembly-CSharp";
        private const string NodeIdTypeName = "Glassfall.Gameplay.Meta.MetaSkillNodeId, Assembly-CSharp";
        private const string SkillOverlayTypeName = "Glassfall.Presentation.MetaSkillTreeOverlay, Assembly-CSharp";

        [UnityTest]
        public IEnumerator WaveAssaultTriggersMiniBossBanksXpAndAppliesSkillTreeOnNextRun()
        {
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Type store = Type.GetType(StoreTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type nodeIdType = Type.GetType(NodeIdTypeName, true);
            Type skillOverlay = Type.GetType(SkillOverlayTypeName, true);

            Application.logMessageReceived += OnLog;
            try
            {
                // Isolate MetaProgressionStore in memory so PlayerPrefs on disk is never polluted.
                object testProfile = Activator.CreateInstance(profileType);
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { testProfile });

                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                Assert.That(loadOp, Is.Not.Null);
                while (!loadOp.isDone)
                    yield return null;
                for (int i = 0; i < 6; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component combat = FindByTypeName("Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp");
                Component resonanceNode = FindByTypeName("Glassfall.Gameplay.Encounter.ResonanceNode, Assembly-CSharp", includeInactive: true);
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);

                Assert.That(runCtrl, Is.Not.Null);
                Assert.That(buildCtrl, Is.Not.Null);
                Assert.That(dropletCtrl, Is.Not.Null);
                Assert.That(combat, Is.Not.Null);
                Assert.That(arcHunter, Is.Not.Null);

                // 1. Choose Build -> Advance to Encounter 1
                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;
                yield return null;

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

                // 2. Arrive at Encounter 1 -> Wave Assault begins, ArcHunter Mini-Boss waits
                Vector2 encTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                MoveDroplet(dropletCtrl, encTarget + new Vector2(-1.8f, 0f));
                for (int i = 0; i < 4; i++)
                    yield return null;

                Assert.That((bool)GetProperty(runCtrl, "IsWaveAssaultActive"), Is.True, "Encounter 1 must start in WaveAssault");
                Assert.That(arcHunter.gameObject.activeInHierarchy, Is.False, "ArcHunter Mini-Boss must stay hidden during WaveAssault");
                Assert.That((int)GetProperty(combat, "ExtraTargetCount"), Is.GreaterThanOrEqualTo(3), "Opening wave pack must spawn");

                // Verify wave enemies spawned outside the active camera viewport
                Camera cam = Camera.main;
                if (cam != null && cam.orthographic)
                {
                    Vector2 camCenter = cam.transform.position;
                    float camHalfH = cam.orthographicSize;
                    float camHalfW = camHalfH * Mathf.Max(1f, cam.aspect);
                    Type miteType = Type.GetType("Glassfall.Gameplay.Combat.SparkMite, Assembly-CSharp", true);
                    Component[] spawnedMites = runCtrl.GetComponentsInChildren(miteType);
                    Assert.That(spawnedMites.Length, Is.GreaterThanOrEqualTo(1));
                    for (int m = 0; m < spawnedMites.Length; m++)
                    {
                        Vector2 p = spawnedMites[m].transform.position;
                        // Allow small inward travel across the 4 frames since spawn (~0.25u)
                        bool startedNearOrOutsideEdge =
                            Mathf.Abs(p.x - camCenter.x) > camHalfW - 0.5f ||
                            Mathf.Abs(p.y - camCenter.y) > camHalfH - 0.5f;
                        Assert.That(startedNearOrOutsideEdge, Is.True,
                            $"Wave enemy {spawnedMites[m].name} at {p} spawned too close inside camera ({camCenter}, {camHalfW:0.0}x{camHalfH:0.0})");
                    }
                }

                // 3. Complete wave -> Mini-Boss spawns with alert banner
                Component support = runCtrl.GetComponent(Type.GetType("Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp", true));
                Assert.That(support, Is.Not.Null);
                Invoke(support, "StepWaveForTest", 45f);
                yield return null;
                yield return null;

                Assert.That((bool)GetProperty(runCtrl, "IsWaveAssaultActive"), Is.False, "WaveAssault should finish");
                Assert.That(arcHunter.gameObject.activeInHierarchy, Is.True, "ArcHunter Mini-Boss must activate after wave");
                Assert.That((bool)GetProperty(arcHunter, "IsMiniBoss"), Is.True, "ArcHunter must be configured as Mini-Boss");
                Assert.That((float)GetProperty(runCtrl, "MiniBossAlertRemaining"), Is.GreaterThan(0f), "Mini-Boss alert should trigger");

                // 4. Defeat Mini-Boss via combat burst -> XP banks immediately
                Invoke(combat, "ApplyBurstInRadius", (Vector2)arcHunter.transform.position, 5f, 300f, 0f);
                yield return null;
                yield return null;

                int runXp = (int)GetProperty(runCtrl, "RunXpEarned");
                Assert.That(runXp, Is.GreaterThanOrEqualTo(85), "Defeating Mini-Boss must bank at least 85 XP");

                // 5. Level up & spend 2 points via MetaSkillTreeOverlay flow (StartingMass + SurfaceSpeed)
                store.GetMethod("AwardXp", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { 320, false });
                skillOverlay.GetMethod("Open", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { false, false });
                Assert.That((bool)skillOverlay.GetProperty("IsOpen", BindingFlags.Public | BindingFlags.Static).GetValue(null), Is.True);

                bool investedMass = (bool)store.GetMethod("TryInvestPoint", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { Enum.Parse(nodeIdType, "StartingMass") });
                bool investedSpeed = (bool)store.GetMethod("TryInvestPoint", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { Enum.Parse(nodeIdType, "SurfaceSpeed") });
                Assert.That(investedMass, Is.True, "Should invest 1 skill point into StartingMass");
                Assert.That(investedSpeed, Is.True, "Should invest 1 skill point into SurfaceSpeed");

                skillOverlay.GetMethod("Close", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                Assert.That((bool)skillOverlay.GetProperty("IsOpen", BindingFlags.Public | BindingFlags.Static).GetValue(null), Is.False);

                // 6. Start a fresh run (reload Prototype) -> verify StartingMass (+1.5) & SurfaceSpeed mirror inheritance!
                AsyncOperation reloadOp = SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                while (!reloadOp.isDone)
                    yield return null;
                for (int i = 0; i < 6; i++)
                    yield return null;

                runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component splitSys = FindByTypeName("Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp");

                float massBeforeRun = (float)GetProperty(dropletCtrl, "CurrentMass");
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;
                yield return null;

                object activeMods = GetProperty(runCtrl, "ActiveRunMetaModifiers");
                float massBonus = (float)GetProperty(activeMods, "StartingMassBonus");
                float massAfterRunStart = (float)GetProperty(dropletCtrl, "CurrentMass");

                Assert.That(massBonus, Is.EqualTo(1.5f).Within(0.001f));
                Assert.That(massAfterRunStart, Is.GreaterThanOrEqualTo(massBeforeRun + 1.4f),
                    "StartingMass skill node must apply to next run's droplet mass");

                // Split droplet and verify Mirror inherits SurfaceSpeed (1.05x) cleanly!
                Invoke(dropletCtrl, "SetMass", 14f);
                yield return new WaitForFixedUpdate();
                InvokeNonPublic(splitSys, "TrySplit", Vector2.right);
                yield return null;
                Component mirrorCtrl = (Component)GetProperty(splitSys, "MirrorController");
                Assert.That(mirrorCtrl, Is.Not.Null, "MirrorController should exist after split");
                Assert.That((float)GetProperty(mirrorCtrl, "MetaMoveSpeedMultiplier"), Is.EqualTo(1.05f).Within(0.001f),
                    "Mirror droplet must inherit SurfaceSpeed meta move-speed multiplier on split");

                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                skillOverlay.GetMethod("Close", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            }
        }

        [UnityTest]
        public IEnumerator WorldBossEncounterSkipsWaveAssaultAndStartsPureDuel()
        {
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Type store = Type.GetType(StoreTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);

            Application.logMessageReceived += OnLog;
            try
            {
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { Activator.CreateInstance(profileType) });

                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                while (!loadOp.isDone)
                    yield return null;
                for (int i = 0; i < 6; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);

                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;

                // Jump directly to Encounter 3 (World 1 Boss)
                object progress = GetPrivateField(runCtrl, "_progress");
                Invoke(progress, "CompletePreparation");
                Invoke(progress, "CompleteResonance"); // E1
                AdvanceOneEncounter(progress);          // E2
                AdvanceOneEncounter(progress);          // E3 (World Boss)
                InvokeNonPublic(runCtrl, "BeginCurrentEncounter");
                yield return null;

                Vector2 bossTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                MoveDroplet(dropletCtrl, bossTarget + new Vector2(-2.0f, -1.2f));
                for (int i = 0; i < 4; i++)
                    yield return null;

                Assert.That((bool)GetProperty(runCtrl, "IsWaveAssaultActive"), Is.False, "World Boss must NEVER enter WaveAssault");
                Assert.That((bool)GetProperty(arcHunter, "IsWorldBoss"), Is.True);
                Assert.That((bool)GetProperty(arcHunter, "IsMiniBoss"), Is.False);
                Assert.That(arcHunter.gameObject.activeInHierarchy, Is.True);
                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            }
        }

        [UnityTest]
        public IEnumerator LiquidFormUnlocksOnWorldBossAndAppliesModifiersToNextRunAndMirror()
        {
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Type store = Type.GetType(StoreTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type formIdType = Type.GetType("Glassfall.Gameplay.Meta.LiquidFormId, Assembly-CSharp", true);
            Type formOverlayType = Type.GetType("Glassfall.Presentation.LiquidFormOverlay, Assembly-CSharp", true);

            Application.logMessageReceived += OnLog;
            try
            {
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { Activator.CreateInstance(profileType) });

                // Defeat World 1 Boss -> Mercury unlocks -> select via gallery flow
                store.GetMethod("RecordWorldBossDefeated", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { 0 });
                formOverlayType.GetMethod("Open", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { false });
                Assert.That((bool)formOverlayType.GetProperty("IsOpen", BindingFlags.Public | BindingFlags.Static).GetValue(null), Is.True);

                object mercuryId = Enum.Parse(formIdType, "Mercury");
                bool selected = (bool)store.GetMethod("TrySelectLiquidForm", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { mercuryId });
                Assert.That(selected, Is.True, "Mercury should be selectable after World 1 Boss defeat");

                formOverlayType.GetMethod("Close", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);

                // Load Prototype scene and start a run with Mercury active
                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                while (!loadOp.isDone)
                    yield return null;
                for (int i = 0; i < 6; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component splitSys = FindByTypeName("Glassfall.Gameplay.Droplet.DropletSplitSystem, Assembly-CSharp");
                Component dropletVisual = FindByTypeName("Glassfall.Presentation.DropletPixelArtPresentation, Assembly-CSharp");

                float massBefore = (float)GetProperty(dropletCtrl, "CurrentMass");
                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;
                yield return null;

                Assert.That(GetProperty(runCtrl, "ActiveRunLiquidForm").ToString(), Is.EqualTo("Mercury"));
                Assert.That((float)GetProperty(dropletCtrl, "CurrentMass"), Is.GreaterThanOrEqualTo(massBefore + 2.4f));
                Assert.That((float)GetProperty(dropletCtrl, "MetaMoveSpeedMultiplier"), Is.EqualTo(0.92f).Within(0.001f));
                Assert.That((float)GetProperty(dropletCtrl, "LiquidWarmEvaporationMultiplier"), Is.EqualTo(0.40f).Within(0.001f));
                Assert.That(GetProperty(dropletVisual, "AppliedLiquidForm").ToString(), Is.EqualTo("Mercury"));

                // Split and verify Mirror droplet inherits Mercury speed & heat-resistance multipliers
                Invoke(dropletCtrl, "SetMass", 14f);
                yield return new WaitForFixedUpdate();
                InvokeNonPublic(splitSys, "TrySplit", Vector2.right);
                yield return null;

                Component mirrorCtrl = (Component)GetProperty(splitSys, "MirrorController");
                Assert.That(mirrorCtrl, Is.Not.Null);
                Assert.That((float)GetProperty(mirrorCtrl, "MetaMoveSpeedMultiplier"), Is.EqualTo(0.92f).Within(0.001f));
                Assert.That((float)GetProperty(mirrorCtrl, "LiquidWarmEvaporationMultiplier"), Is.EqualTo(0.40f).Within(0.001f));

                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                formOverlayType.GetMethod("Close", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            }
        }

        [UnityTest]
        public IEnumerator ActiveRelicsAndBranchRoomChoicesIntegrateCleanlyInLiveRun()
        {
            List<string> consoleErrors = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception)
                    consoleErrors.Add($"{type}: {condition}");
            }

            Type store = Type.GetType(StoreTypeName, true);
            Type profileType = Type.GetType(ProfileTypeName, true);
            Type relicIdType = Type.GetType("Glassfall.Gameplay.Relics.RelicId, Assembly-CSharp", true);
            Type branchRoomType = Type.GetType("Glassfall.Gameplay.Run.BranchRoomType, Assembly-CSharp", true);

            Application.logMessageReceived += OnLog;
            try
            {
                store.GetMethod("SetInMemoryProfileForTests", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { Activator.CreateInstance(profileType) });

                AsyncOperation loadOp = SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                while (!loadOp.isDone)
                    yield return null;
                for (int i = 0; i < 6; i++)
                    yield return null;

                Component runCtrl = FindByTypeName("Glassfall.Gameplay.Run.MicroRunController, Assembly-CSharp");
                Component buildCtrl = FindByTypeName("Glassfall.Gameplay.Builds.MicroBuildChoiceController, Assembly-CSharp");
                Component dropletCtrl = FindByTypeName("Glassfall.Gameplay.Droplet.DropletController, Assembly-CSharp");
                Component combat = FindByTypeName("Glassfall.Gameplay.Combat.SplitLinkCombat, Assembly-CSharp");
                Component resonanceNode = FindByTypeName("Glassfall.Gameplay.Encounter.ResonanceNode, Assembly-CSharp", includeInactive: true);
                Component arcHunter = FindByTypeName("Glassfall.Gameplay.Combat.ArcHunter, Assembly-CSharp", includeInactive: true);
                Component rewardCtrl = FindByTypeName("Glassfall.Gameplay.Rewards.MidRunRewardController, Assembly-CSharp");
                Component relicCtrl = (Component)GetProperty(runCtrl, "RelicController");

                Assert.That(relicCtrl, Is.Not.Null, "ActiveRelicController must auto-install on MicroRunController");

                // 1. Choose Build -> Complete Encounter 1 Wave + Mini-Boss -> First Standard Relic drops automatically!
                Type buildEnum = Type.GetType("Glassfall.Gameplay.Builds.MicroBuildChoice, Assembly-CSharp", true);
                Invoke(buildCtrl, "TryChoose", Enum.Parse(buildEnum, "ConductiveFocus"));
                yield return null;

                object progress = GetPrivateField(runCtrl, "_progress");
                Invoke(progress, "CompletePreparation");
                InvokeNonPublic(runCtrl, "BeginResonanceObjective");
                yield return null;
                InvokeNonPublic(resonanceNode, "Complete");
                yield return null;

                Vector2 encTarget = (Vector2)GetProperty(runCtrl, "CurrentEncounterTargetPosition");
                MoveDroplet(dropletCtrl, encTarget + new Vector2(-1.6f, 0f));
                for (int i = 0; i < 4; i++)
                    yield return null;

                Component support = runCtrl.GetComponent(Type.GetType("Glassfall.Gameplay.Combat.EncounterSupportDirector, Assembly-CSharp", true));
                Invoke(support, "StepWaveForTest", 45f);
                yield return null;
                yield return null;

                Invoke(combat, "ApplyBurstInRadius", (Vector2)arcHunter.transform.position, 5f, 300f, 0f);
                yield return null;
                yield return null;

                Assert.That((bool)GetProperty(relicCtrl, "HasAnyRelic"), Is.True,
                    "Defeating Encounter 1 Mini-Boss must award a Standard Active Relic");

                // 2. Finish RewardChoice -> Branching Room Choice modal opens with 2 distinct doors & freezes Time.timeScale
                if (rewardCtrl != null)
                {
                    if (!(bool)GetProperty(rewardCtrl, "IsChoosing"))
                    {
                        // Fast-forward completion beat so reward modal opens
                        runCtrl.GetType()
                            .GetField("_encounterCompletionBeatRemaining", BindingFlags.Instance | BindingFlags.NonPublic)
                            .SetValue(runCtrl, 0f);
                        yield return null;
                        yield return null;
                    }
                    if ((bool)GetProperty(rewardCtrl, "IsChoosing"))
                    {
                        object firstChoice = Invoke(rewardCtrl, "GetActiveChoice", 0);
                        Invoke(rewardCtrl, "TryChoose", firstChoice);
                    }
                }
                yield return null;
                yield return null;

                Assert.That((bool)GetProperty(runCtrl, "IsChoosingNextRoom"), Is.True,
                    "Branching Room 2-door choice must open between E1 and E2");
                object optA = GetProperty(runCtrl, "ActiveRoomOptionA");
                object optB = GetProperty(runCtrl, "ActiveRoomOptionB");
                Assert.That(optA, Is.Not.EqualTo(optB), "Two offered room options must be distinct");
                Assert.That(Time.timeScale, Is.EqualTo(0f).Within(0.001f), "TimeScale must be frozen during Room Choice");

                // 3. Pick Option A -> unfreezes timeScale, advances to Recovery, and activates room buff
                bool choseRoom = (bool)Invoke(runCtrl, "TryChooseNextRoom", optA);
                Assert.That(choseRoom, Is.True);
                Assert.That((bool)GetProperty(runCtrl, "IsChoosingNextRoom"), Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.001f), "TimeScale must restore after choosing Room");
                Assert.That(GetProperty(runCtrl, "Phase").ToString(), Is.EqualTo("Recovery"));
                Assert.That(GetProperty(runCtrl, "ActiveEncounterRoomBuff"), Is.EqualTo(optA));

                // 4. Equip a World Boss Core Relic into slot 1 and activate slot 0 & slot 1 cleanly in Recovery
                object bossCore = Enum.Parse(relicIdType, "FogWardenCore");
                Assert.That((bool)Invoke(relicCtrl, "TryEquipRelic", bossCore, 1), Is.True);
                Assert.That((bool)Invoke(relicCtrl, "TryActivateSlot", 0), Is.True);
                Assert.That((bool)Invoke(relicCtrl, "TryActivateSlot", 1), Is.True);
                Assert.That((bool)Invoke(relicCtrl, "IsSlotReady", 0), Is.False);
                Assert.That((bool)Invoke(relicCtrl, "IsSlotReady", 1), Is.False);
                yield return null;

                Assert.That(consoleErrors, Is.Empty, "Console errors detected:\n" + string.Join("\n", consoleErrors));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                Time.timeScale = 1f;
                store.GetMethod("ClearTestOverride", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            }
        }

        private static void MoveDroplet(Component dropletCtrl, Vector2 pos)
        {
            dropletCtrl.transform.position = pos;
            Rigidbody2D rb = dropletCtrl.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = pos;
                rb.linearVelocity = Vector2.zero;
            }
        }

        private static void AdvanceOneEncounter(object progress)
        {
            Invoke(progress, "DefeatEncounter");
            Invoke(progress, "CompleteRewardChoice");
            Invoke(progress, "CompleteRecovery");
            Invoke(progress, "FinishIntermission");
        }

        private static Component FindByTypeName(string typeName, bool includeInactive = false)
        {
            Type type = Type.GetType(typeName, true);
            UnityEngine.Object[] all = UnityEngine.Object.FindObjectsByType(
                type,
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            return all != null && all.Length > 0 ? all[0] as Component : null;
        }

        private static object GetProperty(object obj, string name)
        {
            PropertyInfo p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(p, Is.Not.Null, $"Property {name} missing on {obj.GetType().Name}");
            return p.GetValue(obj);
        }

        private static object GetPrivateField(object obj, string name)
        {
            FieldInfo f = obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, $"Field {name} missing on {obj.GetType().Name}");
            return f.GetValue(obj);
        }

        private static object Invoke(object obj, string name, params object[] args)
        {
            MethodInfo m = obj.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, $"Method {name} missing on {obj.GetType().Name}");
            ParameterInfo[] ps = m.GetParameters();
            if (args.Length == ps.Length)
                return m.Invoke(obj, args);
            object[] padded = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
                padded[i] = i < args.Length ? args[i] : ps[i].DefaultValue;
            return m.Invoke(obj, padded);
        }

        private static object InvokeNonPublic(object obj, string name, params object[] args)
        {
            MethodInfo m = obj.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(m, Is.Not.Null, $"NonPublic method {name} missing on {obj.GetType().Name}");
            return m.Invoke(obj, args);
        }
    }
}
