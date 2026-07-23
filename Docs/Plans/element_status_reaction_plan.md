# 属性状態・属性反応システム 実装プラン

## 目的
既存の「弱点倍率だけの属性システム」を拡張し、次の3層を追加する。

1. **油(Oil)属性の新設** と OilArrowTrap への付与。
2. **属性状態** … 属性攻撃を受けた敵が短時間その属性状態になり、体に色付きの膜が点滅する。
3. **属性反応** … ある属性状態のときに特定属性の攻撃を受けると反応が発生する。第1弾として
   **「炎上」**（油状態＋炎攻撃）を実装。反応効果は今後増やせる拡張構造にする。

将来の反応追加が「ScriptableObject をテーブルに1行足すだけ」で済む、データ駆動・拡張優先の構造にする。

---

## ユーザー確認済みの決定事項
| # | 論点 | 決定 |
|---|---|---|
| 1 | 属性・反応データの持ち方 | **反応テーブル SO を新設**（`ElementDefinition` に状態色・状態時間を追加＋反応は個別 SO） |
| 2 | 炎上発生後の属性状態 | **炎状態に遷移** |
| 3 | 点滅フィルターの実現方式 | **膜を重ねる方式**（半透明の色付きシェルを敵に重ねて点滅） |
| 4 | 炎エフェクトの系統 | **Cartoon/Toony 系**（EpicToonFX） |
| 5 | 炎上 DoT の刻み | **1秒ごとに20を計5回**（離散、合計100） |
| 6 | 炎上ダメージの弱点倍率 | **固定ダメージ**（弱点倍率を無視） |
| 7 | 炎上中の炎状態(赤点滅)の長さ | **燃焼と同じ5秒間** |

---

## 現状のアーキテクチャ（読み込み結果）
- `ElementDefinition`（`Assets/_Project/Scripts/Element/ElementDefinition.cs`）は `_elementName` のみを持つ SO。
  既存アセットは `Fire.asset` / `Water.asset`（`Assets/_Project/ScriptableObjects/Elements/`）。
- `ElementComponent`（同 `Element/`）は罠の GameObject に付き、`ElementDefinition` を1つ保持。
- 罠（`ArrowTrap.cs` 等）は発動時に `enemy.TakeDamage(_damage, _elementComponent?.Element)` を呼ぶ。
- `EnemyController.TakeDamage(int amount, ElementDefinition element = null)`（`EnemyController.cs:257`）は
  現状 `element` を `IsWeakTo()` の弱点倍率にしか使っていない。**属性を渡す唯一のチョークポイント**。
- **OilArrowTrap.prefab の `ElementComponent` は現在 `Fire.asset` を誤参照している**（guid `d7cb932e…`）。
- 敵の見た目は `slime(blue).fbx`（Animator 付き）→ 実体は **SkinnedMeshRenderer**（アニメで変形する）。
- 既存の色演出:
  - `EnemyVFX`（`Scripts/Enemy/EnemyVFX.cs`）… 被弾時に `MaterialPropertyBlock` で `_BaseColor`/`_EmissionColor`
    を白フラッシュ。**敵の自マテリアルを書き換える方式**。
  - `RimLightApplier`（`Scripts/Feedback/RimLightApplier.cs`）… `MaterialPropertyBlock` でリム色を適用。
  - → 今回は決定3により、これらとは**別レイヤー（膜）**で行うため、被弾フラッシュと競合しない。
- EpicToonFX 候補（決定4）:
  - 継続の燃焼オーラ: `Assets/Epic Toon FX/Prefabs/Environment/Fire/Cartoon/Tall/ToonTallFireRed.prefab`
  - 発動瞬間の大炎: `Assets/Epic Toon FX/Prefabs/Combat/Explosions/RoundExplosion/ExplosionRoundFire.prefab`
  - （どちらも SerializeField 参照にして差し替え可能にする。サイズは大きめ既定＋後日ユーザー調整）

---

## 対象ファイル

### スクリプト（新規）
| ファイル | 役割 |
|---|---|
| `Scripts/Element/ReactionDefinition.cs` | 反応の**抽象基底 SO**。`Execute(EnemyController target)` を持つ。将来の反応はこれを継承 |
| `Scripts/Element/IgniteReactionDefinition.cs` | 「炎上」反応の具象 SO。70バースト＋20×5秒 DoT＋炎VFX＋炎状態遷移を実装 |
| `Scripts/Element/ElementReactionTable.cs` | `(状態属性, 新規属性)→ReactionDefinition` のルール一覧を持つ SO |
| `Scripts/Enemy/EnemyElementStatus.cs` | 敵の**現在の属性状態と残り時間**を保持し、被弾時の「反応 or 上書き」判定とタイマー管理を行う MonoBehaviour |
| `Scripts/Enemy/EnemyElementStatusOverlay.cs` | 決定3の「膜」。SkinnedMeshRenderer を複製し半透明シェルを点滅させる MonoBehaviour |
| `Scripts/Enemy/EnemyBurningEffect.cs` | 炎上の実行体。実行時に敵へ付与し、DoT コルーチンと炎VFXの生成・破棄を担当 |

### スクリプト（変更）
| ファイル | 変更内容 |
|---|---|
| `Scripts/Element/ElementDefinition.cs` | `_statusColor`（膜の色）、`_statusDuration`（状態の既定持続秒）を追加 |
| `Scripts/Enemy/EnemyController.cs` | `TakeDamage` に属性状態適用フックを追加。反応の固定ダメージ用に弱点を無視する経路を確保。`EnemyElementStatus` をキャッシュ |

### アセット（新規）
| ファイル | 内容 |
|---|---|
| `ScriptableObjects/Elements/Oil.asset` | 油属性（`_elementName=Oil`、状態色=オレンジ寄りの黄、状態時間=2） |
| `ScriptableObjects/Elements/ElementReactionTable.asset` | 反応ルール一覧（初期は「油状態＋炎→炎上」1行） |
| `ScriptableObjects/Elements/Reactions/IgniteReaction.asset` | 炎上反応の数値・VFX 参照 |
| 膜用シェーダー `Shaders/ElementStatusShell.shader` | 半透明の色付きシェル（色＋アルファを外部制御） |
| 膜用マテリアル `Materials/ElementStatusShell.mat` | 上記シェーダーのインスタンス |

### アセット（変更）
| ファイル | 変更内容 |
|---|---|
| `ScriptableObjects/Elements/Fire.asset` | `_statusColor=赤`、`_statusDuration=2` を設定 |
| `ScriptableObjects/Elements/Water.asset` | `_statusColor=青`、`_statusDuration=2` を設定 |
| `Prefabs/Trap/OilArrowTrap.prefab` | `ElementComponent._element` を Fire → **Oil** に付け替え |
| 敵プレハブ（`SlimeBlueEnemy.prefab` 等） | `EnemyElementStatus` と `EnemyElementStatusOverlay` を追加し、参照を割り当て |

> Prefab/アセットの新規作成・参照割り当ては、YAML 直接編集より **Unity 上での手動 or MCP 操作が確実**。
> スクリプト確定後、具体的な割り当て手順を別途提示する（MCP は B のクローンで実行する前提）。

---

## 設計詳細

### 1. ElementDefinition の拡張
```csharp
[CreateAssetMenu(fileName = "Element", menuName = "TrapCollector/Element")]
public class ElementDefinition : ScriptableObject
{
    [SerializeField] private string _elementName;
    [SerializeField] private Color _statusColor = Color.white;        // 膜の点滅色
    [SerializeField, Min(0f)] private float _statusDuration = 2f;     // 状態の既定持続秒

    public string ElementName => _elementName;
    public Color StatusColor => _statusColor;
    public float StatusDuration => _statusDuration;
}
```
- 膜の色は属性ごとにここで一元管理（Water=青 / Fire=赤 / Oil=オレンジ寄りの黄）。

### 2. 反応の抽象基底＋テーブル（決定1）
```csharp
public abstract class ReactionDefinition : ScriptableObject
{
    // 反応が発生した瞬間に呼ばれる。敵に対して効果を適用する。
    public abstract void Execute(EnemyController target);

    // この反応の結果、敵が遷移する属性状態（無しなら null）。
    public abstract ElementDefinition ResultingElement { get; }
}
```
```csharp
[CreateAssetMenu(menuName = "TrapCollector/ElementReactionTable")]
public class ElementReactionTable : ScriptableObject
{
    [System.Serializable]
    private struct Rule
    {
        public ElementDefinition CurrentElement;  // 敵が今なっている属性状態
        public ElementDefinition IncomingElement; // 新たに受けた攻撃の属性
        public ReactionDefinition Reaction;       // 発生する反応
    }

    [SerializeField] private Rule[] _rules;

    // 該当ルールがあれば反応を返す。無ければ null（＝上書き扱い）。
    public ReactionDefinition FindReaction(ElementDefinition current, ElementDefinition incoming) { ... }
}
```
- **拡張点**: 新反応は「`ReactionDefinition` を継承した SO を作り、テーブルに1行足す」だけで追加できる。
- テーブル SO の参照は `EnemyElementStatus` が `[SerializeField]` で持つ（全敵で共有アセットを割り当て）。

### 3. 炎上反応（IgniteReactionDefinition, 決定 5・6・7）
```csharp
[CreateAssetMenu(menuName = "TrapCollector/Reactions/Ignite")]
public class IgniteReactionDefinition : ReactionDefinition
{
    [SerializeField] private int _burstDamage = 70;              // 発動瞬間の固定ダメージ
    [SerializeField] private int _dotPerTick = 20;              // 1tickあたり固定ダメージ
    [SerializeField, Min(1)] private int _tickCount = 5;        // tick 回数
    [SerializeField, Min(0.01f)] private float _tickInterval = 1f; // tick 間隔（秒）
    [SerializeField] private ElementDefinition _resultingElement; // = Fire
    [SerializeField] private GameObject _burstVfxPrefab;        // 発動瞬間の大炎（ExplosionRoundFire）
    [SerializeField] private GameObject _auraVfxPrefab;         // 継続燃焼オーラ（ToonTallFireRed）
    [SerializeField, Min(0f)] private float _vfxScale = 2f;     // 大きめ既定（後日調整）

    public override ElementDefinition ResultingElement => _resultingElement;

    public override void Execute(EnemyController target)
    {
        // 実行時コンポーネントを敵に付与し、バースト＋DoT＋VFX を進行させる。
        EnemyBurningEffect burning = target.gameObject.AddComponent<EnemyBurningEffect>();
        burning.Begin(this, /* 数値と VFX を渡す */);
    }
}
```
- **固定ダメージ（決定6）**: DoT・バーストは `EnemyController.TakeDamage(amount)` を**属性なし**で呼ぶ。
  `IsWeakTo(null)==false` のため弱点倍率が掛からず固定になる（既存挙動を利用）。
- **DoT（決定5）**: `EnemyBurningEffect` のコルーチンで
  `キャッシュした WaitForSeconds(1s)` を用い、20ダメージ×5回を離散的に与える（毎回 new しない=規約準拠）。
- **炎状態(決定2・7)**: 反応発生時に敵の属性状態を **Fire に遷移**させ、その持続を**燃焼と同じ5秒**に上書きする
  （`EnemyElementStatus` に「明示秒数つきで状態設定」する API を用意）。

### 4. 敵の属性状態管理（EnemyElementStatus）
```csharp
[RequireComponent(typeof(EnemyController))]
public sealed class EnemyElementStatus : MonoBehaviour
{
    [SerializeField] private ElementReactionTable _reactionTable;

    private ElementDefinition _currentElement;
    private float _remaining;

    public event System.Action<ElementDefinition> StatusChanged; // 膜(Overlay)が購読

    // 属性攻撃を受けたときに TakeDamage から呼ばれる本体。
    public void ApplyElementalHit(ElementDefinition incoming)
    {
        if (incoming == null) return;

        ReactionDefinition reaction =
            _currentElement != null ? _reactionTable.FindReaction(_currentElement, incoming) : null;

        if (reaction != null)
        {
            reaction.Execute(GetComponent<EnemyController>());       // 例: 炎上
            SetStatus(reaction.ResultingElement, /*明示秒数など*/);   // 決定2: 炎状態へ
        }
        else
        {
            SetStatus(incoming, incoming.StatusDuration);            // 上書き＋タイマーリセット
        }
    }

    private void Update()   // 残り時間を減算し、0で状態解除→StatusChanged(null)
    private void SetStatus(ElementDefinition element, float duration) // _current/_remaining 更新＋通知
}
```
- **上書きルール**: 反応が無い属性で殴られたら、状態を新属性で上書きし残り時間をその属性の `StatusDuration` にリセット。
- **同属性で再ヒット**: `FindReaction` が null → 同属性で上書き（＝タイマーリフレッシュ）になり、自然に処理される。
- **タイマー**: `Update` 内で `_remaining -= Time.deltaTime`。0 以下で `_currentElement=null` にし `StatusChanged(null)` を発火。
- **ゲーム状態の保持**: 実行時の一時状態なので MonoBehaviour 保持で規約に反しない（永続ゲーム状態ではない）。

### 5. 膜オーバーレイ（EnemyElementStatusOverlay, 決定3）
- `StatusChanged` を購読。属性状態が付いたら **膜を表示して点滅**、解除で非表示。
- **膜の作り方（SkinnedMeshRenderer 対応）**:
  1. 敵の各 `SkinnedMeshRenderer` に対し、複製した子 GameObject を1つ生成。
  2. 複製側の `SkinnedMeshRenderer` に `sharedMesh` / `bones` / `rootBone` を**共有コピー**し、
     マテリアルを膜用（`ElementStatusShell.mat`）に差し替える。これで元アニメに追従する。
  3. 膜の色は `ElementDefinition.StatusColor`、点滅は `MaterialPropertyBlock` で
     アルファ（または発光）を `Mathf.PingPong` 等で周期変化。
  4. 膜は元マテリアルを触らないため、既存の被弾白フラッシュと**競合しない**（決定3の利点）。
- 生成コストを避けるため膜オブジェクトは Awake で1度だけ用意し、表示/非表示だけ切り替える。

### 6. 膜用シェーダー（ElementStatusShell.shader）
- URP 前提の**半透明・両面・ZWrite off**の軽量シェル。外部から色＋アルファ（点滅用）を受ける。
- 必要なら簡易フレネルで輪郭を強調（`RimLightApplier` の考え方を膜側に適用）。
- プロパティ名は `MaterialPropertyBlock` 制御しやすい `_Color` / `_Alpha` 等に統一。

### 7. EnemyController への最小フック
```csharp
// TakeDamage 内、ダメージ適用後・生存時にのみ属性状態を処理する。
public void TakeDamage(int amount, ElementDefinition element = null)
{
    ...
    _currentHp -= finalDamage;
    OnDamaged?.Invoke();
    if (_currentHp <= 0) { Die(); return; }
    Behaviour?.PlayHitAnimation();

    // 追加: 属性攻撃なら状態/反応を処理（反応の固定ダメージは element=null 経由で再入しない）
    if (element != null) _elementStatus?.ApplyElementalHit(element);
}
```
- `_elementStatus` は `Awake` でキャッシュ（ホットパスで GetComponent しない＝規約準拠）。
- **再入防止**: 反応内のバースト/DoT は `TakeDamage(amount)`（属性なし）で呼ぶため、
  `ApplyElementalHit` は再帰的に呼ばれない。
- **順序**: 先に基礎ダメージ→死亡なら終了→生存時のみ状態適用。バーストで倒れた場合も自然に処理。

---

## データフロー（炎上の例）
```
OilArrowTrap 発動
  └ enemy.TakeDamage(oilDamage, Oil)
       └ ApplyElementalHit(Oil) → 状態=油(オレンジ膜, 2秒)
（2秒以内に炎攻撃）
FireトラップでTakeDamage(fireDamage, Fire)
  └ ApplyElementalHit(Fire)
       ├ FindReaction(油, 炎) = IgniteReaction
       ├ IgniteReaction.Execute(enemy)
       │    ├ 大炎VFX(ExplosionRoundFire)を敵に生成
       │    ├ TakeDamage(70)           ← 固定・属性なし
       │    ├ 燃焼オーラVFX(ToonTallFireRed)を敵に付与（5秒）
       │    └ 1秒ごとに TakeDamage(20) を5回（合計100）
       └ SetStatus(Fire, 5秒)          ← 決定2/7: 炎状態(赤膜)を5秒
（5秒後）DoT終了・オーラ破棄・炎状態解除・膜非表示
```

---

## 影響範囲・リスク
- `EnemyController.TakeDamage` のシグネチャは**変更しない**（末尾に処理追加のみ）。既存呼び出し元（`ArrowTrap`・
  `BombTrap`・`CrossbowTrap`・チュートリアル等）は無改修で動く。
- `ElementDefinition` はフィールド追加のみ。既存 `Fire/Water.asset` は新フィールドが既定値で入るだけ。
- 膜は別レンダラー・別マテリアルのため、被弾フラッシュ／リムライトと描画が競合しない。
- DoT の `TakeDamage(20)` は毎回 `OnDamaged` を発火し `EnemyVFX` の白フラッシュを誘発する。
  燃焼中の「脈動」として許容できるが、うるさい場合は抑制フラグを検討（**要確認・後日調整可**）。
- SkinnedMeshRenderer 複製はボーン共有で追従するが、敵によって階層構成が異なると調整が要る。
  当面は `SlimeBlueEnemy` を基準に実装し、他敵は個別確認。

## 未確定・後日調整でよい項目
- 各属性の状態持続（既定2秒）と膜の点滅速度・濃さ。
- 炎VFXの具体プレハブとサイズ（大きめ既定。ユーザーが最終調整）。
- 燃焼中の被弾フラッシュ抑制の要否。
- 油属性の弱点設定（敵側 `_weaknesses` に Oil を入れるか）。

## 実装順序（提案）
1. `ElementDefinition` 拡張 → `Oil.asset` 作成、`Fire/Water.asset` に状態色・時間設定。
2. `ReactionDefinition`（抽象）／`ElementReactionTable`／`IgniteReactionDefinition` の骨組み。
3. `EnemyElementStatus`（状態＋上書き＋タイマー）と `EnemyController` フック。
4. 膜シェーダー／マテリアル／`EnemyElementStatusOverlay`（点滅表示）。
5. `EnemyBurningEffect`（DoT＋炎VFX）と炎上の結線、反応テーブル資産の作成。
6. OilArrowTrap の属性を Oil に付け替え、敵プレハブへコンポーネント割り当て。
7. Unity 上で通し確認（油→炎で炎上、単発上書き、タイマー解除、膜の見た目）。
```
