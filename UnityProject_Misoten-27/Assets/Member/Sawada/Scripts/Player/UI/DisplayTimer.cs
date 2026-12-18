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

    int m_displayedSeconds;
    int m_displayedMinutes;

    void OnEnable()
    {
        m_displayedSeconds = -1;
        m_displayedMinutes = -1;
        if (m_skyTime == null)
        {
            var skies = FindObjectsByType<SIMPLE_SKY_TIME>(FindObjectsSortMode.None);
            m_skyTime = skies.Length == 1 ? skies[0] : null;
        }
    }

    void LateUpdate()
    {
        var manager = GameTimeManager.Instance;
        if (manager != null)
        {
            if (m_skyTime != null)
                m_skyTime.SetCountdownProgress(manager.CountdownProgress);

            int seconds = Mathf.Clamp(Mathf.CeilToInt(manager.GameTimer), 0, 599);
            if (seconds != m_displayedSeconds)
            {
                m_displayedSeconds = seconds;
                m_index[0].sprite = m_digits[seconds / 60];
                m_index[1].sprite = m_digits[seconds % 60 / 10];
                m_index[2].sprite = m_digits[seconds % 10];
            }
        }

        if (m_skyTime == null || m_skyTime.ClockMinutes == m_displayedMinutes) return;
        m_displayedMinutes = m_skyTime.ClockMinutes;
        int hours = m_displayedMinutes / 60;
        int minutes = m_displayedMinutes % 60;
        m_time[0].sprite = m_digits[hours / 10];
        m_time[1].sprite = m_digits[hours % 10];
        m_time[2].sprite = m_digits[minutes / 10];
        m_time[3].sprite = m_digits[minutes % 10];
    }
}
