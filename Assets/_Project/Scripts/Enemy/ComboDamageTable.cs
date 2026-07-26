using UnityEngine;

/// <summary>
/// コンボ数に応じたダメージ倍率を定義する ScriptableObject。
///
/// 倍率はコンボ1で等倍から始まり、コンボが進むごとに増分を加算していく。
/// 序盤の増分（コンボ2・3への上がり幅）は個別指定し、それ以降は一定の増分で伸ばす。
/// 最終的に上限倍率で頭打ちにする。
///
/// 例（既定値）：コンボ1=1.0 / 2=1.4(+0.4) / 3=1.7(+0.3) / 4=1.9(+0.2) / 5=2.1 …上限3.0。
///
/// 敵プレハブごとに値を持たせると重複・ドリフトの原因になるため、
/// このアセット1つを単一情報源とし、Resources から読み込んで共有する
/// （TutorialGuideMessage などと同じ方式）。配置場所は Resources 配下とすること。
/// </summary>
[CreateAssetMenu(
    fileName = "ComboDamageTable",
    menuName = "TrapCollector/Combat/Combo Damage Table")]
public class ComboDamageTable : ScriptableObject
{
    // コンボ1のときの倍率（＝等倍の基準）。
    [SerializeField] [Min(0f)] private float _baseMultiplier = 1.0f;

    // 序盤のコンボごとの増分。要素0がコンボ2への増分、要素1がコンボ3への増分…と対応する。
    // ここで指定した範囲を超えたコンボは _steadyIncrement を使う。
    [SerializeField] private float[] _earlyIncrements = { 0.4f, 0.3f };

    // 序盤の増分指定を使い切ったあと、コンボが1上がるごとに加える一定の増分。
    [SerializeField] [Min(0f)] private float _steadyIncrement = 0.2f;

    // 倍率の上限。これ以上は頭打ちにする。
    [SerializeField] [Min(1f)] private float _maxMultiplier = 3.0f;

    /// <summary>
    /// 指定コンボ数に対応するダメージ倍率を返す。
    /// コンボ1以下は基準倍率（等倍）。上限を超えないようクランプする。
    /// </summary>
    /// <param name="combo">コンボ数（1始まり）。0以下は等倍として扱う。</param>
    public float GetMultiplier(int combo)
    {
        if (combo <= 1)
        {
            return Mathf.Min(_baseMultiplier, _maxMultiplier);
        }

        float multiplier = _baseMultiplier;

        // コンボ2からcomboまで、1段ずつ増分を積み上げる。
        for (int step = 2; step <= combo; step++)
        {
            int incrementIndex = step - 2;

            float increment = _earlyIncrements != null && incrementIndex < _earlyIncrements.Length
                ? _earlyIncrements[incrementIndex]
                : _steadyIncrement;

            multiplier += increment;

            // 上限に達したら以降を計算しても無駄なので打ち切る。
            if (multiplier >= _maxMultiplier)
            {
                return _maxMultiplier;
            }
        }

        return multiplier;
    }
}
