using System;
using UnityEngine;

public sealed class LIU_NAVIGATION_CATALOG : ScriptableObject
{
    [Serializable]
    public struct ENTRY
    {
        public QuestData m_quest;
        public Sprite m_icon;
        public Vector2 m_fieldPosition;
    }

    [SerializeField] private ENTRY[] m_entries = Array.Empty<ENTRY>();
    public int Count => m_entries.Length;
    public ENTRY GetEntry(int itemId) => m_entries[itemId - 1];

    public int FindItemId(PartData part)
    {
        if (part == null) return 0;
        for (int index = 0; index < m_entries.Length; index++)
        {
            QuestData quest = m_entries[index].m_quest;
            if (quest != null && quest.recommendedPart == part) return index + 1;
        }
        return 0;
    }
}
