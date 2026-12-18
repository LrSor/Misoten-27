using UnityEngine;
using UnityEngine.Audio;

public class FlowerBed : MiniGameObject
{
    //============================================================
    // メンバ変数
    //============================================================
    [Header("ミニゲーム本体")] //不要なら削除しても良し
    [SerializeField] MiniGame m_miniGame;

    [Header("水やりプログレスバー")]
    [SerializeField] WateringProgress m_progressBar;

    [Header("水やり秒数")]
    [SerializeField] float m_wateringTime = 3.0f;

    private float m_wateringCount = 0.0f;

    [Header("咲いている花オブジェクト")]
    [SerializeField] GameObject m_flowerBlessed;
    [Header("枯れている花オブジェクト")]
    [SerializeField] GameObject m_flowerWither;

    private bool m_isWateringFlag = false;
    private bool m_isBlessedFlag = false;

    [Header("非装備時に枯れるまでの時間")]
    [SerializeField] float m_notArmoredWitherTime = 10.0f;
    private float m_witherTime;
    private float m_witherCount = 0.0f;
    [Header("装備時に枯れるまでの時間")]
    [SerializeField] float m_armoredWitherTime = 20.0f;
    [Header("警告を出す残り時間")]
    [SerializeField] float m_setCautionTime = 5.0f;

    private AudioSource m_audioSource;
    [Header("華が咲く際のSE")]
    [SerializeField] AudioClip m_bloomSE;
    [Header("華が枯れる際のSE")]
    [SerializeField] AudioClip m_witherSE;
    [Header("警告SE")]
    [SerializeField] AudioClip m_warningSE;

    [Header("花が咲く際のパーティクル")]
    [SerializeField] ParticleSystem m_bloomPS;
    [Header("花が枯れる際のパーティクル")]
    [SerializeField] ParticleSystem m_witherPS;

    private void Start()
    {
        m_audioSource = GetComponent<AudioSource>();
        m_flowerBlessed.SetActive(false);
    }

    //オブジェクト初期化関数
    public override void Activate()
    {
        m_progressBar.Activate();
        m_progressBar.gameObject.SetActive(false);

        m_flowerBlessed.SetActive(false);
        m_flowerWither.SetActive(true);

        m_isWateringFlag = false;
        m_isBlessedFlag = false;

        m_wateringCount = 0.0f;

        //装備バフ
        if(m_miniGame.GetIsArmored())
        {
            m_witherTime = m_armoredWitherTime;
        }
        else
        {
            m_witherTime = m_notArmoredWitherTime;
        }

        m_witherCount = m_witherTime;
    }

    //オブジェクト終了関数
    public override void Deactivate()
    {
        //m_flowerBlessed.SetActive(false);
        //m_flowerWither.SetActive(true);

        m_progressBar.DeleteCaution();
    }

    //オブジェクト更新関数
    public override void UpdateObject()
    {
        //咲いている場合、枯れるまでのカウントダウンを始める
        if(m_isBlessedFlag)
        {
            m_witherCount -= Time.deltaTime;

            //警告表示
            if(m_witherCount <= m_setCautionTime && !m_progressBar.GetCaution())
            {
                m_progressBar.SetCaution(true);
                m_audioSource.PlayOneShot(m_warningSE);
            }

            //時間になったら枯らす
            if(m_witherCount <= 0)
            {
                m_isWateringFlag = false;
                m_isBlessedFlag = false;

                m_flowerBlessed.SetActive(false);
                m_flowerWither.SetActive(true);

                m_wateringCount = 0.0f;
                m_witherCount = m_witherTime;

                m_progressBar.SetCaution(false);

                //SE再生
                m_audioSource.PlayOneShot(m_witherSE);
                //パーティクル再生
                Instantiate(m_witherPS,transform.position, Quaternion.identity);
                //m_witherPS.Play();
            }

            return;
        }

        //水やり途中に水を離したらゲージ減少
        if (m_wateringCount > 0 && !m_isWateringFlag)
        {
            m_wateringCount -= Time.deltaTime;
            m_progressBar.UpdateProgress(m_wateringCount / m_wateringTime);
            if (m_wateringCount <= 0)
            {
                m_progressBar.FinishProgress();
                m_isWateringFlag = false;
            }
        }
    }

    public void OnWaterHit()
    {
        //既に咲いている場合は処理しない
        if(m_isBlessedFlag)
        {
            return;
        }

        if(!m_isWateringFlag)
        {
            m_isWateringFlag = true;

            m_progressBar.StartProgress();
        }

        //水やり進行
        m_wateringCount += Time.deltaTime;

        //プログレスバー更新
        m_progressBar.UpdateProgress(m_wateringCount / m_wateringTime);

        if(m_wateringCount >= m_wateringTime)
        {
            m_isBlessedFlag = true;
            m_isWateringFlag = false;

            m_progressBar.FinishProgress();

            m_flowerBlessed.SetActive(true);
            m_flowerWither.SetActive(false);

            m_miniGame.GetComponent<BlessedShower>().CheckBlessedFlowers();

            //SE再生
            m_audioSource.PlayOneShot(m_bloomSE);
            //パーティクル再生

            Instantiate(m_bloomPS, transform.position - new Vector3(0,0,-5), Quaternion.Euler(-90f, 0f, 0f));
        }
    }

    public bool GetIsBlessed()
    {
        return m_isBlessedFlag;
    }

    public void SetIsWatering(bool watering)
    {
        m_isWateringFlag = watering;
    }

    public void GameClearEvent()
    {
        m_progressBar.DeleteCaution();
    }
}
