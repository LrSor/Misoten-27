using UnityEngine;
using UnityEngine.InputSystem;

// 複製した練習シーン専用。元の茶筅・泡・ひび・装備判定はそのまま利用する。
public sealed class LIU_MATCHA_CHALLENGE : LiuMatchaGame
{
    [Header("抹茶日和 / 三つの速さの長押し時間（秒）")]
    [SerializeField, Min(0.1f)] private float m_slowSeconds = 0.9f;
    [SerializeField, Min(0.1f)] private float m_regularSeconds = 1.2f;
    [SerializeField, Range(0.15f, 1.2f)] private float m_quickSeconds = 0.6f;
    [Header("抹茶日和 / 切り替えの猶予と満点の一杯の追加時間")]
    [SerializeField, Min(0.1f)] private float m_perfectSeconds = 0.46f;
    [SerializeField, Min(0.1f)] private float m_comboSeconds = 1f;
    [SerializeField, Min(0f)] private float m_bonusSeconds = 1f;
    [SerializeField, Range(0f, 1f)] private float m_chimeVolume = 0.5f;
    [Header("抹茶日和 / 専用の意匠")]
    [SerializeField] private Font m_lettering;

    internal const int CUPS = 5;
    internal const int STEPS = 3;
    internal const float SERVE_SECONDS = 1.08f;
    private const float GRACE_SECONDS = 0.22f;
    private const string BEST_KEY = "Liu.MatchaChallenge.Best.v1";
    private static readonly string[] RECIPES = { "春うらら", "若葉しぐれ", "花あかり", "夕なぎ", "月うさぎ" };
    // 0 = ゆっくり、1 = ふつう、2 = はやく。最初と最後は固定、中の三杯は毎回入れ替える。
    private static readonly int[,] SPEEDS = { { 1, 0, 1 }, { 0, 1, 2 }, { 1, 2, 0 }, { 2, 0, 1 }, { 0, 2, 1 } };
    private readonly int[] m_menu = { 0, 1, 2, 3, 4 };
    private readonly System.Random m_lottery = new System.Random();
    private LiuMatchaSpeedJudge m_judge;
    private LiuMatchaBowlDamage m_damage;
    private LIU_TEA_HUD m_hud;
    private AudioSource m_sound;
    private AudioClip m_chime;
    private AudioSource m_swirl;
    private float m_serve;
    private float m_miss;
    private float m_unmatched;
    private float m_required;
    private float m_held;
    private int m_step;
    private int m_cleanSteps;
    private int m_best;
    private int m_chain;
    private int m_longest;
    private int m_points;
    private Vector3 m_restPosition;
    private bool m_runningFlag;
    private bool m_lostFlag;
    private bool m_warningFlag;
    private bool m_retryReadyFlag;

    internal int Delivered { get; private set; }
    internal int Target => GetStepSpeed(m_step);
    internal float Progress => Mathf.Clamp01(m_held / m_required);
    internal bool Serving => m_serve > 0f;
    internal bool Running => m_runningFlag;
    internal int Chain => m_chain;
    internal int Points => m_points;
    internal int GetStepSpeed(int step) => SPEEDS[m_menu[Mathf.Min(Delivered, CUPS - 1)], step];

    protected override void Start()
    {
        base.Start();
        m_judge = GetComponentInChildren<LiuMatchaSpeedJudge>(true);
        m_restPosition = m_judge.transform.localPosition;
        m_damage = m_judge.GetComponent<LiuMatchaBowlDamage>();
        Camera view = GetComponentInChildren<Camera>(true);
        m_hud = new LIU_TEA_HUD(m_judge.transform.parent, view, m_lettering);
        m_sound = gameObject.AddComponent<AudioSource>();
        m_sound.playOnAwake = false;
        m_sound.spatialBlend = 0f;
        m_chime = CreateChime();
        m_swirl = gameObject.AddComponent<AudioSource>();
        m_swirl.playOnAwake = false;
        m_swirl.spatialBlend = 0f;
        m_swirl.loop = true;
        m_swirl.volume = 0f;
        m_swirl.clip = CreateSwirl();
        m_swirl.Play();
        m_best = PlayerPrefs.GetInt(BEST_KEY, 0);
        Activate();
    }

    public override void Activate()
    {
        SetIsArmored(HasTestArmor());
        base.Activate();
        if (!IsActive) return;
        // 入場演出を省き、お手本のキーを押すまで制限時間を減らさない。
        for (int i = CUPS - 2; i > 1; i--)
        {
            int j = m_lottery.Next(1, i + 1);
            (m_menu[i], m_menu[j]) = (m_menu[j], m_menu[i]);
        }
        Delivered = m_points = m_longest = m_chain = 0;
        m_serve = 0f;
        m_runningFlag = m_retryReadyFlag = m_warningFlag = false;
        m_damage.enabled = false;
        m_hud.ResetRound(m_remainingSeconds, GetIsArmored(), m_best);
        BeginCup();
    }

    private void BeginCup()
    {
        m_judge.enabled = true;
        m_damage.enabled = m_runningFlag;
        m_cleanSteps = 0;
        m_step = 0;
        m_hud.SetOrder(RECIPES[m_menu[Delivered]], this);
        BeginStep();
    }

    private void BeginStep()
    {
        m_held = m_unmatched = m_miss = 0f;
        m_lostFlag = false;
        m_required = Target == 0 ? m_slowSeconds : Target == 1 ? m_regularSeconds : m_quickSeconds;
        m_hud.FocusStep(m_step, Target);
    }

    protected override void UpdateMiniGame()
    {
        if (m_damage.IsBroken)
        {
            EndChallenge(false);
            return;
        }
        // LiuMatchaGame の回転数クリア条件の代わりに、注文と同じ速度で点てる。
        foreach (var item in NetworkObjects)
            if (item != null) item.UpdateObject();

        int speed = ReadSpeed();
        bool matchFlag = speed == Target;
        if (!m_runningFlag && matchFlag)
        {
            m_runningFlag = true;
            m_damage.enabled = true;
        }
        float dt = Time.deltaTime;
        if (Serving)
        {
            m_serve = Mathf.Max(0f, m_serve - dt);
            if (!Serving) BeginCup();
            return;
        }
        if (!m_runningFlag) return;

        float tick = Mathf.Min(m_remainingSeconds, dt);
        m_remainingSeconds -= tick;
        if (matchFlag)
        {
            m_miss = 0f;
            m_held += tick;
            if (m_held >= m_required) CompleteStep();
        }
        else
        {
            m_unmatched += tick;
            m_miss += tick;
            // 短い押し間違いは無視。長引いたときだけ今の一手が少し戻る。
            if (m_miss > GRACE_SECONDS) m_held = Mathf.Max(0f, m_held - tick * 0.45f);
            if (!m_lostFlag && m_unmatched > Mathf.Max(m_perfectSeconds, m_comboSeconds))
            {
                m_lostFlag = true;
                m_chain = 0;
                m_hud.BreakChain();
            }
        }
        if (!GetIsFinish() && m_remainingSeconds <= 0f) EndChallenge(false);
    }

    private void CompleteStep()
    {
        bool perfectFlag = m_unmatched <= m_perfectSeconds;
        if (perfectFlag) m_cleanSteps++;
        m_chain++;
        m_longest = Mathf.Max(m_longest, m_chain);
        int award = 100 + (perfectFlag ? 50 : 0) + Mathf.Min(m_chain - 1, 10) * 10;
        bool serveFlag = m_step == STEPS - 1;
        if (serveFlag) award += 200;
        m_points += award;
        float bonus = serveFlag && m_cleanSteps == STEPS ? m_bonusSeconds : 0f;
        m_remainingSeconds += bonus;
        if (!(serveFlag && Delivered == CUPS - 1))
            PlayChime(serveFlag ? 1.5f : m_step == 0 ? 0.89f : 1.12f);
        m_hud.Reward(m_chain, award, perfectFlag, serveFlag, bonus, m_menu[Delivered]);
        if (!serveFlag)
        {
            m_step++;
            BeginStep();
            return;
        }
        m_damage.enabled = false;
        m_judge.enabled = false;
        Delivered++;
        m_hud.StampCup(Delivered);
        if (Delivered == CUPS) EndChallenge(true);
        else m_serve = SERVE_SECONDS;
    }

    private void EndChallenge(bool clearFlag)
    {
        FinishMiniGame(clearFlag);
        int stars = !clearFlag ? 0 : m_longest == CUPS * STEPS ? 3 : m_longest >= 6 ? 2 : 1;
        SetScore(stars);
        m_stars = stars;
        m_judge.enabled = false;
        m_damage.enabled = false;
        int timePoints = clearFlag ? Mathf.CeilToInt(m_remainingSeconds * 10f) * 5 : 0;
        m_points += timePoints;
        bool recordFlag = m_points > m_best;
        if (recordFlag)
        {
            m_best = m_points;
            PlayerPrefs.SetInt(BEST_KEY, m_best);
            PlayerPrefs.Save();
        }
        PlayChime(clearFlag ? 2f : 0.49f);
        m_hud.ShowResult(stars, m_damage.IsBroken, Delivered, m_points, m_best, m_longest, recordFlag, timePoints);
    }

    private int ReadSpeed()
    {
        return m_judge.CurrentState switch
        {
            LiuMatchaSpeedJudge.SpeedState.TooSlow => 0,
            LiuMatchaSpeedJudge.SpeedState.Good => 1,
            LiuMatchaSpeedJudge.SpeedState.TooFast => 2,
            _ => -1
        };
    }

    private void LateUpdate()
    {
        if (m_hud == null) return;
        Keyboard keys = Keyboard.current;
        if (GetIsFinish() && keys != null)
        {
            if (!keys.spaceKey.isPressed) m_retryReadyFlag = true;
            if (keys.rKey.wasPressedThisFrame || (m_retryReadyFlag && keys.spaceKey.wasPressedThisFrame))
            {
                base.Deactivate();
                Activate();
            }
        }
        bool warningFlag = m_damage.CrackProgress >= 0.35f && !GetIsFinish();
        if (warningFlag && !m_warningFlag) PlayChime(0.6f);
        m_warningFlag = warningFlag;
        float speed = m_judge.CurrentSpeed;
        float volume = speed > 0f ? Mathf.Clamp(0.12f + speed * 0.11f, 0f, 0.42f) * m_chimeVolume : 0f;
        m_swirl.volume = Mathf.MoveTowards(m_swirl.volume, volume, Time.deltaTime * 1.7f);
        m_swirl.pitch = Mathf.Clamp(0.63f + speed * 0.38f, 0.63f, 1.65f);
        m_hud.Tick(this, ReadSpeed(), warningFlag, m_damage.CrackProgress, Time.deltaTime);
        // 完成した泡の絵が見えるように、茶筅を器の縁まで引き上げる。
        if (Serving || (GetIsFinish() && GetIsGameClear()))
        {
            float lift = m_hud.GetWhiskLift();
            m_judge.transform.localPosition = m_restPosition + new Vector3(0.49f, 0.275f, -0.26f) * lift;
        }
    }

    // 小さな器をたたくような減衰音。元のオーディオ設定や音源は変更しない。
    private static AudioClip CreateChime()
    {
        const int RATE = 24000;
        var samples = new float[RATE / 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)RATE;
            float phase = t * 2f * Mathf.PI * 660f;
            samples[i] = Mathf.Min(t * 300f, 1f) * Mathf.Exp(-12f * t)
                * (0.62f * Mathf.Sin(phase) + 0.18f * Mathf.Sin(phase * 2.68f) + 0.07f * Mathf.Sin(phase * 4.1f));
        }
        AudioClip clip = AudioClip.Create("Tea chime", samples.Length, 1, RATE, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 速度に応じて音程が変わる、茶筅の往復音。ループ両端は無音にする。
    private static AudioClip CreateSwirl()
    {
        const int RATE = 24000;
        var samples = new float[RATE];
        var noise = new System.Random(71);
        float high = 0f, low = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)RATE;
            float x = (float)noise.NextDouble() * 2f - 1f;
            high += (x - high) * 0.4f;
            low += (x - low) * 0.18f;
            float beat = Mathf.Sin(t * 2f * Mathf.PI);
            samples[i] = (high - low) * (0.22f + beat * beat) * Mathf.Clamp01(50f * Mathf.Min(t, 1f - t));
        }
        AudioClip clip = AudioClip.Create("Bamboo whisk", samples.Length, 1, RATE, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayChime(float pitch)
    {
        m_sound.pitch = pitch;
        m_sound.PlayOneShot(m_chime, m_chimeVolume);
    }

    private void OnDestroy()
    {
        if (m_chime != null) Destroy(m_chime);
        if (m_swirl != null && m_swirl.clip != null) Destroy(m_swirl.clip);
    }
}
