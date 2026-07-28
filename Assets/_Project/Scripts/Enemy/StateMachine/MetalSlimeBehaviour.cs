using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// プレイヤーと反対方向へ逃げ続けるメタルスライムの行動実装。
/// 通常スライムと同じリアクション基盤を使うが、攻撃状態には遷移しない。
/// </summary>
public sealed class MetalSlimeBehaviour :
    MonoBehaviour,
    IEnemyBehaviour,
    IDiscoveryPauseBehaviour,
    IPatrolAnimationBehaviour
{
    [Header("Animation")]
    [SerializeField] private Animator _animator;
    [Tooltip("ビックリマーク表示後、逃走を開始するまで停止する秒数です。")]
    [SerializeField, Min(0f)]
    private float _discoveryPauseDuration = 0.35f;

    [Header("Flee")]
    [Min(0f)]
    [SerializeField] private float _moveSpeed = 11f;
    [Tooltip("一度発見されてから停止するまでに進む道のりです。")]
    [Min(0.01f)]
    [SerializeField] private float _fleeTravelDistance = 12f;
    [SerializeField, Min(0.1f)]
    private float _repathInterval = 1f;
    [SerializeField, Min(1f)]
    private float _fleeDestinationRadius = 10f;
    [SerializeField, Min(0.1f)]
    private float _cornerReachDistance = 0.8f;

    private MetalSlimeController _controller;
    private IEnemyContext _context;
    private Vector3 _fleeDirection;
    private NavMeshPath _path;
    private Vector3[] _pathCorners =
        System.Array.Empty<Vector3>();
    private int _cornerIndex;
    private float _repathTimer;
    private Vector3 _lastDestination;
    private bool _hasLastDestination;
    private readonly Vector3[] _candidatePositions =
        new Vector3[3];
    private readonly float[] _candidateScores =
        new float[3];
    private float _remainingFleeDistance;
    private Vector3 _previousFleePosition;

    private static readonly int IsMovingHash =
        Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingHash =
        Animator.StringToHash("IsAttacking");
    private static readonly int HitHash =
        Animator.StringToHash("Hit");
    private const int CandidateDirectionCount = 4;

    public float DiscoveryPauseDuration =>
        _discoveryPauseDuration;

    public void Initialize(IEnemyContext context)
    {
        RuntimeNavigation.EnsureCreated(gameObject.scene);

        // NavMeshPathはUnityネイティブオブジェクトを初期化するため、
        // MonoBehaviourのコンストラクタ（フィールド初期化子）では生成できない。
        _path = new NavMeshPath();
        _pathCorners = System.Array.Empty<Vector3>();

        _context = context;
        _controller = context as MetalSlimeController;

        if (_controller == null)
        {
            Debug.LogError(
                $"[{nameof(MetalSlimeBehaviour)}] {name} requires " +
                $"{nameof(MetalSlimeController)}.",
                this
            );
        }
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }

        if (_animator == null)
        {
            Debug.LogError(
                $"[{nameof(MetalSlimeBehaviour)}] " +
                $"Animator was not found on {name}.",
                this
            );
        }
    }

    public void StartHop()
    {
        _remainingFleeDistance =
            _fleeTravelDistance;
        _previousFleePosition =
            _context.Position;
        UpdateFleeDirection();
        _repathTimer = 0f;
        PlanFleePath();

        if (_animator == null)
        {
            return;
        }

        _animator.SetBool(IsMovingHash, true);
    }

    public void DoHopMovement()
    {
        if (_controller == null ||
            _controller.PlayerTransform == null)
        {
            StopMoveAnimation();
            _context.ApplyGravityOnly();
            return;
        }

        _repathTimer -= Time.deltaTime;

        if (_repathTimer <= 0f)
        {
            PlanFleePath();
        }

        UpdatePathDirection();

        if (_fleeDirection.sqrMagnitude <= 0.001f)
        {
            _context.ApplyGravityOnly();
            return;
        }

        _context.RotateVisualToward(_fleeDirection);

        Vector3 velocity =
            _fleeDirection * _moveSpeed
            * _context.MovementSpeedMultiplier +
            _context.VerticalVelocity;

        _context.CharacterController.Move(
            velocity * Time.deltaTime
        );

        Vector3 currentPosition =
            _context.Position;
        _remainingFleeDistance -=
            HorizontalDistance(
                _previousFleePosition,
                currentPosition
            );
        _previousFleePosition = currentPosition;

    }

    public bool CanBeDiscovered()
    {
        return _controller != null &&
            _controller.IsPlayerInRange();
    }

    public void DoDiscoveryPause()
    {
        if (_controller == null ||
            _controller.PlayerTransform == null)
        {
            return;
        }

        Vector3 direction =
            _controller.PlayerTransform.position -
            _context.Position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            _context.RotateVisualToward(
                direction.normalized
            );
        }
    }

    private void PlanFleePath()
    {
        _repathTimer = _repathInterval;

        if (!RuntimeNavigation.IsReady ||
            _controller == null ||
            _controller.PlayerTransform == null)
        {
            UpdateFleeDirection();
            _pathCorners = System.Array.Empty<Vector3>();
            return;
        }

        Vector3 origin = _context.Position;
        Vector3 playerPosition =
            _controller.PlayerTransform.position;
        float bestScore = float.NegativeInfinity;
        Vector3[] bestCorners = null;
        Vector3 bestDestination = default;

        for (int i = 0; i < _candidateScores.Length; i++)
        {
            _candidateScores[i] =
                float.NegativeInfinity;
        }

        // SamplePositionは比較的軽いため全方向を調べるが、
        // 経路計算は事前評価の上位3候補だけに限定する。
        for (int i = 0;
             i < CandidateDirectionCount;
             i++)
        {
            float angle =
                Mathf.PI * 2f * i /
                CandidateDirectionCount;
            Vector3 direction = new Vector3(
                Mathf.Cos(angle),
                0f,
                Mathf.Sin(angle)
            );
            Vector3 desired =
                origin +
                direction * _fleeDestinationRadius;

            if (!NavMesh.SamplePosition(
                    desired,
                    out NavMeshHit hit,
                    _fleeDestinationRadius * 0.4f,
                    NavMesh.AllAreas))
            {
                continue;
            }

            float playerDistance =
                HorizontalDistance(
                    hit.position,
                    playerPosition
                );
            Vector3 away =
                origin - playerPosition;
            away.y = 0f;
            float awayAlignment =
                away.sqrMagnitude > 0.001f
                    ? Vector3.Dot(
                        direction,
                        away.normalized
                    )
                    : 0f;
            float backtrackPenalty =
                _hasLastDestination &&
                HorizontalDistance(
                    hit.position,
                    _lastDestination
                ) < _fleeDestinationRadius * 0.35f
                    ? 3f
                    : 0f;

            float preliminaryScore =
                playerDistance * 2f +
                awayAlignment * 4f -
                backtrackPenalty;

            InsertCandidate(
                hit.position,
                preliminaryScore
            );
        }

        for (int i = 0;
             i < _candidatePositions.Length;
             i++)
        {
            if (float.IsNegativeInfinity(
                    _candidateScores[i]))
            {
                continue;
            }

            _path.ClearCorners();

            if (!NavMesh.CalculatePath(
                    origin,
                    _candidatePositions[i],
                    NavMesh.AllAreas,
                    _path) ||
                _path.status !=
                    NavMeshPathStatus.PathComplete ||
                _path.corners.Length < 2)
            {
                continue;
            }

            float score =
                _candidateScores[i] +
                CalculatePathLength(_path.corners) *
                0.2f;

            if (score <= bestScore)
            {
                continue;
            }

            bestScore = score;
            bestCorners =
                (Vector3[])_path.corners.Clone();
            bestDestination =
                _candidatePositions[i];
        }

        if (bestCorners == null)
        {
            UpdateFleeDirection();
            _pathCorners = System.Array.Empty<Vector3>();
            return;
        }

        _pathCorners = bestCorners;
        _cornerIndex = 1;
        _lastDestination = bestDestination;
        _hasLastDestination = true;
        UpdatePathDirection();
    }

    private void InsertCandidate(
        Vector3 position,
        float score)
    {
        for (int i = 0;
             i < _candidateScores.Length;
             i++)
        {
            if (score <= _candidateScores[i])
            {
                continue;
            }

            for (int shift =
                     _candidateScores.Length - 1;
                 shift > i;
                 shift--)
            {
                _candidateScores[shift] =
                    _candidateScores[shift - 1];
                _candidatePositions[shift] =
                    _candidatePositions[shift - 1];
            }

            _candidateScores[i] = score;
            _candidatePositions[i] = position;
            return;
        }
    }

    private void UpdatePathDirection()
    {
        if (_pathCorners.Length == 0 ||
            _cornerIndex >= _pathCorners.Length)
        {
            UpdateFleeDirection();
            return;
        }

        Vector3 difference =
            _pathCorners[_cornerIndex] -
            _context.Position;
        difference.y = 0f;

        while (difference.sqrMagnitude <=
               _cornerReachDistance *
               _cornerReachDistance)
        {
            _cornerIndex++;

            if (_cornerIndex >= _pathCorners.Length)
            {
                _repathTimer = 0f;
                UpdateFleeDirection();
                return;
            }

            difference =
                _pathCorners[_cornerIndex] -
                _context.Position;
            difference.y = 0f;
        }

        _fleeDirection = difference.normalized;
    }

    private static float CalculatePathLength(
        Vector3[] corners)
    {
        float length = 0f;

        for (int i = 1; i < corners.Length; i++)
        {
            length += Vector3.Distance(
                corners[i - 1],
                corners[i]
            );
        }

        return length;
    }

    private static float HorizontalDistance(
        Vector3 a,
        Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    public bool HasFinishedFleeRoute()
    {
        return _controller == null ||
            _controller.PlayerTransform == null ||
            _remainingFleeDistance <= 0f;
    }

    private void UpdateFleeDirection()
    {
        if (_controller == null ||
            _controller.PlayerTransform == null)
        {
            _fleeDirection = Vector3.zero;
            return;
        }

        Vector3 direction =
            _context.Position -
            _controller.PlayerTransform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            _fleeDirection = direction.normalized;
            return;
        }

        // 完全に同じ座標で発見された場合も停止しない。
        if (_fleeDirection.sqrMagnitude <= 0.001f)
        {
            Vector3 fallback = -transform.forward;
            fallback.y = 0f;
            _fleeDirection = fallback.sqrMagnitude > 0.001f
                ? fallback.normalized
                : Vector3.back;
        }
    }

    public void OnIdleFinished()
    {
        if (_controller == null ||
            !_controller.IsPlayerInRange() ||
            _controller.FleeState == null)
        {
            return;
        }

        _context.StateMachine.ChangeState(
            _controller.FleeState
        );
    }

    public void StopMoveAnimation()
    {
        if (_animator == null)
        {
            return;
        }

        _animator.SetBool(IsMovingHash, false);
    }

    public void StartPatrolAnimation()
    {
        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, true);
        }
    }

    public void StopPatrolAnimation()
    {
        StopMoveAnimation();
    }

    public void PlayHitAnimation()
    {
        if (_animator != null)
        {
            _animator.SetTrigger(HitHash);
        }
    }

    public void StopAttackAnimation()
    {
        if (_animator != null)
        {
            _animator.SetBool(IsAttackingHash, false);
        }
    }

    // IEnemyBehaviourの通常スライム用フック。
    // メタルスライムは専用FleeStateのみを使用するため攻撃処理は行わない。
    public void DoWindupMovement() => _context.ApplyGravityOnly();
    public bool StartCharge() => false;
    public void DoChargeMovement() => _context.ApplyGravityOnly();
    public void DoRestMovement(float progress) => _context.ApplyGravityOnly();
    public void OnHopFinished() { }
    public void OnWindupFinished() { }
    public void OnChargeFinished() { }
    public void OnRestFinished() { }
    public void PlayAttackAnimation() { }
    public bool TryStartAttack() => false;
    public bool IsAttackTargetInRange() => false;
}
