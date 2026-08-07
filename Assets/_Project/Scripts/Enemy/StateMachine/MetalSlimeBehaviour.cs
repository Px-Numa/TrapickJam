using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// プレイヤーから離れる方向の通路を選び、通路中央を走るメタルスライム。
/// </summary>
public sealed class MetalSlimeBehaviour :
    MonoBehaviour,
    IEnemyBehaviour,
    IDiscoveryPauseBehaviour,
    IPatrolAnimationBehaviour
{
    [Header("Animation")]
    [SerializeField] private Animator _animator;
    [Tooltip("発見演出後、逃走を始めるまで停止する秒数です。")]
    [SerializeField, Min(0f)]
    private float _discoveryPauseDuration = 0.35f;

    [Header("Flee")]
    [SerializeField, Min(0f)]
    private float _moveSpeed = 11f;

    private const int DirectionSamples = 16;
    private const float DirectionEpsilon = 0.001f;
    private const float BlockedReplanDuration = 0.2f;
    private const float FollowStopGapRatio = 0.1f;
    private const float FollowFullSpeedGapRatio = 1.5f;

    private MetalSlimeController _controller;
    private IEnemyContext _context;
    private Vector3 _travelDirection;
    private Vector3 _lanePoint;
    private Vector3 _laneDirection;
    private float _corridorHalfWidth;
    private float _navigationExtent;
    private float _blockedDuration;
    private bool _hasLane;
    private bool _junctionDetectionArmed;
    private bool _finishedFlee;
    private int _enemyMask;

    private readonly RaycastHit[] _enemyHits = new RaycastHit[8];
    private readonly Vector3[] _directionCandidates =
        new Vector3[DirectionSamples];
    private readonly float[] _directionClearances =
        new float[DirectionSamples];

    private static readonly int IsMovingHash =
        Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingHash =
        Animator.StringToHash("IsAttacking");
    private static readonly int HitHash =
        Animator.StringToHash("Hit");

    public float DiscoveryPauseDuration => _discoveryPauseDuration;

    public void Initialize(IEnemyContext context)
    {
        RuntimeNavigation.EnsureCreated(gameObject.scene);

        _context = context;
        _controller = context as MetalSlimeController;
        _enemyMask = LayerMask.GetMask("Enemy");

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
                $"[{nameof(MetalSlimeBehaviour)}] Animator was not found on {name}.",
                this
            );
        }
    }

    public void StartHop()
    {
        _finishedFlee = false;
        _blockedDuration = 0f;
        ChooseTravelDirection(Vector3.zero);

        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, true);
        }
    }

    public void DoHopMovement()
    {
        if (_controller == null ||
            _controller.PlayerTransform == null)
        {
            FinishFlee();
            _context.ApplyGravityOnly();
            return;
        }

        // 発見直後に RuntimeNavigation の構築が終わっていなくても、
        // 次のフレームから自動的に再試行する。
        if (_travelDirection.sqrMagnitude <= DirectionEpsilon &&
            !ChooseTravelDirection(Vector3.zero))
        {
            _context.ApplyGravityOnly();
            return;
        }

        if (!TryGetNavMeshPosition(out Vector3 navPosition))
        {
            Replan(_travelDirection);
            _context.ApplyGravityOnly();
            return;
        }

        UpdateLane(navPosition);
        bool isJunction = IsJunction(navPosition);

        if (_junctionDetectionArmed && isJunction)
        {
            FinishFlee();
            _context.ApplyGravityOnly();
            return;
        }

        if (_hasLane && !isJunction)
        {
            _junctionDetectionArmed = true;
        }

        if (IsTravelDirectionEnding(navPosition))
        {
            Replan(_travelDirection);
            _context.ApplyGravityOnly();
            return;
        }

        Move(GetCenteredDirection());
    }

    public bool HasFinishedFleeRoute()
    {
        return _controller == null ||
            _controller.PlayerTransform == null ||
            _finishedFlee;
    }

    public bool CanBeDiscovered()
    {
        return _controller != null && _controller.IsPlayerInRange();
    }

    public void DoDiscoveryPause()
    {
        if (_controller == null ||
            _controller.PlayerTransform == null)
        {
            return;
        }

        Vector3 direction =
            _controller.PlayerTransform.position - _context.Position;
        direction.y = 0f;

        if (direction.sqrMagnitude > DirectionEpsilon)
        {
            _context.RotateVisualToward(direction.normalized);
        }
    }

    private bool ChooseTravelDirection(Vector3 avoidDirection)
    {
        if (!RuntimeNavigation.IsReady ||
            _controller == null ||
            _controller.PlayerTransform == null ||
            !TryGetNavMeshPosition(out Vector3 origin))
        {
            _travelDirection = Vector3.zero;
            return false;
        }

        EnsureNavigationExtent();

        Vector3 away =
            _context.Position - _controller.PlayerTransform.position;
        away.y = 0f;

        if (away.sqrMagnitude <= DirectionEpsilon)
        {
            away = -transform.forward;
            away.y = 0f;
        }

        if (away.sqrMagnitude <= DirectionEpsilon)
        {
            away = Vector3.back;
        }

        away.Normalize();

        float maximumClearance = 0f;

        for (int i = 0; i < DirectionSamples; i++)
        {
            _directionCandidates[i] =
                Quaternion.Euler(0f, 360f * i / DirectionSamples, 0f) * away;
            _directionClearances[i] = GetTravelClearance(
                origin,
                _directionCandidates[i]
            );
            maximumClearance = Mathf.Max(
                maximumClearance,
                _directionClearances[i]
            );
        }

        float diameter = GetWorldDiameter();
        float usefulClearance = Mathf.Min(
            maximumClearance,
            diameter * 3f
        );

        int bestIndex = FindBestDirection(
            _directionCandidates,
            _directionClearances,
            away,
            avoidDirection,
            usefulClearance,
            true
        );

        if (bestIndex < 0)
        {
            bestIndex = FindBestDirection(
                _directionCandidates,
                _directionClearances,
                away,
                avoidDirection,
                Mathf.Min(maximumClearance, diameter * 0.75f),
                false
            );
        }

        if (bestIndex < 0)
        {
            _travelDirection = Vector3.zero;
            return false;
        }

        _travelDirection = _directionCandidates[bestIndex];
        _hasLane = false;
        _junctionDetectionArmed = false;
        _blockedDuration = 0f;
        UpdateLane(origin);
        return true;
    }

    private static int FindBestDirection(
        Vector3[] directions,
        float[] clearances,
        Vector3 away,
        Vector3 avoidDirection,
        float minimumClearance,
        bool excludeAvoidedDirection)
    {
        int bestIndex = -1;
        float bestScore = float.NegativeInfinity;
        float maximumClearance = 0f;

        for (int i = 0; i < clearances.Length; i++)
        {
            maximumClearance = Mathf.Max(maximumClearance, clearances[i]);
        }

        for (int i = 0; i < directions.Length; i++)
        {
            float fleeAlignment =
                Vector3.Dot(directions[i], away);

            // 別個体や行き止まりを避ける場合でも、
            // プレイヤーへ近づく方向は逃走候補にしない。
            if (fleeAlignment < -DirectionEpsilon ||
                clearances[i] < minimumClearance ||
                (excludeAvoidedDirection &&
                 avoidDirection.sqrMagnitude > DirectionEpsilon &&
                 Vector3.Dot(directions[i], avoidDirection) > 0.65f))
            {
                continue;
            }

            float score = fleeAlignment * 2f;

            if (maximumClearance > DirectionEpsilon)
            {
                score += clearances[i] / maximumClearance;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private float GetTravelClearance(Vector3 origin, Vector3 direction)
    {
        // 他のメタルスライムは一時的な先行車として扱う。
        // 経路の空き距離には含めず、Moveで追従速度だけを調整する。
        return GetNavMeshClearance(
            origin,
            direction,
            _navigationExtent
        );
    }

    private bool TryGetOtherSlimeAhead(
        Vector3 direction,
        float maximumDistance,
        out float nearestDistance)
    {
        CharacterController characterController =
            _context.CharacterController;
        Vector3 scale = characterController.transform.lossyScale;
        float radius = characterController.radius * Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.z)
        );
        Vector3 center =
            characterController.transform.TransformPoint(characterController.center);
        int hitCount = Physics.SphereCastNonAlloc(
            center,
            radius * 0.9f,
            direction,
            _enemyHits,
            maximumDistance,
            _enemyMask,
            QueryTriggerInteraction.Ignore
        );
        nearestDistance = maximumDistance;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            MetalSlimeController other =
                _enemyHits[i].collider.GetComponentInParent<MetalSlimeController>();

            if (other == null || other == _controller)
            {
                continue;
            }

            Vector3 toOther =
                other.transform.position - _context.Position;
            toOther.y = 0f;

            if (Vector3.Dot(toOther, direction) <=
                GetWorldDiameter() * FollowStopGapRatio)
            {
                continue;
            }

            found = true;
            nearestDistance = Mathf.Min(
                nearestDistance,
                _enemyHits[i].distance
            );
        }

        return found;
    }

    private bool IsJunction(Vector3 origin)
    {
        if (!_hasLane)
        {
            return false;
        }

        float branchDistance =
            _corridorHalfWidth + GetWorldDiameter() * 2f;
        Vector3 left = Vector3.Cross(Vector3.up, _travelDirection);
        float forwardClearance = GetNavMeshClearance(
            origin,
            _travelDirection,
            branchDistance
        );
        float leftClearance = GetNavMeshClearance(
            origin,
            left,
            branchDistance
        );
        float rightClearance = GetNavMeshClearance(
            origin,
            -left,
            branchDistance
        );
        float openingThreshold =
            _corridorHalfWidth + GetWorldDiameter() * 0.5f;
        int openExitCount = 0;

        openExitCount += forwardClearance > openingThreshold ? 1 : 0;
        openExitCount += leftClearance > openingThreshold ? 1 : 0;
        openExitCount += rightClearance > openingThreshold ? 1 : 0;

        // 後方を除いて二方向以上へ進める場所だけをT字路・十字路とみなす。
        // L字角はそのまま次の方向へ選び直す。
        return openExitCount >= 2;
    }

    private bool IsTravelDirectionEnding(Vector3 origin)
    {
        float diameter = GetWorldDiameter();

        return GetNavMeshClearance(
            origin,
            _travelDirection,
            diameter
        ) < diameter * 0.75f;
    }

    private void UpdateLane(Vector3 origin)
    {
        Vector3 left = Vector3.Cross(Vector3.up, _travelDirection);
        float probeDistance = Mathf.Min(
            _navigationExtent,
            GetWorldDiameter() * 6f
        );

        if (!TryGetEdgeDistance(origin, left, probeDistance, out float leftDistance) ||
            !TryGetEdgeDistance(origin, -left, probeDistance, out float rightDistance))
        {
            return;
        }

        float halfWidth = (leftDistance + rightDistance) * 0.5f;

        // 交差点の大きな空間を新しい「通路幅」として覚えない。
        if (_corridorHalfWidth > DirectionEpsilon &&
            halfWidth > _corridorHalfWidth + GetWorldDiameter() * 0.5f)
        {
            return;
        }

        _corridorHalfWidth = halfWidth;
        _laneDirection = _travelDirection;
        _lanePoint = origin +
            left * ((leftDistance - rightDistance) * 0.5f);
        _hasLane = true;
    }

    private Vector3 GetCenteredDirection()
    {
        if (!_hasLane)
        {
            return _travelDirection;
        }

        Vector3 left = Vector3.Cross(Vector3.up, _laneDirection);
        Vector3 toLane = _lanePoint - _context.Position;
        toLane.y = 0f;
        float correction = Mathf.Clamp(
            Vector3.Dot(toLane, left) / GetWorldDiameter(),
            -0.8f,
            0.8f
        );

        return (_travelDirection + left * correction).normalized;
    }

    private void Move(Vector3 direction)
    {
        direction = RemovePlayerApproach(direction);

        if (direction.sqrMagnitude <= DirectionEpsilon)
        {
            _context.ApplyGravityOnly();
            return;
        }

        _context.RotateVisualToward(direction);

        float followSpeedMultiplier =
            GetFollowSpeedMultiplier(direction, out bool isFollowing);
        float horizontalSpeed =
            _moveSpeed * _context.MovementSpeedMultiplier *
            followSpeedMultiplier;
        Vector3 velocity =
            direction * horizontalSpeed + _context.VerticalVelocity;
        Vector3 previousPosition = _context.Position;
        CollisionFlags flags = _context.CharacterController.Move(
            velocity * Time.deltaTime
        );
        float travelled = HorizontalDistance(previousPosition, _context.Position);
        float expected = horizontalSpeed * Time.deltaTime;
        bool blocked =
            (flags & CollisionFlags.Sides) != 0 ||
            (expected > DirectionEpsilon && travelled < expected * 0.15f);

        // 先行個体に追いついた停止は壁詰まりではない。
        // 同じ逃走路を保ったまま、先行個体が進むのを待つ。
        _blockedDuration = blocked && !isFollowing
            ? _blockedDuration + Time.deltaTime
            : 0f;

        if (_blockedDuration >= BlockedReplanDuration)
        {
            Replan(_travelDirection);
        }
    }

    private float GetFollowSpeedMultiplier(
        Vector3 direction,
        out bool isFollowing)
    {
        float diameter = GetWorldDiameter();
        float fullSpeedGap =
            diameter * FollowFullSpeedGapRatio;

        if (!TryGetOtherSlimeAhead(
                direction,
                fullSpeedGap,
                out float gap))
        {
            isFollowing = false;
            return 1f;
        }

        isFollowing = true;
        float stopGap = Mathf.Max(
            diameter * FollowStopGapRatio,
            _context.CharacterController.skinWidth * 2f
        );

        return Mathf.InverseLerp(stopGap, fullSpeedGap, gap);
    }

    private Vector3 RemovePlayerApproach(Vector3 direction)
    {
        if (_controller == null ||
            _controller.PlayerTransform == null)
        {
            return direction;
        }

        Vector3 away =
            _context.Position - _controller.PlayerTransform.position;
        away.y = 0f;

        if (away.sqrMagnitude <= DirectionEpsilon)
        {
            return direction;
        }

        away.Normalize();
        float fleeAlignment = Vector3.Dot(direction, away);

        if (fleeAlignment >= 0f)
        {
            return direction;
        }

        // 中央補正によって僅かにプレイヤー側へ向く場合も、
        // 接近成分だけを取り除いて横方向の移動は維持する。
        Vector3 nonApproachingDirection =
            direction - away * fleeAlignment;

        return nonApproachingDirection.sqrMagnitude > DirectionEpsilon
            ? nonApproachingDirection.normalized
            : Vector3.zero;
    }

    private void Replan(Vector3 blockedDirection)
    {
        _travelDirection = Vector3.zero;
        _hasLane = false;
        _blockedDuration = 0f;
        ChooseTravelDirection(blockedDirection);
    }

    private float GetNavMeshClearance(
        Vector3 origin,
        Vector3 direction,
        float maximumDistance)
    {
        if (NavMesh.Raycast(
                origin,
                origin + direction * maximumDistance,
                out NavMeshHit hit,
                NavMesh.AllAreas))
        {
            return HorizontalDistance(origin, hit.position);
        }

        return maximumDistance;
    }

    private static bool TryGetEdgeDistance(
        Vector3 origin,
        Vector3 direction,
        float maximumDistance,
        out float distance)
    {
        if (NavMesh.Raycast(
                origin,
                origin + direction * maximumDistance,
                out NavMeshHit hit,
                NavMesh.AllAreas))
        {
            distance = HorizontalDistance(origin, hit.position);
            return true;
        }

        distance = maximumDistance;
        return false;
    }

    private bool TryGetNavMeshPosition(out Vector3 position)
    {
        float sampleDistance = GetWorldDiameter() * 2f;

        if (NavMesh.SamplePosition(
                _context.Position,
                out NavMeshHit hit,
                sampleDistance,
                NavMesh.AllAreas))
        {
            position = hit.position;
            return true;
        }

        position = default;
        return false;
    }

    private void EnsureNavigationExtent()
    {
        if (_navigationExtent > DirectionEpsilon)
        {
            return;
        }

        NavMeshTriangulation triangulation =
            NavMesh.CalculateTriangulation();

        if (triangulation.vertices.Length == 0)
        {
            _navigationExtent = GetWorldDiameter() * 8f;
            return;
        }

        Bounds bounds = new Bounds(
            triangulation.vertices[0],
            Vector3.zero
        );

        for (int i = 1; i < triangulation.vertices.Length; i++)
        {
            bounds.Encapsulate(triangulation.vertices[i]);
        }

        _navigationExtent = Mathf.Max(
            Mathf.Max(bounds.size.x, bounds.size.z),
            GetWorldDiameter() * 8f
        );
    }

    private float GetWorldDiameter()
    {
        CharacterController characterController =
            _context.CharacterController;
        Vector3 scale = characterController.transform.lossyScale;

        return characterController.radius * 2f * Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.z)
        );
    }

    private void FinishFlee()
    {
        _finishedFlee = true;
        _travelDirection = Vector3.zero;
        StopMoveAnimation();
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    public void OnIdleFinished()
    {
        if (_controller != null &&
            _controller.IsPlayerInRange() &&
            _controller.FleeState != null)
        {
            _context.StateMachine.ChangeState(_controller.FleeState);
        }
    }

    public void StopMoveAnimation()
    {
        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, false);
        }
    }

    public void StartPatrolAnimation()
    {
        if (_animator != null)
        {
            _animator.SetBool(IsMovingHash, true);
        }
    }

    public void StopPatrolAnimation() => StopMoveAnimation();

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

    // 通常スライム用フック。メタルスライムは攻撃しない。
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
