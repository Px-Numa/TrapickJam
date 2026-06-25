using UnityEngine;

public class SlimeAttackState : EnemyStateBase
{
    public SlimeAttackState(
      EnemyController enemy)
      : base(enemy)
    {
    }

    public override void Enter()
    {
        Debug.Log("Slime Attack");
    }

    public override void Tick()
    {

    }

    public override void Exit()
    {

    }
}