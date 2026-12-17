using Sawada.Cordex;
using UnityEngine;

//==================================================
// ミニゲームの「対応する部品（運動データ）」を持っているか
//
// ・通信なし：高橋さんの MiniGameSystem が調べた結果（MiniGame.GetIsArmored）
// ・通信中の Host：遊んでいる人のキャラの部品を調べる（NetworkTestSession.SuzukiIsMiniGamePlayerArmored）
// ・通信中の Client：各ミニゲームが Host から届いた数字で知る（ここは使わない）
//
// 各ミニゲームの Activate（ミニゲームの始まり）で 1 回呼ぶ
//==================================================
public static class MINIGAME_ARMOR
{
    static NetworkTestSession s_session;

    public static bool Check(MiniGame game)
    {
        if (game == null) return false;

        if (!game.IsNetworkControlled)
        {
            return game.GetIsArmored();
        }

        if (s_session == null)
        {
            s_session = Object.FindFirstObjectByType<NetworkTestSession>();
        }

        bool isArmored = s_session != null && s_session.SuzukiIsMiniGamePlayerArmored(game);

        // ほかのスクリプトからも GetIsArmored で分かるようにしておく
        game.SetIsArmored(isArmored);

        if (isArmored)
        {
            Debug.Log(game.name + "：対応する部品を持っているので、効果が出ます");
        }

        return isArmored;
    }
}
