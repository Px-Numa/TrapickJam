using UnityEngine;

/// <summary>
/// ビックリマークの表示直後、敵が行動を開始する前に一瞬停止する状態。
/// </summary>
public sealed class DiscoveryPauseState : EnemyStateBase
{
    private float _timer;

    public DiscoveryPauseState(EnemyController enemy)
        : base(enemy)
    {
    }

    public void Setup(float duration)
    {
        _timer = Mathf.Max(0f, duration);
    }

    public override void Enter()
    {
        Enemy.StopMovement();
        Enemy.Behaviour.StopMoveAnimation();
        Enemy.Behaviour.StopAttackAnimation();
    }

    public override void Tick()
    {
        if (Enemy.Behaviour is
            IDiscoveryPauseBehaviour discoveryPause)
        {
            discoveryPause.DoDiscoveryPause();
        }

        Enemy.ApplyGravityOnly();

        _timer -= Time.deltaTime;

        if (_timer > 0f)
        {
            return;
        }

        Enemy.Behaviour.OnIdleFinished();

        // 発見中に対象が消えた場合など、Behaviourが遷移しなかったときの
        // 安全なフォールバック。
        if (Enemy.StateMachine.CurrentState == this)
        {
            Enemy.StateMachine.ChangeState(Enemy.IdleState);
        }
    }
}
