using UnityEngine;

public class RestState : EnemyStateBase
{
    private float _timer;
    private float _duration;

    public RestState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        _duration =
            Mathf.Max(
                0.0001f,
                Enemy.BrakeDuration
            );
        _timer = _duration;
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        float progress =
            1.0f - Mathf.Clamp01(_timer / _duration);

        Enemy.Behaviour.DoRestMovement(progress);

        if (_timer <= 0f)
        {
            Enemy.Behaviour.OnRestFinished();
        }
    }

    public override void Exit()
    {
        Enemy.StopMovement();
    }
}
