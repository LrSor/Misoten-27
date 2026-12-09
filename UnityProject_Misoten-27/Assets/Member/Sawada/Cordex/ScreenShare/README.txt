スマホ画面配信 / Cube テスト
==========================

1. Unityで ScreenShareCubeTest.unity を開き、Playを押します。
2. Gameタブを表示します。カメラ・床・動くCubeは再生時に生成されます。
3. PCとスマホを同じWi-Fi/LANに接続し、PC画面のQRコードを読み取ります。
4. スマホのブラウザでCubeとElapsedの更新を確認します。
   PCのRequestsが増えれば、閲覧ページから画像の取得要求が届いています。

接続できないとき
- URLはPCのLAN IPv4とTCPポート8091です。ネットワークを切り替えたら
  Stop sharing → Start sharingでアドレスを再取得してください。
- VPNや仮想ネットワーク等でIPが複数ある場合はNext PC addressで切り替えます。
- Windowsから通信許可を求められた場合は、利用中のプライベートネットワークで
  Unity Editorの通信を許可します。ファイアウォールの自動変更は行いません。
- ゲストWi-Fiの端末間通信制限がある場合は、端末間通信可能なLANで試します。
- 127.0.0.1しか出ない場合はLANのIPv4を取得できていません。スマホからは接続できません。
- ポート使用中の場合は、停止中にルートオブジェクトのm_portを変更して再開します。
- Unity EditorではGameタブからSceneタブへ切り替えると画像更新が止まる場合があります。
- 実行ファイルでもウィンドウを非表示・最小化すると描画が止まる場合があります。PC側も画面を表示して試してください。
- QRが小さい場合はGameビューを広げてください。URLを直接ブラウザへ入力しても閲覧できます。
- Stop / StartやPlayの再開始でURLのキーが変わるため、QRを読み直します。

仕様
- 画面全体（QR・UI込み）をJPEGとして配信します。音声・操作入力はありません。
- 初期値は最大幅960px、毎秒最大10回、JPEG品質75です。実際の更新速度は負荷と回線によります。
- Inspectorのm_frameRate / m_maxWidth / m_jpegQualityで調整できます。
- 最新画像のみを保持し、録画ファイルは作成しません。画像更新時にGPU読戻しとJPEG圧縮の負荷があります。
- 外部QR生成サービス・追加Unityパッケージ・既存のSmartphoneTestServerは使用しません。
- QRは固定version 4/L、byte mode、mask 0、4セルの白い余白付きです。
  エンコーダーはProject Nayukiの実装を限定用途に適用しています。MIT表記はSCREEN_SHARE_QR.csを参照。
  https://www.nayuki.io/page/qr-code-generator-library
- 撮影にはUnityのScreenCapture.CaptureScreenshotIntoRenderTextureを使用します。
  https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ScreenCapture.CaptureScreenshotIntoRenderTexture.html
- 他シーンで配信を自動起動する処理や、Build Settingsの変更は含みません。
