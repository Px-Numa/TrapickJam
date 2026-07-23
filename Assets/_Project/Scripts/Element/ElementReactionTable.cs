using UnityEngine;

/// <summary>
/// 「(現在の属性状態, 新たに受けた属性) → 反応」の対応表（データ層）。
/// 敵はこの表を1つ参照し、被弾時に反応の有無を問い合わせる。
/// ルールを増やすだけで反応の組み合わせを拡張できる。
/// </summary>
[CreateAssetMenu(fileName = "ElementReactionTable", menuName = "TrapCollector/ElementReactionTable")]
public class ElementReactionTable : ScriptableObject
{
    [System.Serializable]
    private struct Rule
    {
        [Tooltip("敵が現在なっている属性状態")]
        public ElementDefinition CurrentElement;
        [Tooltip("新たに受けた攻撃の属性")]
        public ElementDefinition IncomingElement;
        [Tooltip("発生する反応")]
        public ReactionDefinition Reaction;
    }

    [SerializeField] private Rule[] _rules = new Rule[0];

    /// <summary>
    /// 現在の属性状態と新規属性の組に対応する反応を返す。
    /// 対応が無ければ null（＝上書き扱い）。
    /// </summary>
    public ReactionDefinition FindReaction(ElementDefinition current, ElementDefinition incoming)
    {
        if (current == null || incoming == null)
        {
            return null;
        }

        for (int i = 0; i < _rules.Length; i++)
        {
            Rule rule = _rules[i];

            if (rule.CurrentElement == current
                && rule.IncomingElement == incoming
                && rule.Reaction != null)
            {
                return rule.Reaction;
            }
        }

        return null;
    }
}
