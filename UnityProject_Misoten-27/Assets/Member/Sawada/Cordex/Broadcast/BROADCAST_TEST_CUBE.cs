using UnityEngine;

[DisallowMultipleComponent]
public sealed class BROADCAST_TEST_CUBE : MonoBehaviour
{
    [SerializeField, Min(0f)] private float m_distance = 1.4f;
    [SerializeField, Min(0.1f)] private float m_period = 4f;
    [SerializeField] private Vector3 m_degreesPerSecond = new Vector3(30f, 65f, 0f);

    private Vector3 m_origin;
    private Quaternion m_rotation;
    private float m_elapsed;

    private void Awake()
    {
        m_origin = transform.localPosition;
        m_rotation = transform.localRotation;
    }

    private void Update()
    {
        m_elapsed += Time.deltaTime;
        float offset = Mathf.Sin(2f * Mathf.PI * m_elapsed / m_period) * m_distance;
        transform.SetLocalPositionAndRotation(
            m_origin + Vector3.right * offset,
            m_rotation * Quaternion.Euler(m_degreesPerSecond * m_elapsed));
    }
}
