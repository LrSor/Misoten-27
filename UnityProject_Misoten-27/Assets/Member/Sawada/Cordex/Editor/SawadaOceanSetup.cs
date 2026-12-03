using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sawada.Ocean.Editor
{
    [InitializeOnLoad]
    internal static class WindFoamOceanCommand
    {
        static WindFoamOceanCommand() => EditorApplication.update += Poll;
        private static double nextPoll;
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            const string request = "Logs/WindFoamOcean-swell.request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying) return;
            string id = File.ReadAllText(request).Trim();
            File.Delete(request);
            try
            {
                if (id.StartsWith("noise-", StringComparison.Ordinal)) SawadaOceanSetup.UpdateNoiseInOpenScene();
                else SawadaOceanSetup.UpdateSwellInOpenScene();
                File.WriteAllText("Logs/WindFoamOcean-swell.result", id + " SUCCESS");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                File.WriteAllText("Logs/WindFoamOcean-swell.result", id + " ERROR " + e.Message);
            }
        }
    }

    public static class SawadaOceanSetup
    {
        public const string Source = "Assets/Main_KAri/Scene/Game_11_26_02.unity";
        public const string Destination = "Assets/Member/Sawada/Cordex/Scenes/SawadaGame_02.unity";

        public static void Inspect()
        {
            var scene = EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
            var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>())
                .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).Take(20);
            foreach (var r in renderers)
                Debug.Log($"OCEAN INSPECT {r.name}: center={r.bounds.center:F3} size={r.bounds.size:F3} path={PathOf(r.transform)}");
            foreach (var root in scene.GetRootGameObjects())
                Debug.Log($"OCEAN ROOT {root.name} at {root.transform.position}");
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        [MenuItem("Sawada/Ocean/Open SawadaGame_02")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Destination);
        }

        public static void Create()
        {
            if (File.Exists(Destination)) throw new InvalidOperationException("Destination already exists; refusing to overwrite it.");
            Directory.CreateDirectory(Path.GetDirectoryName(Destination));
            AssetDatabase.Refresh();
            if (!AssetDatabase.CopyAsset(Source, Destination)) throw new IOException("Scene copy failed");
            var scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            int originalMissing = MissingScripts(scene);
            var map = scene.GetRootGameObjects().First(g => g.name == "Map");
            var ground = map.GetComponentsInChildren<MeshRenderer>()
                .Single(r => r.name == "Stella02_Floor_Continuous");
            Bounds land = ground.bounds;
            Debug.Log($"OCEAN GROUND {PathOf(ground.transform)} center={land.center:F3} size={land.size:F3}");
            float waterY = land.min.y - 0.08f;
            var shader = Shader.Find("Sawada/Ocean/Stylized Ocean");
            if (shader == null) throw new Exception("Ocean shader missing");
            const string materialPath = "Assets/Member/Sawada/Cordex/Ocean/StylizedOcean.mat";
            if (File.Exists(materialPath)) throw new IOException("Material already exists");
            var material = new Material(shader);
            material.SetVector("_IslandBounds", new Vector4(land.center.x, land.center.z, land.extents.x, land.extents.z));
            AssetDatabase.CreateAsset(material, materialPath);
            var ocean = new GameObject("Sawada Ocean - Resize Width Depth or Scale");
            ocean.transform.position = new Vector3(land.center.x, waterY, land.center.z);
            var surface = ocean.AddComponent<SawadaOceanSurface>();
            var renderer = ocean.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface.Rebuild();
            // A mild distance haze blends the finite water plane into the sky.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 450;
            RenderSettings.fogEndDistance = 1150;
            RenderSettings.fogColor = new Color(0.60f, 0.82f, 0.90f);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Scene save failed");
            AssetDatabase.SaveAssetIfDirty(material);
            ValidateAndCapture(originalMissing);
            Debug.Log("OCEAN CREATE SUCCESS " + Destination);
        }

        public static void Verify()
        {
            var source = EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
            int baseline = MissingScripts(source);
            EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            ValidateAndCapture(baseline);
        }

        public static void VerifyBands()
        {
            Verify();
            var surface = UnityEngine.Object.FindFirstObjectByType<SawadaOceanSurface>();
            var serialized = new SerializedObject(surface);
            var direction = serialized.FindProperty("waveDirection");
            float original = direction.floatValue;
            try
            {
                foreach (float angle in new[] { 0f, 90f, 180f })
                {
                    direction.floatValue = angle;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    surface.ApplyWaveSettings();
                    var block = new MaterialPropertyBlock();
                    surface.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                    var actual = block.GetVector("_WaveDirection");
                    var expected = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                    if (Vector2.Distance(new Vector2(actual.x, actual.y), expected) > 0.001f
                        || Mathf.Abs(block.GetFloat("_BandWidth") - serialized.FindProperty("bandWidth").floatValue) > 0.001f)
                        throw new Exception("Wave Inspector settings did not reach shader");
                    Debug.Log($"OCEAN BAND SETTINGS direction={angle}, vector={actual}, width={block.GetFloat("_BandWidth")}");
                }
            }
            finally
            {
                direction.floatValue = original;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                surface.ApplyWaveSettings();
            }
            var cameraObject = new GameObject("Temporary band preview camera") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 65;
                camera.transform.SetPositionAndRotation(new Vector3(0, 160, 0), Quaternion.Euler(90, 0, 0));
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 300;
                camera.allowHDR = false;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                Capture(camera, "C:/Users/hirot/.codex/visualizations/2026/12/02/01a235d0-784a-7e93-abe9-d4e3428fe633/SawadaOcean-bands-top.png");
            }
            finally { UnityEngine.Object.DestroyImmediate(cameraObject); }
            Debug.Log("OCEAN BANDS VERIFIED");
        }

        public static void CreateWindFoam()
        {
            var scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(g => g.GetComponent<WindFoamOceanSurface>() != null))
                throw new Exception("New ocean already exists; use VerifyWindFoam instead");
            const string path = "Assets/Member/Sawada/Cordex/Ocean/WindFoamOcean.mat";
            if (File.Exists(path)) throw new Exception("Refusing to overwrite existing material");
            var old = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SawadaOceanSurface>(true)).Single();
            var shader = Shader.Find("Sawada/Ocean/Wind Foam Ocean");
            if (shader == null) throw new Exception("New ocean shader missing");
            var material = new Material(shader);
            material.SetVector("_IslandBounds", old.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_IslandBounds"));
            AssetDatabase.CreateAsset(material, path);
            var ocean = new GameObject("Sawada Ocean - Wind Foam (Daniel Ilett inspired)");
            ocean.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            ocean.transform.localScale = old.transform.lossyScale;
            var surface = ocean.AddComponent<WindFoamOceanSurface>();
            var settings = new SerializedObject(surface);
            settings.FindProperty("size").vector2Value = new SerializedObject(old).FindProperty("size").vector2Value;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var renderer = ocean.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface.Rebuild();
            old.gameObject.SetActive(false);
            AssetDatabase.SaveAssetIfDirty(material);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Cannot save new ocean scene");
            VerifyWindFoam();
        }

        public static void VerifyWindFoam()
        {
            var scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            VerifyWindFoamScene(scene);
        }

        public static void UpdateSwellInOpenScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Destination);
            if (!scene.IsValid() || !scene.isLoaded) throw new Exception("SawadaGame_02 must be open; no scene was replaced");
            var surface = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WindFoamOceanSurface>()).Single();
            var settings = new SerializedObject(surface);
            settings.FindProperty("waveHeight").floatValue = 0.2f;
            settings.FindProperty("wavelength").floatValue = 18;
            settings.ApplyModifiedProperties();
            surface.Rebuild();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene save failed");
            VerifyWindFoamScene(scene);
        }

        public static void UpdateNoiseInOpenScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Destination);
            if (!scene.IsValid() || !scene.isLoaded) throw new Exception("SawadaGame_02 must be open");
            var surface = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WindFoamOceanSurface>()).Single();
            var settings = new SerializedObject(surface);
            settings.FindProperty("foamPattern").enumValueIndex = 1;
            settings.FindProperty("noiseCoverage").floatValue = 0.45f;
            settings.FindProperty("noiseDetail").floatValue = 0.5f;
            settings.ApplyModifiedProperties();
            surface.ApplySettings();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene save failed");
            VerifyWindFoamScene(scene);
        }

        private static void VerifyWindFoamScene(UnityEngine.SceneManagement.Scene scene)
        {
            var old = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SawadaOceanSurface>(true)).Single();
            if (old.gameObject.activeSelf) throw new Exception("Old ocean must be inactive");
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
            string output = "C:/Users/hirot/.codex/visualizations/2026/12/02/01a235d0-784a-7e93-abe9-d4e3428fe633/";
            try
            {
                block.SetFloat("_CaptureTime", 0);
                renderer.SetPropertyBlock(block);
                camera.orthographic = true;
                camera.orthographicSize = 65;
                camera.transform.SetPositionAndRotation(new Vector3(0, 160, 0), Quaternion.Euler(90, 0, 0));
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
                camera.orthographicSize = 18;
                camera.transform.SetPositionAndRotation(new Vector3(240, 120, 240), Quaternion.Euler(90, 0, 0));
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
                if (Mathf.Abs(block.GetFloat("_WaveHeight") - 0.2f) > 0.001f)
                    throw new Exception("Expected initial 20cm crest-to-trough swell");
                surface.transform.localScale = scale;
                surface.Rebuild();
                camera.orthographic = false;
                camera.transform.position = new Vector3(220, 1.5f, 232);
                camera.transform.LookAt(new Vector3(240, surface.transform.position.y, 240));
                block.SetFloat("_CaptureTime", 0);
                renderer.SetPropertyBlock(block);
                RenderWindFoam(camera, output + "WindFoamOcean-swell-close.png");
                block.SetFloat("_WaveHeight", 0);
                renderer.SetPropertyBlock(block);
                var flat = RenderWindFoam(camera);
                block.SetFloat("_WaveHeight", 0.2f);
                renderer.SetPropertyBlock(block);
                var swell = RenderWindFoam(camera);
                float swellDifference = PixelDifference(flat, swell);
                if (swellDifference < 0.05f) throw new Exception("Swell setting has no visible effect");
                Debug.Log($"WIND FOAM SWELL height=0.2m, flatComparison={swellDifference:F4}, vertices={surface.GetComponent<MeshFilter>().sharedMesh.vertexCount}");
                Debug.Log($"WIND FOAM VERIFIED oldActive=false, missingScripts=0, missingGUIDs=0, motionDifference={changed:F4}, shapeDifference={shapeDifference:F4}, resizeDifference={resizeDifference:F4}");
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

        public static void Finish()
        {
            var scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/AllSkyFree/Cartoon Base BlueSky/Day_BlueSky_Nothing.mat");
            if (sky == null) throw new Exception("Cartoon sky material missing");
            RenderSettings.skybox = sky;
            EditorSceneManager.SaveScene(scene);
            Verify();
        }

        private static int MissingScripts(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));

        private static void ValidateAndCapture(int baseline)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            int missing = MissingScripts(scene);
            if (missing != baseline) throw new Exception($"Missing Script changed: {baseline} -> {missing}");
            var missingSourceRefs = MissingReferences(Source);
            var missingCopyRefs = MissingReferences(Destination);
            if (!missingCopyRefs.SetEquals(missingSourceRefs)) throw new Exception("Asset references changed unexpectedly");
            Debug.Log($"OCEAN REFERENCES missing GUIDs={missingCopyRefs.Count} (source={missingSourceRefs.Count})");
            var surface = UnityEngine.Object.FindFirstObjectByType<SawadaOceanSurface>();
            if (surface == null) throw new Exception("No ocean surface");
            var renderer = surface.GetComponent<MeshRenderer>();
            var shader = renderer.sharedMaterial.shader;
            ShaderUtil.CompilePass(renderer.sharedMaterial, 0, true);
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
            {
                Debug.Log($"OCEAN SHADER {message.severity}: {message.message}");
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    throw new Exception(message.message);
            }
            var filter = surface.GetComponent<MeshFilter>();
            surface.Rebuild();
            int initialVertices = filter.sharedMesh.vertexCount;
            Vector3 scale = surface.transform.localScale;
            Vector4 island = renderer.sharedMaterial.GetVector("_IslandBounds");
            try
            {
                foreach (float factor in new[] { 0.25f, 2.5f })
                {
                    surface.transform.localScale = new Vector3(factor, 3, factor * 0.7f);
                    surface.Rebuild();
                    var mesh = filter.sharedMesh;
                    if (mesh.vertexCount > 513 * 513 || mesh.bounds.size.x <= 0 || mesh.bounds.size.z <= 0)
                        throw new Exception("Resize mesh invalid");
                    if (renderer.sharedMaterial.GetVector("_IslandBounds") != island)
                        throw new Exception("Resizing incorrectly changed shoreline");
                    Debug.Log($"OCEAN RESIZE scale={surface.transform.localScale}, vertices={mesh.vertexCount}, indices={mesh.GetIndexCount(0)}");
                }
            }
            finally { surface.transform.localScale = scale; surface.Rebuild(); }
            var cameraObject = new GameObject("Ocean validation camera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55;
            camera.farClipPlane = 2000;
            camera.nearClipPlane = 0.1f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.requiresDepthTexture = true;
            data.renderPostProcessing = false;
            var center = new Vector3(island.x, surface.transform.position.y, island.y);
            try
            {
                float span = Mathf.Max(island.z, island.w);
                camera.transform.position = center + new Vector3(span * 1.5f, span * 1.25f, -span * 1.6f);
                camera.transform.LookAt(center + Vector3.up * 5);
                Capture(camera, "Logs/SawadaOcean-overview.png");
                camera.transform.position = center + new Vector3(island.z + 18, 8, -island.w + 8);
                camera.transform.LookAt(center + new Vector3(island.z - 8, 0, -island.w + 26));
                Capture(camera, "Logs/SawadaOcean-shore.png");
                surface.transform.localScale = new Vector3(2.5f, 3, 1.75f);
                surface.Rebuild();
                Capture(camera, "Logs/SawadaOcean-resized.png");
            }
            finally
            {
                surface.transform.localScale = scale;
                surface.Rebuild();
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
            Debug.Log($"OCEAN VERIFY SUCCESS missingScripts={missing} (source={baseline}), vertices={initialVertices}");
        }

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

        private static void Capture(Camera camera, string path)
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
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
