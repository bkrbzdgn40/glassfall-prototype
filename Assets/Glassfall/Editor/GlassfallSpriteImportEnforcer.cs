using System.IO;
using UnityEditor;

namespace Glassfall.Editor
{
    /// <summary>
    /// Ensures every generated Boss and Enemy sprite PNG under Resources/Bosses and Resources/Enemies
    /// is imported as a clean Single Sprite (never auto-sliced into Multiple fragments!).
    /// </summary>
    [InitializeOnLoad]
    public static class GlassfallSpriteImportEnforcer
    {
        private static readonly string[] TargetFolders =
        {
            "Assets/Glassfall/Resources/Bosses",
            "Assets/Glassfall/Resources/Enemies"
        };

        static GlassfallSpriteImportEnforcer()
        {
            EditorApplication.delayCall += EnforceAll;
        }

        [MenuItem("Glassfall/Setup/Fix Boss & Enemy Sprite Imports")]
        public static void EnforceAll()
        {
            if (UnityEngine.Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            for (int f = 0; f < TargetFolders.Length; f++)
            {
                string folder = TargetFolders[f];
                if (!Directory.Exists(folder))
                    continue;

                string[] files = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    string assetPath = files[i].Replace('\\', '/');
                    TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null)
                        continue;

                    bool dirty = false;
                    if (importer.textureType != TextureImporterType.Sprite)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        dirty = true;
                    }
                    if (importer.spriteImportMode != SpriteImportMode.Single)
                    {
                        importer.spriteImportMode = SpriteImportMode.Single;
                        dirty = true;
                    }
                    if (!importer.alphaIsTransparency)
                    {
                        importer.alphaIsTransparency = true;
                        dirty = true;
                    }
                    if (importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        dirty = true;
                    }

                    if (dirty)
                        importer.SaveAndReimport();
                }
            }
        }
    }
}
