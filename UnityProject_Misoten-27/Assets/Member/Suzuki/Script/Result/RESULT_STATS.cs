//==================================================
// リザルトの「業務評価シート」に出す、自分の成績（シーンを移っても残る）
//
//   Stars     … 獲得した星の合計（ミニゲームでもらった星を、やり直しも含めて全部足す）
//   DataCount … 回収した運動データ数（フィールドの端末 FieldDataReceiver から取った回数）
//
// 数えるのは RESULT_STATS_COUNTER（ゲームシーンに自動で作られる）
// 各 PC が「自分の分だけ」を数える。通信では送らない
//==================================================
public static class RESULT_STATS
{
    // ゲーム終了時に、各プレイヤーが着ていた装備（運動データ）。キーはプレイヤー番号（1 ～ 4）
    // 表彰台に、そのときの見た目で立たせるのに使う
    static readonly System.Collections.Generic.Dictionary<int, BaseArmorSO> s_armors =
        new System.Collections.Generic.Dictionary<int, BaseArmorSO>();

    public static void SetArmor(int playerNumber, BaseArmorSO armor)
    {
        s_armors[playerNumber] = armor;
    }

    // 記録があるか（ない＝タイトルを通らずに直接再生したなど）。armor が null なら何も着ていない
    public static bool TryGetArmor(int playerNumber, out BaseArmorSO armor)
    {
        return s_armors.TryGetValue(playerNumber, out armor);
    }

    public static int Stars { get; private set; }
    public static int DataCount { get; private set; }

    // 自分のプレイヤー番号（1 ～ 4。分からなければ 0）
    public static int LocalPlayerNumber { get; set; }

    // ゲームシーンで数えたか（リザルトを直接再生したときは false）
    public static bool HasData { get; private set; }

    public static void Reset()
    {
        s_armors.Clear();
        Stars = 0;
        DataCount = 0;
        LocalPlayerNumber = 0;
        HasData = true;
    }

    public static void AddStars(int stars)
    {
        if (stars > 0) Stars += stars;
    }

    public static void AddData()
    {
        DataCount++;
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_armors.Clear();
        Stars = 0;
        DataCount = 0;
        LocalPlayerNumber = 0;
        HasData = false;
    }
}
