using UnityEngine;
using UnityEngine.UI;

//==================================================
// ミニゲーム「落書きクリーンアップ」の本体
//
// スプレーで落書きされた壁を、大きなモップで振りまくってきれいにする
// Joy-Con を縦に持って、向きは問わず振りまくる
//
// ・振るたびに 1 点たまる（向き・まっすぐさは問わない）
// ・汚れは 5 段階。決まった回数振るごとに、1 段階ずつ汚れが落ちる（GRAFFITI_WALL）
//   全部落ちたらクリア
// ・段階ごとにカメラのズームが変わる
// ・振っている間は、画面の下からモップがニョキニョキ出てくる（GRAFFITI_MOP）
// ・速く振るほど集中線＆キラキラ（SHAKE_EFFECTS）
// ・スコアはきれいにするまでの時間で決まる（早いほど高い）
//
// ・高橋さんのテンプレート（Template_MiniGame）をもとにしている
//==================================================
public class GRAFFITI_GAME : MiniGame
{
    [Header("入力")]
    [SerializeField]
    private SHAKE_INPUT m_input;

    [Header("見た目")]
    [Tooltip("落書きされた壁")]
    [SerializeField]
    private GRAFFITI_WALL m_wall;

    [Tooltip("ミニゲームのカメラ（段階ごとにズームを変える）")]
    [SerializeField]
    private MINIGAME_CAMERA m_camera;

    [Header("クリア条件")]
    [Tooltip("汚れの段階の数")]
    [SerializeField]
    private int m_stageCount = 4;

    [Tooltip("1 段階汚れを落とすのに必要な回数")]
    [SerializeField]
    private int m_swingsPerStage = 12;

    [Header("カーリング選手の運動データ（対応する部品）を持っているとき")]
    [Tooltip("1 段階汚れを落とすのに必要な回数を何倍にするか（掃除完了までに必要な振る回数が減る）")]
    [SerializeField]
    private float m_armorSwingsRate = 0.65f;

    private bool m_armored;

    int SwingsPerStage
    {
        get { return Mathf.Max(1, m_armored ? Mathf.RoundToInt(m_swingsPerStage * m_armorSwingsRate) : m_swingsPerStage); }
    }

    [Tooltip("制限時間（秒）。0 なら制限なし。時間切れはゲームオーバー")]
    [SerializeField]
    private float m_timeLimit = 0f;

    [Tooltip("きれいになってから終わるまでの時間（秒）")]
    [SerializeField]
    private float m_finishWaitTime = 1.5f;

    [Header("カメラ")]
    [Tooltip("汚れの段階ごとの画角（小さいほどズーム）。左から、汚れが一番ひどいとき → きれいになったとき")]
    [SerializeField]
    private float[] m_fovByStage = { 60f, 55f, 50f, 45f, 60f };

    [Tooltip("1 段階落ちたときのカメラのゆれ（m）")]
    [SerializeField]
    private float m_stageImpulse = 0.08f;

    [Header("演出")]
    [Tooltip("汚れが 1 段階落ちたときに、まとめて出して強く光らせるキラキラ（空欄でもよい）")]
    [SerializeField]
    private SPARKLE_PARTICLE m_goalSparkle;

    [Tooltip("1 段階落ちたときに、まとめて出す星の数（全部きれいになったときは 2 倍）")]
    [SerializeField]
    private int m_goalSparkleCount = 25;

    [Header("スコア（早くきれいにするほど高い）")]
    [Tooltip("この秒数以内にきれいにしたら最高点")]
    [SerializeField]
    private float m_bestTime = 10f;

    [Tooltip("最高点")]
    [SerializeField]
    private int m_maxScore = 3000;

    [Tooltip("最低点（どれだけ遅くてもきれいにすれば、もらえる）")]
    [SerializeField]
    private int m_minScore = 300;

    [Tooltip("最高点の時間より 1 秒遅れるごとに減る点数")]
    [SerializeField]
    private int m_penaltyPerSecond = 120;

    [Header("表示")]
    [Tooltip("きれい度を出す文字（空欄でもよい）")]
    [SerializeField]
    private Text m_cleanText;

    [Header("通信（澤田さんの通信）")]
    [Tooltip("速さの演出（Client で動かす）")]
    [SerializeField]
    private SHAKE_EFFECTS m_effects;

    [Tooltip("モップ（Client で動かす）")]
    [SerializeField]
    private GRAFFITI_MOP m_mop;

    [Tooltip("効果音")]
    [SerializeField]
    private GRAFFITI_SOUND m_sound;

    [Tooltip("きれいになったときの演出（光の帯・紙ふぶき・文字がはねる）")]
    [SerializeField]
    private GRAFFITI_FX m_fx;

    private int m_soundSwings;

    // この PC で音を聞かせるか（通信中は、自分のプレイヤーが遊んでいるときだけ）
    bool CanHear
    {
        get { return !IsNetworkControlled || MINIGAME_RUMBLE.IsLocalPlayer(this); }
    }

    [Tooltip("状態を Client へ送るための見えない物（SHAKE_INPUT の子）")]
    [SerializeField]
    private Transform m_networkState;

    // 送る数字：点数, 段階, 速さの段階, まっすぐさ, 振っていない, 振った回数 ／ きれいになった
    private readonly float[] m_net = new float[12];
    private bool m_viewActive;
    // クリアしたときの点数（終わるとき＝クリア扱いになってから渡す）
    //   高橋さんの MiniGame は、FinishMiniGame(true) で「クリア」になる前に SetScore すると 0 点になるため
    private int m_pendingScore;
    private int m_viewSwings;
    private bool m_viewCleared;

    private float m_points;
    private int m_stage;           // 落とした段階の数（0 ～ m_stageCount）
    private float m_time;
    private float m_finishTimer;
    private bool m_isCleared;
    private bool m_isFinished;

    int GoalPoints
    {
        get { return Mathf.Max(1, m_stageCount) * SwingsPerStage; }
    }

    protected override void Start()
    {
        //基底クラス内処理
        base.Start();

        ResetGame();
        SetUiActive(false);
    }

    protected override void UpdateMiniGame()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの実行)
        base.UpdateMiniGame();

        UpdateGame();

        // 効果音（振った・速く振っている）
        if (m_sound != null && m_input != null)
        {
            if (m_input.SwingCount != m_soundSwings)
            {
                m_soundSwings = m_input.SwingCount;
                if (!m_isCleared) m_sound.PlaySwing();
            }

            m_sound.UpdateLevel((int)m_input.Level, m_isCleared || m_input.IsIdle);
        }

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

        // きれいになったあと、少し待ってから終わる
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

        // 振った回数をためる
        if (m_input != null)
        {
            m_points += m_input.ConsumePoints();
        }

        m_points = Mathf.Min(m_points, GoalPoints);

        // 決まった回数ごとに 1 段階きれいにする
        int stage = Mathf.Min(m_stageCount, Mathf.FloorToInt(m_points / SwingsPerStage));

        if (stage != m_stage)
        {
            m_stage = stage;
            OnStageChanged();
        }

        UpdateCleanText();

        // 全部きれいになった
        if (m_stage >= m_stageCount)
        {
            m_isCleared = true;
            m_finishTimer = 0f;

            //ゲームクリア：スコアを渡す
            m_pendingScore = CalculateScore();

            if (m_cleanText != null)
            {
                m_cleanText.text = "ピカピカ！";
            }

            if (m_fx != null) m_fx.Shine(m_cleanText != null ? m_cleanText.transform : null);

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

        // 対応する部品（カーリング選手の運動データ）を持っているか
        m_armored = MINIGAME_ARMOR.Check(this);

        ResetGame();

        //基底クラス内処理(フラグやミニゲーム用オブジェクトの初期化)
        base.Activate();

        // カメラは SHAKE_EFFECTS で最初の状態に戻るので、そのあとで最初の段階のズームにする
        ApplyZoom();

        SetUiActive(true);
        UpdateCleanText();

        m_soundSwings = m_input != null ? m_input.SwingCount : 0;
        if (m_sound != null) m_sound.Begin(CanHear);

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(true);
        }
    }

    public override void Deactivate()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの終了処理)
        base.Deactivate();

        // 壁は結果画面のあいだ、きれいなまま見せておき、次に遊ぶときに戻す
        SetUiActive(false);

        if (m_sound != null) m_sound.End();

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(false);
        }
    }

    //==================================================
    // 通信：Host が状態を書く → Client が読んで見た目を動かす
    //==================================================

    void WriteNetworkState(bool isActive)
    {
        m_net[0] = m_points;
        m_net[1] = m_stage;
        m_net[2] = m_input != null ? (int)m_input.Level : 0;
        m_net[3] = m_input != null ? m_input.Straightness : 1f;
        m_net[4] = MINIGAME_NET_STATE.Bool(m_input == null || m_input.IsIdle);
        m_net[5] = m_input != null ? m_input.SwingCount % 1000 : 0;
        m_net[6] = MINIGAME_NET_STATE.Bool(m_isCleared);
        m_net[7] = MINIGAME_NET_STATE.Bool(m_armored);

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
                ApplyZoom();
                m_viewSwings = 0;
                m_viewCleared = false;
            }

            SetUiActive(isActive);

            if (m_effects != null) m_effects.SetViewActive(isActive);
            if (m_mop != null) m_mop.SetViewActive(isActive);

            if (m_sound != null)
            {
                if (isActive) m_sound.Begin(CanHear);
                else m_sound.End();
            }
        }

        if (!isActive)
        {
            return;
        }

        m_points = m_net[0];
        int stage = Mathf.RoundToInt(m_net[1]);
        int level = Mathf.Clamp(Mathf.RoundToInt(m_net[2]), 0, 3);
        bool idle = MINIGAME_NET_STATE.ToBool(m_net[4]);
        int swings = Mathf.RoundToInt(m_net[5]);
        bool cleared = MINIGAME_NET_STATE.ToBool(m_net[6]);
        m_armored = MINIGAME_NET_STATE.ToBool(m_net[7]);

        // 汚れが 1 段階落ちた（壁・ズーム・キラキラ）
        if (stage != m_stage)
        {
            m_stage = stage;
            OnStageChanged();
        }

        // 振った回数が増えた → モップをゴシゴシ
        if (swings != m_viewSwings)
        {
            m_viewSwings = swings;

            if (m_mop != null) m_mop.Swing();
            if (m_sound != null && !cleared) m_sound.PlaySwing();
        }

        if (m_effects != null)
        {
            m_effects.ApplyState(level, m_net[3], idle);
        }

        if (m_sound != null) m_sound.UpdateLevel(level, idle || cleared);

        if (cleared)
        {
            if (!m_viewCleared && m_cleanText != null)
            {
                m_cleanText.text = "ピカピカ！";
            }

            if (!m_viewCleared && m_fx != null)
            {
                m_fx.Shine(m_cleanText != null ? m_cleanText.transform : null);
            }

            m_viewCleared = true;
        }
        else
        {
            UpdateCleanText();
        }
    }

    void OnStageChanged()
    {
        // 効果音：汚れが 1 段階落ちた／全部きれいになった
        if (m_sound != null)
        {
            if (m_stage >= m_stageCount) m_sound.PlayShine();
            else if (m_stage > 0) m_sound.PlaySplash();
        }

        if (m_wall != null)
        {
            m_wall.SetCleanRate((float)m_stage / Mathf.Max(1, m_stageCount));
        }

        ApplyZoom();

        if (m_camera != null)
        {
            m_camera.Impulse(m_stageImpulse);
        }

        if (m_goalSparkle != null)
        {
            bool isClean = m_stage >= m_stageCount;
            m_goalSparkle.Burst(isClean ? m_goalSparkleCount * 2 : m_goalSparkleCount);
            m_goalSparkle.Flash(1f);
        }
    }

    void ApplyZoom()
    {
        if (m_camera == null || m_fovByStage == null || m_fovByStage.Length == 0)
        {
            return;
        }

        m_camera.ZoomFov = m_fovByStage[Mathf.Clamp(m_stage, 0, m_fovByStage.Length - 1)];
    }

    void ResetGame()
    {
        m_points = 0f;
        m_stage = 0;
        m_time = 0f;
        m_finishTimer = 0f;
        m_isCleared = false;
        m_isFinished = false;

        if (m_wall != null)
        {
            m_wall.ResetWall();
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

    void UpdateCleanText()
    {
        if (m_cleanText == null)
        {
            return;
        }

        int percent = Mathf.FloorToInt(100f * m_points / GoalPoints);
        m_cleanText.text = "きれい度 " + percent + "%　（汚れ " + (m_stageCount - m_stage) + " / " + m_stageCount + "）";
    }

    void SetUiActive(bool isActive)
    {
        if (m_cleanText != null)
        {
            m_cleanText.gameObject.SetActive(isActive);
        }
    }

    void OnValidate()
    {
        m_stageCount = Mathf.Max(1, m_stageCount);
        m_swingsPerStage = Mathf.Max(1, m_swingsPerStage);
        m_timeLimit = Mathf.Max(0f, m_timeLimit);
        m_minScore = Mathf.Max(0, m_minScore);
        m_maxScore = Mathf.Max(m_minScore, m_maxScore);
    }
}
