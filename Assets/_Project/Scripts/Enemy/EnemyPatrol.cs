using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 敵の初期位置周辺に限定した、低頻度のNavMesh散歩を担当する。
/// 経路探索は散歩開始時だけ行い、移動中はキャッシュしたコーナーを追従する。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyController))]
public sealed class EnemyPatrol : MonoBehaviour
{
    [Header("Area")]
    [SerializeField, Min(0.1f)]
    private float _patrolRadius = 4f;
    [SerializeField, Min(0f)]
    private float _minimumTravelDistance = 1f;
    [SerializeField, Min(0.1f)]
    private float _destinationSampleRadius = 0.75f;
    [SerializeField, Min(0f)]
    private float _boundaryTolerance = 0.35f;

    [Header("Movement")]
    [SerializeField, Min(0f)]
    private float _moveSpeed = 1.5f;
    [SerializeField, Min(0.05f)]
    private float _cornerReachDistance = 0.3f;
    [SerializeField, Min(0.1f)]
    private float _maximumPatrolDuration = 8f;

    [Header("Timing")]
    [Tooltip("散歩を終えてから次の散歩を始めるまでの秒数です。")]
    [SerializeField]
    private Vector2 _waitDurationRange =
        new Vector2(1.5f, 3.5f);
    [Tooltip("有効な経路が見つからなかった場合に再試行するまでの秒数です。")]
    [SerializeField, Min(0.1f)]
    private float _pathRetryDelay = 1f;
    [SerializeField, Range(1, 12)]
    private int _destinationAttempts = 8;

    private static readonly Vector3[] CardinalDirections =
    {
        Vector3.forward,
        Vector3.right,
        Vector3.back,
        Vector3.left
    };

    private EnemyController _controller;
    private IPatrolAnimationBehaviour _animation;
    private NavMeshPath _path;
    private Vector3[] _pathCorners =
        Array.Empty<Vector3>();
    private Vector3 _origin;
    private int _cornerIndex;
    private float _nextPatrolTime;
    private float _patrolDeadline;
    private bool _hasActivePath;

    public void Initialize(EnemyController controller)
    {
        if (_controller != null)
        {
            return;
        }

        _controller = controller;
        _animation =
            controller.Behaviour as
                IPatrolAnimationBehaviour;
        _origin = transform.position;
        _path = new NavMeshPath();
        _pathCorners = Array.Empty<Vector3>();

        RuntimeNavigation.EnsureCreated(gameObject.scene);
        ScheduleNextPatrol();
    }

    public bool TryPreparePatrol()
    {
        if (_controller == null ||
            _path == null ||
            !RuntimeNavigation.IsReady ||
            Time.time < _nextPatrolTime)
        {
            return false;
        }

        if (!TryBuildPath())
        {
            _nextPatrolTime =
                Time.time + _pathRetryDelay;
            return false;
        }

        return true;
    }

    public void BeginPatrol()
    {
        _patrolDeadline =
            Time.time + _maximumPatrolDuration;
        _animation?.StartPatrolAnimation();
    }

    public void DoPatrolMovement()
    {
        if (!_hasActivePath ||
            _controller == null)
        {
            return;
        }

        AdvanceReachedCorners();

        if (!_hasActivePath)
        {
            return;
        }

        Vector3 direction =
            _pathCorners[_cornerIndex] -
            transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
        {
            return;
        }

        direction.Normalize();
        _controller.RotateVisualToward(direction);

        Vector3 velocity =
            direction * _moveSpeed
            * _controller.MovementSpeedMultiplier +
            _controller.VerticalVelocity;

        _controller.CharacterController.Move(
            velocity * Time.deltaTime
        );
    }

    public bool HasFinishedPatrol()
    {
        return !_hasActivePath ||
            Time.time >= _patrolDeadline;
    }

    public void EndPatrol()
    {
        _hasActivePath = false;
        _pathCorners = Array.Empty<Vector3>();
        _animation?.StopPatrolAnimation();
        ScheduleNextPatrol();
    }

    private bool TryBuildPath()
    {
        if (!NavMesh.SamplePosition(
                transform.position,
                out NavMeshHit startHit,
                _destinationSampleRadius,
                NavMesh.AllAreas))
        {
            return false;
        }

        int directionOffset =
            UnityEngine.Random.Range(
                0,
                CardinalDirections.Length
            );
        float minimumTravelDistance =
            Mathf.Min(
                _minimumTravelDistance,
                _patrolRadius
            );

        for (int attempt = 0;
             attempt < _destinationAttempts;
             attempt++)
        {
            Vector3 direction =
                CardinalDirections[
                    (directionOffset + attempt) %
                    CardinalDirections.Length
                ];
            float distance =
                UnityEngine.Random.Range(
                    minimumTravelDistance,
                    _patrolRadius
                );
            Vector3 desiredPosition =
                _origin + direction * distance;

            if (!NavMesh.SamplePosition(
                    desiredPosition,
                    out NavMeshHit destinationHit,
                    _destinationSampleRadius,
                    NavMesh.AllAreas) ||
                HorizontalDistance(
                    destinationHit.position,
                    _origin
                ) > _patrolRadius +
                    _boundaryTolerance ||
                HorizontalDistance(
                    destinationHit.position,
                    transform.position
                ) < minimumTravelDistance)
            {
                continue;
            }

            _path.ClearCorners();

            if (!NavMesh.CalculatePath(
                    startHit.position,
                    destinationHit.position,
                    NavMesh.AllAreas,
                    _path) ||
                _path.status !=
                    NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            Vector3[] corners = _path.corners;

            if (corners.Length < 2 ||
                !IsPathInsidePatrolArea(corners))
            {
                continue;
            }

            _pathCorners = corners;
            _cornerIndex = 1;
            _hasActivePath = true;
            AdvanceReachedCorners();
            return _hasActivePath;
        }

        return false;
    }

    private bool IsPathInsidePatrolArea(
        Vector3[] corners)
    {
        float currentDistance =
            HorizontalDistance(
                transform.position,
                _origin
            );
        float maximumDistance =
            Mathf.Max(
                _patrolRadius,
                currentDistance
            ) + _boundaryTolerance;

        // 先頭は現在位置に対応するため、吹き飛ばし等で範囲外にいる場合も
        // 初期位置側へ戻る経路を許可する。
        for (int i = 1; i < corners.Length; i++)
        {
            if (HorizontalDistance(
                    corners[i],
                    _origin
                ) > maximumDistance)
            {
                return false;
            }
        }

        return true;
    }

    private void AdvanceReachedCorners()
    {
        float reachDistanceSqr =
            _cornerReachDistance *
            _cornerReachDistance;

        while (_hasActivePath &&
               _cornerIndex < _pathCorners.Length)
        {
            Vector3 difference =
                _pathCorners[_cornerIndex] -
                transform.position;
            difference.y = 0f;

            if (difference.sqrMagnitude >
                reachDistanceSqr)
            {
                return;
            }

            _cornerIndex++;
        }

        if (_cornerIndex >= _pathCorners.Length)
        {
            _hasActivePath = false;
        }
    }

    private void ScheduleNextPatrol()
    {
        float minimum =
            Mathf.Max(
                0f,
                Mathf.Min(
                    _waitDurationRange.x,
                    _waitDurationRange.y
                )
            );
        float maximum =
            Mathf.Max(
                minimum,
                Mathf.Max(
                    _waitDurationRange.x,
                    _waitDurationRange.y
                )
            );

        _nextPatrolTime =
            Time.time +
            UnityEngine.Random.Range(
                minimum,
                maximum
            );
    }

    private static float HorizontalDistance(
        Vector3 a,
        Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center =
            Application.isPlaying
                ? _origin
                : transform.position;

        Gizmos.color =
            new Color(0.2f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(
            center,
            _patrolRadius
        );
    }
}
