/// <summary>
/// 散歩中の移動アニメーションを提供する敵Behaviour。
/// 経路や移動判断はEnemyPatrolが所有し、表示制御だけを分離する。
/// </summary>
public interface IPatrolAnimationBehaviour
{
    void StartPatrolAnimation();

    void StopPatrolAnimation();
}
