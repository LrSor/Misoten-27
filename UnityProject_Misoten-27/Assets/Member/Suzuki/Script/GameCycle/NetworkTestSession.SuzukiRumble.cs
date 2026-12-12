using System.Linq;

namespace Sawada.Cordex
{
    //==================================================
    // 澤田さんの NetworkTestSession に「このミニゲームは自分（この PC）のプレイヤーが遊んでいるか」を聞く窓口を足す
    // （Host で、Host 自身のプレイヤーが遊んでいるときだけ、その場で振動させるために使う）
    //
    // ※ 澤田さんのファイルは変更していない（partial class）
    //   中の変数名が変わったらここでコンパイルエラーになるので、そのときはこのファイルを直す
    //==================================================
    public sealed partial class NetworkTestSession
    {
        public bool SuzukiIsLocalMiniGame(MiniGame game)
        {
            if (game == null || localId <= 0) return false;

            return m_miniGames.Any(s =>
                s != null &&
                s.m_game == game &&
                s.m_state != null &&
                s.m_state.m_player == localId &&
                s.m_state.m_phase != MiniGamePhase.Closed);
        }
    }
}
