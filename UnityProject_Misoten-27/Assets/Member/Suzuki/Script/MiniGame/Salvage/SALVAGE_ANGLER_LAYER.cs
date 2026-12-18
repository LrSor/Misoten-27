using UnityEngine;

//==================================================
// 釣り人の見た目のレイヤーを保つ
//
// ・澤田さんの AutoRigSlot（実行順 10000）が、装備の見た目を 0.2 秒ごとに Player レイヤーに戻す
// ・Player レイヤーは、物の裏にあると青く透けて見える
// ・その後（実行順 10001）に、釣り人の見た目をすべて決めたレイヤーに戻す
//==================================================
[DefaultExecutionOrder(10001)]
public class SALVAGE_ANGLER_LAYER : MonoBehaviour
{
    public int m_layer = 0;

    void LateUpdate()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.gameObject.layer != m_layer) r.gameObject.layer = m_layer;
        }
    }
}
