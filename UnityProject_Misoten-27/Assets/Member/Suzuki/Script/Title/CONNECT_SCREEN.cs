using Sawada.Cordex;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

//==================================================
// 通信シーン（ゲームを起動して最初の 1 回だけ通るシーン）
//
// ・部屋を作る / コードで参加する画面は、澤田さんの TitleLobbyFlow のメニューを使う
//   （このシーンに置いた TitleLobbyFlow の Inspector で、次に移るシーン名を決めている）
// ・部屋に入っても、このシーンのまま全員の接続を待つ（TitleLobbyFlow の Gather Before Lobby）
// ・全員つながったら、Host が「Go to Title」ボタン / Enter / Joy-Con の＋ を押す
//   → 全員がタイトル（待機画面）へ移る
// ・ゲーム中・リザルトのあとはタイトルへ戻るので、このシーンにはもう来ない
//   （切断・退出したときだけ、ここに戻ってくる）
//
// このスクリプトは、シーンを開いたらすぐにメニューを出すのと、
// メニューを閉じてしまったときにボタンでもう一度開くだけ
//==================================================
public class CONNECT_SCREEN : MonoBehaviour
{
    [Tooltip("メニューを閉じているときに出す文字（任意）")]
    [SerializeField] private Text m_guideText;

    [SerializeField] private string m_guide = "クリック / キーを押して接続メニューを開く";

    void Start()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        OpenMenu();
    }

    void Update()
    {
        TitleLobbyFlow flow = TitleLobbyFlow.Current;

        if (flow == null)
        {
            return;
        }

        // 全員の接続待ち：Host が Enter / Joy-Con の＋でタイトルへ進める（Client では何も起きない）
        if (flow.IsGathering && IsProceedPressed())
        {
            flow.ProceedToLobby();
            return;
        }

        // キーボードだけで操作：Enter で部屋を作る（コードを入れてあれば参加）、Tab で LAN / インターネット切り替え
        if (flow.IsMenuOpen && !flow.IsBusy && Keyboard.current != null)
        {
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            {
                flow.SuzukiSubmitConnect();
                return;
            }

            if (Keyboard.current.tabKey.wasPressedThisFrame)
            {
                flow.SuzukiToggleInternet();
            }
        }

        // つないでいる最中・メニューを開いている間は何もしない
        if (flow.IsBusy || flow.IsMenuOpen)
        {
            if (m_guideText != null && m_guideText.text.Length > 0)
            {
                m_guideText.text = "";
            }

            return;
        }

        if (m_guideText != null && m_guideText.text != m_guide)
        {
            m_guideText.text = m_guide;
        }

        // メニューを閉じたあと、何か押したらもう一度開く
        bool pressed =
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        if (pressed)
        {
            OpenMenu();
        }
    }

    static bool IsProceedPressed()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
        {
            return true;
        }

        JoyconManager manager = JoyconManager.Instance;

        if (manager != null && manager.isActiveAndEnabled && manager.j != null)
        {
            foreach (Joycon joycon in manager.j)
            {
                if (joycon != null &&
                    joycon.state >= Joycon.state_.ATTACHED &&
                    joycon.GetButtonDown(Joycon.Button.PLUS))
                {
                    return true;
                }
            }
        }

        return false;
    }

    static void OpenMenu()
    {
        if (TitleLobbyFlow.Current != null)
        {
            TitleLobbyFlow.Current.OpenMenu();
        }
    }
}
