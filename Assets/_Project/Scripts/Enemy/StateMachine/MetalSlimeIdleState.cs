/// <summary>
/// メタルスライムの待機状態。
/// デコイには反応せず、プレイヤーが近づいた場合だけ逃走を開始する。
/// </summary>
public sealed class MetalSlimeIdleState : IdleState
{
    public MetalSlimeIdleState(EnemyController enemy)
        : base(enemy)
    {
    }

    protected override bool IsActivationTargetInRange()
    {
        return Enemy is MetalSlimeController controller &&
            controller.CanStartFlee();
    }
}
