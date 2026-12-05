using System.Collections.Generic;
using Glassfall.Gameplay.Combat;
using Glassfall.Gameplay.Run;
using Glassfall.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Glassfall.Editor
{
    [InitializeOnLoad]
    public static class GlassfallWorld3Setup
    {
        private const string StormVideoPath = "Assets/Glassfall/Art/Backgrounds/StormWindowWorldLoop.mp4";
        private const string StormWorldId = "STORM_WINDOW";

        static GlassfallWorld3Setup()
        {
            EditorApplication.delayCall += TryAutoConfigureWorld3;
        }

        private static void TryAutoConfigureWorld3()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "Prototype")
                return;

            MicroRunController run = Object.FindAnyObjectByType<MicroRunController>();
            if (run == null)
                return;

            bool needsSegment = run.WorldSegmentCount < 3;
            bool needsBackground = Object.FindAnyObjectByType<StormWindowVideoBackground>(FindObjectsInactive.Include) == null;
            if (!needsSegment && !needsBackground)
                return;

            ConfigureWorld3(saveScene: true);
        }

        [MenuItem("Glassfall/Setup/Enable World 3 (STORM_WINDOW)")]
        public static void ConfigureWorld3FromMenu()
        {
            ConfigureWorld3(saveScene: true);
        }

        public static void ConfigureWorld3(bool saveScene)
        {
            MicroRunController run = Object.FindAnyObjectByType<MicroRunController>();
            if (run == null)
                return;

            bool dirty = false;

            if (run.WorldSegmentCount < 3)
            {
                List<MicroRunWorldSegment> segments = new List<MicroRunWorldSegment>(3);
                for (int i = 0; i < run.WorldSegmentCount; i++)
                {
                    if (run.TryGetWorldSegmentCopy(i, out MicroRunWorldSegment seg))
                        segments.Add(seg);
                }

                MicroRunWorldSegment stormSegment = new MicroRunWorldSegment();
                stormSegment.Configure(
                    StormWorldId,
                    new[]
                    {
                        new Vector2(-4.2f, 2.4f),
                        new Vector2(4.2f, -2.2f),
                        new Vector2(0.0f, 2.8f)
                    },
                    new[]
                    {
                        ArcHunterMovementMode.Strafe,
                        ArcHunterMovementMode.WetRoutePressure,
                        ArcHunterMovementMode.Chase
                    });
                segments.Add(stormSegment);

                run.ConfigureWorldSegments(segments.ToArray());
                EditorUtility.SetDirty(run);
                dirty = true;
            }

            StormWindowVideoBackground stormBg = Object.FindAnyObjectByType<StormWindowVideoBackground>(FindObjectsInactive.Include);
            VideoClip stormClip = AssetDatabase.LoadAssetAtPath<VideoClip>(StormVideoPath);
            if (stormBg == null)
            {
                GameObject bgObj = new GameObject("StormWindowBackground", typeof(VideoPlayer), typeof(StormWindowVideoBackground));
                Undo.RegisterCreatedObjectUndo(bgObj, "Create StormWindowBackground");
                stormBg = bgObj.GetComponent<StormWindowVideoBackground>();
                dirty = true;
            }

            if (stormBg != null)
            {
                Collider2D bounds = FindPlayableBounds();
                stormBg.Configure(stormClip, Camera.main, bounds, run);
                EditorUtility.SetDirty(stormBg);
                dirty = true;
            }

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                if (saveScene)
                    EditorSceneManager.SaveOpenScenes();
                Debug.Log("[Glassfall] World 3 (STORM_WINDOW) configured with StormWindowWorldLoop.mp4.");
            }
        }

        private static Collider2D FindPlayableBounds()
        {
            GameObject go = GameObject.Find("PlayableWindowBounds");
            if (go != null)
                return go.GetComponent<Collider2D>();
            return null;
        }
    }
}
