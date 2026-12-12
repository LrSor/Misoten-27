namespace Sawada.Cordex
{
    //==================================================
    // 澤田さんの NetworkTestSession に「タイムアップして、リザルトへ移る準備中か」を聞く窓口を足す
    // （NETWORK_TRANSITION が、ゲームが片付けられる前の画面を撮っておくために使う）
    //
    // ※ 澤田さんのファイルは変更していない（partial class）
    //==================================================
    public sealed partial class NetworkTestSession
    {
        public bool SuzukiIsMatchEnding => matchEnding;
    }
}
