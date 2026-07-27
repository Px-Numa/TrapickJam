using UnityEngine;

/// <summary>
/// 予備動作、跳躍、着地衝撃波、着地硬直を順に管理する。
/// </summary>
public sealed class KingSlimeStampState :
    EnemyStateBase
{
    private enum Phase
    {
        Windup,
        Airborne,
        LandingSync,
        Recovery
    }

    private readonly KingSlimeBehaviour _behaviour;
    private Phase _phase;
    private float _phaseTimer;
    private float _airTime;
    private bool _hasImpacted;

    public KingSlimeStampState(
        EnemyController enemy,
        KingSlimeBehaviour behaviour)
        : base(enemy)
    {
        _behaviour = behaviour;
    }

    public override void Enter()
    {
        Enemy.StopMovement();
        _phase = Phase.Windup;
        _phaseTimer =
            _behaviour.StampWindupDuration;
        _airTime = 0f;
        _hasImpacted = false;
        _behaviour.BeginStamp();
    }

    public override void Tick()
    {
        switch (_phase)
        {
            case Phase.Windup:
                TickWindup();
                break;

            case Phase.Airborne:
                TickAirborne();
                break;

            case Phase.LandingSync:
                TickLandingSync();
                break;

            case Phase.Recovery:
                TickRecovery();
                break;
        }
    }

    public override void Exit()
    {
        _behaviour.CancelStamp();
        Enemy.StopMovement();
    }

    private void TickWindup()
    {
        Enemy.ApplyGravityOnly();
        _behaviour.FaceStampDestination();
        _phaseTimer -= Time.deltaTime;

        if (_phaseTimer > 0f)
        {
            return;
        }

        _phase = Phase.Airborne;
        _behaviour.LaunchStamp();
    }

    private void TickAirborne()
    {
        _airTime += Time.deltaTime;
        _behaviour.DoStampMovement();
        _behaviour.HasReachedStampImpactFrame();

        bool hasLanded =
            _airTime >=
                _behaviour.StampMinimumAirTime &&
            Enemy.CharacterController.isGrounded &&
            Enemy.VerticalVelocity.y <= 0f;
        bool hasTimedOut =
            _airTime >=
                _behaviour.StampMaximumAirTime;

        if (!hasLanded && !hasTimedOut)
        {
            return;
        }

        _behaviour.StopStampTravel();
        _phase = Phase.LandingSync;
        _phaseTimer =
            _behaviour.StampImpactSyncTimeout;
    }

    private void TickLandingSync()
    {
        Enemy.ApplyGravityOnly();
        _phaseTimer -= Time.deltaTime;

        if (!_behaviour.HasReachedStampImpactFrame() &&
            _phaseTimer > 0f)
        {
            return;
        }

        if (!_hasImpacted)
        {
            _hasImpacted = true;
            _behaviour.ApplyStampImpact();
        }

        _phase = Phase.Recovery;
        _phaseTimer =
            _behaviour.StampRecoveryDuration;
    }

    private void TickRecovery()
    {
        Enemy.ApplyGravityOnly();
        _phaseTimer -= Time.deltaTime;

        if (_phaseTimer > 0f)
        {
            return;
        }

        Enemy.StateMachine.ChangeState(
            Enemy.IsActivationTargetInRange()
                ? Enemy.HopState
                : Enemy.IdleState
        );
    }
}
