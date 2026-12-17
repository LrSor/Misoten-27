using UnityEngine;

//==================================================
// 「漂流サルベージ」の BGM と SE
//
// ・ミニゲーム中だけ BGM と環境音を流す（フェードイン・フェードアウト）
// ・SE は SALVAGE_GAME から呼ぶ
//     ウキ着水 … 投げたうきが海に着いたとき
//     食いつき … 「！」（引っかかった）とき
//     糸切れ   … 糸が切れた・逃げられたとき
// ・リール巻き上げ … 巻いている間くり返す（回す速さで音量と高さが変わる）
// ・ピンチ警告     … 巻いている間、糸の張りが強いときにくり返す
// ・通信中は、自分のプレイヤーが遊んでいるときだけ鳴らす（SALVAGE_GAME が決める）
// ・音は全部 2D（どこにいても同じ大きさで聞こえる）
//==================================================
public class SALVAGE_SOUND : MonoBehaviour
{
    [Header("BGM（くり返し）")]
    [SerializeField] private AudioClip m_bgm;
    [SerializeField, Range(0f, 1f)] private float m_bgmVolume = 0.6f;
    [SerializeField] private AudioClip m_ambient;
    [SerializeField, Range(0f, 1f)] private float m_ambientVolume = 0.5f;
    [Tooltip("BGM のフェードの時間（秒）")]
    [SerializeField] private float m_fadeTime = 0.6f;

    [Header("SE")]
    [SerializeField] private AudioClip m_castLand;
    [SerializeField, Range(0f, 1f)] private float m_castLandVolume = 0.9f;
    [SerializeField] private AudioClip m_bite;
    [SerializeField, Range(0f, 1f)] private float m_biteVolume = 1f;
    [SerializeField] private AudioClip m_lost;
    [SerializeField, Range(0f, 1f)] private float m_lostVolume = 1f;

    [Header("巻いている間（くり返し）")]
    [SerializeField] private AudioClip m_reel;
    [SerializeField, Range(0f, 1f)] private float m_reelVolume = 0.8f;
    [Tooltip("回す速さが 0 → 1 のときの音の高さ")]
    [SerializeField] private Vector2 m_reelPitch = new Vector2(0.85f, 1.25f);
    [SerializeField] private AudioClip m_warning;
    [SerializeField, Range(0f, 1f)] private float m_warningVolume = 0.8f;
    [Tooltip("糸の張り（0～1）がこれ以上でピンチ警告を鳴らす")]
    [SerializeField, Range(0f, 1f)] private float m_warningTension = 0.55f;

    private AudioSource m_bgmSource;
    private AudioSource m_ambientSource;
    private AudioSource m_seSource;
    private AudioSource m_reelSource;
    private AudioSource m_warningSource;
    private AudioListener m_listener;

    private bool m_isPlaying;     // ミニゲーム中か
    private float m_fade;         // BGM の大きさ（0～1）

    void Awake()
    {
        m_bgmSource = CreateSource(m_bgm, true);
        m_ambientSource = CreateSource(m_ambient, true);
        m_seSource = CreateSource(null, false);
        m_reelSource = CreateSource(m_reel, true);
        m_warningSource = CreateSource(m_warning, true);
    }

    AudioSource CreateSource(AudioClip clip, bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
        return source;
    }

    //==================================================
    // ミニゲームの始まり・終わり
    //==================================================

    // canHear：この PC で聞かせるか（通信中に、ほかの人が遊んでいるミニゲームなら false）
    public void Begin(bool canHear)
    {
        if (!canHear)
        {
            End();
            return;
        }

        m_isPlaying = true;

        EnsureListener();

        if (m_bgm != null && !m_bgmSource.isPlaying) m_bgmSource.Play();
        if (m_ambient != null && !m_ambientSource.isPlaying) m_ambientSource.Play();
    }

    public void End()
    {
        m_isPlaying = false;
        StopLoop(m_reelSource);
        StopLoop(m_warningSource);
    }

    public bool IsPlaying
    {
        get { return m_isPlaying; }
    }

    //==================================================
    // SE
    //==================================================

    public void PlayCastLand() { PlayOneShot(m_castLand, m_castLandVolume); }
    public void PlayBite() { PlayOneShot(m_bite, m_biteVolume); }
    public void PlayLost() { PlayOneShot(m_lost, m_lostVolume); }

    void PlayOneShot(AudioClip clip, float volume)
    {
        if (!m_isPlaying || clip == null) return;

        m_seSource.volume = 1f;
        m_seSource.PlayOneShot(clip, volume);
    }

    // 毎フレーム呼ぶ：巻いているか、回す速さ（0～1）、糸の張り（0～1）
    public void UpdateReel(bool isReeling, float speed01, float tension)
    {
        if (!m_isPlaying) return;

        // リール：回している間だけ（止まっていると小さく）
        if (isReeling && m_reel != null)
        {
            if (!m_reelSource.isPlaying) m_reelSource.Play();

            float speed = Mathf.Clamp01(speed01);
            m_reelSource.volume = m_reelVolume * Mathf.Lerp(0.15f, 1f, speed);
            m_reelSource.pitch = Mathf.Lerp(m_reelPitch.x, m_reelPitch.y, speed);
        }
        else
        {
            StopLoop(m_reelSource);
        }

        // ピンチ警告：糸の張りが強いとき
        if (isReeling && m_warning != null && tension >= m_warningTension)
        {
            if (!m_warningSource.isPlaying) m_warningSource.Play();

            m_warningSource.volume = m_warningVolume;
        }
        else
        {
            StopLoop(m_warningSource);
        }
    }

    static void StopLoop(AudioSource source)
    {
        if (source != null && source.isPlaying) source.Stop();
    }

    //==================================================

    void Update()
    {
        // BGM・環境音のフェード
        float target = m_isPlaying ? 1f : 0f;
        m_fade = Mathf.MoveTowards(m_fade, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, m_fadeTime));

        m_bgmSource.volume = m_bgmVolume * m_fade;
        m_ambientSource.volume = m_ambientVolume * m_fade;

        if (m_fade <= 0f)
        {
            StopLoop(m_bgmSource);
            StopLoop(m_ambientSource);

            if (m_listener != null && m_listener.enabled) m_listener.enabled = false;
        }
    }

    // 音を聞く「耳」がどこにも無いと何も聞こえないので、無ければ自分に付ける
    //（ミニゲーム中はプレイヤーのカメラ（と耳）が止まることがあるため）
    void EnsureListener()
    {
        foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (listener != m_listener && listener.isActiveAndEnabled) return;
        }

        if (m_listener == null) m_listener = gameObject.AddComponent<AudioListener>();

        m_listener.enabled = true;
    }
}
