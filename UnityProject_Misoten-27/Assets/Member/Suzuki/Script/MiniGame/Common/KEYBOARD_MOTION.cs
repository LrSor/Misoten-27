using UnityEngine;
using UnityEngine.InputSystem;

//==================================================
// キーボードで「まわす・ふる」（ミニゲーム共通）
//
// ・W / S / A / D のどれかを、直前と違うキーで押すたびに 1 回と数える（交互に押す）
//   例：W → S → W → S … や A → D → A → D … （同じキーの連打は数えない）
//   ふるミニゲーム：1 回 = 1 回振った / まわすミニゲーム：1 回 = 半回転
// ・S を押した回数も数える（風船の「振り下ろし」に使う）
// ・同じフレームに何回読んでも同じ値を返す（いくつかの部品から読んでよい）
// ・通信のときは、澤田さんの通信（NetworkTestSession）が数えて、ミニゲームを動かす PC に送る
//==================================================
public static class KEYBOARD_MOTION
{
    static readonly Key[] KEYS = { Key.W, Key.S, Key.A, Key.D };

    static Key s_last = Key.None;
    static int s_frame = -1;
    static int s_steps;
    static int s_downs;

    // このフレームに「交互に押した」回数
    public static int Steps
    {
        get { Refresh(); return s_steps; }
    }

    // このフレームに S（振り下ろし）を押した回数
    public static int Downs
    {
        get { Refresh(); return s_downs; }
    }

    // 「直前に押したキー」を忘れる（ミニゲームが始まるときなど）
    public static void ResetSequence()
    {
        s_last = Key.None;
    }

    static void Refresh()
    {
        if (s_frame == Time.frameCount) return;

        s_frame = Time.frameCount;
        s_steps = 0;
        s_downs = 0;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null || !Application.isFocused) return;

        foreach (Key key in KEYS)
        {
            if (!keyboard[key].wasPressedThisFrame) continue;

            if (key != s_last)
            {
                s_steps++;
                s_last = key;
            }

            if (key == Key.S) s_downs++;
        }
    }
}
