using System;
using UnityEngine;

//==================================================
// タイトルの「誰が参加していて、誰が準備OKか」を決める部品の土台
//
// TITLE_SCREEN（画面）は、このクラスを通してだけプレイヤーの状態を見る。
// なので、本番の構成に合わせて中身だけ差し替えられる
//
//   ・PC 1 台に Joy-Con を何本もつなぐ
//       → TITLE_LOCAL_JOYCON_PLAYERS（今あるもの）
//   ・PC 4 台に 1 本ずつ（通信でそろえる）
//       → このクラスを継承した通信用のものを作って、TitleScreen に付け替える
//         （通信担当の人向け。下の「作るときの約束」を守れば画面側は変えなくてよい）
//
// ■ 作るときの約束
//   ・IsJoined / IsReady … 0 = 1P ～ 3 = 4P。全員の画面で同じ結果になるようにする
//   ・Tick               … 毎フレーム呼ばれる。入力を読んで状態を更新する
//   ・ConsumeStartRequest… 「ゲーム開始」になったフレームだけ true を返す
//                          （通信なら、全員の PC で同じタイミングで true にする）
//   ・準備OK が変わったら NotifyReadyChanged を呼ぶ（画面の演出・効果音に使う）
//==================================================
public abstract class TITLE_PLAYER_SOURCE : MonoBehaviour
{
    public const int MAX_PLAYERS = 4;

    // 準備OK が変わった（プレイヤー番号, 準備OK になったか）
    public event Action<int, bool> ReadyChanged;

    public abstract bool IsJoined(int index);

    public abstract bool IsReady(int index);

    public abstract void Tick();

    public abstract bool ConsumeStartRequest();

    // true：全員準備OK になったら自動で始まる（ボタンで開始しない。案内の文言が変わる）
    public virtual bool StartsAutomatically
    {
        get { return false; }
    }

    // この PC のプレイヤー（0 = 1P）。決まっていなければ -1
    public virtual int LocalPlayerIndex
    {
        get { return -1; }
    }

    // そのプレイヤーの Joy-Con が左か右か（-1：分からない / 0：左 / 1：右）
    // 画面に「どのボタンを押すか」の絵を出すのに使う
    public virtual int GetControllerSide(int index)
    {
        return -1;
    }

    // 長押しの進み具合（0 ～ 1）。準備OK にする長押しの途中を画面に出すのに使う
    public virtual float GetHoldProgress(int index)
    {
        return 0f;
    }

    // 他の人に伝える部屋のコード（通信していなければ null）
    public virtual string RoomCode
    {
        get { return null; }
    }

    // 枠に出す状態の文言を差し替えたいとき（null なら画面側の文言）
    public virtual string GetStateText(int index)
    {
        return null;
    }

    // 参加している人数
    public int JoinedCount
    {
        get
        {
            int count = 0;

            for (int i = 0; i < MAX_PLAYERS; i++)
            {
                if (IsJoined(i)) count++;
            }

            return count;
        }
    }

    // 参加している全員が準備OKか（1 人以上）
    public bool IsAllReady
    {
        get
        {
            int joined = 0;

            for (int i = 0; i < MAX_PLAYERS; i++)
            {
                if (!IsJoined(i)) continue;

                joined++;

                if (!IsReady(i)) return false;
            }

            return joined > 0;
        }
    }

    protected void NotifyReadyChanged(int index, bool isReady)
    {
        ReadyChanged?.Invoke(index, isReady);
    }
}
