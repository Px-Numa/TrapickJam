using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// タイトルロゴのマテリアル演出（シャインとグロー）を駆動するクラス。
/// 対象の Image には TrapCollector/UILogoEffect シェーダーを使うマテリアルを割り当てておくこと。
/// マテリアルは実行時に複製して個別インスタンスにするため、
/// プロジェクト資産の .mat や他のUIへ影響しない。
/// 位置や拡縮のモーションは <see cref="TitleLogoAnimation"/> が担当する。
/// </summary>
[RequireComponent(typeof(Image))]
public class TitleLogoEffect : MonoBehaviour
{
    // ============================
    // シャイン（光帯）のパラメータ
    // ============================

    [SerializeField]
    private float _shineInterval = 4f; // 光帯が走り終えてから次に走り出すまでの待ち時間

    [SerializeField]
    private float _shineDuration = 0.9f; // 光帯がロゴを横切るのにかける時間

    [SerializeField]
    private float _shineStartPosition = -0.4f; // 光帯の開始位置。0未満にしてロゴの外から入らせる

    [SerializeField]
    private float _shineEndPosition = 1.4f; // 光帯の終了位置。1より大きくしてロゴの外へ抜けさせる

    // ============================
    // グロー（輪郭の発光）のパラメータ
    // ============================

    [SerializeField]
    private float _glowMinIntensity = 0.35f; // 脈動の下限となる発光の強さ

    [SerializeField]
    private float _glowMaxIntensity = 1f; // 脈動の上限となる発光の強さ

    [SerializeField]
    private float _glowCycleDuration = 2f; // 下限から上限へ変化するのにかける時間

    // シェーダープロパティのIDは毎回文字列検索しないよう静的にキャッシュする
    private static readonly int ShineProgressId = Shader.PropertyToID("_ShineProgress");
    private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");

    private Image _image; // マテリアルの適用先
    private Material _material; // 複製したマテリアルインスタンス

    private Sequence _shineSequence; // シャインのループ
    private Tween _glowTween; // グローの脈動

    private void Awake()
    {
        _image = GetComponent<Image>();

        if (_image.material == null)
        {
            Debug.LogError("Imageにマテリアルが割り当てられていません。TrapCollector/UILogoEffect を使うマテリアルを設定してください。", this);
            return;
        }

        // 共有マテリアルを直接書き換えるとプロジェクト資産が変更されてしまうため複製して使う
        Material duplicatedMaterial = new Material(_image.material);

        // 必要なプロパティを持たない場合は複製を破棄し、Image には元のマテリアルを残す。
        // 先に Image へ代入してしまうと、複製が破棄されずに残るうえ意図しない見た目になる。
        if (!duplicatedMaterial.HasProperty(ShineProgressId) || !duplicatedMaterial.HasProperty(GlowIntensityId))
        {
            Debug.LogError("マテリアルのシェーダーが TrapCollector/UILogoEffect ではありません。演出は再生されません。", this);
            Destroy(duplicatedMaterial);
            return;
        }

        _material = duplicatedMaterial;
        _image.material = _material;
    }

    private void OnEnable()
    {
        StartEffects();
    }

    private void OnDisable()
    {
        KillTweens();
    }

    private void OnDestroy()
    {
        KillTweens();

        // 複製したマテリアルは自前で破棄する
        if (_material != null)
        {
            Destroy(_material);
            _material = null;
        }
    }

    /// <summary>
    /// シャインのループとグローの脈動を開始する。
    /// </summary>
    private void StartEffects()
    {
        if (_material == null)
        {
            return;
        }

        KillTweens();

        // 光帯を画面外の開始位置に置いて、待ち時間中は見えないようにする
        _material.SetFloat(ShineProgressId, _shineStartPosition);

        // タイトル画面で Time.timeScale が 0 でも動くよう SetUpdate(true) を指定する
        _shineSequence = DOTween.Sequence().SetUpdate(true);
        _shineSequence.AppendInterval(_shineInterval);
        _shineSequence.Append(
            DOVirtual.Float(_shineStartPosition, _shineEndPosition, _shineDuration, SetShineProgress)
                .SetEase(Ease.InOutSine));
        _shineSequence.SetLoops(-1);

        _material.SetFloat(GlowIntensityId, _glowMinIntensity);
        _glowTween = DOVirtual
            .Float(_glowMinIntensity, _glowMaxIntensity, _glowCycleDuration, SetGlowIntensity)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    /// <summary>
    /// 光帯の位置をマテリアルへ反映する。
    /// </summary>
    private void SetShineProgress(float value)
    {
        if (_material == null)
        {
            return;
        }

        _material.SetFloat(ShineProgressId, value);
    }

    /// <summary>
    /// 発光の強さをマテリアルへ反映する。
    /// </summary>
    private void SetGlowIntensity(float value)
    {
        if (_material == null)
        {
            return;
        }

        _material.SetFloat(GlowIntensityId, value);
    }

    /// <summary>
    /// 実行中のトゥイーンをすべて破棄する。
    /// </summary>
    private void KillTweens()
    {
        _shineSequence?.Kill();
        _shineSequence = null;

        _glowTween?.Kill();
        _glowTween = null;
    }
}
