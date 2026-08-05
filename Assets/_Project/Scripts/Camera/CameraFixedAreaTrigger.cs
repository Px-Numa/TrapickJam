using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class CameraFixedAreaTrigger : MonoBehaviour
{
    private BoxCollider _boxCollider;

    public Bounds AreaBounds =>
        _boxCollider != null
            ? _boxCollider.bounds
            : GetComponent<BoxCollider>().bounds;

    private void Awake()
    {
        _boxCollider = GetComponent<BoxCollider>();
        _boxCollider.isTrigger = true;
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
