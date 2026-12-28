using UnityEngine;

public class Player_Walk : BaseState
{
    [SerializeField] float m_walkSpeed = 5.0f;
    public float WalkSpeed => m_walkSpeed;
    PlayerMoveController m_controller;
    StateMachine m_stateMachine;

    public override void InitState()
    {
        m_controller = GetComponent<PlayerMoveController>();
        m_stateMachine = GetComponent<StateMachine>();
    }

    public override void UnInitState()
    {
    }

    public override void UpdateState()
    {
    }

    public override void FixedUpdateState()
    {
        // 移動と回転
        m_controller.Move(m_walkSpeed);
        m_controller.Rotate();

        // 入力がない場合はIdleに遷移
        if (!m_controller.HasMoveInput)
        {
            m_stateMachine.ChangeState<Player_Idle>();
        }

        // タックル状態へ遷移    仮pcテスト用
        if (m_controller.CanStartSprint) // 鈴木追加：押しっぱなしで続けてタックルしない（前は PressSprint）
        {
            m_stateMachine.ChangeState<Player_Sprint>();
        }
    }
}
