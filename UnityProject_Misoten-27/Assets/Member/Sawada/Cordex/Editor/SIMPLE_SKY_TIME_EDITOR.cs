using UnityEditor;
using UnityEngine;

namespace Sawada.Cordex.Editor
{
    [InitializeOnLoad]
    [CustomEditor(typeof(SIMPLE_SKY_TIME))]
    public sealed class SIMPLE_SKY_TIME_EDITOR : UnityEditor.Editor
    {
        static double m_nextCloudPreviewTime;

        static SIMPLE_SKY_TIME_EDITOR() => EditorApplication.update += UpdateCloudPreview;

        static void UpdateCloudPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Shader.SetGlobalFloat("g_cloudPreviewFlag", 0f);
                return;
            }
            var sky = RenderSettings.skybox;
            if (sky == null || !sky.HasProperty("g_cloudCoverage") || sky.GetFloat("g_cloudCoverage") <= 0f ||
                sky.GetFloat("g_cloudOpacity") <= 0f || EditorApplication.timeSinceStartup < m_nextCloudPreviewTime)
                return;
            if (sky.GetVector("g_cloudWind").sqrMagnitude == 0f && sky.GetFloat("g_cloudEvolution") == 0f)
                return;

            m_nextCloudPreviewTime = EditorApplication.timeSinceStartup + 1.0 / 15.0;
            Shader.SetGlobalFloat("g_cloudPreviewFlag", 1f);
            Shader.SetGlobalFloat("g_cloudPreviewTime", (float)EditorApplication.timeSinceStartup);
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var controller = (SIMPLE_SKY_TIME)target;
            EditorGUILayout.LabelField("Time (24h)", controller.ClockTime);
            if (GUI.changed)
            {
                controller.ApplyTime();
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }
    }
}
