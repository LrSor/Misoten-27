using UnityEngine;
using UnityEngine.UI;

//==================================================
// ミニゲーム「突風バルーンキャッチ」の本体
//
// 子どもの風船が飛ばされた！ Joy-Con を縦に持ち、ZL を押しながら水平に円を描くように回し（縄をブンブン）、
// 風船が真ん中に来たら ZL を離して、縦に振り下ろして縄を投げ、キャッチする
//
// ・ZL を押している間（回している間）は、振り下ろしを見ない（回す動きで勝手に投げないように）
// ・ZL を離してから少しの間だけ、振り下ろしを受け付ける。その間に振り下ろすと投げる
//
// ・制限時間内に、風船が真ん中を通るチャンスは 3 回（BALLOON_FLIGHT の「流れ方」で調整）
// ・風船が見えたら、カメラが少しズーム
// ・一定の速さ以上で回していないと、縄がへたってキャッチできない
// ・縄はいつも真ん中へまっすぐ飛ぶ。縄が届いた瞬間に、風船が真ん中の判定エリアにいればキャッチ（クリア）
//   （縄が飛んでいる間も風船は動くので、少し先を読んで投げる必要がある）
//   キャッチできたら、ズーム＆集中線。はずれたときは特に何もない（また回して投げられる）
// ・スタートと同時にアクション指示。回していない・遅いときは点滅
// ・時間切れ、または 3 回とも逃したらゲームオーバー（スコアは渡さない）
// ・スコア：何回目のチャンスでキャッチしたか（1 回目が最高）
//
// ・高橋さんのテンプレート（Template_MiniGame）をもとにしている
//==================================================
public class BALLOON_GAME : MiniGame
{
    enum STATE
    {
        PLAY,
        CATCH,
        FAILED,
        DONE,
    }

    [Header("入力と見た目")]
    [Tooltip("回す・ボタン・振り下ろしの入力（「ボタンを使う」「振り下ろしを調べる」をオン、ボタンは ZL にしておく）")]
    [SerializeField]
    private ROTATE_INPUT m_input;

    [SerializeField]
    private BALLOON_FLIGHT m_flight;

    [SerializeField]
    private BALLOON_LASSO m_lasso;

    [SerializeField]
    private MINIGAME_CAMERA m_camera;

    [Tooltip("キャッチしたときの集中線（空欄でもよい）")]
    [SerializeField]
    private SPEED_LINES m_speedLines;

    [Header("ルール")]
    [Tooltip("制限時間（秒）")]
    [SerializeField]
    private float m_timeLimit = 40f;

    [Tooltip("真ん中の判定エリアの半分の幅（m）。縄が届いた瞬間に、風船がこの中にいればキャッチ")]
    [SerializeField]
    private float m_zoneHalfWidth = 0.9f;

    [Header("カウボーイの運動データ（対応する部品）を持っているとき")]
    [Tooltip("真ん中のキャッチ判定の幅を何倍にするか")]
    [SerializeField]
    private float m_armorZoneRate = 1.6f;

    [Tooltip("風船がエリアに入っている間、目印がドクドク大きくなる量")]
    [SerializeField]
    private float m_armorMarkerPulse = 0.35f;

    [Tooltip("風船がエリアに入っている間の集中線の強さ（0～1）")]
    [SerializeField, Range(0f, 1f)]
    private float m_armorSpeedLines = 0.4f;

    private bool m_armored;
    // クリアしたときの点数（終わるとき＝クリア扱いになってから渡す）
    //   高橋さんの MiniGame は、FinishMiniGame(true) で「クリア」になる前に SetScore すると 0 点になるため
    private int m_pendingScore;
    private bool m_wasInZone;
    private Vector3[] m_markerScales;

    float ZoneHalfWidth
    {
        get { return m_armored ? m_zoneHalfWidth * m_armorZoneRate : m_zoneHalfWidth; }
    }

    [Tooltip("1 秒にこの回転数以上で回していないと、縄がへたってキャッチできない")]
    [SerializeField]
    private float m_needRate = 1.0f;

    [Tooltip("ZL を離す直前、この秒数以内にしっかり回していればよい（離すときに回転がゆるむため）")]
    [SerializeField]
    private float m_spinGrace = 0.6f;

    [Tooltip("ZL を離してから、この秒数のあいだに振り下ろすと投げる")]
    [SerializeField]
    private float m_throwWindow = 1.0f;

    [Tooltip("投げた瞬間の振動の強さ（0 で振動しない）")]
    [Range(0f, 1f)]
    [SerializeField]
    private float m_throwRumble = 0.7f;

    [Tooltip("投げた瞬間の振動の長さ（秒）")]
    [SerializeField]
    private float m_throwRumbleTime = 0.15f;

    [Tooltip("キャッチしてから終わるまでの時間（秒）")]
    [SerializeField]
    private float m_catchWaitTime = 2f;

    [Header("判定エリアの目印（空欄でもよい）")]
    [Tooltip("左右の目印。判定エリアの幅に合わせて自動で動かす")]
    [SerializeField]
    private Transform[] m_zoneMarkers;

    [Header("カメラ")]
    [SerializeField]
    private float m_normalFov = 60f;

    [Tooltip("風船が見えているときの画角（少しズーム）")]
    [SerializeField]
    private float m_balloonFov = 50f;

    [Tooltip("キャッチしたときの画角（ズーム）")]
    [SerializeField]
    private float m_catchFov = 38f;

    [Tooltip("風船がこの X より内側に来たら「見えた」とする")]
    [SerializeField]
    private float m_visibleX = 8f;

    [Header("スコア")]
    [Tooltip("何回目のチャンスでキャッチしたかの点数（1 回目、2 回目、3 回目…）")]
    [SerializeField]
    private int[] m_chanceScores = { 3000, 2100, 1350 };

    [Header("表示（空欄でもよい）")]
    [Tooltip("残り時間と何回目か")]
    [SerializeField]
    private Text m_infoText;

    [Tooltip("アクション指示")]
    [SerializeField]
    private Text m_promptText;

    [Tooltip("真ん中に大きく出す文字（キャッチ！など）")]
    [SerializeField]
    private Text m_centerText;

    [Tooltip("アクション指示の点滅の速さ")]
    [SerializeField]
    private float m_blinkSpeed = 4f;

    private STATE m_state = STATE.DONE;
    private float m_timeLeft;
    private float m_stateTimer;
    private float m_lastEnoughTime = -999f;
    private float m_centerTextTimer;
    private float m_speedLinesTimer;
    private float m_throwWindowTimer;     // ZL を離したあと、振り下ろしを受け付ける残り時間
    private float m_releasedSpeed;        // ZL を離したときの回す速さ（縄の見た目用）

    // 通信用：Host で数える（増えたら Client で演出する）
    private int m_throwCount;
    private int m_notEnoughCount;
    private float m_spinSpeed;
    private bool m_spinEnough;

    [Header("通信（澤田さんの通信）")]
    [Tooltip("状態を Client へ送るための見えない物（ROTATE_INPUT の子）")]
    [SerializeField]
    private Transform m_networkState;

    private readonly float[] m_net = new float[24];
    private bool m_viewActive;
    private int m_viewState = -1;
    private int m_viewThrowCount;
    private int m_viewNotEnoughCount;
    private bool m_viewCaught;
    private bool m_viewHeld;
    private bool m_viewEnough;
    private readonly MINIGAME_RUMBLE m_viewRumble = new MINIGAME_RUMBLE();

    public override float NetworkRemainingSeconds { get { return Mathf.Max(0f, m_timeLeft); } }

    protected override void Start()
    {
        //基底クラス内処理
        base.Start();

        PlaceZoneMarkers();
        SetUiActive(false);
    }

    public override void Activate()
    {
        // 高橋さんの MiniGame.Activate が「遊んでいるプレイヤー」を使うので、通信中は先に教えておく
        MINIGAME_ARMOR.PrepareSystem(this);

        //基底クラス内処理(フラグやミニゲーム用オブジェクトの初期化)
        base.Activate();

        // 対応する部品（カウボーイの運動データ）を持っているか
        m_armored = MINIGAME_ARMOR.Check(this);
        m_wasInZone = false;

        m_state = STATE.PLAY;
        m_timeLeft = m_timeLimit;
        m_lastEnoughTime = -999f;
        m_throwWindowTimer = 0f;
        m_stars = null;
        m_speedLinesTimer = 0f;

        if (m_flight != null)
        {
            m_flight.StartFlights();
        }

        if (m_lasso != null)
        {
            m_lasso.ResetLasso();
        }

        if (m_camera != null)
        {
            m_camera.ResetView();
            m_camera.ZoomFov = m_normalFov;
        }

        if (m_speedLines != null)
        {
            m_speedLines.Intensity = 0f;
        }

        PlaceZoneMarkers();
        SetUiActive(true);

        m_throwCount = 0;
        m_notEnoughCount = 0;
        m_spinSpeed = 0f;
        m_spinEnough = false;

        // 通信中の Host：状態を Client へ送る
        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(true);
        }
    }

    public override void Deactivate()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの終了処理)
        base.Deactivate();

        SetUiActive(false);

        if (m_flight != null)
        {
            m_flight.Stop();
        }

        if (m_camera != null)
        {
            m_camera.ZoomFov = 0f;
            m_camera.Shake = 0f;
        }

        if (m_speedLines != null)
        {
            m_speedLines.Intensity = 0f;
        }

        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(false);
        }
    }

    //==================================================
    // 通信：Host が状態を書く → Client が読んで見た目を動かす
    // （Client ではミニゲームの中身は動かず、届いた数字で見た目だけ動かす）
    //   0 風船 X  1 風船 Y  2 風船の傾き
    //   3 状態  4 のこり時間  5 何回目の風船
    //   6 縄の回る速さ  7 投げた回数  8 「回転が足りない」回数
    //   9 風船が飛んでいる  10 つかまえた  11 ボタンを押している
    //   12 回転が足りている（文字用）  13 振り下ろし待ち  14 縄の回転が足りている（縄用）
    //==================================================

    void WriteNetworkState(bool isActive)
    {
        Transform balloon = m_flight != null ? m_flight.Balloon : null;
        bool isHeld = m_input != null && m_input.IsButtonHeld;

        m_net[0] = m_flight != null ? m_flight.X : 0f;
        m_net[1] = balloon != null ? balloon.localPosition.y : 0f;
        m_net[2] = balloon != null ? balloon.localEulerAngles.z : 0f;
        m_net[3] = (int)m_state;
        m_net[4] = Mathf.Max(0f, m_timeLeft);
        m_net[5] = m_flight != null ? m_flight.PassIndex : 0;
        m_net[6] = m_spinSpeed;
        m_net[7] = m_throwCount % 1000;
        m_net[8] = m_notEnoughCount % 1000;
        m_net[9] = MINIGAME_NET_STATE.Bool(m_flight != null && m_flight.IsFlying);
        m_net[10] = MINIGAME_NET_STATE.Bool(m_state == STATE.CATCH || m_state == STATE.DONE);
        m_net[11] = MINIGAME_NET_STATE.Bool(isHeld);
        m_net[12] = MINIGAME_NET_STATE.Bool((isHeld && m_input.TurnRate >= m_needRate) || m_throwWindowTimer > 0f);
        m_net[13] = MINIGAME_NET_STATE.Bool(m_throwWindowTimer > 0f);
        m_net[14] = MINIGAME_NET_STATE.Bool(m_spinEnough);
        m_net[18] = MINIGAME_NET_STATE.Bool(m_armored);

        // 振動の合図（回数・強さ・長さ）
        if (m_input != null)
        {
            if (!isActive) m_input.NetworkRumble.Reset();

            m_net[15] = m_input.NetworkRumble.Count;
            m_net[16] = m_input.NetworkRumble.Strength;
            m_net[17] = m_input.NetworkRumble.Seconds;
        }

        MINIGAME_NET_STATE.Write(m_networkState, isActive, m_net);

        // Host 自身のプレイヤーが遊んでいるなら、ここで震わせる
        if (m_input != null) m_input.NetworkRumble.UpdateHost(this);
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
            m_viewState = -1;
            m_viewThrowCount = 0;
            m_viewNotEnoughCount = 0;
            m_viewCaught = false;
            m_speedLinesTimer = 0f;
            m_viewRumble.Reset();

            if (isActive)
            {
                if (m_flight != null) m_flight.StartFlights();
                if (m_lasso != null) m_lasso.ResetLasso();

                if (m_camera != null)
                {
                    m_camera.ResetView();
                    m_camera.ZoomFov = m_normalFov;
                }

                PlaceZoneMarkers();
                SetUiActive(true);
            }
            else
            {
                SetUiActive(false);

                if (m_flight != null) m_flight.Stop();

                if (m_camera != null)
                {
                    m_camera.ZoomFov = 0f;
                    m_camera.Shake = 0f;
                }
            }

            if (m_speedLines != null) m_speedLines.Intensity = 0f;
        }

        if (!isActive)
        {
            return;
        }

        STATE state = (STATE)Mathf.Clamp(Mathf.RoundToInt(m_net[3]), 0, (int)STATE.DONE);
        m_state = state;
        m_timeLeft = m_net[4];

        bool isFlying = MINIGAME_NET_STATE.ToBool(m_net[9]);
        bool isCaught = MINIGAME_NET_STATE.ToBool(m_net[10]);
        m_viewHeld = MINIGAME_NET_STATE.ToBool(m_net[11]);
        m_viewEnough = MINIGAME_NET_STATE.ToBool(m_net[12]);
        m_throwWindowTimer = MINIGAME_NET_STATE.ToBool(m_net[13]) ? 1f : 0f;

        // 部品の効果（判定の幅が変わるので、目印も置き直す）
        bool armored = MINIGAME_NET_STATE.ToBool(m_net[18]);

        if (armored != m_armored)
        {
            m_armored = armored;
            PlaceZoneMarkers();
        }

        // 振動の合図が届いたら、この PC の Joy-Con を震わせる
        m_viewRumble.UpdateClient(this, m_net[15], m_net[16], m_net[17]);

        // 風船
        if (m_flight != null)
        {
            m_flight.ApplyNetworkView(true, Mathf.RoundToInt(m_net[5]), isFlying, isCaught, m_net[0], m_net[1], m_net[2]);
        }

        // 縄を回す
        if (m_lasso != null)
        {
            m_lasso.SetSpin(m_net[6], MINIGAME_NET_STATE.ToBool(m_net[14]));
        }

        // 投げた
        int throwCount = Mathf.RoundToInt(m_net[7]);

        if (throwCount != m_viewThrowCount)
        {
            m_viewThrowCount = throwCount;
            ThrowLasso();
        }

        // 回転が足りない
        int notEnoughCount = Mathf.RoundToInt(m_net[8]);

        if (notEnoughCount != m_viewNotEnoughCount)
        {
            m_viewNotEnoughCount = notEnoughCount;
            ShowCenterText("回転が足りない！", 0.8f);
        }

        // つかまえた瞬間
        if (isCaught && !m_viewCaught)
        {
            m_viewCaught = true;

            if (m_lasso != null && m_flight != null)
            {
                m_lasso.Attach(m_flight.Balloon);
            }

            if (m_camera != null)
            {
                m_camera.ZoomFov = m_catchFov;
                m_camera.Impulse(0.06f);
            }

            m_speedLinesTimer = m_catchWaitTime;
            ShowCenterText("キャッチ！", m_catchWaitTime);
        }

        // カメラ（遊んでいる間：風船が見えたら寄る）
        if (m_camera != null)
        {
            if (state == STATE.PLAY)
            {
                bool isVisible = isFlying && Mathf.Abs(m_net[0]) < m_visibleX;
                m_camera.ZoomFov = isVisible ? m_balloonFov : m_normalFov;
            }
            else if (state == STATE.FAILED)
            {
                m_camera.ZoomFov = m_normalFov;
            }
        }

        UpdateEffects(Time.deltaTime);
        UpdateArmorEffect();
        UpdateUi(Time.deltaTime);
    }

    protected override void UpdateMiniGame()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの実行)
        base.UpdateMiniGame();

        float deltaTime = Time.deltaTime;

        switch (m_state)
        {
            case STATE.PLAY:
                UpdatePlay(deltaTime);
                break;

            case STATE.CATCH:
                m_stateTimer -= deltaTime;

                if (m_stateTimer <= 0f)
                {
                    m_state = STATE.DONE;

                    //ミニゲーム終了フラグ（クリア）
                    FinishMiniGame(true);

                    // クリア扱いになったので、点数を渡す
                    SetScore(m_pendingScore);
                }
                break;
        }

        UpdateEffects(deltaTime);
        UpdateArmorEffect();
        UpdateUi(deltaTime);

        // 通信中の Host：状態を Client へ送る
        if (IsNetworkControlled && IsNetworkAuthority)
        {
            WriteNetworkState(true);
        }
    }

    void UpdatePlay(float deltaTime)
    {
        // 時間切れ
        m_timeLeft -= deltaTime;

        if (m_timeLeft <= 0f)
        {
            m_timeLeft = 0f;
            Fail();
            return;
        }

        // ZL を押しながら回すと、縄が回る
        bool isHeld = m_input != null && m_input.IsButtonHeld;
        bool isEnough = isHeld && m_input.TurnRate >= m_needRate;

        if (isEnough)
        {
            m_lastEnoughTime = Time.time;
        }

        // ZL を離してから、振り下ろすまでのあいだは、縄が回り続けている（だんだんゆっくり）
        bool isWaitingThrow = m_throwWindowTimer > 0f;

        if (isWaitingThrow)
        {
            m_throwWindowTimer -= deltaTime;
            m_releasedSpeed = Mathf.MoveTowards(m_releasedSpeed, 0f, deltaTime * 0.5f);
        }

        if (m_lasso != null)
        {
            // 通信用に覚えておく（Client の縄も同じように回す）
            m_spinSpeed = isHeld ? m_input.Speed01 : (isWaitingThrow ? m_releasedSpeed : 0f);
            m_spinEnough = isHeld ? isEnough : isWaitingThrow;

            m_lasso.SetSpin(m_spinSpeed, m_spinEnough);
        }

        // 風船を動かす
        if (m_flight != null)
        {
            m_flight.Tick(deltaTime);

            // 縄が届いたか（キャッチできたか）
            CheckLassoArrived();

            if (m_state != STATE.PLAY)
            {
                return;
            }

            // 3 回とも逃した
            if (m_flight.IsAllDone)
            {
                Fail();
                return;
            }
        }

        // 風船が見えたら少しズーム
        if (m_camera != null)
        {
            bool isVisible = m_flight != null && m_flight.IsFlying && Mathf.Abs(m_flight.X) < m_visibleX;
            m_camera.ZoomFov = isVisible ? m_balloonFov : m_normalFov;
        }

        if (m_input == null)
        {
            return;
        }

        // ZL を押している間（回している間）は、振り下ろしを見ない
        if (isHeld)
        {
            m_input.ConsumeSwingDown();
            m_throwWindowTimer = 0f;
        }

        // ZL を離した：しっかり回せていたら、振り下ろしを受け付ける
        if (m_input.ConsumeRelease() &&
            m_lasso != null && !m_lasso.IsBusy)
        {
            if (Time.time - m_lastEnoughTime <= m_spinGrace)
            {
                m_throwWindowTimer = m_throwWindow;
                m_releasedSpeed = m_input.Speed01;
                m_input.ConsumeSwingDown();
            }
            else
            {
                ShowCenterText("回転が足りない！", 0.8f);
                m_notEnoughCount++;
            }
        }

        // 振り下ろした：投げる
        if (m_input.ConsumeSwingDown() && m_throwWindowTimer > 0f)
        {
            m_throwWindowTimer = 0f;
            TryThrow();
        }
    }

    void TryThrow()
    {
        if (m_lasso == null || m_lasso.IsBusy)
        {
            return;
        }

        ThrowLasso();
        m_throwCount++;

        // 投げた瞬間の振動
        if (m_input != null && m_throwRumble > 0f)
        {
            m_input.Rumble(m_throwRumble, m_throwRumbleTime);
        }
    }

    // 縄を真ん中へ投げる（通信中の Client からも呼ぶ）
    void ThrowLasso()
    {
        if (m_lasso == null)
        {
            return;
        }

        // 縄はいつも真ん中へまっすぐ飛ぶ（高さは今の風船の高さ）
        float height = m_flight != null ? m_flight.Height : 4.5f;

        if (m_flight != null && m_flight.IsFlying && m_flight.Balloon != null)
        {
            height = m_flight.Balloon.localPosition.y;
        }

        Vector3 zoneCenter = m_flight != null
            ? m_flight.transform.TransformPoint(new Vector3(0f, height, m_flight.Depth))
            : transform.position + Vector3.forward * 8f;

        m_lasso.Throw(zoneCenter, null);
    }

    // 縄が真ん中に届いた瞬間に、風船がいればキャッチ
    void CheckLassoArrived()
    {
        if (m_lasso == null || !m_lasso.ConsumeArrived())
        {
            return;
        }

        if (m_flight != null && m_flight.IsInZone(ZoneHalfWidth))
        {
            Transform balloon = m_flight.Balloon;

            m_flight.Caught();
            m_lasso.Attach(balloon);

            Catch();
        }
    }

    void Catch()
    {
        m_state = STATE.CATCH;
        m_stateTimer = m_catchWaitTime;

        int chance = m_flight != null ? m_flight.PassIndex : 0;

        //ゲームクリア：スコアを渡す
        int score = (m_chanceScores != null && m_chanceScores.Length > 0)
            ? m_chanceScores[Mathf.Clamp(chance, 0, m_chanceScores.Length - 1)]
            : 3000;
        m_pendingScore = score;


        // ズーム＆集中線
        if (m_camera != null)
        {
            m_camera.ZoomFov = m_catchFov;
            m_camera.Impulse(0.06f);
        }

        m_speedLinesTimer = m_catchWaitTime;

        ShowCenterText("キャッチ！", m_catchWaitTime);
    }

    void Fail()
    {
        if (m_state == STATE.FAILED || m_state == STATE.DONE)
        {
            return;
        }

        m_state = STATE.FAILED;

        if (m_camera != null)
        {
            m_camera.ZoomFov = m_normalFov;
        }

        //ミニゲーム終了フラグ（失敗なのでスコアは渡さない）
        FinishMiniGame(false);
    }

    //==================================================
    // 演出・表示
    //==================================================

    // カウボーイの運動データ：風船がエリアに入っている間の演出
    //   目印がドクドク大きくなる・集中線・入った瞬間に画面が少し揺れる
    void UpdateArmorEffect()
    {
        bool inZone = m_armored &&
                      m_state == STATE.PLAY &&
                      m_flight != null &&
                      m_flight.IsInZone(ZoneHalfWidth);

        if (inZone && !m_wasInZone && m_camera != null)
        {
            m_camera.Impulse(0.03f);
        }

        m_wasInZone = inZone;

        // 目印
        if (m_zoneMarkers != null)
        {
            if (m_markerScales == null || m_markerScales.Length != m_zoneMarkers.Length)
            {
                m_markerScales = new Vector3[m_zoneMarkers.Length];

                for (int i = 0; i < m_zoneMarkers.Length; i++)
                {
                    m_markerScales[i] = m_zoneMarkers[i] != null ? m_zoneMarkers[i].localScale : Vector3.one;
                }
            }

            float pulse = inZone ? 1f + m_armorMarkerPulse * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f)) : 1f;

            for (int i = 0; i < m_zoneMarkers.Length; i++)
            {
                if (m_zoneMarkers[i] != null) m_zoneMarkers[i].localScale = m_markerScales[i] * pulse;
            }
        }

        // 集中線（キャッチの集中線のほうが強いときはそのまま）
        if (inZone && m_speedLines != null && m_speedLines.Intensity < m_armorSpeedLines)
        {
            m_speedLines.Intensity = m_armorSpeedLines;
        }
    }

    void UpdateEffects(float deltaTime)
    {
        if (m_speedLines == null)
        {
            return;
        }

        m_speedLinesTimer = Mathf.Max(0f, m_speedLinesTimer - deltaTime);
        m_speedLines.Intensity = m_speedLinesTimer > 0f ? 1f : 0f;
    }

    void UpdateUi(float deltaTime)
    {
        if (m_infoText != null)
        {
            int count = m_flight != null ? m_flight.PassCount : 3;
            int current = m_flight != null ? Mathf.Min(m_flight.PassIndex + 1, count) : 1;

            m_infoText.text = "のこり " + Mathf.CeilToInt(m_timeLeft) + " 秒　風船 " + current + " / " + count + " 回目";
        }

        if (m_centerText != null && m_centerText.gameObject.activeSelf)
        {
            m_centerTextTimer -= deltaTime;

            if (m_centerTextTimer <= 0f)
            {
                m_centerText.gameObject.SetActive(false);
            }
        }

        if (m_promptText == null)
        {
            return;
        }

        bool isPlaying = m_state == STATE.PLAY;

        if (m_promptText.gameObject.activeSelf != isPlaying)
        {
            m_promptText.gameObject.SetActive(isPlaying);
        }

        if (!isPlaying)
        {
            return;
        }

        bool isClientView = IsNetworkControlled && !IsNetworkAuthority;
        bool isHeld = isClientView ? m_viewHeld : (m_input != null && m_input.IsButtonHeld);
        bool isEnough = isClientView ? m_viewEnough : ((isHeld && m_input.TurnRate >= m_needRate) || m_throwWindowTimer > 0f);
        string button = IsNetworkControlled ? "L" : "ZL";
        bool isChance = m_flight != null && m_flight.IsInZone(ZoneHalfWidth);

        if (m_throwWindowTimer > 0f)
        {
            m_promptText.text = "振り下ろせ！";
        }
        else if (!isHeld)
        {
            m_promptText.text = button + "を押しながら、縄をグルグル回せ！";
        }
        else if (isEnough && isChance)
        {
            m_promptText.text = "今だ！" + button + "を離して振り下ろせ！";
        }
        else
        {
            m_promptText.text = "回したまま、風船が真ん中に来たら" + button + "を離して振り下ろせ！";
        }

        // 回していない・遅いときは点滅
        bool show = isEnough || Mathf.Repeat(Time.time * m_blinkSpeed, 1f) < 0.6f;

        Color color = m_promptText.color;
        color.a = show ? 1f : 0.15f;
        m_promptText.color = color;
    }

    void ShowCenterText(string text, float seconds)
    {
        if (m_centerText == null)
        {
            return;
        }

        m_centerText.text = text;
        m_centerText.gameObject.SetActive(true);
        m_centerTextTimer = seconds;
    }

    void SetUiActive(bool isActive)
    {
        if (m_infoText != null)
        {
            m_infoText.gameObject.SetActive(isActive);
        }

        if (m_promptText != null)
        {
            m_promptText.gameObject.SetActive(isActive);
        }

        if (m_centerText != null)
        {
            m_centerText.gameObject.SetActive(false);
        }
    }

    // 判定エリアの目印を、幅に合わせて左右に置く
    void PlaceZoneMarkers()
    {
        if (m_zoneMarkers == null)
        {
            return;
        }

        for (int i = 0; i < m_zoneMarkers.Length; i++)
        {
            if (m_zoneMarkers[i] == null)
            {
                continue;
            }

            Vector3 position = m_zoneMarkers[i].localPosition;
            position.x = (i % 2 == 0 ? -1f : 1f) * ZoneHalfWidth;
            m_zoneMarkers[i].localPosition = position;
        }
    }

    void OnValidate()
    {
        m_timeLimit = Mathf.Max(1f, m_timeLimit);
        m_zoneHalfWidth = Mathf.Max(0.1f, m_zoneHalfWidth);
        m_needRate = Mathf.Max(0f, m_needRate);
    }
}
