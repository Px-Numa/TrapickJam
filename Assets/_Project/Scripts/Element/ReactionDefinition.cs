using UnityEngine;

/// <summary>
/// 属性反応の抽象基底 ScriptableObject（データ層）。
/// 「炎上」など個々の反応はこれを継承して <see cref="Execute"/> に効果を実装する。
/// 新しい反応を追加するときは、本クラスを継承した SO を作り、
/// <see cref="ElementReactionTable"/> にルールを1行足すだけでよい（拡張点）。
/// </summary>
public abstract class ReactionDefinition : ScriptableObject
{
    /// <summary>
    /// 反応が発生した瞬間に呼ばれ、対象の敵へ効果を適用する。
    /// バーストダメージや DoT など、追加の被弾は属性を渡さずに
    /// <see cref="EnemyController.TakeDamage"/> を呼ぶこと（属性状態処理への再入・二重発火を避けるため）。
    /// </summary>
    public abstract void Execute(EnemyController target);

    public virtual void Execute(
        EnemyController target,
        ElementalHitContext context)
    {
        Execute(target);
    }

    /// <summary>
    /// 反応の結果として敵が遷移する属性状態。無ければ null（＝反応後は属性状態なし）。
    /// </summary>
    public abstract ElementDefinition ResultingElement { get; }

    /// <summary>
    /// 反応後の属性状態を維持する秒数。
    /// 0 以下なら <see cref="ElementDefinition.StatusDuration"/> の既定値を用いる。
    /// </summary>
    public virtual float ResultingStatusDuration => 0f;
}
