using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敵の被弾時に生成される残像1個分のフェードアウトと自己破棄を担う。
///
/// EnemyAfterimageVFX が敵モデルのスナップショット（Skinned は BakeMesh、
/// Mesh は sharedMesh 流用）を子オブジェクトとして持つ GameObject を生成し、
/// このコンポーネントで初期化する。指定時間かけてアルファを 0 へ落とし、
/// 経過後に自身を破棄する（CrossbowBeamVisual と同型の Update 駆動）。
///
/// マテリアルは EnemyAfterimageVFX が持つ単一の共有マテリアルを使い回すため、
/// アルファの制御は MaterialPropertyBlock で行いマテリアルインスタンスを増やさない
/// （EnemyVFX.ApplyFlash と同じ、リークを出さない作法）。
/// </summary>
public class EnemyAfterimageInstance : MonoBehaviour
{
    // シェーダーのプロパティID。URP標準の _BaseColor と、ビルトイン慣習の _Color の両対応。
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float _fadeDuration;
    private float _startAlpha;
    private Color _color;
    private float _elapsed;

    // このスナップショットが持つ子 Renderer 群（アルファを適用する対象）。
    private Renderer[] _renderers;
    // MaterialPropertyBlock は使い回す（毎フレーム new しない）。
    private MaterialPropertyBlock _properties;
    // BakeMesh で生成した動的メッシュ。破棄しないとリークするため OnDestroy で Destroy する。
    // MeshRenderer 由来の共有メッシュはここに入れない（破棄してはいけない）。
    private List<Mesh> _ownedMeshes;

    private bool _initialized;

    /// <summary>
    /// 残像を初期化してフェードを開始する。EnemyAfterimageVFX から生成直後に1回だけ呼ぶ。
    /// </summary>
    /// <param name="fadeDuration">フェードアウトにかける時間（秒）</param>
    /// <param name="startAlpha">開始時のアルファ（0〜1）</param>
    /// <param name="color">残像の色（水色）。アルファはこの後 startAlpha から 0 へ補間される</param>
    /// <param name="renderers">アルファを適用する子 Renderer 群</param>
    /// <param name="ownedMeshes">BakeMesh で生成した破棄対象メッシュ（無ければ null 可）</param>
    public void Initialize(
        float fadeDuration,
        float startAlpha,
        Color color,
        Renderer[] renderers,
        List<Mesh> ownedMeshes)
    {
        _fadeDuration = Mathf.Max(0.0001f, fadeDuration);
        _startAlpha = Mathf.Clamp01(startAlpha);
        _color = color;
        _renderers = renderers;
        _ownedMeshes = ownedMeshes;
        _elapsed = 0f;
        _properties ??= new MaterialPropertyBlock();

        // 開始時のアルファを適用する。
        ApplyAlpha(_startAlpha);
        _initialized = true;
    }

    private void Update()
    {
        if (!_initialized)
        {
            return;
        }

        _elapsed += Time.deltaTime;

        // 寿命を迎えたら自己破棄する（_fadeDuration は Initialize で 0 除算しない値に補正済み）。
        if (_elapsed >= _fadeDuration)
        {
            Destroy(gameObject);
            return;
        }

        // startAlpha → 0 へ線形フェード。
        float alpha = _startAlpha * (1f - _elapsed / _fadeDuration);
        ApplyAlpha(alpha);
    }

    // 全子 Renderer に、指定アルファの色を MaterialPropertyBlock で適用する。
    private void ApplyAlpha(float alpha)
    {
        if (_renderers == null)
        {
            return;
        }

        Color c = _color;
        c.a = alpha;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            if (target == null)
            {
                continue;
            }

            target.GetPropertyBlock(_properties);
            _properties.SetColor(BaseColorId, c);
            _properties.SetColor(ColorId, c);
            target.SetPropertyBlock(_properties);
        }
    }

    private void OnDestroy()
    {
        // BakeMesh で生成したメッシュを破棄する（共有メッシュはここに入っていない）。
        if (_ownedMeshes == null)
        {
            return;
        }

        for (int i = 0; i < _ownedMeshes.Count; i++)
        {
            if (_ownedMeshes[i] != null)
            {
                Destroy(_ownedMeshes[i]);
            }
        }

        _ownedMeshes.Clear();
    }
}
