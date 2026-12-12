using UnityEngine;
using UnityEngine.InputSystem;

//==================================================
// タイトルのプレイヤー状態：この PC につながっている Joy-Con 版
//
// ・Joy-Con 1 本 = プレイヤー 1 人（JoyconManager がつないだ順。ランプの位置と同じ番号）
// ・横持ちで右側のボタン（左 Joy-Con：下ボタン / 右 Joy-Con：X）を 1 秒長押し → 準備OK
// ・全員が準備OK のときにどこかのボタンを押す → ゲーム開始
// ・－ボタン → 準備OK を取り消し
// ・Joy-Con が外れたら、その人は参加していない扱い
//
// デバッグ（エディター・Development Build のみ）
//   キーボード 1～4 … その枠を「参加して準備OK」/「抜ける」
//   Enter / Space  … 全員準備OK ならゲーム開始
//==================================================
public class TITLE_LOCAL_JOYCON_PLAYERS : TITLE_PLAYER_SOURCE
{
    [Tooltip("準備OK にするまでの長押しの時間（秒）")]
    [SerializeField] private float m_holdTime = 1f;

    private readonly TITLE_HOLD_INPUT[] m_holds =
    {
        new TITLE_HOLD_INPUT(), new TITLE_HOLD_INPUT(), new TITLE_HOLD_INPUT(), new TITLE_HOLD_INPUT()
    };

    [Tooltip("ON：参加している全員が準備OK になったら自動で始める（通信版と同じ）。OFF：そのあとボタンを押して始める")]
    [SerializeField] private bool m_autoStart = true;

    [Tooltip("エディター・Development Build でキーボードのデバッグ操作を使う")]
    [SerializeField] private bool m_useKeyboardDebug = true;

    private readonly bool[] m_ready = new bool[MAX_PLAYERS];
    private readonly bool[] m_keyboardJoined = new bool[MAX_PLAYERS];
    private bool m_startRequested;

    public override bool IsJoined(int index)
    {
        if (index < 0 || index >= MAX_PLAYERS) return false;

        return GetJoycon(index) != null || m_keyboardJoined[index];
    }

    public override bool IsReady(int index)
    {
        return IsJoined(index) && m_ready[index];
    }

    public override int GetControllerSide(int index)
    {
        if (index < 0 || index >= MAX_PLAYERS) return -1;

        Joycon joycon = GetJoycon(index);

        return joycon == null ? -1 : joycon.isLeft ? 0 : 1;
    }

    public override float GetHoldProgress(int index)
    {
        return index >= 0 && index < MAX_PLAYERS && !m_ready[index] ? m_holds[index].Progress : 0f;
    }

    public override bool StartsAutomatically
    {
        get { return m_autoStart; }
    }

    public override bool ConsumeStartRequest()
    {
        // 自動で始める：全員が準備OK になった時点で開始
        if (m_autoStart && IsAllReady)
        {
            m_startRequested = false;
            return true;
        }

        bool requested = m_startRequested;
        m_startRequested = false;
        return requested;
    }

    public override void Tick()
    {
        UpdateJoycons();
        UpdateKeyboard();
    }

    void UpdateJoycons()
    {
        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            Joycon joycon = GetJoycon(i);

            TITLE_HOLD_INPUT hold = m_holds[i];
            hold.HoldTime = m_holdTime;

            if (joycon == null)
            {
                hold.Reset();

                // 外れたら準備OK も消す（キーボードで参加しているときは消さない）
                if (!m_keyboardJoined[i])
                {
                    SetReady(i, false);
                }

                continue;
            }

            // 準備OK 中：－で取り消し、それ以外のボタンを押すと（全員準備OK なら）開始
            if (m_ready[i])
            {
                if (joycon.GetButtonDown(Joycon.Button.MINUS))
                {
                    SetReady(i, false);
                    hold.Block();
                }
                else if (TITLE_HOLD_INPUT.IsAnyDown(joycon) && IsAllReady)
                {
                    m_startRequested = true;
                }

                // 準備OK にした長押しのボタンを離すまでは数えない
                hold.Update(TITLE_HOLD_INPUT.IsReadyHeld(joycon), 0f);
                continue;
            }

            // まだ：準備OK のボタンを長押し
            if (hold.Update(TITLE_HOLD_INPUT.IsReadyHeld(joycon), Time.unscaledDeltaTime))
            {
                SetReady(i, true);
            }
        }
    }

    void UpdateKeyboard()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!m_useKeyboardDebug) return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null) return;

        Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };

        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            if (keyboard[keys[i]].wasPressedThisFrame)
            {
                bool join = !m_ready[i];
                m_keyboardJoined[i] = join;
                SetReady(i, join);
            }
        }

        if ((keyboard.enterKey.wasPressedThisFrame ||
             keyboard.numpadEnterKey.wasPressedThisFrame ||
             keyboard.spaceKey.wasPressedThisFrame) &&
            IsAllReady)
        {
            m_startRequested = true;
        }
#endif
    }

    void SetReady(int index, bool isReady)
    {
        if (m_ready[index] == isReady) return;

        m_ready[index] = isReady;
        NotifyReadyChanged(index, isReady);
    }

    // index 番目の Joy-Con（つながっていなければ null）
    static Joycon GetJoycon(int index)
    {
        JoyconManager manager = JoyconManager.Instance;

        if (manager == null ||
            !manager.isActiveAndEnabled ||
            manager.j == null ||
            index >= manager.j.Count)
        {
            return null;
        }

        Joycon joycon = manager.j[index];

        return joycon != null && joycon.state >= Joycon.state_.ATTACHED ? joycon : null;
    }
}
