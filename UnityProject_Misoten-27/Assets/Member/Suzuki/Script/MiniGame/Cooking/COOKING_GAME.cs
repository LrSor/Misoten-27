using UnityEngine;
using UnityEngine.UI;

//==================================================
// ミニゲーム「神速クッキング」の本体
//
// 厨房で食材カットのお手伝い。Joy-Con を包丁のように持って上下に振り、食材を切る
//
// ・振るたびに点数がたまり（まっすぐ 1 点 / ブレ 0.5 点）、そのぶん食材が短くなる
//   「切り終わるまでの点数」がたまったら、切り終わり = クリア
// ・まな板の上の食材の長さで、あとどれくらいで終わるかがわかる（COOKING_BOARD）
// ・振る速さに応じて集中線＆カメラズーム（SHAKE_EFFECTS）
// ・スコアは切り終わるまでの時間で決まる（早いほど高い）
//
// ・高橋さんのテンプレート（Template_MiniGame）をもとにしている
//==================================================
public class COOKING_GAME : MiniGame
{
    [Header("入力")]
    [SerializeField]
    private SHAKE_INPUT m_input;

    [Header("まな板")]
    [Tooltip("食材・包丁・切れ端の見た目")]
    [SerializeField]
    private COOKING_BOARD m_board;

    [Header("クリア条件")]
    [Tooltip("切り終わるまでに必要な点数（まっすぐ 1 回 = 1 点）")]
    [SerializeField]
    private float m_goalPoints = 50f;

    [Tooltip("制限時間（秒）。0 なら制限なし。時間切れはゲームオーバー")]
    [SerializeField]
    private float m_timeLimit = 0f;

    [Tooltip("切り終わってから終わるまでの時間（秒）")]
    [SerializeField]
    private float m_finishWaitTime = 1.2f;

    [Header("スコア（早く切り終わるほど高い）")]
    [Tooltip("この秒数以内に切り終わったら最高点")]
    [SerializeField]
    private float m_bestTime = 10f;

    [Tooltip("最高点")]
    [SerializeField]
    private int m_maxScore = 3000;

    [Tooltip("最低点（どれだけ遅くても切り終われば、もらえる）")]
    [SerializeField]
    private int m_minScore = 300;

    [Tooltip("最高点の時間より 1 秒遅れるごとに減る点数")]
    [SerializeField]
    private int m_penaltyPerSecond = 120;

    [Header("武士の運動データ（対応する部品）を持っているとき")]
    [Tooltip("Joy-Con の角度補正：「まっすぐ」とみなす境目を何倍にするか（小さいほど、多少斜めでもまっすぐ扱い）")]
    [SerializeField]
    private float m_armorStraightRate = 0.5f;

    [Tooltip("速度制限の緩和：連続で振ったときに数える最短の間隔を何倍にするか（小さいほど、速く振っても全部数える）")]
    [SerializeField]
    private float m_armorIntervalRate = 0.6f;

    [Header("表示")]
    [Tooltip("あと何回で終わるかを出す文字（空欄でもよい）")]
    [SerializeField]
    private Text m_restText;

    [Header("通信（澤田さんの通信）")]
    [Tooltip("速さの演出（Client で動かす）")]
    [SerializeField]
    private SHAKE_EFFECTS m_effects;

    [Tooltip("状態を Client へ送るための見えない物（SHAKE_INPUT の子）")]
    [SerializeField]
    private Transform m_networkState;

    // 送る数字：点数, 速さの段階, まっすぐさ, 振っていない, 振った回数, 切り終わった ／ 最後の振りがまっすぐ
    private readonly float[] m_net = new float[12];
    private bool m_viewActive;
    // クリアしたときの点数（終わるとき＝クリア扱いになってから渡す）
    //   高橋さんの MiniGame は、FinishMiniGame(true) で「クリア」になる前に SetScore すると 0 点になるため
    private int m_pendingScore;
    private int m_viewSwings;
    private bool m_viewCleared;

    private float m_points;
    private float m_time;
    private float m_finishTimer;
    private bool m_isCleared;
    private bool m_isFinished;

    protected override void Start()
    {
        //基底クラス内処理
        base.Start();

        if (m_input != null)
        {
            m_input.Swung += OnSwung;
        }

        ResetGame();
        SetUiActive(false);
    }

    void OnDestroy()
    {
        if (m_input != null)
        {
            m_input.Swung -= OnSwung;
        }
    }

    protected override void UpdateMiniGame()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの実行)
        base.UpdateMiniGame();

        UpdateGame();

        // 通信中の Host：状態を Client へ送る
        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(true);
        }
    }

    void UpdateGame()
    {
        if (m_isFinished)
        {
            return;
        }

        float deltaTime = Time.deltaTime;

        // 切り終わったあと、少し待ってから終わる
        if (m_isCleared)
        {
            m_finishTimer += deltaTime;

            if (m_finishTimer >= m_finishWaitTime)
            {
                Finish(true);
            }

            return;
        }

        m_time += deltaTime;

        // 振った分の点数をためる
        if (m_input != null)
        {
            m_points += m_input.ConsumePoints();
        }

        m_points = Mathf.Min(m_points, m_goalPoints);

        if (m_board != null)
        {
            m_board.SetRest(1f - m_points / m_goalPoints);
        }

        UpdateRestText();

        // 切り終わり
        if (m_points >= m_goalPoints)
        {
            m_isCleared = true;
            m_finishTimer = 0f;

            //ゲームクリア：スコアを渡す
            m_pendingScore = CalculateScore();

            if (m_restText != null)
            {
                m_restText.text = "完成！";
            }

            return;
        }

        // 時間切れ（ゲーム失敗なのでスコアは渡さない）
        if (m_timeLimit > 0f &&
            m_time >= m_timeLimit)
        {
            Finish(false);
        }
    }

    public override void Activate()
    {
        // 高橋さんの MiniGame.Activate が「遊んでいるプレイヤー」を使うので、通信中は先に教えておく
        MINIGAME_ARMOR.PrepareSystem(this);

        // 対応する部品（武士の運動データ）を持っているか → 角度補正・速度制限の緩和
        bool armored = MINIGAME_ARMOR.Check(this);

        if (m_input != null)
        {
            m_input.SetAssist(armored ? m_armorStraightRate : 1f, armored ? m_armorIntervalRate : 1f);
        }

        ResetGame();

        //基底クラス内処理(フラグやミニゲーム用オブジェクトの初期化)
        base.Activate();

        SetUiActive(true);
        UpdateRestText();

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(true);
        }
    }

    public override void Deactivate()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの終了処理)
        base.Deactivate();

        // 食材は結果画面のあいだ切り終わったまま見せておき、次に遊ぶときに戻す
        SetUiActive(false);

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(false);
        }
    }

    //==================================================
    // 通信：Host が状態を書く → Client が読んで見た目を動かす
    // （Client ではミニゲームの中身は動かず、届いた数字で見た目だけ動かす）
    //==================================================

    void WriteNetworkState(bool isActive)
    {
        m_net[0] = m_points;
        m_net[1] = m_input != null ? (int)m_input.Level : 0;
        m_net[2] = m_input != null ? m_input.Straightness : 1f;
        m_net[3] = MINIGAME_NET_STATE.Bool(m_input == null || m_input.IsIdle);
        m_net[4] = m_input != null ? m_input.SwingCount % 1000 : 0;
        m_net[5] = MINIGAME_NET_STATE.Bool(m_isCleared);
        m_net[6] = MINIGAME_NET_STATE.Bool(m_input == null || m_input.IsStraight);

        MINIGAME_NET_STATE.Write(m_networkState, isActive, m_net);
    }

    void LateUpdate()
    {
        if (!IsNetworkControlled || IsNetworkAuthority || m_networkState == null)
        {
            return;
        }

        bool isActive = MINIGAME_NET_STATE.Read(m_networkState, m_net);

        if (isActive != m_viewActive)
        {
            m_viewActive = isActive;

            if (isActive)
            {
                ResetGame();
                m_viewSwings = 0;
                m_viewCleared = false;
            }

            SetUiActive(isActive);

            if (m_effects != null) m_effects.SetViewActive(isActive);
        }

        if (!isActive)
        {
            return;
        }

        m_points = m_net[0];
        int level = Mathf.Clamp(Mathf.RoundToInt(m_net[1]), 0, 3);
        bool idle = MINIGAME_NET_STATE.ToBool(m_net[3]);
        int swings = Mathf.RoundToInt(m_net[4]);
        bool cleared = MINIGAME_NET_STATE.ToBool(m_net[5]);
        bool straight = MINIGAME_NET_STATE.ToBool(m_net[6]);

        if (m_board != null)
        {
            m_board.SetRest(1f - m_points / m_goalPoints);
        }

        // 振った回数が増えた → 包丁を下ろす
        if (swings != m_viewSwings)
        {
            m_viewSwings = swings;

            if (m_board != null && !m_viewCleared)
            {
                m_board.Chop(1f, straight);
            }
        }

        if (m_effects != null)
        {
            m_effects.ApplyState(level, m_net[2], idle);
        }

        if (cleared)
        {
            if (!m_viewCleared && m_restText != null)
            {
                m_restText.text = "完成！";
            }

            m_viewCleared = true;
        }
        else
        {
            UpdateRestText();
        }
    }

    // 1 回振った（包丁を下ろして、切れ端を出す）
    void OnSwung(float point)
    {
        if (m_isCleared || m_isFinished || m_board == null)
        {
            return;
        }

        m_board.Chop(point, m_input != null && m_input.IsStraight);
    }

    void ResetGame()
    {
        m_points = 0f;
        m_time = 0f;
        m_finishTimer = 0f;
        m_isCleared = false;
        m_isFinished = false;

        if (m_board != null)
        {
            m_board.ResetBoard();
        }
    }

    int CalculateScore()
    {
        float late = Mathf.Max(0f, m_time - m_bestTime);
        int score = m_maxScore - Mathf.RoundToInt(late * m_penaltyPerSecond);

        return Mathf.Clamp(score, m_minScore, m_maxScore);
    }

    void Finish(bool isClear)
    {
        if (m_isFinished)
        {
            return;
        }

        m_isFinished = true;

        //ミニゲーム終了フラグ（クリアなら true、失敗なら false）
        FinishMiniGame(isClear);

        // クリア扱いになったので、点数を渡す
        if (isClear) SetScore(m_pendingScore);
    }

    void UpdateRestText()
    {
        if (m_restText == null)
        {
            return;
        }

        int rest = Mathf.CeilToInt(m_goalPoints - m_points);
        m_restText.text = "あと " + rest + " カット";
    }

    void SetUiActive(bool isActive)
    {
        if (m_restText != null)
        {
            m_restText.gameObject.SetActive(isActive);
        }
    }

    void OnValidate()
    {
        m_goalPoints = Mathf.Max(1f, m_goalPoints);
        m_timeLimit = Mathf.Max(0f, m_timeLimit);
        m_minScore = Mathf.Max(0, m_minScore);
        m_maxScore = Mathf.Max(m_minScore, m_maxScore);
    }
}
