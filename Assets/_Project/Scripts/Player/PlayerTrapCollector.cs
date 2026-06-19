using UnityEngine;

public class PlayerTrapCollector : MonoBehaviour
{
    [SerializeField] private InventoryModelProvider _inventoryModelProvider;
    [SerializeField] private Transform _attractionTarget;
    [Min(0.1f)] [SerializeField] private float _attractionRange = 3f;

    public Transform AttractionTarget => _attractionTarget != null ? _attractionTarget : transform;

    private InventoryModel Model => _inventoryModelProvider != null
        ? _inventoryModelProvider.Model
        : null;

    private void Start()
    {
        if (_inventoryModelProvider == null)
        {
            _inventoryModelProvider = FindFirstObjectByType<InventoryModelProvider>();
        }

        if (_inventoryModelProvider == null)
        {
            Debug.LogError("[PlayerTrapCollector] InventoryModelProvider was not found.", this);
        }
    }

    private void Update()
    {
        Vector3 targetPosition = AttractionTarget.position;
        float attractionRangeSqr = _attractionRange * _attractionRange;
        var pickups = TrapDropPickup.ActivePickups;

        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            TrapDropPickup pickup = pickups[i];

            if (pickup != null && pickup.CanBeginAttraction(targetPosition, attractionRangeSqr))
            {
                pickup.BeginAttraction(this);
            }
        }
    }

    public bool TryCollect(TrapDropPickup pickup)
    {
        InventoryModel model = Model;

        return pickup != null
            && pickup.TrapPrefab != null
            && model != null
            && model.TryAddTrap(pickup.TrapPrefab);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
        Gizmos.DrawWireSphere(
            _attractionTarget != null ? _attractionTarget.position : transform.position,
            _attractionRange
        );
    }
}
