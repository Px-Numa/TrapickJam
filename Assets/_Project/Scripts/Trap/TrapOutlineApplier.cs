using UnityEngine;

/// <summary>
/// 設置トラップのアウトラインの色・太さを、Renderer 単位で流し込むユーティリティ。
///
/// 【なぜスクリプトで流し込むのか】
/// 線そのものは PC_Renderer の Render Objects が描く。ただし Render Objects は
/// 「レイヤー単位で1つの上書きマテリアルを適用する」仕組みのため、
/// マテリアルの設定だけではトラップごとに色を変えられない。
/// MaterialPropertyBlock（MPB）は Renderer 単位で、上書きマテリアルで描画される場合にも
/// 適用されるので、これを使ってカテゴリ色を注入する。
///
/// 【呼び出し元】
/// TrapInstance.Start から呼ばれる。TrapInstance は全トラップ Prefab のルートに
/// 必ず付くため、新しいトラップを追加しても Prefab 側の設定なしに自動で色が付く。
///
/// 【設置前のインスタンスについて】
/// インベントリ内や設置ゴーストのインスタンスにも MPB は書き込まれるが、
/// Render Objects がレイヤー Trap で対象を絞るため線は描画されない。
/// 設置時に TrapPlacementController がレイヤーを Trap へ変更した瞬間から線が出る。
/// </summary>
public static class TrapOutlineApplier
{
    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineColorOccludedId = Shader.PropertyToID("_OutlineColorOccluded");
    private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    // MPB は使い回しても Renderer 側へ値がコピーされるため、
    // 毎回 new せず静的に1つ保持して GC を避ける（RimLightApplier と同じ方針）。
    private static MaterialPropertyBlock _properties;

    /// <summary>
    /// root 以下の全 Renderer に、トラップ分類に応じたアウトラインの色と太さを適用する。
    /// 設置済みトラップ向け。何度呼んでも安全（冪等）。
    /// </summary>
    public static void Apply(GameObject root, TrapInstance.TrapCategory category)
    {
        TrapOutlineSettings settings = TrapOutlineSettings.Resolve();

        if (settings == null)
        {
            return;
        }

        ApplyColors(root, settings.GetColor(category), settings.GetOccludedColor(category));
    }

    /// <summary>
    /// root 以下の全 Renderer に、指定した色でアウトラインを適用する。
    /// 設置プレビュー（ゴースト）のように、分類ではなく状態で色を決める用途に使う。
    /// </summary>
    public static void ApplyColor(GameObject root, Color color)
    {
        TrapOutlineSettings settings = TrapOutlineSettings.Resolve();

        if (settings == null)
        {
            return;
        }

        // 遮蔽時は設置済みトラップと同じ係数を掛け、壁の裏での見え方を揃える。
        ApplyColors(root, color, color * settings.OccludedTint);
    }

    /// <summary>
    /// root 以下のアウトラインを非表示にする。
    /// 設置プレビューが設置不可のときのように、「線を出さないこと自体が情報になる」場面で使う。
    /// </summary>
    public static void Hide(GameObject root)
    {
        // 太さ 0 にすると膨張量が 0 になり、輪郭が本体に完全に隠れて見えなくなる。
        // Renderer Feature 側の ON/OFF では対象を個別に制御できないため、この方式を採る。
        ApplyInternal(root, Color.clear, Color.clear, 0f);
    }

    private static void ApplyColors(GameObject root, Color color, Color occludedColor)
    {
        TrapOutlineSettings settings = TrapOutlineSettings.Resolve();

        if (settings == null)
        {
            return;
        }

        // 設定側で無効化されている場合は太さ 0 を流し込み、線を消す。
        // Renderer Feature 側を触らずに Play 中の比較ができるようにするため。
        ApplyInternal(root, color, occludedColor, settings.Enabled ? settings.Width : 0f);
    }

    private static void ApplyInternal(GameObject root, Color color, Color occludedColor, float width)
    {
        if (root == null)
        {
            return;
        }

        _properties ??= new MaterialPropertyBlock();

        // 非活性の子（収納状態の腕など、後から有効化される部位）も対象に含める。
        // 有効化された瞬間に線だけ色が付いていない状態になるのを防ぐため。
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer target = renderers[i];

            if (target == null)
            {
                continue;
            }

            // SetPropertyBlock はブロック全体を置き換えるため、先に現在の内容を読み出す。
            // これを省くと RimLightApplier など他システムが設定したプロパティを消してしまう。
            target.GetPropertyBlock(_properties);

            _properties.SetColor(OutlineColorId, color);
            _properties.SetColor(OutlineColorOccludedId, occludedColor);
            _properties.SetFloat(OutlineWidthId, IsExcluded(target) ? 0f : width);

            target.SetPropertyBlock(_properties);
        }
    }

    private static bool IsExcluded(Renderer target)
    {
        // パーティクルは板ポリのエフェクトで、膨らませても輪郭にならない。
        if (target is ParticleSystemRenderer)
        {
            return true;
        }

        // 発光ギミックなど、線を出すと形が読みにくくなる部位は
        // TrapOutlineExcluded を付けてサブツリーごと除外できるようにしている。
        return target.GetComponentInParent<TrapOutlineExcluded>(true) != null;
    }
}
