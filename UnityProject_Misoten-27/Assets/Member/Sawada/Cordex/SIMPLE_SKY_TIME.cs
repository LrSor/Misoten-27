using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using UnityEngine.Scripting.APIUpdating;

namespace Sawada.Cordex
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    [MovedFrom(true, sourceNamespace: "Sawada.Cordex", sourceAssembly: "Assembly-CSharp", sourceClassName: "SimpleSkyTime")]
    public sealed class SIMPLE_SKY_TIME : MonoBehaviour
    {
        [Tooltip("0 = 00:00, 1 = 23:59. Changes are previewed in Edit Mode.")]
        [FormerlySerializedAs("timeOfDay"), Range(0f, 1f)] public float m_timeOfDay = 720f / 1439f;

        [Header("Countdown end time (24h)")]
        [SerializeField, Range(0, 23)] int m_endHour = 20;
        [SerializeField, Range(0, 59)] int m_endMinute;

        [Tooltip("Brightness of the stars and Milky Way at night.")]
        [Range(0f, 3f)] public float m_starBrightness = 1f;

        [Header("昼・夕焼けの色")]
        [InspectorName("空の彩度"), Range(1f, 2f)] public float m_skySaturation = 1.3f;
        [InspectorName("空の色の強さ"), Range(0f, 1f)] public float m_skyColorStrength = 0.75f;

        [Header("星のフェード時刻（24時間表記・17.5 = 17:30）")]
        [InspectorName("夕方：星が出始める時刻"), Range(12f, 23.98f)]
        public float m_eveningStarStartHour = 17f;

        [InspectorName("夕方：星が最大の明るさになる時刻"), Range(12f, 24f)]
        public float m_eveningStarFullHour = 19f;

        [InspectorName("朝：星が薄くなり始める時刻"), Range(0f, 11.98f)]
        public float m_morningStarFadeHour = 5f;

        [InspectorName("朝：星が見えなくなる時刻"), Range(0f, 12f)]
        public float m_morningStarEndHour = 7f;

        [Header("雲")]
        [InspectorName("雲の量"), Range(0f, 1f)] public float m_cloudCoverage = 0.48f;
        [InspectorName("雲の濃さ"), Range(0f, 1f)] public float m_cloudOpacity = 0.9f;
        [InspectorName("雲の模様の細かさ"), Range(0.2f, 4f)] public float m_cloudScale = 1f;
        [InspectorName("雲の輪郭の柔らかさ"), Range(0.02f, 0.3f)] public float m_cloudSoftness = 0.12f;
        [InspectorName("雲が流れる速さ"), Range(0f, 0.03f)] public float m_cloudSpeed = 0.003f;
        [InspectorName("風向き（度）"), Range(0f, 360f)] public float m_cloudWindAngle = 25f;
        [InspectorName("雲の形が変わる速さ"), Range(0f, 0.03f)] public float m_cloudEvolutionSpeed = 0.004f;

        float? m_startTime;
        float m_appliedTime = -1f;
        float m_appliedStarBrightness = -1f;
        Vector2 m_appliedSkyColors;
        Vector4 m_appliedStarHours;
        Vector4 m_appliedCloudShape;
        Vector3 m_appliedCloudMotion;
        Material m_appliedSky;

        public int ClockMinutes => Mathf.RoundToInt(Mathf.Clamp01(m_timeOfDay) * 1439f);

        public void SetCountdownProgress(float progress)
        {
            // All player displays share the same starting time, even when enabled mid-match.
            m_startTime ??= Mathf.Clamp01(m_timeOfDay);
            float start = m_startTime.Value;
            float end = Mathf.Max(start, (m_endHour * 60 + m_endMinute) / 1439f);
            float time = Mathf.Lerp(start, end, progress);
            if (m_timeOfDay == time) return;
            m_timeOfDay = time;
            ApplyTime();
        }

        public string ClockTime
        {
            get
            {
                int minutes = ClockMinutes;
                return $"{minutes / 60:00}:{minutes % 60:00}";
            }
        }

        void OnEnable() => m_appliedTime = -1f;

        void Update()
        {
            if (m_appliedTime != m_timeOfDay || m_appliedStarBrightness != m_starBrightness ||
                m_appliedSkyColors != new Vector2(m_skySaturation, m_skyColorStrength) ||
                m_appliedStarHours != new Vector4(m_eveningStarStartHour, m_eveningStarFullHour, m_morningStarFadeHour, m_morningStarEndHour) ||
                m_appliedCloudShape != new Vector4(m_cloudCoverage, m_cloudOpacity, m_cloudScale, m_cloudSoftness) ||
                m_appliedCloudMotion != new Vector3(m_cloudSpeed, m_cloudWindAngle, m_cloudEvolutionSpeed) ||
                m_appliedSky != RenderSettings.skybox)
                ApplyTime();
        }

        public void ApplyTime()
        {
            m_timeOfDay = Mathf.Clamp01(m_timeOfDay);
            // Keep each fade at least one game minute long, even if the fields cross.
            m_eveningStarStartHour = Mathf.Clamp(m_eveningStarStartHour, 12f, 23.98f);
            m_eveningStarFullHour = Mathf.Clamp(m_eveningStarFullHour, m_eveningStarStartHour + 1f / 60f, 24f);
            m_morningStarFadeHour = Mathf.Clamp(m_morningStarFadeHour, 0f, 11.98f);
            m_morningStarEndHour = Mathf.Clamp(m_morningStarEndHour, m_morningStarFadeHour + 1f / 60f, 12f);
            var sun = GetComponent<Light>();
            if (sun.type != LightType.Directional) return;

            float hours = m_timeOfDay * 1439f / 60f;
            float elevation = Mathf.Sin((hours - 6f) * Mathf.PI / 12f);
            float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.25f, elevation));
            float sunStrength = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, elevation));
            transform.rotation = Quaternion.Euler(hours * 15f - 90f, -30f, 0f);
            sun.color = Color.Lerp(new Color(1f, 0.42f, 0.2f), new Color(1f, 0.96f, 0.88f), sunStrength);
            sun.intensity = sunStrength;
            RenderSettings.sun = sun;

            // Explicit ambient colors keep the ground in sync without rebaking sky lighting.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.015f, 0.025f, 0.06f), new Color(0.45f, 0.55f, 0.7f), daylight);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.01f, 0.015f, 0.03f), new Color(0.3f, 0.32f, 0.35f), daylight);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.005f, 0.008f, 0.015f), new Color(0.15f, 0.14f, 0.12f), daylight);
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.05f, 1f, daylight);

            // Use the SkyTest-specific material, never a shared package material.
            var sky = RenderSettings.skybox;
            if (sky != null && (sky.shader.name == "Skybox/Procedural" || sky.shader.name == "Sawada/Procedural Milky Way"))
            {
                sky.SetFloat("_Exposure", Mathf.Lerp(0.15f, 1.3f, daylight));
                if (sky.HasProperty("g_skyColorStrength"))
                {
                    float twilight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.5f, Mathf.Abs(elevation)));
                    sky.SetFloat("g_skyDaylight", daylight);
                    sky.SetFloat("g_skyTwilight", twilight);
                    sky.SetFloat("g_skySaturation", Mathf.Clamp(m_skySaturation, 1f, 2f));
                    sky.SetFloat("g_skyColorStrength", Mathf.Clamp01(m_skyColorStrength));
                    sky.SetVector("g_skySunDirection", -sun.transform.forward);
                }
                if (sky.HasProperty("g_starVisibility"))
                {
                    float eveningStars = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_eveningStarStartHour, m_eveningStarFullHour, hours));
                    float morningStars = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_morningStarFadeHour, m_morningStarEndHour, hours));
                    float starlight = Mathf.Max(eveningStars, morningStars);
                    sky.SetFloat("g_starVisibility", starlight);
                    sky.SetFloat("g_starBrightness", Mathf.Clamp(m_starBrightness, 0f, 3f));
                }
                if (sky.HasProperty("g_cloudCoverage"))
                {
                    float windAngle = m_cloudWindAngle * Mathf.Deg2Rad;
                    sky.SetFloat("g_cloudCoverage", Mathf.Clamp01(m_cloudCoverage));
                    sky.SetFloat("g_cloudOpacity", Mathf.Clamp01(m_cloudOpacity));
                    sky.SetFloat("g_cloudScale", Mathf.Clamp(m_cloudScale, 0.2f, 4f));
                    sky.SetFloat("g_cloudSoftness", Mathf.Clamp(m_cloudSoftness, 0.02f, 0.3f));
                    sky.SetVector("g_cloudWind", new Vector4(Mathf.Cos(windAngle), Mathf.Sin(windAngle), 0f, 0f) * Mathf.Clamp(m_cloudSpeed, 0f, 0.03f));
                    sky.SetFloat("g_cloudEvolution", Mathf.Clamp(m_cloudEvolutionSpeed, 0f, 0.03f));
                    Color cloudDayColor = Color.Lerp(new Color(0.9f, 0.93f, 0.98f), new Color(1f, 0.5f, 0.28f), 1f - sunStrength);
                    sky.SetColor("g_cloudColor", Color.Lerp(new Color(0.035f, 0.045f, 0.075f), cloudDayColor, daylight));
                }
            }

            m_appliedTime = m_timeOfDay;
            m_appliedStarBrightness = m_starBrightness;
            m_appliedSkyColors = new Vector2(m_skySaturation, m_skyColorStrength);
            m_appliedStarHours = new Vector4(m_eveningStarStartHour, m_eveningStarFullHour, m_morningStarFadeHour, m_morningStarEndHour);
            m_appliedCloudShape = new Vector4(m_cloudCoverage, m_cloudOpacity, m_cloudScale, m_cloudSoftness);
            m_appliedCloudMotion = new Vector3(m_cloudSpeed, m_cloudWindAngle, m_cloudEvolutionSpeed);
            m_appliedSky = sky;
        }
    }
}
