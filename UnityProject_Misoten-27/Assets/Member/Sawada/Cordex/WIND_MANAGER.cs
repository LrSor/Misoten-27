using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sawada
{
    [DisallowMultipleComponent]
    public sealed class WIND_MANAGER : MonoBehaviour
    {
        [SerializeField, InspectorName("追従対象（ワールド＋X固定）")]
        [Tooltip("指定時は対象の位置に、このオブジェクトのローカル座標をワールド軸で加算します。")]
        private Transform m_followTarget = null;
        [SerializeField, InspectorName("出現範囲のサイズ (XYZ)")]
        [Tooltip("追従時はワールド軸、未指定時はこのオブジェクトのローカル軸が基準です。")]
        private Vector3 m_spawnSize = new Vector3(2f, 3f, 2f);
        [SerializeField, Min(0.1f), InspectorName("最短スポーン間隔 (秒)")]
        private float m_minInterval = 1.2f;
        [SerializeField, Min(0.1f), InspectorName("最長スポーン間隔 (秒)")]
        private float m_maxInterval = 3.5f;
        [SerializeField, Range(0f, 1f), InspectorName("一回転する確率")]
        private float m_loopChance = 0.55f;
        [SerializeField, Min(0.01f), InspectorName("線の太さ（倍率）")]
        private float m_widthMultiplier = 2f;
        [SerializeField, InspectorName("軌跡マテリアル")]
        private Material m_material = null;

        private sealed class GUST
        {
            public TrailRenderer m_trail;
            public Vector3 m_origin, m_right, m_up;
            public float m_age, m_duration, m_distance, m_radius, m_center, m_wave, m_phase;

            public Vector3 GetPosition(float t)
            {
                // 円運動に前進を加え、ループの前後を水平につなぐ。
                float angle = Mathf.SmoothStep(0f, 2f * Mathf.PI, (t - m_center) / 0.17f + 0.5f);
                float x = m_distance * t + m_radius * Mathf.Sin(angle);
                float y = m_radius * (1f - Mathf.Cos(angle))
                    + m_wave * (Mathf.Sin(t * 10f + m_phase) - Mathf.Sin(m_phase));
                return m_origin + m_right * x + m_up * y;
            }
        }

        private readonly List<GUST> m_pool = new List<GUST>();
        private Texture2D m_stroke;
        private float m_wait;

        private Matrix4x4 GetSpawnMatrix()
        {
            return m_followTarget
                ? Matrix4x4.Translate(m_followTarget.position + transform.localPosition)
                : transform.localToWorldMatrix;
        }

        private void Awake()
        {
            // 軌跡の幅方向にだけ色を付け、全ての風で共有する。
            m_stroke = new Texture2D(1, 32, TextureFormat.RGBA32, false)
            {
                name = "Wind Stroke",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color edge = new Color32(123, 213, 240, 255);
            for (int y = 0; y < 32; y++)
                m_stroke.SetPixel(0, y, y < 4 || y >= 28 ? edge : Color.white);
            m_stroke.Apply(false, true);
        }

        private void OnDestroy()
        {
            if (m_stroke) Destroy(m_stroke);
        }

        private void OnValidate()
        {
            m_spawnSize = Vector3.Max(Vector3.zero, m_spawnSize);
            m_minInterval = Mathf.Max(0.1f, m_minInterval);
            m_maxInterval = Mathf.Max(m_minInterval, m_maxInterval);
        }

        private void Update()
        {
            if (!m_material) return;
            float delta = Time.deltaTime;
            foreach (GUST gust in m_pool)
            {
                TrailRenderer trail = gust.m_trail;
                if (!trail.gameObject.activeSelf) continue;
                gust.m_age += delta;
                if (gust.m_age >= gust.m_duration + trail.time)
                    trail.gameObject.SetActive(false);
                else if (trail.emitting)
                {
                    float t = Mathf.Min(1f, gust.m_age / gust.m_duration);
                    trail.transform.position = gust.GetPosition(t);
                    if (t >= 1f) trail.emitting = false;
                }
            }

            m_wait -= delta;
            if (m_wait > 0f) return;
            SpawnWind();
            m_wait = Random.Range(m_minInterval, m_maxInterval);
        }

        private void SpawnWind()
        {
            GUST gust = m_pool.Find(item => !item.m_trail.gameObject.activeSelf);
            if (gust == null)
            {
                GameObject wind = new GameObject("WindEffect");
                wind.transform.SetParent(transform, false);
                gust = new GUST { m_trail = wind.AddComponent<TrailRenderer>() };
                gust.m_trail.shadowCastingMode = ShadowCastingMode.Off;
                gust.m_trail.receiveShadows = false;
                gust.m_trail.minVertexDistance = 0.035f;
                gust.m_trail.numCornerVertices = 3;
                var properties = new MaterialPropertyBlock();
                properties.SetTexture("_BaseMap", m_stroke);
                gust.m_trail.SetPropertyBlock(properties);
                gust.m_trail.widthCurve = new AnimationCurve(
                    new Keyframe(0f, 0f), new Keyframe(0.12f, 1f),
                    new Keyframe(0.72f, 1f), new Keyframe(1f, 0f));
                m_pool.Add(gust);
            }

            Vector3 half = m_spawnSize * 0.5f;
            gust.m_origin = GetSpawnMatrix().MultiplyPoint3x4(new Vector3(Random.Range(-half.x, half.x),
                Random.Range(-half.y, half.y), Random.Range(-half.z, half.z)));
            gust.m_right = m_followTarget ? Vector3.right : transform.right;
            gust.m_up = m_followTarget ? Vector3.up : transform.up;
            gust.m_age = 0f;
            gust.m_duration = Random.Range(3.2f, 4.8f);
            gust.m_distance = Random.Range(17f, 21f);
            gust.m_center = Random.Range(0.35f, 0.65f);
            gust.m_radius = Random.value < m_loopChance ? Random.Range(0.9f, 1.3f) : 0f;
            gust.m_wave = Random.Range(0.12f, 0.38f);
            gust.m_phase = Random.Range(0f, 2f * Mathf.PI);

            TrailRenderer trail = gust.m_trail;
            trail.emitting = false;
            trail.transform.position = gust.m_origin;
            trail.sharedMaterial = m_material;
            trail.widthMultiplier = Random.Range(0.055f, 0.075f) * m_widthMultiplier;
            trail.time = gust.m_duration * Random.Range(0.24f, 0.32f);
            trail.startColor = Color.white;
            trail.endColor = new Color(1f, 1f, 1f, 0.95f);
            trail.gameObject.SetActive(true);
            trail.Clear();
            trail.emitting = true;
        }

        private void OnDisable()
        {
            foreach (GUST gust in m_pool)
                if (gust.m_trail) gust.m_trail.gameObject.SetActive(false);
            m_wait = 0f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = GetSpawnMatrix();
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(Vector3.zero, m_spawnSize);
            Gizmos.DrawRay(Vector3.zero, Vector3.right * 3f);
        }
    }
}
