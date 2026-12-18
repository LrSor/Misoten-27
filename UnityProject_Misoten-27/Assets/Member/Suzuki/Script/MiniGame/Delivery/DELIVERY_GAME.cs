using UnityEngine;
using UnityEngine.UI;

//==================================================
// ミニゲーム「特急デリバリー」の本体
//
// バイクが故障した配達員の代わりに、Joy-Con を縦に持って上下に振り、全力ダッシュで配達する
//
// ・振るたびに点数がたまり（まっすぐ 1 点 / ブレ 0.5 点）、点数に応じてゴールに近づく
//   「ゴールまでの点数」がたまったらゴール = クリア
// ・振らなくても少しずつは進む
// ・ゴールの位置は、子の「Goal」を動かせば変えられる（Scene ビューに黄色い線が出る）
// ・スコアはゴールまでの時間で決まる（早いほど高い）
// ・ゴールしたら、ミニゲームが終わってクエストを受けた場所に戻る（MiniGameSystem がしてくれる）
//
// ・高橋さんのテンプレート（Template_MiniGame）をもとにしている
//
// ■ 通信（澤田さんの通信）
//   ・ミニゲームは Host の PC で動く。遊んでいる人の入力は SHAKE_INPUT が通信で受け取る
//   ・遊んでいる人の PC（Client）へは、ミニゲームの物の位置しか送られないので、
//     「NetworkState」という見えない物の位置と大きさに、進み具合や速さを書いて送る
//     Client はそれを読んで、配達員・距離の文字・演出を動かす
//==================================================
public class DELIVERY_GAME : MiniGame
{
    [Header("入力")]
    [SerializeField]
    private SHAKE_INPUT m_input;

    [Header("コース")]
    [Tooltip("走る配達員")]
    [SerializeField]
    private Transform m_runner;

    [Tooltip("配達員の見た目（速さで変わる）")]
    [SerializeField]
    private DELIVERY_RUNNER m_runnerVisual;

    [Tooltip("スタート地点")]
    [SerializeField]
    private Transform m_start;

    [Tooltip("ゴール地点（動かすと距離が変わる）")]
    [SerializeField]
    private Transform m_goal;

    [Header("クリア条件")]
    [Tooltip("ゴールまでに必要な点数（まっすぐ 1 回 = 1 点）")]
    [SerializeField]
    private float m_goalPoints = 50f;

    [Header("陸上選手の運動データ（対応する部品）を持っているとき")]
    [Tooltip("最適アクション（まっすぐ、かつ「ふつう」以上の速さで振る）のときに進む量を何倍にするか")]
    [SerializeField]
    private float m_armorOptimalRate = 1.6f;

    private bool m_armored;
    // クリアしたときの点数（終わるとき＝クリア扱いになってから渡す）
    //   高橋さんの MiniGame は、FinishMiniGame(true) で「クリア」になる前に SetScore すると 0 点になるため
    private int m_pendingScore;
    private float m_bonusPoints;

    [Tooltip("振らなくても 1 秒にたまる点数（0 なら振らないと進まない）")]
    [SerializeField]
    private float m_autoPointsPerSecond = 0.5f;

    [Tooltip("制限時間（秒）。0 なら制限なし。時間切れはゲームオーバー")]
    [SerializeField]
    private float m_timeLimit = 0f;

    [Tooltip("ゴールしてから終わるまでの時間（秒）")]
    [SerializeField]
    private float m_goalWaitTime = 1.2f;

    [Header("動き")]
    [Tooltip("配達員が目標の位置に追いつく速さ（大きいほどきびきび）")]
    [SerializeField]
    private float m_moveSmoothness = 5f;

    [Header("スコア（早くゴールするほど高い）")]
    // 星は高橋さんの MiniGame の「星の基準」で決まる（初期値：1000 未満 ★1 / 2000 未満 ★2 / それ以上 ★3）
    // 最高点を 3000 にして、早くゴールすれば ★3 まで届くようにしている
    [Tooltip("この秒数以内にゴールしたら最高点")]
    [SerializeField]
    private float m_bestTime = 10f;

    [Tooltip("最高点")]
    [SerializeField]
    private int m_maxScore = 3000;

    [Tooltip("最低点（どれだけ遅くてもゴールすればもらえる）")]
    [SerializeField]
    private int m_minScore = 300;

    [Tooltip("最高点の時間より 1 秒遅れるごとに減る点数")]
    [SerializeField]
    private int m_penaltyPerSecond = 120;

    [Header("カメラ")]
    [Tooltip("ミニゲームのカメラ。結果画面が終わってカメラが切れたら、配達員をスタートに戻す")]
    [SerializeField]
    private MINIGAME_CAMERA m_camera;

    [Header("演出")]
    [Tooltip("ゴールしたときに、まとめて出して強く光らせるキラキラ（空欄でもよい）")]
    [SerializeField]
    private SPARKLE_PARTICLE m_goalSparkle;

    [Tooltip("ゴールしたときに、まとめて出す星の数")]
    [SerializeField]
    private int m_goalSparkleCount = 40;

    [Header("表示")]
    [Tooltip("ゴールまでの距離を出す文字（空欄でもよい）")]
    [SerializeField]
    private Text m_distanceText;

    [Header("通信")]
    [Tooltip("速さの演出（Client で動かす）")]
    [SerializeField]
    private SHAKE_EFFECTS m_effects;

    [Tooltip("状態を Client へ送るための見えない物（SHAKE_INPUT の子に置く）")]
    [SerializeField]
    private Transform m_networkState;

    // Client で前に読んだ状態
    private bool m_viewActive;
    private bool m_viewGoal;
    private int m_viewSwings;

    private float m_points;
    private float m_progress;          // 見た目の進み具合（0～1）
    private float m_time;
    private float m_goalTimer;
    private bool m_isGoal;
    private bool m_isFinished;

    public float Progress { get { return m_progress; } }
    public float CourseLength
    {
        get
        {
            return (m_start != null && m_goal != null)
                ? Vector3.Distance(m_start.position, m_goal.position)
                : 0f;
        }
    }

    protected override void Start()
    {
        //基底クラス内処理
        base.Start();

        ResetCourse();
        SetUiActive(false);

        if (m_camera != null)
        {
            m_camera.Disabled += ResetCourse;
        }
    }

    void OnDestroy()
    {
        if (m_camera != null)
        {
            m_camera.Disabled -= ResetCourse;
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

        // ゴールしたあと、少し待ってから終わる
        if (m_isGoal)
        {
            MoveRunner(deltaTime);

            m_goalTimer += deltaTime;

            if (m_goalTimer >= m_goalWaitTime)
            {
                Finish(true);
            }

            return;
        }

        m_time += deltaTime;

        // 点数をためる（振った分 + 振らなくても進む分）
        if (m_input != null)
        {
            m_points += m_input.ConsumePoints();
        }

        // 陸上選手の運動データ：最適アクションの分だけ、さらに進む
        if (m_bonusPoints > 0f)
        {
            m_points += m_bonusPoints;
            m_bonusPoints = 0f;
        }

        m_points += m_autoPointsPerSecond * deltaTime;
        m_points = Mathf.Min(m_points, m_goalPoints);

        MoveRunner(deltaTime);

        // 速さに合わせて配達員の見た目を変える
        if (m_runnerVisual != null && m_input != null)
        {
            m_runnerVisual.SetLevel(m_input.Level);
        }

        UpdateDistanceText();

        // ゴール
        if (m_points >= m_goalPoints &&
            m_progress >= 0.995f)
        {
            m_isGoal = true;
            m_goalTimer = 0f;

            m_pendingScore = CalculateScore();

            if (m_runnerVisual != null)
            {
                m_runnerVisual.SetGoal();
            }

            if (m_goalSparkle != null)
            {
                m_goalSparkle.Burst(m_goalSparkleCount);
                m_goalSparkle.Flash(1f);
            }

            if (m_distanceText != null)
            {
                m_distanceText.text = "ゴール！";
            }

            return;
        }

        // 時間切れ
        if (m_timeLimit > 0f &&
            m_time >= m_timeLimit)
        {
            SetScore(0);
            Finish(false);
        }
    }

    public override void Activate()
    {
        // 高橋さんの MiniGame.Activate が「遊んでいるプレイヤー」を使うので、通信中は先に教えておく
        MINIGAME_ARMOR.PrepareSystem(this);

        // 先にスタートに戻す（このあとカメラが配達員の位置に合わせるため）
        ResetCourse();

        // 対応する部品（陸上選手の運動データ）を持っているか
        m_armored = MINIGAME_ARMOR.Check(this);
        m_bonusPoints = 0f;

        if (m_input != null)
        {
            m_input.Swung -= OnSwungForArmor;
            if (m_armored) m_input.Swung += OnSwungForArmor;
        }

        //基底クラス内処理(フラグやミニゲーム用オブジェクトの初期化)
        base.Activate();

        SetUiActive(true);
        UpdateDistanceText();

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(true);
        }
    }

    // 陸上選手の運動データ：最適アクション（まっすぐ＆速い）で振ったら、進む量を上乗せする
    void OnSwungForArmor(float point)
    {
        if (!m_armored || m_input == null) return;

        if (m_input.IsStraight && m_input.Level >= SHAKE_INPUT.SPEED_LEVEL.NORMAL)
        {
            m_bonusPoints += point * Mathf.Max(0f, m_armorOptimalRate - 1f);
        }
    }

    public override void Deactivate()
    {
        if (m_input != null) m_input.Swung -= OnSwungForArmor;

        //基底クラス内処理(ミニゲーム用オブジェクトの終了処理)
        base.Deactivate();

        // 配達員は結果画面のあいだゴールに立たせておく
        // （カメラが切れたときに、スタートに戻す）
        SetUiActive(false);

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(false);
        }
    }

    //==================================================
    // 通信：Host → Client
    //   NetworkState の
    //     位置   x：速さの段階（0～3） y：まっすぐさ（0～1） z：進み具合（0～1）
    //     大きさ x：振っていない（2）/ 振っている（1）
    //            y：ゴールした（2）/ まだ（1）
    //            z：振った回数（1～100 をくり返す。増えたら Client で光らせる）
    //     表示   ミニゲーム中か
    //==================================================

    void WriteNetworkState(bool isActive)
    {
        if (m_networkState == null) return;

        int level = m_input != null ? (int)m_input.Level : 0;
        float straight = m_input != null ? m_input.Straightness : 1f;
        bool idle = m_input == null || m_input.IsIdle;
        int swings = m_input != null ? m_input.SwingCount % 100 : 0;

        m_networkState.localPosition = new Vector3(level, straight, m_progress);
        m_networkState.localScale = new Vector3(idle ? 2f : 1f, m_isGoal ? 2f : 1f, swings + 1f);
        m_networkState.localRotation = Quaternion.identity;

        if (m_networkState.gameObject.activeSelf != isActive)
        {
            m_networkState.gameObject.SetActive(isActive);
        }
    }

    // 通信中の Client：届いた状態で見た目を動かす（ミニゲームの中身は Host で動いている）
    void LateUpdate()
    {
        if (!IsNetworkControlled || IsNetworkAuthority || m_networkState == null)
        {
            return;
        }

        bool isActive = m_networkState.gameObject.activeSelf;

        if (isActive != m_viewActive)
        {
            m_viewActive = isActive;

            if (isActive)
            {
                ResetCourse();
                m_viewGoal = false;
                m_viewSwings = 0;
            }

            SetUiActive(isActive);

            if (m_effects != null) m_effects.SetViewActive(isActive);
        }

        if (!isActive)
        {
            return;
        }

        Vector3 state = m_networkState.localPosition;
        Vector3 flags = m_networkState.localScale;

        int level = Mathf.Clamp(Mathf.RoundToInt(state.x), 0, 3);
        float straight = Mathf.Clamp01(state.y);
        bool idle = flags.x > 1.5f;
        bool goal = flags.y > 1.5f;
        int swings = Mathf.RoundToInt(flags.z) - 1;

        // 配達員：届いた進み具合へなめらかに追いつく
        m_progress = Mathf.Lerp(m_progress, Mathf.Clamp01(state.z), 1f - Mathf.Exp(-Time.deltaTime * 12f));

        if (m_runner != null && m_start != null && m_goal != null)
        {
            m_runner.position = Vector3.Lerp(m_start.position, m_goal.position, m_progress);
        }

        if (m_runnerVisual != null && !goal)
        {
            m_runnerVisual.SetLevel((SHAKE_INPUT.SPEED_LEVEL)level);
        }

        // 演出
        if (m_effects != null)
        {
            m_effects.ApplyState(level, straight, idle);

            if (swings != m_viewSwings && swings >= 0)
            {
                m_viewSwings = swings;

                if (!idle) m_effects.FlashSwing();
            }
        }

        // ゴールした瞬間
        if (goal && !m_viewGoal)
        {
            m_viewGoal = true;

            if (m_runnerVisual != null) m_runnerVisual.SetGoal();

            if (m_goalSparkle != null)
            {
                m_goalSparkle.Burst(m_goalSparkleCount);
                m_goalSparkle.Flash(1f);
            }
        }

        if (goal)
        {
            if (m_distanceText != null) m_distanceText.text = "ゴール！";
        }
        else
        {
            UpdateDistanceText();
        }
    }

    void ResetCourse()
    {
        m_points = 0f;
        m_progress = 0f;
        m_time = 0f;
        m_goalTimer = 0f;
        m_isGoal = false;
        m_isFinished = false;

        if (m_runner != null && m_start != null && m_goal != null)
        {
            m_runner.position = m_start.position;

            Vector3 direction = m_goal.position - m_start.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.0001f)
            {
                m_runner.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
        }

        if (m_runnerVisual != null)
        {
            m_runnerVisual.ResetVisual();
        }
    }

    // 点数に合わせて配達員を進める（なめらかに追いつく）
    void MoveRunner(float deltaTime)
    {
        if (m_runner == null || m_start == null || m_goal == null)
        {
            m_progress = m_points / Mathf.Max(0.01f, m_goalPoints);
            return;
        }

        float target = m_points / Mathf.Max(0.01f, m_goalPoints);

        m_progress = Mathf.Lerp(m_progress, target, 1f - Mathf.Exp(-deltaTime * m_moveSmoothness));

        if (target - m_progress < 0.002f)
        {
            m_progress = target;
        }

        m_runner.position = Vector3.Lerp(m_start.position, m_goal.position, m_progress);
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
        FinishMiniGame(isClear);

        // クリア扱いになったので、点数を渡す
        if (isClear) SetScore(m_pendingScore);
    }

    void UpdateDistanceText()
    {
        if (m_distanceText == null)
        {
            return;
        }

        float rest = CourseLength * (1f - m_progress);
        m_distanceText.text = "ゴールまで " + Mathf.CeilToInt(rest) + " m";
    }

    void SetUiActive(bool isActive)
    {
        if (m_distanceText != null)
        {
            m_distanceText.gameObject.SetActive(isActive);
        }
    }

    void OnValidate()
    {
        m_goalPoints = Mathf.Max(1f, m_goalPoints);
        m_autoPointsPerSecond = Mathf.Max(0f, m_autoPointsPerSecond);
        m_timeLimit = Mathf.Max(0f, m_timeLimit);
        m_minScore = Mathf.Max(0, m_minScore);
        m_maxScore = Mathf.Max(m_minScore, m_maxScore);
    }

    // Scene ビューにコースを表示する
    void OnDrawGizmos()
    {
        if (m_start == null || m_goal == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(m_start.position, m_goal.position);
        Gizmos.DrawWireSphere(m_start.position, 0.5f);
        Gizmos.DrawWireSphere(m_goal.position, 1f);
    }
}
