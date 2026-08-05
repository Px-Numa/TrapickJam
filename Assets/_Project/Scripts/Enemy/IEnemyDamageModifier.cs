public interface IEnemyDamageModifier
{
    int ModifyBaseDamage(
        int amount,
        ElementDefinition element,
        int combo,
        bool fromTrap,
        ElementalHitContext elementalContext);
}
