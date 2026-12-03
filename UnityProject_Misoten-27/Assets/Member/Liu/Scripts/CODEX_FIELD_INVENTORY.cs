using UnityEngine;

[DisallowMultipleComponent]
public sealed class CODEX_FIELD_INVENTORY : MonoBehaviour
{
    private int m_frontItemId;
    private int m_backItemId;

    public int FrontItemId => m_frontItemId;
    public int BackItemId => m_backItemId;

    // Data_01 ～ Data_09 のスプライトと同じ順番。
    public static string GetItemName(int itemId)
    {
        return itemId switch
        {
            1 => "パティシエ",
            2 => "釣り師",
            3 => "カウボーイ",
            4 => "陸上選手",
            5 => "武士",
            6 => "カーリング選手",
            7 => "プロゲーマー",
            8 => "洗車職人",
            9 => "探偵",
            _ => string.Empty
        };
    }

    public bool TryCollect(int itemId)
    {
        if (string.IsNullOrEmpty(GetItemName(itemId))) return false;

        if (m_frontItemId == 0 || m_backItemId != 0)
            m_frontItemId = itemId;
        else
            m_backItemId = itemId;

        return true;
    }

    public void SwapItems()
    {
        if (m_backItemId == 0) return;
        (m_frontItemId, m_backItemId) = (m_backItemId, m_frontItemId);
    }
}
