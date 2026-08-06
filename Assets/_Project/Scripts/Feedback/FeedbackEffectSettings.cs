using UnityEngine;

/// <summary>
/// ヒットエフェクトの「強調」設定をまとめた ScriptableObject。
///
/// <see cref="FeedbackCue.ApplyHitEmphasis"/> が有効な Cue のパーティクルに対し、
/// 生成した瞬間だけ倍率を掛ける。プレハブやマテリアルには一切手を入れない。
///
/// この方式を採る理由：
/// - エフェクトのプレハブは複数の Cue で共有されている
///   （ToonPunchHeavy_copy は FC_Enemy_Damage / FC_Trap_ArrowHit / FC_Trap_OilArrowHit が共用）
/// - マテリアル（triangle_soft_ADD、glow1_ADD など）は Epic Toon FX 全体の共有物
/// いずれも直接編集すると無関係な演出まで巻き込むため、生成時に適用する形にしている。
/// 値を変えたいときはこのアセット1つを触ればよい。
/// </summary>
[CreateAssetMenu(
    fileName = "FeedbackEffectSettings",
    menuName = "TrapCollector/Feedback/Feedback Effect Settings")]
public class FeedbackEffectSettings : ScriptableObject
{
    // Resources 直下のアセット名（拡張子なし）。
    private const string ResourceName = "FeedbackEffectSettings";

    private static FeedbackEffectSettings _instance;

    [Header("大きさ")]
    // ルートの localScale に掛ける倍率。
    // 対象パーティクルはすべて scalingMode = Hierarchy のため、これで粒そのものが拡大される。
    [SerializeField] [Min(0.01f)] private float _scaleMultiplier = 4f;

    [Header("見え方")]
    // アルファに掛ける倍率（1を超える分は 1 で頭打ち）。
    // 半透明のパーツ（CrossbowHit の Ring = 0.588 など）を不透明側へ寄せる。
    [SerializeField] [Range(1f, 8f)] private float _opacityBoost = 2f;

    // RGB に掛ける倍率。加算合成（_ADD）のパーツは「明るさ＝濃さ」なので、
    // 明るい床の上で飛んでしまう場合はここを上げると輪郭が出る。
    [SerializeField] [Range(1f, 4f)] private float _brightnessBoost = 1f;

    // 寿命に掛ける倍率。対象エフェクトは 0.15〜0.8 秒と短く、
    // 「一瞬すぎて薄く見える」場合はここを上げるのが一番効く。
    [SerializeField] [Range(0.5f, 4f)] private float _lifetimeMultiplier = 1f;

    public float ScaleMultiplier => _scaleMultiplier;
    public float OpacityBoost => _opacityBoost;
    public float BrightnessBoost => _brightnessBoost;
    public float LifetimeMultiplier => _lifetimeMultiplier;

    /// <summary>
    /// 共有設定を Resources から解決する。
    /// 見つからない場合は警告のうえ、既定値のインスタンスへフォールバックする。
    /// </summary>
    public static FeedbackEffectSettings Resolve()
    {
        // Unity の「破棄済みオブジェクトは null 相当」に合わせ、参照ではなく == null で判定する。
        if (_instance != null)
        {
            return _instance;
        }

        _instance = Resources.Load<FeedbackEffectSettings>(ResourceName);

        if (_instance == null)
        {
            Debug.LogWarning(
                $"[FeedbackEffectSettings] Resources/{ResourceName} が見つかりません。既定値で動作します。"
            );

            _instance = CreateInstance<FeedbackEffectSettings>();
            _instance.hideFlags = HideFlags.HideAndDontSave;
        }

        return _instance;
    }
}
