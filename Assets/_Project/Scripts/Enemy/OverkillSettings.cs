using UnityEngine;

/// <summary>
/// オーバーキルシステム（HP0後の死亡猶予とボーナススコア）の設定をまとめた ScriptableObject。
///
/// 猶予時間・ボーナス倍率・赤点滅の見た目を、敵プレハブではなくこのアセット1つに集約する。
/// 敵プレハブごとに値を持たせると重複・ドリフトの原因になるため、
/// Resources 配下のこのアセットを単一情報源とし、<see cref="Resolve"/> 経由で読み込む
/// （EnemyAfterimageSettings / ComboDamageTable と同じ方式）。配置は Resources 直下とすること。
///
/// 演出専用の設定と違い、これが無いと死亡猶予そのものが成立しないため、
/// アセットが見つからない場合は警告のうえ既定値のインスタンスへフォールバックして機能は動かす。
/// </summary>
[CreateAssetMenu(
    fileName = "OverkillSettings",
    menuName = "TrapCollector/Enemy/Overkill Settings")]
public class OverkillSettings : ScriptableObject
{
    // Resources 直下のアセット名（拡張子なし）。
    private const string ResourceName = "OverkillSettings";

    private static OverkillSettings _instance;

    [Header("死亡猶予")]
    // HP が 0 になってから実際に死亡するまでの秒数。
    // 猶予中にトラップへ被弾すると、この値まで戻る（延長ではなくリセット）。
    [SerializeField] [Min(0.01f)] private float _deathGraceDuration = 2.0f;

    [Header("スコア")]
    // 超過ダメージ（猶予中にトラップで与えた最終ダメージの合計）に掛けてスコアにする倍率。上限は設けない。
    [SerializeField] [Min(0f)] private float _bonusMultiplier = 2.0f;

    [Header("赤点滅")]
    // 点滅の高位相（明るい側）で敵を染める色。
    [SerializeField] private Color _blinkColor = new Color(1f, 0.15f, 0.15f, 1f);
    // 点滅の低位相（暗い側）で、敵の「元の色」に掛ける明度。
    //
    // 高位相の色だけを塗り替える方式にすると、元から赤い敵（FireChargerSlime = (0.91, 0.10, 0.12)）では
    // 色が変わらず点滅がまったく見えなくなる。低位相で元の色を暗く落とすことで、
    // 色相ではなく「明度の往復」で点滅を伝える。これはベース色が何色の敵でも成立する。
    [SerializeField] [Range(0f, 1f)] private float _blinkDarkFactor = 0.28f;
    // 点滅1周期の秒数。残り時間による加速はしない（一定周期）。
    [SerializeField] [Min(0.01f)] private float _blinkCycleDuration = 0.28f;
    // 点滅の輝度レンジ（Emission）。低位相から高位相へ正弦波で往復する。
    [SerializeField] [Min(0f)] private float _blinkMinEmission = 0f;
    [SerializeField] [Min(0f)] private float _blinkMaxEmission = 3.0f;

    [Header("猶予中の被弾フラッシュ")]
    // 猶予中にトラップを食らったときの閃光。通常時の白フラッシュの代わりに使う。
    [SerializeField] private Color _hitFlashColor = new Color(1f, 0.1f, 0.1f, 1f);
    [SerializeField] [Min(0f)] private float _hitFlashEmission = 6.0f;

    [Header("効果音")]
    // OVERKILL BONUS 表示時の効果音。未設定なら無音（後から差せるようにした受け皿）。
    [SerializeField] private AudioClip _bonusSe;
    [SerializeField] [Range(0f, 3f)] private float _bonusSeVolume = 1.0f;

    public float DeathGraceDuration => _deathGraceDuration;
    public float BonusMultiplier => _bonusMultiplier;
    public Color BlinkColor => _blinkColor;
    public float BlinkDarkFactor => _blinkDarkFactor;
    public float BlinkCycleDuration => _blinkCycleDuration;
    public float BlinkMinEmission => _blinkMinEmission;
    public float BlinkMaxEmission => _blinkMaxEmission;
    public Color HitFlashColor => _hitFlashColor;
    public float HitFlashEmission => _hitFlashEmission;
    public AudioClip BonusSe => _bonusSe;
    public float BonusSeVolume => _bonusSeVolume;

    /// <summary>
    /// 共有設定を Resources から解決する（全呼び出し元で1つを共有）。
    /// 見つからない場合は警告を出したうえで、既定値を持つ一時インスタンスを返す。
    /// </summary>
    public static OverkillSettings Resolve()
    {
        // Unity の「破棄済みオブジェクトは null 相当」に合わせ、参照ではなく == null で判定する。
        if (_instance != null)
        {
            return _instance;
        }

        _instance = Resources.Load<OverkillSettings>(ResourceName);

        if (_instance == null)
        {
            Debug.LogWarning(
                $"[OverkillSettings] Resources/{ResourceName} が見つかりません。既定値で動作します。"
            );

            _instance = CreateInstance<OverkillSettings>();
            _instance.hideFlags = HideFlags.HideAndDontSave;
        }

        return _instance;
    }
}
