using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;

//ミニゲーム基底クラス
public class MiniGame : MonoBehaviour
{
    //============================================================
    // JoyCon関連
    //============================================================
    //protected static readonly Joycon.Button[] m_buttons =
    //    Enum.GetValues(typeof(Joycon.Button)) as Joycon.Button[];

    //protected List<Joycon> m_joycons;
    //protected Joycon m_joyconL;
    ////protected Joycon m_joyconR;
    //============================================================

    private bool m_isActiveFlag = false;
    private bool m_isFinishFlag = false;
    private int m_score = 0;
    private bool m_isGameClearFlag = true;



    [Header("星の基準(0～X-1で★1 | X～Y-1で★2 | Y以上で★3) 今後使います")]
    [SerializeField] Vector2 m_starStandard = new Vector2(1000, 2000);
    private bool m_isArmoredFlag = false;

    // ============================================================ 追加 Sawada
    // 星評価（未設定なら星3固定）
    protected int? m_stars = null; // 変更 Sawada

    // 終了時に通信管理が読み取り、参加者のUIへ渡す
    public virtual int? NetworkStars => m_stars;

    // 残り時間（負数なら時間なし）
    protected float m_remainingSeconds = -1f;

    // 通信管理が定期的に読み取り、参加者のUIへ渡す
    public virtual float NetworkRemainingSeconds => m_remainingSeconds;

    [SerializeField] MiniGameObject[] m_objects;


    public bool IsNetworkControlled { get; private set; } // 変更 Sawada
    public bool IsNetworkAuthority { get; private set; }

    public bool IsActive => m_isActiveFlag;
    public MiniGameObject[] NetworkObjects => m_objects ?? Array.Empty<MiniGameObject>();
    public MiniGameNetworkInput NetworkInput { get; private set; }
    public void ConfigureNetwork(bool controlled, bool authority)
    {
        if (IsNetworkControlled == controlled && IsNetworkAuthority == authority) return;
        IsNetworkControlled = controlled;
        IsNetworkAuthority = authority;
        NetworkInput = default;
        foreach (var obj in NetworkObjects)
            if (obj != null) obj.ConfigureNetwork(controlled, authority);
    }
    public void SetNetworkInput(MiniGameNetworkInput input)
    {
        NetworkInput = input;
        foreach (var obj in NetworkObjects)
            if (obj != null) obj.SetNetworkInput(input);
    }
    // ============================================================


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    protected virtual void Start()
    {
        ////============================================================
        //// JoyCon初期化
        ////============================================================
        //m_joycons = JoyconManager.Instance.j;
        
        //if (m_joycons == null || m_joycons.Count <= 0) return;
        
        //m_joyconL = m_joycons.Find(c => c.isLeft);
        ////m_joyconR = m_joycons.Find(c => !c.isLeft);
        ////============================================================
    }
    public virtual void Activate()
    {

        //Debug.Log("ミニゲームActivate");
        //変数初期化
        if (IsNetworkControlled && !IsNetworkAuthority) return; // 変更 Sawada
        m_isActiveFlag = true;
        m_isGameClearFlag = false; // 変更 Takahashi
        m_isFinishFlag = false;
        m_score = 0;

        //アーマー装備をチェック
        gameObject.GetComponent<MiniGameSystem>().SetIsArmoredBySystem();

        //ミニゲーム用オブジェクトの初期化
        foreach (var obj in NetworkObjects) // 変更 Sawada
        {
            if (obj != null) obj.Activate(); // 変更 Sawada
        }
    }

    public virtual void Deactivate()
    {
        //ミニゲーム実行中のフラグを偽に変更
        m_isActiveFlag = false;

        //ミニゲーム用オブジェクトの終了処理
        foreach (var obj in NetworkObjects) // 変更 Sawada
        {
            if (obj != null) obj.Deactivate(); // 変更 Sawada
        }
    }

    public void FinishMiniGame(bool isClear = true) //引数でゲームクリアの成否を取得
    {
        if (IsNetworkControlled && (!IsNetworkAuthority || !m_isActiveFlag || m_isFinishFlag)) return; // 変更 Sawada
        //ミニゲーム終了フラグ
        m_isFinishFlag = true;

        //ゲームクリアフラグ
        m_isGameClearFlag = isClear;

        //クリアしてないなら★0
        if (!isClear)
        {
            m_stars = 0;
        }
        //クリアしているならクリア演出の起動
        else
        {
            ActivateGameClear();
        }
    }

    public bool GetIsFinish()
    {
        return m_isFinishFlag;
    }

    public int GetScore()
    {
        return m_score;
    }

    public void SetScore(int score)
    {
        if (IsNetworkControlled && (!IsNetworkAuthority || !m_isActiveFlag)) return; // 変更 Sawada

        //ゲームクリアフラグが建っていない場合、スコアは0とする
        if (!m_isGameClearFlag)
        {
            m_score = 0;
            return;
        }

        m_score = score;

        //★を設定
        if (score < m_starStandard.x)
        {
            m_stars = 1;
        }
        else if (score < m_starStandard.y)
        {
            m_stars = 2;
        }
        else
        {
            m_stars = 3;
        }
    }

    public bool GetIsGameClear()
    {
        return m_isGameClearFlag;
    }

    void Update()
    {
        //ミニゲーム実行中フラグがたっている場合、ミニゲーム更新関数を実行
        if (!m_isActiveFlag || m_isFinishFlag || (IsNetworkControlled && !IsNetworkAuthority)) // 変更 Sawada
        {
            //ゲーム終了とクリアのフラグが建っている場合演出を入れる
            if(m_isFinishFlag && m_isGameClearFlag)
            {
                UpdateGameClear();
            }

            return;
        }

        UpdateMiniGame();

    }

    protected virtual void UpdateMiniGame()
    {
        // ミニゲーム用のゲームマネージャー的役割
        // 制限時間のタイマーとかはここでいいかも

        //ミニゲーム用オブジェクトの更新
        foreach (var obj in NetworkObjects) // 変更 Sawada
        {
            if (obj != null) obj.UpdateObject(); // 変更 Sawada
        }
    }

    public void SetIsArmored(bool isArmored)
    {
        m_isArmoredFlag = isArmored;
    }
    public bool GetIsArmored()
    {
        return m_isArmoredFlag;
    }

    protected virtual void ActivateGameClear()
    {
        //ミニゲーム用オブジェクトの起動
        foreach (var obj in NetworkObjects)
        {
            if (obj != null) obj.ActivateGameClear();
        }
    }

    protected virtual void UpdateGameClear()
    {
        //ミニゲーム用オブジェクトの更新
        foreach (var obj in NetworkObjects)
        {
            if (obj != null) obj.UpdateGameClear();
        }
    }
}
