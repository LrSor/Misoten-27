using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class LiuMatchaBowlCrack : MonoBehaviour
{
    [SerializeField] private Color m_crackColor = new Color(0.15f, 0.08f, 0.05f);

    // 縁の左上、右上、下。各線は外側から内側へ伸びる。座標は茶碗の半径に対する比率。
    private static readonly Vector2[][] CRACK_PATHS =
    {
        new[] { new Vector2(-0.926f, 0.315f), new Vector2(-0.936f, 0.240f),
                new Vector2(-0.912f, 0.203f), new Vector2(-0.929f, 0.143f), new Vector2(-0.924f, 0.067f) },
        new[] { new Vector2(0.908f, 0.373f), new Vector2(0.918f, 0.309f),
                new Vector2(0.904f, 0.268f), new Vector2(0.916f, 0.229f), new Vector2(0.911f, 0.176f) },
        new[] { new Vector2(0.035f, -0.970f), new Vector2(0.007f, -0.948f),
                new Vector2(-0.046f, -0.952f), new Vector2(-0.074f, -0.931f), new Vector2(-0.126f, -0.920f) }
    };
    private const int SEGMENTS_PER_CRACK = 32;
    private const int INDICES_PER_SEGMENT = 6;

    private LiuMatchaBowlDamage m_bowlDamage;
    private MeshRenderer m_crackRenderer;
    private Mesh m_crackMesh;
    private int m_visibleSegments;

    private void Awake()
    {
        var game = GetComponentInParent<LiuMatchaGame>();
        if (game != null)
            m_bowlDamage = game.GetComponentInChildren<LiuMatchaBowlDamage>(true);

        var bowlRenderer = GetComponentInChildren<MeshRenderer>(true);
        if (m_bowlDamage == null || bowlRenderer == null || bowlRenderer.sharedMaterial == null)
        {
            Debug.LogWarning("LiuMatchaMiniGame 内の LiuMatchaBowl に取り付けてください。", this);
            enabled = false;
            return;
        }

        var crack = new GameObject("LiuMatchaRimCrack");
        crack.layer = bowlRenderer.gameObject.layer;
        crack.transform.SetParent(transform, false);
        m_crackMesh = CreateCrackMesh(GetBowlBounds(bowlRenderer));
        crack.AddComponent<MeshFilter>().sharedMesh = m_crackMesh;
        m_crackRenderer = crack.AddComponent<MeshRenderer>();
        m_crackRenderer.sharedMaterial = bowlRenderer.sharedMaterial;
        m_crackRenderer.renderingLayerMask = bowlRenderer.renderingLayerMask;
        m_crackRenderer.shadowCastingMode = ShadowCastingMode.Off;
        m_crackRenderer.receiveShadows = false;
        var colors = new MaterialPropertyBlock();
        colors.SetColor("_BaseColor", m_crackColor);
        colors.SetColor("_Color", m_crackColor);
        m_crackRenderer.SetPropertyBlock(colors);
        SetVisibleSegments(0);
    }

    private void LateUpdate()
    {
        float progress = m_bowlDamage.isActiveAndEnabled ? m_bowlDamage.CrackProgress : 0f;
        int segments = Mathf.CeilToInt(progress * CRACK_PATHS.Length * SEGMENTS_PER_CRACK);
        if (segments != m_visibleSegments)
            SetVisibleSegments(segments);
    }

    private void SetVisibleSegments(int count)
    {
        // 頂点は作り直さず、ひびの先端までの三角形だけを描く。
        var section = m_crackMesh.GetSubMesh(0);
        section.indexCount = count * INDICES_PER_SEGMENT;
        m_crackMesh.SetSubMesh(0, section, MeshUpdateFlags.DontRecalculateBounds);
        m_crackRenderer.enabled = count > 0;
        m_visibleSegments = count;
    }

    private Bounds GetBowlBounds(MeshRenderer bowlRenderer)
    {
        // インポート時の軸やスケールを含めて、茶碗のローカル座標に変換する。
        Bounds source = bowlRenderer.localBounds;
        Matrix4x4 toBowl = transform.worldToLocalMatrix * bowlRenderer.localToWorldMatrix;
        var bounds = new Bounds(toBowl.MultiplyPoint3x4(source.center), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3(
                (corner & 1) == 0 ? source.min.x : source.max.x,
                (corner & 2) == 0 ? source.min.y : source.max.y,
                (corner & 4) == 0 ? source.min.z : source.max.z);
            bounds.Encapsulate(toBowl.MultiplyPoint3x4(point));
        }
        return bounds;
    }

    private static Vector2 SamplePath(Vector2[] path, float progress)
    {
        float cursor = Mathf.Clamp01(progress) * (path.Length - 1);
        int edge = Mathf.Min(Mathf.FloorToInt(cursor), path.Length - 2);
        return Vector2.Lerp(path[edge], path[edge + 1], cursor - edge);
    }

    private static Mesh CreateCrackMesh(Bounds bowl)
    {
        int verticesPerCrack = 2 * (SEGMENTS_PER_CRACK + 1);
        var vertices = new Vector3[CRACK_PATHS.Length * verticesPerCrack];
        var triangles = new int[CRACK_PATHS.Length * SEGMENTS_PER_CRACK * INDICES_PER_SEGMENT];
        float surfaceY = bowl.max.y + 0.002f * bowl.size.y;
        int index = 0;

        for (int stroke = 0; stroke < CRACK_PATHS.Length; stroke++)
        {
            var path = CRACK_PATHS[stroke];
            for (int step = 0; step <= SEGMENTS_PER_CRACK; step++)
            {
                float t = (float)step / SEGMENTS_PER_CRACK;
                var center = SamplePath(path, t);
                float interval = 1f / SEGMENTS_PER_CRACK;
                var tangent = (SamplePath(path, t + interval) - SamplePath(path, t - interval)).normalized;
                var side = new Vector2(-tangent.y, tangent.x) * Mathf.Lerp(0.009f, 0.001f, t);
                var point = new Vector3(bowl.center.x + center.x * bowl.extents.x, surfaceY,
                    bowl.center.z + center.y * bowl.extents.z);
                var offset = new Vector3(side.x * bowl.extents.x, 0f, side.y * bowl.extents.z);
                int pair = stroke * verticesPerCrack + 2 * step;
                vertices[pair] = point + offset;
                vertices[pair + 1] = point - offset;

                if (step == SEGMENTS_PER_CRACK) continue;
                triangles[index++] = pair;
                triangles[index++] = pair + 2;
                triangles[index++] = pair + 1;
                triangles[index++] = pair + 1;
                triangles[index++] = pair + 2;
                triangles[index++] = pair + 3;
            }
        }

        var mesh = new Mesh { name = "Matcha bowl rim cracks" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDisable()
    {
        if (m_crackRenderer != null && m_visibleSegments != 0)
            SetVisibleSegments(0);
    }

    private void OnDestroy()
    {
        if (m_crackRenderer != null)
            Destroy(m_crackRenderer.gameObject);
        if (m_crackMesh != null)
            Destroy(m_crackMesh);
    }
}
