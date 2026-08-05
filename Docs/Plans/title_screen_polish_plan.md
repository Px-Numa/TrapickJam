# タイトル画面の演出強化 実装プラン

## 目的

`TitleScene` を「素材を置いただけ」の状態から、視認性と完成度を上げた画面にする。
提示した案のうち、ユーザーが採用を決めた **1・2・5・6・7（ロゴのみ）・11** を実装する。

| # | 項目 | 実装区分 |
|---|---|---|
| 1 | 背景に暗幕を重ねる | 新規（2と統合） |
| 2 | ビネット（周辺減光） | 新規（1と統合） |
| 5 | UI の時間差登場（スタッガー） | 新規＋既存改修 |
| 6 | シーン開始時のフェードイン | **実装不要**（既存機能。確認と数値調整のみ） |
| 7 | マウス追従パララックス（**ロゴのみ**。背景には適用しない） | 新規 |
| 11 | クレジット表記 | 新規 |

## 現状

### TitleScene の Canvas 構成（描画は上から順、後のものほど手前）

| index | オブジェクト | 備考 |
|---|---|---|
| 0 | `BackgroundVideo` | RawImage + AspectRatioFitter。RenderTexture に動画を描画 |
| 1 | `ButtonAudioSource` | 描画なし |
| 2 | `BackgroundPanel` | 非アクティブ（旧背景。削除せず保持） |
| 3 | `TitleLogo` | Image + `TitleLogoAnimation` + `TitleLogoEffect` |
| 4 | `StartButton` | Image + `UIButtonBase` 他 + `UIButtonIdleHop` |

Canvas は **Screen Space - Overlay**、CanvasScaler は Scale With Screen Size / 1920x1080 / Match 0.5。

### 利用できる既存資産

- **DOTween**：UI 全体で使用中。
- **UI シェーダの前例**：`UIHeartFlash.shader` / `UIAlphaOutline.shader` / `UILogoEffect.shader`。いずれも UI/Default 互換の骨格。
- **フェード機構**：`SceneController`（TitleScene に配置済み）が `Start` で `InitialFadeIn()` を呼び、`SceneFader.prefab` を生成してフェードインする。
- **入力**：`activeInputHandler = 2`（Both）だが、既存コードは一貫して新 Input System の `Mouse.current` を使用。

---

## 設計

### 1 + 2. 暗幕とビネットの統合

暗幕（全体を均一に暗くする）とビネット（周辺だけ暗くする）は、**1枚の Image と 1本のシェーダで両方を賄う**。
Image を2枚重ねるとドローコールと調整箇所が増えるため統合する。

#### 新規ファイル

- `Assets/_Project/Shaders/UIVignette.shader`（`TrapCollector/UIVignette`）
- `Assets/_Project/Materials/UI/M_TitleVignette.mat`

#### シェーダ仕様

UV 中心からの距離に応じて黒のアルファを補間する。テクスチャは不要（素材の用意が要らない）。

| プロパティ | 既定値 | 内容 |
|---|---|---|
| `_OverlayColor` | (0,0,0,1) | 覆う色。黒以外にすれば色被せも可能 |
| `_CenterAlpha` | 0.25 | 画面中央の暗さ＝暗幕の濃さ |
| `_EdgeAlpha` | 0.75 | 画面四隅の暗さ＝ビネットの濃さ |
| `_Radius` | 0.55 | ここから外側で暗くなり始める距離（UV比） |
| `_Softness` | 0.45 | 減光の柔らかさ |

- 画面の形に沿わせるため、縦横比（アスペクト比）の補正は行わない。横長の画面では減光の形も横長の楕円になる。
- `UNITY_UI_CLIP_RECT` / ステンシル対応は既存 UI シェーダと同じ骨格を踏襲する。

#### シーンへの配置

- Canvas 直下に `BackgroundOverlay`（Image）を新規作成し、**sibling index 1**（`BackgroundVideo` の直後、`TitleLogo` より前）へ挿入する。
- RectTransform は全画面ストレッチ（anchorMin (0,0) / anchorMax (1,1) / offset 0）。
- `raycastTarget = false`（ボタンのクリックを妨げないため）。

---

### 5. UI の時間差登場（スタッガー）

現在 `TitleLogo` だけが `TitleLogoAnimation` によって登場アニメを持ち、`StartButton` とクレジットには無い。
3要素を順に登場させるため、**登場処理を汎用モジュールとして切り出す**。

#### 方針（要判断：案A / 案B）

**案A（推奨）：登場処理を汎用モジュール化する**

- 新規 `Assets/_Project/Scripts/UI/UIAppearAnimation.cs`
  - フェードイン（CanvasGroup）＋スケール収束＋位置オフセットを、`_appearDelay` 付きで実行する汎用モジュール。
  - ロゴ・ボタン・クレジットのすべてに同じものを付け、遅延値だけ変える。
- 既存 `TitleLogoAnimation.cs` から登場処理を削除し、**浮遊と呼吸のみ**に責務を絞る。
  - 登場完了後に浮遊を開始していたため、`UIAppearAnimation` から開始通知を受けるか、`_idleStartDelay` を持たせて自走させる。
- 利点：責務が分離され、他シーンでも再利用できる。CLAUDE.md の「責務ごとに分ける」に沿う。
- 欠点：コミット済みの `TitleLogoAnimation.cs` に変更が入る。

**案B：既存を触らず個別対応する**

- `TitleLogoAnimation.cs` に `_appearDelay` を1つ追加するのみ。
- ボタンとクレジット用に別途 `UIAppearAnimation.cs` を作る。
- 利点：既存の変更が最小。
- 欠点：登場処理の実装が2箇所に重複する。

#### 登場タイミング（暫定値）

フェードイン（既定 1.0 秒）の完了後に登場が始まるよう遅延を設定する。

| 要素 | `_appearDelay` |
|---|---|
| `TitleLogo` | 1.0 秒 |
| `StartButton` | 1.25 秒 |
| クレジット | 1.5 秒 |

- ボタンは登場完了後に `UIButtonIdleHop` のホップへ移行する。登場中はホップを止めたいので、`UIAppearAnimation` の完了時に `SetHopEnabled(true)` を呼ぶ（`UIButtonIdleHop` には実装済み）。初期状態を停止にするための小さな追加が必要。

---

### 6. シーン開始時のフェードイン

**新規実装は不要。**

`TitleScene` の `SceneController` は `_faderPrefab = SceneFader`（`DefaultFadeDuration = 1.0`）を参照済みで、`Start` で `InitialFadeIn()` が走る。すでに 1 秒のフェードインが機能している。

#### やること

- Play して実際にフェードインしているかを目視確認する。
- していない場合の確認箇所：
  - `SceneFader` の Canvas の `sortingOrder` がタイトル Canvas より大きいか（黒板が手前に来ているか）。
  - `SceneController` の `_sceneDefinitions` に `TitleScene` が登録されているか（BGM 再生に影響。フェード自体は未登録でも動く）。
- 5 の登場タイミングと重ならないよう、必要なら `SceneFader.prefab` の `DefaultFadeDuration` を調整する。**このプレハブは全シーン共通なので、変更すると他シーンにも波及する点に注意。**

---

### 7. マウス追従パララックス（ロゴのみ）

#### 衝突の回避（重要）

`TitleLogoAnimation` は `DOAnchorPosY` で `TitleLogo` の `anchoredPosition` を制御している。
同じ RectTransform にパララックスで位置を書き込むと、**トゥイーンと毎フレームの上書きが競合して破綻する**。

対策として、**ロゴを空の親でラップし、親にパララックスを適用する**。

```
Canvas
└─ TitleLogoParallax   ← 新規。RectTransform のみ。パララックスで動かす
   └─ TitleLogo        ← 既存。浮遊・呼吸・シェーダ演出はそのまま
```

- 親を挟んでも `TitleLogo` 自身の anchoredPosition は変わらないため、`TitleLogoAnimation` が `Awake` で記録する基準位置に影響しない。
- 親の RectTransform は `TitleLogo` と同じアンカー・サイズに設定する。

#### 新規ファイル

- `Assets/_Project/Scripts/UI/UIMouseParallax.cs`

| SerializeField | 既定値 | 内容 |
|---|---|---|
| `_maxOffset` | (12, 8) | 画面端まで動かしたときの最大移動量（px） |
| `_smoothing` | 8 | 追従の滑らかさ。大きいほど速く追いつく |
| `_invert` | true | カーソルと逆方向へ動かすか（逆のほうが奥行きが出る） |

#### 実装方針

- `Mouse.current`（新 Input System）で座標を取得する。既存コードの流儀に合わせる。
- `Mouse.current` が `null`（マウス未接続）でも例外を出さないこと。
- 画面サイズで正規化して -1〜1 に変換し、`_maxOffset` を掛けた位置へ `Vector2.Lerp` で滑らかに寄せる。
- `Update` 内では `GetComponent` を呼ばず、`Awake` でキャッシュする。
- **背景（`BackgroundVideo`）には適用しない**（ユーザー指定）。

---

### 11. クレジット表記

#### 新規オブジェクト

- Canvas 直下に `CreditLabel`（TextMeshProUGUI）を追加。sibling index は最後（最前面）。

| 項目 | 値 |
|---|---|
| テキスト | `@2026.8.8.東京ゲームダンジョン13` |
| フォント | `DotGothic16-Regular SDF`（ボタンと統一） |
| フォントサイズ | 24 |
| 色 | 白 / アルファ 0.7 |
| 配置 | **要判断**：画面下部中央 または 右下 |
| `raycastTarget` | false |

- ロゴとボタンが左寄せの構図なので、右下に置くと画面の重心が取れる。下部中央だと「公式感」が出る。
- 5 のスタッガーで最後に登場させる。

---

## 実装順序

1. `UIVignette.shader` + `M_TitleVignette.mat` + `BackgroundOverlay` 配置（1・2）
2. `CreditLabel` 配置（11）
3. `UIMouseParallax.cs` + `TitleLogoParallax` ラッパー作成（7）
4. `UIAppearAnimation.cs` 作成と各要素への適用（5）※方針決定後
5. フェードインの動作確認とタイミング調整（6）

1〜3 は互いに独立しているため、途中で止めても破綻しない。
4 は 11 のオブジェクトが存在している必要があるため、11 の後に行う。

## 検証方法

- Play して以下を確認する。
  - フェードイン → ロゴ → ボタン → クレジット の順に現れるか。
  - 暗幕とビネットで背景動画の HUD が十分に沈み、ロゴとボタンが読みやすくなっているか。
  - カーソルを画面端へ動かしたとき、ロゴだけが緩やかに追従し、背景が動かないか。
  - ロゴの浮遊・呼吸・シャイン・グロー、ボタンのホップが従来どおり動くか（パララックスとの競合がないか）。
  - ボタンのホバー・クリックが効くか（オーバーレイが `raycastTarget = false` になっているか）。
- `read_console` でエラー・警告が出ていないことを確認する。

## 未決事項（ユーザー判断が必要）

| # | 項目 | 選択肢 |
|---|---|---|
| A | 5 の実装方式 | 案A（汎用モジュール化・推奨） / 案B（既存を触らない） |
| B | クレジットの配置 | 画面下部中央 / 右下 |
| C | 暗幕とビネットの濃さ | `_CenterAlpha` 0.25 / `_EdgeAlpha` 0.75 を基準に、実際に見てから調整 |
| D | 登場タイミング | 1.0 / 1.25 / 1.5 秒を基準に、フェード完了との兼ね合いで調整 |

## 補足：本プランに含まれないが効果の大きい課題

背景動画がゲームプレイの録画そのままで、**体力ハート・スコア・ミニマップ・インベントリ・操作説明テキストが写り込んでいる**。
1・2 の暗幕とビネットで緩和はできるが、根本的には HUD を非表示にして録画し直した映像への差し替えが最も効果が大きい。
差し替えは `Assets/_Project/Videos/Title/TitleBackground.mp4` を同じパスに上書きするだけで、参照は切れない。
