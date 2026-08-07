using UnityEngine;

/// <summary>
/// TutorialScene に保存された店内導入パートの参照をまとめる。
/// モデル、コライダー、開始点は Editor セットアップでPrefab化し、実行時には生成しない。
/// </summary>
public sealed class TutorialStoryStage : MonoBehaviour
{
    [SerializeField] private GameObject _interiorRoot;
    [SerializeField] private Transform _playerStart;
    [SerializeField] private Transform _exitPoint;
    [SerializeField] [Min(0.1f)] private float _exitRadius = 0.9f;

    public Transform PlayerStart => _playerStart;
    public Transform ExitPoint => _exitPoint;
    public float ExitRadius => _exitRadius;

    public void Configure(
        GameObject interiorRoot,
        Transform playerStart,
        Transform exitPoint,
        float exitRadius)
    {
        _interiorRoot = interiorRoot;
        _playerStart = playerStart;
        _exitPoint = exitPoint;
        _exitRadius = Mathf.Max(0.1f, exitRadius);
    }

    public void SetInteriorVisible(bool visible)
    {
        if (_interiorRoot != null)
        {
            _interiorRoot.SetActive(visible);
        }
    }

    public bool IsPlayerAtExit(Transform player)
    {
        if (player == null || _exitPoint == null)
        {
            return false;
        }

        Vector3 delta = player.position - _exitPoint.position;
        delta.y = 0f;
        Vector3 scale = transform.lossyScale;
        float worldRadius = _exitRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        return delta.sqrMagnitude <= worldRadius * worldRadius;
    }
}
