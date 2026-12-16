using UnityEngine;
using UnityEngine.Rendering;

namespace Sawada.Ocean
{
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WindFoamOceanSurface : MonoBehaviour
    {
        private enum FoamPattern
        {
            [InspectorName("輪状（Daniel Ilett風）")] Rings,
            [InspectorName("ノイズ（Roystan風）")] Noise
        }
        [Header("海の範囲（幅 X / 奥行き Z・m）")]
        [SerializeField] private Vector2 size = new Vector2(2400, 2400);
        [Header("泡の移動（ワールド座標基準）")]
        [SerializeField, Range(0, 360), InspectorName("進行方向 (度)")]
        [Tooltip("0° = +Z、90° = +X。模様の形を保って移動します。")]
        private float direction = 0;
        [SerializeField, Min(0), InspectorName("速さ (m/秒)")] private float speed = 0.6f;
        [Header("小さなうねり")]
        [SerializeField, Range(0, 0.5f), InspectorName("波の高さ・谷から山 (m)")]
        [Tooltip("0.2 = 約20cm（基準水面から上下約10cm）。0で平面に戻ります。")]
        private float waveHeight = 0.2f;
        [SerializeField, Min(4), InspectorName("波の間隔 (m)")] private float wavelength = 18;
        [Header("泡模様")]
        [SerializeField, InspectorName("泡の種類")] private FoamPattern foamPattern = FoamPattern.Noise;
        [SerializeField, Range(0, 1), InspectorName("ノイズ泡の量")] private float noiseCoverage = 0.45f;
        [SerializeField, Range(0, 1), InspectorName("ノイズ泡の細かさ")] private float noiseDetail = 0.5f;
        [SerializeField, Min(1), InspectorName("泡模様の大きさ (m)")] private float foamSize = 14;
        [SerializeField, Min(0.01f), InspectorName("白い線の太さ (m)")] private float foamWidth = 0.24f;
        [SerializeField, Range(0, 0.8f), InspectorName("白い線の途切れ具合")] private float breakup = 0.3f;
        [SerializeField, Range(0, 3), InspectorName("輪郭の曲がり (m)")] private float distortion = 1.2f;
        [SerializeField, Range(0, 1), InspectorName("濃い青の模様の強さ")] private float darkFoamStrength = 0.25f;
        [SerializeField, Range(0, 2), InspectorName("岸辺の泡の幅 (m)")] private float shorelineWidth = 0.35f;

        private Mesh mesh;
        private Vector2 previousSize;
        private Vector3 previousScale;
        private MaterialPropertyBlock properties;

        private void OnEnable() { Rebuild(); }
        private void OnValidate()
        {
            size = new Vector2(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
            speed = Mathf.Max(0, speed);
            foamSize = Mathf.Max(1, foamSize);
            foamWidth = Mathf.Clamp(foamWidth, 0.01f, foamSize * 0.25f);
            waveHeight = Mathf.Clamp(waveHeight, 0, 0.5f);
            wavelength = Mathf.Max(4, wavelength);
        }
        private void Update()
        {
            if (mesh == null || size != previousSize || transform.lossyScale != previousScale) Rebuild();
            ApplySettings();
        }

        public void ApplySettings()
        {
            if (properties == null) properties = new MaterialPropertyBlock();
            var renderer = GetComponent<MeshRenderer>();
            renderer.GetPropertyBlock(properties);
            float angle = direction * Mathf.Deg2Rad;
            properties.SetVector("_FlowDirection", new Vector4(Mathf.Sin(angle), Mathf.Cos(angle), 0, 0));
            properties.SetFloat("_FlowSpeed", speed);
            properties.SetFloat("_FoamSize", Mathf.Max(1, foamSize));
            properties.SetFloat("_FoamWidth", Mathf.Clamp(foamWidth, 0.01f, foamSize * 0.25f));
            properties.SetFloat("_Breakup", breakup);
            properties.SetFloat("_Distortion", distortion);
            properties.SetFloat("_DarkFoamStrength", darkFoamStrength);
            properties.SetFloat("_ShorelineWidth", shorelineWidth);
            properties.SetFloat("_WaveHeight", waveHeight);
            properties.SetFloat("_Wavelength", Mathf.Max(4, wavelength));
            properties.SetFloat("_FoamPattern", (float)foamPattern);
            properties.SetFloat("_NoiseCoverage", noiseCoverage);
            properties.SetFloat("_NoiseDetail", noiseDetail);
            renderer.SetPropertyBlock(properties);
        }

        public void Rebuild()
        {
            if (mesh == null) mesh = new Mesh { name = "Wind Foam Ocean (generated)", hideFlags = HideFlags.HideAndDontSave };
            float x = Mathf.Max(1, size.x) * 0.5f, z = Mathf.Max(1, size.y) * 0.5f;
            var scale = transform.lossyScale;
            int nx = Mathf.Clamp(Mathf.CeilToInt(x * 2 * Mathf.Abs(scale.x) / 8), 32, 384);
            int nz = Mathf.Clamp(Mathf.CeilToInt(z * 2 * Mathf.Abs(scale.z) / 8), 32, 384);
            var vertices = new Vector3[(nx + 1) * (nz + 1)];
            var normals = new Vector3[vertices.Length];
            var details = new Vector2[vertices.Length];
            var triangles = new int[nx * nz * 6];
            // Concentrate vertices around the playable island; distant waves fade before undersampling.
            float denominator = Mathf.Exp(4) - 1;
            for (int iz = 0; iz <= nz; iz++)
            for (int ix = 0; ix <= nx; ix++)
            {
                float u = ix / (float)nx * 2 - 1, v = iz / (float)nz * 2 - 1;
                int index = iz * (nx + 1) + ix;
                vertices[index] = new Vector3(Mathf.Sign(u) * (Mathf.Exp(Mathf.Abs(u) * 4) - 1) / denominator * x, 0,
                    Mathf.Sign(v) * (Mathf.Exp(Mathf.Abs(v) * 4) - 1) / denominator * z);
                normals[index] = Vector3.up;
                float spacingX = x * 8 * Mathf.Exp(Mathf.Abs(u) * 4) / denominator / nx * Mathf.Abs(scale.x);
                float spacingZ = z * 8 * Mathf.Exp(Mathf.Abs(v) * 4) / denominator / nz * Mathf.Abs(scale.z);
                details[index] = new Vector2(Mathf.Max(spacingX, spacingZ), 0);
            }
            int k = 0;
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                int i = iz * (nx + 1) + ix;
                triangles[k++] = i; triangles[k++] = i + nx + 1; triangles[k++] = i + 1;
                triangles[k++] = i + 1; triangles[k++] = i + nx + 1; triangles[k++] = i + nx + 2;
            }
            mesh.Clear();
            mesh.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = details;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(x * 2, 1 / Mathf.Max(0.001f, Mathf.Abs(scale.y)), z * 2));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            previousSize = size;
            previousScale = scale;
            ApplySettings();
        }

        private void OnDisable()
        {
            if (mesh == null) return;
            if (GetComponent<MeshFilter>().sharedMesh == mesh) GetComponent<MeshFilter>().sharedMesh = null;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }
    }
}
