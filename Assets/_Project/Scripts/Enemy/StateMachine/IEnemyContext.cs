using UnityEngine;

public interface IEnemyContext
{
    Transform GetCurrentTarget();

    bool IsChaseTargetInRange();

    Transform PlayerTransform { get; }

    CharacterController CharacterController { get; }

    Vector3 VerticalVelocity { get; set; }

    Vector3 ChargeDirection { get; set; }

    Vector3 Position { get; }

    float CurrentChargeSpeed { get; set; }

    float DiscoveryHopForce { get; }

    float HopMinDuration { get; }

    float WindupRetreatSpeed { get; }

    float ChargeSpeed { get; }

    float MovementSpeedMultiplier { get; }

    float AttackRange { get; }

    void RotateVisualToward(Vector3 direction);

    void ApplyGravityOnly();

    EnemyStateMachine StateMachine { get; }

    IdleState IdleState { get; }

    HopState HopState { get; }

    WindupState WindupState { get; }

    ChargeState ChargeState { get; }

    RestState RestState { get; }

    SlimeAttackState SlimeAttackState { get; }

    GolemAttackState GolemAttackState { get; }

}
