# 設置トラップへの自動アウトライン付与プラン

## 目的

設置済みトラップが背景（床・壁）に同化して見つけられない問題を、**輪郭線による形の分離**で解決する。

前提として、原因は光沢ではなく**明度・色相が背景と同じ帯に入っていること**と判明している
（実機スクリーンショットで、濃いグレーのトラップだけが同じ床の上ではっきり読めていた）。
アウトラインは背景の明度に関わらず形の境界を保証するため、明るい床・暗い壁際の両方に効く。

**新しいトラップを追加しても Prefab 側の設定なしに自動で線が付くこと**を要件とする。

## 決定事項（ユーザー確認済み）

| 項目 | 決定 |
|---|---|
| 実現方式 | **法線押し出し（Inverted Hull）** — 背面描画で外側に縁取り |
| 表示条件 | **常時表示 ＋ 遮蔽時は色を変える** |
| 遮蔽時の見せ方 | **輪郭だけ別色**（シルエット塗りつぶしはしない） |
| 色 | **`TrapInstance.TrapCategory` で色分け**（Finish / Move） |
| 対象範囲 | **設置済みトラップ ＋ 設置プレビュー（ゴースト）**。落下拾得アイテムは対象外<br>※ゴーストは当初対象外だったが、実装後に追加要望を受けて対応（下記「設置プレビューへの適用」参照） |
| 線の太さ | **ワールド固定**（メートル指定。遠いトラップほど細く見える） |
| 対応品質 | **PC のみ**（Mobile_Renderer への展開は後回し） |
| 色の具体値 | 任せる。設定 SO で後から調整できるようにする |

## 現状のアーキテクチャ（調査結果）

- **設置時にレイヤーが `Trap`(7) へ一括変更される**
  `TrapPlacementController.cs:801-807` が `SetLayerRecursively(trapObject, trapLayer, sensorLayer)` を実行。
  `_placedTrapLayerName = "Trap"`、`_sensorLayerName = "TrapSensor"`（センサーは除外）。
- **レイヤー `Trap`(7) は実質「設置済みトラップ専用」**
  全 `.unity` を grep した結果、シーンに `m_Layer: 7` の静的オブジェクトは**存在しない**。
  → Render Objects のレイヤーマスクだけで対象を完全に絞れる。
- **`PlacedTrap`(9) レイヤーは未使用**。紛らわしいが使わない。
- **ゴーストプレビューはレイヤーを書き換えない** → `Default`(0) のまま。自動的に対象外になる。
- **トラップ Prefab のルートには必ず `TrapInstance` が付く** → 色の流し込みの起点にできる。
- **レンダラは2系統**：`PC_Renderer`（SSAO + Decal）/ `Mobile_Renderer`（Decal のみ）。
  Quality に PC / Mobile の2レベルがあり、それぞれ別の RP アセットを参照する。
  本プランでは **PC_Renderer にのみ**追加する。
- **既存のカテゴリ色**：`TrapCategoryVisualSettings.cs` に Finish=`(1, 0.1, 0.1)` / Move=`(0.1, 0.35, 1)`。
  ドロップ品の発光色に使われている。アウトラインの初期値もこれに揃える。
- **参考実装**：`Shaders/RimLit.shader`（URP 手書きシェーダーの書式）、
  `Feedback/RimLightApplier.cs`（MaterialPropertyBlock を read-modify-write する既存の作法）。
- **回収ハイライト**は `TrapInstance.SetPickupHighlighted` が `sharedMaterials` を丸ごと差し替える方式。
  アウトラインは**別パスの上書きマテリアル**で描くため、この差し替えの影響を受けない。

## 対象ファイル

| 種別 | ファイル | 内容 |
|---|---|---|
| 新規 | `Assets/_Project/Shaders/TrapOutline.shader` | 法線押し出しの2パス（通常／遮蔽） |
| 新規 | `Assets/_Project/Materials/Trap/M_TrapOutline.mat` | 上記シェーダーのマテリアル（Renderer Feature の Override Material） |
| 新規 | `Assets/_Project/Scripts/Trap/TrapOutlineSettings.cs` | 色・太さの設定 SO |
| 新規 | `Assets/Resources/TrapOutlineSettings.asset` | 上記の実体（単一情報源） |
| 新規 | `Assets/_Project/Scripts/Trap/TrapOutlineApplier.cs` | MPB でカテゴリ色・太さを Renderer へ流し込む static |
| 新規 | `Assets/_Project/Scripts/Trap/TrapOutlineExcluded.cs` | 個別 Renderer を線から除外するマーカー |
| 変更 | `Assets/_Project/Scripts/Trap/TrapInstance.cs` | `Start()` から `TrapOutlineApplier.Apply` を呼ぶ |
| 変更（Unity上） | `Assets/Settings/PC_Renderer.asset` | Render Objects を2つ追加 |

## 設計

### 1. シェーダー `TrapOutline.shader`

パスを3つ持ち、Renderer Feature 側の **Pass Index** で使い分ける。

```
Pass 0 "BodyStencilMask"  Cull Back,  ZWrite Off, ZTest Always,  ColorMask 0, Stencil Ref16 Replace
Pass 1 "OutlineVisible"   Cull Front, ZWrite Off, ZTest LEqual
Pass 2 "OutlineOccluded"  Cull Front, ZWrite Off, ZTest Greater, Stencil Ref16 NotEqual
```

**Pass 0 のステンシルマスクは実装中に必要と判明して追加したもの。**
当初は2パス構成で設計していたが、実際に描画したところ遮蔽用パスが
トラップを単色でベタ塗りしてしまった。膨張ハルの裏面はトラップ本体より奥にあるため、
`ZTest Greater` がシルエット全体で通過してしまうのが原因。
先に本体の画面領域をステンシルへ記録し、遮蔽用パスをその外側だけに限定することで
「輪郭だけが壁の裏から透けて見える」状態にした。
ステンシルは他機能と衝突しないよう **bit4（値 16）のみ**を読み書きする。

頂点処理は共通。**ワールド空間で**押し出すことで、トラップごとの Transform スケールに
線の太さが影響されないようにする（スケールの異なるトラップ間で太さが揃う）。

```hlsl
float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
float3 normalWS   = normalize(TransformObjectToWorldNormal(input.normalOS));
positionWS += normalWS * _OutlineWidth;   // _OutlineWidth はメートル
output.positionHCS = TransformWorldToHClip(positionWS);
```

フラグメントは `_OutlineColor` をそのまま返すだけ。Pass 0 / Pass 1 で参照する色プロパティを分ける
（`_OutlineColor` / `_OutlineColorOccluded`）。

プロパティ（すべて `CBUFFER_START(UnityPerMaterial)` 内に置き、MPB で上書き可能にする）：

| プロパティ | 用途 |
|---|---|
| `_OutlineColor` | 通常時の色。MPB でカテゴリ色を流し込む |
| `_OutlineColorOccluded` | 遮蔽時の色。同上 |
| `_OutlineWidth` | 太さ（メートル）。**0 にすると線が消える** → 除外に使う |

### 2. Renderer Feature 構成（`PC_Renderer` に3つ追加）

すべて Event = AfterRenderingOpaques / Layer Mask = **Trap** / Queue = Opaque /
Override Material = `M_TrapOutline`。

| 順番 | 名前 | Pass Index |
|---|---|---|
| 1 | `TrapOutline_Mask` | 0 |
| 2 | `TrapOutline_Visible` | 1 |
| 3 | `TrapOutline_Occluded` | 2 |

**この順番は必須。** Mask が記録したステンシルを Occluded が参照するため、
リストの並びを入れ替えると遮蔽時の輪郭がベタ塗りに戻る。

- **Queue を Opaque に限定**することで、トラップに含まれる半透明のビーム・エフェクト系
  （クロスボウのビームなど）が自動的に対象外になる。
- **Depth と Stencil のオーバーライドは両方 OFF にする。** RenderObjects 側の設定を有効にすると
  マテリアルの `ZTest` / `Stencil` を上書きしてしまい、通常／遮蔽の描き分けが壊れる。
  深度・ステンシルの状態はシェーダーのパスに書いた値に任せる。

### 3. カテゴリ色の流し込み

Render Objects は**レイヤー単位で1つの上書きマテリアル**を適用する仕組みのため、
マテリアルだけではトラップごとに色を変えられない。
`MaterialPropertyBlock` は Renderer 単位で、上書きマテリアルで描かれる場合にも適用されるので、
これを使って色を注入する。

```
TrapInstance.Start()
  └─ TrapOutlineApplier.Apply(gameObject)
       ├─ TrapOutlineSettings.Resolve()（Resources から単一アセットを取得）
       ├─ TrapInstance.Category から Finish / Move の色を選択
       └─ 子 Renderer 全部に MPB を read-modify-write で設定
            _OutlineColor / _OutlineColorOccluded / _OutlineWidth
```

- `TrapInstance` は全トラップ Prefab のルートに必ず付くため、
  **新トラップは Category を設定するだけで自動的に色が付く**（要件を満たす）。
- MPB は `GetPropertyBlock` してから書き戻す。`RimLightApplier` が同じ Renderer に
  リムライト用の値を書いているため、読まずに `SetPropertyBlock` すると消してしまう。
- 設置前（インベントリ内・ゴースト）のインスタンスにも MPB は入るが、
  **Renderer Feature がレイヤー `Trap` で絞るため描画されない**。実害なし。

### 4. 設定 SO `TrapOutlineSettings`（`Assets/Resources/` 直下）

`EnemyAfterimageSettings` / `ComboDamageTable` と同じ「Resources 直下の単一アセット」方式。

| フィールド | 初期値 | 備考 |
|---|---|---|
| `_enabled` | true | オフで線を出さない（比較用） |
| `_width` | 0.07 | メートル。トラップの実寸から見て要調整 |
| `_finishColor` | (1, 0.1, 0.1) | `TrapCategoryVisualSettings` に合わせる |
| `_moveColor` | (0.1, 0.35, 1) | 同上 |
| `_fallbackColor` | white | Category 未設定時 |
| `_occludedTint` | (1, 1, 1, 0.5) | 遮蔽時の色を作る係数。カテゴリ色へ乗算する |

遮蔽色をカテゴリ色からの係数で作るのは、ノブを1つに保つため。
カテゴリごとに独立指定したくなった場合は後から分割できる（未決項目に記載）。

### 5. 個別 Renderer の除外

`_OutlineWidth` に 0 を入れると線が消えることを利用し、
`TrapOutlineExcluded` を付けた GameObject 以下は幅 0 を書き込む。
既存の `TrapPreviewExcluded` と同じ「付けるだけで効く」マーカー方式。

`ParticleSystemRenderer` は無条件で除外する（板ポリのため輪郭の概念がない）。

## 設置プレビュー（ゴースト）への適用

当初は対象外としていたが、実装後に「プレビューにも枠を付けたい」との要望を受けて追加した。

### 仕様
- **設置可** … 分類色（Finish／Move）で縁取る。壁の裏も貫通して見える（設置済みと同じ）
- **設置不可** … **輪郭線を出さない**

設置不可で線を消すのは、分類色の Finish（赤）と「設置不可」の赤が同色になり、
輪郭だけでは可否を判別できなくなるため。線を消すことで
**「線の有無＝置けるか」「線の色＝分類」**と役割が分離する。
設置不可であること自体はゴースト本体の赤 Tint が従来どおり伝える。

### 設置済みトラップとの実装差分
| 項目 | 設置済み | ゴースト |
|---|---|---|
| レイヤー | `Trap`(7) | **`TrapPreview`(11)**（本対応で新規追加） |
| Render Objects のキュー | Opaque | **Transparent**（ゴーストは半透明のため） |
| 色の決定 | `TrapInstance.Category` | 同左。ただし設置不可なら非表示 |
| 呼び出し | `TrapInstance.Start` | `TrapGhostPreview.Create` と `SetPlacementValid` |

レイヤーとキューの両方が分かれているため、**片方の設定を変えてももう片方には影響しない。**

### ゴースト対応で判明した制約
ゴーストは `ZWrite Off` で深度を書かないため、当初の
「Pass 1 は深度だけで内側が除かれる」という前提が成立せず、シルエットが塗りつぶされた。
**Pass 1 にも Pass 0 のステンシルマスクを参照させる**ことで解決した
（設置済みトラップ側は深度でも除かれるため挙動は変わらない）。

非表示は `TrapOutlineApplier.Hide()` が線の太さ 0 を流し込むことで実現する。
Renderer Feature の ON/OFF ではゴーストだけを個別に制御できないため。

## 最大のリスク：ハードエッジでの線の途切れ

**法線押し出し方式の既知の弱点であり、本プランで最も検証が必要な箇所。**

トラップは箱型・板型のメッシュが多く、そうしたメッシュは辺で法線が分割されている
（ハードエッジ）ことが多い。頂点を法線方向へ押し出すと、角で面同士が繋がらず
**輪郭が分断されて見える**。

対処は段階的に行う。上から順に試し、必要なところで止める。

1. **まず素の法線押し出しで実装し、実機で確認する。**
   幅が小さければ（0.01〜0.02m）気づかない程度に収まる可能性がある。
   トラップは 1m 前後の小さい物体なので、破綻が目立たない公算はある。

2. **破綻したら「重心からの方向」に切り替える。**
   法線ではなく `normalize(positionOS - メッシュ中心)` へ押し出す。
   箱型・板型では連続した外形が得られ、**メッシュの前処理が不要**。
   細長い形状では歪むが、トラップの形状構成なら実用範囲と見込まれる。
   シェーダーに切替キーワードを1つ持たせれば、マテリアル側で選べる。

3. **それでも駄目なら平滑化法線をベイクする。**
   エディタ拡張で、隣接面の法線を平均した値を UV3 に焼き込み、押し出しに使う。
   最も確実だが、メッシュの前処理パイプラインが増える（`AssetPostprocessor` か手動メニュー）。

4. **最終手段としてエッジ検出方式へ切り替える。**
   方式そのものの変更になるため、その時点で再度プランを引き直す。

**1 と 2 は同じシェーダー内のキーワード切替で両対応できる**ので、
最初から両方入れておき、マテリアルのチェックボックスで比較できるようにする。

## 実装ステップ

1. `TrapOutline.shader` を作成（2パス、押し出し方式のキーワード切替つき）。
2. `M_TrapOutline.mat` を作成。
3. `TrapOutlineSettings.cs` と `TrapOutlineExcluded.cs` を作成。
4. `TrapOutlineApplier.cs` を作成（`RimLightApplier` の read-modify-write に倣う）。
5. `TrapInstance.Start()` にフックを追加。
6. コンパイル確認（`read_console` でエラーなし）。
7. `Assets/Resources/TrapOutlineSettings.asset` を生成し、初期値を設定。
8. `PC_Renderer` に Render Objects を2つ追加（Unity の Inspector 上で設定）。
9. 実機（Play モード）で確認 → **リスク項の 1 か 2 かを判定**。
10. 幅・色をプレイ画面を見ながら SO で調整。

## 検証項目（プレイモード）

- [ ] トラップを設置すると輪郭線が出る。
- [ ] **床・壁・敵・プレイヤーには線が出ない**（レイヤー分離の確認）。
- [ ] Finish と Move で線の色が違う。
- [ ] 柱や壁の裏に入ったトラップの輪郭が、**別色で貫通して見える**。
- [ ] 手持ちのゴーストプレビューに線が出ない。
- [ ] 落下中の拾得アイテム（`TrapDropPickup`）に線が出ない。
- [ ] クロスボウのビーム・センサーエリアに線が出ない（Queue=Opaque とセンサーレイヤー除外の確認）。
- [ ] 回収ハイライト（プレイヤー接近時のマテリアル差し替え）中も線が消えない。
- [ ] リムライトが消えていない（MPB の read-modify-write が効いている）。
- [ ] **角で線が途切れていないか**（リスク項の判定）。
- [ ] トラップを多数設置しても画面が線だらけで破綻しない。
- [ ] Quality を Mobile に切り替えると線が出ない（PC のみ対応の確認）。

## 未決・調整項目（実装後にプレイ感で決める）

- `_width` の最終値（0.02m は仮）。
- Finish / Move の最終色。既存のドロップ発光色に揃えたが、
  **背景がマゼンタなので Finish の赤は分離が弱い可能性がある**。実機で要確認。
- 遮蔽時の色を `_occludedTint` の係数で足りるか、カテゴリごとに独立指定にするか。
- 押し出し方式（法線／重心）のどちらを既定にするか。
- 設置ディレイ中（`TrapArmingState`）に線の見た目を変えるか（本プランの対象外、要望次第）。
- `Mobile_Renderer` への展開。
