using UnityEditor;
using UnityEngine;

namespace StrandedAngler.EditorTools
{
    /// <summary>
    /// Automatically imports environment backgrounds under Assets/Art/Environment/
    /// as crisp uncompressed 2D Sprites (Point filter, 100 PPU).
    /// </summary>
    public class EnvironmentBackgroundImporter : AssetPostprocessor
    {
        private const string EnvFolder = "Assets/Art/Environment/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(EnvFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.alphaIsTransparency = true;
        }
    }
}
