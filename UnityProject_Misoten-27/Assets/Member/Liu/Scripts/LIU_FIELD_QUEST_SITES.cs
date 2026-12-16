using System.Collections.Generic;
using UnityEngine;

// One set of physical quest stations is shared by the cameras in the field.
public sealed class LIU_FIELD_QUEST_SITES : MonoBehaviour
{
    private readonly List<Quest> m_quests = new List<Quest>();
    public IReadOnlyList<Quest> Quests => m_quests;

    public void Build(LIU_NAVIGATION_CATALOG catalog)
    {
        for (int id = 1; id <= catalog.Count; id++)
        {
            LIU_NAVIGATION_CATALOG.ENTRY entry = catalog.GetEntry(id);
            QuestData data = entry.m_quest;
            if (data == null || data.questPrefab == null) continue;
            Vector3 position = new Vector3(entry.m_fieldPosition.x, 0.5f, entry.m_fieldPosition.y);
            GameObject station = Instantiate(data.questPrefab, position, Quaternion.identity, transform);
            Quest quest = station.GetComponent<Quest>();
            quest.Initialize(data);
            station.name = data.questTitle;
            // The camera draws the equipped quest's marker for each player independently.
            TMPro.TMP_Text mark = station.GetComponentInChildren<TMPro.TMP_Text>();
            if (mark != null) mark.enabled = false;
            m_quests.Add(quest);
        }
    }
}
