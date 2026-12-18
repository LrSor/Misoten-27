using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class MoveRotation : MonoBehaviour
{
    [Header("Float")]
    [InspectorName("Enable Float"), SerializeField] bool m_floatFlag = true;
    [Tooltip("中心から上下それぞれの移動距離（ワールド単位）")]
    [SerializeField, Min(0)] float m_floatAmplitude = 0.12f;
    [Tooltip("上下に1往復する秒数（Ease In Out Sine）")]
    [SerializeField, Min(0.1f)] float m_floatPeriod = 3f;

    [Header("Rotation")]
    [InspectorName("Enable Rotation"), SerializeField] bool m_rotateFlag = true;
    [Tooltip("1秒あたりの回転角度。上から見て正で時計回り、負で逆回転")]
    [SerializeField] float m_rotationSpeed = 30f;

    float m_phase;
    float m_angle;

    void OnEnable()
    {
        m_phase = 0;
        m_angle = 0;
    }

    // The hologram supplies the same time step for its mesh and particle preview.
    public void EvaluateMotion(float delta, out float offset, out float angle)
    {
        m_phase = m_floatFlag ? Mathf.Repeat(m_phase + delta / Mathf.Max(0.1f, m_floatPeriod), 1f) : 0f;
        m_angle = m_rotateFlag ? Mathf.Repeat(m_angle + delta * m_rotationSpeed, 360f) : 0f;
        // Each half-cycle follows Ease In Out Sine.
        offset = m_floatAmplitude * Mathf.Sin(m_phase * 2f * Mathf.PI);
        angle = m_angle;
    }
}
