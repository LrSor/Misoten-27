using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sawada.Cordex
{
    //==================================================
    // 鈴木追加：タイトル（待機シーン）で、全員の「長押しの進み具合」と「Joy-Con の向き」を共有する
    //
    // ・澤田さんの TitleLobbyFlow に足した部分（partial）。本体の通信の仕組みはそのまま使う
    // ・Client → Host：自分の状態（pad）を、変わったときだけ送る（1 秒に最大 15 回）
    // ・Host → 全員：全員分の状態（pads）を、変わったときだけ送る（1 秒に最大 15 回）
    // ・TITLE_NETWORK_PLAYERS が、自分の状態を渡して、ほかの人の状態を読む
    //==================================================
    public sealed partial class TitleLobbyFlow
    {
        const float SuzukiPadInterval = 1f / 15f;

        readonly float[] suzukiHolds = new float[4];
        readonly int[] suzukiSides = { -1, -1, -1, -1 };
        float suzukiLocalHold;
        int suzukiLocalSide = -1;
        float suzukiSentHold = -1f;
        int suzukiSentSide = -2;
        float suzukiSendAt;
        bool suzukiPadsDirty;

        // 自分の状態（hold：長押しの進み具合 0～1、side：0 左 Joy-Con / 1 右 Joy-Con / -1 なし）
        public void SuzukiSetLocalPad(float hold, int side)
        {
            suzukiLocalHold = Mathf.Clamp01(hold);
            suzukiLocalSide = side;
        }

        // プレイヤー番号（1～4）の、長押しの進み具合
        public float SuzukiGetPadHold(int id)
        {
            if (id == localId) return suzukiLocalHold;
            return id >= 1 && id <= 4 ? suzukiHolds[id - 1] : 0f;
        }

        // プレイヤー番号（1～4）の、Joy-Con の向き（-1：分からない・つながっていない）
        public int SuzukiGetPadSide(int id)
        {
            if (id == localId) return suzukiLocalSide;
            return id >= 1 && id <= 4 ? suzukiSides[id - 1] : -1;
        }

        void SuzukiTickPads(float now)
        {
            if (!inRoom || loading || leaving) return;

            bool atTitle = SceneManager.GetActiveScene().name == lobbySceneName;
            float hold = atTitle ? suzukiLocalHold : 0f;
            int side = atTitle ? suzukiLocalSide : -1;

            if (host)
            {
                // 自分（1P）の分を入れる。部屋にいない人の分は消す
                if (!Mathf.Approximately(suzukiHolds[0], hold) || suzukiSides[0] != side)
                {
                    suzukiHolds[0] = hold;
                    suzukiSides[0] = side;
                    suzukiPadsDirty = true;
                }

                for (int i = 1; i < 4; i++)
                {
                    if (!members.Contains(i + 1) && (suzukiHolds[i] != 0f || suzukiSides[i] != -1))
                    {
                        suzukiHolds[i] = 0f;
                        suzukiSides[i] = -1;
                        suzukiPadsDirty = true;
                    }
                }

                if (!suzukiPadsDirty || now < suzukiSendAt) return;

                suzukiPadsDirty = false;
                suzukiSendAt = now + SuzukiPadInterval;

                var packet = new Packet { kind = "pads", holds = (float[])suzukiHolds.Clone(), sides = (int[])suzukiSides.Clone() };

                foreach (var guest in guests.Where(g => g.id > 0 && g.closeAt == 0))
                {
                    Send(guest.peer, packet);
                }

                return;
            }

            if (server == null || now < suzukiSendAt) return;

            // 変わったときだけ送る（離したとき＝0 は必ず送る）
            bool changed = side != suzukiSentSide ||
                           Mathf.Abs(hold - suzukiSentHold) >= 0.04f ||
                           (hold == 0f && suzukiSentHold != 0f);

            if (!changed) return;

            suzukiSentHold = hold;
            suzukiSentSide = side;
            suzukiSendAt = now + SuzukiPadInterval;
            Send(server, new Packet { kind = "pad", hold = hold, side = side });
        }

        // 鈴木追加：キーボードだけで部屋を作る・入る（CONNECT_SCREEN が Enter / Tab で呼ぶ）
        //   入力欄にコードがあれば参加、空なら部屋を作る（Host）
        public void SuzukiSubmitConnect()
        {
            if (busy || inRoom || !menu) return;

            if (!string.IsNullOrWhiteSpace(input)) JoinRoom();
            else CreateRoom();
        }

        // LAN / インターネットの切り替え
        public void SuzukiToggleInternet()
        {
            if (busy || inRoom || !menu) return;
            internet = !internet;
        }

        // Host：Client から状態が届いた（pad なら true）
        bool SuzukiHandlePadFromGuest(Guest guest, Packet packet)
        {
            if (packet.kind != "pad") return false;

            if (!loading && guest.id >= 2 && guest.id <= 4)
            {
                suzukiHolds[guest.id - 1] = Mathf.Clamp01(packet.hold);
                suzukiSides[guest.id - 1] = Mathf.Clamp(packet.side, -1, 1);
                suzukiPadsDirty = true;
            }

            return true;
        }

        // Client：Host から全員分の状態が届いた（pads なら true）
        bool SuzukiHandlePadsFromHost(Packet packet)
        {
            if (packet.kind != "pads") return false;

            if (packet.holds != null && packet.sides != null && packet.holds.Length == 4 && packet.sides.Length == 4)
            {
                for (int i = 0; i < 4; i++)
                {
                    suzukiHolds[i] = Mathf.Clamp01(packet.holds[i]);
                    suzukiSides[i] = Mathf.Clamp(packet.sides[i], -1, 1);
                }
            }

            return true;
        }
    }
}
