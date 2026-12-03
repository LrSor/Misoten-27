using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class LIU_FIELD_HUD : MonoBehaviour
{
    [System.Serializable]
    private struct PART_ICON
    {
        public PartData m_part;
        public Sprite m_icon;
    }

    [SerializeField, Min(0f)] private float m_fieldSeconds = 180f;
    [SerializeField] private TMP_Text m_timeText;
    [SerializeField] private TMP_Text m_timeShadowText;
    [SerializeField] private TMP_Text m_starCountText;
    [SerializeField] private TMP_Text m_starShadowText;
    [SerializeField] private LiuPartPickupController m_pickupController;
    [SerializeField] private TMP_Text[] m_slotTexts;
    [SerializeField] private Image[] m_slotImages;
    [SerializeField] private PART_ICON[] m_partIcons;

    private float m_remainingSeconds;
    private int m_displayedSeconds = -1;
    private int m_displayedStars = -1;
    private PartData m_frontPart;
    private PartData m_backPart;

    private void Awake()
    {
        m_remainingSeconds = m_fieldSeconds;
        DisplaySlot(0, null);
        DisplaySlot(1, null);
    }

    private void LateUpdate()
    {
        // 本番の進行役がいれば同じ時計を読み、単体のテストシーンではローカルで計る。
        GAME_MANAGER manager = GAME_MANAGER.Instance;
        if (manager != null)
            m_remainingSeconds = manager.RemainingTime;
        else if (!LIU_SCENE_CONTROLLER.IsTransitioning)
            m_remainingSeconds = Mathf.Max(0f, m_remainingSeconds - Time.deltaTime);

        DisplayNumber(Mathf.CeilToInt(m_remainingSeconds), ref m_displayedSeconds, m_timeText, m_timeShadowText);
        DisplayNumber(GAME_SCORE.GetPlayerScore(0), ref m_displayedStars, m_starCountText, m_starShadowText);

        if (m_pickupController == null) return;
        if (m_frontPart != m_pickupController.FrontPart)
        {
            m_frontPart = m_pickupController.FrontPart;
            DisplaySlot(0, m_frontPart);
        }
        if (m_backPart != m_pickupController.BackPart)
        {
            m_backPart = m_pickupController.BackPart;
            DisplaySlot(1, m_backPart);
        }
    }

    private static void DisplayNumber(int value, ref int previousValue, TMP_Text text, TMP_Text shadow)
    {
        if (value == previousValue) return;
        previousValue = value;
        string number = value.ToString();
        text.text = number;
        shadow.text = number;
    }

    private void DisplaySlot(int index, PartData part)
    {
        Sprite sprite = null;
        if (part != null)
        {
            foreach (PART_ICON entry in m_partIcons)
            {
                if (entry.m_part != part) continue;
                sprite = entry.m_icon;
                break;
            }
        }

        Image image = m_slotImages[index];
        image.sprite = sprite;
        image.enabled = sprite != null;
        // 対応する絵がない運動データも、名前で識別できるようにする。
        m_slotTexts[index].text = part != null && sprite == null ? part.partName : string.Empty;
    }
}
