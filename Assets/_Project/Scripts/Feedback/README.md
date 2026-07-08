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
- `Hit Squash Scale Multiplier`, `Hit Squash Duration`, `Hit Recover Duration`, `Hit Lift`: ダメージ時のつぶれ/戻り。

ダメージ時のパーティクル、ヒットストップ、カメラ揺れは `Feedbacks/Character/FC_Enemy_Damage` で調整します。
コンボ数が高い時は、フラッシュの発光と余韻も少し強くなります。

## 設定済み Cue

- `Feedbacks/Trap/FC_Trap_BombTrigger`: `BombTrap` に割り当て済み
- `Feedbacks/Trap/FC_Trap_DynamiteExplosion`: `DynamiteTrap` に割り当て済み
- `Feedbacks/Trap/FC_Trap_ArrowHit`: `ArrowTrap`, `ArrowTrap_Fire`, `ArrowTrap_Water` に割り当て済み
- `Feedbacks/Trap/FC_Trap_LegTrigger`: `LegTrap` に割り当て済み
- `Feedbacks/Character/FC_Enemy_Damage`: `Enemy` のダメージ演出に割り当て済み
- `Feedbacks/Character/FC_Enemy_Death`: `Enemy` の死亡演出に割り当て済み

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
