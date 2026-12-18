using UnityEngine;
using UnityEngine.InputSystem;

public sealed class YARD_CRANE : MonoBehaviour
{
    [SerializeField] private Transform m_crane;
    [SerializeField] private Transform m_wire;
    [SerializeField] private Transform m_hook;
    [SerializeField] private Renderer m_cargo;
    [SerializeField, Tooltip("再生前にオンにすると矢印キーで操作")] private bool m_useManualFlag;
    [SerializeField, Min(1f)] private float m_loopSeconds = 14f;
    [SerializeField, Min(0f)] private float m_turnSpeed = 40f;
    [SerializeField, Min(0f)] private float m_liftSpeed = 1.6f;
    [SerializeField, Min(0f)] private float m_catchRadius = 0.23f;

    private Vector3 m_wireScale;
    private int m_wireAxis;
    private float m_initialLength;
    private float m_hookHeight;
    private float m_cargoHeight;
    private float m_groundHeight;
    private Vector3 m_socket;
    private bool m_attachFlag;
    private Quaternion m_initialRotation;
    private Vector3 m_turnAxis;
    private float m_phase;

    private void Awake()
    {
        // FBXのワイヤー原点は滑車側。長さ方向だけを伸縮する。
        m_wireScale = m_wire.localScale;
        Vector3 axis = m_wire.InverseTransformDirection(Vector3.up);
        m_wireAxis = Mathf.Abs(axis.x) > Mathf.Abs(axis.y) ? 0 : 1;
        if (Mathf.Abs(axis.z) > Mathf.Abs(axis[m_wireAxis])) m_wireAxis = 2;
        m_initialLength = m_wire.position.y - m_hook.position.y;
        if (!m_useManualFlag)
        {
            // 吊り荷はFBXの親子関係のままフックに追従させる。
            m_initialRotation = m_crane.localRotation;
            m_turnAxis = m_crane.parent.InverseTransformDirection(Vector3.up);
            AnimateCrane();
            return;
        }

        m_hookHeight = m_hook.position.y - m_hook.GetComponent<Renderer>().bounds.min.y;
        m_groundHeight = transform.position.y;

        // 吊り荷の原点は吊り輪。初期のフックとの間隔を接続位置に使う。
        if (!m_cargo) return;
        Transform cargo = m_cargo.transform;
        m_socket = m_hook.InverseTransformPoint(cargo.position);
        m_cargoHeight = m_hook.position.y - m_cargo.bounds.min.y;
        cargo.SetParent(transform, true);
        cargo.position += Vector3.up * (m_groundHeight - m_cargo.bounds.min.y);
    }

    private void Update()
    {
        if (!m_useManualFlag)
        {
            m_phase = Mathf.Repeat(m_phase + Time.deltaTime / Mathf.Max(1f, m_loopSeconds), 1f);
            AnimateCrane();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        float turn = keyboard.rightArrowKey.ReadValue() - keyboard.leftArrowKey.ReadValue();
        float lift = keyboard.upArrowKey.ReadValue() - keyboard.downArrowKey.ReadValue();
        m_crane.Rotate(Vector3.up, turn * m_turnSpeed * Time.deltaTime, Space.World);
        if (lift == 0f) return;

        float scale = transform.lossyScale.y;
        float top = m_wire.position.y;
        Vector3 position = m_hook.position;
        if (!m_cargo) m_attachFlag = false;
        float floor = m_groundHeight + (m_attachFlag ? m_cargoHeight : m_hookHeight);
        float next = Mathf.Clamp(position.y + lift * m_liftSpeed * scale * Time.deltaTime,
            floor, top - 0.45f * scale);

        if (!m_attachFlag && lift < 0f && m_cargo && m_cargo.gameObject.activeInHierarchy)
        {
            Vector3 offset = m_cargo.transform.position - position;
            offset.y = 0f;
            float contact = m_cargo.bounds.min.y + m_cargoHeight;
            // フレームをまたいで吊り輪を通過した場合も拾う。
            if (offset.magnitude <= m_catchRadius * scale && position.y >= contact && next <= contact)
            {
                next = contact;
                m_attachFlag = true;
            }
        }

        SetHookHeight(next);
        if (m_attachFlag && m_cargo.transform.parent != m_hook)
        {
            m_cargo.transform.SetParent(m_hook, true);
            m_cargo.transform.localPosition = m_socket;
        }
    }

    private void AnimateCrane()
    {
        // 往復ともに端で荷を下ろし、持ち上げてから旋回する。
        float progress = Mathf.PingPong(m_phase * 2f, 1f);
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress, 1f - progress) / 0.25f);
        // Q07_Yardの増築棟から離れる側に限定。初期姿勢を基準にして累積誤差を防ぐ。
        float angle = Mathf.SmoothStep(6f, 38f, (progress - 0.25f) / 0.5f);
        m_crane.localRotation = Quaternion.AngleAxis(angle, m_turnAxis) * m_initialRotation;
        float offset = Mathf.Lerp(-0.8f, 1.35f, lift) * transform.lossyScale.y;
        SetHookHeight(m_wire.position.y - m_initialLength + offset);
    }

    private void SetHookHeight(float next)
    {
        Vector3 position = m_hook.position;
        position.y = next;
        m_hook.position = position;
        Vector3 wireScale = m_wireScale;
        wireScale[m_wireAxis] *= (m_wire.position.y - next) / m_initialLength;
        m_wire.localScale = wireScale;
    }
}
