using System.Collections;
using Sawada.Cordex;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//==================================================
// 通信で遊ぶときのシーン切り替えのトランジション
//   ・タイトル（全員の準備OK） → ゲーム
//   ・ゲーム終了 → リザルト
//
// 劉さんのタイル演出（LIU_TILE_TRANSITION）と同じ見た目
//   （直前の画面をそのまま止めて出す → タイルがパタパタと画面を覆い、真ん中に「まちスク」のロゴ
//     → 新しいシーンの準備ができたら、タイルが飛んでいって新しいシーンが見える）
//   タイルの描画は劉さんの LIU_TILE_GRID をそのまま使っている（劉さんのファイルは変更していない）
//
// ■ なぜ劉さんの LIU_TILE_TRANSITION をそのまま使わないか
//   通信で遊ぶときは、澤田さんの通信（TitleLobbyFlow）がシーンを読み込むため
//
// ■ タイトル → ゲーム
//   読み込みが始まったら、その時のタイトルの画面を止めて出す。
//   タイルで画面を覆い、全員の読み込みが終わってゲームが始まったら、タイルが開いてゲームが見える
//
// ■ ゲーム終了 → リザルト
//   読み込む直前にゲーム（プレイヤーなど）が片付けられてしまうので、
//   タイムアップしてからは毎フレーム画面を撮っておき、
//   片付けられた瞬間に「1 つ前の（片付け前の）画面」を出して隠す
//
//   タイルが開いてカメラ演出が終わるまでは、ゲームの時間を止めておく
//
// ■ 置き場所
//   ConnectScene の TitleLobbyFlow と同じオブジェクト（シーンをまたいで残る）
//==================================================
public class NETWORK_TRANSITION : MonoBehaviour
{
    [Header("タイル演出（劉さんの LIU_TILE_TRANSITION と同じ設定）")]
    [Tooltip("画面が完全に隠れると小さく出現するロゴ")]
    [SerializeField] private Sprite m_logo;

    [Tooltip("縦のタイル数。横の枚数は画面の縦横比に合わせる")]
    [SerializeField, Range(4, 12)] private int m_rows = 7;

    [SerializeField, Range(0.5f, 1.1f)] private float m_logoScale = 1f;

    [Tooltip("タイルが画面を覆うまでの時間（秒）")]
    [SerializeField, Min(0.1f)] private float m_coverSeconds = 0.43f;

    [Tooltip("ロゴがポンッと出る時間（秒）")]
    [SerializeField, Min(0.05f)] private float m_popSeconds = 0.16f;

    [Tooltip("ロゴを見せておく最低の時間（秒）")]
    [SerializeField, Range(0.2f, 0.3f)] private float m_holdSeconds = 0.25f;

    [Tooltip("タイルが開くまでの時間（秒）")]
    [SerializeField, Min(0.1f)] private float m_revealSeconds = 0.43f;

    [Tooltip("タイトル → ゲームで、全員の読み込みを待つ最長の時間（秒）。過ぎたら板を抜く")]
    [SerializeField] private float m_maxWaitForStart = 30f;

    [Header("ゲーム開始前のカメラ演出（鈴木のゲームシーンの GAME_INTRO と同じ動き）")]
    [Tooltip("板が抜けたあと、フィールドを見下ろす → 自分のキャラへ寄る、の演出を流す")]
    [SerializeField] private bool m_playIntro = true;

    [Tooltip("見下ろす中心を、この名前のオブジェクト（の見た目全体）の真ん中にする。シーンの中のどの深さにあってもよい\n（本番のマップは Map の下の Ground。Map ごとだと遠くの海（Ocean）まで入ってしまう）")]
    [SerializeField] private string m_centerObjectName = "Ground";

    [Tooltip("見下ろす中心をこの名前のオブジェクト（街の真ん中のタワー）にする。空欄なら上のマップの真ん中\n（広さ＝カメラの距離は、上のマップから決める）")]
    [SerializeField] private string m_landmarkObjectName = "Regular_Building_TwistedTower_Large";

    [Tooltip("ON：見下ろす中心を下の位置にする（マップから自動で決めない）")]
    [SerializeField] private bool m_useCustomCenter = false;
    [SerializeField] private Vector3 m_customCenter = Vector3.zero;

    [Tooltip("見下ろしの時間（秒）")]
    [SerializeField] private float m_overviewTime = 4f;

    [Tooltip("見下ろす角度。90 で真上から")]
    [Range(10f, 90f)]
    [SerializeField] private float m_pitch = 60f;

    [Tooltip("中心からカメラまでの距離（開始時）。マップの半径の何倍か")]
    [SerializeField] private float m_introStartRate = 0.8f;

    [Tooltip("中心からカメラまでの距離（終了時）。マップの半径の何倍か。開始より大きいと引いていく")]
    [SerializeField] private float m_introEndRate = 1.4f;

    [Tooltip("見下ろしのときの画角（プレイヤーのカメラは 30 と狭いので、広めにして街全体を入れる）。寄るときにプレイヤーのカメラの画角へ戻る")]
    [SerializeField] private float m_introFov = 50f;

    [Tooltip("見下ろし中にぐるっと回る角度。0 で回らない")]
    [SerializeField] private float m_spinAngle = 40f;

    [Tooltip("中心と広さを決めるときに、これより大きい物（海の板など）は入れない（m）")]
    [SerializeField] private float m_ignoreLargerThan = 400f;

    [Tooltip("自分のキャラに寄るまでの時間（秒）")]
    [SerializeField] private float m_zoomInTime = 2f;

    [Tooltip("自分のキャラのカメラが出てくるのを待つ最長の時間（秒）。出てこなければ演出は飛ばす")]
    [SerializeField] private float m_waitCameraTime = 3f;

    // トランジション中か（リザルトはこれが終わるまで演出を待つ）
    public static bool IsPlaying { get; private set; }

    enum STATE
    {
        IDLE,       // 何もしていない
        CAPTURING,  // タイムアップ：毎フレーム画面を撮っている
        COVERING,   // 止めた画面で隠して、次のシーンの読み込みを待っている
        SWEEPING,   // 板が通り抜けている
    }

    enum KIND
    {
        TO_GAME,
        TO_RESULT,
        TO_TITLE,   // リザルト → タイトル（先にタイルで覆ってから、シーンを読み込む）
    }

    private static NETWORK_TRANSITION s_instance;

    // リザルト → タイトル：タイルで画面を覆いきってから load を呼ぶ（load の中でシーンを読み込む）
    // 戻り値：トランジションを始めたか（false なら呼んだ側でそのまま読み込む）
    public static bool CoverThen(System.Action load)
    {
        if (s_instance == null || !s_instance.isActiveAndEnabled || load == null) return false;
        if (s_instance.m_state != STATE.IDLE) return false;

        s_instance.StartCoroutine(s_instance.CoverThenLoad(load));
        return true;
    }

    IEnumerator CoverThenLoad(System.Action load)
    {
        m_kind = KIND.TO_TITLE;
        m_hasCapture = false;
        m_state = STATE.COVERING;
        IsPlaying = true;

        CreateOverlay();
        m_snapshot.color = Color.clear;

        // 今の画面の上から、タイルで覆う
        yield return CoverTiles(true);

        // 覆いきったら読み込む（読み込みが終わると OnSceneLoaded → タイルが開く）
        load();

        // 念のため：シーンが切り替わらなかったら、タイルを開いて元に戻す
        float start = Time.unscaledTime;

        while (m_state == STATE.COVERING && Time.unscaledTime - start < 10f) yield return null;

        if (m_state == STATE.COVERING)
        {
            Debug.LogWarning("NETWORK_TRANSITION：タイトルへ戻れなかったので、タイルを開きます");
            yield return RevealTiles();
            DestroyOverlay();
            m_state = STATE.IDLE;
            IsPlaying = false;
        }
    }

    private STATE m_state = STATE.IDLE;
    private KIND m_kind;
    private NetworkTestSession m_session;
    private Scene m_sessionScene;
    private bool m_wasLoading;

    private RenderTexture m_capture;
    private bool m_hasCapture;

    // ゲーム開始を止めているか（板が抜けきるまで Time.timeScale = 0）
    private bool m_isHolding;
    private float m_heldTimeScale = 1f;

    private GameObject m_canvasObject;
    private RawImage m_snapshot;
    private LIU_TILE_GRID m_grid;
    private Image m_logoImage;
    private bool m_covered;
    private float m_coveredTime;

    void OnEnable()
    {
        s_instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;

        // 澤田さんの TitleLobbyFlow に「シーンを有効にしてよいか」を教える
        TitleLobbyFlow.SuzukiActivationGate = CanActivateScene;
    }

    // 新しいシーンを有効にしてよいか（有効にする瞬間に画面が固まるので、タイルで覆いきるまで待ってもらう）
    bool CanActivateScene(string sceneName)
    {
        // トランジション中：タイルが覆いきってロゴが出ていれば OK
        if (m_state == STATE.COVERING) return m_covered;

        if (m_state == STATE.SWEEPING) return true;

        // まだトランジションが始まっていないが、これから始まる読み込み（ゲーム・リザルト）は、始まるまで待ってもらう
        TitleLobbyFlow flow = TitleLobbyFlow.Current;

        if (flow != null && (sceneName == flow.GameSceneName || sceneName == flow.ResultSceneName))
        {
            return false;
        }

        return true;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (TitleLobbyFlow.SuzukiActivationGate == (System.Func<string, bool>)CanActivateScene)
        {
            TitleLobbyFlow.SuzukiActivationGate = null;
        }
        IsPlaying = false;
        ReleaseHold();
    }

    void OnDestroy()
    {
        DestroyIntroCamera();
        ReleaseHold();
        DestroyOverlay();
        ReleaseCapture();
    }

    void LateUpdate()
    {
        TitleLobbyFlow flow = TitleLobbyFlow.Current;

        bool isLoading = flow != null && flow.IsLoading;
        bool startedLoading = isLoading && !m_wasLoading;
        m_wasLoading = isLoading;

        switch (m_state)
        {
            case STATE.IDLE:
            {
                // タイトル → ゲーム：ゲームの読み込みが始まった（まだタイトルにいる）
                if (startedLoading && SceneManager.GetActiveScene().name == flow.LobbySceneName)
                {
                    m_kind = KIND.TO_GAME;
                    m_state = STATE.COVERING;
                    IsPlaying = true;
                    StartCoroutine(CaptureThenCover());
                    break;
                }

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
                    m_kind = KIND.TO_RESULT;
                    Cover();
                }
                break;
            }

            case STATE.CAPTURING:
                // 澤田さんの通信がゲームを片付けて、リザルトを読み込み始めた
                //   → 同じフレームのうちに「1 つ前の画面」を出して隠す（LateUpdate なので描かれる前に間に合う）
                if (IsMovingToResult(flow))
                {
                    m_kind = KIND.TO_RESULT;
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
    // 画面を撮る（フレームの最後に、描き終わった画面を RenderTexture へ）
    //==================================================

    void CaptureNow()
    {
        if (m_capture == null || m_capture.width != Screen.width || m_capture.height != Screen.height)
        {
            ReleaseCapture();
            m_capture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            m_capture.Create();
        }

        ScreenCapture.CaptureScreenshotIntoRenderTexture(m_capture);
        m_hasCapture = true;
    }

    // ゲーム終了：タイムアップのあいだ毎フレーム撮る
    IEnumerator CaptureLoop()
    {
        WaitForEndOfFrame wait = new WaitForEndOfFrame();

        while (m_state == STATE.CAPTURING)
        {
            yield return wait;

            // 隠した（COVERING になった）フレームの画面は撮らない
            if (m_state != STATE.CAPTURING) yield break;

            CaptureNow();
        }
    }

    // タイトル → ゲーム：今の画面を 1 回撮って、止めて出す
    IEnumerator CaptureThenCover()
    {
        m_hasCapture = false;

        yield return new WaitForEndOfFrame();

        CaptureNow();
        Cover();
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
            // 止めた画面を出す
            m_snapshot.texture = m_capture;
            m_snapshot.color = Color.white;

            // DirectX などでは上下が逆さまに撮れるので、ひっくり返して出す
            m_snapshot.uvRect = SystemInfo.graphicsUVStartsAtTop
                ? new Rect(0f, 1f, 1f, -1f)
                : new Rect(0f, 0f, 1f, 1f);

        }
        else
        {
            m_snapshot.color = Color.clear;
        }

        // タイルで覆う（撮れていなかったときは、すぐに全部覆う）
        StartCoroutine(CoverTiles(m_hasCapture));
    }

    // タイルがパタパタと画面を覆う → ロゴがポンッと出る
    IEnumerator CoverTiles(bool animate)
    {
        m_covered = false;

        if (animate)
        {
            float elapsed = 0f;
            float cover = Mathf.Max(0.1f, m_coverSeconds);

            while (elapsed < cover && m_grid != null)
            {
                m_grid.Draw(elapsed / cover, false);
                yield return null;
                elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            }
        }

        if (m_grid == null) yield break;

        m_grid.Draw(1f, false);

        // 全部覆ったので、止めた画面はもういらない
        if (m_snapshot != null) m_snapshot.color = Color.clear;

        SetLogo(0.48f, 1f);
        yield return null;

        if (animate)
        {
            float elapsed = 0f;
            float pop = Mathf.Max(0.05f, m_popSeconds);

            while (elapsed < pop && m_grid != null)
            {
                float t = elapsed / pop - 1f;
                SetLogo(1f + 0.52f * t * t * (2.7f * t + 1.7f), 1f);
                yield return null;
                elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            }
        }

        SetLogo(1f, 1f);

        m_covered = true;
        m_coveredTime = Time.unscaledTime;
    }

    // タイルが飛んでいって、新しいシーンが見える
    IEnumerator RevealTiles()
    {
        float elapsed = 0f;
        float reveal = Mathf.Max(0.1f, m_revealSeconds);

        while (elapsed < reveal && m_grid != null)
        {
            float progress = elapsed / reveal;
            float fade = Mathf.SmoothStep(0f, 1f, progress / 0.22f);

            SetLogo(1f - fade * 0.4f, 1f - fade);
            m_grid.Draw(progress, true);

            yield return null;
            elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
        }
    }

    void SetLogo(float scale, float alpha)
    {
        if (m_logoImage == null) return;

        m_logoImage.enabled = m_logo != null && alpha > 0f;
        m_logoImage.color = new Color(1f, 1f, 1f, alpha);
        m_logoImage.rectTransform.localScale = Vector3.one * (m_logoScale * scale);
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

        // タイトル → ゲームで、まだ止めた画面を出す前だったとき
        while (m_canvasObject == null) yield return null;

        // タイルが画面を覆いきるまで待つ
        while (!m_covered) yield return null;

        // タイトル → ゲーム：全員の読み込みが終わってゲームが始まるまで、板で隠したまま待つ
        if (m_kind == KIND.TO_GAME)
        {
            float waitStart = Time.unscaledTime;

            while (TitleLobbyFlow.Current != null &&
                   TitleLobbyFlow.Current.IsLoading &&
                   Time.unscaledTime - waitStart < m_maxWaitForStart)
            {
                yield return null;
            }

            // ゲームが始まった：板が抜けて、カメラ演出が終わるまで、ゲームの時間を止めておく
            //   （制限時間・プレイヤーの動きなどが進まない。Host の制限時間が止まるので全員そろう）
            Hold();

            // ゲームの最初の画面ができるまで少しだけ待つ
            yield return null;

            // 自分のキャラのカメラが出てくるのを待って、見下ろしの最初の位置にしておく
            if (m_playIntro)
            {
                yield return PrepareIntro();
            }
        }

        // ロゴを最低限見せてから、タイルを開く
        float holdLeft = Mathf.Clamp(m_holdSeconds, 0.2f, 0.3f) - (Time.unscaledTime - m_coveredTime);
        if (holdLeft > 0f) yield return new WaitForSecondsRealtime(holdLeft);

        yield return null;
        Canvas.ForceUpdateCanvases();

        yield return RevealTiles();

        DestroyOverlay();

        // カメラ演出（見下ろし → 自分のキャラへ寄る）
        if (m_kind == KIND.TO_GAME && m_introCamera != null)
        {
            yield return PlayIntro();
        }

        // ゲーム開始
        ReleaseHold();

        DestroyOverlay();
        ReleaseCapture();

        m_state = STATE.IDLE;
        IsPlaying = false;
    }

    //==================================================
    // ゲーム開始前のカメラ演出（GAME_INTRO と同じ動き。ゲームの時間は止まっているので、実時間で動かす）
    //==================================================

    private Camera m_playerCamera;
    private Camera m_introCamera;
    private Vector3 m_introCenter;
    private float m_introRadius = 30f;

    IEnumerator PrepareIntro()
    {
        float start = Time.unscaledTime;

        m_playerCamera = null;

        while (m_playerCamera == null && Time.unscaledTime - start < m_waitCameraTime)
        {
            m_playerCamera = FindLocalPlayerCamera();

            if (m_playerCamera == null) yield return null;
        }

        if (m_playerCamera == null)
        {
            Debug.LogWarning("NETWORK_TRANSITION：自分のキャラのカメラが見つからないので、カメラ演出を飛ばします");
            yield break;
        }

        FindIntroCenter();

        // 演出用のカメラ（プレイヤーのカメラの設定をコピーして、手前に重ねる）
        GameObject cameraObject = new GameObject("IntroCamera（自動作成）");
        SceneManager.MoveGameObjectToScene(cameraObject, SceneManager.GetActiveScene());
        m_introCamera = cameraObject.AddComponent<Camera>();
        m_introCamera.CopyFrom(m_playerCamera);
        m_introCamera.depth = m_playerCamera.depth + 10f;

        ApplyOverview(0f);
    }

    IEnumerator PlayIntro()
    {
        // 1. 見下ろし（ゆっくり回りながら引いていく）
        float timer = 0f;

        while (m_introCamera != null)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(m_overviewTime, 0.01f));

            ApplyOverview(t);

            if (t >= 1f) break;

            yield return null;
        }

        // 2. 自分のキャラのカメラへ寄る
        if (m_introCamera != null && m_playerCamera != null)
        {
            Vector3 fromPosition = m_introCamera.transform.position;
            Quaternion fromRotation = m_introCamera.transform.rotation;
            float fromFov = m_introCamera.fieldOfView;

            timer = 0f;

            while (m_introCamera != null && m_playerCamera != null)
            {
                yield return null;

                timer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(timer / Mathf.Max(m_zoomInTime, 0.01f));
                float eased = Mathf.SmoothStep(0f, 1f, t);

                Transform target = m_playerCamera.transform;

                m_introCamera.transform.SetPositionAndRotation(
                    Vector3.Lerp(fromPosition, target.position, eased),
                    Quaternion.Slerp(fromRotation, target.rotation, eased));
                m_introCamera.fieldOfView = Mathf.Lerp(fromFov, m_playerCamera.fieldOfView, eased);

                if (t >= 1f) break;
            }
        }

        // 3. 演出用カメラを消す → プレイヤーのカメラの映像に切り替わる
        DestroyIntroCamera();
    }

    void DestroyIntroCamera()
    {
        if (m_introCamera != null)
        {
            Destroy(m_introCamera.gameObject);
            m_introCamera = null;
        }
    }

    // 見下ろしのカメラ位置（t = 0 開始 ～ 1 終了）
    void ApplyOverview(float t)
    {
        if (m_introCamera == null || m_playerCamera == null) return;

        // 引きは最初に速く、だんだんゆっくりにする
        float eased = 1f - (1f - t) * (1f - t);

        float distance = m_introRadius * Mathf.Lerp(m_introStartRate, m_introEndRate, eased);

        // 見下ろしの終わりに、プレイヤーのカメラと同じ向きになるように回す（寄るときに自然に見える）
        float yaw = m_playerCamera.transform.eulerAngles.y - m_spinAngle * (1f - eased);
        Quaternion rotation = Quaternion.Euler(m_pitch, yaw, 0f);

        m_introCamera.transform.SetPositionAndRotation(m_introCenter - rotation * Vector3.forward * distance, rotation);
        m_introCamera.fieldOfView = m_introFov;
    }

    // この PC のプレイヤーのカメラ
    Camera FindLocalPlayerCamera()
    {
        NetworkTestSession session = FindSession();

        if (session != null)
        {
            PlayerScore score = session.LocalMiniGamePlayerScore;
            Camera camera = score != null ? score.GetPlayerCamera() : null;

            if (camera != null && camera.isActiveAndEnabled) return camera;
        }

        return null;
    }

    // 見下ろす中心と広さ（マップの見た目全体から決める）
    void FindIntroCenter()
    {
        m_introRadius = 30f;
        m_introCenter = m_playerCamera != null ? m_playerCamera.transform.position : Vector3.zero;

        Bounds bounds = new Bounds();
        bool hasBounds = false;

        Transform map = FindInScene(m_centerObjectName);

        if (map != null)
        {
            foreach (Renderer renderer in map.GetComponentsInChildren<Renderer>())
            {
                // パーティクルや線などは入れない（広さがおかしくなるため）
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;

                // 海の板などの大きすぎる物も入れない
                Vector3 size = renderer.bounds.size;
                if (Mathf.Max(size.x, size.z) > m_ignoreLargerThan) continue;

                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
        }

        if (hasBounds)
        {
            m_introCenter = bounds.center;
            m_introRadius = Mathf.Max(10f, Mathf.Max(bounds.extents.x, bounds.extents.z));

            Debug.Log("NETWORK_TRANSITION：見下ろしの中心 " + m_introCenter + "／半径 " + m_introRadius.ToString("0") + "（" + m_centerObjectName + " から）");
        }
        else
        {
            Debug.LogWarning("NETWORK_TRANSITION：「" + m_centerObjectName + "」が見つからないので、自分の近くを中心にします");
        }

        // 街の真ん中のタワーの上から見下ろす
        Transform landmark = FindInScene(m_landmarkObjectName);

        if (landmark != null)
        {
            m_introCenter = GetVisualCenter(landmark);
            Debug.Log("NETWORK_TRANSITION：見下ろしの中心を「" + m_landmarkObjectName + "」にしました " + m_introCenter);
        }
        else if (!string.IsNullOrEmpty(m_landmarkObjectName))
        {
            Debug.LogWarning("NETWORK_TRANSITION：「" + m_landmarkObjectName + "」が見つからないので、マップの真ん中を中心にします");
        }

        if (m_useCustomCenter)
        {
            m_introCenter = m_customCenter;
        }
    }

    // 見た目の真ん中（見た目が無ければ位置）
    static Vector3 GetVisualCenter(Transform target)
    {
        Bounds bounds = new Bounds();
        bool hasBounds = false;

        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }

        return hasBounds ? bounds.center : target.position;
    }

    // 今のシーンから名前で探す（どの深さにあってもよい。最初に見つかったもの）
    static Transform FindInScene(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return null;

        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == objectName) return root.transform;

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == objectName) return child;
            }
        }

        return null;
    }

    // ゲームの時間を止める
    void Hold()
    {
        if (m_isHolding) return;

        m_isHolding = true;
        m_heldTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
    }

    // ゲームの時間を戻す
    void ReleaseHold()
    {
        if (!m_isHolding) return;

        m_isHolding = false;
        Time.timeScale = m_heldTimeScale;
    }

    //==================================================
    // 画面の一番手前に出す物（劉さんのものと同じ作り）
    //==================================================

    void CreateOverlay()
    {
        DestroyOverlay();

        m_canvasObject = new GameObject("NetworkTransitionCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        m_canvasObject.transform.SetParent(transform, false);

        Canvas canvas = m_canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;

        GameObject snapshotObject = new GameObject("PreviousScreen", typeof(RectTransform), typeof(RawImage));
        snapshotObject.transform.SetParent(m_canvasObject.transform, false);
        Stretch(snapshotObject.GetComponent<RectTransform>());
        m_snapshot = snapshotObject.GetComponent<RawImage>();
        m_snapshot.raycastTarget = true;

        // タイル（劉さんの LIU_TILE_GRID）
        GameObject gridObject = new GameObject("Panels", typeof(RectTransform), typeof(LIU_TILE_GRID));
        gridObject.transform.SetParent(m_canvasObject.transform, false);
        Stretch(gridObject.GetComponent<RectTransform>());
        m_grid = gridObject.GetComponent<LIU_TILE_GRID>();
        m_grid.Initialize(m_rows, Time.frameCount);
        m_grid.Draw(0f, false);

        // ロゴ（4:3 と 16:9 で高さをそろえる。劉さんと同じ置き方）
        GameObject logoObject = new GameObject("まちスク", typeof(RectTransform), typeof(Image));
        logoObject.transform.SetParent(m_canvasObject.transform, false);
        m_logoImage = logoObject.GetComponent<Image>();
        m_logoImage.sprite = m_logo;
        m_logoImage.preserveAspect = true;
        m_logoImage.raycastTarget = false;

        RectTransform logoRect = m_logoImage.rectTransform;
        logoRect.anchorMin = new Vector2(0.105f, 0.28f);
        logoRect.anchorMax = new Vector2(0.895f, 0.72f);
        logoRect.offsetMin = Vector2.zero;
        logoRect.offsetMax = Vector2.zero;
        m_logoImage.enabled = false;
    }

    void DestroyOverlay()
    {
        if (m_canvasObject != null)
        {
            Destroy(m_canvasObject);
            m_canvasObject = null;
        }

        m_grid = null;
        m_logoImage = null;
        m_snapshot = null;
        m_covered = false;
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
