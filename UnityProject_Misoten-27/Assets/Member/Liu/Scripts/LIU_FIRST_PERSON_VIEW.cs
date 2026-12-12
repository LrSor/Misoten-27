using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(-50)]
public class LIU_FIRST_PERSON_VIEW : MonoBehaviour
{
    [SerializeField] private PlayerSpawnManager m_playerManager;
    [SerializeField] private LiuQuestManager m_questManager;
    [SerializeField] private float m_eyeHeight = 0.7f;
    [SerializeField] private float m_lookSensitivity = 0.12f;

    private const float MAX_PITCH = 85f;
    private Transform m_player;
    public Transform ViewPlayer => m_player;
    private float m_yaw;
    private float m_pitch;
    private bool m_captureFlag;

    private void Update()
    {
        if (m_playerManager == null || m_playerManager.SpawnedPlayers.Count == 0)
            return;

        GameObject player = m_playerManager.SpawnedPlayers[0];
        if (player == null) return;
        if (m_player != player.transform)
            BindPlayer(player.transform);

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            ReleaseCursor();
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame && !m_captureFlag)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            m_captureFlag = true;
        }
        else if (m_captureFlag && mouse != null)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
                ReleaseCursor();
            else
            {
                Vector2 delta = mouse.delta.ReadValue() * m_lookSensitivity;
                m_yaw += delta.x;
                m_pitch = Mathf.Clamp(m_pitch - delta.y, -MAX_PITCH, MAX_PITCH);
            }
        }

        // 移動は水平方向だけ回転させ、上下の視線はカメラに適用する。
        m_player.rotation = Quaternion.Euler(0f, m_yaw, 0f);
        transform.rotation = Quaternion.Euler(m_pitch, m_yaw, 0f);
    }

    private void BindPlayer(Transform player)
    {
        m_player = player;
        m_yaw = player.eulerAngles.y;
        m_pitch = 0f;
        transform.position = player.position + Vector3.up * m_eyeHeight;

        // 生成直後だけ一番近いクエストを向き、以降はプレイヤーの視線に任せる。
        Quest quest = m_questManager != null ? m_questManager.FindNearestQuest(player.position) : null;
        if (quest == null) return;
        Vector3 direction = quest.transform.position + Vector3.up * 1.05f - transform.position;
        float horizontalDistance = new Vector2(direction.x, direction.z).magnitude;
        if (horizontalDistance < 0.001f) return;
        m_yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        m_pitch = -Mathf.Atan2(direction.y, horizontalDistance) * Mathf.Rad2Deg;
    }

    private void LateUpdate()
    {
        if (m_player != null)
            transform.position = m_player.position + Vector3.up * m_eyeHeight;
    }

    private void OnApplicationFocus(bool focusFlag)
    {
        if (!focusFlag) ReleaseCursor();
    }

    private void OnDisable()
    {
        ReleaseCursor();
    }

    private void ReleaseCursor()
    {
        if (!m_captureFlag) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        m_captureFlag = false;
    }
}
