# プレイヤー：瞬時振り向き＋タップ向き直り（移動抑制）実装プラン

## 目的
1. **キャラの振り向きを一瞬（瞬時スナップ）にする。**
2. **方向キーをほんの一瞬だけ入力した場合は、キャラの向きだけ変わり座標は移動しないようにする。**

## 対象ファイル
- `Assets/_Project/Scripts/Player/PlayerMovement.cs`（変更の中心。影響はほぼここに閉じる）

## 現状の実装と課題
- `RotateVisual()` が `Quaternion.Slerp(current, target, _turnSpeed * dt)` で**徐々に**回転 → 瞬時でない。
- `Update()` は入力があれば毎フレーム `Move(MoveDirection)` で必ず座標移動 → **一瞬のタップでも動いてしまう**。
- `LastMoveDirection` は向きが変わった時に更新され、`TrapPlacementController.cs:669` で**トラップ設置方向**として参照される。
- `Shift`（`IsStrafePressed()`）中は向き固定移動（ストレイフ）。

## 確定仕様（ユーザー決定）
| 項目 | 決定 |
|---|---|
| 振り向き | **常に瞬時スナップ**（Slerp 廃止、rotation を直接代入） |
| タップ＝移動しない の実現方式 | **向き転換時のみタメ**（現在の向きと違う方向入力時だけ、しきい値時間は向き直り優先＝移動抑制。正面〜近い向きの入力は即移動でタメなし） |
| タップとみなす時間しきい値 | **0.12 秒** |
| ストレイフ（Shift）中 | **対象外**（従来通り移動する。タメ・向き直り判定は適用しない） |
| タメの発動範囲 | **静止からの入力のみ**（移動中の方向転換はタメなしで即スナップ移動＝走行が滑らか） |

## 設計

### 追加する SerializeField
```csharp
// タップとみなす最大入力時間（秒）。これ未満で離すと向きだけ変わり移動しない。
[Min(0f)] [SerializeField] private float _tapTurnThreshold = 0.12f;
// この角度以上、現在の向きと入力方向が違えば「向き転換（タメ対象）」とみなす（度）。
// これ未満（正面〜近い向き）は即移動。値を小さくするほど小さな向き変更でもタメる。
[Range(0f, 180f)] [SerializeField] private float _turnOnlyAngleThreshold = 45f;
```
- `_turnSpeed`（既存）は瞬時スナップ化により**不要 → 削除**。参照は PlayerMovement 内のみで外部影響なし。

### 追加する private 状態
```csharp
private bool _hadInputLastFrame;   // 前フレームに移動入力があったか（入力開始の検出用）
private bool _isMoveCommitted;     // 現在の連続入力で「移動」に移行済みか
private float _turnHoldTimer;      // 向き直り中の入力継続時間（タメ計測）
```
- 向き（＝設置方向）は既存の公開プロパティ `LastMoveDirection` を真の値として使い、瞬時スナップ時に更新する。

### Update のロジック（通常時：ロックなし・NPC近接なし）

擬似コード（ストレイフでない場合）:
```
inputDir  = GetMoveDirection()                 // XZ平面, 大きさ0..1
hasInput  = inputDir.sqrMagnitude > MoveInputThresholdSqr

// --- 入力なし：アイドルへリセット ---
if (!hasInput):
    _isMoveCommitted = false
    _turnHoldTimer   = 0
    _hadInputLastFrame = false
    MoveDirection = Vector3.zero
    Move(Vector3.zero)                          // 重力のみ適用
    Animator.IsMoving = false
    return

inputDirN = inputDir.normalized

// --- 入力開始フレーム：即移動 or タメ を分類 ---
if (!_hadInputLastFrame):
    angle = Vector3.Angle(LastMoveDirection, inputDirN)
    _isMoveCommitted = (angle <= _turnOnlyAngleThreshold)   // 正面～近い＝即移動 / それ以外＝タメ
    _turnHoldTimer   = 0
_hadInputLastFrame = true

// --- 常に瞬時スナップで入力方向へ向く（振り向き＝一瞬）---
LastMoveDirection = inputDirN                   // 設置方向も追従
SnapFaceVisual(inputDirN)                        // _visualRoot.rotation = LookRotation(...) を直接代入

// --- タメ中なら時間経過で移動へ移行 ---
if (!_isMoveCommitted):
    _turnHoldTimer += Time.deltaTime
    if (_turnHoldTimer >= _tapTurnThreshold):
        _isMoveCommitted = true                 // 長押し→移動開始

// --- 実際の移動 ---
if (_isMoveCommitted):
    MoveDirection = inputDir
    Move(inputDir)
    Animator.IsMoving = true
else:
    MoveDirection = Vector3.zero
    Move(Vector3.zero)                          // タメ中は重力のみ＝座標移動なし
    Animator.IsMoving = false                   // 将来的に旋回アニメを割当可能
```

### ストレイフ（Shift）時の扱い（対象外）
- タメ・向き直り判定を適用しない。従来通り：
  - `Move(inputDir)` で通常移動。
  - 向きは `LastMoveDirection`（固定＝設置方向）へ**瞬時スナップ**（Slerp から変更）。ストレイフ中は LastMoveDirection を更新しない（現行踏襲）。
- 状態整合のため、ストレイフ中は `_isMoveCommitted = true`, `_turnHoldTimer = 0` にしておく。
  → これにより Shift を離した瞬間も「移動中」扱いが継続し、静止からのみ発動するタメが誤発動しない。

### RotateVisual の変更
- 現在の Slerp 補間を廃止し、瞬時代入に変更：
```csharp
private void SnapFaceVisual(Vector3 direction)
{
    if (_visualRoot == null) return;
    if (direction.sqrMagnitude <= MoveInputThresholdSqr) return;
    _visualRoot.rotation = Quaternion.LookRotation(direction, Vector3.up);
}
```

## 影響範囲
- **`MoveDirection`（public）**：これまで「生の入力方向」だったが、変更後は「実際の水平移動方向」（タメ中は zero）を表す。
  - grep 済み：**外部からの参照なし**（PlayerMovement 内部のみ）。破壊的影響なし。
- **`LastMoveDirection`（public）**：タップで向きだけ変えた場合も更新される。
  - `TrapPlacementController.cs:669`（設置方向）が追従 → **タップで設置方向を変えられる**改善になる（意図と整合）。
- **`_turnSpeed`（SerializeField）削除**：シーンに直列化済みでも Unity は未知フィールドを無視するため無害。外部参照なし。

## エッジケースと注意点
- **アイドルから「正面（現在の向き）」を軽くタップ** → 角度≦しきい値なので即移動（ごく僅かに動く）。これは仕様（「正面は即移動」）通り。
- **タメ中に入力方向を変える**（例：上をタップ→すぐ左）→ 毎フレーム入力方向へスナップし、タイマーは継続。0.12 秒どれかを保持で移動開始。許容。
- **移動中の急な方向転換**（committed 済み）→ タメなしで即スナップ移動継続（「静止からのみタメ」）。
- **タメ中の見た目**：`IsMoving=false`。旋回モーションが欲しい場合は将来「Turning」ステートを追加（本プランの対象外）。
- **重力**：タメ中も `Move(Vector3.zero)` で重力のみ適用し、水平移動だけ止める（宙に浮かない）。
- **`_turnOnlyAngleThreshold` の既定 45°**：8方向入力では、正面(0°)と隣接(45°)は即移動、90°以上はタメ。小さな向き調整でもタメたい場合は値を下げる（要調整項目）。

## 実装ステップ
1. `PlayerMovement` に SerializeField（`_tapTurnThreshold`, `_turnOnlyAngleThreshold`）と private 状態を追加、`_turnSpeed` 削除。
2. `RotateVisual` を `SnapFaceVisual`（瞬時代入）に置換。
3. `Update` の通常経路を上記擬似コードに沿って書き換え（入力開始分類・タメ計測・移動抑制）。
4. ストレイフ経路を対象外として整理（committed=true 固定・瞬時スナップ）。
5. コメントを日本語で網羅的に付与（既存規約に準拠）。
6. コンパイル確認（`read_console` でエラーなし）。

## 検証項目（プレイモード）
- [ ] 立ち止まりから**別方向を一瞬タップ** → その方向へ**瞬時に向くだけ**で座標が動かない。
- [ ] 立ち止まりから**別方向を長押し**（≥0.12s） → 向いた後に移動開始。
- [ ] **正面方向をタップ** → 即移動（僅かに前進）。
- [ ] **移動中に方向転換** → 一瞬止まらず滑らかに向きを変えて移動継続。
- [ ] 振り向きが**補間なしで瞬時**。
- [ ] **タップで向きだけ変えた後にトラップ設置** → 設置方向が新しい向きに追従。
- [ ] **Shift（ストレイフ）中** → 従来通り移動でき、タメが誤発動しない。向きは固定。
- [ ] タメ中に宙に浮かない（重力が効く）。

## 未決・調整項目（実装後にプレイ感で微調整）
- `_tapTurnThreshold`（0.12s）と `_turnOnlyAngleThreshold`（45°）の最終値。
- タメ中の旋回アニメーションの要否（別タスク）。
