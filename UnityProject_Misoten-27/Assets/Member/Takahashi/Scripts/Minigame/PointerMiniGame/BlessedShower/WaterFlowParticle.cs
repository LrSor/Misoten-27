using UnityEngine;

public class WaterParticleFollowLine : MonoBehaviour
{
    [SerializeField]
    private WaterSpline m_waterSpline;

    [SerializeField]
    private ParticleSystem m_particleSystem;

    private ParticleSystem.Particle[] m_particles;

    private void LateUpdate()
    {
        if (m_waterSpline == null)
            return;

        int maxParticles = m_particleSystem.main.maxParticles;

        if (m_particles == null ||
            m_particles.Length < maxParticles)
        {
            m_particles =
                new ParticleSystem.Particle[maxParticles];
        }

        int count =
            m_particleSystem.GetParticles(m_particles);

        for (int i = 0; i < count; i++)
        {
            //float t =
            //    1f -
            //    (
            //        m_particles[i].remainingLifetime /
            //        m_particles[i].startLifetime
            //    );
            float t =
            (
                 Time.time * 0.6f
                 +
                 (i * 0.02f)
            )
            % 1f;

            m_particles[i].position =
                m_waterSpline.GetPositionOnLine(t);
        }

        m_particleSystem.SetParticles(
            m_particles,
            count);
    }
}
