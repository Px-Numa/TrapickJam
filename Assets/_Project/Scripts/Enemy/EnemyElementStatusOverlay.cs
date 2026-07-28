using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 属性状態を表す「膜」を敵に重ねて点滅表示する（表示層）。
/// 敵の各メッシュを複製し、半透明のシェル用マテリアルへ差し替えたものを重ねる。
/// 元マテリアルには触れないため、既存の被弾フラッシュやリムライトと競合しない。
/// スキンメッシュはボーンを共有して複製するため、元アニメーションへ追従する。
/// </summary>
[RequireComponent(typeof(EnemyElementStatus))]
public sealed class EnemyElementStatusOverlay : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [SerializeField] private Material _shellMaterial;                 // シェル用マテリアル（ElementStatusShell）
    [SerializeField, Min(0.1f)] private float _blinkSpeed = 3f;       // 点滅周期の速さ
    [SerializeField, Range(0f, 1f)] private float _minAlpha = 0.15f;  // 点滅時の最小アルファ
    [SerializeField, Range(0f, 1f)] private float _maxAlpha = 0.6f;   // 点滅時の最大アルファ

    private EnemyElementStatus _status;
    private readonly List<Renderer> _shellRenderers = new();
    private MaterialPropertyBlock _properties;
    private Color _baseColor = Color.white;
    private bool _active;
    private float _blinkTime;

    private void Awake()
    {
        _status = GetComponent<EnemyElementStatus>();
        _properties = new MaterialPropertyBlock();
        BuildShellRenderers();
        SetShellsVisible(false);
    }

    private void OnEnable()
    {
        if (_status != null)
        {
            _status.StatusChanged += HandleStatusChanged;
        }
    }

    private void OnDisable()
    {
        if (_status != null)
        {
            _status.StatusChanged -= HandleStatusChanged;
        }

        SetShellsVisible(false);
        _active = false;
    }

    private void HandleStatusChanged(ElementDefinition element)
    {
        if (element == null)
        {
            _active = false;
            SetShellsVisible(false);
            return;
        }

        if (string.Equals(
            element.ElementName,
            "Water",
            System.StringComparison.OrdinalIgnoreCase))
        {
            // Water needs a bright reflective shell in addition to droplets.
            // A cyan-white highlight remains readable on blue enemies.
            _baseColor = new Color(0.55f, 0.93f, 1f, 1f);
            _active = true;
            _blinkTime = 0f;
            SetShellsVisible(true);
            ApplyBlink();
            return;
        }

        _baseColor = element.StatusColor;
        _active = true;
        _blinkTime = 0f;
        SetShellsVisible(true);
        ApplyBlink();
    }

    private void Update()
    {
        if (!_active)
        {
            return;
        }

        _blinkTime += Time.deltaTime * _blinkSpeed;
        ApplyBlink();
    }

    private void ApplyBlink()
    {
        // 0..1 を往復させ、最小～最大アルファの間で膜の濃さを点滅させる。
        float t = Mathf.PingPong(_blinkTime, 1f);
        float alpha = Mathf.Lerp(_minAlpha, _maxAlpha, t);
        Color color = _baseColor;
        color.a = alpha;

        for (int i = 0; i < _shellRenderers.Count; i++)
        {
            Renderer shell = _shellRenderers[i];
            if (shell == null)
            {
                continue;
            }

            shell.GetPropertyBlock(_properties);
            _properties.SetColor(ColorId, color);
            shell.SetPropertyBlock(_properties);
        }
    }

    private void SetShellsVisible(bool visible)
    {
        for (int i = 0; i < _shellRenderers.Count; i++)
        {
            if (_shellRenderers[i] != null)
            {
                _shellRenderers[i].enabled = visible;
            }
        }
    }

    /// <summary>
    /// 敵の見た目メッシュを複製し、シェル用マテリアルを与えた膜レンダラーを構築する。
    /// スキンメッシュはボーン・ルートボーンを共有コピーしてアニメへ追従させる。
    /// </summary>
    private void BuildShellRenderers()
    {
        if (_shellMaterial == null)
        {
            Debug.LogError("[EnemyElementStatusOverlay] シェル用マテリアルが未設定です。", this);
            return;
        }

        SkinnedMeshRenderer[] skinned = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            BuildSkinnedShell(skinned[i]);
        }

        MeshRenderer[] meshRenderers = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < meshRenderers.Length; i++)
        {
            BuildRigidShell(meshRenderers[i]);
        }
    }

    private void BuildSkinnedShell(SkinnedMeshRenderer source)
    {
        if (source == null || source.sharedMesh == null)
        {
            return;
        }

        GameObject shellObject = new GameObject("ElementStatusShell");
        shellObject.transform.SetParent(source.transform.parent, false);
        shellObject.transform.localPosition = source.transform.localPosition;
        shellObject.transform.localRotation = source.transform.localRotation;
        shellObject.transform.localScale = source.transform.localScale;

        SkinnedMeshRenderer shell = shellObject.AddComponent<SkinnedMeshRenderer>();
        shell.sharedMesh = source.sharedMesh;
        shell.bones = source.bones;             // ボーンを共有して元アニメへ追従させる
        shell.rootBone = source.rootBone;
        shell.localBounds = source.localBounds;
        shell.updateWhenOffscreen = source.updateWhenOffscreen;
        AssignShellMaterials(shell, source.sharedMesh.subMeshCount);

        _shellRenderers.Add(shell);
    }

    private void BuildRigidShell(MeshRenderer source)
    {
        MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
        if (sourceFilter == null || sourceFilter.sharedMesh == null)
        {
            return;
        }

        GameObject shellObject = new GameObject("ElementStatusShell");
        shellObject.transform.SetParent(source.transform, false);

        MeshFilter shellFilter = shellObject.AddComponent<MeshFilter>();
        shellFilter.sharedMesh = sourceFilter.sharedMesh;

        MeshRenderer shell = shellObject.AddComponent<MeshRenderer>();
        AssignShellMaterials(shell, sourceFilter.sharedMesh.subMeshCount);

        _shellRenderers.Add(shell);
    }

    // サブメッシュ数ぶん、同一のシェルマテリアルを割り当てる。
    private void AssignShellMaterials(Renderer shell, int subMeshCount)
    {
        int count = Mathf.Max(1, subMeshCount);
        Material[] materials = new Material[count];
        for (int i = 0; i < count; i++)
        {
            materials[i] = _shellMaterial;
        }

        shell.sharedMaterials = materials;
        shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shell.receiveShadows = false;
    }
}
