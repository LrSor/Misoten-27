using Sawada.Cordex;
using UnityEngine;
using UnityEngine.InputSystem;

//==================================================
// タイトルのプレイヤー状態：通信版（澤田さんの TitleLobbyFlow を使う）
//
// ・通信シーンで部屋に入ったあと、このタイトルで全員を待つ
// ・枠に出るのは、部屋に入っている全員（1P = Host）
// ・この PC の Joy-Con（どれか 1 本）を横持ちして、右側のボタンを 1 秒長押し → 自分が準備OK
//   （左 Joy-Con：下ボタン / 右 Joy-Con：X。TITLE_HOLD_INPUT で決めている）
//   －ボタン → 自分の準備OK を取り消し
// ・全員が準備OK になると、TitleLobbyFlow が自動でゲームを始める
// ・ほかの人の「長押しの進み具合」と「Joy-Con の向き」も、通信で受け取って枠に出す
//   （TitleLobbyFlow.SuzukiPads.cs で送り合っている）
//
// キーボード：Enter で準備OK の切り替え（デバッグ用の Space はエディター・Development Build のみ）
//==================================================
public class TITLE_NETWORK_PLAYERS : TITLE_PLAYER_SOURCE
{
    [Tooltip("準備OK にするまでの長押しの時間（秒）")]
    [SerializeField] private float m_holdTime = 1f;

    private readonly TITLE_HOLD_INPUT m_hold = new TITLE_HOLD_INPUT();

    [Tooltip("エディター・Development Build でキーボードのデバッグ操作を使う")]
    [SerializeField] private bool m_useKeyboardDebug = true;

    [SerializeField] private string m_stateInResult = "結果確認中";

    private readonly bool[] m_lastReady = new bool[MAX_PLAYERS];

    // ほかの人の長押しの進み具合（届くのは 1 秒に 15 回くらいなので、なめらかにして見せる）
    private readonly float[] m_remoteHold = new float[MAX_PLAYERS];

    // 準備OK の切り替えを送ってから、Host の返事が来るまで次を送らない（二重送信を防ぐ）
    const float PENDING_TIMEOUT = 1.5f;
    private bool m_hasPending;
    private bool m_pendingReady;
    private float m_pendingTime;
    private bool m_entrySaved;

    // 通信の部屋に入っているか（入っていなければ、このクラスは使わない）
    public static bool IsAvailable
    {
        get { return TitleLobbyFlow.Current != null && TitleLobbyFlow.Current.IsInRoom; }
    }

    static TitleLobbyFlow Flow
    {
        get { return TitleLobbyFlow.Current; }
    }

    public override bool StartsAutomatically
    {
        get { return true; }
    }

    public override int LocalPlayerIndex
    {
        get { return IsAvailable ? Flow.PlayerNumber - 1 : -1; }
    }

    public override string RoomCode
    {
        get { return IsAvailable ? Flow.RoomCode : null; }
    }

    public override bool IsJoined(int index)
    {
        return IsAvailable && Flow.IsPlayerPresent(index + 1);
    }

    public override bool IsReady(int index)
    {
        return IsJoined(index) && Flow.IsPlayerPrepared(index + 1);
    }

    // 自分の枠はこの PC の Joy-Con、ほかの人の枠は通信で届いた向き
    public override int GetControllerSide(int index)
    {
        if (index != LocalPlayerIndex)
        {
            return IsJoined(index) ? Flow.SuzukiGetPadSide(index + 1) : -1;
        }

        return GetLocalSide();
    }

    public override float GetHoldProgress(int index)
    {
        if (index < 0 || index >= MAX_PLAYERS || IsReady(index)) return 0f;

        return index == LocalPlayerIndex ? m_hold.Progress : m_remoteHold[index];
    }

    static int GetLocalSide()
    {
        Joycon joycon = GetLocalJoycon();

        return joycon == null ? -1 : joycon.isLeft ? 0 : 1;
    }

    public override string GetStateText(int index)
    {
        // リザルトからまだ戻ってきていない人
        if (IsJoined(index) && !Flow.IsPlayerInLobby(index + 1))
        {
            return m_stateInResult;
        }

        return null;
    }

    // 全員そろったら TitleLobbyFlow が自動で始めるので、ここからは頼まない
    public override bool ConsumeStartRequest()
    {
        return false;
    }

    public override void Tick()
    {
        if (!IsAvailable)
        {
            return;
        }

        // ゲームの読み込みが始まった：参加者を残しておく
        if (Flow.IsLoading)
        {
            if (!m_entrySaved)
            {
                m_entrySaved = true;
                TITLE_ENTRY.Save(this);
            }

            return;
        }

        UpdateInput();
        UpdatePads();
        NotifyChanges();
    }

    // 自分の状態を渡して、ほかの人の長押しをなめらかに追いかける
    void UpdatePads()
    {
        int local = LocalPlayerIndex;
        bool isReady = local >= 0 && IsReady(local);

        Flow.SuzukiSetLocalPad(isReady ? 0f : m_hold.Progress, GetLocalSide());

        float step = Time.unscaledDeltaTime / Mathf.Max(0.1f, m_holdTime) * 2f;

        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            float target = i != local && IsJoined(i) ? Flow.SuzukiGetPadHold(i + 1) : 0f;

            // 離したとき（0 になったとき）はすぐ消す
            m_remoteHold[i] = target <= 0f ? 0f : Mathf.MoveTowards(m_remoteHold[i], target, step);
        }
    }

    void UpdateInput()
    {
        if (Flow.IsLeaving)
        {
            return;
        }

        bool isReady = Flow.IsPlayerPrepared(Flow.PlayerNumber);

        bool submit = false;
        bool cancel = false;

        Joycon joycon = GetLocalJoycon();

        m_hold.HoldTime = m_holdTime;

        if (joycon != null)
        {
            if (isReady)
            {
                // 準備OK 中：－で取り消し。長押ししたボタンを離すまでは次を数えない
                cancel = joycon.GetButtonDown(Joycon.Button.MINUS);
                m_hold.Update(TITLE_HOLD_INPUT.IsReadyHeld(joycon), 0f);

                if (cancel) m_hold.Block();
            }
            else
            {
                // まだ：準備OK のボタンを長押し
                submit = m_hold.Update(TITLE_HOLD_INPUT.IsReadyHeld(joycon), Time.unscaledDeltaTime);
            }
        }
        else
        {
            m_hold.Reset();
        }

        // キーボード：Enter で準備OK の切り替え（ビルドしたゲームでも使える）
        Keyboard keyboard = Keyboard.current;

        bool keyboardToggle = keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // デバッグ：Space でも切り替え（エディター・Development Build のみ）
        keyboardToggle |= m_useKeyboardDebug && keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
#endif

        if (keyboardToggle)
        {
            if (isReady) cancel = true;
            else submit = true;
        }

        // 送った切り替えが Host に届いて反映されたか（または時間切れ）を確認
        if (m_hasPending &&
            (isReady == m_pendingReady || Time.unscaledTime - m_pendingTime > PENDING_TIMEOUT))
        {
            m_hasPending = false;
        }

        if (m_hasPending)
        {
            return;
        }

        if ((submit && !isReady) || (cancel && isReady))
        {
            Flow.TogglePrepared();

            m_hasPending = true;
            m_pendingReady = !isReady;
            m_pendingTime = Time.unscaledTime;
        }
    }

    // 準備OK が変わったら画面に知らせる（自分以外の人の分も）
    void NotifyChanges()
    {
        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            bool isReady = IsReady(i);

            if (isReady != m_lastReady[i])
            {
                m_lastReady[i] = isReady;
                NotifyReadyChanged(i, isReady);
            }
        }
    }

    // この PC につながっている Joy-Con のうち、最初の 1 本
    static Joycon GetLocalJoycon()
    {
        JoyconManager manager = JoyconManager.Instance;

        if (manager == null ||
            !manager.isActiveAndEnabled ||
            manager.j == null)
        {
            return null;
        }

        foreach (Joycon joycon in manager.j)
        {
            if (joycon != null && joycon.state >= Joycon.state_.ATTACHED)
            {
                return joycon;
            }
        }

        return null;
    }
}
