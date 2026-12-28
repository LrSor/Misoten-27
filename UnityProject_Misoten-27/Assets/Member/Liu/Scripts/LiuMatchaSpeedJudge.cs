using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(LiuMatchaWhiskMotion))]
[DefaultExecutionOrder(-100)]
public class LiuMatchaSpeedJudge : MonoBehaviour
{
    public enum SpeedState
    {
        Stopped,
        TooSlow,
        Good,
        TooFast
    }

    [Header("速度の判定基準（仮）")]
    [SerializeField, Min(0.01f)]
    private float m_minGoodSpeed = 0.6f;

    [SerializeField, Min(0.01f)]
    private float m_maxGoodSpeed = 1.5f;

    [Header("運動データによる適正速度上限の加算（周／秒・仮）")]
    [SerializeField, Min(0f)] private float m_groupSpeedBonus = 0.5f;
    [SerializeField, Min(0f)] private float m_exactSpeedBonus = 1f;

    private float m_roundSpeedBonus;

    [Header("キーボード動作テスト")]
    [SerializeField] private bool m_keyboardTest = true;

    [Tooltip("数字1キー：低速（周／秒）")]
    [SerializeField, Min(0f)]
    private float m_slowTestSpeed = 0.3f;

    [Tooltip("スペースキー：通常速度（周／秒）")]
    [SerializeField, Min(0f)]
    private float m_normalTestSpeed = 1f;

    [Tooltip("数字2キー：高速（周／秒）")]
    [SerializeField, Min(0f)]
    private float m_fastTestSpeed = 2f;

    [Header("Joy-Conの水平かき混ぜ")]
    [Tooltip("右Joy-Conのセンサーが使えないときは、左Joy-Conでかき混ぜる")]
    [SerializeField] private bool m_allowLeftJoyconFlag;
    [Tooltip("反応させる横加速度の下限（G）")]
    [SerializeField, Min(0.005f)] private float m_minCircleAcceleration = 0.025f;
    [SerializeField] private bool m_invertJoyconDirection;

    private readonly LiuMatchaCircleTracker m_circle = new LiuMatchaCircleTracker();
    private Joycon m_activeJoycon;
    private LiuMatchaWhiskMotion m_whiskMotion;

    public float CurrentSpeed { get; private set; }
    public float MaxGoodSpeed => m_maxGoodSpeed + m_roundSpeedBonus;

    public SpeedState CurrentState { get; private set; }
        = SpeedState.Stopped;

    // 鈴木追加：通信プレイ用。遊んでいる人の入力（Joy-Con・キーボード）は MiniGameNetworkInput で届く
    [Header("鈴木追加：通信プレイのキーボード（WASD・WS・AD を交互に押す）")]
    [Tooltip("キーを交互に何回押すと 1 周とみなすか（4 なら、1 秒に 4 回で 1 周／秒）")]
    [SerializeField, Min(1f)] private float m_suzukiStepsPerTurn = 4f;
    [Tooltip("速さを数える時間の幅（秒）。短いほど反応が早く、長いほどなめらか")]
    [SerializeField, Min(0.1f)] private float m_suzukiKeyWindow = 0.75f;
    private MiniGame m_suzukiGame;
    private int m_suzukiSeenSteps = -1;
    private readonly System.Collections.Generic.Queue<float> m_suzukiStepTimes = new System.Collections.Generic.Queue<float>();

    private void Awake()
    {
        m_whiskMotion = GetComponent<LiuMatchaWhiskMotion>();
        m_suzukiGame = GetComponentInParent<MiniGame>(true); // 鈴木追加
    }

    private void Update()
    {
        // 鈴木追加：通信プレイのときは、この PC の Joy-Con ではなく、遊んでいる人の入力を使う
        if (m_suzukiGame != null && m_suzukiGame.IsNetworkControlled)
        {
            if (m_suzukiGame.IsNetworkAuthority) SuzukiUpdateNetwork(m_suzukiGame.NetworkInput);
            return;
        }

        if (TryReadJoycon(JoyconManager.Instance))
        {
            return;
        }

        if (!m_keyboardTest)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        float speed = 0f;

        if (keyboard != null)
        {
            // 複数押された場合は、2→1→スペースの順で優先する。
            if (keyboard.digit2Key.isPressed)
            {
                speed = m_fastTestSpeed;
            }
            else if (keyboard.digit1Key.isPressed)
            {
                speed = m_slowTestSpeed;
            }
            else if (keyboard.spaceKey.isPressed)
            {
                speed = m_normalTestSpeed;
            }
        }

        SetSpeed(speed);
    }

    private bool TryReadJoycon(JoyconManager manager)
    {
        Joycon device = null;
        if (manager != null && !manager.GetIsKeyboardPlay() && manager.EnableIMU && manager.j != null)
        {
            // 左だけでも開始できる。両方からデータが届く場合は従来どおり右を使う。
            device = manager.j.Find(pad => pad != null && !pad.isLeft && pad.state == Joycon.state_.IMU_DATA_OK);
            if (device == null && m_allowLeftJoyconFlag)
                device = manager.j.Find(pad => pad != null && pad.isLeft && pad.state == Joycon.state_.IMU_DATA_OK);
        }

        if (device != m_activeJoycon)
        {
            // 接続先が変わったときに、前のセンサーの向きから回転数を計算しない。
            m_circle.Reset();
            m_activeJoycon = device;
            if (device != null && m_allowLeftJoyconFlag)
                Debug.Log(device.isLeft ? "[抹茶] 左Joy-Conを使用" : "[抹茶] 右Joy-Conを使用", this);
        }

        if (device == null)
        {
            if (!m_keyboardTest) SetSpeed(0f);
            return false;
        }

        float speed = m_circle.Sample(device.GetAccel(), Time.unscaledDeltaTime, m_minCircleAcceleration);
        if (m_invertJoyconDirection)
            speed = -speed;

        ApplySpeed(Mathf.Abs(speed), speed < 0f);
        return true;
    }

    // 鈴木追加：通信プレイの入力から速さを決める（Host だけで動く）
    private void SuzukiUpdateNetwork(MiniGameNetworkInput input)
    {
        if (!input.m_suzukiFromKeyboard)
        {
            // Joy-Con：これまでと同じく、加速度の向きが回った量から周／秒を求める
            m_suzukiSeenSteps = -1;
            m_suzukiStepTimes.Clear();
            float speed = m_circle.Sample(input.m_acceleration, Time.unscaledDeltaTime, m_minCircleAcceleration);
            if (m_invertJoyconDirection) speed = -speed;
            ApplySpeed(Mathf.Abs(speed), speed < 0f);
            return;
        }

        // キーボード：交互に押した回数を数えて、最近 m_suzukiKeyWindow 秒の回数から周／秒を求める
        float now = Time.unscaledTime;
        int steps = input.m_suzukiKeySteps;
        if (m_suzukiSeenSteps < 0 || steps < m_suzukiSeenSteps) m_suzukiSeenSteps = steps; // 最初・数え直し
        int added = Mathf.Min(steps - m_suzukiSeenSteps, 10);
        m_suzukiSeenSteps = steps;
        for (int i = 0; i < added; i++) m_suzukiStepTimes.Enqueue(now);
        while (m_suzukiStepTimes.Count > 0 && now - m_suzukiStepTimes.Peek() > m_suzukiKeyWindow) m_suzukiStepTimes.Dequeue();

        SetSpeed(m_suzukiStepTimes.Count / m_suzukiStepsPerTurn / m_suzukiKeyWindow);
    }

    public void SetRoundEquipment(QuestData quest, PartData equippedPart)
    {
        m_roundSpeedBonus = 0f;
        if (quest == null || equippedPart == null)
            return;

        PartData recommended = quest.recommendedPart;
        if (recommended != null && !string.IsNullOrWhiteSpace(recommended.partID)
            && equippedPart.partID == recommended.partID)
        {
            m_roundSpeedBonus = m_exactSpeedBonus;
        }
        else if (equippedPart.group == quest.group)
        {
            m_roundSpeedBonus = m_groupSpeedBonus;
        }
    }

    public void SetSpeed(float turnsPerSecond)
    {
        ApplySpeed(turnsPerSecond, false);
    }

    private void ApplySpeed(float turnsPerSecond, bool reverse)
    {
        if (float.IsNaN(turnsPerSecond) ||
            float.IsInfinity(turnsPerSecond))
        {
            turnsPerSecond = 0f;
        }

        CurrentSpeed = Mathf.Max(0f, turnsPerSecond);

        SpeedState nextState;

        if (CurrentSpeed <= 0f)
        {
            nextState = SpeedState.Stopped;
        }
        else if (CurrentSpeed < m_minGoodSpeed)
        {
            nextState = SpeedState.TooSlow;
        }
        else if (CurrentSpeed <= MaxGoodSpeed)
        {
            nextState = SpeedState.Good;
        }
        else
        {
            nextState = SpeedState.TooFast;
        }

        // 判定に使った速度を、そのまま見た目の動きへ渡す。
        if (m_whiskMotion != null)
        {
            m_whiskMotion.SetSignedStirSpeed(reverse ? -CurrentSpeed : CurrentSpeed);
        }

        // 状態が変化したときだけログを出す。
        if (nextState != CurrentState)
        {
            CurrentState = nextState;

            string label = nextState switch
            {
                SpeedState.Stopped => "停止",
                SpeedState.TooSlow => "遅すぎる",
                SpeedState.Good => "適正",
                SpeedState.TooFast => "速すぎる",
                _ => ""
            };

            Debug.Log(
                $"[抹茶速度] {label}：{CurrentSpeed:F2} 周／秒",
                this);
        }
    }

    private void OnDisable()
    {
        m_circle.Reset();
        m_activeJoycon = null;
        m_suzukiSeenSteps = -1; m_suzukiStepTimes.Clear(); // 鈴木追加
        CurrentSpeed = 0f;
        CurrentState = SpeedState.Stopped;

        if (m_whiskMotion != null)
        {
            m_whiskMotion.ResetMotion();
        }
    }

    private void OnValidate()
    {
        // 上限が下限より小さくならないようにする。
        m_minGoodSpeed = Mathf.Max(0.01f, m_minGoodSpeed);
        m_maxGoodSpeed = Mathf.Max(m_minGoodSpeed, m_maxGoodSpeed);
        m_groupSpeedBonus = Mathf.Max(0f, m_groupSpeedBonus);
        m_exactSpeedBonus = Mathf.Max(m_groupSpeedBonus, m_exactSpeedBonus);
    }
}

// 水平加速度の向きが回った角度から周／秒を求める。手首のひねりは不要。
internal sealed class LiuMatchaCircleTracker
{
    private bool m_initialized;
    private Vector3 m_filteredAcceleration;
    private Vector3 m_gravity;
    private Vector3 m_lastDirection;
    private float m_arcDegrees;
    private float m_signedSpeed;

    public void Reset()
    {
        m_initialized = false;
        ClearArc();
    }

    private void ClearArc()
    {
        m_lastDirection = Vector3.zero;
        m_arcDegrees = 0f;
        m_signedSpeed = 0f;
    }

    public float Sample(Vector3 acceleration, float dt, float minAcceleration)
    {
        if (!(dt > 0f && dt <= 0.15f) || !(acceleration.sqrMagnitude < 256f))
        {
            Reset();
            return 0f;
        }
        if (!m_initialized)
        {
            if (acceleration.sqrMagnitude < 0.16f)
                return 0f;
            m_filteredAcceleration = m_gravity = acceleration;
            m_initialized = true;
            return 0f;
        }

        m_filteredAcceleration = Vector3.Lerp(m_filteredAcceleration, acceleration,
            1f - Mathf.Exp(-dt / 0.035f));
        m_gravity = Vector3.Lerp(m_gravity, m_filteredAcceleration, 1f - Mathf.Exp(-dt / 0.7f));
        Vector3 up = m_gravity.normalized;
        Vector3 horizontal = Vector3.ProjectOnPlane(m_filteredAcceleration - m_gravity, up);
        if (horizontal.sqrMagnitude < minAcceleration * minAcceleration)
        {
            ClearArc();
            return 0f;
        }

        Vector3 direction = horizontal.normalized;
        Vector3 previous = m_lastDirection;
        m_lastDirection = direction;
        if (previous == Vector3.zero)
            return 0f;

        float advance = Mathf.Atan2(Vector3.Dot(up, Vector3.Cross(previous, direction)),
            Vector3.Dot(previous, direction)) * Mathf.Rad2Deg;
        // 直線を往復するときの約180度の反転は回転として数えない。
        if (Mathf.Abs(advance) > 100f)
        {
            ClearArc();
            return 0f;
        }
        m_arcDegrees = Mathf.Clamp(m_arcDegrees + advance, -75f, 75f);
        float rate = Mathf.Clamp(advance / (360f * dt), -5f, 5f);
        m_signedSpeed = Mathf.Lerp(m_signedSpeed, rate, 1f - Mathf.Exp(-dt / 0.14f));
        return Mathf.Abs(m_arcDegrees) >= 40f && Mathf.Abs(m_signedSpeed) >= 0.12f
            ? m_signedSpeed : 0f;
    }
}
