using UnityEngine;

public sealed class TrapPlacementZone : MonoBehaviour
{
    [SerializeField] [Min(0.1f)] private float _radius = 0.8f;
    [SerializeField] private TrapInstance.TrapCategory _allowedCategory;
    [SerializeField] private Transform _requiredDirectionTarget;
    [SerializeField] [Range(0f, 180f)] private float _directionTolerance = 15f;
    [SerializeField] private Color _markerColor = new(0.15f, 0.85f, 1f, 0.35f);

    private GameObject _marker;

    public bool IsAvailable { get; private set; }

    public void Configure(
        TrapInstance.TrapCategory allowedCategory,
        Transform requiredDirectionTarget = null,
        float radius = 0.8f,
        float directionTolerance = 15f)
    {
        _allowedCategory = allowedCategory;
        _requiredDirectionTarget = requiredDirectionTarget;
        _radius = Mathf.Max(0.1f, radius);
        _directionTolerance = Mathf.Clamp(directionTolerance, 0f, 180f);
        UpdateMarkerScale();
    }

    private void Awake()
    {
        CreateMarker();
        SetAvailable(false);
    }

    public void SetAvailable(bool available)
    {
        IsAvailable = available;

        if (_marker != null)
        {
            _marker.SetActive(available);
        }
    }

    public bool Allows(Vector3 position, Quaternion rotation, TrapInstance trap)
    {
        if (!IsAvailable || trap == null || trap.Category != _allowedCategory)
        {
            return false;
        }

        Vector2 horizontalOffset = new(position.x - transform.position.x, position.z - transform.position.z);

        if (horizontalOffset.sqrMagnitude > _radius * _radius)
        {
            return false;
        }

        if (_requiredDirectionTarget == null)
        {
            return true;
        }

        Vector3 expectedDirection = _requiredDirectionTarget.position - position;
        expectedDirection.y = 0f;

        if (expectedDirection.sqrMagnitude <= 0.001f)
        {
            return true;
        }

        Vector3 placedForward = rotation * Vector3.forward;
        placedForward.y = 0f;
        return Vector3.Angle(placedForward, expectedDirection) <= _directionTolerance;
    }

    private void CreateMarker()
    {
        _marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _marker.name = "PlacementMarker";
        _marker.transform.SetParent(transform, false);
        _marker.transform.localPosition = new Vector3(0f, 0.025f, 0f);
        UpdateMarkerScale();

        Collider markerCollider = _marker.GetComponent<Collider>();

        if (markerCollider != null)
        {
            Destroy(markerCollider);
        }

        Renderer markerRenderer = _marker.GetComponent<Renderer>();

        if (markerRenderer == null)
        {
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        Material material = new(shader)
        {
            color = _markerColor
        };
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.renderQueue = 3000;
        markerRenderer.material = material;
    }

    private void UpdateMarkerScale()
    {
        if (_marker != null)
        {
            _marker.transform.localScale = new Vector3(_radius * 2f, 0.025f, _radius * 2f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = _markerColor;
        Gizmos.DrawWireSphere(transform.position, _radius);

        if (_requiredDirectionTarget != null)
        {
            Gizmos.DrawLine(transform.position, _requiredDirectionTarget.position);
        }
    }
}
