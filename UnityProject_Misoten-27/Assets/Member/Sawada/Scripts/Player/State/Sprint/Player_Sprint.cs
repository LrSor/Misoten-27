using UnityEngine;

// 鈴木追加：タックル＆ダッシュ（原神のダッシュのような感じ）
//   1. 突進（m_tackleTime 秒）：押した瞬間にグンと飛び出して、少しずつダッシュの速さへ落ち着く
//      向きは移動の入力の向き（入力がなければ前）。この間だけ相手にぶつかると吹き飛ばす（タックル）
//   2. ダッシュ：ボタンを押している間は、ダッシュの速さで走り続ける（最長 m_maxDashTime 秒）
//      移動の入力の向きに曲がれる。離したら（または時間切れで）3. へ
//   3. 減速（m_settleTime 秒）：ダッシュの速さから歩く速さへ、なめらかに戻る → 歩き（Player_Walk）
//   ボタンを押しっぱなしでも続けてタックルしないように、一度離すまで次のタックルはできない
public class Player_Sprint : BaseState
{
    [Header("1. 突進（タックル）")]
    [Tooltip("突進する時間（秒）。この間だけ相手を吹き飛ばせる")]
    [SerializeField, Min(0.05f)] float m_tackleTime = 0.4f;

    [Tooltip("押した瞬間の速さ（ここからダッシュの速さまで落ち着く）")]
    [SerializeField, Min(0f)] float m_burstSpeed = 16.0f;

    [Header("2. ダッシュ（押している間）")]
    [Tooltip("ダッシュの速さ")]
    [SerializeField, Min(0f)] float m_dashSpeed = 8.5f;

    [Tooltip("押し続けたときに走れる最長の時間（秒）。突進の時間は含まない")]
    [SerializeField, Min(0f)] float m_maxDashTime = 2.0f;

    [Header("3. 減速")]
    [Tooltip("離してから、歩く速さに戻るまでの時間（秒）")]
    [SerializeField, Min(0.01f)] float m_settleTime = 0.5f;

    [Tooltip("歩く速さ（Player_Walk があればその値を使う）")]
    [SerializeField, Min(0f)] float m_walkSpeed = 5.0f;

    enum PHASE { TACKLE, DASH, SETTLE }

    PHASE m_phase;
    float m_timer;
    PlayerMoveController m_controller;
    StateMachine m_stateMachine;
    Player_Walk m_walk;

    private void Awake()
    {
        m_controller = GetComponent<PlayerMoveController>();
        m_stateMachine = GetComponent<StateMachine>();
        m_walk = GetComponent<Player_Walk>();
    }

    public override void InitState()
    {
        m_phase = PHASE.TACKLE;
        m_timer = 0f;
        m_controller.BeginSprint();
        m_controller.AimSprintToMoveInput();
        m_controller.SetRushFlag(true);
        m_controller.BlockSprintUntilRelease();
    }

    public override void UnInitState()
    {
        m_controller.SetRushFlag(false);
        m_controller.EndSprintCameraEffect();
    }

    public override void UpdateState()
    {
    }

    public override void FixedUpdateState()
    {
        float walkSpeed = m_walk != null ? m_walk.WalkSpeed : m_walkSpeed;

        switch (m_phase)
        {
            case PHASE.TACKLE:
                // グンと飛び出して、ダッシュの速さへ落ち着く（少しだけ曲がれる）
                m_controller.MoveSprint(m_burstSpeed, m_dashSpeed, m_tackleTime, m_timer);

                if (m_timer >= m_tackleTime)
                {
                    m_controller.SetRushFlag(false);
                    NextPhase(m_controller.PressSprint ? PHASE.DASH : PHASE.SETTLE);
                }
                break;

            case PHASE.DASH:
                // 押している間は走り続ける（入力の向きに曲がれる）
                m_controller.Move(m_dashSpeed);

                if (!m_controller.PressSprint || m_timer >= m_maxDashTime)
                {
                    NextPhase(PHASE.SETTLE);
                }
                break;

            case PHASE.SETTLE:
            {
                // 歩く速さへ、なめらかに戻る（最初は速く、だんだんゆっくり）
                float t = Mathf.Clamp01(m_timer / m_settleTime);
                float eased = 1f - (1f - t) * (1f - t);
                m_controller.Move(Mathf.Lerp(m_dashSpeed, walkSpeed, eased));

                if (t >= 1f)
                {
                    m_stateMachine.ChangeState<Player_Walk>();
                    return;
                }
                break;
            }
        }

        m_controller.Rotate();
        m_timer += Time.fixedDeltaTime;
    }

    void NextPhase(PHASE phase)
    {
        m_phase = phase;
        m_timer = 0f;
    }
}
