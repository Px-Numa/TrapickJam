# 開発ルール

このドキュメントでは，TrapCollector の共同開発における基本ルールをまとめます．  
作業を始める前に一度確認してください．

---

## 1. 基本方針

このプロジェクトでは，GitHub Desktopを用いて共同開発を行います．

基本的に，`main` ブランチへ直接作業内容を反映せず，各自で作業用ブランチを作成し，Pull Requestを通して `main` に取り込みます．

---

## 2. 開発環境

使用するUnityのバージョンは，プロジェクト作成者が指定したものに統一します．  
Unity Hubでプロジェクトを開く際，異なるバージョンで開かないよう注意してください．

使用環境：

- Unity
- GitHub Desktop
- Git LFS
- Visual Studio / Visual Studio Code など

---

## 3. 初回セットアップ

初めて開発に参加する場合は，以下の手順でセットアップしてください．

1. GitHub DesktopでこのリポジトリをCloneする
2. Unity Hubを開く
3. Cloneしたフォルダを `Add project from disk` で追加する
4. 指定されたUnityバージョンでプロジェクトを開く
5. 初回起動時は `Library` フォルダの生成に時間がかかる場合があります

---

## 4. Git LFSについて

このプロジェクトでは，画像・音声・3Dモデルなどの大きなファイルを扱うため，Git LFSを使用します．

初回のみ，コマンドプロンプトまたはGit Bashで以下を実行してください．

```bash
git lfs install
```

Git LFSで管理する主なファイル形式：

```text
.png
.jpg
.jpeg
.psd
.wav
.mp3
.ogg
.mp4
.mov
.fbx
.blend
.tga
.ttf
.otf
```

---

## 5. Gitで管理するもの・しないもの

### Gitで管理するもの

以下はGitで管理します．

```text
Assets/
Packages/
ProjectSettings/
.gitignore
.gitattributes
README.md
CONTRIBUTING.md
CREDITS.md
```

### Gitで管理しないもの

以下はUnityや各PCが自動生成するため，Gitに入れません．

```text
Library/
Temp/
Obj/
Logs/
UserSettings/
Build/
Builds/
.vs/
```

これらがGitHub Desktopの変更一覧に出てきた場合は，コミットせずに相談してください．

---

## 6. Unityの注意点

### .metaファイルを削除しない

Unityでは，画像・Prefab・Scene・Scriptなどに対応する `.meta` ファイルが自動生成されます．

`.meta` ファイルにはUnity上の参照情報が含まれているため，削除しないでください．  
`.meta` ファイルが消えると，PrefabやScene内の参照が壊れる可能性があります．

### 同じSceneを同時に編集しない

UnityのSceneファイルは競合が起きやすいため，同じSceneを複数人で同時に編集しないようにしてください．

作業前にDiscordなどで，

```text
GameSceneを編集します
TitleSceneを編集します
```

のように共有してください．

可能な限り，Sceneに直接作り込むのではなく，PrefabやScript単位で分業してください．

---

## 7. ブランチ運用

`main` ブランチは安定版として扱います．  
作業を行う場合は，`main` から作業用ブランチを作成してください．

### ブランチ名のルール

```text
feature/作業内容
fix/修正内容
docs/文書内容
chore/作業内容
```

### 例

```text
feature/add_player_motion
feature/add_trap
fix/config_button_bug
docs/add_readme
chore/setting_LFS
```

内容に関しては，体言止めにしてください．
例えば，「～する」「～しました」は禁止とします．
また，**ブランチ名は英語**にしてください．

### 種類の目安

| 種類 | 用途 |
|---|---|
| feature | 新機能の追加 |
| fix | バグ修正 |
| docs | READMEなどの文書修正 |
| chore | 設定・整理・環境構築 |
| refactor | 挙動を変えないコード整理 |

---

## 8. 作業の流れ

基本的な作業の流れは以下の通りです．

1. 作業前に `Fetch origin` / `Pull origin` を行う
2. `main` から作業用ブランチを作成する
3. 作業する
4. 変更内容を確認する
5. コミットする
6. GitHubにPushする
7. Pull Requestを作成する
8. 他のメンバーに確認してもらう
9. 問題なければ `main` にMergeする

---

## 9. コミットメッセージ

コミットメッセージは，以下の形式を基本とします．

```text
種類: 内容
```

### 使用する種類

| 種類 | 用途 |
|---|---|
| feat | 新機能の追加 |
| fix | バグ修正 |
| docs | ドキュメント修正 |
| style | 見た目や整形のみの変更 |
| chore | 設定・環境・素材整理など |
| test | テスト関連 |

### 例

```text
feat: プレイヤー移動処理を追加
feat: トラップ設置処理を追加
fix: トラップ設置時の向き判定を修正
fix: プレイヤーが壁をすり抜ける問題を修正
docs: READMEにセットアップ手順を追加
chore: Git LFS設定を追加
```

内容に関しては，体言止めにしてください．
例えば，「～する」「～しました」は禁止とします．

### 注意

一つのコミットに関係ない変更をまとめすぎないでください．  
できるだけ，「何を変更したか」が分かる単位でコミットしてください．

---

## 10. Pull Requestのルール

`main` に変更を取り込む場合は，Pull Requestを作成してください．

Pull Requestには，以下の内容を書いてください．

- 何を変更したか
- 動作確認した内容
- 影響しそうな箇所
- 相談したい点
- 見た目の変更がある場合はスクリーンショットや動画

### Pull Request作成時の確認項目

- [ ] Unityでエラーが出ていない
- [ ] 該当するSceneを再生して確認した
- [ ] 関係ないファイルを変更していない
- [ ] `Library` や `Temp` など不要なフォルダが入っていない
- [ ] `.meta` ファイルを削除していない
- [ ] 必要に応じてスクリーンショットや動画を添付した

---

## 11. C#の命名規則

### クラス名

クラス名は `PascalCase` にします．

```csharp
public class PlayerController
{
}
```

```csharp
public class TrapManager
{
}
```

### メソッド名

メソッド名は `PascalCase` にします．

```csharp
void MovePlayer()
{
}
```

```csharp
void SetTrap()
{
}
```

### ローカル変数・引数

ローカル変数と引数は `camelCase` にします．

```csharp
int playerHp;
float moveSpeed;
GameObject targetEnemy;
```

### privateフィールド

privateフィールドは `_camelCase` にします．

```csharp
private int _currentHp;
private float _moveSpeed;
private GameObject _trapPrefab;
```

### SerializeField

Inspectorから調整する値は，基本的に `private` にして `[SerializeField]` を付けます．

```csharp
[SerializeField] private float _moveSpeed = 5.0f;
[SerializeField] private GameObject _trapPrefab;
[SerializeField] private int _maxHp = 100;
```

### publicフィールド

理由なく `public` フィールドを使わないでください．  
外部から参照する必要がある場合は，プロパティやメソッドを使うことを検討してください．

```csharp
public int CurrentHp => _currentHp;
```

### 定数

定数は `PascalCase` にします．

```csharp
private const int MaxHp = 100;
private const float DefaultMoveSpeed = 5.0f;
```

---

## 12. Unity上の命名規則

### Scene

Scene名は `PascalCase` にします．

```text
TitleScene
GameScene
ResultScene
TestScene
```

### Script

Script名はクラス名と一致させます．

```text
PlayerController.cs
EnemyController.cs
TrapManager.cs
GameManager.cs
```

### Prefab

Prefab名は役割が分かる名前にします．

```text
Player.prefab
EnemySlime.prefab
TrapSpike.prefab
TrapFire.prefab
```

### Sprite / Image

画像素材は内容が分かる名前にします．

```text
Player_Idle.png
Player_Run.png
Trap_Spike.png
UI_Button_Start.png
```

### Audio

音声素材は用途が分かる名前にします．

```text
BGM_Title.ogg
BGM_Game.ogg
SE_Jump.wav
SE_TrapSet.wav
SE_Damage.wav
```

---

## 13. フォルダ構成

`Assets` 内は，基本的に以下の構成を目安に整理します．

```text
Assets/
├─ Scenes/
├─ Scripts/
├─ Prefabs/
├─ Sprites/
├─ Audio/
├─ Materials/
├─ Animations/
├─ UI/
├─ Settings/
└─ Tests/
```

必要に応じて，機能ごとにフォルダを分けても構いません．

例：

```text
Assets/
├─ Scripts/
│  ├─ Player/
│  ├─ Enemy/
│  ├─ Trap/
│  └─ UI/
```

---

## 14. Script作成時の注意

### 1つのScriptに役割を詰め込みすぎない

1つのScriptに多くの処理を詰め込みすぎると，後から修正しづらくなります．

例：

- PlayerController：プレイヤーの操作
- TrapManager：トラップの管理
- GameManager：ゲーム全体の状態管理
- UIManager：UIの表示管理

のように，役割ごとに分けてください．

### 変数名・メソッド名は意味が分かる名前にする

避けたい例：

```csharp
int a;
float tmp;
void DoSomething()
{
}
```

望ましい例：

```csharp
int currentHp;
float moveSpeed;
void UpdatePlayerMovement()
{
}
```

---

## 15. 素材の扱い

外部素材を使用する場合は，必ず利用規約を確認してください．

使用した素材は `CREDITS.md` に記録します．

記録する内容：

- 素材名
- 作者名
- 配布元URL
- ライセンス
- 使用箇所

権利が不明な画像，音楽，フォント，3Dモデルなどは使用しないでください．  
コンテストやUnityroomに投稿できなくなる可能性があります．

---

## 16. Discordで共有すること

作業時には，必要に応じてDiscord,notionで以下を共有してください．

- 編集するScene
- 大きな仕様変更
- 詰まっている問題
- バグを見つけた場所
- Pull Requestを出したこと

特にSceneを編集する場合は，競合防止のため事前に共有してください．

---

## 17. 禁止事項

以下は避けてください．

- `main` に直接Pushする
- `Library`，`Temp`，`Logs` などをGitに入れる
- `.meta` ファイルを削除する
- 他人が編集中のSceneを勝手に編集する
- 権利不明な素材を入れる
- コミットメッセージを空欄や適当な内容にする
- 相談なしに大きな仕様変更を行う

---

## 18. 困ったとき

以下のような場合は，作業を進める前にDiscordで相談してください．

- GitHub Desktopで大量の変更が出た
- `Library` や `Temp` が変更一覧に出ている
- Unityでエラーが大量に出た
- SceneやPrefabで競合が起きた
- Pull / Push / Merge でエラーが出た
- どのブランチで作業すればいいか分からない
- `.meta` ファイルを消してしまったかもしれない

無理に進めると復旧が難しくなる場合があるため，不安な場合は一度止めて確認してください．
