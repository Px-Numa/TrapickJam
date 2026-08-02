using UnityEngine;

/// <summary>
/// 設置トラップのアウトライン（輪郭線）の色・太さをまとめた ScriptableObject。
///
/// 全トラップの <see cref="TrapOutlineApplier"/> がこのアセット1つを共有参照するため、
/// このアセットを1箇所編集するだけで全トラップの線に反映される。
/// トラップ Prefab ごとに値を持たせるとトラップが増えるたびに設定漏れが起きるため、
/// Resources 配下のこのアセットを単一情報源とし、Resources.Load で読み込む
/// （EnemyAfterimageSettings / ComboDamageTable と同じ方式）。配置は Resources 直下とすること。
///
/// 色は <see cref="TrapInstance.TrapCategory"/> で分ける。既定値は
/// TrapCategoryVisualSettings（ドロップ品の発光色）と揃えてあり、
/// UI・ドロップ・フィールドで「Finish は赤、Move は青」という対応が崩れないようにしている。
/// </summary>
[CreateAssetMenu(
    fileName = "TrapOutlineSettings",
    menuName = "TrapCollector/Trap/Outline Settings")]
public sealed class TrapOutlineSettings : ScriptableObject
{
    // Resources 直下のアセット名。ファイル名を変えるときはここも合わせること。
    private const string ResourceName = "TrapOutlineSettings";

    // Resources.Load は毎回ディスクを探しに行くため、解決結果を静的にキャッシュする。
    // アセットが存在しない場合も「解決済み（結果は null）」として再探索を避ける。
    private static TrapOutlineSettings _cached;
    private static bool _resolved;

    [Header("有効化")]
    [Tooltip("オフにすると線を出さない。効果の比較用。")]
    [SerializeField] private bool _enabled = true;

    [Header("太さ")]
    // ワールド空間のメートル指定。カメラが寄ると太く、引くと細く見える。
    // トラップは 1m 前後の物体なので、大きくしすぎると本体を覆ってしまう。
    [Tooltip("線の太さ（メートル）。0 で線が消える。")]
    [SerializeField, Range(0f, 0.2f)] private float _width = 0.02f;

    [Header("通常時の色（カテゴリ別）")]
    [Tooltip("フィニッシュトラップ（高火力・吹っ飛ばし弱）の線の色。")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _finishColor = new Color(1f, 0.1f, 0.1f, 1f);
    [Tooltip("ムーブトラップ（低火力・吹っ飛ばし強）の線の色。")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _moveColor = new Color(0.1f, 0.35f, 1f, 1f);
    [Tooltip("カテゴリが解決できないときの色。")]
    [ColorUsage(true, true)]
    [SerializeField] private Color _fallbackColor = Color.white;

    [Header("遮蔽時の色")]
    // 壁や柱の裏に隠れているときの色。カテゴリ色へ乗算して作る。
    // 独立した色として持たせるとカテゴリ数だけ設定項目が増えるため、
    // 「カテゴリの識別は保ったまま、遮蔽であることが分かる」係数1つに集約している。
    // 既定はアルファを落として半透明にし、壁の裏が賑やかになりすぎないようにしている。
    [Tooltip("遮蔽時の色を作る係数。カテゴリ色に乗算される。")]
    [SerializeField] private Color _occludedTint = new Color(1f, 1f, 1f, 0.5f);

    public bool Enabled => _enabled;
    public float Width => _width;
    public Color OccludedTint => _occludedTint;

    /// <summary>カテゴリに対応する通常時の線の色を返す。</summary>
    public Color GetColor(TrapInstance.TrapCategory category)
    {
        return category switch
        {
            TrapInstance.TrapCategory.Finish => _finishColor,
            TrapInstance.TrapCategory.Move => _moveColor,
            _ => _fallbackColor
        };
    }

    /// <summary>カテゴリに対応する遮蔽時の線の色を返す。</summary>
    public Color GetOccludedColor(TrapInstance.TrapCategory category)
    {
        return GetColor(category) * _occludedTint;
    }

    /// <summary>
    /// Resources 配下の設定アセットを取得する。見つからない場合は null を返す
    /// （呼び出し側は色の流し込みをスキップする）。
    /// </summary>
    public static TrapOutlineSettings Resolve()
    {
        if (_resolved)
        {
            return _cached;
        }

        _cached = Resources.Load<TrapOutlineSettings>(ResourceName);
        _resolved = true;

        if (_cached == null)
        {
            Debug.LogWarning(
                $"[TrapOutlineSettings] Resources/{ResourceName} が見つからないため、トラップのアウトライン色を設定しません。"
            );
        }

        return _cached;
    }
}
