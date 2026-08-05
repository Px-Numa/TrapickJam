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
    // マテリアルの生成・適用・破棄は TrapGhostMaterialFactory へ委譲する。
    // 設置ディレイ中の半透明表示（TrapArmingState）と同じ実装を共有し、
    // シェーダープロパティ名の二重管理を避けるため。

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

    // アウトライン（輪郭線）用。設置可のときだけ分類色で縁取り、設置不可では線を出さない。
    // 「線が出ている＝置ける」という読み方ができるようにする方針。
    // 分類は StripNonVisualComponents で TrapInstance ごと消えるため、生成時に控えておく。
    private TrapInstance.TrapCategory _category;

    // ゴーストを描画対象にするレイヤー名。PC_Renderer の Render Objects（プレビュー用）が
    // このレイヤーだけを拾って輪郭を描く。設置済みトラップの Trap レイヤーとは分けている。
    // 同じレイヤーにすると、ゴーストが不透明用の描画パスや設置済み判定と混ざるため。
    private const string PreviewLayerName = "TrapPreview";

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

        // 分類は複製・除去を行う前にここで控えておく。
        // 複製後は StripNonVisualComponents が TrapInstance を破棄するため取得できなくなる。
        TrapInstance sourceInstance = trapPrefabRoot.GetComponent<TrapInstance>();
        preview._category = sourceInstance != null
            ? sourceInstance.Category
            : TrapInstance.TrapCategory.Move;

        // ルートを非アクティブ状態で先に作る。
        // 非アクティブな親の下に Instantiate しておけば OnEnable / Start が走らないため、
        // 生成直後にコンポーネントを除去しても副作用（入力・エフェクト開始等）が起きにくい。
        preview.Root = new GameObject("TrapPlacementPreview");
        preview.Root.transform.SetParent(parent, false);
        preview.Root.SetActive(false);

        GameObject visualCopy = Object.Instantiate(trapPrefabRoot, preview.Root.transform);

        // 非アクティブ複製でも Prefab 固有のマテリアル差分を反映してから、
        // ゴースト用マテリアルの元色を採取する。
        TrapVisualSetup.Apply(visualCopy);

        // ゲームロジックと物理判定を取り除き、「見た目だけ」の複製にする。
        StripNonVisualComponents(visualCopy);

        // テンプレートから「設置可（青白リム）」「設置不可（赤Tint＋赤リム）」の
        // 2セットのゴーストマテリアルを生成する。毎フレームの生成を避けるため、ここで一度だけ作る。
        preview.BuildGhostMaterials(visualCopy, ghostTemplateMaterial, settings);

        // 輪郭線の描画対象にするため、専用レイヤーへ移す。
        // Collider は StripNonVisualComponents で全て破棄済みのため、
        // レイヤーを変えても物理判定（設置可否の重なり判定など）には影響しない。
        preview.ApplyPreviewLayer();

        // 初期状態は「設置可」なので分類色で縁取る。
        preview.RefreshOutline();

        return preview;
    }

    /// <summary>
    /// ゴースト階層全体を輪郭描画用のレイヤーへ移す。
    /// レイヤーが未定義なら何もしない（輪郭が出ないだけで、他の表示は従来どおり動く）。
    /// </summary>
    private void ApplyPreviewLayer()
    {
        int layer = LayerMask.NameToLayer(PreviewLayerName);

        if (layer < 0)
        {
            Debug.LogWarning(
                $"[TrapGhostPreview] レイヤー '{PreviewLayerName}' が未定義のため、プレビューに輪郭線を表示しません。"
            );
            return;
        }

        Transform[] transforms = Root.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < transforms.Length; i++)
        {
            transforms[i].gameObject.layer = layer;
        }
    }

    /// <summary>
    /// 現在の設置可否に応じて輪郭線を更新する。
    /// 設置可なら分類色（Finish／Move）で縁取り、設置不可なら輪郭線を出さない。
    ///
    /// 設置不可で線を消すのは、「線が出ている＝置ける」と一目で分かるようにするため。
    /// 不可のときも色付きで出す案だと、分類色の Finish（赤）と不可の赤が同色になり、
    /// 輪郭だけでは可否を判別できなくなる問題があった。
    /// 不可であること自体はゴースト本体の赤 Tint が伝えるため、線は不要と判断している。
    /// </summary>
    private void RefreshOutline()
    {
        TrapOutlineSettings settings = TrapOutlineSettings.Resolve();

        if (!_appliedValidState || settings == null)
        {
            TrapOutlineApplier.Hide(Root);
            return;
        }

        TrapOutlineApplier.ApplyColor(Root, settings.GetColor(_category));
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

        // Renderer が null（子オブジェクトの破棄など）の場合も安全に処理される。
        TrapGhostMaterialFactory.ApplyMaterialSet(_renderers, nextMaterials);

        // 輪郭線も可否に追従させる。マテリアル差し替えと違い MaterialPropertyBlock 経由なので、
        // ゴーストマテリアルがどちらのセットに切り替わっても独立に効く。
        RefreshOutline();
    }

    /// <summary>
    /// プレビューの GameObject と、生成したマテリアルインスタンスをすべて破棄する。
    /// マテリアルは new で複製したインスタンスのため、破棄しないとメモリリークになる。
    /// </summary>
    public void Dispose()
    {
        TrapGhostMaterialFactory.DestroyMaterialSet(_validMaterials);
        TrapGhostMaterialFactory.DestroyMaterialSet(_invalidMaterials);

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

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null)
            {
                continue;
            }

            // ゴーストは実体ではないため、影を落とさないようにする。
            _renderers[i].shadowCastingMode = ShadowCastingMode.Off;
        }

        // 2セットとも「元マテリアル」を引き継ぎ元にする必要があるため、
        // 生成をすべて終えてから適用する（先に適用すると2セット目の引き継ぎ元が
        // ゴーストマテリアルになってしまう）。
        // 設置可: 元の色をそのまま引き継ぎ（Tint無し）＋青白リム。
        _validMaterials = TrapGhostMaterialFactory.CreateMaterialSet(
            _renderers,
            ghostTemplateMaterial,
            settings,
            true
        );

        // 設置不可: 赤系Tintへ寄せ＋赤リムで「置けない」ことを視覚的に伝える。
        _invalidMaterials = TrapGhostMaterialFactory.CreateMaterialSet(
            _renderers,
            ghostTemplateMaterial,
            settings,
            false
        );

        // 初期状態は「設置可」の見た目で適用しておく。
        TrapGhostMaterialFactory.ApplyMaterialSet(_renderers, _validMaterials);

        _appliedValidState = true;
    }
}
