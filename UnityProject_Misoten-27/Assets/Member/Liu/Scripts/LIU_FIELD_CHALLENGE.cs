using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(CODEX_FIELD_HUD))]
public sealed class LIU_FIELD_CHALLENGE : MonoBehaviour
{
    private enum PHASE { FIELD, READY, ACTIVE, RESULT }

    [SerializeField] private LIU_MINIGAME_FEEDBACK m_feedbackPrefab;
    [SerializeField] private TMP_Text m_hint;
    [SerializeField] private RectTransform m_aim;
    [SerializeField] private RectTransform m_target;
    [SerializeField] private Image m_progress;
    [SerializeField, Min(2f)] private float m_challengeSeconds = 15f;
    private CODEX_FIELD_HUD m_hud;
    private CODEX_FIELD_PLAYER m_player;
    private LIU_FIELD_NAVIGATION m_navigation;
    private LIU_MINIGAME_FEEDBACK m_feedback;
    private PHASE m_phase;
    private GroupType m_group;
    private int m_questId;
    private float m_elapsed;
    private float m_completion;
    private float m_strength;
    private Vector2 m_lastDirection;

    private void Start()
    {
        m_hud = GetComponent<CODEX_FIELD_HUD>();
        if (m_hud.Inventory == null || m_feedbackPrefab == null) { enabled = false; return; }
        m_player = m_hud.Inventory.GetComponent<CODEX_FIELD_PLAYER>();
        m_navigation = m_hud.Inventory.GetComponent<LIU_FIELD_NAVIGATION>();
        if (m_player == null || m_navigation == null) { enabled = false; return; }
        m_feedback = Instantiate(m_feedbackPrefab, transform);
        // 案内と照準は集中線の手前に置く。
        m_feedback.transform.SetSiblingIndex(m_hint.transform.GetSiblingIndex());
        SetFieldControls(false);
        SetPracticeVisible(false);
        SetHint("");
    }

    private void LateUpdate()
    {
        if (!m_hud.IsRoundActive && (m_phase == PHASE.ACTIVE || m_phase == PHASE.READY))
            FinishChallenge(true);

        switch (m_phase)
        {
            case PHASE.FIELD: UpdateField(); break;
            case PHASE.READY:
                m_elapsed += Time.deltaTime;
                if (m_elapsed >= 1.2f)
                {
                    m_phase = PHASE.ACTIVE;
                    m_elapsed = 0f;
                    m_feedback.ShowStart();
                    SetPracticeVisible(true);
                }
                break;
            case PHASE.ACTIVE: UpdateChallenge(); break;
            case PHASE.RESULT:
                if (m_feedback.ResultComplete)
                {
                    m_feedback.ClearFeedback();
                    m_phase = PHASE.FIELD;
                    SetFieldControls(m_hud.IsRoundActive);
                    UpdateField();
                }
                break;
        }
    }

    private void UpdateField()
    {
        SetFieldControls(m_hud.IsRoundActive);
        if (!m_hud.IsRoundActive) { SetHint(""); return; }
        m_feedback.SetTackleIntensity(m_player.IsTackling ? 1f : 0f);
        if (!m_navigation.TryGetNearbyQuest(out int id, out GroupType group, out _))
        {
            SetHint(m_hud.Inventory.FrontItemId == 0 ? "WASD：移動　 F / A：運動データを受信" : "！：適正クエスト　 Tab / A：装備切替");
            return;
        }
        SetHint($"E / A：{m_navigation.GetQuestData(id).questTitle} に挑戦");
        if (Keyboard.current?.eKey.wasPressedThisFrame != true &&
            !CODEX_FIELD_PLAYER.PressSwapButton(Gamepad.current) &&
            Gamepad.current?.rightShoulder.wasPressedThisFrame != true) return;

        m_group = group;
        m_questId = id;
        m_completion = 0f;
        m_strength = 0f;
        m_elapsed = 0f;
        m_lastDirection = Vector2.zero;
        m_phase = PHASE.READY;
        SetFieldControls(false);
        m_aim.anchoredPosition = Vector2.zero;
        m_target.anchoredPosition = new Vector2(90, 25);
        m_feedback.ShowReady((int)group);
        SetHint(group switch
        {
            GroupType.GroupA => "マウス・右スティックで円を描く　／　矢印キーを順に押す",
            GroupType.GroupB => "マウス・右スティックを左右に振る　／　← → を交互に押す",
            _ => "マウス・右スティック・矢印キーで照準を輪に合わせる"
        });
    }

    private void UpdateChallenge()
    {
        float step = Time.deltaTime;
        if (step <= 0f) return;
        m_elapsed += step;
        if (m_elapsed >= m_challengeSeconds || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            FinishChallenge(true);
            return;
        }

        Vector2 input = ReadMotion(step);
        Vector2 direction = input.sqrMagnitude > 0.04f ? input.normalized : Vector2.zero;
        m_strength = Mathf.MoveTowards(m_strength, 0f, step * 1.9f);
        if (m_group == GroupType.GroupC)
        {
            Vector2 point = m_aim.anchoredPosition + Vector2.ClampMagnitude(input, 2f) * (260f * step);
            m_aim.anchoredPosition = new Vector2(Mathf.Clamp(point.x, -250f, 250f), Mathf.Clamp(point.y,-135f,135f));
            bool alignFlag = Vector2.Distance(m_aim.anchoredPosition, m_target.anchoredPosition) < 28f;
            m_strength = alignFlag ? 0.7f : Mathf.Clamp01(input.magnitude);
            if (alignFlag)
            {
                bool halfFlag = m_completion < 0.5f;
                m_completion += step;
                if (halfFlag && m_completion >= 0.5f) m_target.anchoredPosition = new Vector2(-82f, -38f);
            }
        }
        else if (direction != Vector2.zero)
        {
            if (m_group == GroupType.GroupA && m_lastDirection != Vector2.zero)
            {
                float degrees = Mathf.Abs(Vector2.SignedAngle(m_lastDirection, direction));
                if (degrees <= 135f)
                {
                    m_completion += degrees / 720f;
                    m_strength = Mathf.Max(m_strength, Mathf.Clamp01(degrees / Mathf.Max(1f, 600f * step)));
                }
            }
            if (m_group == GroupType.GroupB && Mathf.Abs(direction.x) >= 0.5f)
            {
                if (m_lastDirection.x * direction.x < 0f)
                {
                    m_completion += 1f / 6f;
                    m_strength = Mathf.Clamp(Mathf.Abs(input.x), 0.3f, 1f);
                }
                m_lastDirection = direction;
            }
            if (m_group == GroupType.GroupA) m_lastDirection = direction;
        }
        m_progress.fillAmount = Mathf.Clamp01(m_completion);
        m_feedback.SetMotion(m_strength, m_strength < 0.23f);
        if (m_completion >= 0.9999f) FinishChallenge(false);
    }

    private static Vector2 ReadMotion(float step)
    {
        var keyboard = Keyboard.current;
        Vector2 keys = Vector2.zero;
        if (keyboard != null)
        {
            keys.x = keyboard.rightArrowKey.ReadValue() - keyboard.leftArrowKey.ReadValue();
            keys.y = keyboard.upArrowKey.ReadValue() - keyboard.downArrowKey.ReadValue();
        }
        if (keys != Vector2.zero) return keys;
        Vector2 stick = Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero;
        if (stick.sqrMagnitude > 0.04f) return stick;
        Vector2 mouse = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
        if (mouse.sqrMagnitude > 0.5f) return mouse / Mathf.Max(1f, 600f * step);
        var manager = JoyconManager.Instance;
        if (manager != null && manager.EnableIMU && manager.j != null && manager.j.Count > 0 && manager.j[0] != null)
        {
            Vector3 gyro = manager.j[0].GetGyro();
            return new Vector2(gyro.y, gyro.x);
        }
        return Vector2.zero;
    }

    private void FinishChallenge(bool forceEndFlag)
    {
        m_phase = PHASE.RESULT;
        int stars = forceEndFlag ? 0 : (m_elapsed < m_challengeSeconds * 0.45f ? 3 :
            m_elapsed < m_challengeSeconds * 0.75f ? 2 : 1);
        if (stars > 0) m_hud.AwardStars(stars);
        SetPracticeVisible(false);
        SetHint("");
        m_feedback.ShowFinish(stars, forceEndFlag, !forceEndFlag && m_questId == 4);
    }

    private void SetFieldControls(bool allowFlag)
    {
        if (m_player.enabled != allowFlag) m_player.enabled = allowFlag;
        if (m_navigation.enabled != allowFlag) m_navigation.enabled = allowFlag;
    }

    private void SetPracticeVisible(bool showFlag)
    {
        m_progress.transform.parent.gameObject.SetActive(showFlag);
        m_progress.fillAmount = Mathf.Clamp01(m_completion);
        bool aimFlag = showFlag && m_group == GroupType.GroupC;
        m_aim.gameObject.SetActive(aimFlag);
        m_target.gameObject.SetActive(aimFlag);
    }

    private void SetHint(string message)
    {
        if (m_hint.text != message) m_hint.text = message;
    }
}
