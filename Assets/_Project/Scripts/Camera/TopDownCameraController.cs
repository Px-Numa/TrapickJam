using UnityEngine;

public class TopDownCameraController : MonoBehaviour
{
    public enum CameraMode
    {
        FollowTarget = 0,
        FixedArea = 1,
        CinematicTarget = 2,
        TemporaryWorldPoint = 3
    }

    [Header("Mode")]
    [SerializeField] private CameraMode _cameraMode = CameraMode.FollowTarget;

    [Header("Follow Target")]
    [SerializeField] private Transform _followTarget;
    [SerializeField] private Vector3 _followOffset = new Vector3(0.0f, 10.0f, -8.0f);
    [SerializeField] private Vector3 _followEulerAngles = new Vector3(50.0f, 0.0f, 0.0f);

    [Header("Fixed Area")]
    [SerializeField] private Vector3 _fixedAreaCenter;
    [SerializeField] private Vector3 _fixedAreaOffset = new Vector3(0.0f, 10.0f, -8.0f);
    [SerializeField] private Vector3 _fixedAreaEulerAngles = new Vector3(50.0f, 0.0f, 0.0f);

    [Header("Movement")]
    [SerializeField] private float _moveSmoothTime = 0.12f;
    [SerializeField] private float _rotationSmoothSpeed = 12.0f;

    private Vector3 _currentVelocity;
    private Transform _defaultFollowTarget;
    private Vector3 _defaultFollowOffset;
    private Vector3 _defaultFollowEulerAngles;
    private Transform _cinematicTarget;
    private Vector3 _temporaryWorldPoint;
    private Transform _cinematicViewer;
    private float _cinematicDistance;
    private float _cinematicHeight;
    private float _cinematicLookHeight;
    private Vector3 _desiredPosition;
    private Quaternion _desiredRotation;

    private void Awake()
    {
        _defaultFollowTarget = _followTarget;
        _defaultFollowOffset = _followOffset;
        _defaultFollowEulerAngles = _followEulerAngles;
    }

    private void LateUpdate()
    {
        switch (_cameraMode)
        {
            case CameraMode.FollowTarget:
                UpdateFollowCamera();
                break;

            case CameraMode.FixedArea:
                UpdateFixedAreaCamera();
                break;

            case CameraMode.TemporaryWorldPoint:
                UpdateTemporaryWorldPointCamera();
                break;

            case CameraMode.CinematicTarget:
                UpdateCinematicCamera();
                break;
        }
    }

    private void UpdateFollowCamera()
    {
        if (_followTarget == null)
        {
            return;
        }

        Vector3 targetPosition = _followTarget.position + _followOffset;
        Quaternion targetRotation = Quaternion.Euler(_followEulerAngles);

        MoveCamera(targetPosition, targetRotation);
    }

    private void UpdateFixedAreaCamera()
    {
        Vector3 targetPosition = _fixedAreaCenter + _fixedAreaOffset;
        Quaternion targetRotation = Quaternion.Euler(_fixedAreaEulerAngles);

        MoveCamera(targetPosition, targetRotation);
    }

    private void UpdateTemporaryWorldPointCamera()
    {
        MoveCamera(
            _temporaryWorldPoint + _defaultFollowOffset,
            Quaternion.Euler(_defaultFollowEulerAngles));
    }

    private void MoveCamera(Vector3 targetPosition, Quaternion targetRotation)
    {
        _desiredPosition = targetPosition;
        _desiredRotation = targetRotation;

        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref _currentVelocity,
            _moveSmoothTime
        );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            _rotationSmoothSpeed * Time.deltaTime
        );
    }

    public void SnapToCurrentMode()
    {
        _currentVelocity = Vector3.zero;

        switch (_cameraMode)
        {
            case CameraMode.FollowTarget:
                if (_followTarget == null)
                {
                    return;
                }

                transform.position = _followTarget.position + _followOffset;
                transform.rotation = Quaternion.Euler(_followEulerAngles);
                break;

            case CameraMode.FixedArea:
                transform.position = _fixedAreaCenter + _fixedAreaOffset;
                transform.rotation = Quaternion.Euler(_fixedAreaEulerAngles);
                break;

            case CameraMode.TemporaryWorldPoint:
                transform.position = _temporaryWorldPoint + _defaultFollowOffset;
                transform.rotation = Quaternion.Euler(_defaultFollowEulerAngles);
                break;
        }
    }

    public void SetFollowTarget(Transform target)
    {
        _followTarget = target;
        _defaultFollowTarget = target;
        _cameraMode = CameraMode.FollowTarget;
    }

    public void FocusTemporaryTarget(Transform target)
    {
        if (target == null)
        {
            return;
        }

        _followTarget = target;
        _cameraMode = CameraMode.FollowTarget;
    }

    public void SetFixedArea(Vector3 areaCenter)
    {
        _fixedAreaCenter = areaCenter;
        _cameraMode = CameraMode.FixedArea;
    }

    /// <summary>
    /// 通常追従時と同じ画角のまま、指定したワールド座標を一時的な注視中心にする。
    /// </summary>
    public void FocusTemporaryWorldPoint(Vector3 worldPoint)
    {
        _temporaryWorldPoint = worldPoint;
        _cameraMode = CameraMode.TemporaryWorldPoint;
    }

    public void ReturnToFollowTarget()
    {
        if (_defaultFollowTarget != null)
        {
            _followTarget = _defaultFollowTarget;
        }

        _cameraMode = CameraMode.FollowTarget;
    }

    public void FocusCinematicTarget(
        Transform target,
        Transform viewer,
        float distance,
        float height,
        float lookHeight)
    {
        if (target == null)
        {
            return;
        }

        _cinematicTarget = target;
        _cinematicViewer = viewer;
        _cinematicDistance = Mathf.Max(1f, distance);
        _cinematicHeight = Mathf.Max(0f, height);
        _cinematicLookHeight = Mathf.Max(0f, lookHeight);
        _cameraMode = CameraMode.CinematicTarget;
    }

    public bool IsNearDesiredView(
        float positionTolerance = 0.15f,
        float angleTolerance = 1.5f)
    {
        return Vector3.Distance(
                transform.position,
                _desiredPosition
            ) <= positionTolerance &&
            Quaternion.Angle(
                transform.rotation,
                _desiredRotation
            ) <= angleTolerance;
    }

    public void ApplyFollowViewOverride(
        Vector3 followOffset,
        Vector3 followEulerAngles)
    {
        _followOffset = followOffset;
        _followEulerAngles = followEulerAngles;
        _cameraMode = CameraMode.FollowTarget;
    }

    public void ClearFollowViewOverride()
    {
        _followOffset = _defaultFollowOffset;
        _followEulerAngles = _defaultFollowEulerAngles;
        _cameraMode = CameraMode.FollowTarget;
    }

    private void UpdateCinematicCamera()
    {
        if (_cinematicTarget == null)
        {
            ReturnToFollowTarget();
            return;
        }

        Vector3 viewDirection = _cinematicViewer != null
            ? _cinematicViewer.position - _cinematicTarget.position
            : -_cinematicTarget.forward;
        viewDirection.y = 0f;
        if (viewDirection.sqrMagnitude < 0.001f)
        {
            viewDirection = Vector3.back;
        }

        viewDirection.Normalize();
        Vector3 targetPosition =
            _cinematicTarget.position +
            viewDirection * _cinematicDistance +
            Vector3.up * _cinematicHeight;
        Vector3 lookPosition =
            _cinematicTarget.position +
            Vector3.up * _cinematicLookHeight;
        Quaternion targetRotation = Quaternion.LookRotation(
            lookPosition - targetPosition,
            Vector3.up
        );

        MoveCamera(targetPosition, targetRotation);
    }
}
