/// <summary>
/// HP が 0 になったあとの死亡猶予（赤点滅）中の状態。
///
/// オーバーキルシステムでは、トラップの致死打を受けた敵が即死せず一定時間だけ生き残る。
/// その間は「完全に行動停止・無害化」する仕様のため、索敵も突進も攻撃も行わず、重力だけを適用する。
/// プレイヤーへの接触ダメージは突進系の状態からしか発生しないため、この状態に固定するだけで無害化される。
///
/// 自分からは他の状態へ遷移しない。トラップによる吹っ飛ばし（<see cref="LaunchedState"/>）や
/// 拘束（<see cref="StunnedState"/>）には入り得るが、それらは終了時に
/// <see cref="EnemyController.NeutralState"/> 経由でこの状態へ戻ってくる。
///
/// なお当たり判定（CharacterController）は無効化しない。押し合いなどの物理衝突は猶予中も維持する。
/// </summary>
public class DyingState : EnemyStateBase
{
    public DyingState(EnemyController enemy)
        : base(enemy)
    {
    }

    public override void Enter()
    {
        Enemy.StopMovement();

        Enemy.Behaviour.StopMoveAnimation();
        Enemy.Behaviour.StopAttackAnimation();
    }

    public override void Tick()
    {
        Enemy.ApplyGravityOnly();
    }
}
