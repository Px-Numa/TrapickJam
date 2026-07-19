using UnityEngine;

// クロスボウの中心予告線（CenterLineQuad）の見た目アニメーションを担うコンポーネント。
// ・点線テクスチャを発射方向へスクロールさせ、「稼働中のセンサー」であることを伝える
// ・アルファを sin 波で緩やかに明滅（パルス）させ、存在感を出しつつ主張しすぎないようにする
// スクロール手法は KnockbackPredictionLine（Mathf.Repeat で UV を 0〜1 に収める）を踏襲。
// 共有マテリアルを汚さないよう Awake でインスタンス化し、OnDestroy で破棄してリークを防ぐ。
// 設置ゴーストプレビューでは TrapGhostPreview がスクリプトを剥がしマテリアルも総取り替えするため、
// このアニメーションは設置済みの実体でのみ動作する。
[RequireComponent(typeof(Renderer))]
public class CrossbowCenterLineVisual : MonoBehaviour
{
    // 点線の流れる速さ（UV の V 方向 タイル/秒）。正で前方（発射方向）へ流れる。0 でスクロールなし
    [SerializeField] private float _scrollSpeed = 1.5f;
    // 明滅の周期（秒）。0 以下なら明滅させず _pulseMaxAlpha で固定する
    [Min(0f)] [SerializeField] private float _pulsePeriod = 1.2f;
    // 明滅時の最小アルファ（0〜1）
    [Range(0f, 1f)] [SerializeField] private float _pulseMinAlpha = 0.45f;
    // 明滅時の最大アルファ（0〜1）
    [Range(0f, 1f)] [SerializeField] private float _pulseMaxAlpha = 0.9f;

    // URP Unlit のメインテクスチャ・基本色のシェーダープロパティ ID（毎フレームの文字列検索を避ける）
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    // 個別制御用のマテリアルインスタンス（Awake で複製、OnDestroy で破棄）
    private Material _materialInstance;
    // マテリアル本来の色（アルファのみ明滅で書き換え、RGB は維持する）
    private Color _baseColor;

    private void Awake()
    {
        Renderer lineRenderer = GetComponent<Renderer>();

        // renderer.material は共有マテリアルの複製を生成して返すため、他のクロスボウ実体と干渉しない
        _materialInstance = lineRenderer.material;
        _baseColor = _materialInstance.GetColor(BaseColorId);
    }

    private void Update()
    {
        if (_materialInstance == null)
        {
            return;
        }

        // 流れ: V 方向の UV を時間でずらす。負方向へずらすと模様は +V（前方）へ進んで見える。
        // Repeat ラップ前提なので Mathf.Repeat で 0〜1 に収め、float 精度劣化を防ぐ
        if (!Mathf.Approximately(_scrollSpeed, 0f))
        {
            _materialInstance.SetTextureOffset(
                BaseMapId,
                new Vector2(0f, Mathf.Repeat(-_scrollSpeed * Time.time, 1f))
            );
        }

        // 明滅: sin 波で最小〜最大アルファを往復させる。周期 0 以下なら最大アルファで固定
        float alpha = _pulseMaxAlpha;
        if (_pulsePeriod > 0f)
        {
            float wave = 0.5f * (1f + Mathf.Sin(2f * Mathf.PI * Time.time / _pulsePeriod));
            alpha = Mathf.Lerp(_pulseMinAlpha, _pulseMaxAlpha, wave);
        }

        Color color = _baseColor;
        color.a = alpha;
        _materialInstance.SetColor(BaseColorId, color);
    }

    private void OnDestroy()
    {
        // Awake で複製したマテリアルインスタンスはシーンに残り続けるため、明示的に破棄してリークを防ぐ
        if (_materialInstance != null)
        {
            Destroy(_materialInstance);
            _materialInstance = null;
        }
    }
}
