using Sawada.Cordex;
using UnityEngine;
using UnityEngine.UI;

public class DisplayTimer : MonoBehaviour
{
    [SerializeField, Tooltip("未指定の場合、シーン内に1つだけある SIMPLE_SKY_TIME を使用します。")]
    SIMPLE_SKY_TIME m_skyTime;
    [SerializeField] Sprite[] m_digits;
    [SerializeField] Image[] m_index;
    [SerializeField] Image[] m_time;

    SIMPLE_SKY_TIME m_defaultSky;
    int m_displayedSeconds;
    float m_displayedTime;

    void OnEnable()
    {
        m_displayedSeconds = -1;
        m_displayedTime = float.NaN;
        if (m_skyTime == null)
        {
            var skies = FindObjectsByType<SIMPLE_SKY_TIME>(FindObjectsSortMode.None);
            m_defaultSky = skies.Length == 1 ? skies[0] : null;
        }
    }

    void LateUpdate()
    {
        var manager = GameTimeManager.Instance;
        if (manager != null)
        {
            int seconds = Mathf.Clamp(Mathf.CeilToInt(manager.GameTimer), 0, 599);
            if (seconds != m_displayedSeconds)
            {
                m_displayedSeconds = seconds;
                m_index[0].sprite = m_digits[seconds / 60];
                m_index[1].sprite = m_digits[seconds % 60 / 10];
                m_index[2].sprite = m_digits[seconds % 10];
            }
        }

        var sky = m_skyTime != null ? m_skyTime : m_defaultSky;
        if (sky == null || sky.m_timeOfDay == m_displayedTime) return;
        m_displayedTime = sky.m_timeOfDay;
        string clock = sky.ClockTime;
        m_time[0].sprite = m_digits[clock[0] - '0'];
        m_time[1].sprite = m_digits[clock[1] - '0'];
        m_time[2].sprite = m_digits[clock[3] - '0'];
        m_time[3].sprite = m_digits[clock[4] - '0'];
    }
}
