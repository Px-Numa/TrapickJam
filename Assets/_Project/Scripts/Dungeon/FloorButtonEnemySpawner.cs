using UnityEngine;

public sealed class FloorButtonEnemySpawner : MonoBehaviour
{
    [SerializeField] private FloorButton _floorButton;
    [SerializeField] private EnemyController _enemyPrefab;
    [SerializeField] private Transform[] _spawnPoints;
    [SerializeField] private bool _spawnOnce = true;

    private bool _hasSpawned;

    private void OnEnable()
    {
        if (_floorButton != null)
        {
            _floorButton.Pressed += HandleButtonPressed;
        }
    }

    private void OnDisable()
    {
        if (_floorButton != null)
        {
            _floorButton.Pressed -= HandleButtonPressed;
        }
    }

    private void HandleButtonPressed()
    {
        if (_spawnOnce && _hasSpawned)
        {
            return;
        }

        if (_enemyPrefab == null)
        {
            Debug.LogWarning(
                "生成するEnemy Prefabが設定されていません。",
                this);
            return;
        }

        if (_spawnPoints == null || _spawnPoints.Length == 0)
        {
            Debug.LogWarning(
                "Enemyの生成位置が設定されていません。",
                this);
            return;
        }

        bool spawnedAny = false;

        foreach (Transform spawnPoint in _spawnPoints)
        {
            if (spawnPoint == null)
            {
                continue;
            }

            Instantiate(
                _enemyPrefab,
                spawnPoint.position,
                spawnPoint.rotation);

            spawnedAny = true;
        }

        if (spawnedAny)
        {
            _hasSpawned = true;
        }
    }
}