# オーバーキルシステム 実装プラン

## 目的

**「トラップコンボが続く限り敵は死なない」** ルールを追加し、コンボを繋ぐこと自体に上限のない報酬を与える。

- 敵はトラップの致死打を受けても即死せず、**赤点滅（死亡猶予）** に入る。既定は **1.2秒**
  （`Resources/OverkillSettings.asset` の `_deathGraceDuration`。以降この文書では「猶予秒数」と呼ぶ）。
- 猶予中にトラップを当てると猶予が **猶予秒数に戻る**。当て続ける限り敵は死なず、コンボも伸び続ける。
- 猶予中に与えたダメージは **超過ダメージ** として蓄積し、実際に死んだ瞬間に
  `超過ダメージ × 2.0` を **OVERKILL BONUS** としてスコア加算・表示する。

---

## 決定事項（ユーザー確認済み）

| # | 項目 | 決定 |
|---|---|---|
| 1 | 猶予中の敵の挙動 | **完全に行動停止・無害化**（AI停止。プレイヤーへの攻撃・接触ダメージなし） |
| 2 | 猶予に入る条件 | **トラップ由来の致死打のみ**。スパイク・炎上DoT等での致死は従来どおり即死 |
| 3 | 猶予タイマーをリセットできる源 | **プレイヤー設置トラップのみ**（`fromTrap: true`） |
| 4 | 超過ダメージの起点 | **赤点滅に入ってからの被弾のみ**。致死打の超過分は数えない |
| 5 | 超過ダメージへの加算対象 | **トラップダメージのみ**（スパイク・炎上DoT は加算しない） |
| 6 | 超過ダメージの値 | **コンボ倍率・弱点倍率を掛けた後の最終ダメージ** |
| 7 | ボーナス倍率 | **2.0倍・上限なし** |
| 8 | 従来のコンボスコア | **赤点滅中の被弾でも従来どおり加算する**（オーバーキル分と併存） |
| 9 | コンボの扱い | **死亡までコンボを維持する**（猶予中はコンボリセットを保留し、死亡と同時に終了） |
| 10 | メッセージ体裁 | **別枠で少し遅れて単独表示**（COMBO BONUS / DEFEAT の約0.6秒後に差し替え） |
| 11 | 超過ダメージが0のとき | **OVERKILL を出さない**（スコアも0） |
| 12 | 同時死亡の集約 | **合算して1回にまとめる** |
| 13 | 点滅演出 | **一定周期で点滅**（残り時間による加速はしない） |
| 14 | 猶予中の被弾フラッシュ | **赤いフラッシュに差し替える**（白フラッシュは出さない） |
| 15 | 敵HPバー | **空のまま表示を続ける**（変更なし） |
| 16 | 猶予中も維持する相互作用 | 吹っ飛ばし・ワープ・拘束を受ける／接触したトラップを新たに発動できる／属性状態の付与・反応／プレイヤー・他の敵との物理衝突 |
| 17 | 設定値の置き場 | **Resources の設定 SO に一元化**（`OverkillSettings.asset`） |
| 18 | ボス敵 | **適用する**（`DefeatBoss` のリザルト表示が猶予分だけ遅れることを許容） |
| 19 | 効果音 | **SO に AudioClip の受け皿だけ用意**。今回は未設定＝無音 |

---

## 現状のアーキテクチャ（調査結果）

| 箇所 | 現状 |
|---|---|
| `EnemyController.cs:363-367` | `TakeDamage` 内で `_currentHp <= 0` → `Die()` → `Destroy(gameObject)` を**同フレームで実行** |
| `EnemyController.cs:322-329` | `TakeDamage(amount, element, combo, fromTrap, elementalContext)`。**`fromTrap` フラグが既にある**ので、トラップ由来かどうかは追加調査なしで判別できる |
| `EnemyController.cs:334-338` | コンボ倍率（`ComboDamageTable`）と弱点倍率を掛けて `finalDamage` を確定。**この値をそのまま超過量に使える** |
| `EnemyController.cs:26` | `IsDead` は `ElectricTrap` / `WaterStatusArea` / `EnemyElementStatus` / `ElectrocutionReaction` が「対象外判定」に使っている → **猶予中は `IsDead` を false のまま**にすれば決定16の相互作用が自動的に維持される |
| `ComboTracker.cs:80-107` | `RequestReset()` で0.4秒の猶予タイマーを開始し、`CommitReset()` で0へ。呼び元は `IdleState.Enter()` のみ |
| `IdleState.cs:15` | 敵が Idle に入るたびにコンボリセットを予約する |
| `LaunchedState.cs:53` / `StunnedState.cs:44` | 終了時に `ChangeState(Enemy.IdleState)` へ戻る。**猶予中の敵はここを塞ぐ必要がある** |
| `GameplayResultTracker.cs:172-194` | `OnAnyEnemyDied` を購読し、撃破スコア・`OnEnemyDefeatScoreAdded`・`OnEnemyDefeatedWithCombo`・`PublishComboEnded` を発火 |
| `GameplayResultTracker.cs:40` | `OnScoreAdded(int, ScoreGainType)` があり、`ComboDisplay` が `ElementReaction` だけを拾って別表示している（**同じ流儀でオーバーキルを足せる**） |
| `ComboDisplay.cs:362-430` | `ScheduleResultSummary()` が0.05秒バッファで同フレームの結果をまとめ、`PlayResultSummary()` が COMBO BONUS / DEFEAT を1枚で表示。**同時死亡の集約パターンがそのまま流用できる** |
| `ComboDisplay.cs:434-462` | `PlayElementReactionSummary()` が「ラベル＋値」の単独表示。**OVERKILL 表示はこれの複製で作れる** |
| `EnemyVFX.cs:256-292` | `MaterialPropertyBlock` で `_BaseColor` / `_Color` / `_EmissionColor` を上書きする `ApplyFlash` / `RestoreOriginal` を持つ。**赤点滅はここに実装する**（別コンポーネントにすると MPB の上書き合戦になる） |
| `EnemyAfterimageVFX.cs:24-66` | `Resources.Load<T>` を static キャッシュする設定SOの作法。**`OverkillSettings` もこれに揃える** |
| `TimeController.cs:40` | ポーズ時 `Time.timeScale = 0`。猶予タイマーに `Time.deltaTime` を使えばポーズ中は自動的に止まる |
| `GameplayLock.cs` | 会話・メニュー中のロック。**timeScale は落とさない**ので、猶予タイマー側で明示的に止める必要がある |

---

## 対象ファイル

| 種別 | ファイル | 内容 |
|---|---|---|
| 新規 | `Assets/_Project/Scripts/Enemy/OverkillSettings.cs` | 猶予時間・倍率・点滅色・SE の設定 SO |
| 新規 | `Assets/Resources/OverkillSettings.asset` | 上記の実体（単一情報源） |
| 新規 | `Assets/_Project/Scripts/Enemy/StateMachine/DyingState.cs` | 行動停止・無害化の状態 |
| 変更 | `Assets/_Project/Scripts/Enemy/EnemyController.cs` | 猶予状態・超過ダメージ・死亡遅延の中核 |
| 変更 | `Assets/_Project/Scripts/Enemy/ComboTracker.cs` | 猶予中のコンボリセット保留 |
| 変更 | `Assets/_Project/Scripts/Enemy/StateMachine/LaunchedState.cs` | 復帰先を `IdleState` → `NeutralState` |
| 変更 | `Assets/_Project/Scripts/Enemy/StateMachine/StunnedState.cs` | 同上 |
| 変更 | `Assets/_Project/Scripts/Enemy/EnemyVFX.cs` | 赤点滅ループ／被弾フラッシュの赤差し替え |
| 変更 | `Assets/_Project/Scripts/Common/GameplayResultTracker.cs` | `ScoreGainType.Overkill` 追加とボーナス加算 |
| 変更 | `Assets/_Project/Scripts/UI/ComboDisplay.cs` | OVERKILL BONUS!! の遅延単独表示 |

**プレハブ・シーンの編集は不要**（設定はすべて SO 側。既存コンポーネントに新規フィールドを増やさない方針）。

---

## 設計

### 1. 状態モデル

`EnemyController` に3つの状態変数を追加する。

```csharp
private bool  _isDying;            // 赤点滅（死亡猶予）中か
private float _deathGraceTimer;    // 残り猶予秒数
private int   _overkillDamage;     // 猶予中に蓄積した超過ダメージ（最終ダメージの合計）

public bool IsDying       => _isDying;
public int  OverkillDamage => _overkillDamage;
public event Action OnDeathGraceBegan;   // 赤点滅開始（EnemyVFX が購読）
```

**`IsDead` は猶予中も false のまま**にする。これが決定16（トラップ発動・属性付与・拘束を受ける）を
既存コードに一切手を入れずに満たす鍵になる。`IsDead` が true になるのは実際に `Die()` した瞬間だけ。

状態遷移：

```
    通常 ──(トラップの致死打)──▶ 赤点滅(_isDying=true, timer=2.0)
                                      │  ▲
                (トラップ被弾) ────────┘  │ timer を 2.0 に戻す＋超過量を加算
                                      │
                            (timer <= 0)
                                      ▼
                                    Die()
```

### 2. `EnemyController.TakeDamage` の改修

```csharp
public void TakeDamage(int amount, ElementDefinition element = null, int combo = 0,
                       bool fromTrap = false, ElementalHitContext elementalContext = null)
{
    if (_isDead || amount <= 0) return;

    // --- 赤点滅中 ---------------------------------------------------
    if (_isDying)
    {
        // 決定3・5: トラップ以外（スパイク／炎上DoT／感電追撃）は猶予も超過も動かさない。
        // 演出も出さずに黙って捨てる（HPは既に0で、削るものが無いため）。
        if (!fromTrap) return;

        int overkill = CalculateFinalDamage(amount, element, combo);
        _overkillDamage += overkill;
        _deathGraceTimer = OverkillSettings.Resolve().DeathGraceDuration;  // 延長ではなくリセット

        OnDamaged?.Invoke();          // EnemyVFX が赤フラッシュ＋ひしゃげを再生
        ApplyElemental(element, elementalContext, amount, combo, fromTrap);
        Behaviour?.PlayHitAnimation();
        OnTrapDamaged?.Invoke();      // 水色残像
        return;
    }

    // --- 通常 -------------------------------------------------------
    int finalDamage = CalculateFinalDamage(amount, element, combo);
    _currentHp -= finalDamage;
    OnDamaged?.Invoke();
    ApplyElemental(element, elementalContext, amount, combo, fromTrap);

    if (_currentHp <= 0)
    {
        // 決定2: トラップの致死打だけが猶予に入る。それ以外は従来どおり即死。
        // 決定4: 致死打の超過分は数えないので _overkillDamage は 0 のまま。
        if (fromTrap) BeginDeathGrace();
        else          Die();
        return;
    }

    Behaviour?.PlayHitAnimation();
    if (fromTrap) OnTrapDamaged?.Invoke();
}
```

- `CalculateFinalDamage` / `ApplyElemental` は現行 `TakeDamage` の中身をそのまま切り出した private メソッド
  （倍率計算と属性適用が2箇所に増えるため、コピペではなく抽出する）。
- 既存コメント（`EnemyController.cs:344-350`）が **「将来 HP0 でも即死せず一定時間点滅する仕様にした際」を
  想定して属性処理を死亡判定より前に置いている**。今回の実装はその想定どおりなので、この順序は維持する。

### 3. 猶予の開始・進行・終了

```csharp
private void BeginDeathGrace()
{
    _isDying = true;
    _currentHp = 0;                          // HpRatio を 0 にして HPバーを空表示にする（決定15）
    _overkillDamage = 0;                     // 決定4
    _deathGraceTimer = OverkillSettings.Resolve().DeathGraceDuration;

    _comboTracker?.SetResetHold(true);       // 決定9: 死亡までコンボを維持
    StateMachine.ChangeState(DyingState);    // 決定1: 行動停止・無害化
    OnDeathGraceBegan?.Invoke();             // EnemyVFX が赤点滅を開始
}
```

`Update()` に猶予タイマーの進行を追加する（`StateMachine.Tick()` の直前）。

```csharp
private void Update()
{
    UpdateGravity();

    if (GameplayLock.IsLocked)
    {
        ApplyGravityOnly();
        return;      // ★ 会話・メニュー中は猶予タイマーも止まる（既存の早期returnの内側）
    }

    if (_isDying)
    {
        _deathGraceTimer -= Time.deltaTime;   // ポーズ中は timeScale=0 で自動停止
        if (_deathGraceTimer <= 0f)
        {
            Die();
            return;
        }
    }

    StateMachine.Tick();
}
```

`Die()` はコンボの後始末を追加する。

```csharp
private void Die()
{
    if (_isDead) return;
    _isDead = true;
    _isDying = false;

    OnAnyEnemyDied?.Invoke(this);   // GameplayResultTracker がコンボ数と OverkillDamage を読む
    OnDied?.Invoke();

    // 維持していたコンボをここで終了させ、HUD を畳む（決定9）
    _comboTracker?.ReleaseResetHoldAndReset();

    Destroy(gameObject);
}
```

`InitializeHealth()` でも `_isDying = false; _overkillDamage = 0; _deathGraceTimer = 0f;` をリセットする
（`FloorButtonEnemySpawner` 等の使い回し経路対策）。

### 4. `DyingState`（行動停止・無害化）

```csharp
public class DyingState : EnemyStateBase
{
    public override void Enter()
    {
        Enemy.StopMovement();
        Enemy.Behaviour.StopMoveAnimation();
        Enemy.Behaviour.StopAttackAnimation();
    }

    public override void Tick() => Enemy.ApplyGravityOnly();   // 重力のみ。索敵も攻撃もしない
    public override void Exit() { }
}
```

- **接触ダメージが消える理由**：プレイヤーへのダメージは突進系の状態からしか発生しないため、
  `DyingState` に固定するだけで無害化される（`PlayerHealth.cs:118` の経路は `ChargeState` 起点）。
- **当たり判定は残る**（`CharacterController` は無効化しない）ので、決定16の物理衝突は維持される。
- **`IdleState` へ戻さないための対策**：猶予中の敵が入り得るのは `DyingState` / `LaunchedState` /
  `StunnedState` の3つのみ（`DyingState.Tick` は自分から遷移しないため）。後者2つの復帰先を差し替える。

```csharp
// EnemyController
public IEnemyState NeutralState => _isDying ? (IEnemyState)DyingState : IdleState;
```

```csharp
// LaunchedState.cs:53 / StunnedState.cs:44
Enemy.StateMachine.ChangeState(Enemy.NeutralState);   // ← Enemy.IdleState から変更
```

これで「スプリングで飛ばす → 着地 → また赤点滅で待機」「トラバサミで拘束 → 解除 → 赤点滅で待機」が成立する。

### 5. `ComboTracker` のコンボ維持

`IdleState` に入らなくなるので `RequestReset()` は呼ばれなくなるが、
**致死打の直前に開始済みだった0.4秒リセットタイマー**が猶予中に発火してしまう。明示的に保留する。

```csharp
private bool _resetHold;

public void SetResetHold(bool hold)
{
    _resetHold = hold;
    if (hold) enabled = false;      // 進行中のリセットタイマーを打ち切る
}

public void RequestReset()
{
    if (_resetHold) { enabled = false; return; }
    /* 以下、現行どおり */
}

public void ReleaseResetHoldAndReset()
{
    _resetHold = false;
    CommitReset();                  // OnAnyComboChanged(0) を発火
}
```

**イベント順序の確認**（`Die()` 内、すべて同一フレーム）：

1. `OnAnyEnemyDied` → `GameplayResultTracker.HandleEnemyDied`
   - `enemy.ComboTracker.CurrentCombo` は**まだ維持されている**ので、正しいコンボ数で撃破処理が走る
   - `PublishComboEnded(defeatedCombo)` が `OnComboEnded` を発火 → `ComboDisplay` がサマリを予約（0.05秒後）
2. `ReleaseResetHoldAndReset()` → `OnAnyComboChanged(0)`
   - `GameplayResultTracker.HandleComboChanged(0)` → `PublishComboEnded()` は
     `_lastActiveCombo` が既に0のため `endedCombo < 2` となり**二重発火しない**（`GameplayResultTracker.cs:245`）
   - `ComboDisplay.HandleComboChanged(0)` → `StartHideCountdown()` のみ

→ COMBO BONUS と DEFEAT が従来どおり1枚にまとまる。

### 6. スコア加算（`GameplayResultTracker`）

```csharp
public enum ScoreGainType
{
    ComboHit,
    EnemyDefeat,
    ElementReaction,
    Overkill,          // ← 追加
}
```

`HandleEnemyDied` の末尾（`PublishComboEnded` の前）にオーバーキル加算を挿入する。

```csharp
int overkillDamage = enemy != null ? enemy.OverkillDamage : 0;
if (overkillDamage > 0)                                       // 決定11
{
    int bonus = Mathf.RoundToInt(overkillDamage * OverkillSettings.Resolve().BonusMultiplier);
    _totalScore += bonus;
    OnScoreAdded?.Invoke(bonus, ScoreGainType.Overkill);
}
```

- 決定8のとおり、猶予中のヒットで入る**通常のコンボスコアは無改修**（`HandleComboChanged` 経由でそのまま入る）。
- 決定7のとおり上限なし。`OverkillSettings` の倍率を下げれば後から調整できる。

### 7. メッセージ表示（`ComboDisplay`）

決定10・12：**COMBO BONUS / DEFEAT の約0.6秒後に、集約した OVERKILL を単独表示**する。

```
［0.05秒後］          ［0.65秒後に差し替え］
COMBO                 OVERKILL
BONUS!  5 HIT x20     BONUS!!      +840
DEFEAT  x1   +100
```

既存の `ElementReaction` と同じ枠組みで実装する。

```csharp
[SerializeField, Min(0f)] private float _overkillSummaryDelay = 0.6f;
[SerializeField] private Color _overkillLabelColor = new Color(1f, 0.30f, 0.30f, 1f);
[SerializeField] private Color _overkillValueColor = new Color(1f, 0.86f, 0.30f, 1f);

private int   _pendingOverkillScore;
private Tween _overkillFlushTween;

private void HandleScoreAdded(int score, ScoreGainType type)
{
    if (type == ScoreGainType.ElementReaction) { PlayElementReactionSummary(score); return; }
    if (type != ScoreGainType.Overkill) return;

    _pendingOverkillScore += score;              // 決定12: 同時死亡は合算
    ScheduleOverkillSummary();
}

private void ScheduleOverkillSummary()
{
    if (_overkillFlushTween != null && _overkillFlushTween.IsActive()) return;   // ScheduleResultSummary と同じ作法
    _overkillFlushTween = DOVirtual.DelayedCall(_overkillSummaryDelay + 0.05f, PlayOverkillSummary)
        .SetUpdate(true).SetLink(gameObject);
}

private void PlayOverkillSummary()
{
    if (_pendingOverkillScore <= 0) return;
    /* PlayElementReactionSummary と同じ前処理（EnsureRichTextStyle / EnsureMultiplierText / ApplyHudLayout） */
    _comboText.text      = "OVERKILL\nBONUS!!";
    _multiplierText.text = $"+{_pendingOverkillScore:N0}";
    _comboText.color      = _overkillLabelColor;
    _multiplierText.color = _overkillValueColor;
    SetVisible(true);
    PlayReveal(5);                                // 高コンボ扱いで強めのリビール＋横パンチ
    if (_enableConfetti) SpawnConfetti(GetConfettiBurstCount(6), 6);
    PlayOverkillSound();                          // 決定19: SO 未設定なら無音
    _hideTimer = Mathf.Max(_hideTimer, _resultSummaryHoldDuration);
    _pendingOverkillScore = 0;
}
```

`OnDisable` / `KillTweens` に `_overkillFlushTween?.Kill()` を追加する。

### 8. 赤点滅の描画（`EnemyVFX`）

`MaterialPropertyBlock` の所有者を分散させないため、**新規コンポーネントは作らず `EnemyVFX` に追加する**。

```csharp
private Coroutine _deathGraceCoroutine;

// Awake で購読
_enemy.OnDeathGraceBegan += StartDeathGraceBlink;

private IEnumerator DeathGraceBlinkRoutine()
{
    OverkillSettings settings = OverkillSettings.Resolve();
    float t = 0f;
    while (true)
    {
        // 被弾フラッシュ中は MPB を譲り、終わり次第ループを再開する
        if (_flashCoroutine != null) { yield return null; continue; }

        t += Time.unscaledDeltaTime;
        float wave = 0.5f + 0.5f * Mathf.Sin(t / settings.BlinkCycleDuration * Mathf.PI * 2f);
        ApplyFlash(settings.BlinkColor,
                   Mathf.Lerp(settings.BlinkMinEmission, settings.BlinkMaxEmission, wave));
        yield return null;
    }
}
```

- 決定13：一定周期。`BlinkCycleDuration`（既定0.28秒）で正弦波。残り時間による加速はしない。
- 決定14：`FlashRoutine` の**猶予中だけ** `_flashPeakColor` / `_flashAfterglowColor` を
  SO の `HitFlashColor` / `HitFlashEmission`（赤・高輝度）に差し替える。白フラッシュは出さない。
  `FlashRoutine` 末尾の `RestoreOriginal()` は猶予中はスキップし、点滅ループへ即座に戻す。
- ひしゃげモーション（`HitReactionRoutine`）と水色残像（`EnemyAfterimageVFX`）は**据え置き**。
  決定14は「白フラッシュ→赤フラッシュ」の差し替えであり、ヒットの手応え自体は落とさない。
- 属性オーバーレイ（`EnemyElementStatusOverlay`）はシェルを重ねる別方式のため MPB の衝突は起きない。
- コルーチンは `Die()` による `Destroy` で自然に止まる。`OnDisable` の `RestoreOriginal()` は現行のまま。

### 9. 設定 SO（`OverkillSettings`）

`EnemyAfterimageSettings` / `ComboDamageTable` と同じく、**`Resources` 直下のアセット1つを単一情報源**とし、
static キャッシュ付きの `Resolve()` で解決する。見つからない場合は警告を出し、
**組み込みの既定値インスタンスにフォールバックして機能は動かす**（演出SOと違い、無いとゲームが壊れるため）。

| フィールド | 既定値 | 用途 |
|---|---|---|
| `_deathGraceDuration` | `2.0` | 死亡猶予秒数。トラップ被弾でこの値に戻る |
| `_bonusMultiplier` | `2.0` | 超過ダメージ → スコアの倍率（上限なし） |
| `_blinkColor` | `(1, 0.15, 0.15)` | 赤点滅の色 |
| `_blinkCycleDuration` | `0.28` | 点滅1周期の秒数 |
| `_blinkMinEmission` / `_blinkMaxEmission` | `0.6` / `3.0` | 点滅の輝度レンジ |
| `_hitFlashColor` | `(1, 0.1, 0.1)` | 猶予中の被弾フラッシュ色 |
| `_hitFlashEmission` | `6.0` | 同上の輝度（通常の白フラッシュより強く） |
| `_bonusSe` | `null` | OVERKILL BONUS の効果音（未設定なら無音） |
| `_bonusSeVolume` | `1.0` | 同上の音量 |

---

## 実装ステップ

各ステップ末尾でコンパイルを通し、1ステップ1コミットを想定する（ブランチ：`feature/add_overkill`）。

| # | 内容 | 単体で確認できること |
|---|---|---|
| 1 | `OverkillSettings.cs` ＋ `Resources/OverkillSettings.asset` を作成 | Inspector に既定値が並ぶ |
| 2 | `DyingState.cs` 追加、`EnemyController.CreateStates()` で生成、`NeutralState` 追加 | コンパイル通過（まだ誰も遷移しない） |
| 3 | `LaunchedState` / `StunnedState` の復帰先を `NeutralState` に変更 | 通常時の挙動が変わらないこと |
| 4 | `ComboTracker` にリセット保留を追加 | 通常時のコンボが変わらないこと |
| 5 | `EnemyController` に猶予状態・超過蓄積・`Die` 遅延を実装 | **敵がトラップ致死打で猶予秒数だけ生き残り、追撃で延長される** |
| 6 | `EnemyVFX` に赤点滅と赤フラッシュ差し替えを実装 | 見た目で猶予状態が判別できる |
| 7 | `GameplayResultTracker` に `Overkill` 加算を実装 | F9 のログでスコアが伸びる |
| 8 | `ComboDisplay` に OVERKILL 表示を実装 | メッセージが0.6秒後に差し替わる |
| 9 | 実機プレイで数値調整（猶予秒数・倍率・点滅周期） | SO の値のみ変更 |

---

## 検証結果

`VisualTestScene` の Play モードで、`EnemyController` の API を直接叩いて確認済み（2026-08-05）。
コンパイルは全変更ファイルで **エラー0**。

| # | 項目 | 結果 |
|---|---|---|
| 1 | トラップ致死打で即死せず猶予に入る | ✅ `IsDead=False / IsDying=True / HpRatio=0 / state=DyingState` |
| 2 | 致死打の超過は数えない | ✅ 猶予突入直後の `OverkillDamage=0` |
| 3 | 猶予中の追撃で超過が積まれる | ✅ 100ダメージ×3発（コンボ2/3/4、倍率1.4/1.7/1.9）で `140→310→500`。手計算と一致 |
| 4 | 非トラップは猶予も超過も動かさない | ✅ スパイク相当・DoT相当を2発当てても `500` のまま |
| 5 | **猶予リセット** | ✅ 1秒間隔で4回追撃 → `t=2.00`, `t=3.00` 時点で生存。最終被弾 `t=3.00` の約2秒後 `t=5.06` に死亡（※この計測時の猶予秒数は 2.0。その後 1.2 に調整済み） |
| 6 | 猶予中もコンボが維持される | ✅ 猶予中ずっと `combo` が増加し続け、0.4秒のリセットで0に落ちない（`combo=5` まで確認） |
| 7 | オーバーキルボーナスの加算 | ✅ 超過355 → `+710`（2.0倍）。総スコアが手計算 `2620` と完全一致 |
| 8 | メッセージ表示 | ✅ HUD が `ComboText="OVERKILL\nBONUS!!"` / `ComboMultiplierText="+710"` |
| 9 | 超過0のとき OVERKILL を出さない | ✅ 追撃なしで倒した敵ではスコアも表示も発生せず（撃破100のみ） |
| 10 | 非トラップ致死は従来どおり即死 | ✅ `IsDead=True / IsDying=False` |
| 11 | `MetalSlimeController`（派生クラス） | ✅ `IsDying=True / state=DyingState`。`base.CreateStates()` 経由で `DyingState` が生成される |
| 12 | 拘束からの復帰先 | ✅ `ForceStun(0.5)` → `StunnedState` → 0.8秒後 `DyingState`（`IdleState` に戻らない） |
| 13 | Play 中の新規エラー | ✅ なし（既存の `DecoyHUDDisplay` の UISprite 読み込みエラー2件のみ） |
| 14 | **致死打と同時の吹っ飛ばしが打ち消されない** | ✅ SpringTrap と同じ順序（吹っ飛ばし→致死ダメージ）で 3.49m 飛行し、着地後に `DyingState`。※下記の不具合修正を参照 |
| 15 | 予約スタン経由の復帰チェーン | ✅ `LaunchedState`(1.32s) → `StunnedState`(0.6s) → `DyingState` |

### 修正した不具合：致死打で吹っ飛びが打ち消される（2026-08-05）

初版の `BeginDeathGrace()` は無条件に `StateMachine.ChangeState(DyingState)` を実行していた。
ところが**吹っ飛ばし系トラップの大半は `BeginExternalMovement` を呼んでから `TakeDamage` を呼ぶ**
（`SpringTrap.cs:84→87`、`BombTrapAnimated.cs:86→89`、`MagicPunchTrap.cs:118→122`、
`ArrowTrap` / `CrossbowTrap` / `DynamiteTrap` / `SpikeController` も同様。逆順は `HoeTrap` のみ）。

そのため致死打の瞬間に、始まったばかりの `LaunchedState` が `DyingState` に上書きされ、
**敵がその場に固まって次のトラップまで届かない**（＝コンボが繋がらない）状態になっていた。

修正：吹っ飛び中・拘束中は状態を奪わず、`NeutralState` 経由で `DyingState` へ戻す。

```csharp
bool isExternallyDriven =
    StateMachine.CurrentState == LaunchedState ||
    StateMachine.CurrentState == StunnedState;

if (!isExternallyDriven)
{
    StateMachine.ChangeState(DyingState);
}
```

### 修正した不具合：元から赤い敵で点滅が見えない（2026-08-05）

初版は「ベース色を点滅色（赤）で塗りつぶし、Emission だけを 0.6〜3.0 で脈動させる」実装だった。
これは色相を差し替える方式のため、**元から赤い敵では何も変化して見えない**。

| 敵 | ベース色 | 初版での見え方 |
|---|---|---|
| SlimeBlue / KingSlime | (0.25, 0.38, 0.91) 青 | 赤くなるので分かる |
| **FireChargerSlime** | **(0.91, 0.10, 0.12) 赤** | **点滅色 (1, 0.15, 0.15) とほぼ同一で不可視** |
| MetalSlime | (0.62, 0.69, 0.74) 明るいグレー | 赤くなるので分かる |

代案として「白点滅」も検討したが、白 (1,1,1) は MetalSlime の明るいグレーに対してコントラストが弱く、
問題を別の敵へ移すだけになる。加えて通常時の被弾フラッシュが既に白（`_flashPeakColor`）で意味が衝突する。

修正：**色相の差し替えではなく明度の往復**にした。低位相はその敵の元の色を暗く落とし
（`_blinkDarkFactor = 0.28`）、高位相で点滅色（赤）＋強発光にする。
明度差は色相に依存しないため、ベース色が何色の敵でも点滅として読める。

実測（FireChargerSlime）：`(0.254, 0.029, 0.034)` ⇔ `(1.000, 0.150, 0.150)`、輝度差 **0.254**（修正前は実質0）。

`EnemyVFX` は `CacheRenderers()` で Renderer ごとの元の基本色（`_BaseColor` / `_Color`）を保持し、
`ApplyDeathGraceBlink()` が Renderer 単位で暗い側の色を作る。

### 修正した不具合：属性反応のコンボで即死する（2026-08-05）

油＋炎のトラップコンボ（炎上反応）で倒すと、猶予に入らず即死していた。
原因は反応由来のダメージが `fromTrap: false`（既定値）で `TakeDamage` を呼んでいたこと。

- `EnemyBurningEffect.cs:79` バーストダメージ（70）
- `ElectrocutionReactionDefinition.cs:77` 感電の追撃ダメージ（22）

反応は**トラップが引き起こしたもの**なので、元の攻撃がトラップ由来ならこれらもトラップ扱いにするのが筋。
`ElementalHitContext.FromTrap` に元の攻撃の由来が入っており、`EnemyElementStatus.cs:121` が
`reaction.Execute(_enemy, context)` で反応へ渡しているので、これを引き継ぐ。

なお**感電の連鎖先への攻撃（`ElectrocutionReactionDefinition.cs:116`）は元から
`context.FromTrap` を渡しており、最初の対象だけが例外**になっていた。今回で揃った。

| ダメージ源 | 扱い | 理由 |
|---|---|---|
| 炎上の発動バースト | **トラップ扱い**（猶予突入・リセット・超過加算） | 油＋炎のトラップコンボの結果そのもの |
| 感電の追撃・連鎖 | **トラップ扱い** | 同上。連鎖先とルールを揃える |
| 炎上の毎秒 DoT | **従来どおり非トラップ** | トラップ扱いにすると毎tickで猶予がリセットされ、燃えている間（5秒）敵が死ななくなる。プレイヤーが何もしなくても超過が溜まってしまう |

`IgniteReactionDefinition` は `Execute(target, context)` を override するようにし、
`EnemyBurningEffect.Begin` へ `fromTrap` を渡す（バーストのみに適用、DoT には渡さない）。

検証（Play モード実測）：

- 油→炎のバースト（70）が致死打 → `IsDead=False / IsDying=True / state=DyingState`、属性状態は Fire へ遷移
- 猶予中に反応が起きた場合もバースト分が超過ダメージに乗る（実測 72）
- DoT は猶予を延ばさない（猶予1.2秒に対し **t=1.58 で死亡**。延びていれば約6秒になる）
- 水→電気の追撃（22）が致死打 → `IsDying=True`

### コードレビュー対応（2026-08-05）

| 指摘 | 対応 |
|---|---|
| **無効化された `EnemyController` に致死打が当たると猶予のまま永久に死なない** | 猶予のカウントダウンが `Update()` 依存のため。`BeginDeathGrace()` で `enabled = true` にした。チュートリアルは演出のために `EnemyController` を止める（`TutorialEnemyPathDriver.cs:28`、`TutorialController.cs:709`）ので実在する経路。<br>検証：`enabled=false` の敵に致死打 → `enabled=True` になり **t=1.24 で死亡** |
| **`ScoreGainType.Overkill` で「+N」ポップアップが二重に出る** | `ScoreDisplay.HandleScoreAdded` が `EnemyDefeat` / `ElementReaction` だけを抑制していた。`Overkill` も抑制対象に追加。<br>検証：超過1000点の加算後もポップアップは直前の `+100` のままで `+1000` は出ない |
| **`DeathGraceBlinkRoutine` が `while(true)` で止まらない** | ループ条件を `_enemy.IsDying` にし、終了時に `RestoreOriginal()` と `_deathGraceCoroutine = null` を行うようにした（被弾フラッシュ実行中はそちらの復元に任せる）。<br>検証：猶予中に `InitializeHealth()` で使い回すと `HasPropertyBlock()` が **False** に戻る |
| **プラン文書の猶予秒数が「2秒」のまま** | 既定値が 1.2 秒に変わっているため、固定値の記述をやめて「猶予秒数」と呼び、既定値と設定場所を冒頭に明記した。過去の計測値には当時の設定値を注記 |

### 実機プレイでの残り確認項目（目視・体感が必要なもの）

1. **赤点滅の見え方**：周期0.28秒・輝度0.6〜3.0が速すぎ／弱すぎないか。
2. **猶予中の被弾フラッシュ**：白ではなく赤で出ているか。点滅が途切れて見えないか。
3. **メッセージの間**：`COMBO BONUS / DEFEAT` → 0.6秒後の `OVERKILL BONUS!!` への差し替えが慌ただしくないか。
4. **無害化**：赤点滅中の敵にプレイヤーが接触してもダメージを受けないこと。押し合いはできること。
5. **吹っ飛ばし**：スプリングで飛ばした赤点滅中の敵が、着地後に動き出さないこと。
6. **同時死亡**：ダイナマイトで複数体を巻き込み、OVERKILL が1回に合算表示されること。
7. **ポーズ／会話**：インベントリ表示中・メッセージ中に猶予タイマーが止まること。
8. **ボス**：ボスをトラップで倒し、猶予ぶん遅れてリザルトが開くこと。
9. **チュートリアル**：撃破待ちの進行が猶予ぶん遅れても破綻しないこと。
10. **HPバー**：赤点滅中もHPバーが空のまま表示され、死亡時に既存のフェードが走ること。
11. **電撃トラップ**：範囲内に留まった敵の猶予が延び続けないか（下記リスク欄を参照）。

---

## 既知の副作用・リスク

| 内容 | 影響と扱い |
|---|---|
| **`ElectricTrap` の継続ダメージで猶予が無限に伸びる可能性** | 電撃の範囲内に留まる限り猶予がリセットされ続ける。仕様（トラップコンボが続く限り死なない）どおりではあるが、**プレイヤーの操作なしに無限延長される点が他トラップと異なる**。Play で確認し、問題があれば「同一トラップからの連続リセットに最小間隔を設ける」を追加検討する |
| **死亡起点の演出・処理がすべて猶予秒数ぶん遅れる** | `EnemyTrapDropper`（トラップドロップ）、`PlayerFaceFeedback`（撃破時の顔）、`DefeatBoss`（リザルト）、`TutorialController` の撃破待ち。いずれも `OnDied` 購読で、遅延しても破綻しないことを確認済み。**チュートリアルの撃破待ちだけは Play で要確認** |
| **HUD のコンボ数が最大で猶予秒数ぶん出っぱなしになる** | 決定9の必然的な帰結。ユーザー了承済み |
| **`ComboDisplay` に3つ目の遅延Tween が増える** | `_resultFlushTween` / `_overkillFlushTween` の競合。OVERKILL 側を後発で必ず上書きさせるため、遅延を `_overkillSummaryDelay + 0.05f` としてサマリより確実に後に置く |
| **スコアの二重の伸び** | 超過ダメージがコンボ倍率込み（決定6）＋通常のコンボスコアも入る（決定8）ため、長いコンボでスコアが急伸する。上限は設けない決定（決定7）だが、SO の倍率で後から絞れる |
| **`MetalSlimeController`（`EnemyController` 派生）** | `IsActivationTargetInRange` と `CreateStates` のみオーバーライドしており、`TakeDamage` / `Die` は継承。override 側が先頭で `base.CreateStates()` を呼んでいるため `DyingState` も生成される（Play で確認済み） |
| **スパイクは猶予中もコンボだけ加算される** | `SpikeController.OnTriggerEnter` がコンボを増やしてから `TakeDamage` を呼ぶため、赤点滅中の敵がスパイクに触れるとコンボ（＝コンボスコア）だけ伸び、超過ダメージは増えない。ただしスパイクは接触した敵を吹き飛ばす `OnTriggerEnter` 方式なので、居座って連打されることはない |

---

## 前提としたこと（未確認・後から変更可）

- 猶予タイマーは `Time.deltaTime` で進める（ポーズ中は自動停止）。加えて `GameplayLock.IsLocked` の間も止める。
- 赤点滅中の**非トラップダメージは完全に無視**する（猶予・超過・演出のすべてを動かさない）。
  「HPは既に0で削るものが無い」ため、被弾演出だけ出すのは誤解を招くと判断した。
- 猶予中のひしゃげモーションと水色残像は現状維持（決定14はフラッシュ色のみの差し替えと解釈）。
- OVERKILL の文字色・遅延秒数は `ComboDisplay` の `SerializeField` に置く（見た目の調整であり、
  ゲームルールの設定ではないため SO には入れない）。
