using System.Collections.Generic;

/// <summary>One logical elemental hit shared by every chained target.</summary>
public sealed class ElementalHitContext
{
    private readonly HashSet<EnemyController> _reactedTargets = new();
    private bool _primaryReactionFeedbackConsumed;

    public ElementalHitContext(
        int damage,
        int combo,
        bool fromTrap,
        ElementDefinition incomingElement)
    {
        Damage = damage;
        Combo = combo;
        FromTrap = fromTrap;
        IncomingElement = incomingElement;
    }

    public int Damage { get; }
    public int Combo { get; }
    public bool FromTrap { get; }
    public ElementDefinition IncomingElement { get; }
    public int ReactionTargetCount => _reactedTargets.Count;

    public bool TryRegisterReactionTarget(EnemyController target)
    {
        return target != null && _reactedTargets.Add(target);
    }

    public bool HasReacted(EnemyController target)
    {
        return target != null && _reactedTargets.Contains(target);
    }

    /// <summary>
    /// Returns true once for the whole logical hit. Chained reactions use this
    /// to avoid stacking strong hit-stop and camera feedback for every target.
    /// </summary>
    public bool TryConsumePrimaryReactionFeedback()
    {
        if (_primaryReactionFeedbackConsumed)
        {
            return false;
        }

        _primaryReactionFeedbackConsumed = true;
        return true;
    }
}
