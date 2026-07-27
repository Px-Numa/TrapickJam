using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Continuously refreshes Water while an enemy is touching this floor.
/// The status timer continues normally after the enemy leaves.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public sealed class WaterStatusArea : MonoBehaviour
{
    [SerializeField] private ElementDefinition _waterElement;
    [SerializeField] private LayerMask _enemyLayers = 1 << 8;
    [Tooltip("Height above the water surface that counts as touching water.")]
    [SerializeField, Min(0.02f)] private float _contactHeight = 0.5f;
    [Tooltip("Small overlap below the surface so a grounded CharacterController is detected.")]
    [SerializeField, Min(0f)] private float _contactDepth = 0.1f;
    [SerializeField, Min(0.02f)] private float _refreshInterval = 0.1f;

    private readonly Collider[] _overlaps = new Collider[128];
    private readonly HashSet<EnemyController> _refreshedEnemies = new();
    private Collider _areaCollider;
    private float _nextRefreshTime;

    private void Awake()
    {
        _areaCollider = GetComponent<Collider>();
    }

    private void FixedUpdate()
    {
        if (_waterElement == null
            || _areaCollider == null
            || Time.time < _nextRefreshTime)
        {
            return;
        }

        _nextRefreshTime = Time.time + _refreshInterval;
        Bounds bounds = _areaCollider.bounds;
        Vector3 center = bounds.center;
        float detectionHeight = _contactHeight + _contactDepth;
        center.y =
            bounds.max.y
            + (_contactHeight - _contactDepth) * 0.5f;
        Vector3 halfExtents = new Vector3(
            bounds.extents.x,
            detectionHeight * 0.5f,
            bounds.extents.z);

        int count = Physics.OverlapBoxNonAlloc(
            center,
            halfExtents,
            _overlaps,
            Quaternion.identity,
            _enemyLayers,
            QueryTriggerInteraction.Collide);

        _refreshedEnemies.Clear();
        for (int i = 0; i < count; i++)
        {
            EnemyController enemy =
                _overlaps[i].GetComponentInParent<EnemyController>();
            if (enemy == null
                || enemy.IsDead
                || !_refreshedEnemies.Add(enemy))
            {
                continue;
            }

            enemy.GetComponent<EnemyElementStatus>()
                ?.ApplyElementalHit(_waterElement);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Collider area = GetComponent<Collider>();
        if (area == null)
        {
            return;
        }

        Bounds bounds = area.bounds;
        Vector3 center = bounds.center;
        float detectionHeight = _contactHeight + _contactDepth;
        center.y =
            bounds.max.y
            + (_contactHeight - _contactDepth) * 0.5f;
        Gizmos.color = new Color(0.15f, 0.65f, 1f, 0.35f);
        Gizmos.DrawWireCube(
            center,
            new Vector3(
                bounds.size.x,
                detectionHeight,
                bounds.size.z));
    }
}
