public abstract class EnemyStateBase : IEnemyState
{
    protected EnemyController Enemy;

    protected EnemyStateBase(EnemyController enemy)
    {
        Enemy = enemy;
    }

    public virtual void Enter()
    {
    }

    public virtual void Tick()
    {
    }

    public virtual void Exit()
    {
    }
}