using UnityEngine;

public class WindupState : EnemyStateBase
{
    private float _timer;

    public WindupState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        _timer = Enemy.WindupDuration;
        bool success = Enemy.Behaviour.StartCharge();

        if (success && Enemy.Behaviour is
            IChargeWindupPresentation presentation)
        {
            presentation.BeginChargeWindupPresentation();
        }
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        Enemy.Behaviour.DoWindupMovement();

        if (_timer <= 0f)
        {
            Enemy.Behaviour.OnWindupFinished();
        }
    }

    public override void Exit()
    {
        if (Enemy.Behaviour is
            IChargeWindupPresentation presentation)
        {
            presentation.EndChargeWindupPresentation();
        }
    }
}
