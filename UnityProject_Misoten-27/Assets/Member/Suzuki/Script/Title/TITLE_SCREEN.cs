using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

//==================================================
// タイトル画面（仕様書版）の表示と、ゲーム開始
//
//   画面上部中央：ゲームのタイトルロゴ
//   画面中央    ：操作案内（いずれかのボタンを押してね！ など）
//   画面下部    ：4人分のプレイヤー待機枠
//   背景        ：タイトル背景（一枚絵）
//
// 「誰が参加・準備OKか」は TITLE_PLAYER_SOURCE から読む
//   ・通信シーンで部屋に入ってから来たとき → m_networkPlayers（TITLE_NETWORK_PLAYERS）
//   ・それ以外（このシーンから直接再生など）→ m_players（TITLE_LOCAL_JOYCON_PLAYERS）
//
// 開始したら、準備OK だったプレイヤーを TITLE_ENTRY に残して、ゲームシーンへ移る
//==================================================
public class TITLE_SCREEN : MonoBehaviour
{
    public const int MAX_PLAYERS = TITLE_PLAYER_SOURCE.MAX_PLAYERS;

    // 1 人分の待機枠
    [System.Serializable]
    public class SLOT
    {
        public RectTransform m_root;
        public Image m_back;
        public Image m_strip;
        public Text m_nameText;
        public Text m_stateText;
        public GameObject m_readyBadge;

        [Tooltip("枠の画像（白。プレイヤー色に染める）")]
        public Image m_frame;

        [Tooltip("横向きの Joy-Con の絵（左右は自動で切り替わる）")]
        public Image m_controller;

        [Tooltip("押すボタンの目印（Joy-Con の絵の子）")]
        public RectTransform m_buttonMark;

        [Tooltip("長押しの進み具合（ボタンのまわりの円）")]
        public Image m_holdRing;
    }

    [Header("プレイヤーの状態（空欄なら同じオブジェクトから探す）")]
    [Tooltip("通信していないとき（この PC の Joy-Con）")]
    [SerializeField] private TITLE_PLAYER_SOURCE m_players;

    [Tooltip("通信の部屋に入っているとき")]
    [SerializeField] private TITLE_NETWORK_PLAYERS m_networkPlayers;

    [Header("シーン")]
    [Tooltip("開始したときに移るシーン（Build Settings に入っている名前）")]
    [SerializeField] private string m_gameSceneName = "Game_11_26_02";

    [Tooltip("シーンが表示されてから入力を受け付けるまで（秒）")]
    [SerializeField] private float m_inputDelay = 0.5f;

    [Header("UI")]
    [SerializeField] private Text m_guideText;
    [SerializeField] private SLOT[] m_slots = new SLOT[MAX_PLAYERS];

    [Tooltip("部屋のコード（通信しているときだけ出る。他の PC の人はこれを入力して参加する）")]
    [SerializeField] private Text m_roomCodeText;

    [Header("文言")]
    [SerializeField] private string m_guideNoController = "Joy-Con を接続してね";
    [SerializeField] private string m_guideWaiting = "いずれかのボタンを長押ししてね！";
    [SerializeField] private string m_guideAllReady = "全員準備OK！ボタンを押してスタート！";
    [SerializeField] private string m_guideAllReadyAuto = "全員準備OK！まもなくスタート！";
    [SerializeField] private string m_youLabel = "あなた";
    [SerializeField] private string m_roomCodeLabel = "ルームコード：";
    [SerializeField] private string m_roomCodeCopyHint = "（C キーでコピー）";
    [SerializeField] private string m_roomCodeCopied = "（コピーしました）";
    [SerializeField] private string m_stateDisconnected = "接続待ち";
    [SerializeField] private string m_stateConnected = "ボタンを長押し";
    [SerializeField] private string m_stateHolding = "そのまま…";
    [SerializeField] private string m_stateReady = "準備OK!";

    [Header("色")]
    [SerializeField] private Color[] m_playerColors =
    {
        new Color(1f, 0.35f, 0.35f),
        new Color(0.35f, 0.6f, 1f),
        new Color(0.4f, 0.9f, 0.45f),
        new Color(1f, 0.85f, 0.25f)
    };

    [Header("Joy-Con の絵（横持ち・SL/SR が上）")]
    [SerializeField] private Sprite m_leftControllerSprite;
    [SerializeField] private Sprite m_rightControllerSprite;

    [Tooltip("押すボタンの位置（絵の中心からのピクセル。縦向きの元画像で測った値）")]
    [SerializeField] private Vector2 m_leftButtonPosition = new Vector2(-3.5f, -140f);   // 左：下ボタン
    [SerializeField] private Vector2 m_rightButtonPosition = new Vector2(16f, 181f);     // 右：X ボタン

    [Header("お試し（見た目の確認用）")]
    [Tooltip("ON：Joy-Con がつながっていなくても、1P から 左・右・左・右 の順に絵を出す")]
    [SerializeField] private bool m_debugAlternateControllers = false;

    [Header("長押しゲージ（Joy-Con の絵がない枠だけ、枠の下に自動で作る）")]
    [SerializeField] private float m_gaugeHeight = 12f;
    [SerializeField] private Color m_gaugeBackColor = new Color(1f, 1f, 1f, 0.15f);

    [SerializeField] private Color m_slotEmptyColor = new Color(0f, 0f, 0f, 0.35f);
    [SerializeField] private Color m_slotJoinedColor = new Color(0f, 0f, 0f, 0.55f);

    [Header("音（任意）")]
    [SerializeField] private AudioSource m_audioSource;
    [SerializeField] private AudioClip m_readySe;
    [SerializeField] private AudioClip m_cancelSe;
    [SerializeField] private AudioClip m_startSe;

    // 準備OK にした瞬間に「ポンッ」と大きくする
    const float PUNCH_TIME = 0.25f;
    const float PUNCH_SCALE = 0.15f;

    private readonly float[] m_punchTimer = new float[MAX_PLAYERS];
    private readonly RectTransform[] m_gauges = new RectTransform[MAX_PLAYERS];
    private readonly Image[] m_gaugeFills = new Image[MAX_PLAYERS];

    private float m_timer;
    private bool m_isStarting;
    private float m_copiedTimer;



    // 澤田追加
    [SerializeField] LIU_TILE_TRANSITION m_tileTransition;


    void Awake()
    {
        if (m_networkPlayers == null)
        {
            m_networkPlayers = GetComponent<TITLE_NETWORK_PLAYERS>();
        }

        // 通信の部屋に入っているなら、通信版を使う
        if (m_networkPlayers != null && TITLE_NETWORK_PLAYERS.IsAvailable)
        {
            m_players = m_networkPlayers;
        }

        if (m_players == null)
        {
            m_players = GetComponent<TITLE_LOCAL_JOYCON_PLAYERS>();
        }

        if (m_players == null)
        {
            Debug.LogError("TITLE_SCREEN: TITLE_PLAYER_SOURCE（TITLE_LOCAL_JOYCON_PLAYERS など）がありません", this);
            enabled = false;
        }
    }

    void OnEnable()
    {
        if (m_players != null) m_players.ReadyChanged += OnReadyChanged;
    }

    void OnDisable()
    {
        if (m_players != null) m_players.ReadyChanged -= OnReadyChanged;
    }

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // タイトルに戻ってきたら、前の参加者は消す
        TITLE_ENTRY.Clear();

        CreateGauges();

        RefreshView();
    }

    void Update()
    {
        if (m_isStarting || GAME_SCENE_LOADER.IsTransitioning)
        {
            return;
        }

        m_timer += Time.unscaledDeltaTime;

        if (m_timer >= m_inputDelay)
        {
            m_players.Tick();

            if (m_players.ConsumeStartRequest() && m_players.IsAllReady)
            {
                StartGame();
            }
        }

        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            if (m_punchTimer[i] > 0f) m_punchTimer[i] -= Time.unscaledDeltaTime;
        }

        UpdateRoomCode();
        RefreshView();
    }

    // 部屋のコードを出す（C キーでコピー）
    void UpdateRoomCode()
    {
        if (m_roomCodeText == null) return;

        string code = m_players.RoomCode;
        bool hasCode = !string.IsNullOrEmpty(code);

        if (m_roomCodeText.gameObject.activeSelf != hasCode)
        {
            m_roomCodeText.gameObject.SetActive(hasCode);
        }

        if (!hasCode) return;

        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            GUIUtility.systemCopyBuffer = code;
            m_copiedTimer = 2f;
        }

        if (m_copiedTimer > 0f) m_copiedTimer -= Time.unscaledDeltaTime;

        string text = m_roomCodeLabel + code + (m_copiedTimer > 0f ? m_roomCodeCopied : m_roomCodeCopyHint);

        if (m_roomCodeText.text != text) m_roomCodeText.text = text;
    }

    void OnReadyChanged(int index, bool isReady)
    {
        if (index < 0 || index >= MAX_PLAYERS) return;

        if (isReady)
        {
            m_punchTimer[index] = PUNCH_TIME;
            PlaySe(m_readySe);
        }
        else
        {
            PlaySe(m_cancelSe);
        }
    }

    void StartGame()
    {
        m_isStarting = true;

        TITLE_ENTRY.Save(m_players);

        PlaySe(m_startSe);

        //GAME_SCENE_LOADER.Load(m_gameSceneName); 澤田
        m_tileTransition.LoadScene(m_gameSceneName);
    }

    //==================================================
    // 表示
    //==================================================

    void RefreshView()
    {
        if (m_players == null) return;

        // 中央の案内（ゆっくり点滅）
        if (m_guideText != null)
        {
            string guide =
                m_players.JoinedCount == 0 ? m_guideNoController :
                m_players.IsAllReady ? (m_players.StartsAutomatically ? m_guideAllReadyAuto : m_guideAllReady) :
                m_guideWaiting;

            if (m_guideText.text != guide) m_guideText.text = guide;

            Color color = m_guideText.color;
            color.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f));
            m_guideText.color = color;
        }

        // 待機枠
        for (int i = 0; i < m_slots.Length && i < MAX_PLAYERS; i++)
        {
            SLOT slot = m_slots[i];

            if (slot == null) continue;

            bool isJoined = m_players.IsJoined(i);
            bool isReady = m_players.IsReady(i);
            Color playerColor = i < m_playerColors.Length ? m_playerColors[i] : Color.white;

            if (slot.m_back != null)
            {
                slot.m_back.color = isJoined ? m_slotJoinedColor : m_slotEmptyColor;
            }

            if (slot.m_strip != null)
            {
                slot.m_strip.color = isJoined
                    ? playerColor
                    : new Color(playerColor.r, playerColor.g, playerColor.b, 0.2f);
            }

            if (slot.m_frame != null)
            {
                slot.m_frame.color = isJoined ? playerColor : new Color(0.45f, 0.47f, 0.55f, 1f);
            }

            if (slot.m_nameText != null)
            {
                // 枠の画像があるときは、色の付いた見出しの上に白い文字
                slot.m_nameText.color = slot.m_frame != null
                    ? (isJoined ? Color.white : new Color(1f, 1f, 1f, 0.6f))
                    : (isJoined ? playerColor : new Color(1f, 1f, 1f, 0.3f));
            }

            UpdateController(slot, i, isJoined, isReady, playerColor);

            if (slot.m_stateText != null)
            {
                string state = m_players.GetStateText(i);

                float hold = m_players.GetHoldProgress(i);

                if (state == null)
                {
                    state = !isJoined ? m_stateDisconnected :
                            isReady ? m_stateReady :
                            hold > 0f ? m_stateHolding :
                            m_stateConnected;
                }

                // 自分の枠には「あなた」
                if (isJoined && i == m_players.LocalPlayerIndex)
                {
                    state = m_youLabel + "：" + state;
                }

                if (slot.m_stateText.text != state) slot.m_stateText.text = state;

                slot.m_stateText.color = isReady ? playerColor : new Color(1f, 1f, 1f, isJoined ? 0.9f : 0.35f);
            }

            // 長押しゲージ
            if (m_gauges[i] != null)
            {
                float hold = isJoined && !isReady ? m_players.GetHoldProgress(i) : 0f;

                if (m_gauges[i].gameObject.activeSelf != hold > 0f) m_gauges[i].gameObject.SetActive(hold > 0f);

                m_gaugeFills[i].rectTransform.anchorMax = new Vector2(hold, 1f);
                m_gaugeFills[i].color = playerColor;
            }

            if (slot.m_readyBadge != null && slot.m_readyBadge.activeSelf != isReady)
            {
                slot.m_readyBadge.SetActive(isReady);
            }

            if (slot.m_root != null)
            {
                float t = Mathf.Clamp01(m_punchTimer[i] / PUNCH_TIME);
                slot.m_root.localScale = Vector3.one * (1f + PUNCH_SCALE * Mathf.Sin(t * Mathf.PI));
            }
        }
    }

    // Joy-Con の絵：つながっていて、まだ準備OK でない人に、押すボタンを光らせて出す
    void UpdateController(SLOT slot, int index, bool isJoined, bool isReady, Color playerColor)
    {
        if (slot.m_controller == null) return;

        int side = isJoined && !isReady ? m_players.GetControllerSide(index) : -1;

        // お試し：1P から左右交互
        if (m_debugAlternateControllers && !isReady)
        {
            side = index % 2 == 0 ? 0 : 1;
        }
        Sprite sprite = side == 0 ? m_leftControllerSprite : side == 1 ? m_rightControllerSprite : null;
        bool isVisible = sprite != null;

        if (slot.m_controller.gameObject.activeSelf != isVisible)
        {
            slot.m_controller.gameObject.SetActive(isVisible);
        }

        if (!isVisible) return;

        if (slot.m_controller.sprite != sprite)
        {
            slot.m_controller.sprite = sprite;
            slot.m_controller.SetNativeSize();

            // 左は左に 90 度、右は右に 90 度回すと、SL・SR が上に来る
            slot.m_controller.rectTransform.localRotation = Quaternion.Euler(0f, 0f, side == 0 ? 90f : -90f);
        }

        float hold = m_players.GetHoldProgress(index);

        if (slot.m_buttonMark != null)
        {
            slot.m_buttonMark.anchoredPosition = side == 0 ? m_leftButtonPosition : m_rightButtonPosition;

            // ゆっくり脈打つ（長押し中は大きめで止める）
            float pulse = hold > 0f ? 1.25f : 1f + 0.18f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            slot.m_buttonMark.localScale = Vector3.one * pulse;

            Graphic mark = slot.m_buttonMark.GetComponent<Graphic>();

            if (mark != null)
            {
                Color c = playerColor;
                c.a = hold > 0f ? 0.95f : 0.55f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
                mark.color = c;
            }
        }

        if (slot.m_holdRing != null)
        {
            slot.m_holdRing.rectTransform.anchoredPosition = side == 0 ? m_leftButtonPosition : m_rightButtonPosition;
            slot.m_holdRing.fillAmount = hold;
            slot.m_holdRing.color = new Color(1f, 1f, 1f, 0.95f);
        }
    }

    // Joy-Con の絵がない枠の下に、長押しゲージを作る（左から伸びる）
    void CreateGauges()
    {
        for (int i = 0; i < m_slots.Length && i < MAX_PLAYERS; i++)
        {
            SLOT slot = m_slots[i];

            if (slot == null || slot.m_back == null || slot.m_controller != null) continue;

            var back = new GameObject("HoldGauge", typeof(RectTransform));
            back.transform.SetParent(slot.m_back.transform, false);
            var backImage = back.AddComponent<Image>();
            backImage.color = m_gaugeBackColor;
            backImage.raycastTarget = false;

            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = new Vector2(0.08f, 0f);
            backRect.anchorMax = new Vector2(0.92f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 14f);
            backRect.sizeDelta = new Vector2(0f, m_gaugeHeight);

            var fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(back.transform, false);
            var fillImage = fill.AddComponent<Image>();
            fillImage.raycastTarget = false;

            var fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            back.SetActive(false);

            m_gauges[i] = backRect;
            m_gaugeFills[i] = fillImage;
        }
    }

    void PlaySe(AudioClip clip)
    {
        if (m_audioSource != null && clip != null)
        {
            m_audioSource.PlayOneShot(clip);
        }
    }
}
