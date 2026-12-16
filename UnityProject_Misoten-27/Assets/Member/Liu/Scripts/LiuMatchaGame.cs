using UnityEngine;
using UnityEngine.UI;

public class LiuMatchaGame : MiniGame
{
    [SerializeField] private LiuMatchaBowlDamage m_bowlDamage;
    [SerializeField] private QuestData m_questData;
    [SerializeField] private GameObject m_gameOverPanel;
    [SerializeField] private GameObject m_scoreDisplay;
    [SerializeField, Min(1)] private int m_targetTurns = 10;
    [SerializeField] private LIU_MINIGAME_FEEDBACK m_feedbackPrefab;
    [SerializeField] private Text m_countdownText;

    [Header("制限時間と評価（仮）")]
    [SerializeField, Min(1f)] private float m_timeLimit = 30f;
    [SerializeField, Min(0f)] private float m_twoStarSeconds = 7f;
    [SerializeField, Min(0f)] private float m_threeStarSeconds = 15f;

    [Header("表示")]
    [SerializeField] private bool m_showTimer;
    [SerializeField] private Text m_timerText;
    [SerializeField] private Text m_actionHint;
    [SerializeField] private Text m_starText;
    [SerializeField] private GameObject m_goodSpeedSparkles;

    [Header("クリア時の表情（2つ星は元の笑顔）")]
    [SerializeField] private Image m_resultFace;
    [SerializeField] private Sprite m_oneStarFace;
    [SerializeField] private Sprite m_threeStarFace;

    [Header("カメラのズーム")]
    [SerializeField, Min(1f)] private float m_maxZoom = 1.5f;
    [Tooltip("最大ズームに達する回転速度（周／秒）")]
    [SerializeField, Min(0.01f)] private float m_speedAtFullZoom = 2f;
    [Tooltip("カメラの表示サイズが1秒間に変化する量")]
    [SerializeField, Min(0.01f)] private float m_zoomUnitsPerSecond = 2.4f;

    [Header("回しすぎたときのカメラの揺れ")]
    [SerializeField, Min(0f)] private float m_shakeAmplitude = 0.04f;
    [Tooltip("横方向の揺れの回数（1秒あたり）")]
    [SerializeField, Min(0.1f)] private float m_shakeFrequency = 9f;

    [Header("共通のアーマー判定導入前のテストシーン用")]
    [SerializeField] private Inventory m_testInventory;
    [SerializeField] private BaseArmorSO m_testArmor;

    private LiuMatchaWhiskController m_whisk;
    private LiuMatchaSpeedJudge m_speedJudge;
    private Camera m_matchaCamera;
    private float m_defaultCameraSize;
    private Vector3 m_defaultCameraPosition;
    private float m_shakeTime;
    private LIU_MINIGAME_FEEDBACK m_feedback;
    private bool m_countdownFlag;
    private bool m_viewFlag;
    private bool m_waitForRatingFlag;
    private Text m_failureText;
    private string m_brokenBowlMessage;

    public override float NetworkRemainingSeconds => m_showTimer ? base.NetworkRemainingSeconds : -1f;

    private void Awake()
    {
#if UNITY_EDITOR
        // URP 17.3 では初回描画より先に Mesh Renderer の Inspector が既定のレンダラーを参照することがある。
        var pipeline = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
        if (pipeline != null && pipeline.renderers.Length < pipeline.rendererDataList.Length)
            pipeline.GetRenderer(-1);
#endif

        m_whisk = m_bowlDamage.GetComponent<LiuMatchaWhiskController>();
        m_speedJudge = m_bowlDamage.GetComponent<LiuMatchaSpeedJudge>();
        m_matchaCamera = GetComponentInChildren<Camera>(true);
        if (m_matchaCamera != null)
        {
            m_defaultCameraSize = m_matchaCamera.orthographicSize;
            m_defaultCameraPosition = m_matchaCamera.transform.localPosition;
        }
        SetActionHintVisible(false);
        SetSparklesVisible(false);
        if (m_timerText != null)
            m_timerText.gameObject.SetActive(false);

        if (m_gameOverPanel != null)
            m_failureText = m_gameOverPanel.GetComponentInChildren<Text>(true);
        if (m_failureText != null)
            m_brokenBowlMessage = m_failureText.text;

        if (m_feedbackPrefab != null && m_countdownText != null)
        {
            Canvas canvas = m_countdownText.GetComponentInParent<Canvas>(true);
            if (canvas != null)
                m_feedback = Instantiate(m_feedbackPrefab, canvas.transform, false);
        }

        // Score の子に星を設定した場合は、親の数字だけを非表示にする。
        if (m_starText != null && m_scoreDisplay != null
            && m_scoreDisplay.TryGetComponent(out Text numberText))
            numberText.enabled = false;
    }

    private void OnValidate()
    {
        m_timeLimit = Mathf.Max(1f, m_timeLimit);
        m_twoStarSeconds = Mathf.Clamp(m_twoStarSeconds, 0f, m_timeLimit);
        m_threeStarSeconds = Mathf.Clamp(m_threeStarSeconds, m_twoStarSeconds, m_timeLimit);
    }

    public override void Activate()
    {
        base.Activate();
        if (!IsActive) return;
        m_bowlDamage.SetCrackSpeed(this.GetIsArmored());
        m_stars = 0;
        m_remainingSeconds = m_timeLimit;
        m_waitForRatingFlag = false;
        if (m_feedback != null)
        {
            m_feedback.ShowStart();
            if (m_starText != null) m_starText.enabled = false;
            var legacyLines = GetComponentInChildren<LiuMatchaSpeedLines>(true);
            if (legacyLines != null) legacyLines.gameObject.SetActive(false);
        }
        UpdateTimerDisplay();
        SetActionHintVisible(true);
        Debug.Log("[抹茶] ミニゲーム開始", this);
    }

    protected override void UpdateMiniGame()
    {
        if (GetIsFinish())
            return;

        // 前フレームの回転、破損、残り時間がすべて確定してから判定する。
        if (m_bowlDamage.IsBroken || m_remainingSeconds <= 0f)
        {
            if (m_failureText != null)
                m_failureText.text = m_bowlDamage.IsBroken
                    ? m_brokenBowlMessage : "ゲームオーバー\n時間切れです。";
            EndRound(0, !m_bowlDamage.IsBroken);
            return;
        }

        if (m_whisk.StirredTurns >= m_targetTurns)
        {
            int stars = 1;
            if (m_remainingSeconds >= m_threeStarSeconds)
                stars = 3;
            else if (m_remainingSeconds >= m_twoStarSeconds)
                stars = 2;

            if (m_starText != null)
                m_starText.text = new string('★', stars);
            if (m_resultFace != null)
            {
                // 2つ星のときは上書きを解除し、元の笑顔に戻す。
                m_resultFace.overrideSprite = stars switch
                {
                    1 => m_oneStarFace,
                    3 => m_threeStarFace,
                    _ => null
                };
            }
            EndRound(stars, false);
            return;
        }

        base.UpdateMiniGame();
        var speed = m_speedJudge.CurrentState;
        bool promptFlag = speed == LiuMatchaSpeedJudge.SpeedState.Stopped
            || speed == LiuMatchaSpeedJudge.SpeedState.TooSlow;
        SetActionHintVisible(promptFlag);
        if (m_feedback != null)
            m_feedback.SetMotion(m_speedJudge.CurrentSpeed / m_speedAtFullZoom, promptFlag);
        SetSparklesVisible(speed == LiuMatchaSpeedJudge.SpeedState.Good);
        UpdateCameraZoom(m_speedJudge.CurrentSpeed);
        UpdateCameraShake(speed == LiuMatchaSpeedJudge.SpeedState.TooFast);
        m_remainingSeconds = Mathf.Max(0f, m_remainingSeconds - Time.deltaTime);
        UpdateTimerDisplay();
    }

    private void EndRound(int stars, bool forcedFlag)
    {
        FinishMiniGame(stars > 0);
        SetScore(stars);
        m_stars = stars;
        if (m_feedback != null) m_feedback.ShowFinish(stars, forcedFlag, false);
    }

    internal bool HasTestArmor()
    {
        if (m_testInventory == null || m_testArmor == null) return false;
        int slotCount = Mathf.Min(2, m_testInventory.ArmorSlotCount);
        for (int slotIndex = 0; slotIndex < slotCount; slotIndex++)
        {
            if (m_testInventory.GetArmorAt(slotIndex) == m_testArmor) return true;
        }
        return false;
    }

    private void EndOnTimeUp()
    {
        if (!IsActive || GetIsFinish()) return;
        if (m_failureText != null) m_failureText.text = "ゲームオーバー\n時間切れです。";
        EndRound(0, true);
    }

    private void LateUpdate()
    {
        if (m_feedback == null) return;
        bool viewFlag = m_matchaCamera != null && m_matchaCamera.isActiveAndEnabled;
        if (!viewFlag)
        {
            if (m_viewFlag)
            {
                m_feedback.ClearFeedback();
                m_countdownText.enabled = true;
            }
            m_countdownFlag = false;
            m_waitForRatingFlag = false;
            m_viewFlag = false;
            return;
        }
        m_viewFlag = true;
        if (IsNetworkControlled && !IsNetworkAuthority) return;

        // 共通システムのカウント開始に合わせて一度だけ Ready を表示する。
        bool countdownFlag = m_countdownText.gameObject.activeInHierarchy;
        if (countdownFlag && !m_countdownFlag)
        {
            m_countdownText.enabled = false;
            m_feedback.ShowReady(m_questData != null ? (int)m_questData.group : 0);
        }
        m_countdownFlag = countdownFlag;

        // Finish と星が着地するまで表情・失敗理由による重なりを避ける。
        if (!m_waitForRatingFlag) return;
        bool completeFlag = m_feedback.ResultComplete;
        if (m_scoreDisplay != null)
            m_scoreDisplay.SetActive(completeFlag && GetIsGameClear());
        if (m_gameOverPanel != null)
            m_gameOverPanel.SetActive(completeFlag && !GetIsGameClear());
        m_waitForRatingFlag = !completeFlag;
    }

    private void UpdateCameraZoom(float turnsPerSecond)
    {
        if (m_matchaCamera == null || !m_matchaCamera.orthographic)
            return;

        float speedRatio = Mathf.Clamp01(turnsPerSecond / m_speedAtFullZoom);
        float zoom = Mathf.Lerp(1f, m_maxZoom, speedRatio);
        float targetSize = m_defaultCameraSize / zoom;
        m_matchaCamera.orthographicSize = Mathf.MoveTowards(
            m_matchaCamera.orthographicSize, targetSize, m_zoomUnitsPerSecond * Time.deltaTime);
    }

    private void UpdateCameraShake(bool tooFast)
    {
        if (m_matchaCamera == null || (!tooFast && m_shakeTime == 0f))
            return;

        Transform cameraTransform = m_matchaCamera.transform;
        if (!tooFast)
        {
            m_shakeTime = 0f;
            cameraTransform.localPosition = m_defaultCameraPosition;
            return;
        }

        m_shakeTime += Time.deltaTime;
        float phase = 2f * Mathf.PI * m_shakeFrequency * m_shakeTime;
        Vector3 offset = new Vector3(Mathf.Sin(phase), 0.6f * Mathf.Sin(phase * 1.37f), 0f);
        // 画面の左右・上下に、元の位置を基準に揺らす。
        cameraTransform.localPosition = m_defaultCameraPosition
            + cameraTransform.localRotation * (m_shakeAmplitude * offset);
    }

    private void ResetCameraView()
    {
        UpdateCameraShake(false);
        if (m_matchaCamera != null && m_matchaCamera.orthographic)
            m_matchaCamera.orthographicSize = m_defaultCameraSize;
    }

    private void OnEnable()
    {
        GAME_MANAGER.TimeUp += EndOnTimeUp;
    }

    private void OnDisable()
    {
        GAME_MANAGER.TimeUp -= EndOnTimeUp;
        if (m_feedback != null) m_feedback.ClearFeedback();
        m_countdownFlag = false;
        m_viewFlag = false;
        m_waitForRatingFlag = false;
        ResetCameraView();
    }

    private void SetActionHintVisible(bool visible)
    {
        visible &= m_feedback == null;
        if (m_actionHint != null && m_actionHint.gameObject.activeSelf != visible)
            m_actionHint.gameObject.SetActive(visible);
    }

    private void SetSparklesVisible(bool visible)
    {
        // 「Play On Awake」が有効なので、適正速度に入ると再生が始まる。
        if (m_goodSpeedSparkles != null && m_goodSpeedSparkles.activeSelf != visible)
            m_goodSpeedSparkles.SetActive(visible);
    }

    private void UpdateTimerDisplay()
    {
        if (m_timerText == null)
            return;

        if (m_timerText.gameObject.activeSelf != m_showTimer)
            m_timerText.gameObject.SetActive(m_showTimer);
        if (m_showTimer)
            m_timerText.text = Mathf.CeilToInt(m_remainingSeconds).ToString();
    }

    public override void Deactivate()
    {
        if (IsActive && !GetIsFinish()) EndRound(0, true);
        base.Deactivate();
        ResetCameraView();
        SetActionHintVisible(false);
        SetSparklesVisible(false);
        if (m_timerText != null)
            m_timerText.gameObject.SetActive(false);

        m_waitForRatingFlag = m_feedback != null && GetIsFinish();
        if (!m_waitForRatingFlag && GetIsFinish() && !GetIsGameClear())
        {
            if (m_scoreDisplay != null)
                m_scoreDisplay.SetActive(false);
            if (m_gameOverPanel != null)
                m_gameOverPanel.SetActive(true);
        }

        Debug.Log("[抹茶] ミニゲーム終了", this);
    }
}

// 共通の MiniGame.GetIsArmored() がある版ではインスタンスメソッドが優先される。
internal static class LIU_MATCHA_ARMOR_EXTENSIONS
{
    internal static bool GetIsArmored(this LiuMatchaGame game) => game.HasTestArmor();
}
