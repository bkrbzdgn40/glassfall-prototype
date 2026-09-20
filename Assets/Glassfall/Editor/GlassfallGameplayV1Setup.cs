#if UNITY_EDITOR
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Droplet;
using Glassfall.Gameplay.Encounter;
using Glassfall.Gameplay.Link;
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
                "Şimdi Ctrl+S ile sahneyi kaydet, Play'e bas, SPACE ile " +
                "split ol ve iki damla arasındaki çizgiyi node'un üzerinden " +
                "yaklaşık 0.8 saniye geçir.",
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
                "ORTA kısmıyla keserek yaklaşık 1-2 saniyede öldürmeye çalış.",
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
                Object.FindFirstObjectByType<WetnessField>();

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
            SplitLinkCombat combat =
                EnsureCombat(root, linkSystem, hunter);

            Undo.RecordObject(
                combat,
                "Enable Wetness x Link Combat V1");
            combat.ConfigureWetness(wetnessField);
            EditorUtility.SetDirty(combat);

            MarkDirtyAndSelect(hunter.gameObject);

            EditorUtility.DisplayDialog(
                "Glassfall - Wetness x Link Combat V1",
                "Kurulum tamamlandı.\n\n" +
                "SplitLinkCombat artık CPU WetnessField'i kullanıyor.\n\n" +
                "ArcHunter dry zeminde eski link hasarını almaya devam eder. " +
                "Kendi wet trail'inin üzerine geldiğinde rengi cyan/beyaza " +
                "yaklaşır ve link hasarı wetness'e göre 2x'e kadar güçlenir.\n\n" +
                "Ctrl+S ile sahneyi kaydet ve Play Mode testine geç.",
                "Tamam");
        }

        private static bool TryGetRequiredSceneObjects(
            out GameObject arena,
            out DropletSplitSystem splitSystem)
        {
            arena = GameObject.Find("Arena");
            splitSystem = Object.FindFirstObjectByType<DropletSplitSystem>();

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
            Undo.RegisterCreatedObjectUndo(
                child,
                $"Create {childName}");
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
            GameObject linkObject = root.transform.Find(LinkName).gameObject;
            SplitLinkCombat combat =
                GetOrAddComponent<SplitLinkCombat>(linkObject);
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
