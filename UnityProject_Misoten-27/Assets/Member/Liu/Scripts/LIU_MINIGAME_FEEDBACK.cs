using UnityEngine;
using UnityEngine.UI;

// ミニゲーム専用 Canvas の子として使う。時間・入力・得点の決定は呼び出し元が行う。
public sealed class LIU_MINIGAME_FEEDBACK : MonoBehaviour
{
    private enum PHASE { FIELD, READY, PLAYING, FINISH, INTERRUPTED }

    [Header("開始・終了")]
    [SerializeField] private Image m_banner;
    [SerializeField] private Sprite m_ready;
    [SerializeField] private Sprite m_start;
    [SerializeField] private Sprite m_finish;
    [SerializeField] private Image m_interruption;

    [Header("グループ別操作と運動の強さ")]
    [SerializeField] private CanvasGroup m_instruction;
    [SerializeField] private Image m_actionWord;
    [SerializeField] private Sprite[] m_actionWords;
    [SerializeField] private Image m_lines;
    [SerializeField] private Sprite[] m_lineFrames;

    [Header("評価とゴール")]
    [SerializeField] private GameObject m_scoreRow;
    [SerializeField] private Image[] m_awardedStars;
    [SerializeField] private Image m_confetti;
    [SerializeField] private Sprite[] m_confettiFrames;

    private const float READY_REVEAL = 0.38f;
    private const float START_DURATION = 0.55f;
    private const float FINISH_DURATION = 0.82f;
    private const float STAR_INTERVAL = 0.18f;
    private const float STAR_DURATION = 0.47f;
    private const float RESULT_HOLD = 0.60f;
    private const float INTERRUPT_SLIDE = 0.50f;
    private const float CONFETTI_DURATION = 1.15f;

    private PHASE m_phase;
    private float m_elapsed;
    private float m_lineTime;
    private int m_lineLevel;
    private int m_stars;
    private bool m_blinkFlag;
    private bool m_celebrateFlag;

    public bool ResultComplete => m_phase == PHASE.INTERRUPTED
        ? m_elapsed >= INTERRUPT_SLIDE + RESULT_HOLD
        : m_phase == PHASE.FINISH && m_elapsed >= FINISH_DURATION
            + (m_stars > 0 ? (m_stars - 1) * STAR_INTERVAL + STAR_DURATION : 0f) + RESULT_HOLD;

    private void Awake()
    {
        ClearFeedback();
    }

    public void ClearFeedback()
    {
        m_phase = PHASE.FIELD;
        m_elapsed = 0f;
        m_lineTime = 0f;
        m_lineLevel = 0;
        m_blinkFlag = false;
        m_celebrateFlag = false;
        m_stars = 0;
        m_banner.enabled = false;
        m_interruption.enabled = false;
        m_instruction.gameObject.SetActive(false);
        m_lines.enabled = false;
        m_scoreRow.SetActive(false);
        m_confetti.enabled = false;
    }

    public void ShowReady(int groupIndex)
    {
        ClearFeedback();
        m_actionWord.sprite = m_actionWords[Mathf.Clamp(groupIndex, 0, m_actionWords.Length - 1)];
        m_phase = PHASE.READY;
        SetBanner(m_ready, 1.5f, 0f);
    }

    public void ShowStart()
    {
        ClearFeedback();
        m_phase = PHASE.PLAYING;
        m_blinkFlag = true;
        SetBanner(m_start, 0.82f, 1f);
    }

    public void SetMotion(float normalizedStrength, bool weakFlag)
    {
        if (m_phase != PHASE.PLAYING) return;
        m_blinkFlag = weakFlag || normalizedStrength <= 0f;
        SetLineLevel(normalizedStrength);
    }

    // フィールドでのタックルにも同じ集中線を使える。
    public void SetTackleIntensity(float strength)
    {
        if (m_phase == PHASE.FIELD) SetLineLevel(strength);
    }

    public void ShowFinish(int stars, bool forcedFlag, bool deliveryGoalFlag)
    {
        ClearFeedback();
        if (forcedFlag)
        {
            m_phase = PHASE.INTERRUPTED;
            DrawInterruption();
            return;
        }

        m_phase = PHASE.FINISH;
        m_stars = Mathf.Clamp(stars, 0, m_awardedStars.Length);
        m_celebrateFlag = deliveryGoalFlag;
        SetBanner(m_finish, 1.45f, 0f);
        DrawConfetti();
    }

    private void Update()
    {
        m_elapsed += m_phase == PHASE.INTERRUPTED ? Time.unscaledDeltaTime : Time.deltaTime;
        if (m_lineLevel > 0) DrawLines();

        switch (m_phase)
        {
            case PHASE.READY:
                float reveal = EaseOut(m_elapsed / READY_REVEAL);
                float pulse = m_elapsed < READY_REVEAL ? 1f : Blink(m_elapsed - READY_REVEAL);
                SetBanner(m_ready, Mathf.Lerp(1.5f, 1f, reveal), reveal * pulse);
                break;
            case PHASE.PLAYING:
                if (m_elapsed < START_DURATION)
                {
                    float expansion = Mathf.Clamp01(m_elapsed / START_DURATION);
                    SetBanner(m_start, Mathf.Lerp(.82f, 1.55f, expansion), 1f - expansion);
                }
                else
                {
                    m_banner.enabled = false;
                    if (!m_instruction.gameObject.activeSelf) m_instruction.gameObject.SetActive(true);
                    m_instruction.alpha = m_blinkFlag ? Blink(m_elapsed - START_DURATION) : 1f;
                }
                break;
            case PHASE.FINISH:
                DrawFinish();
                break;
            case PHASE.INTERRUPTED:
                DrawInterruption();
                break;
        }
    }

    private static float EaseOut(float progress)
    {
        float remaining = 1f - Mathf.Clamp01(progress);
        return 1f - remaining * remaining;
    }

    private static float Blink(float seconds)
    {
        return Mathf.Lerp(.18f, 1f, .5f + .5f * Mathf.Cos(seconds * Mathf.PI * 3f));
    }

    private void SetBanner(Sprite sprite, float scale, float alpha)
    {
        m_banner.enabled = true;
        m_banner.sprite = sprite;
        m_banner.rectTransform.localScale = Vector3.one * scale;
        m_banner.color = new Color(1f, 1f, 1f, alpha);
    }

    private void SetLineLevel(float strength)
    {
        int level = Mathf.CeilToInt(Mathf.Clamp01(strength) * 3f);
        if (level == m_lineLevel) return;
        m_lineLevel = level;
        m_lines.enabled = level > 0;
        if (level == 0)
        {
            m_lineTime = 0f;
            return;
        }
        // 同じ二枚の原画を、強さに応じて濃さと交互表示の速度を三段階に変える。
        m_lines.color = new Color(1f, 1f, 1f, .25f + level * .22f);
        m_lines.sprite = m_lineFrames[0];
    }

    private void DrawLines()
    {
        m_lineTime += Time.deltaTime * (3f + m_lineLevel * 2f);
        m_lineTime = Mathf.Repeat(m_lineTime, m_lineFrames.Length);
        m_lines.sprite = m_lineFrames[Mathf.FloorToInt(m_lineTime)];
    }

    private void DrawInterruption()
    {
        m_interruption.enabled = true;
        float height = ((RectTransform)transform).rect.height;
        m_interruption.rectTransform.anchoredPosition = Vector2.up * (height * (1f - EaseOut(m_elapsed / INTERRUPT_SLIDE)));
    }

    private void DrawFinish()
    {
        DrawConfetti();
        if (m_elapsed < FINISH_DURATION)
        {
            float reveal = EaseOut(m_elapsed / .36f);
            SetBanner(m_finish, Mathf.Lerp(1.45f, 1f, reveal), reveal);
            return;
        }

        m_banner.enabled = false;
        if (!m_scoreRow.activeSelf) m_scoreRow.SetActive(true);
        for (int i = 0; i < m_awardedStars.Length; i++)
        {
            float age = m_elapsed - FINISH_DURATION - i * STAR_INTERVAL;
            Image star = m_awardedStars[i];
            star.enabled = i < m_stars && age >= 0f;
            if (!star.enabled) continue;
            float landing = EaseOut(age / STAR_DURATION);
            // 各星は自分の下地と同じアンカー。着地で位置、倍率、回転がすべて一致する。
            star.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.25f, 1f, landing);
            star.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-160f, 0f, landing));
            star.color = new Color(1f, 1f, 1f, Mathf.Min(age / .10f, 1f));
        }
    }

    private void DrawConfetti()
    {
        bool showFlag = m_celebrateFlag && m_elapsed < CONFETTI_DURATION;
        m_confetti.enabled = showFlag;
        if (!showFlag) return;
        float progress = Mathf.Clamp01(m_elapsed / CONFETTI_DURATION);
        int frame = Mathf.Min(Mathf.FloorToInt(progress * m_confettiFrames.Length), m_confettiFrames.Length - 1);
        m_confetti.sprite = m_confettiFrames[frame];
        m_confetti.color = new Color(1f, 1f, 1f, 1f - Mathf.InverseLerp(.81f, 1f, progress));
    }
}
