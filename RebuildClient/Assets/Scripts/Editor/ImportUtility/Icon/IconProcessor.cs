using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Assets.Scripts.ImportUtility
{
    class IconProcessor : RoProcessor<IconConfig>
    {
        private const string IconFolder = "Assets/Imported/Icons/texture/UI";
        private const string AtlasPath = "Assets/Imported/Icons";

        private static bool IsIcon(string path) =>
                path.StartsWith("Assets/Imported/Icons/", StringComparison.Ordinal) &&
                path.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase);

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            var iconsChanged =
                importedAssets.Any(IsIcon) ||
                deletedAssets.Any(IsIcon) ||
                movedAssets.Any(IsIcon) ||
                movedFromAssetPaths.Any(IsIcon);

            if (!iconsChanged)
                return;

            BuildAtlas();
        }

        private void OnPreprocessTexture()
        {
            if (!IsIcon(assetPath)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var settings = importer.GetDefaultPlatformTextureSettings();
            settings.format = TextureImporterFormat.RGBA32;
            importer.SetPlatformTextureSettings(settings);
        }

        private void OnPostprocessTexture(Texture2D texture)
        {
            if (!IsIcon(assetPath)) return;

            var pixels = texture.GetPixels32();
            RemoveMagenta(pixels);
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            Debug.Log($"Processed icon: {assetPath}");
        }

        private static void RemoveMagenta(Color32[] pixels)
        {
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (p.r >= 240 && p.g < 16 && p.b >= 240)
                    pixels[i] = new Color32(0, 0, 0, 0);
            }
        }

        private static void BuildAtlas()
        {
            BuildAtlasFromFolder(
                Config.ItemFolder,
                Path.Combine(Config.TargetPath, "IconAtlas.spriteatlasv2"),
                "Assets/Sprites/Icons/item/placeholder.png"); //FIXME improve?
            BuildAtlasFromFolder(
                Config.CollectionFolder,
                Path.Combine(Config.TargetPath, "Collection.spriteatlasv2"),
                "Assets/Sprites/Icons/collection/placeholder.png"); //FIXME improve?
        }

        private static void BuildAtlasFromFolder(string folderPath, string atlasPath, string placeholderPath)
        {
            var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folderPath);
            if (folder == null)
                return;

            var placeholder = AssetDatabase.LoadAssetAtPath<Sprite>(placeholderPath);

            var atlas = SpriteAtlasAsset.Load(atlasPath)
                ?? new SpriteAtlasAsset();

            var existing = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            if (existing != null)
                atlas.Remove(existing.GetPackables());

            atlas.Add(new UnityEngine.Object[] { placeholder, folder });
            SpriteAtlasAsset.Save(atlas, atlasPath);

            AssetDatabase.ImportAsset(atlasPath);

            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(atlasPath);

            var packing = importer.packingSettings;
            packing.enableRotation = false;
            packing.enableTightPacking = false;
            importer.packingSettings = packing;

            var texture = importer.textureSettings;
            texture.filterMode = FilterMode.Point;
            texture.generateMipMaps = false;
            importer.textureSettings = texture;

            importer.SaveAndReimport();

            var asset = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);

            SpriteAtlasUtility.PackAtlases(
                new[] { asset },
                EditorUserBuildSettings.activeBuildTarget);
        }
    }
}
