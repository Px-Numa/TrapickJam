using UnityEngine;

public class SlimeBehaviour :
    MonoBehaviour,
    IEnemyBehaviour
{
    private Vector3 _hopDirection;

    private IEnemyContext _context;

    // 標的（デコイ優先 → 無ければプレイヤー）が攻撃範囲内かを判定する。
    // ※現状どこからも呼ばれていない死にコードだが、将来スライムの攻撃遷移を実装したときに
    //   デコイにも反応させられるよう、標的取得は GetCurrentTarget() に統一しておく。
    private bool IsInAttackRange()
    {
        Transform target = _context.GetCurrentTarget();
        if (target == null)
            return false;

        float distance =
            Vector3.Distance(
                _context.Position,
                target.position
            );

        return distance <= _context.AttackRange;
    }

    public void Initialize(
        IEnemyContext context)
    {
        _context = context;
    }

    public void StartHop()
    {
        // 標的は必ず GetCurrentTarget() から取得する（検知範囲内にデコイがあればデコイ優先）。
        // 標的が居ない（プレイヤー未発見など）場合はホップ方向を更新せず、直前の向きを維持する。
        Transform target = _context.GetCurrentTarget();

        if (target != null)
        {
            Vector3 dir =
                target.position
                - _context.Position;

            dir.y = 0f;

            if (dir.sqrMagnitude > 0.001f)
            {
                _hopDirection = dir.normalized;
            }
        }

        Vector3 velocity =
            _context.VerticalVelocity;

        velocity.y = 4f;

        _context.VerticalVelocity =
            velocity;
    }

    public void DoHopMovement()
    {
        Vector3 velocity =
      _hopDirection * 2f
      + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void DoWindupMovement()
    {
        // 標的（デコイ優先 → 無ければプレイヤー）を基準に後退する。標的が居なければ重力のみ適用。
        Transform target = _context.GetCurrentTarget();
        if (target == null)
        {
            _context.ApplyGravityOnly();
            return;
        }

        Vector3 dirToTarget =
            target.position
            - _context.CharacterController.transform.position;

        dirToTarget.y = 0f;

        if (dirToTarget.sqrMagnitude < 0.001f)
        {
            _context.ApplyGravityOnly();
            return;
        }

        dirToTarget.Normalize();

        _context.RotateVisualToward(
            dirToTarget
        );

        Vector3 velocity =
            -dirToTarget
            * _context.WindupRetreatSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public bool StartCharge()
    {
        // 突進方向も標的（デコイ優先 → 無ければプレイヤー）へ向ける。標的が居なければ突進失敗。
        Transform target = _context.GetCurrentTarget();
        if (target == null)
        {
            return false;
        }

        Vector3 dir =
            target.position
            - _context.CharacterController.transform.position;

        dir.y = 0f;

        if (dir.sqrMagnitude < 0.001f)
        {
            return false;
        }

        Vector3 velocity =
            _context.VerticalVelocity;

        velocity.y = 8f;

        _context.VerticalVelocity =
            velocity;

        _context.ChargeDirection =
            dir.normalized;

        _context.CurrentChargeSpeed =
            4f;

        return true;
    }

    public void DoChargeMovement()
    {
        _context.RotateVisualToward(_context.ChargeDirection);

        Vector3 velocity =
            _context.ChargeDirection
            * _context.CurrentChargeSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );

    }

    public void DoRestMovement(float progress)
    {
        _context.CurrentChargeSpeed =
         Mathf.Lerp(
             _context.ChargeSpeed,
             0f,
             progress
         );

        Vector3 velocity =
            _context.ChargeDirection
            * _context.CurrentChargeSpeed
            + _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public void OnIdleFinished()
    {
        _context.StateMachine.ChangeState(
            _context.HopState
        );
    }

    public void OnHopFinished()
    {
        _context.StateMachine.ChangeState(
        _context.ChargeState
        );
        return;
    }

    public void OnWindupFinished()
    {
        _context.StateMachine.ChangeState(
            _context.ChargeState
        );
    }

    public void OnChargeFinished()
    {
        _context.StateMachine.ChangeState(
            _context.RestState
        );
    }

    public void OnRestFinished()
    {
        _context.StateMachine.ChangeState(
            _context.IdleState
        );
    }
}