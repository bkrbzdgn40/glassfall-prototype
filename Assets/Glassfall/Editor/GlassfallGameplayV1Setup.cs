#if UNITY_EDITOR
using Glassfall.Gameplay.Builds;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Encounter;
using Glassfall.Gameplay.Link;
using Glassfall.Gameplay.Run;
using Glassfall.Gameplay.Wetness;
using Glassfall.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glassfall.EditorTools
{
    public static class GlassfallGameplayV1Setup
    {
        private const string RootName = "GameplayV1";
        private const string LinkName = "SplitLinkSystem";
        private const string ResonanceName = "ResonanceNode";
        private const string HunterName = "ArcHunter";
        private const string BuildChoiceName = "MicroBuildChoiceV1";
        private const string BroadArcHaloName = "BroadArcDamageHalo";
        private const string MicroRunName = "MicroRunV1";
        private const string NeutralSpawnerName = "NeutralDropletSpawner";
        private const string NeutralSpawnAreaName = "NeurtalSpawnArea";

        [MenuItem("Tools/Glassfall/Gameplay V1/1 - Setup Resonance Node V1")]
        public static void SetupResonanceNode()
        {
            if (!TryGetRequiredSceneObjects(
                    out GameObject arena,
                    out DropletSplitSystem splitSystem))
            {
                return;
            }

            GameObject root = EnsureChild(arena, RootName);
            SplitLinkSystem linkSystem = EnsureLinkSystem(root, splitSystem);
            ResonanceNode node = EnsureResonanceNode(root, linkSystem);

            MarkDirtyAndSelect(node.gameObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Resonance Node V1",
                "Kurulum tamamlandı.\n\n" +
                "Hierarchy: Arena > GameplayV1 altında SplitLinkSystem ve " +
                "ResonanceNode oluşturuldu.\n\n" +
                "Ctrl+S ile sahneyi kaydet. Play'e bas, SPACE ile split ol " +
                "ve çizgiyi node'un üzerinden yaklaşık 0.8 saniye geçir.",
                "Tamam");
        }

        [MenuItem("Tools/Glassfall/Gameplay V1/2 - Setup Arc Hunter V1")]
        public static void SetupArcHunter()
        {
            if (!TryGetRequiredSceneObjects(
                    out GameObject arena,
                    out DropletSplitSystem splitSystem))
            {
                return;
            }

            GameObject root = EnsureChild(arena, RootName);
            SplitLinkSystem linkSystem = EnsureLinkSystem(root, splitSystem);
            EnsureResonanceNode(root, linkSystem);
            ArcHunter hunter = EnsureArcHunter(root, linkSystem);
            EnsureCombat(root, linkSystem, hunter);

            MarkDirtyAndSelect(hunter.gameObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Arc Hunter V1",
                "Combat kurulumu tamamlandı.\n\n" +
                "ArcHunter, SplitLinkCombat ve gerekli referanslar otomatik " +
                "bağlandı.\n\n" +
                "Ctrl+S ile kaydet. Play'e bas. Merged halde düşman hasar " +
                "almamalı. SPACE ile split olduktan sonra düşmanı link'in " +
                "ORTA kısmıyla kes.",
                "Tamam");
        }

        [MenuItem(
            "Tools/Glassfall/Gameplay V1/3 - Enable Wetness x Link Combat V1")]
        public static void SetupWetnessLinkCombat()
        {
            if (!TryGetRequiredSceneObjects(
                    out GameObject arena,
                    out DropletSplitSystem splitSystem))
            {
                return;
            }

            WetnessField wetnessField =
                Object.FindAnyObjectByType<WetnessField>();
            if (wetnessField == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Wetness x Link kurulamadı",
                    "Scene içinde WetnessField bulunamadı.\n\n" +
                    "Prototype scene'in doğru ve güncel olduğundan emin ol.",
                    "Tamam");
                return;
            }

            GameObject root = EnsureChild(arena, RootName);
            SplitLinkSystem linkSystem = EnsureLinkSystem(root, splitSystem);
            EnsureResonanceNode(root, linkSystem);
            ArcHunter hunter = EnsureArcHunter(root, linkSystem);
            SplitLinkCombat combat = EnsureCombat(root, linkSystem, hunter);

            Undo.RecordObject(combat, "Enable Wetness x Link Combat V1");
            combat.ConfigureWetness(wetnessField);
            EditorUtility.SetDirty(combat);

            MarkDirtyAndSelect(hunter.gameObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Wetness x Link Combat V1",
                "Kurulum tamamlandı.\n\n" +
                "SplitLinkCombat artık CPU WetnessField'i kullanıyor.\n\n" +
                "Ctrl+S ile sahneyi kaydet ve Play Mode testine geç.",
                "Tamam");
        }

        [MenuItem(
            "Tools/Glassfall/Gameplay V1/4 - Setup Micro Build Choice V1")]
        public static void SetupMicroBuildChoice()
        {
            if (!TryGetBuildDependencies(
                    out GameObject root,
                    out SplitLinkCombat combat,
                    out WetnessField wetnessField))
            {
                return;
            }

            Undo.RecordObject(combat, "Configure Micro Build Choice V1");
            combat.ConfigureWetness(wetnessField);
            combat.ResetRuntimeBuildTuning();
            EditorUtility.SetDirty(combat);

            GameObject choiceObject = EnsureChild(root, BuildChoiceName);
            MicroBuildChoiceController controller =
                GetOrAddComponent<MicroBuildChoiceController>(choiceObject);
            controller.Configure(combat);

            MicroBuildChoiceOverlay overlay =
                GetOrAddComponent<MicroBuildChoiceOverlay>(choiceObject);
            overlay.Configure(controller);

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(overlay);
            MarkDirtyAndSelect(choiceObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Micro Build Choice V1",
                "Kurulum tamamlandı.\n\n" +
                "Ctrl+S ile sahneyi kaydet.\n\n" +
                "Play Mode:\n" +
                "1 = Conductive Focus\n" +
                "2 = Broad Arc\n" +
                "3 = Capacitor\n\n" +
                "Her build'i ayrı Play session'da test et.",
                "Tamam");
        }

        [MenuItem(
            "Tools/Glassfall/Gameplay V1/5 - Setup Build Readability Polish V1")]
        public static void SetupBuildReadabilityPolish()
        {
            if (!TryGetBuildDependencies(
                    out GameObject root,
                    out SplitLinkCombat combat,
                    out _))
            {
                return;
            }

            MicroBuildChoiceController controller =
                Object.FindAnyObjectByType<MicroBuildChoiceController>();
            MicroBuildChoiceOverlay overlay =
                Object.FindAnyObjectByType<MicroBuildChoiceOverlay>();
            SplitLinkVisual linkVisual =
                Object.FindAnyObjectByType<SplitLinkVisual>();
            ArcHunterVisual hunterVisual =
                Object.FindAnyObjectByType<ArcHunterVisual>();

            if (controller == null ||
                overlay == null ||
                linkVisual == null ||
                hunterVisual == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Build Readability kurulamadı",
                    "Micro Build Choice V1 presentation bağımlılıkları " +
                    "bulunamadı.\n\n" +
                    "Önce 4 - Setup Micro Build Choice V1 menüsünü çalıştır.",
                    "Tamam");
                return;
            }

            GameObject haloObject =
                EnsureChild(linkVisual.gameObject, BroadArcHaloName);
            LineRenderer halo =
                GetOrAddComponent<LineRenderer>(haloObject);

            Undo.RecordObject(
                linkVisual,
                "Configure Build Readability Polish V1");
            Undo.RecordObject(
                hunterVisual,
                "Configure Build Readability Polish V1");
            Undo.RecordObject(
                overlay,
                "Configure Build Readability Polish V1");

            linkVisual.ConfigureReadability(
                controller,
                combat,
                halo);
            hunterVisual.ConfigureReadability(
                controller,
                combat);
            overlay.Configure(controller);

            EditorUtility.SetDirty(linkVisual);
            EditorUtility.SetDirty(hunterVisual);
            EditorUtility.SetDirty(overlay);
            EditorUtility.SetDirty(halo);

            MarkDirtyAndSelect(controller.gameObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Build Readability Polish V1",
                "Kurulum tamamlandı.\n\n" +
                "Ctrl+S ile sahneyi kaydet.\n\n" +
                "Conductive Focus: wet hedefte cyan pulse güçlenir.\n" +
                "Broad Arc: gerçek trimmed damage bandı geniş halo olarak " +
                "görünür.\n" +
                "Capacitor: link charge oldukça sarı/beyaz tona yaklaşır ve " +
                "kalınlaşır.\n\n" +
                "Seçili build ve aktif durumu sol üstte kalıcı görünür.",
                "Tamam");
        }

        [MenuItem(
            "Tools/Glassfall/Gameplay V1/6 - Setup Micro Run V1")]
        public static void SetupMicroRun()
        {
            if (!TryGetBuildDependencies(
                    out GameObject root,
                    out SplitLinkCombat combat,
                    out _))
            {
                return;
            }

            MicroBuildChoiceController buildController =
                Object.FindAnyObjectByType<MicroBuildChoiceController>();
            ResonanceNode resonanceNode =
                Object.FindAnyObjectByType<ResonanceNode>();
            ArcHunter hunter =
                Object.FindAnyObjectByType<ArcHunter>();

            if (buildController == null ||
                resonanceNode == null ||
                hunter == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Micro Run kurulamadı",
                    "Build choice, Resonance Node veya Arc Hunter bulunamadı.\n\n" +
                    "Önce 1-5 numaralı Gameplay V1 kurulumlarının mevcut " +
                    "sahnede tamamlandığından emin ol.",
                    "Tamam");
                return;
            }

            GameObject runObject = EnsureChild(root, MicroRunName);
            MicroRunController run =
                GetOrAddComponent<MicroRunController>(runObject);
            run.Configure(
                buildController,
                resonanceNode,
                hunter,
                combat);

            MicroRunOverlay overlay =
                GetOrAddComponent<MicroRunOverlay>(runObject);
            overlay.Configure(run, buildController);

            EditorUtility.SetDirty(run);
            EditorUtility.SetDirty(overlay);

            MarkDirtyAndSelect(runObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Micro Run V1",
                "Kurulum tamamlandı.\n\n" +
                "Ctrl+S ile sahneyi kaydet.\n\n" +
                "Play Mode akışı:\n" +
                "1. Build seç.\n" +
                "2. Resonance Node'u link ile charge et.\n" +
                "3. Üç Arc Hunter encounter'ını sırayla temizle.\n" +
                "4. Run Complete ekranını gör.\n\n" +
                "Aynı Arc Hunter yeniden kullanılır; yeni enemy framework " +
                "veya wave sistemi eklenmedi.",
                "Tamam");
        }

        [MenuItem(
            "Tools/Glassfall/Gameplay V1/7 - Setup Encounter Variation V1")]
        public static void SetupEncounterVariation()
        {
            if (!TryGetBuildDependencies(
                    out GameObject root,
                    out SplitLinkCombat combat,
                    out WetnessField wetnessField))
            {
                return;
            }

            MicroBuildChoiceController buildController =
                Object.FindAnyObjectByType<MicroBuildChoiceController>();
            ResonanceNode resonanceNode =
                Object.FindAnyObjectByType<ResonanceNode>();
            ArcHunter hunter = Object.FindAnyObjectByType<ArcHunter>();

            if (buildController == null || resonanceNode == null ||
                hunter == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Encounter Variation kurulamadı",
                    "Build choice, Resonance Node veya Arc Hunter bulunamadı.\n\n" +
                    "Önce 1-6 numaralı Gameplay V1 kurulumlarını mevcut " +
                    "sahnede tamamla.",
                    "Tamam");
                return;
            }

            GameObject runObject = EnsureChild(root, MicroRunName);
            MicroRunController run =
                GetOrAddComponent<MicroRunController>(runObject);
            run.Configure(
                buildController,
                resonanceNode,
                hunter,
                combat);
            run.ConfigureEncounterVariation(new[]
            {
                new Vector2(-4.0f, 2.5f),
                new Vector2(4.0f, 2.5f),
                new Vector2(0.0f, -3.0f)
            });

            hunter.ConfigureWetness(wetnessField);

            MicroRunOverlay overlay =
                GetOrAddComponent<MicroRunOverlay>(runObject);
            overlay.Configure(run, buildController);

            EditorUtility.SetDirty(run);
            EditorUtility.SetDirty(hunter);
            EditorUtility.SetDirty(overlay);
            MarkDirtyAndSelect(runObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Encounter Variation V1",
                "Kurulum tamamlandı.\n\n" +
                "Encounter 1: Arc Hunter / Chase\n" +
                "Encounter 2: Strafe Hunter\n" +
                "Encounter 3: Wet-Route Hunter\n\n" +
                "Aynı ArcHunter yeniden kullanılır; yeni enemy framework, " +
                "projectile veya wave sistemi eklenmedi.\n\n" +
                "Ctrl+S ile sahneyi kaydet, ardından Play'e bas.",
                "Tamam");
        }

        [MenuItem(
            "Tools/Glassfall/Gameplay V1/8 - Setup Mass Economy + Neutral Spawn V1")]
        public static void SetupMassEconomyNeutralSpawn()
        {
            if (!TryGetBuildDependencies(
                    out GameObject root,
                    out SplitLinkCombat combat,
                    out _))
            {
                return;
            }

            DropletSplitSystem splitSystem =
                Object.FindAnyObjectByType<DropletSplitSystem>();
            MicroBuildChoiceController buildController =
                Object.FindAnyObjectByType<MicroBuildChoiceController>();
            ResonanceNode resonanceNode =
                Object.FindAnyObjectByType<ResonanceNode>();
            ArcHunter hunter = Object.FindAnyObjectByType<ArcHunter>();

            GameObject arena = GameObject.Find("Arena");
            if (splitSystem == null || buildController == null ||
                resonanceNode == null || hunter == null || arena == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Mass Economy kurulamadı",
                    "Micro Run veya player bağımlılıkları bulunamadı.\n\n" +
                    "Önce 1-7 numaralı Gameplay V1 kurulumlarını tamamla.",
                    "Tamam");
                return;
            }

            GameObject prefabObject = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Glassfall/Gameplay/Droplet/Prefabs/NeutralDroplet.prefab");
            NeutralDroplet prefab = prefabObject != null
                ? prefabObject.GetComponent<NeutralDroplet>()
                : null;
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Mass Economy kurulamadı",
                    "NeutralDroplet prefab bulunamadı.",
                    "Tamam");
                return;
            }

            DropletMergeSystem mergeSystem =
                splitSystem.GetComponent<DropletMergeSystem>();
            if (mergeSystem == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Mass Economy kurulamadı",
                    "Droplet üzerinde DropletMergeSystem bulunamadı.",
                    "Tamam");
                return;
            }

            NeutralDropletSpawner spawner =
                Object.FindAnyObjectByType<NeutralDropletSpawner>();
            if (spawner == null)
            {
                GameObject spawnerObject = EnsureChild(arena, NeutralSpawnerName);
                spawner = GetOrAddComponent<NeutralDropletSpawner>(spawnerObject);
            }

            GameObject areaObject = GameObject.Find(NeutralSpawnAreaName);
            if (areaObject == null)
                areaObject = GameObject.Find("NeutralSpawnArea");
            if (areaObject == null)
            {
                areaObject = EnsureChild(arena, "NeutralSpawnArea");
                BoxCollider2D createdArea =
                    GetOrAddComponent<BoxCollider2D>(areaObject);
                createdArea.isTrigger = true;
                createdArea.size = new Vector2(22f, 12f);
                EditorUtility.SetDirty(createdArea);
            }

            Collider2D spawnArea = areaObject.GetComponent<Collider2D>();
            if (spawnArea == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Mass Economy kurulamadı",
                    "Neutral spawn area üzerinde Collider2D bulunamadı.",
                    "Tamam");
                return;
            }

            Undo.RecordObject(mergeSystem, "Configure Mass Economy V1");
            mergeSystem.ConfigureNeutralCollection(
                NeutralCollectionRules.DefaultMergedMultiplier,
                NeutralCollectionRules.DefaultSplitMultiplier);

            Undo.RecordObject(spawner, "Configure Mass Economy Neutral Spawn V1");
            spawner.ConfigureRunSpawning(
                prefab,
                spawnArea,
                splitSystem,
                initialCount: 6,
                targetAlive: 6,
                maxAlive: 8,
                budget: 14,
                refillInterval: 4f,
                playerDistance: 1.5f,
                spacing: 0.35f,
                controlledByRun: true,
                randomizeSeed: true);

            GameObject runObject = EnsureChild(root, MicroRunName);
            MicroRunController run =
                GetOrAddComponent<MicroRunController>(runObject);
            run.Configure(buildController, resonanceNode, hunter, combat);
            run.ConfigureMassEconomy(spawner);

            MicroRunOverlay overlay =
                GetOrAddComponent<MicroRunOverlay>(runObject);
            overlay.Configure(run, buildController);
            overlay.ConfigureMass(splitSystem);

            EditorUtility.SetDirty(mergeSystem);
            EditorUtility.SetDirty(spawner);
            EditorUtility.SetDirty(run);
            EditorUtility.SetDirty(overlay);
            MarkDirtyAndSelect(runObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Mass Economy + Neutral Spawn V1",
                "Kurulum tamamlandı.\n\n" +
                "Merged form neutral mass'in %100'ünü toplar.\n" +
                "Split form neutral mass'in %60'ını toplar.\n" +
                "Run başında 6 neutral hedef popülasyonu kurulur.\n" +
                "Build seçiminden Run Complete'a kadar Resonance, combat ve " +
                "intermission boyunca hedefin altına düşerse yaklaşık 4 " +
                "saniyede bir yalnız 1 neutral yenilenir.\n" +
                "Hard cap 8, run spawn budget 14'tür.\n\n" +
                "Ctrl+S ile sahneyi kaydet, ardından Play'e bas.",
                "Tamam");
        }

        private static bool TryGetBuildDependencies(
            out GameObject root,
            out SplitLinkCombat combat,
            out WetnessField wetnessField)
        {
            root = null;
            combat = null;
            wetnessField = null;

            if (!IsPrototypeSceneOpen())
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Gameplay V1 kurulamadı",
                    "Önce Assets/Glassfall/Scenes/Prototype.unity sahnesini " +
                    "aç.\n\nBu kurulum yalnız Prototype scene üzerinde çalışır.",
                    "Tamam");
                return false;
            }

            GameObject arena = GameObject.Find("Arena");
            root = arena != null
                ? arena.transform.Find(RootName)?.gameObject
                : null;
            SplitLinkSystem linkSystem =
                Object.FindAnyObjectByType<SplitLinkSystem>();
            combat =
                Object.FindAnyObjectByType<SplitLinkCombat>();
            wetnessField =
                Object.FindAnyObjectByType<WetnessField>();

            if (arena == null || root == null || linkSystem == null ||
                combat == null || wetnessField == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Gameplay V1 kurulamadı",
                    "Gerekli gameplay bağımlılıkları bulunamadı.\n\n" +
                    "Önce 1, 2 ve 3 numaralı Gameplay V1 kurulumlarının " +
                    "mevcut sahnede tamamlandığından emin ol.",
                    "Tamam");
                return false;
            }

            return true;
        }

        private static bool IsPrototypeSceneOpen()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            return activeScene.IsValid() &&
                activeScene.path == "Assets/Glassfall/Scenes/Prototype.unity";
        }

        private static bool TryGetRequiredSceneObjects(
            out GameObject arena,
            out DropletSplitSystem splitSystem)
        {
            arena = GameObject.Find("Arena");
            splitSystem = Object.FindAnyObjectByType<DropletSplitSystem>();

            if (arena == null || splitSystem == null)
            {
                EditorUtility.DisplayDialog(
                    "Glassfall - Kurulum yapılamadı",
                    "Prototype scene açık görünmüyor.\n\n" +
                    "Önce Assets/Glassfall/Scenes/Prototype.unity sahnesini " +
                    "aç. Hierarchy'de Arena ve Droplet olduğundan emin ol.",
                    "Tamam");
                return false;
            }

            return true;
        }

        private static GameObject EnsureChild(
            GameObject parent,
            string childName)
        {
            Transform existing = parent.transform.Find(childName);
            if (existing != null)
                return existing.gameObject;

            GameObject child = new GameObject(childName);
            Undo.RegisterCreatedObjectUndo(child, $"Create {childName}");
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private static SplitLinkSystem EnsureLinkSystem(
            GameObject root,
            DropletSplitSystem splitSystem)
        {
            GameObject linkObject = EnsureChild(root, LinkName);

            SplitLinkSystem linkSystem =
                GetOrAddComponent<SplitLinkSystem>(linkObject);
            linkSystem.Configure(splitSystem);

            GetOrAddComponent<LineRenderer>(linkObject);
            SplitLinkVisual visual =
                GetOrAddComponent<SplitLinkVisual>(linkObject);
            visual.Configure(linkSystem);

            EditorUtility.SetDirty(linkSystem);
            EditorUtility.SetDirty(visual);
            return linkSystem;
        }

        private static ResonanceNode EnsureResonanceNode(
            GameObject root,
            SplitLinkSystem linkSystem)
        {
            GameObject nodeObject = EnsureChild(root, ResonanceName);
            nodeObject.transform.localPosition = new Vector3(2f, 0f, 0f);

            ResonanceNode node = GetOrAddComponent<ResonanceNode>(nodeObject);
            node.Configure(linkSystem);
            GetOrAddComponent<LineRenderer>(nodeObject);
            GetOrAddComponent<ResonanceNodeVisual>(nodeObject);

            EditorUtility.SetDirty(node);
            return node;
        }

        private static ArcHunter EnsureArcHunter(
            GameObject root,
            SplitLinkSystem linkSystem)
        {
            GameObject hunterObject = EnsureChild(root, HunterName);
            hunterObject.transform.localPosition = new Vector3(-3f, 2f, 0f);

            ArcHunter hunter = GetOrAddComponent<ArcHunter>(hunterObject);
            hunter.Configure(linkSystem);
            GetOrAddComponent<LineRenderer>(hunterObject);
            GetOrAddComponent<ArcHunterVisual>(hunterObject);

            EditorUtility.SetDirty(hunter);
            return hunter;
        }

        private static SplitLinkCombat EnsureCombat(
            GameObject root,
            SplitLinkSystem linkSystem,
            ArcHunter hunter)
        {
            Transform linkTransform = root.transform.Find(LinkName);
            if (linkTransform == null)
                return null;

            SplitLinkCombat combat =
                GetOrAddComponent<SplitLinkCombat>(linkTransform.gameObject);
            combat.Configure(linkSystem, hunter);
            EditorUtility.SetDirty(combat);
            return combat;
        }

        private static T GetOrAddComponent<T>(GameObject target)
            where T : Component
        {
            T existing = target.GetComponent<T>();
            return existing != null
                ? existing
                : Undo.AddComponent<T>(target);
        }

        private static void MarkDirtyAndSelect(GameObject selected)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
                EditorSceneManager.MarkSceneDirty(activeScene);

            Selection.activeGameObject = selected;
            SceneView.lastActiveSceneView?.FrameSelected();
        }
    }
}
#endif
