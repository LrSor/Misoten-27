using UnityEngine;
using UnityEngine.Rendering;

namespace Sawada.Ocean
{
    /// <summary>Editable water area. All shader patterns use world metres, independent of mesh UVs.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SawadaOceanSurface : MonoBehaviour
    {
        [Header("海の大きさ（ローカル座標・m）")]
        [Tooltip("幅 X と奥行き Z。Transform の Scale でも変更できます。")]
        [SerializeField] private Vector2 size = new Vector2(2400, 2400);
        [Header("白い波の帯（ワールド座標・m）")]
        [Tooltip("0° = +Z、90° = +X。白い帯全体がこの方向へ進みます。")]
        [SerializeField, Range(0, 360), InspectorName("進行方向 (度)")] private float waveDirection = 0;
        [SerializeField, Min(0), InspectorName("進む速さ (m/秒)")] private float waveSpeed = 1.2f;
        [SerializeField, Min(0.5f), InspectorName("帯の間隔 (m)")] private float bandSpacing = 12;
        [SerializeField, Min(0.05f), InspectorName("帯の太さ (m)")] private float bandWidth = 1.5f;
        [SerializeField, Min(1), InspectorName("帯の長さの周期 (m)")] private float bandLength = 24;
        [SerializeField, Range(0, 0.8f), InspectorName("帯の途切れ割合")] private float bandGap = 0.25f;
        [SerializeField, Min(0), InspectorName("帯の曲がり幅 (m)")] private float bandCurve = 0.8f;
        [Header("水面メッシュ")]
        [Tooltip("ワールド座標での目標頂点間隔。大きい海では分割数の上限で負荷を抑えます。")]
        [SerializeField, Min(1)] private float vertexSpacing = 6;
        [SerializeField, Range(32, 512)] private int maxSegments = 384;

        private Mesh generatedMesh;
        private Vector2 lastSize;
        private Vector3 lastScale;
        private float lastSpacing;
        private int lastMax;
        private MaterialPropertyBlock properties;

        private void OnEnable() => Rebuild();
        private void OnValidate()
        {
            size.x = Mathf.Max(1, size.x);
            size.y = Mathf.Max(1, size.y);
            vertexSpacing = Mathf.Max(1, vertexSpacing);
            maxSegments = Mathf.Clamp(maxSegments, 32, 512);
            waveSpeed = Mathf.Max(0, waveSpeed);
            bandSpacing = Mathf.Max(0.5f, bandSpacing);
            bandWidth = Mathf.Clamp(bandWidth, 0.05f, bandSpacing * 0.8f);
            bandLength = Mathf.Max(1, bandLength);
            bandGap = Mathf.Clamp(bandGap, 0, 0.8f);
            bandCurve = Mathf.Max(0, bandCurve);
            // Update detects size changes; adjusting bands alone does not rebuild the mesh.
        }

        private void Update()
        {
            if (generatedMesh == null || size != lastSize || transform.lossyScale != lastScale
                || vertexSpacing != lastSpacing || maxSegments != lastMax)
                Rebuild();
            ApplyWaveSettings();
        }

        public void ApplyWaveSettings()
        {
            if (properties == null) properties = new MaterialPropertyBlock();
            var renderer = GetComponent<MeshRenderer>();
            renderer.GetPropertyBlock(properties);
            float radians = waveDirection * Mathf.Deg2Rad;
            properties.SetVector("_WaveDirection", new Vector4(Mathf.Sin(radians), Mathf.Cos(radians), 0, 0));
            properties.SetFloat("_WaveSpeed", Mathf.Max(0, waveSpeed));
            properties.SetFloat("_BandSpacing", Mathf.Max(0.5f, bandSpacing));
            properties.SetFloat("_BandWidth", Mathf.Clamp(bandWidth, 0.05f, Mathf.Max(0.5f, bandSpacing) * 0.8f));
            properties.SetFloat("_BandLength", Mathf.Max(1, bandLength));
            properties.SetFloat("_BandGap", bandGap);
            properties.SetFloat("_BandCurve", bandCurve);
            renderer.SetPropertyBlock(properties);
        }

        [ContextMenu("水面メッシュを再作成")]
        public void Rebuild()
        {
            var scale = transform.lossyScale;
            int nx = Mathf.Clamp(Mathf.CeilToInt(size.x * Mathf.Abs(scale.x) / vertexSpacing), 16, maxSegments);
            int nz = Mathf.Clamp(Mathf.CeilToInt(size.y * Mathf.Abs(scale.z) / vertexSpacing), 16, maxSegments);
            var vertices = new Vector3[(nx + 1) * (nz + 1)];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[nx * nz * 6];
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                int i = z * (nx + 1) + x;
                vertices[i] = new Vector3((x / (float)nx - 0.5f) * size.x, 0, (z / (float)nz - 0.5f) * size.y);
                normals[i] = Vector3.up;
            }
            int k = 0;
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int i = z * (nx + 1) + x;
                triangles[k++] = i; triangles[k++] = i + nx + 1; triangles[k++] = i + 1;
                triangles[k++] = i + 1; triangles[k++] = i + nx + 1; triangles[k++] = i + nx + 2;
            }
            if (generatedMesh == null)
                generatedMesh = new Mesh { name = "Ocean Surface (generated)", hideFlags = HideFlags.HideAndDontSave };
            generatedMesh.Clear();
            generatedMesh.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            generatedMesh.vertices = vertices;
            generatedMesh.normals = normals;
            generatedMesh.triangles = triangles;
            // The surface stays flat; keep a small vertical bound for grazing camera angles.
            generatedMesh.bounds = new Bounds(Vector3.zero, new Vector3(size.x, 4 / Mathf.Max(0.001f, Mathf.Abs(scale.y)), size.y));
            GetComponent<MeshFilter>().sharedMesh = generatedMesh;
            ApplyWaveSettings();
            lastSize = size; lastScale = scale; lastSpacing = vertexSpacing; lastMax = maxSegments;
        }

        private void OnDisable()
        {
            if (generatedMesh == null) return;
            if (GetComponent<MeshFilter>().sharedMesh == generatedMesh)
                GetComponent<MeshFilter>().sharedMesh = null;
            if (Application.isPlaying) Destroy(generatedMesh);
            else DestroyImmediate(generatedMesh);
            generatedMesh = null;
        }
    }
}
