# Codex 作業ルール

## 適用範囲と優先事項

- 依頼から期待する結果・変更可能な範囲・合否の判定方法を決める。手順は既存の実装に合わせて選び、範囲内の作業は検証まで進める。
- Unityの作業には目的に合う登録済みスキルを選ぶ。スキルの手順で編集範囲や依存関係の変更権限を広げない。
- Unity プロジェクトのルートは `D:\制作\Unity\UnityProjects\Misoten-27\UnityProject_Misoten-27` とする。
- 本ファイルのパス表記は、特記がなければ上記プロジェクトルートからの相対パスとする。
- 作業前に適用される AGENTS.md と既存の変更内容を確認する。ユーザーや他の作業者による変更を上書き・取り消ししない。
- バックアップは不要とする。ユーザーから明示的に依頼されない限り、バックアップ用のファイル・フォルダーや複製を作成しない。作業対象として依頼された複製はこの制約に含めない。
- 指定範囲外の変更が必要な場合は、変更せず、必要なパスと理由を提示してユーザーに確認する。

## Assets 内の編集範囲

- `Assets` 内で編集・作成・削除・移動・名前変更できる範囲は、原則として `Assets/Member/Sawada/` 配下のみとする。
- 例外として、後述の Scene 一覧に明記した `Assets/Main_KAri/Scene/` 内の3シーンは、既存 `.unity` ファイルの編集のみ許可する。
- 上記の例外を除き、`Assets/Member/Sawada/` の外にあるアセットと `.meta` ファイルは変更しない。参照・調査は可能とする。例外の3シーンに付随する既存 `.meta` ファイルも変更しない。
- 以下の Prefab、Scene、新規追加の制約を併せて守る。

## Prefab

- 既存の Prefab で編集できるのは、次のファイルのみとする。
  - `Assets/Member/Sawada/Prefab/Player/Player_cordex.prefab`
- 上記以外の既存 `.prefab` は編集・削除・移動・名前変更しない。
- Prefab の参照先や Variant の元 Prefab を経由して、許可されていないファイルを変更しない。
- 新しい Prefab の作成も、ユーザーから明示的に依頼された場合に限り、後述の新規追加先に作成する。

## Scene

- 編集対象の Scene は次のファイルのみとする。
  - `Assets/Member/Sawada/Scenes/CordexScene.unity`
  - `Assets/Member/Sawada/Scenes/testMapPlayerMove.unity`
  - `Assets/Member/Sawada/Scenes/SawadaGame.unity`
  - `Assets/Main_KAri/Scene/Title_Kari.unity`
  - `Assets/Main_KAri/Scene/PlayerLobby.unity`
  - `Assets/Main_KAri/Scene/Game_11_26_02.unity`
- 上記 Scene の許可は編集のみとし、削除・移動・名前変更は許可しない。
- 指定 Scene が見つからない場合は、別の Scene を代わりに変更せず、ユーザーに確認する。
- 他の Scene は編集・削除・移動・名前変更しない。

## 新規追加先

- Assets 内でファイルやフォルダーを追加する場合は、すべて `Assets/Member/Sawada/Cordex/` 配下に配置する。
- 新規アセットに付随する `.meta` ファイルは、対応するアセットと同じ場所に配置する。
- 上記の指定 Scene や指定 Prefab が存在しない場合も、無断で新規作成せずユーザーに確認する。
- 例外として、ユーザー指定の Asset Store パッケージ `50 Free PBR Materials`（242760）は、パッケージ既定の配置先のままインポートしてよい。このインポートに必要なファイルと `.meta` の新規追加は、上記の Assets 内の編集範囲および新規追加先の制約の対象外とする。既存ファイルと衝突する場合は上書きせず確認する。

## Unity の参照と作業の安全性

- 既存 `.meta` の GUID を変更・再生成しない。アセットを移動する場合は対応する `.meta` も一緒に扱う。
- Unity のシリアライズ形式、GUID、fileID、Prefab の接続関係を維持する。意図しない Missing Script や参照切れを発生させない。
- Unity による自動保存・再シリアライズで許可範囲外の変更が発生していないか確認する。ユーザーの変更を巻き戻さない。
- `ProjectSettings/`、`Packages/`、Unity のバージョン、外部依存関係は、明示的な依頼がない限り変更しない。
- `Library/`、`Temp/`、`Logs/`、`Obj/` などの生成物を成果物に含めない。
- 依頼に必要な最小限の変更を行い、無関係なリファクタリングや一括整形をしない。

## 命名規則

### ローカル変数

- ロワーキャメルケースで書く（例: `snakeCase`、`ansValue`）。
- できるだけ名詞で宣言する。

### グローバル変数

- ロワーキャメルケースに接頭辞 `g_` を付ける（例: `g_snakeCase`、`g_ansValue`）。
- できるだけ名詞で宣言する。

### メンバー変数

- ロワーキャメルケースに接頭辞 `m_` を付ける（例: `m_snakeCase`、`m_ansValue`）。
- できるだけ名詞で宣言する。

### マクロ定義

- 全大文字のスネークケースで書く（例: `PLAYER_HEIGHT`、`SCREEN_SIZE`）。
- できるだけ名詞で宣言する。

### 列挙体定義

- 全大文字のスネークケースで書く（例: `PLAYER_HEIGHT`、`SCREEN_SIZE`）。
- できるだけ名詞で宣言する。

### ブール型の定義

- 動詞の後に `Flag` を付ける（例: `m_stopFlag`、`stopFlag`）。

### 関数名

- パスカルケースで書く（例: `CalculateDistance`、`UpdatePlayer`）。
- できるだけ動詞で書く。

### ヘッダーファイル・CPP ファイル

- パスカルケースで書く（例: `BoxCollider.cpp`、`BoxCollider.h`）。
- できるだけ動詞で書く。

### 構造体・クラス名

- 全大文字のスネークケースで書く（例: `PLAYER`、`SCREEN_SIZE`）。
- できるだけ名詞で宣言する。

## 確認と完了報告

- 作業終了前に差分を確認し、変更が上記の許可範囲に収まっていることを検証する。
- 文書のみなら内容と差分を確認する。実装変更では影響に応じてコンパイル、Missing Script、参照切れ、対象 Scene・Prefab の動作を確認する。不具合は再現手順、表示変更は同条件の画面比較で判定し、未実施の確認は理由を明記する。
- 完了時は日本語で以下を報告する。
  - 編集・追加・削除・移動したすべてのファイルの正確なパス（プロジェクトルート相対）と変更内容。
  - 実施した確認と結果、実施できなかった確認。
  - 残っている問題があれば、その内容。
