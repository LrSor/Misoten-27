using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BlessedShower : MiniGame
{
    [Header("制限時間")]
    [SerializeField] private float m_limit;
    private float m_limitCount;
    public override float NetworkRemainingSeconds => Mathf.Max(0f, m_limitCount); // 変更 Sawada

    [Header("制限時間表示テキストUI")]
    [SerializeField] private Text m_limitText;

    [Header("太陽用光源オブジェクト")]
    [SerializeField] GameObject m_sun;

    [Header("花壇オブジェクト")]
    [SerializeField] FlowerBed[] m_flowerBeds;

    private AudioSource m_audioSource;
    [Header("ゲームクリア時の効果音")]
    [SerializeField] AudioClip m_clearSE;


    protected override void Start()
    {
        //基底クラス内処理
        base.Start();

        //以下に必要な処理を追加
        //m_limitText.gameObject.SetActive(false);
        m_sun.SetActive(true);

        m_audioSource = GetComponent<AudioSource>();
    }

    protected override void UpdateMiniGame()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの実行)
        base.UpdateMiniGame();

        //以下に必要な処理を追加
        m_limitCount -= Time.deltaTime;

        //m_limitText.text = m_limitCount.ToString("Time Limit\n00");

        if (m_limitCount <= 0)
        {
            //ミニゲーム終了フラグ
            FinishMiniGame(false);

            //回転数*10をスコアとして取得
            SetScore(0);
        }

    }

    public override void Activate()
    {
        //基底クラス内処理(フラグやミニゲーム用オブジェクトの初期化)
        base.Activate();

        //以下に必要な処理を追加
        m_limitCount = m_limit;
        //m_limitText.text = m_limitCount.ToString("Time Limit\n00");
        //
        //m_limitText.gameObject.SetActive(true);

        m_sun.SetActive(true);
        Debug.Log("minigameAct");
        if(!GetIsArmored())
        {
            return;
        }

        m_audioSource.Play();
    }

    public override void Deactivate()
    {
        //基底クラス内処理(ミニゲーム用オブジェクトの終了処理)
        base.Deactivate();

        //以下に必要な処理を追加
        //m_limitText.gameObject.SetActive(false);

        //m_sun.SetActive(false);
    }

    public void CheckBlessedFlowers()
    {
        foreach(FlowerBed flowerBed in m_flowerBeds)
        {
            if(!flowerBed.GetIsBlessed())
            {
                return;
            }
        }

        //警告表示を切る
        foreach (FlowerBed flowerBed in m_flowerBeds)
        {
            flowerBed.GameClearEvent();
        }

        //終了処理
        //ミニゲーム終了フラグ
        FinishMiniGame(true);

        //スコア取得(今回は残り時間*100の小数点以下切り捨てとする)
        float score = m_limitCount * 100;
        SetScore((int)score);
    }

    public void NotWaterHit(FlowerBed hitFlowerBed)
    {
        foreach(FlowerBed flowerBed in m_flowerBeds)
        {
            if(flowerBed == hitFlowerBed)
            {
                break;
            }

            flowerBed.SetIsWatering(false);
        }
    }

    protected override void ActivateGameClear()
    {
        base.ActivateGameClear();


        m_audioSource.Stop();
        //ゲームクリアのジングル
        m_audioSource.PlayOneShot(m_clearSE);
    }
}
