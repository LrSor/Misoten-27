using System.Collections;
using Sawada.Cordex;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//==================================================
// ゲーム終了 → リザルト のトランジション
//
// 劉さんの LIU_SCENE_CONTROLLER と同じ見た目
//   （直前の画面をそのまま止めて出す → 新しいシーンが読み込まれたら、黒い板（画像）が左から右へ通り抜けて切り替わる）
//
// ■ なぜ劉さんのものをそのまま使わないか
//   リザルトへは澤田さんの通信（TitleLobbyFlow）がシーンを読み込む。
//   しかも読み込む直前に、ゲーム（プレイヤーなど）を片付けてしまうので、
//   その瞬間の画面を撮ると片付け途中の画面になってしまう。
//   そこでタイムアップしてからは毎フレーム画面を撮っておき、
//   片付けられた瞬間に「1 つ前の（片付け前の）画面」を出して隠す。
//
// ■ 置き場所
//   ConnectScene の TitleLobbyFlow と同じオブジェクト（シーンをまたいで残る）
//==================================================
public class RESULT_TRANSITION : MonoBehaviour
{
    [Header("トランジション（劉さんの SceneController と同じ設定）")]
    [Tooltip("通り抜ける板に出す画像（空欄なら黒だけ）")]
    [SerializeField] private Sprite m_transitionImage;

    [Tooltip("片道の移動時間（秒）。全体はこの 2 倍")]
    [SerializeField, Min(0.1f)] private float m_moveDuration = 2f;

    // トランジション中か（リザルトはこれが終わるまで演出を待つ）
    public static bool IsPlaying { get; private set; }

    enum STATE
    {
        IDLE,       // 何もしていない
        CAPTURING,  // タイムアップ：毎フレーム画面を撮っている
        COVERING,   // 止めた画面で隠して、リザルトの読み込みを待っている
        SWEEPING,   // 板が通り抜けている
    }

    private STATE m_state = STATE.IDLE;
    private NetworkTestSession m_session;
    private Scene m_sessionScene;

    private RenderTexture m_capture;
    private bool m_hasCapture;

    private GameObject m_canvasObject;
    private RawImage m_snapshot;
    private RectTransform m_panel;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        IsPlaying = false;
    }

    void OnDestroy()
    {
        DestroyOverlay();
        ReleaseCapture();
    }

    void LateUpdate()
    {
        TitleLobbyFlow flow = TitleLobbyFlow.Current;

        switch (m_state)
        {
            case STATE.IDLE:
            {
                NetworkTestSession session = FindSession();

                // タイムアップした：画面を撮りはじめる
                if (session != null && session.SuzukiIsMatchEnding)
                {
                    m_state = STATE.CAPTURING;
                    m_hasCapture = false;
                    StartCoroutine(CaptureLoop());
                }

                // 撮る前にリザルトへ移り始めた（念のため）：黒で隠す
                if (IsMovingToResult(flow))
                {
                    Cover();
                }
                break;
            }

            case STATE.CAPTURING:
                // 澤田さんの通信がゲームを片付けて、リザルトを読み込み始めた
                //   → 同じフレームのうちに「1 つ前の画面」を出して隠す（LateUpdate なので描かれる前に間に合う）
                if (IsMovingToResult(flow))
                {
                    Cover();
                }
                // タイムアップが取り消された・ゲームが無くなった
                else if (FindSession() == null || !m_session.SuzukiIsMatchEnding)
                {
                    m_state = STATE.IDLE;
                }
                break;
        }
    }

    // リザルトの順位が届いた＝リザルトへ移り始めた（まだゲームのシーンにいる）
    bool IsMovingToResult(TitleLobbyFlow flow)
    {
        return flow != null &&
               flow.ResultEntries != null &&
               flow.ResultEntries.Count > 0 &&
               SceneManager.GetActiveScene().name == flow.GameSceneName;
    }

    NetworkTestSession FindSession()
    {
        Scene active = SceneManager.GetActiveScene();

        if (m_session == null || m_sessionScene != active)
        {
            m_sessionScene = active;
            m_session = null;

            foreach (GameObject root in active.GetRootGameObjects())
            {
                m_session = root.GetComponentInChildren<NetworkTestSession>(true);

                if (m_session != null) break;
            }
        }

        return m_session;
    }

    //==================================================
    // 画面を撮る（毎フレームの最後に、描き終わった画面を RenderTexture へ）
    //==================================================

    IEnumerator CaptureLoop()
    {
        WaitForEndOfFrame wait = new WaitForEndOfFrame();

        while (m_state == STATE.CAPTURING)
        {
            yield return wait;

            // 隠した（COVERING になった）フレームの画面は撮らない
            if (m_state != STATE.CAPTURING) yield break;

            if (m_capture == null || m_capture.width != Screen.width || m_capture.height != Screen.height)
            {
                ReleaseCapture();
                m_capture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                m_capture.Create();
            }

            ScreenCapture.CaptureScreenshotIntoRenderTexture(m_capture);
            m_hasCapture = true;
        }
    }

    void ReleaseCapture()
    {
        if (m_capture != null)
        {
            m_capture.Release();
            Destroy(m_capture);
            m_capture = null;
        }

        m_hasCapture = false;
    }

    //==================================================
    // 隠す → 板が通り抜ける
    //==================================================

    void Cover()
    {
        m_state = STATE.COVERING;
        IsPlaying = true;

        CreateOverlay();

        if (m_hasCapture)
        {
            // 止めた画面（片付け前）を出す
            m_snapshot.texture = m_capture;
            m_snapshot.color = Color.white;

            // DirectX などでは上下が逆さまに撮れるので、ひっくり返して出す
            m_snapshot.uvRect = SystemInfo.graphicsUVStartsAtTop
                ? new Rect(0f, 1f, 1f, -1f)
                : new Rect(0f, 0f, 1f, 1f);

            // 板はまだ画面の左の外
            m_panel.anchoredPosition = new Vector2(-Screen.width, 0f);
        }
        else
        {
            // 撮れていなかったときは、黒い板で全部隠しておく
            m_snapshot.color = Color.clear;
            m_panel.anchoredPosition = Vector2.zero;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (m_state == STATE.COVERING && mode == LoadSceneMode.Single)
        {
            StartCoroutine(Sweep());
        }
    }

    IEnumerator Sweep()
    {
        m_state = STATE.SWEEPING;

        // 新しいシーンの最初の画面ができるまで 1 フレーム待つ
        yield return null;
        Canvas.ForceUpdateCanvases();

        RectTransform canvasRect = m_canvasObject.GetComponent<RectTransform>();
        float duration = Mathf.Max(0.1f, m_moveDuration) * 2f;

        // 最初から板で隠していたときは、真ん中から通り抜ける
        bool startFromCenter = !m_hasCapture;
        double startTime = Time.unscaledTimeAsDouble - (startFromCenter ? duration * 0.5f : 0f);

        while (true)
        {
            float progress = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - startTime) / duration);
            float width = canvasRect.rect.width;

            m_panel.anchoredPosition = new Vector2(Mathf.Lerp(-width, width, progress), 0f);

            // 板が画面を覆いきったら、止めた画面は消す（その先は新しいシーンが見える）
            if (progress >= 0.5f)
            {
                m_snapshot.color = Color.clear;
            }

            if (progress >= 1f) break;

            yield return null;
        }

        DestroyOverlay();
        ReleaseCapture();

        m_state = STATE.IDLE;
        IsPlaying = false;
    }

    //==================================================
    // 画面の一番手前に出す物（劉さんのものと同じ作り）
    //==================================================

    void CreateOverlay()
    {
        DestroyOverlay();

        m_canvasObject = new GameObject("ResultTransitionCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        m_canvasObject.transform.SetParent(transform, false);

        Canvas canvas = m_canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;

        GameObject snapshotObject = new GameObject("PreviousScreen", typeof(RectTransform), typeof(RawImage));
        snapshotObject.transform.SetParent(m_canvasObject.transform, false);
        Stretch(snapshotObject.GetComponent<RectTransform>());
        m_snapshot = snapshotObject.GetComponent<RawImage>();
        m_snapshot.raycastTarget = true;

        GameObject panelObject = new GameObject("TransitionPanel", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        panelObject.transform.SetParent(m_canvasObject.transform, false);
        panelObject.GetComponent<Image>().color = Color.black;
        m_panel = panelObject.GetComponent<RectTransform>();
        Stretch(m_panel);

        if (m_transitionImage != null)
        {
            GameObject imageObject = new GameObject("TransitionImage", typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(m_panel, false);

            Image image = imageObject.GetComponent<Image>();
            image.sprite = m_transitionImage;
            image.color = Color.white;
            image.preserveAspect = false;
            image.raycastTarget = false;
            Stretch(imageObject.GetComponent<RectTransform>());

            AspectRatioFitter fitter = imageObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = m_transitionImage.rect.width / m_transitionImage.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }
    }

    void DestroyOverlay()
    {
        if (m_canvasObject != null)
        {
            Destroy(m_canvasObject);
            m_canvasObject = null;
        }
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }
}
