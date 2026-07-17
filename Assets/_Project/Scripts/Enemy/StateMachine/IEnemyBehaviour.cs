using UnityEngine;

public interface IEnemyBehaviour
{
    void Initialize(
    IEnemyContext context);

    void StartHop();

    void DoHopMovement();

    void DoWindupMovement();

    bool StartCharge();

    void DoChargeMovement();

    void DoRestMovement(float progress);

    void OnIdleFinished();
    void OnHopFinished();
    void OnWindupFinished();
    void OnChargeFinished();
    void OnRestFinished();

    void PlayAttackAnimation();

    void PlayHitAnimation();

    void StopAttackAnimation();

    void StopMoveAnimation();

    bool TryStartAttack();

    bool IsAttackTargetInRange();
}