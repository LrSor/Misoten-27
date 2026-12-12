using UnityEngine;

//==================================================
// 「ボタンを長押ししたら準備OK」の判定（Joy-Con 1 本分）
//
// ・Joy-Con を横に持ち（SL・SR が上）、右側にあるボタンを長押しする想定
//     左の Joy-Con … 下ボタン
//     右の Joy-Con … X ボタン
//   （右か左かは、JoyconManager がつないだときに Joycon.isLeft で分かっている）
// ・押し続けて HoldTime 秒たった瞬間に 1 回だけ true
// ・準備OK になったあとは、いったんボタンを離すまで次の長押しを数えない
//
// ※ ボタンを変えるときは、下の LeftReadyButton / RightReadyButton だけ変える
//==================================================
public class TITLE_HOLD_INPUT
{
    // 準備OK の長押しに使うボタン
    // JoyconLib では、右の Joy-Con の A / B / X / Y も DPAD_～ に入っている
    //   右：A = DPAD_RIGHT, B = DPAD_DOWN, X = DPAD_UP, Y = DPAD_LEFT
    public static Joycon.Button LeftReadyButton = Joycon.Button.DPAD_DOWN;   // 左：下ボタン
    public static Joycon.Button RightReadyButton = Joycon.Button.DPAD_UP;    // 右：X ボタン

    public float HoldTime = 1f;

    private float m_timer;
    private bool m_isBlocked;

    // 長押しの進み具合（0 ～ 1）。画面のゲージに使う
    public float Progress
    {
        get { return HoldTime > 0f ? Mathf.Clamp01(m_timer / HoldTime) : 0f; }
    }

    // 毎フレーム呼ぶ。長押しが終わったフレームだけ true
    public bool Update(bool isHeld, float deltaTime)
    {
        if (!isHeld)
        {
            m_timer = 0f;
            m_isBlocked = false;
            return false;
        }

        if (m_isBlocked) return false;

        m_timer += deltaTime;

        if (m_timer < HoldTime) return false;

        m_timer = 0f;
        m_isBlocked = true;
        return true;
    }

    // ボタンを離すまで数えないようにする（取り消し・開始に使ったボタンで続けて長押しにならないように）
    public void Block()
    {
        m_timer = 0f;
        m_isBlocked = true;
    }

    public void Reset()
    {
        m_timer = 0f;
        m_isBlocked = false;
    }

    //==================================================
    // ボタン
    //==================================================

    // その Joy-Con で準備OK に使うボタン
    public static Joycon.Button GetReadyButton(Joycon joycon)
    {
        return joycon.isLeft ? LeftReadyButton : RightReadyButton;
    }

    // 準備OK のボタンを押しているか
    public static bool IsReadyHeld(Joycon joycon)
    {
        return joycon.GetButton(GetReadyButton(joycon));
    }

    // 決定（全員準備OK のあとの開始など）に使えるボタン
    public static bool CanUse(Joycon.Button button)
    {
        return button != Joycon.Button.HOME && button != Joycon.Button.CAPTURE;
    }

    public static bool IsAnyHeld(Joycon joycon)
    {
        for (int b = 0; b <= (int)Joycon.Button.SHOULDER_2; b++)
        {
            Joycon.Button button = (Joycon.Button)b;

            if (CanUse(button) && joycon.GetButton(button)) return true;
        }

        return false;
    }

    public static bool IsAnyDown(Joycon joycon)
    {
        for (int b = 0; b <= (int)Joycon.Button.SHOULDER_2; b++)
        {
            Joycon.Button button = (Joycon.Button)b;

            if (CanUse(button) && joycon.GetButtonDown(button)) return true;
        }

        return false;
    }
}
