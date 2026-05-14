# トラピック・ジャム / Trapick Jam（仮）
**編集テスト**
**編集テスト(進藤)**

トラピック・ジャム（仮） は，罠を集め，配置し，組み合わせながら敵やステージを攻略することを目指すUnity製ゲームプロジェクトです．

このリポジトリは，チーム開発用のリポジトリです．  
開発ルールや命名規則，Pull Requestの運用については [CONTRIBUTING.md](./CONTRIBUTING.md) を確認してください．

---

## 1. プロジェクト概要

### タイトル

トラピック・ジャム / Trapick Jam（仮）

### ジャンル

3D見下ろし型アクション / パズル

### コンセプト

プレイヤーは直接戦闘ではなく，罠を集め，組み合わせ，敵の行動やステージ構造を利用して攻略します．  
単純な攻撃ではなく，「どう誘導するか」「どの罠を組み合わせるか」「どの順番で仕掛けるか」を考えることを面白さの中心にします．

---

## 2. 開発環境

このプロジェクトでは，以下の環境を使用します．

| 項目 | 内容 |
|---|---|
| Engine | Unity |
| Version | 6000.3.6f1 |
| Version Control | Git / GitHub |
| Git Client | GitHub Desktop |
| Large File Management | Git LFS |

Unityのバージョンはメンバー全員で統一してください．  
異なるUnityバージョンで開くと，ProjectSettingsやPackageの差分が発生する場合があります．

---

## 3. 初回セットアップ

初めて開発に参加する場合は，以下の手順でセットアップしてください．

### 1. リポジトリをCloneする

GitHub Desktopを開き，以下からCloneしてください．

```text
File > Clone repository
```

Clone先は，OneDriveやGoogle Driveなどの同期フォルダを避けることを推奨します．

例：

```text
C:\UnityProjects\TrapCollector
```

---

### 2. Git LFSを有効化する

画像，音声，3Dモデルなどの大きなファイルを扱うため，Git LFSを使用します．

初回のみ，リポジトリのフォルダで以下を実行してください．

```bash
git lfs install
```

Git LFSが入っていない場合，画像や音声などが正しく取得できない可能性があります．

---

### 3. Unity Hubで開く

Unity Hubを開き，以下の手順でプロジェクトを追加します．

```text
Add > Add project from disk
```

Cloneした `TrapCollector` フォルダを選択し，指定されたUnityバージョンで開いてください．

初回起動時は `Library` フォルダの生成に時間がかかる場合があります．

---

## 4. フォルダ構成

基本的なフォルダ構成は以下の通りです．

```text
TrapCollector/
├─ Assets/
├─ Packages/
├─ ProjectSettings/
├─ README.md
├─ CONTRIBUTING.md
├─ CREDITS.md
├─ .gitignore
└─ .gitattributes
```

`Assets` 内は，基本的に以下のように整理します．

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

---

## 5. Gitで管理するもの

以下はGitで管理します．

```text
Assets/
Packages/
ProjectSettings/
README.md
CONTRIBUTING.md
CREDITS.md
.gitignore
.gitattributes
```

---

## 6. Gitで管理しないもの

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

## 7. 開発ルール

開発ルールは [CONTRIBUTING.md](./CONTRIBUTING.md) にまとめています．

主な内容は以下です．

- ブランチ運用
- コミットメッセージ
- Pull Requestの出し方
- C#の命名規則
- Unity上の命名規則
- Scene編集時の注意
- 素材利用時の注意

作業前に必ず一度確認してください．

---

## 8. 公開予定

現時点では，以下の公開・応募を検討しています．

- Unityroomへの投稿
- ゲームコンテストへの応募
- 就職活動用ポートフォリオとしての活用

GitHubリポジトリ自体は，チーム開発用としてPrivate運用を基本とします．  
公開範囲については，チーム内で相談した上で決定します．

---

## 9. ライセンス

このリポジトリ内のソースコード，画像，音声，3Dモデル，その他すべての素材について，チームメンバー以外による無断使用，複製，改変，再配布を禁止します．

ライセンスを付与する場合や，ソースコードを公開する場合は，チーム内で合意した上で別途決定します．

---

## 10. 困ったとき

以下のような場合は，作業を進める前にDiscordで相談してください．

- GitHub Desktopで大量の変更が出た
- `Library` や `Temp` が変更一覧に出ている
- Unityでエラーが大量に出た
- SceneやPrefabで競合が起きた
- Pull / Push / Merge でエラーが出た
- どのブランチで作業すればいいか分からない
- `.meta` ファイルを消してしまったかもしれない

不安な場合は，無理に進めず一度止めて確認してください．
