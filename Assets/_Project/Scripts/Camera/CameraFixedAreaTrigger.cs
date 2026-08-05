using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class CameraFixedAreaTrigger : MonoBehaviour
{
    [SerializeField] private TopDownCameraController _cameraController;
    [SerializeField] private Transform _areaCenter;
    [SerializeField] private bool _returnToFollowOnExit = true;
    [SerializeField] private bool _controlsCamera = true;

    private BoxCollider _boxCollider;

    public Bounds AreaBounds =>
        _boxCollider != null
            ? _boxCollider.bounds
            : GetComponent<BoxCollider>().bounds;

    private void Awake()
    {
        _boxCollider = GetComponent<BoxCollider>();
        _boxCollider.isTrigger = true;

        if (_areaCenter == null)
        {
            _areaCenter = transform;
        }

        if (_cameraController == null && Camera.main != null)
        {
            _cameraController =
                Camera.main.GetComponent<TopDownCameraController>();
        }
    }

    public void SetCameraControlEnabled(bool enabled)
    {
        _controlsCamera = enabled;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_controlsCamera || !IsPlayerBody(other) ||
            _cameraController == null)
        {
            return;
        }

        _cameraController.SetFixedArea(_areaCenter.position);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!_controlsCamera || !_returnToFollowOnExit ||
            !IsPlayerBody(other) || _cameraController == null)
        {
            return;
        }

        _cameraController.ReturnToFollowTarget();
    }

    private static bool IsPlayerBody(Collider other)
    {
        return other.GetComponent<CharacterController>() != null &&
            other.GetComponent<PlayerMovement>() != null;
    }

    private void OnDrawGizmos()
    {
        BoxCollider boxCollider = GetComponent<BoxCollider>();

        if (boxCollider == null)
        {
            return;
        }

        Color fillColor = new Color(0.0f, 0.6f, 1.0f, 0.15f);
        Color wireColor = new Color(0.0f, 0.6f, 1.0f, 0.8f);

        Matrix4x4 oldMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = fillColor;
        Gizmos.DrawCube(boxCollider.center, boxCollider.size);

        Gizmos.color = wireColor;
        Gizmos.DrawWireCube(boxCollider.center, boxCollider.size);

        Gizmos.matrix = oldMatrix;
    }
}
