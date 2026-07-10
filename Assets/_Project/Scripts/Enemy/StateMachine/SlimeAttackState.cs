using UnityEngine;

public class SlimeAttackState : EnemyStateBase
{
    private float _timer;

    private bool _hasAttacked;

    public SlimeAttackState(
        EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.Behaviour.PlayAttackAnimation();

        _timer = 0.8f;

        _hasAttacked = false;
    }

    public override void Tick()
    {
        _timer -= Time.deltaTime;

        if (!_hasAttacked &&
            _timer <= 0.5f)
        {
            _hasAttacked = true;

            Debug.Log("Player Damage");
        }

        if (_timer <= 0f)
        {
            Enemy.Behaviour.OnRestFinished();
        }
    }

    public override void Exit()
    {
    }
}