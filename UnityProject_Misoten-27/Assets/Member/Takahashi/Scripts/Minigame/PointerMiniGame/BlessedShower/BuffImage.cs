using UnityEngine;

public class BuffImage : MiniGameObject
{
    //============================================================
    // メンバ変数
    //============================================================
    [Header("ミニゲーム本体")] //不要なら削除しても良し
    [SerializeField] MiniGame m_miniGame;

    //オブジェクト初期化関数
    public override void Activate()
    {
        if(m_miniGame.GetIsArmored())
        {
            gameObject.SetActive(true);
        }
    }

    //オブジェクト終了関数
    public override void Deactivate()
    {
        gameObject.SetActive(false);
    }

    //オブジェクト更新関数
    public override void UpdateObject()
    {

    }
}
