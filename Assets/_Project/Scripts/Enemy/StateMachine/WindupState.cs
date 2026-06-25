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
        Debug.Log("Windup Enter");

        _timer = Enemy.WindupDuration;

        Debug.Log(Enemy.Behaviour.StartCharge());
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
    }
}