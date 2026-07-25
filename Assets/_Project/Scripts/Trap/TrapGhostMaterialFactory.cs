using UnityEngine;

/// <summary>
/// ゴーストシェーダー（TrapCollector/TrapGhostPreview）を使った
/// 「半透明マテリアル一式」の生成・適用・破棄を担う共通ユーティリティ。
///
/// 元マテリアルのメインテクスチャと色だけを引き継ぎ、シェーダーごとテンプレートへ
/// 総取り替えするため、元のシェーダーが何であっても（URP Lit・自作 Shader Graph・
/// トゥーンシェーダー等）確実に半透明化される。
///
/// 設置プレビュー（<see cref="TrapGhostPreview"/>）と、設置ディレイ中の半透明表示
/// （<see cref="TrapArmingState"/>）の双方から使う。両者で同じ見た目を保証し、
/// シェーダープロパティ名の二重管理（片方だけ直す事故）を防ぐため、
/// 生成ロジックの実装箇所はこのクラス1つに限定する。
/// </summary>
public static class TrapGhostMaterialFactory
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

    /// <summary>
    /// Renderer 配列に対応するゴーストマテリアル一式（[Renderer][マテリアルスロット] のジャグ配列）を生成する。
    /// 各 Renderer が現在持つ sharedMaterials を引き継ぎ元として使う。
    /// 生成されたマテリアルは new によるインスタンスのため、
    /// 不要になった時点で必ず <see cref="DestroyMaterialSet"/> で破棄すること。
    /// </summary>
    /// <param name="renderers">対象の Renderer 配列</param>
    /// <param name="ghostTemplateMaterial">複製元となるゴーストテンプレート（M_TrapGhostPreview）</param>
    /// <param name="settings">不透明度・Tint・リム/全体発光をまとめた見た目設定</param>
    /// <param name="isValid">設置可なら true（Tint無し＋設置可リム色）、不可なら false（赤Tint＋設置不可リム色）</param>
    /// <returns>生成されたマテリアル一式。renderers が null の場合は null。</returns>
    public static Material[][] CreateMaterialSet(
        Renderer[] renderers,
        Material ghostTemplateMaterial,
        GhostPreviewSettings settings,
        bool isValid)
    {
        if (renderers == null)
        {
            return null;
        }

        Material[][] result = new Material[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            // 子オブジェクトの破棄などで Renderer が null になっている場合は空スロットとして扱う。
            if (renderers[i] == null)
            {
                result[i] = null;
                continue;
            }

            Material[] sourceMaterials = renderers[i].sharedMaterials;
            result[i] = new Material[sourceMaterials.Length];

            for (int j = 0; j < sourceMaterials.Length; j++)
            {
                result[i][j] = CreateGhostMaterial(
                    sourceMaterials[j],
                    ghostTemplateMaterial,
                    settings,
                    isValid
                );
            }
        }

        return result;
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
    public static Material CreateGhostMaterial(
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

        // テンプレート未設定のまま複製しようとすると例外になるため、事前に弾く。
        if (ghostTemplateMaterial == null)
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
    /// 各 Renderer が現在参照している sharedMaterials を退避する（復帰用のスナップショット）。
    ///
    /// Awake 時点ではなく「差し替え直前」に取得することが重要。
    /// CrossbowCenterLineVisual のように Awake で renderer.material（複製インスタンス）を
    /// 割り当てる演出スクリプトがあるため、Awake 時点のアセット参照を復元すると
    /// 演出インスタンスが Renderer から切り離されてアニメーションが消える
    /// （TrapInstance の回収ハイライトで実際に発生した不具合）。
    /// </summary>
    /// <returns>[Renderer][マテリアルスロット] のジャグ配列。renderers が null の場合は null。</returns>
    public static Material[][] CaptureSharedMaterials(Renderer[] renderers)
    {
        if (renderers == null)
        {
            return null;
        }

        Material[][] result = new Material[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                result[i] = null;
                continue;
            }

            result[i] = renderers[i].sharedMaterials;
        }

        return result;
    }

    /// <summary>
    /// マテリアル一式を Renderer 配列へまとめて適用する。
    /// 配列長の不一致や null 要素に対して安全に動作する。
    /// </summary>
    public static void ApplyMaterialSet(Renderer[] renderers, Material[][] materials)
    {
        if (renderers == null || materials == null)
        {
            return;
        }

        // 想定外の長さ不一致で例外を出さないよう、短い方に合わせて走査する。
        int count = Mathf.Min(renderers.Length, materials.Length);

        for (int i = 0; i < count; i++)
        {
            if (renderers[i] == null || materials[i] == null)
            {
                continue;
            }

            renderers[i].sharedMaterials = materials[i];
        }
    }

    /// <summary>
    /// 生成済みのマテリアルインスタンス群を破棄する。
    /// new で複製したインスタンスは破棄しないとメモリリークになる。
    /// </summary>
    public static void DestroyMaterialSet(Material[][] materials)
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
}
