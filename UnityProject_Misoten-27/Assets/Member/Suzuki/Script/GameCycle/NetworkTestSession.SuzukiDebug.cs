using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sawada.Cordex
{
    //==================================================
    // 鈴木追加：デバッグ用。ゲームシーンで 1～9・0・-・^ キーを押すと、その番号のミニゲームをすぐに遊べる
    //   （同じミニゲームが複数あるときは 1 つだけ割り当てる）
    //
    // ・ミニゲームの近く（ミニゲームゾーン）にいなくても始められる
    // ・番号とミニゲームの対応は、ゲームが始まったときに Console に出る
    //   （シーンにあるミニゲームの並び順。止めてある（非アクティブの）ミニゲームは遊べない）
    // ・エディターと Development Build だけで動く（本番のビルドでは何もしない）
    // ・使わないときは NetworkTestSession の Inspector で「Suzuki Debug Mini Game Keys」を OFF にする
    //==================================================
    public sealed partial class NetworkTestSession
    {
        [Header("鈴木追加：デバッグ（エディター・Development Build のみ）")]
        [Tooltip("ON：1～9 キーで、その番号のミニゲームを近くにいなくても始められる")]
        [SerializeField] bool m_suzukiDebugMiniGameKeys = true;

        bool m_suzukiDebugListed;

        // キーの番号 → ミニゲームの番号（重複をのぞいたもの）
        readonly System.Collections.Generic.List<int> m_suzukiDebugIds = new System.Collections.Generic.List<int>();

        // 「MiniGameSystem_GraffitiPRE」「〇〇 (1)」などを同じ名前にそろえる
        static string SuzukiBaseName(string name)
        {
            string s = System.Text.RegularExpressions.Regex.Replace(name, @"\s*\(\d+\)$", "");
            if (s.EndsWith("PRE")) s = s.Substring(0, s.Length - 3);
            return s.Trim();
        }

        static readonly Key[] SUZUKI_DIGITS =
            { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0, Key.Minus, Key.Equals };

        // 画面に出す名前（日本語キーボードでは Equals の位置が ^ キー）
        static readonly string[] SUZUKI_LABELS =
            { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "^" };

        static readonly Key[] SUZUKI_NUMPAD =
            { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9, Key.Numpad0, Key.NumpadMinus, Key.NumpadPlus };

        // ミニゲームを遊んでいないときに毎フレーム呼ぶ（UpdateMiniGameInput から）
        void SuzukiUpdateDebugMiniGameKeys()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!m_suzukiDebugMiniGameKeys || localId <= 0) return;

            // 番号とミニゲームの対応を、最初に 1 回だけ作って Console に出す
            // 同じミニゲームが複数ある（GraffitiPRE など）ときは、1 つだけキーに割り当てる
            if (!m_suzukiDebugListed && m_miniGames.Count > 0)
            {
                m_suzukiDebugListed = true;
                m_suzukiDebugIds.Clear();
                var names = new System.Collections.Generic.List<string>();

                for (int i = 0; i < m_miniGames.Count; i++)
                {
                    var system = m_miniGames[i].m_system;
                    if (system == null) continue;

                    string key = SuzukiBaseName(system.name);
                    int found = names.IndexOf(key);
                    bool active = system.gameObject.activeInHierarchy;

                    if (found < 0)
                    {
                        names.Add(key);
                        m_suzukiDebugIds.Add(i + 1);
                    }
                    else if (active && !m_miniGames[m_suzukiDebugIds[found] - 1].m_system.gameObject.activeInHierarchy)
                    {
                        // 先に見つけた方が非アクティブなら、遊べる方に入れ替える
                        m_suzukiDebugIds[found] = i + 1;
                    }
                }

                var text = new StringBuilder("[デバッグ] 1～9・0・-・^ キーでミニゲームを始める：\n");

                for (int k = 0; k < m_suzukiDebugIds.Count && k < SUZUKI_DIGITS.Length; k++)
                {
                    var system = m_miniGames[m_suzukiDebugIds[k] - 1].m_system;
                    text.Append(SUZUKI_LABELS[k]).Append("：").Append(system.name)
                        .Append(system.gameObject.activeInHierarchy ? "" : "（非アクティブ：遊べない）").Append('\n');
                }

                if (m_suzukiDebugIds.Count > SUZUKI_DIGITS.Length)
                {
                    text.Append("（13 種類目以降はキーがないので、デバッグでは始められません）\n");
                }

                Debug.Log(text.ToString());
            }

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null || !Application.isFocused) return;

            for (int i = 0; i < SUZUKI_DIGITS.Length && i < m_suzukiDebugIds.Count; i++)
            {
                if (keyboard[SUZUKI_DIGITS[i]].wasPressedThisFrame || keyboard[SUZUKI_NUMPAD[i]].wasPressedThisFrame)
                {
                    SuzukiRequestDebugMiniGame(m_suzukiDebugIds[i]);
                    return;
                }
            }
#endif
        }

        // RequestMiniGame と同じ。ただし近くにいなくても始められる印を付ける
        bool SuzukiRequestDebugMiniGame(int gameId)
        {
            if (localId <= 0 || gameId < 1 || gameId > m_miniGames.Count || IsMiniGamePlayer(localId)
                || Time.realtimeSinceStartup < m_miniGameRequestAt) return false;

            var system = m_miniGames[gameId - 1].m_system;

            if (system == null || !system.gameObject.activeInHierarchy)
            {
                Debug.LogWarning("[デバッグ] " + gameId + " 番のミニゲーム（" + (system != null ? system.name : "?") + "）は非アクティブなので遊べません");
                return false;
            }

            Debug.Log("[デバッグ] " + gameId + " 番のミニゲームを始めます：" + system.name);

            m_miniGameRequestAt = Time.realtimeSinceStartup + .3f;
            var request = new MiniGamePacket { m_operation = "start", m_game = gameId, m_suzukiDebug = true };

            if (hosting) return HandleMiniGameRequest(localId, request, Time.realtimeSinceStartup);
            if (server == null) return false;

            Send(server, new Message { kind = "minigame", m_miniGame = request });
            return true;
        }

        // Host：近くにいなくても始めてよいか（デバッグの印があって、デバッグが ON のとき）
        bool SuzukiAllowDebugStart(MiniGamePacket packet)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return packet != null && packet.m_suzukiDebug && m_suzukiDebugMiniGameKeys;
#else
            return false;
#endif
        }
    }
}
