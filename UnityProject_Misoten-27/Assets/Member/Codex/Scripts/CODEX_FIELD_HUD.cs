using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CODEX_FIELD_HUD : MonoBehaviour
{
    [SerializeField, Min(0f)] private float m_fieldSeconds = 180f;
    [SerializeField] private TMP_Text m_timeText;
    [SerializeField] private TMP_Text m_timeShadowText;
    [SerializeField] private TMP_Text m_starCountText;
    [SerializeField] private TMP_Text m_starShadowText;
    [SerializeField] private CODEX_FIELD_INVENTORY m_inventory;
    [SerializeField] private Image[] m_slotImages;
    [SerializeField] private TMP_Text[] m_slotTexts;
    [Tooltip("運動データID 1～9の順に設定します。")]
    [SerializeField] private Sprite[] m_itemIcons;

    private float m_remainingSeconds;
    private int m_displayedSeconds = -1;
    private int m_displayedStars = -1;
    private int m_frontItemId = -1;
    private int m_backItemId = -1;

    private void Awake()
    {
        m_remainingSeconds = m_fieldSeconds;
    }

    private void LateUpdate()
    {
        // 共通の進行役がある場合はその時計を表示し、単独実行時は自分で時間を計る。
        GAME_MANAGER manager = GAME_MANAGER.Instance;
        m_remainingSeconds = manager != null
            ? manager.RemainingTime
            : Mathf.Max(0f, m_remainingSeconds - Time.deltaTime);
        DisplayNumber(Mathf.CeilToInt(m_remainingSeconds), ref m_displayedSeconds, m_timeText, m_timeShadowText);
        DisplayNumber(GAME_SCORE.GetPlayerScore(0), ref m_displayedStars, m_starCountText, m_starShadowText);

        int frontItemId = m_inventory != null ? m_inventory.FrontItemId : 0;
        int backItemId = m_inventory != null ? m_inventory.BackItemId : 0;
        DisplaySlot(0, frontItemId, ref m_frontItemId);
        DisplaySlot(1, backItemId, ref m_backItemId);
    }

    private static void DisplayNumber(int value, ref int previousValue, TMP_Text label, TMP_Text shadow)
    {
        if (previousValue == value) return;
        previousValue = value;
        string number = value.ToString();
        label.text = number;
        shadow.text = number;
    }

    private void DisplaySlot(int slot, int itemId, ref int previousItemId)
    {
        if (itemId == previousItemId) return;
        previousItemId = itemId;
        Sprite icon = itemId > 0 && itemId <= m_itemIcons.Length ? m_itemIcons[itemId - 1] : null;
        Image image = m_slotImages[slot];
        image.sprite = icon;
        image.enabled = icon != null;
        // 画像を設定していないデータは、同じ位置に名前を表示する。
        m_slotTexts[slot].text = itemId > 0 && icon == null
            ? CODEX_FIELD_INVENTORY.GetItemName(itemId)
            : string.Empty;
    }
}
