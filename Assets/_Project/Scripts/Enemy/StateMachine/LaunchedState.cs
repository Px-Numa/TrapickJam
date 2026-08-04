using UnityEngine;

public class LaunchedState : EnemyStateBase
{
    private float _minAirTime;

    public LaunchedState(EnemyController enemy)
        : base(enemy)
    {
    }

    public void Setup(float minAirTime)
    {
        _minAirTime = minAirTime;
    }

    public override void Enter()
    {
    }

    public override void Tick()
    {
        _minAirTime -= Time.deltaTime;

        // 吹っ飛び移動を進め、完了したか（減速系は終端速度到達、等速系は着地）を受け取る。
        bool completed = Enemy.DoLaunchMovement();

        // 離地直後の isGrounded 誤検知を防ぐ最低滞空時間の保証。
        if (_minAirTime > 0f)
        {
            return;
        }

        // リファクタ前 DoLaunch() と同様、移動の完了判定で終了する。
        // 角0°の水平発射でも、LaunchMovement が減速し切る（速度0）まで Launched を継続させ、
        // スライドのリアクションを最後まで再生する。
        if (!completed)
        {
            return;
        }

        if (Enemy.HasPendingStun())
        {
            float duration;

            Enemy.ConsumePendingStun(out duration);

            Enemy.ForceStun(duration);

            return;
        }

        // 死亡猶予中の敵は待機（＝索敵の再開）ではなく DyingState へ戻る。
        Enemy.StateMachine.ChangeState(
            Enemy.NeutralState
        );
    }

    public override void Exit()
    {
    }
}