using UnityEngine;

//==================================================
// 「落書きクリーンアップ」の効果音
//
//   モップ拭き擦り音       … 1 回振るごと（ふつうの速さのとき）
//   モップ拭き擦り音高速   … 速く振っている間、くり返す
//   泡立ち・水しぶき音     … 汚れが 1 段階落ちたとき
//   ピカピカ光彩音         … 全部きれいになったとき
//
// ・通信中は、自分のプレイヤーが遊んでいるときだけ鳴らす（GRAFFITI_GAME が決める）
// ・音は全部 2D（どこにいても同じ大きさで聞こえる）
//==================================================
public class GRAFFITI_SOUND : MonoBehaviour
{
    [Header("振ったとき")]
    [SerializeField] private AudioClip m_scrub;
    [SerializeField, Range(0f, 1f)] private float m_scrubVolume = 0.8f;
    [Tooltip("同じ音が重なりすぎないように、これより短い間隔では鳴らさない（秒）")]
    [SerializeField] private float m_scrubInterval = 0.12f;

    [Header("速く振っている間（くり返し）")]
    [SerializeField] private AudioClip m_scrubFast;
    [SerializeField, Range(0f, 1f)] private float m_scrubFastVolume = 0.8f;

    [Header("汚れが落ちたとき")]
    [SerializeField] private AudioClip m_splash;
    [SerializeField, Range(0f, 1f)] private float m_splashVolume = 0.8f;

    [Header("全部きれいになったとき")]
    [SerializeField] private AudioClip m_shine;
    [SerializeField, Range(0f, 1f)] private float m_shineVolume = 1f;

    private AudioSource m_seSource;
    private AudioSource m_loopSource;
    private AudioListener m_listener;

    private bool m_isPlaying;
    private float m_lastScrubTime = -999f;
    private bool m_isFast;

    void Awake()
    {
        m_seSource = CreateSource(null, false);
        m_loopSource = CreateSource(m_scrubFast, true);
    }

    AudioSource CreateSource(AudioClip clip, bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    // canHear：この PC で聞かせるか（通信中に、ほかの人が遊んでいるミニゲームなら false）
    public void Begin(bool canHear)
    {
        m_isPlaying = canHear;
        m_isFast = false;

        if (canHear) EnsureListener();
    }

    public void End()
    {
        m_isPlaying = false;
        m_isFast = false;

        if (m_loopSource != null && m_loopSource.isPlaying) m_loopSource.Stop();
        if (m_listener != null) m_listener.enabled = false;
    }

    // 1 回振った
    public void PlaySwing()
    {
        if (!m_isPlaying || m_isFast) return;
        if (Time.unscaledTime - m_lastScrubTime < m_scrubInterval) return;

        m_lastScrubTime = Time.unscaledTime;
        PlayOneShot(m_scrub, m_scrubVolume);
    }

    // 毎フレーム：振る速さの段階（SHAKE_INPUT.SPEED_LEVEL）と、振っていないか
    public void UpdateLevel(int level, bool isIdle)
    {
        if (!m_isPlaying) return;

        m_isFast = !isIdle && level >= (int)SHAKE_INPUT.SPEED_LEVEL.FAST && m_scrubFast != null;

        if (m_isFast)
        {
            if (!m_loopSource.isPlaying) m_loopSource.Play();
            m_loopSource.volume = m_scrubFastVolume;
        }
        else if (m_loopSource.isPlaying)
        {
            m_loopSource.Stop();
        }
    }

    public void PlaySplash() { PlayOneShot(m_splash, m_splashVolume); }

    public void PlayShine()
    {
        // きれいになったら、擦る音は止める
        if (m_loopSource != null && m_loopSource.isPlaying) m_loopSource.Stop();
        m_isFast = false;

        PlayOneShot(m_shine, m_shineVolume);
    }

    void PlayOneShot(AudioClip clip, float volume)
    {
        if (!m_isPlaying || clip == null) return;

        m_seSource.PlayOneShot(clip, volume);
    }

    // 音を聞く「耳」がどこにも無いと何も聞こえないので、無ければ自分に付ける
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
