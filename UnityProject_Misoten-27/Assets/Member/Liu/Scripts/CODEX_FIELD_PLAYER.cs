using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(CODEX_FIELD_INVENTORY))]
public sealed class CODEX_FIELD_PLAYER : MonoBehaviour
{
    [Serializable]
    private struct PICKUP_POINT
    {
        public Transform m_marker;
        [Range(1, 9)] public int m_itemId;
    }

    [SerializeField] private PICKUP_POINT[] m_pickups = Array.Empty<PICKUP_POINT>();
    [SerializeField, Min(0.1f)] private float m_pickupRadius = 2f;
    [SerializeField, Min(0f)] private float m_walkSpeed = 4f;
    [SerializeField, Min(0f)] private float m_mouseSensitivity = 0.10f;
    [SerializeField] private Vector2 m_fieldHalfSize = new Vector2(7.5f, 7.5f);

    private CODEX_FIELD_INVENTORY m_inventory;
    private float m_yaw;
    private float m_pitch;
    private bool m_captureFlag;

    private void Awake()
    {
        m_inventory = GetComponent<CODEX_FIELD_INVENTORY>();
        m_yaw = transform.eulerAngles.y;
        m_pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad gamepad = Gamepad.current;

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            ReleaseCursor();
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            CaptureCursor();

        Vector2 look = gamepad != null ? gamepad.rightStick.ReadValue() * (120f * Time.deltaTime) : Vector2.zero;
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            look += mouse.delta.ReadValue() * m_mouseSensitivity;

        m_yaw += look.x;
        m_pitch = Mathf.Clamp(m_pitch - look.y, -80f, 80f);
        transform.rotation = Quaternion.Euler(m_pitch, m_yaw, 0f);

        Vector2 input = gamepad != null ? gamepad.leftStick.ReadValue() : Vector2.zero;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed) input.y -= 1f;
            if (keyboard.dKey.isPressed) input.x += 1f;
            if (keyboard.aKey.isPressed) input.x -= 1f;
        }
        MovePlayer(Vector2.ClampMagnitude(input, 1f));

        if ((keyboard != null && keyboard.tabKey.wasPressedThisFrame)
            || PressSwapButton(gamepad))
            m_inventory.SwapItems();

        if (keyboard != null && keyboard.fKey.wasPressedThisFrame)
            CollectNearestItem();
    }

    private static bool PressSwapButton(Gamepad gamepad)
    {
        if (gamepad == null) return false;
        // Switch Pro は右、Xbox は下が物理 A ボタン。
        return gamepad.buttonEast.shortDisplayName == "A"
            ? gamepad.buttonEast.wasPressedThisFrame
            : gamepad.aButton.wasPressedThisFrame;
    }

    private void MovePlayer(Vector2 input)
    {
        Vector3 direction = Quaternion.Euler(0f, m_yaw, 0f) * new Vector3(input.x, 0f, input.y);
        Vector3 position = transform.position + direction * (m_walkSpeed * Time.deltaTime);
        position.x = Mathf.Clamp(position.x, -m_fieldHalfSize.x, m_fieldHalfSize.x);
        position.z = Mathf.Clamp(position.z, -m_fieldHalfSize.y, m_fieldHalfSize.y);
        transform.position = position;
    }

    private void CollectNearestItem()
    {
        int nearestIndex = -1;
        float nearestDistance = m_pickupRadius * m_pickupRadius;
        for (int i = 0; i < m_pickups.Length; i++)
        {
            Transform marker = m_pickups[i].m_marker;
            if (marker == null || !marker.gameObject.activeInHierarchy) continue;

            Vector3 offset = marker.position - transform.position;
            float distance = offset.x * offset.x + offset.z * offset.z;
            if (distance > nearestDistance) continue;
            nearestDistance = distance;
            nearestIndex = i;
        }
        if (nearestIndex < 0) return;

        PICKUP_POINT pickup = m_pickups[nearestIndex];
        if (m_inventory.TryCollect(pickup.m_itemId))
            pickup.m_marker.gameObject.SetActive(false);
    }

    private void CaptureCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        m_captureFlag = true;
    }

    private void ReleaseCursor()
    {
        if (!m_captureFlag) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        m_captureFlag = false;
    }

    private void OnDisable()
    {
        ReleaseCursor();
    }
}
