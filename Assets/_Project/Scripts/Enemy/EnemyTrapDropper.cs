using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(EnemyController))]
public class EnemyTrapDropper : MonoBehaviour
{
    [Serializable]
    private class DropEntry
    {
        [SerializeField] private TrapInstance _trapPrefab;
        [Min(1)] [SerializeField] private int _count = 1;

        public TrapInstance TrapPrefab => _trapPrefab;
        public int Count => Mathf.Max(1, _count);
    }

    private readonly struct DropRequest
    {
        public DropRequest(TrapInstance trapPrefab)
        {
            TrapPrefab = trapPrefab;
        }

        public TrapInstance TrapPrefab { get; }
    }

    [Header("Drop Contents")]
    [SerializeField] private TrapDropPickup _dropPickupPrefab;
    [SerializeField] private DropEntry[] _drops = Array.Empty<DropEntry>();

    public TrapDropPickup DropPickupPrefab => _dropPickupPrefab;

    [Header("Landing Area")]
    [Tooltip("敵の原点からドロップを生成する高さ（メートル）。")]
    [Min(0f)] [SerializeField] private float _spawnHeight = 0.5f;
    [Tooltip("死亡地点からWorld X方向へ落ちる距離。")]
    [Min(0f)] [SerializeField] private float _landingRadiusX = 3.0f;
    [Tooltip("死亡地点からWorld Z方向へ落ちる距離。Xと同値なら円、異なれば楕円になります。")]
    [Min(0f)] [SerializeField] private float _landingRadiusZ = 3.0f;
    [Tooltip("飛んでいる間の山なりの高さ。着地範囲には影響しません。")]
    [Min(0.01f)] [SerializeField] private float _arcHeight = 0.35f;
    [Tooltip("着地半径に掛けるランダム倍率。Xが最短、Yが最長です。")]
    [SerializeField] private Vector2 _landingDistanceScaleRange = new Vector2(0.55f, 1f);
    [Tooltip("0なら完全な等間隔、1なら隣の配置位置と重なる可能性があります。")]
    [Range(0f, 1f)] [SerializeField] private float _angleRandomness = 0.8f;
    [Tooltip("配置全体の基準角度を死亡ごとにランダム化します。")]
    [SerializeField] private bool _randomizeStartAngle = true;

    // 既存SceneのPrefab Overrideを壊さないために残す旧フィールド。飛散計算には使用しない。
    [HideInInspector] [SerializeField] private Vector2 _horizontalSpeedRange;
    [HideInInspector] [SerializeField] private Vector2 _verticalSpeedRange;

    private EnemyController _enemy;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        _enemy.OnDied += DropTraps;
    }

    private void OnDestroy()
    {
        if (_enemy != null)
        {
            _enemy.OnDied -= DropTraps;
        }
    }

    private void DropTraps()
    {
        if (_dropPickupPrefab == null)
        {
            Debug.LogWarning("[EnemyTrapDropper] DropPickupPrefab is not assigned.", this);
            return;
        }

        List<DropRequest> requests = BuildDropRequests();

        if (requests.Count == 0)
        {
            return;
        }

        Shuffle(requests);

        Vector3 spawnPosition = transform.position + Vector3.up * _spawnHeight;
        float startAngle = _randomizeStartAngle ? UnityEngine.Random.Range(0f, 360f) : 0f;
        float angleStep = 360f / requests.Count;

        for (int i = 0; i < requests.Count; i++)
        {
            float angleJitter = UnityEngine.Random.Range(
                -angleStep * 0.5f * _angleRandomness,
                angleStep * 0.5f * _angleRandomness
            );
            float angle = (startAngle + angleStep * i + angleJitter) * Mathf.Deg2Rad;
            float distanceScale = Mathf.Max(
                0f,
                RandomInOrderedRange(_landingDistanceScaleRange)
            );
            Vector2 landingOffset = new Vector2(
                Mathf.Cos(angle) * _landingRadiusX * distanceScale,
                Mathf.Sin(angle) * _landingRadiusZ * distanceScale
            );
            DropRequest request = requests[i];
            TrapDropPickup pickup = Instantiate(
                _dropPickupPrefab,
                spawnPosition,
                UnityEngine.Random.rotation
            );

            pickup.Initialize(
                request.TrapPrefab,
                CreateLaunchVelocity(landingOffset)
            );
        }
    }

    private List<DropRequest> BuildDropRequests()
    {
        List<DropRequest> requests = new();

        foreach (DropEntry entry in _drops)
        {
            if (entry == null || entry.TrapPrefab == null)
            {
                continue;
            }

            for (int i = 0; i < entry.Count; i++)
            {
                requests.Add(new DropRequest(entry.TrapPrefab));
            }
        }

        return requests;
    }

    private Vector3 CreateLaunchVelocity(Vector2 landingOffset)
    {
        float gravity = Mathf.Max(0.01f, Mathf.Abs(Physics.gravity.y));
        float verticalSpeed = Mathf.Sqrt(2f * gravity * Mathf.Max(0.01f, _arcHeight));
        float verticalDisplacement = -_spawnHeight;
        float discriminant = verticalSpeed * verticalSpeed
            - 2f * gravity * verticalDisplacement;
        float flightTime = (verticalSpeed + Mathf.Sqrt(discriminant)) / gravity;

        return new Vector3(
            landingOffset.x / flightTime,
            verticalSpeed,
            landingOffset.y / flightTime
        );
    }

    private static void Shuffle(List<DropRequest> requests)
    {
        for (int i = requests.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            (requests[i], requests[swapIndex]) = (requests[swapIndex], requests[i]);
        }
    }

    private static float RandomInOrderedRange(Vector2 range)
    {
        return UnityEngine.Random.Range(
            Mathf.Min(range.x, range.y),
            Mathf.Max(range.x, range.y)
        );
    }

    private void OnDrawGizmosSelected()
    {
        const int segmentCount = 40;
        Vector3 center = transform.position + Vector3.up * 0.05f;
        Vector3 previous = center + new Vector3(_landingRadiusX, 0f, 0f);

        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.85f);

        for (int i = 1; i <= segmentCount; i++)
        {
            float angle = i * Mathf.PI * 2f / segmentCount;
            Vector3 current = center + new Vector3(
                Mathf.Cos(angle) * _landingRadiusX,
                0f,
                Mathf.Sin(angle) * _landingRadiusZ
            );

            Gizmos.DrawLine(previous, current);
            previous = current;
        }

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.85f);
        Vector3 spawnPoint = transform.position + Vector3.up * _spawnHeight;
        Gizmos.DrawLine(spawnPoint, spawnPoint + Vector3.up * _arcHeight);
    }
}
