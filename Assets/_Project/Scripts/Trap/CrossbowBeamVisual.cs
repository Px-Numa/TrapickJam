using UnityEngine;

// クロスボウの矢の軌跡を表す「光の線」ビジュアル。
// 矢そのものは描画せず、発射口→ヒット地点間に一瞬だけ表示される加算ビームで
// 「超高速の矢が瞬時に刺さった」ことを表現する。
// CrossbowTrap から Instantiate → Show() で配置され、寿命経過後に自己破棄するため、
// 罠本体が先に Collect() で消えても演出は最後まで再生される。
//
// 子のビジュアルメッシュは「Z+ 方向に長さ 1m」となるように作っておくこと。
// ルートの Z スケール＝始点終点間の距離とすることで、ビームの両端をぴったり合わせる。
public class CrossbowBeamVisual : MonoBehaviour
{
    [Header("表示設定")]
    [SerializeField] private float _lifetime = 0.25f;   // ビームの表示時間（秒）。経過後に自己破棄する
    [SerializeField] private float _startWidth = 1f;    // 表示開始時の横幅スケール倍率（X/Y に適用）

    private float _elapsed;   // Show() 呼び出しからの経過時間（秒）
    private float _length;    // 始点→終点の距離（Z 方向スケールとして保持し続ける）
    private bool _isShown;    // Show() 済みかどうか（初期化前に Update で縮小処理が走らないためのガード）

    /// <summary>
    /// 始点（発射口）→終点（ヒット地点）にビームを伸縮配置して表示を開始する。
    /// </summary>
    public void Show(Vector3 start, Vector3 end)
    {
        Vector3 direction = end - start;

        // 始点と終点がほぼ同一の場合は向きが定まらないため、表示せずに破棄する
        // （LookRotation のゼロベクトル警告と 0 距離ビームの回避）
        if (direction.sqrMagnitude <= Mathf.Epsilon)
        {
            Destroy(gameObject);
            return;
        }

        _length = direction.magnitude;
        transform.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
        transform.localScale = new Vector3(_startWidth, _startWidth, _length);
        _elapsed = 0f;
        _isShown = true;
    }

    private void Update()
    {
        // Show() が呼ばれるまでは何もしない（Instantiate 直後の 1 フレームなどを想定）
        if (!_isShown)
        {
            return;
        }

        _elapsed += Time.deltaTime;

        // 寿命を迎えたら自己破棄する（_lifetime が 0 以下でも必ずここで破棄されるため 0 除算に進まない）
        if (_elapsed >= _lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // 横幅（X/Y）だけを 1 → 0 に線形で縮めてフェードアウトさせる。
        // 加算（Additive）マテリアル前提なのでアルファ操作が不要＝マテリアルインスタンスを生成せずに済む。
        float widthRatio = 1f - Mathf.Clamp01(_elapsed / _lifetime);
        float width = _startWidth * widthRatio;
        transform.localScale = new Vector3(width, width, _length);
    }
}
