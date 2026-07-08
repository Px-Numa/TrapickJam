# Feedback

ゲーム中の手触りを作るための共通再生基盤です。

## 調整する場所

演出の調整は、基本的に `Assets/_Project/ScriptableObjects/Feedbacks` 配下の `FeedbackCue` asset で行います。

- 効果音: `Audio Clip`, `Volume`, `Pitch Range`
- パーティクル: `Effect Prefab`, `Effect Offset`
- ヒットストップ: `Hit Stop Duration`, `Hit Stop Time Scale`
- カメラ揺れ: `Camera Shake Duration`, `Camera Shake Strength`, `Camera Shake Frequency`
- インパクトズーム: `Camera Zoom Duration`, `Camera Zoom Amount`
- コンボ補正: `Combo Scaling Start`, `Hit Stop Bonus Per Combo`, `Camera Shake Bonus Per Combo`

罠や敵のスクリプトを直接触らず、まず Cue asset の値を調整してください。

## 仮SE

仮SEは `Assets/_Project/Audio/Generated/Feedback` 配下にあります。外部素材を使わずに生成した音なので、現時点ではクレジット表記が必要な素材は含まれていません。

- `SFX_Trap_ArrowHit`: 矢の軽いヒット。
- `SFX_Trap_LegSnap`: トラばさみの金属スナップ。
- `SFX_Trap_Bomb`: 爆弾の短い爆発。
- `SFX_Trap_Dynamite`: ダイナマイトの重い爆発。
- `SFX_Enemy_Damage`: 敵の短いダメージ。
- `SFX_Enemy_Death`: 敵の死亡。
- `SFX_Item_Pickup`: ドロップ罠の取得。
- `SFX_Trap_Place`: 罠の設置。
- `SFX_Trap_Recover`: 設置済み罠の回収。

正式SEに差し替える場合は、各 Cue asset の `Audio Clip` を差し替えてください。外部素材を使う場合は、素材名、配布元URL、ライセンス、クレジット表記の要否を記録してください。

## 罠ごとの方向性

罠ごとの違いは Cue asset の数値で出します。新しい罠を作る場合も、近い方向性の Cue を複製してから調整すると実装の影響範囲を小さくできます。

- `FC_Trap_ArrowHit`: 軽く鋭い。短いヒットストップ、弱いカメラシェイク、浅いズーム。
- `FC_Trap_LegTrigger`: 短く硬い。止まりは強めだが、揺れとズームは控えめ。
- `FC_Trap_BombTrigger`: 重い爆発。長めの揺れとズームで爆発感を出す。
- `FC_Trap_DynamiteExplosion`: さらに重い爆発。Bomb より長く強く、コンボ時の伸びも大きい。

## コンボ演出

`ArrowTrap`, `BombTrap`, `DynamiteTrap` は、罠発動時のコンボ数を `FeedbackPlayer` に渡します。`EnemyVFX` のダメージ/死亡演出も、その敵の現在コンボ数を渡します。

コンボ数が `Combo Scaling Start` 以上になると、Cue asset の設定に応じて HitStop と Camera Shake が少しずつ強くなります。

## 敵のダメージフラッシュ

敵がダメージを受けた時の見た目は `EnemyVFX` で制御します。

- `Flash Duration`: 白く強く光る時間。
- `Flash Peak Color`, `Flash Peak Emission`: 最初の発光。
- `Flash Afterglow Color`, `Flash Afterglow Emission`, `Flash Afterglow Duration`: 赤橙の余韻。
- `Combo Pulse Start`, `Combo Pulse Delay`, `Combo Pulse Duration`: 高コンボ時に追加で入る追撃フラッシュ。
- `Hit Squash Scale Multiplier`, `Hit Squash Duration`, `Hit Recover Duration`, `Hit Lift`: ダメージ時のつぶれ/戻り。

ダメージ時のパーティクル、ヒットストップ、カメラ揺れは `Feedbacks/Character/FC_Enemy_Damage` で調整します。
コンボ数が高い時は、フラッシュの発光と余韻も少し強くなります。
死亡時のヒットストップ、カメラ揺れ、ズームは `Feedbacks/Character/FC_Enemy_Death` で調整します。
死亡地点に残る短い粒子の余韻は `EnemyVFX` の `Death Residue` で調整します。

## 設定済み Cue

- `Feedbacks/Trap/FC_Trap_BombTrigger`: `BombTrap` に割り当て済み
- `Feedbacks/Trap/FC_Trap_DynamiteExplosion`: `DynamiteTrap` に割り当て済み
- `Feedbacks/Trap/FC_Trap_ArrowHit`: `ArrowTrap`, `ArrowTrap_Fire`, `ArrowTrap_Water` に割り当て済み
- `Feedbacks/Trap/FC_Trap_LegTrigger`: `LegTrap` に割り当て済み
- `Feedbacks/Character/FC_Enemy_Damage`: `Enemy` のダメージ演出に割り当て済み
- `Feedbacks/Character/FC_Enemy_Death`: `Enemy` の死亡演出に割り当て済み
- `Feedbacks/System/FC_Item_TrapDropCollect`: `TrapDropPickup` の取得音に割り当て済み
- `Feedbacks/System/FC_Trap_Placed`: `TrapPlacementController` の設置音に割り当て済み
- `Feedbacks/System/FC_Trap_Recovered`: `TrapPlacementController` の回収音に割り当て済み

AudioClip が未設定の Cue があります。効果音を追加する場合は、各 Cue asset の `Audio Clip` に入れてください。罠や敵のスクリプト変更は不要です。

## 新しい罠を作るとき

罠の発動スクリプトに `FeedbackCue` を直接持たせる場合:

```csharp
[SerializeField] private FeedbackCue _triggerFeedback;

private void Trigger()
{
    FeedbackPlayer.Play(_triggerFeedback, transform.position, transform.forward);
}
```

`FeedbackEmitter` を使う場合:

```csharp
[SerializeField] private FeedbackEmitter _triggerFeedback;

private void Trigger()
{
    _triggerFeedback?.PlayAtSelf();
}
```

Animation Event から鳴らしたい場合は、罠 prefab に `FeedbackEmitter` を追加し、Animation Event で `PlayAtSelf` を呼びます。

## 既存の接続点

- `BombTrap`: `Trigger Feedback`
- `DynamiteTrap`: `Explosion Feedback`
- `ArrowTrap`: `Hit Feedback`
- `LegTrap`: `Trigger Feedback`
- `EnemyVFX`: `Damage Feedback`, `Death Feedback`

## 注意

- scene に manager を置く必要はありません。`FeedbackPlayer` は必要時に自動生成されます。
- prefab に Cue を割り当てる変更は prefab 差分になります。作業後に変更した prefab 名を共有してください。
- BGM 切り替えはこの基盤では扱いません。BGM は `BGMManager` 側で管理します。
