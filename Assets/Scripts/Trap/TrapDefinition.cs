using UnityEngine;

[CreateAssetMenu(fileName = "TrapDefinition", menuName = "Trap/Trap Definition")]
public class TrapDefinition : ScriptableObject
{
    [Header("Basic Info")]
    [SerializeField] private string _displayName = "Test Trap";
    [SerializeField] private Sprite _icon;

    [Header("Placement")]
    [SerializeField] private GameObject _prefab;
    [SerializeField] private GameObject _previewPrefab;
    [SerializeField] private Vector3 _halfExtents = new Vector3(0.5f, 0.15f, 0.5f);

    public string DisplayName => _displayName;
    public Sprite Icon => _icon;
    public GameObject Prefab => _prefab;
    public GameObject PreviewPrefab => _previewPrefab;
    public Vector3 HalfExtents => _halfExtents;
}