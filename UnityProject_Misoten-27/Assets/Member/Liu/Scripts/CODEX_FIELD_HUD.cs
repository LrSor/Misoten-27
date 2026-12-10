using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CODEX_FIELD_HUD : MonoBehaviour
{
    // 各数字の1秒間。正面で現れ、時計回りに一周してから消える。
    private const float SPIN_BEGIN = 0.10f;
    private const float SPIN_END = 0.77f;
    private const float FADE_BEGIN = 0.82f;
    private const float FADE_END = 0.95f;

    [SerializeField, Min(0f)] private float m_fieldSeconds = 180f;
    [SerializeField] private LIU_SPRITE_NUMBER m_clock;
    [SerializeField] private LIU_SPRITE_NUMBER m_score;
    [SerializeField] private LIU_SPRITE_NUMBER m_countdown;
    [SerializeField] private Image m_banner;
    [SerializeField] private Sprite m_start;
    [SerializeField] private Sprite m_finish;
    [SerializeField, Min(1)] private int m_warningSeconds = 30;
    [SerializeField, Min(1)] private int m_urgentSeconds = 10;
    [SerializeField] private CODEX_FIELD_INVENTORY m_inventory;
    [SerializeField] private Image[] m_slotImages;
    [SerializeField] private TMP_Text[] m_slotTexts;
    [Tooltip("運動データID 1～9の順に設定します。")]
    [SerializeField] private Sprite[] m_itemIcons;

    private float m_remainingSeconds;
    private float m_countdownSeconds = 3f;
    private float m_startSeconds;
    private float m_clockPulse;
    private float m_scorePulse;
    private int m_previousSeconds = int.MaxValue;
    private int m_displayedStars = -1;
    private int m_exerciseStars;
    private bool m_startedFlag;
    private int m_frontItemId = -1;
    private int m_backItemId = -1;

    public CODEX_FIELD_INVENTORY Inventory => m_inventory;
    public bool IsRoundActive => m_startedFlag && m_remainingSeconds > 0f;
    public bool HasEnded => m_startedFlag && m_remainingSeconds <= 0f;

    private void Awake()
    {
        m_remainingSeconds = m_fieldSeconds;
        m_banner.gameObject.SetActive(false);
        m_countdown.gameObject.SetActive(true);
    }

    private void Update()
    {
        GAME_MANAGER manager = GAME_MANAGER.Instance;
        float step = Time.deltaTime;
        if (!m_startedFlag)
        {
            if (manager == null || !manager.IsWaitingForCountdown)
                m_countdownSeconds = Mathf.Max(0f, m_countdownSeconds - step);
            bool startFlag = manager != null ? manager.IsPlaying : m_countdownSeconds <= 0f;
            m_countdown.gameObject.SetActive(!startFlag && (manager == null || !manager.IsWaitingForCountdown));
            if (startFlag)
            {
                m_startedFlag = true;
                m_startSeconds = 0.68f;
                m_banner.sprite = m_start;
                m_banner.gameObject.SetActive(true);
            }
            else
            {
                DrawCountdown(m_countdownSeconds);
            }
        }
        else if (manager == null)
            m_remainingSeconds = Mathf.Max(0f, m_remainingSeconds - step);
        if (manager != null) m_remainingSeconds = manager.RemainingTime;

        if (m_startSeconds > 0f)
        {
            float progress = 1f - m_startSeconds / 0.68f;
            m_banner.rectTransform.localScale = Vector3.one * (1f + progress * 0.75f);
            m_banner.color = new Color(1f, 1f, 1f, 1f - progress);
            m_startSeconds = Mathf.Max(0f, m_startSeconds - step);
            if (m_startSeconds == 0f) m_banner.gameObject.SetActive(false);
        }
        int seconds = Mathf.CeilToInt(m_remainingSeconds);
        if (seconds != m_previousSeconds)
        {
            if (m_previousSeconds <= Mathf.CeilToInt(m_fieldSeconds) &&
                ((m_previousSeconds > m_warningSeconds && seconds <= m_warningSeconds) ||
                 (seconds > 0 && seconds <= m_urgentSeconds)))
                m_clockPulse = 1f;
            m_previousSeconds = seconds;
            m_clock.SetValue(seconds);
            if (HasEnded)
            {
                m_banner.sprite = m_finish;
                m_banner.color = Color.white;
                m_banner.rectTransform.localScale = Vector3.one;
                m_banner.gameObject.SetActive(true);
            }
        }
        m_clock.rectTransform.localScale = Vector3.one * (1f + m_clockPulse * 0.28f);
        m_clock.color = seconds <= m_urgentSeconds ? new Color(1f, 0.52f, 0.46f) : Color.white;
        m_clockPulse = Mathf.MoveTowards(m_clockPulse, 0f, step * 2.3f);
        int stars = GAME_SCORE.GetPlayerScore(0) + (manager == null ? m_exerciseStars : 0);
        if (stars != m_displayedStars)
        {
            if (m_displayedStars >= 0 && stars > m_displayedStars) m_scorePulse = 1f;
            m_displayedStars = stars;
            m_score.SetValue(stars);
        }
        m_score.rectTransform.localScale = Vector3.one * (1f + m_scorePulse * 0.22f);
        m_scorePulse = Mathf.MoveTowards(m_scorePulse, 0f, step * 2.5f);
    }

    private void DrawCountdown(float remainingSeconds)
    {
        int digit = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds));
        float elapsed = digit - remainingSeconds;
        float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SPIN_BEGIN, SPIN_END, elapsed));

        m_countdown.SetValue(digit);
        RectTransform rect = m_countdown.rectTransform;
        rect.localRotation = Quaternion.Euler(0f, 0f, -360f * turn);
        rect.localScale = Vector3.one * Mathf.Lerp(1.32f, 1f, turn);
        Color tint = m_countdown.color;
        tint.a = 1f - Mathf.InverseLerp(FADE_BEGIN, FADE_END, elapsed);
        m_countdown.color = tint;
    }

    private void LateUpdate()
    {

        int frontItemId = m_inventory != null ? m_inventory.FrontItemId : 0;
        int backItemId = m_inventory != null ? m_inventory.BackItemId : 0;
        DisplaySlot(0, frontItemId, ref m_frontItemId);
        DisplaySlot(1, backItemId, ref m_backItemId);
    }

    public void AwardStars(int stars)
    {
        if (stars <= 0 || !IsRoundActive) return;
        if (GAME_MANAGER.Instance != null) GAME_SCORE.AddScore(0, stars);
        else m_exerciseStars += stars;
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
