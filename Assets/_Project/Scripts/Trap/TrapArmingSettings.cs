using UnityEngine;

/// <summary>
/// トラップ設置ディレイ（アーミング）で使う共有パラメータをまとめた値オブジェクト。
///
/// 個別パラメータを多数の引数として引き回す代わりに本クラス1つで受け渡すことで、
/// パラメータを追加する際の改修箇所を「フィールド1つの追加」に最小化する
/// （GhostPreviewSettings と同じ設計方針）。
///
/// ここに持たせるのは「全トラップで共通の参照・設定」のみ。
/// トラップ種別ごとに変えたい値（実体化までの秒数など）は
/// <see cref="TrapArmingState"/> 側の SerializeField に置き、Prefab ごとに調整する。
/// マテリアルやレイヤーマスクを全トラップ Prefab に持たせると、
/// 参照切れと値のドリフトが起きやすくなるため。
///
/// struct ではなく class にしているのは、フィールド初期化子で
/// <see cref="CircularProgressGaugeStyle.Placement"/> を既定値として使うため
/// （struct はフィールド初期化子を持てない）。
/// </summary>
[System.Serializable]
public class TrapArmingSettings
{
    [Header("実体化ゲージ")]
    // ゲージの生成元 Prefab。未設定（null）でも CircularProgressGauge.Create が
    // ランタイム生成にフォールバックするため、通常は未設定のままでよい。
    [SerializeField] private CircularProgressGauge _gaugePrefab;

    // ゲージの見た目。既定は「常に水色」の設置ディレイ専用プリセット。
    // ProgressColor と WarningColor に同じ水色が入っているため、進捗が進んでも色が変わらない。
    [SerializeField] private CircularProgressGaugeStyle _gaugeStyle = CircularProgressGaugeStyle.Placement();

    // ゲージが小さすぎ・低すぎで見落とされないための最低値（既存の回収ゲージと同じ値を既定とする）。
    [SerializeField, Min(0.05f)] private float _gaugeMinWorldDiameter = 1.0f;
    [SerializeField, Min(0f)] private float _gaugeMinScreenOffsetY = 84f;

    [Header("実体化時の居座り敵チェック")]
    // 実体化の瞬間にトラップ範囲へ既にいる敵を検出するための対象レイヤー名。
    // LayerMask 型ではなくレイヤー名で持つのは、TrapPlacementController が
    // 8箇所（Systems.prefab と、プレハブ未接続のシーン直置き7箇所）に散在しており、
    // Inspector 設定を必須にすると設定漏れが起きるため。
    // 既存の _placedTrapLayerName / _sensorLayerName と同じ方式に揃えている。
    [SerializeField] private string _enemyLayerName = "Enemy";

    // 解決済みのレイヤーマスク。毎回 GetMask を呼ばないようキャッシュする。
    // 0 は「未解決」を意味する（レイヤーが存在すれば必ず 0 以外になる）。
    private int _cachedEnemyLayerMask;

    // OverlapBoxNonAlloc の結果バッファ長。毎回配列を確保しないための上限値。
    // 同時に1つのトラップへ重なりうる敵の最大数を見込んで設定する。
    [SerializeField, Min(1)] private int _maxOverlapEnemies = 8;

    // 実体化時に鳴らす SE は TrapPlacementController の設置用 FeedbackCue（_placeFeedback）を
    // そのまま流用するため、ここには持たせない。
    // 専用の Cue をここに追加すると、設置音と同じ瞬間に2つの音が重なってしまう。

    public CircularProgressGauge GaugePrefab => _gaugePrefab;

    /// <summary>
    /// ゲージの見た目設定。
    /// Prefab に該当データが無い状態で復元された場合に null になりうるため、
    /// そのときは水色プリセットへフォールバックしてゲージが消えるのを防ぐ。
    /// </summary>
    public CircularProgressGaugeStyle GaugeStyle
    {
        get
        {
            if (_gaugeStyle == null)
            {
                _gaugeStyle = CircularProgressGaugeStyle.Placement();
            }

            return _gaugeStyle;
        }
    }

    public float GaugeMinWorldDiameter => _gaugeMinWorldDiameter;
    public float GaugeMinScreenOffsetY => _gaugeMinScreenOffsetY;

    /// <summary>
    /// 居座り敵チェックで使うレイヤーマスク。レイヤー名から解決してキャッシュする。
    /// レイヤーが存在しない場合は 0（何も検出しない）を返し、設定ミスとして警告する。
    /// </summary>
    public int EnemyLayerMask
    {
        get
        {
            if (_cachedEnemyLayerMask != 0)
            {
                return _cachedEnemyLayerMask;
            }

            int layer = LayerMask.NameToLayer(_enemyLayerName);

            if (layer < 0)
            {
                Debug.LogWarning(
                    $"[TrapArmingSettings] レイヤー '{_enemyLayerName}' が存在しません。" +
                    "実体化時の居座り敵チェックが機能しません。Tags and Layers の設定を確認してください。"
                );

                return 0;
            }

            _cachedEnemyLayerMask = 1 << layer;

            return _cachedEnemyLayerMask;
        }
    }

    public int MaxOverlapEnemies => _maxOverlapEnemies;
}
