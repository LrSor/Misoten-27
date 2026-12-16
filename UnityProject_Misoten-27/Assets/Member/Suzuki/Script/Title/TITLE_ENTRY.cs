//==================================================
// タイトルで準備OKだったプレイヤー（シーンを移っても残る）
//
// ゲームシーン側からは
//   TITLE_ENTRY.HasEntry          … タイトルを通って始まったか
//   TITLE_ENTRY.PlayerCount       … 参加人数
//   TITLE_ENTRY.IsPlaying(0 ～ 3) … そのプレイヤーが参加しているか（0 = 1P）
// で読める。タイトルを通らずにゲームシーンから再生したときは HasEntry が false
//==================================================
public static class TITLE_ENTRY
{
    public const int MAX_PLAYERS = TITLE_PLAYER_SOURCE.MAX_PLAYERS;

    static readonly bool[] s_players = new bool[MAX_PLAYERS];

    public static bool HasEntry { get; private set; }

    public static int PlayerCount { get; private set; }

    public static bool IsPlaying(int index)
    {
        return index >= 0 && index < MAX_PLAYERS && s_players[index];
    }

    // TITLE_SCREEN が開始するときに呼ぶ
    public static void Save(TITLE_PLAYER_SOURCE source)
    {
        PlayerCount = 0;

        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            s_players[i] = source != null && source.IsReady(i);

            if (s_players[i]) PlayerCount++;
        }

        HasEntry = true;
    }

    public static void Clear()
    {
        System.Array.Clear(s_players, 0, s_players.Length);
        PlayerCount = 0;
        HasEntry = false;
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Clear();
    }
}
