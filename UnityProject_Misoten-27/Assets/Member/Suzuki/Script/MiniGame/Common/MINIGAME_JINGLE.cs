using System.Collections.Generic;
using Sawada.Cordex;
using UnityEngine;
using UnityEngine.SceneManagement;

//==================================================
// ミニゲーム共通の音（通信で遊ぶとき）
//   ・カウントダウン（3, 2, 1, スタート）… ミニゲームが始まる前のカウントダウンで鳴らす
//     （音の「スタート」がちょうどミニゲーム開始に重なるように合わせる）
//   ・ゲームクリア … ミニゲームをクリアしたとき
//
// ・自分のプレイヤーが遊んでいるミニゲームだけ鳴らす
// ・どのミニゲームでも鳴る（澤田さんの通信のミニゲームの状態を見ている）
//
// ■ 置き場所
//   ConnectScene の TitleLobbyFlow と同じオブジェクト（シーンをまたいで残る）
//==================================================
public class MINIGAME_JINGLE : MonoBehaviour
{
    [Header("カウントダウン")]
    [SerializeField] private AudioClip m_countDown;
    [SerializeField, Range(0f, 1f)] private float m_countDownVolume = 0.9f;

    [Tooltip("カウントダウンの音の中で「スタート」が鳴る時間（秒）。ミニゲーム開始とここが重なるように鳴らす")]
    [SerializeField] private float m_countDownStartAt = 3f;

    [Header("ゲームクリア")]
    [SerializeField] private AudioClip m_gameClear;
    [SerializeField, Range(0f, 1f)] private float m_gameClearVolume = 1f;

    private NetworkTestSession m_session;
    private AudioSource m_source;
    private AudioListener m_listener;
    private float m_listenerUntil;

    // ミニゲーム（の回）ごとに、最後に見た段階
    private readonly Dictionary<int, NetworkTestSession.MiniGamePhase> m_lastPhase =
        new Dictionary<int, NetworkTestSession.MiniGamePhase>();

    void Awake()
    {
        m_source = gameObject.AddComponent<AudioSource>();
        m_source.playOnAwake = false;
        m_source.spatialBlend = 0f;
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Unsubscribe();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Unsubscribe();
        m_lastPhase.Clear();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            m_session = root.GetComponentInChildren<NetworkTestSession>(true);

            if (m_session != null) break;
        }

        if (m_session != null)
        {
            m_session.MiniGameStateChanged += OnMiniGameStateChanged;
        }
    }

    void Unsubscribe()
    {
        if (m_session != null)
        {
            m_session.MiniGameStateChanged -= OnMiniGameStateChanged;
            m_session = null;
        }
    }

    void OnMiniGameStateChanged(NetworkTestSession.MiniGamePacket packet)
    {
        if (packet == null || m_session == null) return;

        // 自分のプレイヤーが遊んでいるミニゲームだけ
        if (packet.m_player != m_session.LocalMiniGamePlayerId) return;

        // 同じ段階の知らせは何度も届くので、段階が変わったときだけ
        NetworkTestSession.MiniGamePhase last;
        bool hasLast = m_lastPhase.TryGetValue(packet.m_session, out last);

        if (hasLast && last == packet.m_phase) return;

        m_lastPhase[packet.m_session] = packet.m_phase;

        if (packet.m_phase == NetworkTestSession.MiniGamePhase.Countdown)
        {
            PlayCountDown(packet.m_remaining > 0f ? packet.m_remaining : packet.m_duration);
        }
        else if (packet.m_phase == NetworkTestSession.MiniGamePhase.Result && packet.m_clear)
        {
            Play(m_gameClear, m_gameClearVolume, 0f);
        }
    }

    // remaining：ミニゲーム開始までの残り時間（秒）
    void PlayCountDown(float remaining)
    {
        if (m_countDown == null) return;

        float wait = remaining - m_countDownStartAt;

        if (wait >= 0f)
        {
            // 少し待ってから鳴らす（「スタート」がちょうど開始に重なる）
            Play(m_countDown, m_countDownVolume, wait);
        }
        else
        {
            // 残りが短いときは、途中から鳴らす
            Play(m_countDown, m_countDownVolume, 0f, Mathf.Min(-wait, m_countDown.length - 0.05f));
        }
    }

    void Play(AudioClip clip, float volume, float delay, float startTime = 0f)
    {
        if (clip == null) return;

        EnsureListener(delay + clip.length - startTime);

        m_source.Stop();
        m_source.clip = clip;
        m_source.volume = volume;
        m_source.time = Mathf.Clamp(startTime, 0f, clip.length - 0.01f);

        if (delay > 0f) m_source.PlayDelayed(delay);
        else m_source.Play();
    }

    // 音を聞く「耳」がどこにも無いと何も聞こえないので、無ければ鳴らしている間だけ自分に付ける
    void EnsureListener(float seconds)
    {
        foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (listener != m_listener && listener.isActiveAndEnabled) return;
        }

        if (m_listener == null) m_listener = gameObject.AddComponent<AudioListener>();

        m_listener.enabled = true;
        m_listenerUntil = Time.unscaledTime + seconds + 0.2f;
    }

    void Update()
    {
        if (m_listener != null && m_listener.enabled && Time.unscaledTime > m_listenerUntil)
        {
            m_listener.enabled = false;
        }
    }
}
