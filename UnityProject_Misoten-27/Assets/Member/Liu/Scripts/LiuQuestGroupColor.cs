using TMPro;
using UnityEngine;

public class LiuQuestGroupColor : MonoBehaviour
{
    [Tooltip("クエストの上に表示する感嘆符のテキスト")]
    [SerializeField] private TMP_Text questMark;

    private Quest m_quest;
    private LIU_QUEST_STATUS m_questStatus;
    private Quaternion m_markRotation;
    private bool m_showMarkFlag;

    private void Awake()
    {
        // 同じオブジェクトのクエストと受注状態を取得する。
        m_quest = GetComponent<Quest>();
        m_questStatus = GetComponent<LIU_QUEST_STATUS>();
        if (questMark != null)
        {
            m_markRotation = questMark.transform.localRotation;
            m_showMarkFlag = questMark.enabled;
        }
    }

    // パネルを開いた地点では感嘆符を隠し、他の地点では文字の表をカメラに向ける。
    public void UpdateView(Camera viewCamera, Quest panelQuest)
    {
        if (questMark == null) return;
        questMark.enabled = m_showMarkFlag && m_quest != panelQuest;
        if (viewCamera == null)
        {
            questMark.transform.localRotation = m_markRotation;
            return;
        }
        if (!questMark.enabled) return;

        Transform view = viewCamera.transform;
        Vector3 direction = questMark.transform.position - view.position;
        if (viewCamera.orthographic)
            questMark.transform.rotation = view.rotation;
        else if (direction.sqrMagnitude > 0.000001f)
            questMark.transform.rotation = Quaternion.LookRotation(direction, view.up);
    }

    private void LateUpdate()
    {
        if (m_quest == null || m_quest.Data == null
            || questMark == null)
        {
            return;
        }

        Color markColor = GetGroupColor(m_quest.Data.group);

        // 受注中はグループカラーを暗くする。
        if (m_questStatus != null && m_questStatus.IsAccepted)
        {
            markColor = Color.Lerp(markColor, Color.black, 0.65f);
        }

        if (questMark.color != markColor)
        {
            questMark.color = markColor;
        }
    }

    // グループに対応する共通カラーを返す。
    public static Color GetGroupColor(GroupType group)
    {
        switch (group)
        {
            case GroupType.GroupA:
                return Color.red;

            case GroupType.GroupB:
                return Color.blue;

            case GroupType.GroupC:
                return Color.green;

            default:
                return Color.white;
        }
    }
}
