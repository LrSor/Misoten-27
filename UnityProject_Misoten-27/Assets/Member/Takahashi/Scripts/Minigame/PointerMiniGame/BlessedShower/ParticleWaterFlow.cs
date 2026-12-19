using UnityEngine;

public class ParticleWaterFlow : MonoBehaviour
{
    [Header("軌道となるLineRenderer")]
    [SerializeField] private LineRenderer m_lineRenderer;

    [Header("制御するParticleSystem")]
    [SerializeField] private ParticleSystem m_particleSystem;

    private ParticleSystem.Particle[] m_particles;

    private void Awake()
    {
        // ParticleSystemを取得
        if (m_particleSystem == null)
        {
            m_particleSystem = GetComponent<ParticleSystem>();
        }

        if (m_particleSystem != null)
        {
            // Particle配列を確保
            m_particles = new ParticleSystem.Particle[
                m_particleSystem.main.maxParticles
            ];
        }
    }

    private void LateUpdate()
    {
        if (m_lineRenderer == null || m_particleSystem == null)
            return;

        int lineCount = m_lineRenderer.positionCount;

        if (lineCount < 2)
            return;

        // Particleを取得
        int particleCount = m_particleSystem.GetParticles(m_particles);

        // LineRendererの全長を計算
        float totalLength = 0f;

        for (int i = 0; i < lineCount - 1; i++)
        {
            Vector3 p0 = GetLinePosition(i);
            Vector3 p1 = GetLinePosition(i + 1);

            totalLength += Vector3.Distance(p0, p1);
        }

        if (totalLength <= 0f)
            return;

        // 各Particleの座標を更新
        for (int i = 0; i < particleCount; i++)
        {
            // 寿命から進行率を計算
            float t = 1f -
                m_particles[i].remainingLifetime /
                m_particles[i].startLifetime;

            t = Mathf.Clamp01(t);

            // ライン上の座標を取得
            Vector3 position = GetPositionOnLine(t, totalLength);

            // Particleの座標を更新
            m_particles[i].position = position;

            // 元の速度による移動を防止
            m_particles[i].velocity = Vector3.zero;
        }

        // 更新したParticleを反映
        m_particleSystem.SetParticles(m_particles, particleCount);
    }

    /// <summary>
    /// LineRendererの頂点をワールド座標で取得
    /// </summary>
    private Vector3 GetLinePosition(int index)
    {
        Vector3 position = m_lineRenderer.GetPosition(index);

        if (!m_lineRenderer.useWorldSpace)
        {
            position = m_lineRenderer.transform.TransformPoint(position);
        }

        return position;
    }

    /// <summary>
    /// LineRenderer上の座標を距離ベースで取得
    /// </summary>
    private Vector3 GetPositionOnLine(float t, float totalLength)
    {
        float targetDistance = totalLength * t;

        float currentDistance = 0f;

        for (int i = 0; i < m_lineRenderer.positionCount - 1; i++)
        {
            Vector3 start = GetLinePosition(i);
            Vector3 end = GetLinePosition(i + 1);

            float segmentLength = Vector3.Distance(start, end);

            if (segmentLength <= 0f)
                continue;

            if (currentDistance + segmentLength >= targetDistance)
            {
                float localT =
                    (targetDistance - currentDistance) / segmentLength;

                return Vector3.Lerp(start, end, localT);
            }

            currentDistance += segmentLength;
        }

        return GetLinePosition(m_lineRenderer.positionCount - 1);
    }
}
