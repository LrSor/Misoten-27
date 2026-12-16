using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ICON_FBX_TEXTURE_SETUP
{
    private const string ICON_FOLDER = "Assets/Member/Sawada/FBX/Icon";
    private const string TEXTURE_FOLDER = "Assets/Member/Sawada/Cordex";
    private const string REPORT_PATH = "C:/Users/ths30612/Documents/ChatGPT/雑用/icon-texture-report.json";

    [Serializable] public class RESULT
    {
        public string model;
        public int materials;
        public int colorTextures;
        public string[] textures;
        public string error;
    }
    [Serializable] public class REPORT
    {
        public RESULT[] results;
        public string[] changedFiles;
    }

    [MenuItem("Tools/Sawada/Apply Icon Textures")]
    public static void ApplyIconTextures()
    {
        string[] names = { "CowboyIcon", "FishingIcon", "GamerIcon", "HoseIcon", "KatanaIcon", "MopIcon", "PastryChef", "ShoesIcon", "TanteiIcon" };
        var before = SnapshotFiles();
        var results = new List<RESULT>();
        foreach (string name in names)
        {
            var result = new RESULT { model = name };
            results.Add(result);
            try
            {
                string path = ICON_FOLDER + "/" + name + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("Model importer missing: " + path);
                if (!importer.GetExternalObjectMap().Values.OfType<Texture>().Any())
                    importer.ExtractTextures(TEXTURE_FOLDER);
                AssetDatabase.Refresh();
                importer = (ModelImporter)AssetImporter.GetAtPath(path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var loadedMaterials = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
                string[] texturePaths = importer.GetExternalObjectMap().Values.OfType<Texture>()
                    .Concat(loadedMaterials.SelectMany(material => material.GetTexturePropertyNames()
                        .Select(material.GetTexture)).OfType<Texture>())
                    .Select(AssetDatabase.GetAssetPath).Where(texturePath => texturePath != path)
                    .Distinct().ToArray();
                foreach (string texturePath in texturePaths)
                {
                    if (!texturePath.StartsWith(TEXTURE_FOLDER + "/", StringComparison.Ordinal))
                        throw new InvalidOperationException("Unexpected texture destination: " + texturePath);
                    var textureImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
                    if (textureImporter == null) throw new InvalidOperationException("Texture importer missing: " + texturePath);
                    bool normalFlag = Path.GetFileNameWithoutExtension(texturePath).EndsWith("_normal", StringComparison.OrdinalIgnoreCase);
                    if (normalFlag && (textureImporter.textureType != TextureImporterType.NormalMap || textureImporter.sRGBTexture))
                    {
                        textureImporter.textureType = TextureImporterType.NormalMap;
                        textureImporter.sRGBTexture = false;
                        textureImporter.SaveAndReimport();
                    }
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var materials = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
                result.materials = materials.Length;
                result.colorTextures = materials.Count(material =>
                    (material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") != null) ||
                    (material.HasProperty("_MainTex") && material.GetTexture("_MainTex") != null));
                result.textures = texturePaths;
                if (result.materials == 0 || result.materials != result.colorTextures)
                    throw new InvalidOperationException("A material has no base color texture");
            }
            catch (Exception exception)
            {
                result.error = exception.ToString();
            }
        }
        var after = SnapshotFiles();
        var report = new REPORT {
            results = results.ToArray(),
            changedFiles = after.Where(pair => !before.TryGetValue(pair.Key, out string hash) || hash != pair.Value)
                .Select(pair => pair.Key).OrderBy(path => path).ToArray()
        };
        File.WriteAllText(REPORT_PATH, JsonUtility.ToJson(report, true));
        int failures = results.Count(result => !string.IsNullOrEmpty(result.error));
        Debug.Log("[IconTextures] " + (results.Count - failures) + "/" + results.Count + " models verified. Report: " + REPORT_PATH);
    }

    private static Dictionary<string, string> SnapshotFiles()
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            return Directory.GetFiles(TEXTURE_FOLDER, "*", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetFiles(ICON_FOLDER, "*", SearchOption.TopDirectoryOnly))
                .ToDictionary(path => path.Replace('\\', '/'), path => Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path))));
        }
    }
}
