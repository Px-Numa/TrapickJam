using UnityEngine;

public class ChargeState : EnemyStateBase
{
    private float _timer;

    public ChargeState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Debug.Log("Charge Enter");

        bool success = Enemy.Behaviour.StartCharge();

        _timer = Enemy.ChargeDuration;

        if (!success)
        {
            Enemy.Behaviour.OnRestFinished();

            return;
        }

        Enemy.ResetChargeHitWall();
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        Enemy.Behaviour.DoChargeMovement();

        if (_timer <= 0f || Enemy.HasHitWall())
        {
            Enemy.Behaviour.OnChargeFinished();
        }
    }

    public override void Exit()
    {
    }
}