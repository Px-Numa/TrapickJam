using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// トラップ設置プレビュー（ゴースト）を生成・管理するクラス。
/// トラップ本体 Prefab から「見た目（Renderer）だけ」を複製し、
/// 全マテリアルを専用のゴーストシェーダー（TrapCollector/TrapGhostPreview）の
/// テンプレートマテリアルに総取り替えする。このとき元マテリアルの
/// メインテクスチャと色だけを引き継ぐため、元のシェーダーが何であっても
/// （URP Lit・自作 Shader Graph・トゥーンシェーダー等）確実に
/// 「半透明ホログラム風」のプレビューとして表示される。
/// MonoBehaviour ではなく通常クラスとして実装し、
/// 生成（Create）・可否表示切替（SetPlacementValid）・破棄（Dispose）を
/// TrapPlacementController から制御する。
/// </summary>
public class TrapGhostPreview
{
    // ゴーストシェーダーおよび一般的なシェーダーのプロパティID群。
    // 文字列での検索を毎回行わないよう、事前に int の ID へ解決してキャッシュしておく。
    private static readonly int BaseMapPropertyId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static readonly int MainTexPropertyId = Shader.PropertyToID("_MainTex");
    private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
    private static readonly int RimColorPropertyId = Shader.PropertyToID("_RimColor");
    private static readonly int RimPowerPropertyId = Shader.PropertyToID("_RimPower");
    private static readonly int GlowStrengthPropertyId = Shader.PropertyToID("_GlowStrength");

    /// <summary>プレビューのルート GameObject。表示の ON/OFF や位置・回転の制御に使う。</summary>
    public GameObject Root { get; private set; }

    // ゴースト内の全 Renderer。生成時に一度だけ取得してキャッシュする。
    private Renderer[] _renderers;
    // 設置可のときに適用するマテリアル配列（素の色＋青白リム発光）。[Renderer][マテリアル] のジャグ配列。
    private Material[][] _validMaterials;
    // 設置不可のときに適用するマテリアル配列（赤Tint＋赤リム発光）。
    private Material[][] _invalidMaterials;
    // 直近で適用した可否状態。同じ状態の再適用（毎フレームのマテリアル差し替え）を避けるために保持する。
    private bool _appliedValidState;

    // 外部から直接 new させず、Create() 経由でのみ生成させる。
    private TrapGhostPreview()
    {
    }

    /// <summary>
    /// トラップ本体 Prefab からゴーストプレビューを生成する。
    /// </summary>
    /// <param name="trapPrefabRoot">複製元となるトラップ本体 Prefab のルート GameObject</param>
    /// <param name="parent">プレビューを配置する親 Transform</param>
    /// <param name="ghostTemplateMaterial">ゴーストシェーダーのテンプレートマテリアル（M_TrapGhostPreview）</param>
    /// <param name="settings">ゴーストの見た目設定（不透明度・Tint・リム/全体発光）をまとめた値オブジェクト</param>
    /// <returns>生成されたゴーストプレビュー。複製元またはテンプレートが null の場合は null。</returns>
    public static TrapGhostPreview Create(
        GameObject trapPrefabRoot,
        Transform parent,
        Material ghostTemplateMaterial,
        GhostPreviewSettings settings)
    {
        if (trapPrefabRoot == null)
        {
            Debug.LogWarning("[TrapGhostPreview] 複製元のトラップPrefabがnullのため、プレビューを生成できません。");
            return null;
        }

        if (ghostTemplateMaterial == null)
        {
            Debug.LogWarning("[TrapGhostPreview] ゴーストテンプレートマテリアルがnullのため、プレビューを生成できません。");
            return null;
        }

        TrapGhostPreview preview = new TrapGhostPreview();

        // ルートを非アクティブ状態で先に作る。
        // 非アクティブな親の下に Instantiate しておけば OnEnable / Start が走らないため、
        // 生成直後にコンポーネントを除去しても副作用（入力・エフェクト開始等）が起きにくい。
        preview.Root = new GameObject("TrapPlacementPreview");
        preview.Root.transform.SetParent(parent, false);
        preview.Root.SetActive(false);

        GameObject visualCopy = Object.Instantiate(trapPrefabRoot, preview.Root.transform);

        // ゲームロジックと物理判定を取り除き、「見た目だけ」の複製にする。
        StripNonVisualComponents(visualCopy);

        // テンプレートから「設置可（青白リム）」「設置不可（赤Tint＋赤リム）」の
        // 2セットのゴーストマテリアルを生成する。毎フレームの生成を避けるため、ここで一度だけ作る。
        preview.BuildGhostMaterials(visualCopy, ghostTemplateMaterial, settings);

        return preview;
    }

    /// <summary>
    /// 設置可否に応じてゴーストの見た目を切り替える。
    /// 設置可なら素の色＋青白リム、不可なら赤Tint＋赤リムになる。
    /// 同じ状態が連続する場合は何もしない（毎フレームのマテリアル差し替えを避ける）。
    /// </summary>
    public void SetPlacementValid(bool isValid)
    {
        if (_appliedValidState == isValid)
        {
            return;
        }

        _appliedValidState = isValid;

        Material[][] nextMaterials = isValid ? _validMaterials : _invalidMaterials;

        for (int i = 0; i < _renderers.Length; i++)
        {
            // 子オブジェクトの破棄などで Renderer が null になっている場合はスキップ。
            if (_renderers[i] == null)
            {
                continue;
            }

            _renderers[i].sharedMaterials = nextMaterials[i];
        }
    }

    /// <summary>
    /// プレビューの GameObject と、生成したマテリアルインスタンスをすべて破棄する。
    /// マテリアルは new で複製したインスタンスのため、破棄しないとメモリリークになる。
    /// </summary>
    public void Dispose()
    {
        DestroyMaterials(_validMaterials);
        DestroyMaterials(_invalidMaterials);

        _validMaterials = null;
        _invalidMaterials = null;
        _renderers = null;

        if (Root != null)
        {
            Object.Destroy(Root);
            Root = null;
        }
    }

    /// <summary>
    /// 複製したトラップから、見た目（Renderer 系）以外のコンポーネントを取り除く。
    /// ゲームロジック（MonoBehaviour）・当たり判定（Collider）・物理（Rigidbody）が残っていると、
    /// プレビューが敵に反応したり回収対象になったりしてしまうため、生成時点で完全に除去する。
    /// </summary>
    private static void StripNonVisualComponents(GameObject target)
    {
        TrapPreviewExcluded[] excluded = target.GetComponentsInChildren<TrapPreviewExcluded>(true);
        for (int i = 0; i < excluded.Length; i++)
        {
            if (excluded[i] != null)
            {
                Object.DestroyImmediate(excluded[i].gameObject);
            }
        }

        // RequireComponent で Collider に依存するスクリプト（ArrowTrap 等）があるため、
        // 先に MonoBehaviour を破棄しないと Collider 側の破棄が Unity に拒否される。
        // ルートが非アクティブで Awake 前のため、DestroyImmediate で確定的に取り除いてよい。
        MonoBehaviour[] behaviours = target.GetComponentsInChildren<MonoBehaviour>(true);

        for (int i = 0; i < behaviours.Length; i++)
        {
            Object.DestroyImmediate(behaviours[i]);
        }

        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < colliders.Length; i++)
        {
            Object.DestroyImmediate(colliders[i]);
        }

        Rigidbody[] rigidbodies = target.GetComponentsInChildren<Rigidbody>(true);

        for (int i = 0; i < rigidbodies.Length; i++)
        {
            Object.DestroyImmediate(rigidbodies[i]);
        }
    }

    /// <summary>
    /// ゴースト内の全 Renderer をキャッシュし、テンプレートマテリアルから
    /// 「設置可（青白リム）」「設置不可（赤Tint＋赤リム）」の2セットを生成して適用する。
    /// </summary>
    private void BuildGhostMaterials(
        GameObject visualCopy,
        Material ghostTemplateMaterial,
        GhostPreviewSettings settings)
    {
        _renderers = visualCopy.GetComponentsInChildren<Renderer>(true);
        _validMaterials = new Material[_renderers.Length][];
        _invalidMaterials = new Material[_renderers.Length][];

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer targetRenderer = _renderers[i];

            // ゴーストは実体ではないため、影を落とさないようにする。
            targetRenderer.shadowCastingMode = ShadowCastingMode.Off;

            Material[] sourceMaterials = targetRenderer.sharedMaterials;
            _validMaterials[i] = new Material[sourceMaterials.Length];
            _invalidMaterials[i] = new Material[sourceMaterials.Length];

            for (int j = 0; j < sourceMaterials.Length; j++)
            {
                // 設置可: 元の色をそのまま引き継ぎ（Tint無し）＋青白リム。
                _validMaterials[i][j] = CreateGhostMaterial(sourceMaterials[j], ghostTemplateMaterial, settings, true);
                // 設置不可: 赤系Tintを乗算＋赤リムで「置けない」ことを視覚的に伝える。
                _invalidMaterials[i][j] = CreateGhostMaterial(sourceMaterials[j], ghostTemplateMaterial, settings, false);
            }

            // 初期状態は「設置可」の見た目で適用しておく。
            targetRenderer.sharedMaterials = _validMaterials[i];
        }

        _appliedValidState = true;
    }

    /// <summary>
    /// ゴーストシェーダーのテンプレートマテリアルを複製し、
    /// 元マテリアルのメインテクスチャと色を引き継いだゴーストマテリアルを生成する。
    /// 元のシェーダーが何であっても、出力は常にゴーストシェーダーになるため確実に半透明化される。
    /// </summary>
    /// <param name="source">テクスチャ・色の引き継ぎ元マテリアル</param>
    /// <param name="ghostTemplateMaterial">複製元となるゴーストテンプレート</param>
    /// <param name="settings">不透明度・Tint・リム/全体発光をまとめた見た目設定</param>
    /// <param name="isValid">設置可なら true（Tint無し＋設置可リム色）、不可なら false（赤Tint＋設置不可リム色）</param>
    private static Material CreateGhostMaterial(
        Material source,
        Material ghostTemplateMaterial,
        GhostPreviewSettings settings,
        bool isValid)
    {
        // 引き継ぎ元が null（Renderer のマテリアル枠が空）の場合はそのまま null を返す。
        if (source == null)
        {
            return null;
        }

        // 設置可否に応じてリム発光色を選ぶ。設置可は青白、設置不可は赤。
        Color rimColor = isValid ? settings.ValidRimColor : settings.InvalidRimColor;

        Material ghost = new Material(ghostTemplateMaterial);
        ghost.name = source.name + " (GhostPreview)";

        // 元マテリアルのメインテクスチャを引き継ぐ。見つからない場合はテクスチャ無し
        // （単色シルエットのゴースト）として表示される。
        Texture mainTexture = FindMainTexture(source);

        if (mainTexture != null)
        {
            ghost.SetTexture(BaseMapPropertyId, mainTexture);
            // タイリング（スケール・オフセット）も引き継ぎ、元の見た目どおりに UV を再現する。
            ghost.SetTextureScale(BaseMapPropertyId, source.mainTextureScale);
            ghost.SetTextureOffset(BaseMapPropertyId, source.mainTextureOffset);
        }

        // ベースカラーを決める。設置可は元の色そのまま、設置不可は赤(Invalid Tint)へ寄せる。
        // 乗算（元色×赤）では元色に赤成分が無い罠（水罠など）が赤くならず暗く濁るだけになるため、
        // 元色と Invalid Tint を Lerp で補間して確実に赤を乗せる。
        // Invalid Tint の α を補間強度として使う（1=完全に赤、0=元色のまま）。
        Color sourceColor = FindMainColor(source);
        Color baseColor = isValid
            ? sourceColor
            : Color.Lerp(sourceColor, settings.InvalidTint, settings.InvalidTint.a);
        baseColor.a = settings.Alpha;
        ghost.SetColor(BaseColorPropertyId, baseColor);

        // リム発光色（設置可否で異なる色）。
        ghost.SetColor(RimColorPropertyId, rimColor);

        // リム発光の鋭さ・全体発光の強さ。テンプレート任せにせず設定値で上書きする。
        ghost.SetFloat(RimPowerPropertyId, settings.RimPower);
        ghost.SetFloat(GlowStrengthPropertyId, settings.GlowStrength);

        return ghost;
    }

    /// <summary>
    /// 元マテリアルからメインテクスチャを探す。
    /// mainTexture（[MainTexture] 属性 / _MainTex）→ _BaseMap → _MainTex の順で検索し、
    /// 見つからなければ null を返す。
    /// CLAUDE.md の規約により、自作シェーダーのメインテクスチャ名は
    /// _BaseMap か _MainTex（または [MainTexture] 指定）とする。
    /// </summary>
    private static Texture FindMainTexture(Material source)
    {
        // [MainTexture] 属性付きプロパティ、または _MainTex を自動で見る標準的な取得方法。
        Texture mainTexture = source.mainTexture;

        if (mainTexture != null)
        {
            return mainTexture;
        }

        // URP 標準の _BaseMap を明示的に検索（[MainTexture] が付いていないシェーダー対策）。
        if (source.HasProperty(BaseMapPropertyId))
        {
            return source.GetTexture(BaseMapPropertyId);
        }

        // ビルトイン慣習の _MainTex を明示的に検索。
        if (source.HasProperty(MainTexPropertyId))
        {
            return source.GetTexture(MainTexPropertyId);
        }

        return null;
    }

    /// <summary>
    /// 元マテリアルからメインカラーを探す。
    /// _BaseColor（URP 標準）→ _Color（ビルトイン慣習）の順で検索し、
    /// 見つからなければ白（無変化）を返す。
    /// </summary>
    private static Color FindMainColor(Material source)
    {
        if (source.HasProperty(BaseColorPropertyId))
        {
            return source.GetColor(BaseColorPropertyId);
        }

        if (source.HasProperty(ColorPropertyId))
        {
            return source.GetColor(ColorPropertyId);
        }

        return Color.white;
    }

    /// <summary>
    /// 生成済みのマテリアルインスタンス群を破棄する。
    /// </summary>
    private static void DestroyMaterials(Material[][] materials)
    {
        if (materials == null)
        {
            return;
        }

        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == null)
            {
                continue;
            }

            for (int j = 0; j < materials[i].Length; j++)
            {
                if (materials[i][j] != null)
                {
                    Object.Destroy(materials[i][j]);
                }
            }
        }
    }
}
