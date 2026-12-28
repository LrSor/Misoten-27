using System;
using UnityEngine;

/// <summary>One participant's device sample. Scores and elapsed time are never accepted from clients.</summary>
[Serializable]
public struct MiniGameNetworkInput
{
    public Vector3 m_acceleration, m_gyro;
    public Quaternion m_orientation;
    public bool m_isLeft, m_button, m_release;
    // 鈴木追加：キーボードの「まわす・ふる」（KEYBOARD_MOTION）。ミニゲーム中に交互に押した回数・S を押した回数（増えた分を使う）
    public int m_suzukiKeySteps, m_suzukiKeyDowns;
    // 鈴木追加：Joy-Con がなく、キーボードだけで遊んでいる（このときは加速度・ジャイロの値を「まわす・ふる」に使わない）
    public bool m_suzukiFromKeyboard;

    public static MiniGameNetworkInput Neutral => new MiniGameNetworkInput
    { m_isLeft = true, m_orientation = Quaternion.identity };

    public bool IsValid()
    {
        bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        bool Vector(Vector3 value, float limit) => Finite(value.x) && Finite(value.y) && Finite(value.z)
            && Mathf.Abs(value.x) <= limit && Mathf.Abs(value.y) <= limit && Mathf.Abs(value.z) <= limit;
        float magnitude = m_orientation.x * m_orientation.x + m_orientation.y * m_orientation.y
            + m_orientation.z * m_orientation.z + m_orientation.w * m_orientation.w;
        return Vector(m_acceleration, 16f) && Vector(m_gyro, 64f) && Finite(magnitude)
            && magnitude >= .9f && magnitude <= 1.1f;
    }
}
