using UnityEngine;

//==================================================
// 「漂流サルベージ」の動く海面
//
// ・実行したときに、細かいマス目の板（海面）を作って、波で上下に揺らす
//   （いくつかの向き・大きさの波を重ねて、自然な揺れにする）
// ・波の形に合わせて光の当たり方も変わるので、キラキラ光る
// ・仮の海（このオブジェクトの見た目）は隠す
// ・うき・落とし物は SALVAGE_TACKLE が GetHeight で波の高さに合わせる
// ・カメラに映っていないときは計算しない（重くならないように）
//==================================================
public class SALVAGE_SEA : MonoBehaviour
{
    [System.Serializable]
    public class WAVE
    {
        [Tooltip("進む向き（度）。0 で奥へ、90 で右へ")]
        public float m_direction = 0f;

        [Tooltip("波の長さ（m）")]
        public float m_length = 8f;

        [Tooltip("波の高さ（m）")]
        public float m_height = 0.15f;

        [Tooltip("進む速さ（m/秒）")]
        public float m_speed = 2f;
    }

    [Header("海面の広さ")]
    [Tooltip("海面の真ん中（この海の親から見た位置）。Y が海面の高さ")]
    [SerializeField] private Vector3 m_center = new Vector3(0f, 0f, 60f);

    [Tooltip("横の広さ（m）")]
    [SerializeField] private float m_width = 120f;

    [Tooltip("奥行き（m）")]
    [SerializeField] private float m_depth = 122f;

    [Tooltip("マス目の数（多いほどなめらかだが重い）")]
    [SerializeField, Range(8, 120)] private int m_resolution = 72;

    [Header("見た目")]
    [Tooltip("海のマテリアル")]
    [SerializeField] private Material m_material;

    [Header("波（重ねて使う）")]
    [SerializeField] private WAVE[] m_waves =
    {
        new WAVE { m_direction = -15f, m_length = 9f,  m_height = 0.16f, m_speed = 2.2f },
        new WAVE { m_direction = 30f,  m_length = 5f,  m_height = 0.07f, m_speed = 1.6f },
        new WAVE { m_direction = -60f, m_length = 2.6f, m_height = 0.035f, m_speed = 1.2f },
        new WAVE { m_direction = 80f,  m_length = 1.5f, m_height = 0.015f, m_speed = 0.9f },
    };

    [Tooltip("手前（防波堤の近く）の波を小さくする範囲（m）。0 なら小さくしない")]
    [SerializeField] private float m_calmNear = 4f;

    private Transform m_surface;
    private Mesh m_mesh;
    private MeshRenderer m_renderer;
    private Vector3[] m_base;
    private Vector3[] m_vertices;

    void Awake()
    {
        // 仮の海は隠す
        foreach (Renderer renderer in GetComponents<Renderer>())
        {
            renderer.enabled = false;
        }

        CreateSurface();
    }

    void CreateSurface()
    {
        GameObject surface = new GameObject("AnimatedSea");
        m_surface = surface.transform;
        m_surface.SetParent(transform.parent, false);
        m_surface.localPosition = m_center;
        m_surface.localRotation = Quaternion.identity;
        m_surface.localScale = Vector3.one;
        surface.layer = gameObject.layer;

        int n = Mathf.Max(2, m_resolution);
        int count = (n + 1) * (n + 1);

        m_base = new Vector3[count];
        m_vertices = new Vector3[count];
        Vector2[] uv = new Vector2[count];
        int[] triangles = new int[n * n * 6];

        for (int z = 0; z <= n; z++)
        {
            for (int x = 0; x <= n; x++)
            {
                int i = z * (n + 1) + x;
                float u = (float)x / n;
                float v = (float)z / n;

                m_base[i] = new Vector3((u - 0.5f) * m_width, 0f, (v - 0.5f) * m_depth);
                m_vertices[i] = m_base[i];
                uv[i] = new Vector2(u, v);
            }
        }

        int t = 0;

        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                int i = z * (n + 1) + x;

                triangles[t++] = i;
                triangles[t++] = i + n + 1;
                triangles[t++] = i + 1;
                triangles[t++] = i + 1;
                triangles[t++] = i + n + 1;
                triangles[t++] = i + n + 2;
            }
        }

        m_mesh = new Mesh();
        m_mesh.name = "AnimatedSeaMesh";
        m_mesh.indexFormat = count > 65000
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        m_mesh.vertices = m_vertices;
        m_mesh.uv = uv;
        m_mesh.triangles = triangles;
        m_mesh.MarkDynamic();

        surface.AddComponent<MeshFilter>().sharedMesh = m_mesh;
        m_renderer = surface.AddComponent<MeshRenderer>();
        m_renderer.sharedMaterial = m_material;
        m_renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        UpdateWaves();
    }

    void LateUpdate()
    {
        // カメラに映っていないときは計算しない
        if (m_renderer == null || !m_renderer.isVisible) return;

        UpdateWaves();
    }

    void UpdateWaves()
    {
        float time = Time.time;

        for (int i = 0; i < m_base.Length; i++)
        {
            Vector3 p = m_base[i];
            p.y = WaveHeight(p.x, p.z, time);
            m_vertices[i] = p;
        }

        m_mesh.vertices = m_vertices;
        m_mesh.RecalculateNormals();
        m_mesh.RecalculateBounds();
    }

    // 海面の板から見た位置（x, z）の波の高さ
    float WaveHeight(float x, float z, float time)
    {
        float height = 0f;

        foreach (WAVE wave in m_waves)
        {
            if (wave == null || wave.m_length <= 0.01f) continue;

            float angle = wave.m_direction * Mathf.Deg2Rad;
            float k = 2f * Mathf.PI / wave.m_length;
            float distance = x * Mathf.Sin(angle) + z * Mathf.Cos(angle);

            height += wave.m_height * Mathf.Sin(k * (distance - wave.m_speed * time));
        }

        // 手前（防波堤の近く）は波を小さくする
        if (m_calmNear > 0f)
        {
            float fromNear = z + m_depth * 0.5f;
            height *= Mathf.Clamp01(fromNear / m_calmNear * 0.7f + 0.3f);
        }

        return height;
    }

    // その場所（ワールド座標）の、海面の基準からの波の高さ（m）
    public float GetHeight(Vector3 worldPosition)
    {
        if (m_surface == null) return 0f;

        Vector3 local = m_surface.InverseTransformPoint(worldPosition);
        return WaveHeight(local.x, local.z, Time.time);
    }

    void OnDestroy()
    {
        if (m_mesh != null) Destroy(m_mesh);
    }
}
