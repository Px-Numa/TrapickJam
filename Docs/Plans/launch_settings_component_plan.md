# 吹っ飛ばしパラメータの LaunchSettings コンポーネント化プラン（案B）

## 目的
1. **新しいトラップへの予告線対応を「コンポーネントのドラッグ＆ドロップ」だけで完結させる。**
2. 予告線＝実挙動の一致保証（`BuildLaunchMovement` 共通化）を維持したまま、
   ArrowTrap / BombTrap に重複していた `BuildLaunchMovement` を1箇所に集約する。

※ DynamiteTrap の円状（放射状）プレビューは**本プランの対象外**（後日別プランで実装）。

## 対象ファイル
| 種別 | ファイル | 内容 |
|---|---|---|
| 新規 | `Assets/_Project/Scripts/Trap/LaunchSettings.cs` | パラメータ保持＋`ILaunchPreviewProvider` 実装の中核 |
| 変更 | `Assets/_Project/Scripts/Trap/ArrowTrap.cs` | 飛翔パラメータ・重複メソッドを削除し LaunchSettings 参照に |
| 変更 | `Assets/_Project/Scripts/Trap/BombTrap.cs` | 同上（`_minAirTime` も移管） |
| 変更（コメントのみ） | `Assets/_Project/Scripts/Trap/ILaunchPreviewProvider.cs` | 「LaunchSettings を D&D するだけで対応」の説明に更新 |
| 変更（コメントのみ） | `Assets/_Project/Scripts/Trap/LaunchMovement.cs` | 生成元の説明を LaunchSettings 経由に更新 |
| Prefab（MCP） | 下記「値移行表」の8ファイル | LaunchSettings 追加＋現在値の転記 |

## 現状のアーキテクチャ（読み込み結果）
- `TrapPlacementController.cs:265` が `_selectedTrap.GetComponentInChildren<ILaunchPreviewProvider>(true)`
  で予告線の距離提供者を探す → **検出側は無変更で LaunchSettings に自動対応**。
- ArrowTrap / BombTrap は同一実装の `BuildLaunchMovement()` を各自持つ（重複）。
- トラップスクリプトと `TrapInstance` は**同じルート GameObject** に付いている
  （ArrowTrap.prefab の YAML で確認）→ LaunchSettings も同じ GameObject に追加する。
- 外部参照：ArrowTrap / BombTrap の型・メンバーを参照する他スクリプトは**なし**（grep 済み、コメント言及のみ）。
- シーンへの値焼き込み：**なし**（全 .unity を grep 済み。トラップは実行時にプレハブから生成される）。
- プレビュー用 Prefab（`Preview/*.prefab`）にトラップスクリプトは**含まれない**（grep 済み）。

## 設計

### 新規: LaunchSettings（MonoBehaviour, ILaunchPreviewProvider 実装）
```csharp
[DisallowMultipleComponent]
public class LaunchSettings : MonoBehaviour, ILaunchPreviewProvider
{
    [SerializeField] private float _launchAngleDeg = 0f; // 縦方向角度（度）：0=水平、90=真上
    [SerializeField] private float _initialSpeed = 13f;  // 初速
    [SerializeField] private float _deceleration = 0f;   // 水平減速度（0 なら等速）
    [SerializeField] private float _terminalSpeed = 0f;  // 終端速度（Deceleration>0 のとき有効）
    [SerializeField] private float _minAirTime = 0f;     // 最低滞空時間（秒）

    public float MinAirTime { get { return _minAirTime; } }

    // 実発動と予告線の両方がここを通る（一致保証の単一情報源）
    public LaunchMovement BuildLaunchMovement() { /* 現 ArrowTrap.BuildLaunchMovement と同一。
                                                     forward は自身の transform（トラップと同一 GameObject）から取る */ }

    // ILaunchPreviewProvider 実装
    public float GetPredictedLaunchDistance()
    {
        return BuildLaunchMovement().PredictHorizontalDistance(EnemyController.Gravity, _minAirTime);
    }
}
```

### ArrowTrap / BombTrap の変更
- `ILaunchPreviewProvider` の実装を**外す**（LaunchSettings 側が担う。二重検出防止）。
- 飛翔パラメータ4種（＋Bomb の `_minAirTime`）と `BuildLaunchMovement()`・
  `GetPredictedLaunchDistance()` を**削除**。`_damage`・`_stunDuration`・エフェクト参照は残す。
- `Awake` で `_launchSettings = GetComponent<LaunchSettings>()` をキャッシュ。
  null なら日本語の `Debug.LogError`（アタッチ忘れの早期発見）。
- `OnTriggerEnter` は `_launchSettings.BuildLaunchMovement()` と
  `BeginExternalMovement(movement, _launchSettings.MinAirTime)` を使用。
  `_launchSettings == null` の場合は**発動させず return**（設定ミスを隠して中途半端に動かさない）。
  - ArrowTrap は従来 minAirTime を渡していなかった（既定0）が、LaunchSettings の既定値 0 を渡すため**挙動不変**。

### RequireComponent(typeof(LaunchSettings)) を使わない理由（重要）
`TrapGhostPreview.StripNonVisualComponents()`（TrapGhostPreview.cs:145）はプレビュー複製から
全 MonoBehaviour を `GetComponentsInChildren` の**列挙順に `DestroyImmediate`** する。
RequireComponent で LaunchSettings に依存させると、コンポーネント並び順によっては
「依存元より先に依存先を破棄」となり Unity が破棄を拒否（エラーログ＋残留）する。
→ Awake の null チェック＋エラーログ方式なら破棄順に依存せず安全。

## 値移行表（Prefab への LaunchSettings 追加時に設定する値）

| Prefab | angle | speed | decel | terminal | minAirTime |
|---|---|---|---|---|---|
| Prefabs/Trap/ArrowTrap | 0 | 13 | 18 | 0 | 0 |
| Prefabs/Trap/ArrowTrap_Fire | 0 | 13 | 18 | 0 | 0 |
| Prefabs/Trap/ArrowTrap_Water | 0 | 13 | 18 | 0 | 0 |
| Prefabs/Trap/BombTrap | 88 | 20 | 0 | 0 | 0.3 |
| Tests/Shindo/ArrowTrap | **20** | 13 | 18 | 0 | 0 |
| Tests/Shindo/ArrowTrap_Fire | **20** | 13 | 18 | 0 | 0 |
| Tests/Shindo/ArrowTrap_Water | **20** | 13 | 18 | 0 | 0 |
| Tests/Shindo/BombTrap | 88 | 20 | 0 | 0 | 0.3 |

- Tests/Shindo は進藤氏のテスト資産だが、独立プレハブ（Variant ではない）のため
  スクリプト変更の影響を受ける。**angle 20 という本体と異なる値**が焼き込まれており、
  挙動維持のため移行対象に含める。
- 移行後、旧フィールド値は YAML に残留するが Unity は未知フィールドを無視するため無害
  （プレハブ保存時に自動除去される）。

## 実装ステップ
1. `LaunchSettings.cs` を新規作成。
2. `ArrowTrap.cs`・`BombTrap.cs` を上記設計どおり改修。
3. `ILaunchPreviewProvider.cs`・`LaunchMovement.cs` のコメントを実態に合わせ更新。
4. コンパイル確認（Unity 未接続の間は Unity 同梱 Roslyn で構文確認、接続後に本確認）。
5. **MCP 接続先の確認**：`mcpforunity://instances` → GitHub クローン
   （`C:/Users/takahashi/Documents/GitHub/TrapCollector`）の Unity に `set_active_instance` で固定。
   `Application.dataPath` ガードで誤爆防止（TrapCollector_B に書き込まない）。
6. MCP（execute_code / manage_components）で8プレハブに LaunchSettings を追加し、
   値移行表どおり設定して保存。
7. コンパイルエラー・Console 警告の確認（`read_console`）。

## 検証項目（プレイモード）
- [ ] ArrowTrap の予告線長が従来どおり（約 4.2〜4.7m）で、実際の吹っ飛び距離と一致する。
- [ ] BombTrap の予告線長が従来どおり（1.40m）で、着地位置と一致する。
- [ ] ArrowTrap_Fire / _Water も同様に動作する（属性ダメージも従来どおり）。
- [ ] LaunchSettings を外したトラップで、日本語エラーログが出て発動しない（安全側動作）。
- [ ] 設置プレビュー（ゴースト）生成時に Console にエラーが出ない（StripNonVisualComponents）。
- [ ] Tests/Shindo のプレハブが角度 20° の山なり吹っ飛びを維持している。

## 将来の拡張メモ
- DynamiteTrap の円状プレビュー：`ILaunchPreviewProvider` に形状種別を足すか、
  円用の別インターフェース＋`KnockbackPredictionLine` の円デカール対応で実現（別プラン）。
- CLAUDE.md の「トラップの追加」節に「吹っ飛ばし系は LaunchSettings を D&D」の一文を
  追記するとオンボーディングが楽になる（本プラン完了後に提案）。
