using UnityEngine;

public interface IEnemyDamageGate
{
    bool CanTakeDamage(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext);

    void OnDamageBlocked(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext);

    void OnDamageAccepted(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext);
}
