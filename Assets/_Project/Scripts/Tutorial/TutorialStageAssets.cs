using UnityEngine;

[CreateAssetMenu(fileName = "TutorialStageAssets", menuName = "Game/Tutorial Stage Assets")]
public sealed class TutorialStageAssets : ScriptableObject
{
    [SerializeField] private TrapInstance _arrowPrefab;
    [SerializeField] private TrapInstance _bombPrefab;
    [SerializeField] private TrapInstance[] _finishDropPrefabs;
    [SerializeField] private EnemyController _slimeEnemyPrefab;
    [SerializeField] private TrapDropPickup _dropPickupPrefab;

    [Header("Story Portraits")]
    [SerializeField] private Texture2D _meguNormalImage;
    [SerializeField] private Texture2D _meguPinchImage;
    [SerializeField] private Texture2D _meguVictoryImage;
    [SerializeField] private Texture2D _ihoneImage;

    [Header("Post Tutorial Loadout")]
    [SerializeField] private TrapSlot[] _postTutorialHotbarSlots;
    [SerializeField] private TrapSlot[] _postTutorialInventorySlots;

    [Header("Dialogue Overrides")]
    [SerializeField] [TextArea(3, 8)] private string[] _openingMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _approachCompleteMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _combatIntroMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _trapInventoryIntroMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _hotbarReadyMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _comboPlacementIntroMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _comboReadyMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _decoyIntroMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _decoyNoticeMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _dropPromptMessages;
    [SerializeField] [TextArea(3, 8)] private string[] _tutorialFinishMessages;

    public TrapInstance ArrowPrefab => _arrowPrefab;
    public TrapInstance BombPrefab => _bombPrefab;
    public TrapInstance[] FinishDropPrefabs => _finishDropPrefabs;
    public EnemyController SlimeEnemyPrefab => _slimeEnemyPrefab;
    public TrapDropPickup DropPickupPrefab => _dropPickupPrefab;
    public Texture2D MeguNormalImage => _meguNormalImage;
    public Texture2D MeguPinchImage => _meguPinchImage;
    public Texture2D MeguVictoryImage => _meguVictoryImage;
    public Texture2D IhoneImage => _ihoneImage;
    public TrapSlot[] PostTutorialHotbarSlots => _postTutorialHotbarSlots;
    public TrapSlot[] PostTutorialInventorySlots => _postTutorialInventorySlots;
    public string[] OpeningMessages => _openingMessages;
    public string[] ApproachCompleteMessages => _approachCompleteMessages;
    public string[] CombatIntroMessages => _combatIntroMessages;
    public string[] TrapInventoryIntroMessages => _trapInventoryIntroMessages;
    public string[] HotbarReadyMessages => _hotbarReadyMessages;
    public string[] ComboPlacementIntroMessages => _comboPlacementIntroMessages;
    public string[] ComboReadyMessages => _comboReadyMessages;
    public string[] DecoyIntroMessages => _decoyIntroMessages;
    public string[] DecoyNoticeMessages => _decoyNoticeMessages;
    public string[] DropPromptMessages => _dropPromptMessages;
    public string[] TutorialFinishMessages => _tutorialFinishMessages;
}
