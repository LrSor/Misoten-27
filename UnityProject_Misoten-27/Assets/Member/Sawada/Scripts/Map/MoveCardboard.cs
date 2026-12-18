using UnityEngine;
using UnityEngine.UIElements;

public class MoveCardboard : MonoBehaviour
{
    [SerializeField] float m_endPointX;

    [SerializeField] Transform[] m_cardboardts;

    float m_speed = 1f;

    private void FixedUpdate()
    {
        foreach (var cardboardt in m_cardboardts)
        {
            // x軸方向に移動する
            cardboardt.localPosition += new Vector3(m_speed * Time.deltaTime, 0, 0);

            // もしエンドポイントを超えたら、スポーンポイントに戻す
            if (m_endPointX < cardboardt.localPosition.x) cardboardt.localPosition = transform.localPosition;
        }
    }
}
