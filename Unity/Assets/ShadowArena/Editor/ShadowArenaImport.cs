using UnityEditor;
using UnityEngine;

namespace ShadowArena.EditorTools
{
    public class ShadowArenaImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/ShadowArena/Resources/Models/"))
            {
                return;
            }
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = true;
            importer.useFileScale = true;
            if (assetPath.EndsWith("Soldier.fbx"))
            {
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
            else
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/ShadowArena/Resources/Textures/"))
            {
                return;
            }
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Compressed;
            if (assetPath.Contains("_normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
            }
            if (assetPath.Contains("sign_") || assetPath.Contains("truck_art"))
            {
                importer.wrapMode = TextureWrapMode.Clamp;
            }
        }
    }
}
