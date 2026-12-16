using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class LiuMatchaWhiskMotion : MonoBehaviour
{
    [Header("キーボード動作テスト")]
    [SerializeField] private bool m_keyboardTest = true;

    [Tooltip("スペースキーを押している間の回転速度（周／秒）")]
    [SerializeField, Min(0f)]
    private float m_testTurnsPerSecond = 1f;

    [Header("茶筅の動き")]
    [Tooltip("茶碗の中心からの移動半径")]
    [SerializeField, Range(0f, 0.25f)]
    private float m_orbitRadius = 0.15f;

    [Header("茶面の演出")]
    [Tooltip("適正速度を維持したときの泡の量")]
    [SerializeField, Range(0f, 1f)] private float m_foamAmount = 0.9f;

    private static readonly int FLOW_ID = Shader.PropertyToID("_MatchaFlow");
    private static readonly int WHISK_ID = Shader.PropertyToID("_MatchaWhisk");

    private Vector3 m_startLocalPosition;
    private float m_angle;
    private float m_currentRadius;
    private float m_turnsPerSecond;
    private bool m_initialized;

    private MeshRenderer m_teaSurface;
    private MaterialPropertyBlock m_surfaceProperties;
    private LiuMatchaSpeedJudge m_speedJudge;
    private LiuMatchaGame m_game;
    private float m_flowSpeed;
    private float m_flowAngle;
    private float m_curl;
    private float m_foam;

    private void Awake()
    {
        // 配置した位置を円運動の中心として保存する。
        m_startLocalPosition = transform.localPosition;
        m_initialized = true;
        m_game = GetComponentInParent<LiuMatchaGame>();
        m_speedJudge = GetComponent<LiuMatchaSpeedJudge>();
        if (m_game == null) return;

        // テストシーンの茶面モデルと、プレハブの茶面のうち表示中の方を使う。
        foreach (var surface in m_game.GetComponentsInChildren<MeshRenderer>())
        {
            if (!surface.enabled || surface.sharedMaterial == null || !surface.sharedMaterial.HasProperty(FLOW_ID))
                continue;

            m_teaSurface = surface;
            m_surfaceProperties = new MaterialPropertyBlock();
            surface.GetPropertyBlock(m_surfaceProperties);
            break;
        }
    }

    private void Update()
    {
        float speed = m_turnsPerSecond;

        // テスト入力と外部からの入力を切り替える。
        if (m_keyboardTest && (JoyconManager.Instance == null || JoyconManager.Instance.GetIsKeyboardPlay()))
        {
            Keyboard keyboard = Keyboard.current;

            bool isStirring =
                keyboard != null && keyboard.spaceKey.isPressed;

            speed = isStirring ? m_testTurnsPerSecond : 0f;
        }

        if (speed != 0f)
        {
            m_angle = Mathf.Repeat(
                m_angle + speed * Mathf.PI * 2f * Time.deltaTime,
                Mathf.PI * 2f);
        }

        // 動き始めは外側へ、停止時は中心へ滑らかに移動する。
        float targetRadius = speed != 0f ? m_orbitRadius : 0f;

        m_currentRadius = Mathf.MoveTowards(
            m_currentRadius,
            targetRadius,
            Time.deltaTime);

        Vector3 offset = new Vector3(
            Mathf.Cos(m_angle),
            0f,
            Mathf.Sin(m_angle)) * m_currentRadius;

        // 親のXZ平面上で動かし、茶筅の傾きは維持する。
        transform.localPosition = m_startLocalPosition + offset;
        if (m_teaSurface != null)
            UpdateTeaFlow(m_game.GetIsFinish() ? 0f : speed);
    }

    private void UpdateTeaFlow(float speed)
    {
        if (speed == 0f && m_flowSpeed == 0f && m_foam == 0f) return;

        // 茶筅より少し遅れて回り、手を止めても短く余韻を残す。
        float dt = Time.deltaTime;
        float response = speed == 0f ? 5f : 9f;
        m_flowSpeed = Mathf.Lerp(m_flowSpeed, Mathf.Clamp(speed, -2.5f, 2.5f),
            1f - Mathf.Exp(-dt * response));
        if (speed == 0f && Mathf.Abs(m_flowSpeed) < 0.01f) m_flowSpeed = 0f;
        // 茶筅の回転速度の4割で渦を回す。
        float angleDelta = m_flowSpeed * 0.4f * (2f * Mathf.PI) * dt;
        m_flowAngle = Mathf.Repeat(m_flowAngle + angleDelta, 2f * Mathf.PI);
        if (speed != 0f)
            m_curl = Mathf.MoveTowards(m_curl, Mathf.Sign(speed), dt * 5f);

        bool buildFoamFlag = speed != 0f && m_speedJudge != null
            && m_speedJudge.CurrentState == LiuMatchaSpeedJudge.SpeedState.Good;
        float targetFoam = buildFoamFlag ? m_foamAmount : 0f;
        m_foam = Mathf.MoveTowards(m_foam, targetFoam, dt * (buildFoamFlag ? 0.42f : 0.9f));

        // 同じ茶面を使う複数のプレイヤーで、渦の角度や泡が共有されないようにする。
        Vector3 tip = m_teaSurface.transform.InverseTransformPoint(transform.position);
        float radius = m_teaSurface.localBounds.extents.x;
        m_surfaceProperties.SetVector(WHISK_ID, new Vector4(tip.x, tip.z, radius, Mathf.Abs(speed)));
        m_surfaceProperties.SetVector(FLOW_ID, new Vector4(m_flowAngle, m_flowSpeed, m_foam, m_curl));
        m_teaSurface.SetPropertyBlock(m_surfaceProperties);
    }

    // 外部制御時は Keyboard Test をオフにする。
    public void SetStirSpeed(float turnsPerSecond)
    {
        m_turnsPerSecond = Mathf.Max(0f, turnsPerSecond);
    }

    public void SetSignedStirSpeed(float signedTurnsPerSecond)
    {
        m_turnsPerSecond = signedTurnsPerSecond;
    }

    public void ResetMotion()
    {
        m_turnsPerSecond = 0f;
        m_angle = 0f;
        m_currentRadius = 0f;
        m_flowSpeed = 0f;
        m_flowAngle = 0f;
        m_curl = 0f;
        m_foam = 0f;
        if (m_teaSurface != null)
        {
            m_surfaceProperties.SetVector(FLOW_ID, Vector4.zero);
            m_surfaceProperties.SetVector(WHISK_ID, Vector4.zero);
            m_teaSurface.SetPropertyBlock(m_surfaceProperties);
        }

        if (m_initialized)
        {
            transform.localPosition = m_startLocalPosition;
        }
    }

    private void OnDisable()
    {
        // 無効化されたら初期位置へ戻す。
        ResetMotion();
    }
}
