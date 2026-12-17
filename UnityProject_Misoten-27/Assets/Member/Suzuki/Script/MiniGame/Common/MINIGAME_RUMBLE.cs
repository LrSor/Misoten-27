using Sawada.Cordex;
using UnityEngine;

//==================================================
// 通信中のミニゲームの振動
//
// ・Host でミニゲームの中身が「振動！」と言ったら、回数・強さ・長さを覚えておく
//   （ROTATE_INPUT.Rumble が通信中はここに記録する）
// ・その数字を MINIGAME_NET_STATE で Client へ送り、
//   Client は回数が増えたら、自分の PC につながっている Joy-Con を震わせる
// ・Host 自身のプレイヤーが遊んでいるときは、Host でその場で震わせる
//==================================================
public class MINIGAME_RUMBLE
{
    public int Count { get; private set; }
    public float Strength { get; private set; }
    public float Seconds { get; private set; }

    private int m_seenCount;

    // 振動の合図を記録する（Host）
    public void Request(float strength, float seconds)
    {
        Count = (Count + 1) % 1000;
        Strength = Mathf.Clamp01(strength);
        Seconds = Mathf.Max(0f, seconds);
    }

    // ミニゲームの始まりに戻す
    public void Reset()
    {
        Count = 0;
        m_seenCount = 0;
    }

    // Host：送る数字を書いたあとに呼ぶ。新しい合図があり、自分のプレイヤーが遊んでいるならその場で震わせる
    public void UpdateHost(MiniGame game)
    {
        if (Count == m_seenCount) return;

        m_seenCount = Count;

        if (IsLocalPlayer(game))
        {
            RumbleLocal(Strength, Seconds);
        }
    }

    // Client：届いた数字を見て、回数が増えていたら震わせる
    //   ミニゲームの状態は全員の PC に届くので、自分のプレイヤーが遊んでいるときだけ震わせる
    public void UpdateClient(MiniGame game, float count, float strength, float seconds)
    {
        int now = Mathf.RoundToInt(count);

        if (now == m_seenCount) return;

        m_seenCount = now;

        // 始まりの 0 は合図ではない／ほかの人が遊んでいるミニゲームでは震わせない
        if (now != 0 && IsLocalPlayer(game))
        {
            RumbleLocal(strength, seconds);
        }
    }

    // このミニゲームを、この PC のプレイヤーが遊んでいるか
    static NetworkTestSession s_session;

    public static bool IsLocalPlayer(MiniGame game)
    {
        if (s_session == null)
        {
            s_session = Object.FindFirstObjectByType<NetworkTestSession>();
        }

        return s_session != null && s_session.SuzukiIsLocalMiniGame(game);
    }

    // この PC につながっている Joy-Con を全部震わせる（1 台の PC に 1 人分の Joy-Con の前提）
    public static void RumbleLocal(float strength, float seconds)
    {
        JoyconManager manager = JoyconManager.Instance;

        if (manager == null || !manager.isActiveAndEnabled || manager.GetIsKeyboardPlay() || manager.j == null)
        {
            return;
        }

        int ms = Mathf.RoundToInt(seconds * 1000f);

        foreach (Joycon joycon in manager.j)
        {
            if (joycon == null) continue;

            joycon.SetRumble(160f, 320f, Mathf.Clamp01(strength), ms);
        }
    }
}
