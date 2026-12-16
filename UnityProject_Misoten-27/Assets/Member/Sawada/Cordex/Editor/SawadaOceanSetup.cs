using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Sawada.Ocean.Editor
{
    public static class SawadaOceanSetup
    {
        public const string Destination = "Assets/Member/Sawada/Cordex/Scenes/SawadaGame_02.unity";

        [MenuItem("Sawada/Ocean/Open SawadaGame_02")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Destination);
        }

        public static void VerifyWindFoam()
        {
            var scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            VerifyWindFoamScene(scene);
        }

        private static void VerifyWindFoamScene(UnityEngine.SceneManagement.Scene scene)
        {
            var surface = UnityEngine.Object.FindFirstObjectByType<WindFoamOceanSurface>();
            if (surface == null || !surface.gameObject.activeSelf) throw new Exception("New ocean must be active");
            if (MissingScripts(scene) != 0 || MissingReferences(Destination).Count != 0)
                throw new Exception("Scene has a broken reference");
            var renderer = surface.GetComponent<MeshRenderer>();
            ShaderUtil.CompilePass(renderer.sharedMaterial, 0, true);
            foreach (var message in ShaderUtil.GetShaderMessages(renderer.sharedMaterial.shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    throw new Exception(message.message);
            if (surface.GetComponent<MeshFilter>().sharedMesh.vertexCount < 100)
                throw new Exception("Ocean needs subdivisions for the small swells");
            var cameraObject = new GameObject("Temporary wind foam camera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.AddComponent<Camera>();
            camera.allowHDR = false;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400;
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            var scale = surface.transform.localScale;
            var bounds = renderer.bounds;
            float previewHeight = Mathf.Clamp(block.GetFloat("_FoamSize") * 6, 12, 120);
            var probe = bounds.center + new Vector3(0, 0, Mathf.Min(75, bounds.extents.z * 0.4f));
            string output = "C:/Users/hirot/.codex/visualizations/2026/12/02/01a235d0-784a-7e93-abe9-d4e3428fe633/";
            try
            {
                block.SetFloat("_CaptureTime", 0);
                renderer.SetPropertyBlock(block);
                camera.orthographic = true;
                camera.orthographicSize = 65;
                camera.transform.SetPositionAndRotation(new Vector3(0, Mathf.Min(160, previewHeight * 2), 0), Quaternion.Euler(90, 0, 0));
                var currentPattern = RenderWindFoam(camera, output + "WindFoamOcean-top.png");
                if (block.GetFloat("_FoamPattern") > 0.5f)
                {
                    block.SetFloat("_FoamPattern", 0);
                    renderer.SetPropertyBlock(block);
                    var rings = RenderWindFoam(camera, output + "WindFoamOcean-rings-comparison.png");
                    float patternDifference = PixelDifference(currentPattern, rings);
                    if (patternDifference < 0.1f) throw new Exception("Noise pattern switch has no effect");
                    block.SetFloat("_FoamPattern", 1);
                    renderer.SetPropertyBlock(block);
                    Debug.Log($"WIND FOAM NOISE patternDifference={patternDifference:F4}");
                }
                camera.orthographic = false;
                camera.fieldOfView = 55;
                camera.transform.position = new Vector3(75, 70, -85);
                camera.transform.LookAt(new Vector3(0, 3, 0));
                RenderWindFoam(camera, output + "WindFoamOcean-overview.png");
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Min(5, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.1f);
                camera.transform.SetPositionAndRotation(probe + Vector3.up * previewHeight, Quaternion.Euler(90, 0, 0));
                var first = RenderWindFoam(camera, output + "WindFoamOcean-motion-0.png");
                block.SetFloat("_CaptureTime", 8);
                renderer.SetPropertyBlock(block);
                var moved = RenderWindFoam(camera, output + "WindFoamOcean-motion-8.png");
                float changed = PixelDifference(first, moved);
                if (changed < 0.1f) throw new Exception("Foam does not move over time");
                var direction = block.GetVector("_FlowDirection");
                var displacement = new Vector3(direction.x, 0, direction.y) * block.GetFloat("_FlowSpeed") * 8;
                camera.transform.position += displacement;
                var followed = RenderWindFoam(camera);
                float shapeDifference = PixelDifference(first, followed);
                if (shapeDifference > 1.5f) throw new Exception("Foam shape changed instead of translating: " + shapeDifference);
                surface.transform.localScale = Vector3.Scale(scale, new Vector3(2.5f, 3, 1.75f));
                surface.Rebuild();
                var resized = RenderWindFoam(camera);
                float resizeDifference = PixelDifference(followed, resized);
                if (resizeDifference > 1.5f) throw new Exception("Scaling stretched the foam: " + resizeDifference);
                surface.transform.localScale = scale;
                surface.Rebuild();
                camera.orthographic = false;
                camera.transform.position = probe + new Vector3(-20, 1.5f, -8);
                camera.transform.LookAt(probe);
                block.SetFloat("_CaptureTime", 0);
                renderer.SetPropertyBlock(block);
                RenderWindFoam(camera, output + "WindFoamOcean-swell-close.png");
                Debug.Log($"WIND FOAM VERIFIED missingScripts=0, missingGUIDs=0, motionDifference={changed:F4}, shapeDifference={shapeDifference:F4}, resizeDifference={resizeDifference:F4}");
            }
            finally
            {
                surface.transform.localScale = scale;
                surface.Rebuild();
                block.SetFloat("_CaptureTime", -1);
                renderer.SetPropertyBlock(block);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static float PixelDifference(Color32[] a, Color32[] b)
        {
            long difference = 0;
            for (int i = 0; i < a.Length; i++)
                difference += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            return difference / (float)(a.Length * 3);
        }

        private static Color32[] RenderWindFoam(Camera camera, string path = null)
        {
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                texture.Apply();
                if (path != null) File.WriteAllBytes(path, texture.EncodeToPNG());
                return texture.GetPixels32();
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static int MissingScripts(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));

        private static System.Collections.Generic.HashSet<string> MissingReferences(string path)
        {
            var result = new System.Collections.Generic.HashSet<string>();
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(
                File.ReadAllText(path), @"guid: ([a-f0-9]{32})"))
            {
                string guid = match.Groups[1].Value;
                if (!guid.StartsWith("0000000000000000") && string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)))
                    result.Add(guid);
            }
            return result;
        }

    }
}
