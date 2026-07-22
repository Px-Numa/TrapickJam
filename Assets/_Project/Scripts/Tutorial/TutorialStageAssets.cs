using UnityEngine;

[CreateAssetMenu(fileName = "TutorialStageAssets", menuName = "Game/Tutorial Stage Assets")]
public sealed class TutorialStageAssets : ScriptableObject
{
    [SerializeField] private TrapInstance _arrowPrefab;
    [SerializeField] private TrapInstance _bombPrefab;
    [SerializeField] private TrapInstance[] _finishDropPrefabs;
    [SerializeField] private EnemyController _slimeEnemyPrefab;
    [SerializeField] private TrapDropPickup _dropPickupPrefab;

    public TrapInstance ArrowPrefab => _arrowPrefab;
    public TrapInstance BombPrefab => _bombPrefab;
    public TrapInstance[] FinishDropPrefabs => _finishDropPrefabs;
    public EnemyController SlimeEnemyPrefab => _slimeEnemyPrefab;
    public TrapDropPickup DropPickupPrefab => _dropPickupPrefab;
}
