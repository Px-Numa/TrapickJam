using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// トラップ設置プレビュー中に、敵がどれだけ吹っ飛ばされるかを地面へ予告する
/// 「シェブロン（くの字矢羽根）の吹っ飛び予告線」を URP Decal Projector で描画するクラス。
/// MonoBehaviour ではなく通常クラスとして実装し、生成（Create）・形状設定（Configure）・
/// 姿勢追従（SetPose）・表示切替（SetActive）・破棄（Dispose）を TrapPlacementController から制御する。
/// （設計は TrapGhostPreview をミラーしている）
///
/// マテリアルは複製せず共有アセットをそのまま使う。流れ（スクロール）と明滅はシェーダー内の Time に
/// 依存させ、線の長さに応じたシェブロン本数だけを DecalProjector.uvScale で調整するため、
/// 実行時マテリアル生成が不要でメモリリークの心配がない。
/// デカールは地面ジオメトリへ投影されるため、将来の起伏地形でも線が地形に沿う。
/// </summary>
public class KnockbackPredictionLine
{
    /// <summary>予告線のルート GameObject。表示の ON/OFF や姿勢制御に使う。</summary>
    public GameObject Root { get; private set; }

    // 地面へ投影するデカール投影器。Create で一度だけ取得してキャッシュする。
    private DecalProjector _projector;

    // デカール投影の深さ（上下方向の厚み）。起伏地形を吸収するため地面の上下に余裕を持たせる。
    private float _projectionDepth;
    // トラップ中心から「予告線の中心」までの前方オフセット（= (前端 + 終端) / 2）。
    private float _midOffset;
    // 有効な長さ（フットプリント前端より先に終端がある）を持ち、表示すべきかどうか。
    private bool _hasVisibleLength;

    // ── アニメーション設定（共有マテリアルを汚さず、プロジェクタ単位で制御する）──
    // 模様の流れる速さ（UV の V 方向 タイル/秒）。正で前方（吹っ飛ばし方向）へ流れる。
    private float _scrollSpeed;
    // 明滅の周期（秒）。0 以下なら明滅させない。
    private float _blinkPeriod;
    // 明滅時の最小・最大不透明度（DecalProjector.fadeFactor、0〜1）。
    private float _minFade = 1f;
    private float _maxFade = 1f;

    // 外部から直接 new させず、Create() 経由でのみ生成させる。
    private KnockbackPredictionLine()
    {
    }

    /// <summary>
    /// 予告線のアニメーション（流れ・明滅）パラメータを設定する。Create 直後に一度だけ呼ぶ想定。
    /// 流れは DecalProjector.uvBias、明滅は DecalProjector.fadeFactor で表現し、
    /// 共有マテリアルを書き換えないためインスタンス間でリークしない。
    /// </summary>
    /// <param name="scrollSpeed">模様の流れる速さ（V 方向 タイル/秒）。正で前方へ流れる</param>
    /// <param name="blinkPeriod">明滅の周期（秒）。0 以下で明滅なし</param>
    /// <param name="minFade">明滅時の最小不透明度（0〜1）</param>
    /// <param name="maxFade">明滅時の最大不透明度（0〜1）</param>
    public void SetAnimation(float scrollSpeed, float blinkPeriod, float minFade, float maxFade)
    {
        _scrollSpeed = scrollSpeed;
        _blinkPeriod = blinkPeriod;
        // min <= max を保証し、0〜1 にクランプ。
        _minFade = Mathf.Clamp01(Mathf.Min(minFade, maxFade));
        _maxFade = Mathf.Clamp01(Mathf.Max(minFade, maxFade));
    }

    /// <summary>
    /// 予告線（DecalProjector 付き GameObject）を生成する。マテリアルは共有アセットをそのまま割り当てる。
    /// 姿勢は SetPose が毎フレームワールド座標で直接設定するため、親 Transform は持たせない
    /// （シーン直下に生成）。親に非1スケールが入っていても DecalProjector のサイズが歪まないようにする狙い。
    /// 寿命は TrapPlacementController が Dispose で明示管理する（シーン破棄時は GameObject ごと消える）。
    /// </summary>
    /// <param name="decalMaterial">デカール用マテリアル（M_KnockbackPrediction）</param>
    /// <returns>生成された予告線。マテリアルが null の場合は null。</returns>
    public static KnockbackPredictionLine Create(Material decalMaterial)
    {
        if (decalMaterial == null)
        {
            Debug.LogWarning("[KnockbackPredictionLine] デカールマテリアルが null のため、予告線を生成できません。");
            return null;
        }

        KnockbackPredictionLine line = new KnockbackPredictionLine();

        line.Root = new GameObject("KnockbackPredictionLine");

        line._projector = line.Root.AddComponent<DecalProjector>();
        // 共有マテリアルをそのまま使う（複製しない＝リークしない）。
        line._projector.material = decalMaterial;

        // 生成直後は非表示。Configure で長さが確定し、SetActive(true) されるまで出さない。
        line.Root.SetActive(false);

        return line;
    }

    /// <summary>
    /// 吹っ飛び距離・フットプリント・線幅から予告線の形状を確定する。
    /// 予告線はフットプリント前端から始まり（設置プレビューに被らない）、敵の到達終端まで伸びる。
    /// </summary>
    /// <param name="distance">トラップ中心から敵が到達する水平距離（メートル）</param>
    /// <param name="footprintForwardHalf">トラップ中心からフットプリント前端までの距離（ここから線が始まる）</param>
    /// <param name="width">予告線の幅（メートル）</param>
    /// <param name="chevronWorldLength">シェブロン模様1周期のワールド長。線長に応じて繰り返しアスペクト比を保つ</param>
    /// <param name="projectionDepth">デカール投影の深さ（起伏地形吸収のための上下の厚み）</param>
    public void Configure(
        float distance,
        float footprintForwardHalf,
        float width,
        float chevronWorldLength,
        float projectionDepth)
    {
        _projectionDepth = Mathf.Max(0.01f, projectionDepth);

        // 線の長さ = 終端距離 − フットプリント前端。前端より終端が手前なら線を出さない（被り回避・ゼロ長回避）。
        float length = distance - footprintForwardHalf;
        _hasVisibleLength = length > 0.01f && _projector != null;

        if (!_hasVisibleLength)
        {
            SetActive(false);
            return;
        }

        // 予告線の中心はフットプリント前端と終端の中点。SetPose でこのオフセットだけ前方へずらす。
        _midOffset = (footprintForwardHalf + distance) * 0.5f;

        // 投影器を真下向き（SetPose で trapRotation * Euler(90,0,0)）にしたとき、
        // local X = 幅、local Y = 線長、local Z = 投影深さ になるよう size を割り当てる。
        _projector.pivot = Vector3.zero;
        _projector.size = new Vector3(Mathf.Max(0.01f, width), length, _projectionDepth);

        // 線長に応じてシェブロンを縦（V＝線長方向）に繰り返し、模様のアスペクト比を一定に保つ。
        float safeTile = Mathf.Max(0.01f, chevronWorldLength);
        _projector.uvScale = new Vector2(1f, length / safeTile);
    }

    /// <summary>
    /// 毎フレーム、トラップ設置プレビューの姿勢に合わせて予告線を配置する。
    /// 線は trapRotation の forward 方向へ伸び、地面へ向けて投影される（回転に追従）。
    /// </summary>
    /// <param name="trapCenter">設置プレビュー（トラップ中心）のワールド位置</param>
    /// <param name="trapRotation">設置プレビューのワールド回転（forward = 吹っ飛ばし方向）</param>
    public void SetPose(Vector3 trapCenter, Quaternion trapRotation)
    {
        if (Root == null || !_hasVisibleLength)
        {
            return;
        }

        Vector3 forward = trapRotation * Vector3.forward;

        Root.transform.SetPositionAndRotation(
            // 中心を前方へずらし、フットプリント前端〜終端の区間に予告線を置く。
            trapCenter + forward * _midOffset,
            // X 軸 +90° で投影器を真下向きにする。これにより local Y が forward（吹っ飛ばし方向）に一致する。
            trapRotation * Quaternion.Euler(90f, 0f, 0f)
        );

        UpdateAnimation();
    }

    /// <summary>
    /// 時間経過に応じて模様の流れ（uvBias）と明滅（fadeFactor）を更新する。SetPose から毎フレーム呼ばれる。
    /// マテリアルではなくプロジェクタのプロパティを動かすため、共有マテリアルを汚さない。
    /// </summary>
    private void UpdateAnimation()
    {
        if (_projector == null)
        {
            return;
        }

        // 流れ: V 方向の UV を時間でずらす。負方向へずらすと模様は +V（前方）へ進んで見える。
        // Repeat ラップ前提なので Mathf.Repeat で 0〜1 に収め、float 精度劣化を防ぐ。
        if (!Mathf.Approximately(_scrollSpeed, 0f))
        {
            _projector.uvBias = new Vector2(0f, Mathf.Repeat(-_scrollSpeed * Time.time, 1f));
        }

        // 明滅: sine で min〜max の不透明度を往復させる。周期 0 以下なら最大不透明度で固定。
        if (_blinkPeriod > 0f)
        {
            float t01 = 0.5f + 0.5f * Mathf.Sin(Time.time * (2f * Mathf.PI / _blinkPeriod));
            _projector.fadeFactor = Mathf.Lerp(_minFade, _maxFade, t01);
        }
        else
        {
            _projector.fadeFactor = _maxFade;
        }
    }

    /// <summary>
    /// 予告線の表示/非表示を切り替える。有効な長さを持たない場合は常に非表示。
    /// </summary>
    public void SetActive(bool active)
    {
        bool desired = active && _hasVisibleLength;

        if (Root != null && Root.activeSelf != desired)
        {
            Root.SetActive(desired);
        }
    }

    /// <summary>
    /// 予告線の GameObject を破棄する。マテリアルは共有アセットのため破棄しない。
    /// </summary>
    public void Dispose()
    {
        if (Root != null)
        {
            Object.Destroy(Root);
            Root = null;
        }

        _projector = null;
    }
}
