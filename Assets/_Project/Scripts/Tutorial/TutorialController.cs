using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class TutorialController : MonoBehaviour
{
    private const string ExitDoorOpenStateName = "Open";
    private const string ExitDoorOpenTriggerName = "Open";
    private const int SingleAttackEnemyHealth = 100;
    private const int ComboAttackEnemyHealth = 110;
    // 罠の基本操作ステップで配る罠の個数。全て回収し終えたかの判定にも使う。
    private const int ComboArrowTrapCount = 2;
    private const int ComboBombTrapCount = 1;
    private const int TransparentRenderQueue = 3000;
    private const int DirectionIndicatorPointCount = 5;
    private const int DirectionChevronPointCount = 3;
    private const float DirectionMagnitudeEpsilonSqr = 0.001f;
    private const float FullCircleRadians = Mathf.PI * 2f;
    private const float HalfLengthMultiplier = 0.5f;
    private const float ReversedDirectionDegrees = 180f;

    private enum TrapBasicsPhase
    {
        OpenInventory,
        InventoryIntroMessage,
        MoveTrapsToHotbar,
        HotbarReadyMessage,
        CloseInventory,
        ComboPlacementIntroMessage,
        PlaceComboTraps,
        ComboReadyMessage,
        DecoyIntroMessage
    }

    private sealed class ComboTrapGuide
    {
        public TrapInstance RequiredPrefab;
        public Vector3 Position;
        public Quaternion Rotation;
        public TrapInstance PlacedTrap;
        public GameObject Ghost;
        public GameObject DirectionIndicator;
    }

    [Header("Scene References")]
    [SerializeField] private PlayerMovement _player;
    [SerializeField] private TrapPlacementController _trapPlacement;
    [SerializeField] private HUDController _hud;
    [SerializeField] private InventoryModelProvider _inventoryProvider;
    [SerializeField] private UIWindowManager _uiWindowManager;
    [SerializeField] private InventoryWindow _inventoryWindow;
    [SerializeField] private DecoySpawner _decoySpawner;
    [SerializeField] private TopDownCameraController _cameraController;
    [SerializeField] private TutorialHintView _hintView;
    [SerializeField] private GameObject _exitDoor;
    [SerializeField] private EnemyController[] _postTutorialEnemies;
    private bool _openExitDoorImmediately;

    [Header("Story Intro")]
    [SerializeField] private TutorialStoryStage _storyStage;
    [SerializeField] private Texture2D _meguNormalImage;
    [SerializeField] private Texture2D _meguPinchImage;
    [SerializeField] private Texture2D _meguVictoryImage;
    [SerializeField] private Texture2D _ihoneImage;
    [SerializeField] [Min(0f)] private float _storyFadeOutDuration = 0.75f;
    [SerializeField] [Min(0f)] private float _storyFadeInDuration = 1.4f;
    [SerializeField] [Min(0f)] private float _doorCameraLeadSeconds = 0.5f;
    [SerializeField] [Min(0f)] private float _surpriseHoldSeconds = 0.65f;
    [SerializeField] private string[] _shopOpeningMessages =
    {
        "メグ|pinch|small|今日も、トラップがひとつも売れなかった……",
        "IHone||none|今日のお客さんはゼロ。売り上げもゼロだね……。",
        "メグ|pinch|small|数字にしなくていいから！\nどうにかして<color=#FFB838>トラップ</color>を売れないかなぁ。"
    };
    [SerializeField] private string[] _shopAfterNoiseMessages =
    {
        "IHone||small|わっ、店の外から何か聞こえたよ！",
        "メグ|normal|none|何、今の音!? 扉の外を見に行こう！"
    };

    [Header("Opening Message")]
    [SerializeField] private Texture2D _messageCharacterImage;
    [SerializeField] [Min(1f)] private float _messageCharactersPerSecond = 28f;
    [SerializeField] [Min(0)] private int _openingGuideSlimeFocusPageIndex = 1;
    [SerializeField] [TextArea(3, 8)] private string[] _openingMessages =
    {
        "メグ|normal|none|なあんだ……ただのスライムか。",
        "IHone||none|お店の前に居座られたら、お客さんがもっと来なくなっちゃうね。",
        "メグ|pinch|small|ああもう！ これ以上店を邪魔しないで！ さっさと追い払うよ！"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _approachCompleteMessages =
    {
        "メグ|victory|big|在庫ならいくらでもあるんだから、遠慮なく使ってやる！"
    };

    [SerializeField] [TextArea(3, 8)] private string[] _combatIntroMessages =
    {
        "IHone||none|それなら、<color=#FFB838>トラップ</color>の出番だね。"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _trapInventoryIntroMessages =
    {
        "メグ|normal|none|まずは、このあたりを持っていこう。"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _hotbarReadyMessages =
    {
        "IHone||none|準備できたね。"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _comboPlacementIntroMessages =
    {
        "メグ|victory|small|まだこっちには気づいてないね。今のうちに、たくさん罠を置いて一気に倒しちゃおう！"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _comboReadyMessages =
    {
        "メグ|victory|none|いい感じ！",
        "IHone||none|複数のトラップが連続すれば、<color=#33F0FF>コンボ</color>になるよ！"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _decoyIntroMessages =
    {
        "IHone||none|でも、このままじゃ罠の方へ来てくれないよ。",
        "メグ|normal|none|それなら、<color=#FFB838>身代わり人形</color>で誘い込もう。"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _decoyNoticeMessages =
    {
        "IHone||small|食いついた！ 身代わり人形に向かってるよ！",
        "メグ|normal|none|そのまま、そのまま……！"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _dropPromptMessages =
    {
        "メグ|victory|big|聞いた!? 今の歓声！",
        "IHone||small|<color=#33F0FF>コンボ</color>が、ずいぶん注目を集めたみたい。",
        "メグ|victory|big|これなら、店の宣伝になるかも……！",
        "IHone||none|あれ？ スライムが何か落としたよ。"
    };
    [SerializeField] [TextArea(3, 8)] private string[] _tutorialFinishMessages =
    {
        "IHone||small|この調子なら、もっと店を注目させられそうだね。",
        "メグ|victory|big|だったら決まり。<color=#33F0FF>コンボ</color>で店を立て直すよ！"
    };

    [Header("Prefabs")]
    [SerializeField] private TrapInstance _arrowPrefab;
    [SerializeField] private TrapInstance _bombPrefab;
    [SerializeField] private TrapInstance[] _finishDropPrefabs;
    [SerializeField] private EnemyController _enemyPrefab;
    [SerializeField] private TrapDropPickup _dropPickupPrefab;

    [Header("Player Starts")]
    [SerializeField] private Transform _movementPlayerStart;
    [SerializeField] private Transform _guideSlimeSpawn;

    [Header("Placement")]
    [SerializeField] private TrapPlacementZone _basicPlacementZone;
    [SerializeField] private TrapPlacementZone _singlePlacementZone;
    [SerializeField] private TrapPlacementZone _comboPlacementZone;
    [SerializeField] private Transform _comboFinishTrapPoint;
    [SerializeField] [Min(0.1f)] private float _comboGuideRadius = 1.25f;
    [SerializeField] [Range(0f, 180f)] private float _comboGuideDirectionTolerance = 12f;
    [SerializeField] private Color _comboGuidePreviewColor = new Color(0.85f, 1f, 1f, 0.18f);
    [SerializeField] private Color _comboGuidePlacedEffectColor = new Color(1f, 0.95f, 0.35f, 0.95f);
    [SerializeField] [Min(0.05f)] private float _comboGuidePlacedEffectDuration = 0.45f;
    [SerializeField] [Min(0.1f)] private float _comboGuidePlacedEffectStartRadius = 0.45f;
    [SerializeField] [Min(0.1f)] private float _comboGuidePlacedEffectEndRadius = 1.35f;
    [SerializeField] [Min(0.005f)] private float _comboGuidePlacedEffectLineWidth = 0.06f;
    [SerializeField] [Min(3)] private int _comboGuidePlacedEffectSegments = 40;
    [SerializeField] [Min(0)] private int _comboGuidePlacedEffectCornerVertices = 4;
    [SerializeField] [Min(0)] private int _comboGuidePlacedEffectCapVertices = 4;
    [SerializeField] private float _comboGuidePlacedEffectHeightOffset = 0.08f;
    [SerializeField] private Color _comboGuideDirectionColor = new Color(1f, 0.9f, 0.05f, 1f);
    [SerializeField] private Color _comboGuideDirectionChevronColor = new Color(0f, 0.95f, 1f, 1f);
    [SerializeField] [Min(0.1f)] private float _comboGuideDirectionLength = 2.25f;
    [SerializeField] [Min(0.05f)] private float _comboGuideDirectionHeadLength = 0.55f;
    [SerializeField] [Range(5f, 80f)] private float _comboGuideDirectionHeadAngle = 35f;
    [SerializeField] [Min(0.005f)] private float _comboGuideDirectionLineWidth = 0.12f;
    [SerializeField] [Min(0.005f)] private float _comboGuideDirectionChevronLineWidth = 0.14f;
    [SerializeField] [Min(1)] private int _comboGuideDirectionChevronCount = 3;
    [SerializeField] [Min(0.05f)] private float _comboGuideDirectionChevronLength = 0.55f;
    [SerializeField] [Min(0.05f)] private float _comboGuideDirectionChevronWidth = 0.8f;
    [SerializeField] private float _comboGuideDirectionHeightOffset = 0.12f;
    [SerializeField] private Vector3 _comboGuideDownArrowOffset = new Vector3(4.5f, 0f, 0f);
    [SerializeField] private Vector3 _comboGuideRightArrowOffset = new Vector3(4.5f, 0f, -5.5f);
    [SerializeField] private Vector3 _comboGuideBombOffset = new Vector3(9.5f, 0f, -5.5f);
    [SerializeField] private float _comboGuideDownArrowYaw = 180f;
    [SerializeField] private float _comboGuideRightArrowYaw = 90f;
    [SerializeField] [Min(0f)] private float _comboSlimePlacementBlockRadius = 3.25f;
    [SerializeField] private Vector3 _guideSlimeIdleFacing = Vector3.left;
    [SerializeField] private Vector3 _decoyGuideOffset = new Vector3(7f, 0f, 0f);
    [SerializeField] [Min(0.1f)] private float _decoyGuideRadius = 1.25f;
    [SerializeField] [Min(0.1f)] private float _decoyGuidePlayerActivationRadius = 2.25f;
    [SerializeField] private Color _decoyGuideColor = new Color(0.1f, 1f, 0.45f, 0.62f);
    [SerializeField] [Min(0.001f)] private float _decoyGuideMarkerHeight = 0.03f;
    [SerializeField] [Min(0f)] private float _decoyGuideMarkerHeightOffset = 0.03f;
    [SerializeField] [Min(0f)] private float _decoyNoticeDelayAfterSurprise = 0.35f;
    [SerializeField] [Min(0f)] private float _dropPromptDelayAfterDefeat = 3.2f;
    [SerializeField] [Min(0f)] private float _finishDropScatterRadius = 1.6f;
    [SerializeField] [Min(0f)] private float _finishDropLaunchSpeed = 2.5f;

    [Header("Enemy Paths")]
    [SerializeField] private Transform _decoyEnemySpawnLeft;
    [SerializeField] private Transform _decoyEnemySpawnRight;
    [SerializeField] private Transform _singleEnemySpawn;
    [SerializeField] private Transform _singleEnemyGoal;
    [SerializeField] private Transform _comboEnemySpawn;
    [SerializeField] private Transform _comboEnemyGoal;
    [SerializeField] [Min(0.1f)] private float _enemyPathSpeed = 3f;

    [Header("Progress")]
    [SerializeField] [Min(0.1f)] private float _movementDistancePerDirection = 0.6f;
    [SerializeField] [Min(0.1f)] private float _guideSlimeApproachDistance = 4f;
    [SerializeField] [Min(0.1f)] private float _decoyObserveSeconds = 6f;
    [SerializeField] [Min(0f)] private float _dropExplanationMinimumSeconds = 1f;
    [SerializeField] [Min(0f)] private float _completionHintSeconds = 2.5f;

    private TutorialStep _currentStep;
    private TutorialStep? _pendingStep;
    private float _decoyObserveRemaining;
    private Vector3 _previousPlayerPosition;
    private readonly float[] _movementProgress = new float[4];
    private TrapBasicsPhase _basicPhase;
    private int _requiredHotbarIndex;
    private TrapInstance _basicPlacedTrap;
    private TrapInstance _singlePlacedTrap;
    private TrapInstance _comboMoveTrap;
    private TrapInstance _comboFinishTrap;
    private EnemyController _activeEnemy;
    private TutorialEnemyPathDriver _enemyPathDriver;
    private TrapDropPickup _ownedDrop;
    private readonly List<ComboTrapGuide> _comboTrapGuides = new();
    // 「影に合わせて置き直そう」ヒントを表示中かどうか。
    // 置きミス分を回収し終えたときに、通常の操作説明へ戻すかどうかの判断に使う。
    private bool _comboPlacementMissHintActive;
    // 指定された影の位置以外に置かれている（＝置きミスしている）トラップ。
    // このセットが空になった時点で通常の操作説明へ戻す。
    private readonly HashSet<TrapInstance> _misplacedComboTraps = new();
    private readonly List<EnemyController> _decoyEnemies = new();
    private bool _decoyEnemiesSpawned;
    private bool _decoyObserveComplete;
    private MessageSequence _decoyNoticeSequence;
    private MessageSequence _dropPromptSequence;
    private MessageSequence _tutorialFinishSequence;
    private bool _decoyNoticeMessageActive;
    private bool _dropPromptMessageActive;
    private bool _tutorialFinishMessageActive;
    private GameObject _decoyGuideMarker;
    private Coroutine _decoyNoticeRoutine;
    private Coroutine _dropPromptRoutine;
    private readonly List<TrapDropPickup> _finishDrops = new();
    private Vector3 _pendingFinishDropCenter;
    private int _finishDropsCollected;
    private bool _finishDropCollectionActive;
    private bool _attemptFailed;
    private bool _controlsLocked;
    private bool _dropExplanationActive;
    private float _dropExplanationRemaining;
    private float _completionHintRemaining;
    private bool _completionHintVisible;
    private MessageSequence _openingSequence;
    private MessageSequence _shopOpeningSequence;
    private MessageSequence _shopNoiseSequence;
    private MessageSequence _shopAfterNoiseSequence;
    private MessageSequence _approachCompleteSequence;
    private MessageSequence _combatIntroSequence;
    private MessageSequence _trapBasicsSequence;
    private bool _openingMessageActive;
    private bool _shopOpeningMessageActive;
    private bool _waitingForShopExit;
    private bool _storyTransitionActive;
    private bool _approachCompleteMessageActive;
    private bool _combatIntroMessageActive;
    private bool _trapBasicsMessageActive;
    private bool _waitingForOpeningClick;
    private bool _suppressInventoryOpenChanged;
    private EnemyController _guideSlime;
    private readonly HashSet<TrapInstance> _tutorialPlacedTraps = new();
    private TrapSlot[] _postTutorialHotbarSlots;
    private TrapSlot[] _postTutorialInventorySlots;
    private IhoneCompanionLight _ihoneCompanion;
    private TutorialStoryEffects _storyEffects;
    private TutorialMessageHudPresenter _hudPresenter;

    public TutorialStep CurrentStep => _currentStep;

    private InventoryModel Inventory => _inventoryProvider != null ? _inventoryProvider.Model : null;

    public void ApplyDialogueOverrides(TutorialStageAssets assets)
    {
        if (assets == null)
        {
            return;
        }

        ApplyMessagesIfPresent(ref _openingMessages, assets.OpeningMessages);
        ApplyMessagesIfPresent(ref _approachCompleteMessages, assets.ApproachCompleteMessages);
        ApplyMessagesIfPresent(ref _combatIntroMessages, assets.CombatIntroMessages);
        ApplyMessagesIfPresent(ref _trapInventoryIntroMessages, assets.TrapInventoryIntroMessages);
        ApplyMessagesIfPresent(ref _hotbarReadyMessages, assets.HotbarReadyMessages);
        ApplyMessagesIfPresent(ref _comboPlacementIntroMessages, assets.ComboPlacementIntroMessages);
        ApplyMessagesIfPresent(ref _comboReadyMessages, assets.ComboReadyMessages);
        ApplyMessagesIfPresent(ref _decoyIntroMessages, assets.DecoyIntroMessages);
        ApplyMessagesIfPresent(ref _decoyNoticeMessages, assets.DecoyNoticeMessages);
        ApplyMessagesIfPresent(ref _dropPromptMessages, assets.DropPromptMessages);
        ApplyMessagesIfPresent(ref _tutorialFinishMessages, assets.TutorialFinishMessages);
    }

    public void ApplyPostTutorialLoadout(TutorialStageAssets assets)
    {
        _postTutorialHotbarSlots = assets != null ? assets.PostTutorialHotbarSlots : null;
        _postTutorialInventorySlots = assets != null ? assets.PostTutorialInventorySlots : null;
    }

    private static void ApplyMessagesIfPresent(ref string[] target, string[] source)
    {
        if (source == null || source.Length == 0)
        {
            return;
        }

        target = source;
    }

    public void Configure(
        PlayerMovement player,
        TrapPlacementController trapPlacement,
        HUDController hud,
        InventoryModelProvider inventoryProvider,
        UIWindowManager uiWindowManager,
        InventoryWindow inventoryWindow,
        DecoySpawner decoySpawner,
        TopDownCameraController cameraController,
        TutorialHintView hintView,
        TutorialStoryStage storyStage,
        Texture2D meguNormalImage,
        Texture2D meguPinchImage,
        Texture2D meguVictoryImage,
        Texture2D ihoneImage,
        Texture2D messageCharacterImage,
        TrapInstance arrowPrefab,
        TrapInstance bombPrefab,
        TrapInstance[] finishDropPrefabs,
        EnemyController enemyPrefab,
        TrapDropPickup dropPickupPrefab,
        Transform movementPlayerStart,
        Transform guideSlimeSpawn,
        TrapPlacementZone basicPlacementZone,
        TrapPlacementZone singlePlacementZone,
        TrapPlacementZone comboPlacementZone,
        Transform comboFinishTrapPoint,
        Transform decoyEnemySpawnLeft,
        Transform decoyEnemySpawnRight,
        Transform singleEnemySpawn,
        Transform singleEnemyGoal,
        Transform comboEnemySpawn,
        Transform comboEnemyGoal,
        GameObject exitDoor,
        EnemyController[] postTutorialEnemies)
    {
        _player = player;
        _trapPlacement = trapPlacement;
        _hud = hud;
        _inventoryProvider = inventoryProvider;
        _uiWindowManager = uiWindowManager;
        _inventoryWindow = inventoryWindow;
        _decoySpawner = decoySpawner;
        _cameraController = cameraController;
        _hintView = hintView;
        _storyStage = storyStage;
        _meguNormalImage = meguNormalImage;
        _meguPinchImage = meguPinchImage;
        _meguVictoryImage = meguVictoryImage;
        _ihoneImage = ihoneImage;
        _messageCharacterImage = messageCharacterImage;
        _arrowPrefab = arrowPrefab;
        _bombPrefab = bombPrefab;
        _finishDropPrefabs = finishDropPrefabs;
        _enemyPrefab = enemyPrefab;
        _dropPickupPrefab = dropPickupPrefab;
        _movementPlayerStart = movementPlayerStart;
        _guideSlimeSpawn = guideSlimeSpawn;
        _basicPlacementZone = basicPlacementZone;
        _singlePlacementZone = singlePlacementZone;
        _comboPlacementZone = comboPlacementZone;
        _comboFinishTrapPoint = comboFinishTrapPoint;
        _decoyEnemySpawnLeft = decoyEnemySpawnLeft;
        _decoyEnemySpawnRight = decoyEnemySpawnRight;
        _singleEnemySpawn = singleEnemySpawn;
        _singleEnemyGoal = singleEnemyGoal;
        _comboEnemySpawn = comboEnemySpawn;
        _comboEnemyGoal = comboEnemyGoal;
        _exitDoor = exitDoor;
        _postTutorialEnemies = postTutorialEnemies;
        _ihoneCompanion = player != null ? player.GetComponent<IhoneCompanionLight>() : null;
        _storyEffects = player != null ? player.GetComponent<TutorialStoryEffects>() : null;
        if (_storyEffects == null && player != null)
        {
            _storyEffects = player.gameObject.AddComponent<TutorialStoryEffects>();
        }

        EnemySightSurpriseVFX surpriseStyle = enemyPrefab != null
            ? enemyPrefab.GetComponent<EnemySightSurpriseVFX>()
            : null;
        if (_storyEffects != null && surpriseStyle != null)
        {
            _storyEffects.ConfigureSurpriseStyle(
                surpriseStyle.IconTexture,
                surpriseStyle.IconShader,
                surpriseStyle.AppearSound);
        }

        _hudPresenter = hud != null
            ? hud.GetComponentInParent<TutorialMessageHudPresenter>()
            : null;
    }

    private void Start()
    {
        if (!ValidateReferences())
        {
            enabled = false;
            return;
        }

        _trapPlacement.TrapPlaced += HandleTrapPlaced;
        _trapPlacement.TrapRecovered += HandleTrapRecovered;
        _decoySpawner.DecoySpawned += HandleDecoySpawned;
        _hud.OnCurrentSlotChanged += HandleHotbarChanged;
        _inventoryWindow.OpenChanged += HandleInventoryOpenChanged;
        Inventory.OnTrapAdded += HandleTrapAdded;
        _hintView.ResetRequested += ResetCurrentStep;
        _hintView.NextRequested += AdvancePendingStep;

        if (MessageManager.Instance != null)
        {
            MessageManager.Instance.SequenceFinished += HandleMessageSequenceFinished;
            MessageManager.Instance.ConversationPageChanged += HandleConversationPageChanged;
        }

        bool resumeFromCheckpoint =
            RespawnSession.TryConsumeTutorialSkip();

        // PlayerRespawner と Start の実行順が前後しても、復元した位置を
        // オープニング開始地点で上書きしないようにする。
        PrepareStoryStage(movePlayer: !resumeFromCheckpoint);

        if (resumeFromCheckpoint)
        {
            _storyStage?.SetInteriorVisible(false);
            // PlayerRespawnerが最後のセーブ位置を復元するため、開始地点へ移動させない。
            ResumeAfterTutorial();
            return;
        }

        RespawnSession.BeginNewTutorial();
        PrepareOpeningMessage();
        StartCoroutine(BeginOpeningWhenSceneTransitionReadyRoutine());
    }

    private void OnDestroy()
    {
        if (_trapPlacement != null)
        {
            _trapPlacement.TrapPlaced -= HandleTrapPlaced;
            _trapPlacement.TrapRecovered -= HandleTrapRecovered;
            _trapPlacement.AdditionalPlacementValidator = null;
        }

        if (_decoySpawner != null)
        {
            _decoySpawner.DecoySpawned -= HandleDecoySpawned;
            _decoySpawner.AdditionalSpawnValidator = null;
        }

        if (_hud != null)
        {
            _hud.OnCurrentSlotChanged -= HandleHotbarChanged;
        }

        if (_inventoryWindow != null)
        {
            _inventoryWindow.OpenChanged -= HandleInventoryOpenChanged;
        }

        if (Inventory != null)
        {
            Inventory.OnTrapAdded -= HandleTrapAdded;
        }

        if (_hintView != null)
        {
            _hintView.ResetRequested -= ResetCurrentStep;
            _hintView.NextRequested -= AdvancePendingStep;
        }

        if (MessageManager.Instance != null)
        {
            MessageManager.Instance.SequenceFinished -= HandleMessageSequenceFinished;
            MessageManager.Instance.ConversationPageChanged -= HandleConversationPageChanged;
        }

        ReleaseEnemySubscriptions();
        _hudPresenter?.SetHudSuppressed(false);
        SetPlayerControlsLocked(false);
    }

    private void Update()
    {
        if (_shopOpeningMessageActive || _storyTransitionActive)
        {
            return;
        }

        if (_waitingForShopExit)
        {
            if (_storyStage != null && _storyStage.IsPlayerAtExit(_player.transform))
            {
                _waitingForShopExit = false;
                StartCoroutine(TransitionFromShopRoutine());
            }

            return;
        }

        if (_waitingForOpeningClick)
        {
            if (WasExplanationAdvancePressed())
            {
                _waitingForOpeningClick = false;
                ShowOpeningMessage();
            }

            return;
        }

        if (_openingMessageActive)
        {
            return;
        }

        if (_approachCompleteMessageActive)
        {
            return;
        }

        if (_combatIntroMessageActive)
        {
            return;
        }

        if (_trapBasicsMessageActive)
        {
            return;
        }

        if (_decoyNoticeMessageActive)
        {
            return;
        }

        if (_dropPromptMessageActive)
        {
            return;
        }

        if (_tutorialFinishMessageActive)
        {
            return;
        }

        if (_dropExplanationActive)
        {
            UpdateDropExplanation();
            _previousPlayerPosition = _player.transform.position;
            return;
        }

        if (_pendingStep.HasValue)
        {
            _previousPlayerPosition = _player.transform.position;
            return;
        }

        if (_currentStep == TutorialStep.Complete && _completionHintVisible)
        {
            _completionHintRemaining -= Time.unscaledDeltaTime;

            if (_completionHintRemaining <= 0f)
            {
                _completionHintVisible = false;
                _hintView.Hide();
            }

            return;
        }

        switch (_currentStep)
        {
            case TutorialStep.Movement:
                UpdateMovementStep();
                break;
            case TutorialStep.Decoy:
                UpdateDecoyStep();
                break;
            case TutorialStep.TrapBasics:
                UpdateTrapBasicsStep();
                break;
        }

        _previousPlayerPosition = _player.transform.position;
    }

    private void BeginStep(TutorialStep step)
    {
        CleanupStepObjects();
        SetPlayerControlsLocked(false);
        _currentStep = step;
        _attemptFailed = false;
        _hintView.SetNextButtonVisible(false);

        if (step != TutorialStep.Movement && step != TutorialStep.TrapBasics)
        {
            DestroyGuideSlime();
        }

        _inventoryWindow.SetInventoryInteractionEnabled(true);
        _inventoryWindow.InputEnabled =
            step == TutorialStep.TrapBasics
            || step == TutorialStep.Inventory
            || step == TutorialStep.Complete;

        switch (step)
        {
            case TutorialStep.Movement:
                BeginMovementStep();
                break;
            case TutorialStep.Decoy:
                BeginDecoyStep();
                break;
            case TutorialStep.TrapBasics:
                BeginTrapBasicsStep();
                break;
            case TutorialStep.SingleAttack:
                BeginSingleAttackStep();
                break;
            case TutorialStep.ComboAttack:
                BeginComboAttackStep();
                break;
            case TutorialStep.Inventory:
                BeginInventoryStep();
                break;
            case TutorialStep.Complete:
                BeginCompleteStep();
                break;
        }
    }

    private void PrepareOpeningMessage()
    {
        _waitingForOpeningClick = false;
        _openingMessageActive = false;
        ClearInventory();
        MessageManager.Instance?.HideAllHints();
        _hudPresenter?.SetHudSuppressed(true);
        _hintView.Hide();
        _cameraController?.SetFollowTarget(_player.transform);
        _cameraController?.SnapToCurrentMode();

        if (_trapPlacement != null)
        {
            _trapPlacement.SetInputEnabled(false);
        }
    }

    private void PrepareStoryStage(bool movePlayer)
    {
        if (_storyStage == null || _storyStage.PlayerStart == null)
        {
            return;
        }

        _storyStage.SetInteriorVisible(true);
        if (movePlayer)
        {
            MovePlayerTo(_storyStage.PlayerStart);
            FacePlayerAwayFromShopDoor();
        }

        _cameraController?.SetFollowTarget(_player.transform);
        _cameraController?.SnapToCurrentMode();
    }

    private IEnumerator BeginOpeningWhenSceneTransitionReadyRoutine()
    {
        yield return null;

        if (_storyStage != null)
        {
            ShowShopOpeningMessage();
        }
        else
        {
            ShowOpeningMessage();
        }
    }

    private void ShowShopOpeningMessage()
    {
        if (MessageManager.Instance == null)
        {
            BeginShopExitWalk();
            return;
        }

        _shopOpeningSequence = CreateTutorialConversation(
            "TutorialShopOpening",
            _shopOpeningMessages,
            "店の外の音を見に行こう。");
        _shopOpeningMessageActive = true;
        SetPlayerControlsLocked(true);
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_shopOpeningSequence);
    }

    private IEnumerator PlayShopDoorNoiseRoutine()
    {
        if (_storyStage != null && _storyStage.ExitPoint != null && _cameraController != null)
        {
            Vector3 focus = _storyStage.ExitPoint.position;
            focus.y = _player.transform.position.y;
            _cameraController.FocusTemporaryWorldPoint(focus);
        }

        if (_doorCameraLeadSeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(_doorCameraLeadSeconds);
        }

        _storyEffects?.PlayDoorBang();

        if (MessageManager.Instance == null)
        {
            yield return ReactToShopNoiseRoutine();
            yield break;
        }

        _shopNoiseSequence = CreateTutorialConversation(
            "TutorialShopDoorBang",
            new[] { "SE||impact|<size=260%><b>ガタン！！！</b></size>" },
            "ガタン！！");
        MessageManager.Instance.Enqueue(_shopNoiseSequence);
    }

    private IEnumerator ReactToShopNoiseRoutine()
    {
        _cameraController?.ReturnToFollowTarget();
        yield return new WaitForSecondsRealtime(0.2f);

        FacePlayerTowardShopDoor();
        _storyEffects?.PlaySurprise();

        if (_surpriseHoldSeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(_surpriseHoldSeconds);
        }

        ShowShopAfterNoiseMessage();
    }

    private void ShowShopAfterNoiseMessage()
    {
        if (MessageManager.Instance == null)
        {
            BeginShopExitWalk();
            return;
        }

        _shopAfterNoiseSequence = CreateTutorialConversation(
            "TutorialShopAfterNoise",
            _shopAfterNoiseMessages,
            "何、今の音!? 見に行こう！");
        MessageManager.Instance.Enqueue(_shopAfterNoiseSequence);
    }

    private void BeginShopExitWalk()
    {
        _shopOpeningMessageActive = false;
        _waitingForShopExit = true;
        SetPlayerControlsLocked(false);
        _trapPlacement.SetInputEnabled(false);
        _inventoryWindow.InputEnabled = false;
        _hintView.Show(
            "店の外へ",
            "<color=#8EEBFF>WASD</color>で扉まで移動しよう。");
        _hudPresenter?.ShowHintWhileHudSuppressed();
    }

    private IEnumerator TransitionFromShopRoutine()
    {
        _storyTransitionActive = true;
        SetPlayerControlsLocked(true);
        _hintView.Hide();

        SceneFader fader = SceneFader.Instance;
        if (fader != null)
        {
            yield return fader.FadeOutAsync(_storyFadeOutDuration);
        }

        // 暗転中に生成を済ませ、フェードイン時には最初からそこにいるように見せる。
        SpawnGuideSlime();

        if (_storyEffects != null)
        {
            yield return _storyEffects.PlayTravelFootsteps(2, 0.2f);
        }

        _storyStage?.SetInteriorVisible(false);
        MovePlayerTo(_movementPlayerStart);
        FacePlayerTowardGuideSlime();
        _cameraController?.SetFollowTarget(_player.transform);
        _cameraController?.SnapToCurrentMode();

        if (_storyEffects != null)
        {
            yield return _storyEffects.PlayTravelFootsteps(2, 0.2f);
        }

        if (fader != null)
        {
            yield return fader.FadeInAsync(_storyFadeInDuration);
        }

        _storyTransitionActive = false;
        ShowOpeningMessage();
    }

    private void MovePlayerTo(Transform destination)
    {
        if (_player == null || destination == null)
        {
            return;
        }

        TeleportPlayer(destination);
        _player.ForceIdle();
    }

    private void FacePlayerAwayFromShopDoor()
    {
        if (_storyStage == null || _storyStage.ExitPoint == null || _player == null)
        {
            return;
        }

        Vector3 awayFromDoor = _player.transform.position - _storyStage.ExitPoint.position;
        _player.SetFacingDirection(awayFromDoor);
    }

    private void FacePlayerTowardShopDoor()
    {
        if (_storyStage == null || _storyStage.ExitPoint == null || _player == null)
        {
            return;
        }

        Vector3 towardDoor = _storyStage.ExitPoint.position - _player.transform.position;
        _player.SetFacingDirection(towardDoor);
    }

    private void FacePlayerTowardGuideSlime()
    {
        if (_guideSlimeSpawn == null || _player == null)
        {
            return;
        }

        Vector3 towardSlime = _guideSlimeSpawn.position - _player.transform.position;
        _player.SetFacingDirection(towardSlime);
    }

    private void ShowOpeningMessage()
    {
        if (MessageManager.Instance == null)
        {
            _hudPresenter?.SetHudSuppressed(false);
            BeginStep(TutorialStep.Movement);
            return;
        }

        SpawnGuideSlime();

        _openingSequence = CreateTutorialConversation(
            "TutorialOpeningMessage",
            _openingMessages,
            "まずは少し歩いてみよう。");
        _openingMessageActive = true;
        SetPlayerControlsLocked(true);
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_openingSequence);
    }

    private void HandleMessageSequenceFinished(MessageSequence sequence)
    {
        if (sequence == _shopOpeningSequence)
        {
            _shopOpeningSequence = null;
            StartCoroutine(PlayShopDoorNoiseRoutine());
            return;
        }

        if (sequence == _shopNoiseSequence)
        {
            _shopNoiseSequence = null;
            StartCoroutine(ReactToShopNoiseRoutine());
            return;
        }

        if (sequence == _shopAfterNoiseSequence)
        {
            _shopAfterNoiseSequence = null;
            BeginShopExitWalk();
            return;
        }

        if (sequence == _openingSequence)
        {
            _openingMessageActive = false;
            _openingSequence = null;
            _cameraController?.ReturnToFollowTarget();
            _hudPresenter?.SetHudSuppressed(false);
            BeginStep(TutorialStep.Movement);
            return;
        }

        if (sequence == _approachCompleteSequence)
        {
            _approachCompleteMessageActive = false;
            _approachCompleteSequence = null;
            ShowCombatIntroMessage();
            return;
        }

        if (sequence == _combatIntroSequence)
        {
            _combatIntroMessageActive = false;
            _combatIntroSequence = null;
            BeginStep(TutorialStep.TrapBasics);
            return;
        }

        if (sequence == _trapBasicsSequence)
        {
            HandleTrapBasicsMessageFinished();
            return;
        }

        if (sequence == _decoyNoticeSequence)
        {
            _decoyNoticeMessageActive = false;
            _decoyNoticeSequence = null;

            if (_decoyObserveComplete)
            {
                _cameraController?.ReturnToFollowTarget();
            }
            else
            {
                FocusCameraOnGuideSlime();
            }

            return;
        }

        if (sequence == _dropPromptSequence)
        {
            _dropPromptMessageActive = false;
            _dropPromptSequence = null;
            BeginFinishDropCollection();
            return;
        }

        if (sequence == _tutorialFinishSequence)
        {
            _tutorialFinishMessageActive = false;
            _tutorialFinishSequence = null;
            BeginStep(TutorialStep.Complete);
        }
    }

    private void HandleConversationPageChanged(MessageSequence sequence, int pageIndex)
    {
        if (sequence != null
            && pageIndex >= 0
            && pageIndex < sequence.Pages.Count
            && sequence.Pages[pageIndex].Speaker == "IHone")
        {
            _ihoneCompanion?.PlayTalkReaction();
        }

        if (sequence == _openingSequence && pageIndex == _openingGuideSlimeFocusPageIndex)
        {
            FocusCameraOnGuideSlime();
        }
    }

    private MessageSequence CreateTutorialConversation(string name, string[] messages, string fallbackMessage)
    {
        List<MessagePage> pages = new();

        if (messages != null)
        {
            foreach (string message in messages)
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    pages.Add(CreateDialoguePage(message));
                }
            }
        }

        if (pages.Count == 0)
        {
            pages.Add(MessagePage.Create("IHone", fallbackMessage));
        }

        return MessageSequence.CreateRuntime(
            name,
            MessageDisplayMode.Conversation,
            _messageCharacterImage,
            _messageCharactersPerSecond,
            4f,
            pages);
    }

    private MessagePage CreateDialoguePage(string encodedMessage)
    {
        string[] parts = encodedMessage.Split('|', 4);
        if (parts.Length < 4)
        {
            return MessagePage.Create("IHone", encodedMessage, _ihoneImage ?? _messageCharacterImage);
        }

        string speaker = string.IsNullOrWhiteSpace(parts[0]) ? "IHone" : parts[0].Trim();
        bool isSoundEffect = speaker.Equals("SE", System.StringComparison.OrdinalIgnoreCase);
        Texture2D portrait = ResolveDialoguePortrait(speaker, parts[1]);
        MessageEmphasis emphasis = parts[2].Trim().ToLowerInvariant() switch
        {
            "small" => MessageEmphasis.SmallShake,
            "big" => MessageEmphasis.BigShake,
            "impact" => MessageEmphasis.ImpactShake,
            _ => MessageEmphasis.None
        };

        return MessagePage.Create(
            isSoundEffect ? string.Empty : speaker,
            parts[3],
            isSoundEffect ? null : portrait,
            emphasis,
            isSoundEffect ? MessagePageLayout.FullWidth : MessagePageLayout.Character);
    }

    private Texture2D ResolveDialoguePortrait(string speaker, string expression)
    {
        if (speaker == "IHone")
        {
            return _ihoneImage ?? _messageCharacterImage;
        }

        return expression.Trim().ToLowerInvariant() switch
        {
            "pinch" => _meguPinchImage ?? _meguNormalImage,
            "victory" => _meguVictoryImage ?? _meguNormalImage,
            _ => _meguNormalImage ?? _messageCharacterImage
        };
    }

    private void SpawnGuideSlime()
    {
        if (_guideSlime != null || _enemyPrefab == null || _guideSlimeSpawn == null)
        {
            return;
        }

        _guideSlime = Instantiate(_enemyPrefab, _guideSlimeSpawn.position, _guideSlimeSpawn.rotation);
        ApplyGuideSlimeIdleFacing();
        _guideSlime.gameObject.SetActive(true);
        _guideSlime.InitializeHealth(999);
        _guideSlime.enabled = false;

        EnemyTrapDropper dropper = _guideSlime.GetComponent<EnemyTrapDropper>();

        if (dropper != null)
        {
            Destroy(dropper);
        }
    }

    private void FocusCameraOnGuideSlime()
    {
        if (_cameraController != null && _guideSlime != null)
        {
            _cameraController.FocusTemporaryTarget(_guideSlime.transform);
        }
    }

    private void DestroyGuideSlime()
    {
        DestroyIfPresent(_guideSlime);
        _guideSlime = null;
    }

    private void ShowApproachCompleteMessage()
    {
        if (MessageManager.Instance == null)
        {
            ShowCombatIntroMessage();
            return;
        }

        _approachCompleteSequence = CreateTutorialConversation(
            "TutorialApproachSlimeCompleteMessage",
            _approachCompleteMessages,
            "いいね、ちゃんと近づけた！");
        _approachCompleteMessageActive = true;
        SetPlayerControlsLocked(true);
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_approachCompleteSequence);
    }

    private void ShowCombatIntroMessage()
    {
        if (MessageManager.Instance == null)
        {
            BeginStep(TutorialStep.TrapBasics);
            return;
        }

        _combatIntroSequence = CreateTutorialConversation(
            "TutorialCombatIntroMessage",
            _combatIntroMessages,
            "次は罠を置いてみよう。");
        _combatIntroMessageActive = true;
        SetPlayerControlsLocked(true);
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_combatIntroSequence);
    }

    private void BeginMovementStep()
    {
        ClearInventory();

        System.Array.Clear(_movementProgress, 0, _movementProgress.Length);
        _previousPlayerPosition = _player.transform.position;
        _hintView.SetResetButtonVisible(true);
        ShowMovementHint();
    }

    private void UpdateMovementStep()
    {
        ShowMovementHint();

        if (IsPlayerNearGuideSlime())
        {
            ShowApproachCompleteMessage();
        }
    }

    private void ShowMovementHint()
    {
        _hintView.Show(
            "移動",
            "<color=#8EEBFF>WASD</color>でスライムに近づこう。<color=#8EEBFF>Shiftを押しながら移動</color>すると、向きを変えずにカニ歩きできるよ！");
    }

    private bool IsPlayerNearGuideSlime()
    {
        if (_guideSlime == null || _player == null)
        {
            return false;
        }

        Vector3 toSlime = _guideSlime.transform.position - _player.transform.position;
        toSlime.y = 0f;
        return toSlime.magnitude <= _guideSlimeApproachDistance;
    }

    private bool AllMovementDirectionsComplete()
    {
        foreach (float progress in _movementProgress)
        {
            if (progress < _movementDistancePerDirection)
            {
                return false;
            }
        }

        return true;
    }

    private void BeginDecoyStep()
    {
        ClearInventory();
        _decoyEnemiesSpawned = false;
        _decoyObserveComplete = false;
        _decoyObserveRemaining = _decoyObserveSeconds;
        _decoySpawner.AdditionalSpawnValidator = ValidateDecoyPlacement;
        _decoySpawner.SpawnPositionOverride = GetDecoyGuidePosition;
        ShowDecoyGuideMarker();
        _hintView.SetResetButtonVisible(true);
        _hintView.Show("身代わり人形", "光っている場所に近づいて、\n<color=#8EEBFF>Qキー</color>で<color=#FFB838>身代わり人形</color>を出してみよう。");
    }

    private void UpdateDecoyStep()
    {
        if (_decoyObserveComplete)
        {
            return;
        }

        DecoyController decoy = FindFirstObjectByType<DecoyController>(FindObjectsInactive.Exclude);

        if (decoy == null)
        {
            return;
        }

        if (!_decoyEnemiesSpawned)
        {
            return;
        }

        _decoyObserveRemaining -= Time.deltaTime;

        if (_decoyObserveRemaining <= 0f)
        {
            _decoyObserveComplete = true;
            _hintView.Show("身代わり人形", "身代わり人形での誘導OK。次はこの流れでスライムを罠にかける処理へつなげる。");
        }
    }

    private void StartGuideSlimeDecoyRun()
    {
        if (_guideSlime == null)
        {
            SpawnGuideSlime();
        }

        if (_guideSlime == null)
        {
            return;
        }

        _guideSlime.InitializeHealth(ComboAttackEnemyHealth);
        _guideSlime.enabled = true;

        _activeEnemy = _guideSlime;
        _activeEnemy.OnDied -= HandleGuideSlimeDiedDuringDecoy;
        _activeEnemy.OnDied += HandleGuideSlimeDiedDuringDecoy;
    }

    private void HandleDecoySpawned(DecoyController decoy)
    {
        if (_currentStep != TutorialStep.Decoy || _decoyEnemiesSpawned || decoy == null)
        {
            return;
        }

        _decoyEnemiesSpawned = true;
        _decoyObserveRemaining = _decoyObserveSeconds;
        HideDecoyGuideMarker();
        _decoySpawner.AdditionalSpawnValidator = null;
        _decoySpawner.SpawnPositionOverride = null;
        SetPlayerControlsLocked(true);
        StartGuideSlimeDecoyRun();
        PlayGuideSlimeSurprise();
        ScheduleDecoyNoticeMessage();
    }

    private void ScheduleDecoyNoticeMessage()
    {
        if (_decoyNoticeRoutine != null)
        {
            StopCoroutine(_decoyNoticeRoutine);
        }

        _decoyNoticeRoutine = StartCoroutine(ShowDecoyNoticeAfterSurpriseRoutine());
    }

    private IEnumerator ShowDecoyNoticeAfterSurpriseRoutine()
    {
        if (_decoyNoticeDelayAfterSurprise > 0f)
        {
            yield return new WaitForSeconds(_decoyNoticeDelayAfterSurprise);
        }

        _decoyNoticeRoutine = null;
        ShowDecoyNoticeMessage();
    }

    private void ShowDecoyNoticeMessage()
    {
        if (MessageManager.Instance == null)
        {
            FocusCameraOnGuideSlime();
            return;
        }

        _decoyNoticeSequence = CreateTutorialConversation(
            "TutorialDecoyNotice",
            _decoyNoticeMessages,
            "こちらに気づいたみたい。様子を見てみよう。");
        _decoyNoticeMessageActive = true;
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_decoyNoticeSequence);
    }

    private void PlayGuideSlimeSurprise()
    {
        if (_guideSlime == null)
        {
            return;
        }

        EnemySightSurpriseVFX surprise = _guideSlime.GetComponent<EnemySightSurpriseVFX>();
        surprise?.PlayNow();
    }

    private void HandleGuideSlimeDiedDuringDecoy()
    {
        if (_activeEnemy != null)
        {
            _activeEnemy.OnDied -= HandleGuideSlimeDiedDuringDecoy;
        }

        _cameraController?.ReturnToFollowTarget();
        _decoyObserveComplete = true;
        _pendingFinishDropCenter = _activeEnemy != null ? _activeEnemy.transform.position : GetDecoyGuidePosition();
        SpawnFinishDrops(_pendingFinishDropCenter);
        ScheduleDropPromptMessage();
    }

    private void ScheduleDropPromptMessage()
    {
        if (_dropPromptRoutine != null)
        {
            StopCoroutine(_dropPromptRoutine);
        }

        _dropPromptRoutine = StartCoroutine(ShowDropPromptAfterDefeatFeedbackRoutine());
    }

    private IEnumerator ShowDropPromptAfterDefeatFeedbackRoutine()
    {
        if (_dropPromptDelayAfterDefeat > 0f)
        {
            yield return new WaitForSecondsRealtime(_dropPromptDelayAfterDefeat);
        }

        _dropPromptRoutine = null;
        ShowDropPromptMessage();
    }

    private void ShowDropPromptMessage()
    {
        if (MessageManager.Instance == null)
        {
            BeginFinishDropCollection();
            return;
        }

        _dropPromptSequence = CreateTutorialConversation(
            "TutorialDropPrompt",
            _dropPromptMessages,
            "倒したスライムが何かを落としたみたい。拾ってみよう。");
        _dropPromptMessageActive = true;
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_dropPromptSequence);
    }

    private void BeginFinishDropCollection()
    {
        SetPlayerControlsLocked(false);
        _finishDropCollectionActive = true;

        foreach (TrapDropPickup pickup in _finishDrops)
        {
            pickup?.SetAttractionEnabled(true);
        }

        if (_finishDrops.Count == 0)
        {
            FinishTutorialAfterDrops();
            return;
        }

        _hintView.Show("ドロップ", "落ちたトラップを拾ってみよう。");
    }

    private void SpawnFinishDrops(Vector3 center)
    {
        ClearFinishDrops();
        _finishDropsCollected = 0;
        _finishDropCollectionActive = false;
        List<TrapInstance> rewards = BuildFinishDropRewards();

        for (int i = 0; i < rewards.Count; i++)
        {
            TrapInstance prefab = rewards[i];

            if (prefab == null)
            {
                continue;
            }

            float angle = FullCircleRadians * i / Mathf.Max(1, rewards.Count);
            Vector3 horizontal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 position = center + horizontal * (_finishDropScatterRadius * HalfLengthMultiplier) + Vector3.up * 0.5f;
            Vector3 launchVelocity = horizontal * _finishDropLaunchSpeed + Vector3.up * _finishDropLaunchSpeed;
            TrapDropPickup pickup = Instantiate(_dropPickupPrefab, position, Quaternion.identity);
            pickup.Initialize(prefab, launchVelocity);
            pickup.SetAttractionEnabled(false);
            _finishDrops.Add(pickup);
        }
    }

    private List<TrapInstance> BuildFinishDropRewards()
    {
        List<TrapInstance> rewards = new();

        if (_postTutorialHotbarSlots != null)
        {
            foreach (TrapSlot slot in _postTutorialHotbarSlots)
            {
                if (slot == null || slot.IsEmpty)
                {
                    continue;
                }

                for (int i = 0; i < slot.Count; i++)
                {
                    rewards.Add(slot.TrapPrefab);
                }
            }
        }

        // 設定がない開発用シーンでも、既定の開始ロードアウトと同じ矢印×2にする。
        if (rewards.Count == 0 && _arrowPrefab != null)
        {
            rewards.Add(_arrowPrefab);
            rewards.Add(_arrowPrefab);
        }

        return rewards;
    }

    private void ClearFinishDrops()
    {
        foreach (TrapDropPickup pickup in _finishDrops)
        {
            DestroyIfPresent(pickup);
        }

        _finishDrops.Clear();
    }

    private bool ValidateDecoyPlacement(Vector3 position)
    {
        Vector3 guidePosition = GetDecoyGuidePosition();
        Vector2 horizontalOffset = new Vector2(position.x - guidePosition.x, position.z - guidePosition.z);

        if (horizontalOffset.sqrMagnitude > _decoyGuideRadius * _decoyGuideRadius)
        {
            return false;
        }

        if (_player == null)
        {
            return true;
        }

        Vector3 playerPosition = _player.transform.position;
        Vector2 playerOffset = new Vector2(playerPosition.x - guidePosition.x, playerPosition.z - guidePosition.z);
        return playerOffset.sqrMagnitude <= _decoyGuidePlayerActivationRadius * _decoyGuidePlayerActivationRadius;
    }

    private Vector3 GetDecoyGuidePosition()
    {
        Vector3 origin = _guideSlimeSpawn != null
            ? _guideSlimeSpawn.position
            : new Vector3(0f, 0f, 42f);

        origin.y = 0.15f;
        return origin + _decoyGuideOffset;
    }

    private void ShowDecoyGuideMarker()
    {
        HideDecoyGuideMarker();

        _decoyGuideMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _decoyGuideMarker.name = "TutorialDecoyGuideMarker";
        _decoyGuideMarker.transform.position = GetDecoyGuidePosition() + Vector3.up * _decoyGuideMarkerHeightOffset;
        _decoyGuideMarker.transform.localScale = new Vector3(
            _decoyGuideRadius / HalfLengthMultiplier,
            _decoyGuideMarkerHeight,
            _decoyGuideRadius / HalfLengthMultiplier);

        Collider markerCollider = _decoyGuideMarker.GetComponent<Collider>();

        if (markerCollider != null)
        {
            Destroy(markerCollider);
        }

        Renderer markerRenderer = _decoyGuideMarker.GetComponent<Renderer>();

        if (markerRenderer != null)
        {
            markerRenderer.material = CreateDecoyGuideMaterial();
        }
    }

    private Material CreateDecoyGuideMaterial()
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Transparent")
            ?? Shader.Find("Unlit/Color");

        Material material = new Material(shader)
        {
            name = "TutorialDecoyGuide",
            renderQueue = TransparentRenderQueue
        };

        SetMaterialColor(material, "_BaseColor", _decoyGuideColor);
        SetMaterialColor(material, "_Color", _decoyGuideColor);
        SetMaterialFloat(material, "_Surface", 1f);
        SetMaterialFloat(material, "_Blend", 0f);
        SetMaterialInt(material, "_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        SetMaterialInt(material, "_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        SetMaterialInt(material, "_ZWrite", 0);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        return material;
    }

    private void HideDecoyGuideMarker()
    {
        DestroyIfPresent(_decoyGuideMarker);
        _decoyGuideMarker = null;
    }

    private void BeginTrapBasicsStep()
    {
        ClearInventory();
        ClearComboTrapGuides();
        _basicPhase = TrapBasicsPhase.OpenInventory;
        Inventory.SetSlot(false, 0, _arrowPrefab, ComboArrowTrapCount);
        Inventory.SetSlot(false, 1, _bombPrefab, ComboBombTrapCount);
        _basicPlacementZone.SetAvailable(false);
        _trapPlacement.SetInputEnabled(false);
        _trapPlacement.AdditionalPlacementValidator = null;
        _inventoryWindow.InputEnabled = true;
        _inventoryWindow.SetInventoryInteractionEnabled(false);
        ShowTrapBasicsHint();
    }

    private void UpdateTrapBasicsStep()
    {
        if (_basicPhase != TrapBasicsPhase.MoveTrapsToHotbar)
        {
            return;
        }

        if (HasAllComboTrapsInHotbar())
        {
            _basicPhase = TrapBasicsPhase.HotbarReadyMessage;
            _inventoryWindow.InputEnabled = false;
            _inventoryWindow.SetInventoryInteractionEnabled(false);
            ShowTrapBasicsMessage(
                "TutorialHotbarReady",
                _hotbarReadyMessages,
                "スロットへの移動OK。<color=#8EEBFF>Eキー</color>でインベントリを閉じよう。");
        }
    }

    private void ApplyGuideSlimeIdleFacing()
    {
        if (_guideSlime == null || _guideSlimeIdleFacing.sqrMagnitude <= DirectionMagnitudeEpsilonSqr)
        {
            return;
        }

        Vector3 facing = _guideSlimeIdleFacing;
        facing.y = 0f;
        _guideSlime.transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
    }

    private void ShowTrapBasicsHint()
    {
        string arrowName = _arrowPrefab != null ? _arrowPrefab.DisplayName : "矢印トラップ";
        string bombName = _bombPrefab != null ? _bombPrefab.DisplayName : "ボムトラップ";
        string instruction = _basicPhase switch
        {
            TrapBasicsPhase.OpenInventory => "<color=#8EEBFF>Eキー</color>でインベントリを開こう。",
            TrapBasicsPhase.MoveTrapsToHotbar => $"インベントリにある<color=#FFB838>{arrowName}×2</color>と\n<color=#FFB838>{bombName}×1</color>をスロットへドラッグしよう。",
            TrapBasicsPhase.CloseInventory => "<color=#8EEBFF>Eキー</color>でインベントリを閉じよう。",
            TrapBasicsPhase.PlaceComboTraps => "<color=#8EEBFF>数字キーかマウスホイール</color>で罠を選択。\n<color=#8EEBFF>左クリック</color>で設置、マウスフリックで回転。\n失敗したら左クリック長押しで回収できるよ。",
            TrapBasicsPhase.ComboReadyMessage => "コンボ配置OK！",
            _ => string.Empty
        };

        _hintView.Show(
            "罠の準備",
            string.Empty,
            instruction);

        // 通常の操作説明を出した時点で、置き直しヒントは表示されていない状態に戻る。
        _comboPlacementMissHintActive = false;
    }

    /// <summary>
    /// コンボ配置用に配った罠（矢印×<see cref="ComboArrowTrapCount"/>・ボム×<see cref="ComboBombTrapCount"/>）が
    /// 全てホットバーへ戻っているか、つまり床に1つも残っていないかを返す。
    /// </summary>
    private bool HasAllComboTrapsInHotbar()
    {
        return HasHotbarTrapCount(_arrowPrefab, ComboArrowTrapCount)
            && HasHotbarTrapCount(_bombPrefab, ComboBombTrapCount);
    }

    private void BeginSingleAttackStep()
    {
        ClearInventory();
        Inventory.SetSlot(true, _hud.CurrentSlotIndex, _bombPrefab, 1);
        _singlePlacementZone.SetAvailable(true);
        _trapPlacement.AdditionalPlacementValidator = ValidatePlacement;
        SpawnTutorialEnemy(_singleEnemySpawn, _singleEnemyGoal, SingleAttackEnemyHealth);
        _hintView.Show("単発攻撃", "<color=#8EEBFF>数字キー（1〜9）かマウスホイール</color>で<color=#FFB838>ボムトラップ</color>を選んで、光っている場所に置こう。");
    }

    private void BeginComboAttackStep()
    {
        ClearInventory();
        Inventory.SetSlot(true, _hud.CurrentSlotIndex, _arrowPrefab, 1);
        _comboFinishTrap = Instantiate(
            _bombPrefab.transform.root.gameObject,
            _comboFinishTrapPoint.position,
            _comboFinishTrapPoint.rotation).GetComponentInChildren<TrapInstance>();

        if (_comboFinishTrap == null)
        {
            Debug.LogError("Bomb prefab does not contain TrapInstance.", this);
            FailAttempt("Bombの生成に失敗しました");
            return;
        }

        _comboFinishTrap.InitializeSourcePrefab(_bombPrefab);
        _comboPlacementZone.SetAvailable(true);
        _trapPlacement.AdditionalPlacementValidator = ValidatePlacement;
        SpawnTutorialEnemy(_comboEnemySpawn, _comboEnemyGoal, ComboAttackEnemyHealth);
        _hintView.Show("トラップコンボ", "ボムトラップの方へ矢印トラップを向けて、スライムを飛ばそう。");
    }

    private void BeginInventoryStep()
    {
        ClearInventory();
        Inventory.SetSlot(true, 0, _arrowPrefab, 3);
        Inventory.SetSlot(true, 1, _bombPrefab, 2);
        Inventory.SetSlot(false, 0, _arrowPrefab, 5);
        Inventory.SetSlot(false, 1, _bombPrefab, 3);
        _trapPlacement.SetInputEnabled(false);
        _hintView.Show("インベントリ", "<color=#8EEBFF>Eキー</color>でインベントリを開いてみよう。");
    }

    private void BeginCompleteStep()
    {
        RespawnSession.MarkTutorialCompleted();
        OpenExitDoor(_openExitDoorImmediately);
        _openExitDoorImmediately = false;

        if (_postTutorialEnemies != null)
        {
            foreach (EnemyController enemy in _postTutorialEnemies)
            {
                if (enemy != null)
                {
                    enemy.gameObject.SetActive(true);
                }
            }
        }

        _hintView.SetResetButtonVisible(false);
        _hintView.Show("チュートリアル終了", "基本操作は以上です。", "この先は本番。右の道へ進もう。");
        _completionHintRemaining = _completionHintSeconds;
        _completionHintVisible = true;
    }

    private void ResumeAfterTutorial()
    {
        _openExitDoorImmediately = true;
        BeginStep(TutorialStep.Complete);
        _completionHintVisible = false;
        _hintView.Hide();
    }

    private void OpenExitDoor(bool immediately)
    {
        if (_exitDoor == null)
        {
            return;
        }

        foreach (Collider blocker in _exitDoor.GetComponentsInChildren<Collider>(true))
        {
            blocker.enabled = false;
        }

        Animator doorAnimator = _exitDoor.GetComponentInChildren<Animator>(true);

        if (doorAnimator == null)
        {
            Debug.LogError("Tutorial exit door is missing its Animator.", _exitDoor);
            return;
        }

        if (immediately)
        {
            doorAnimator.Play(ExitDoorOpenStateName, 0, 1f);
            doorAnimator.Update(0f);
            return;
        }

        doorAnimator.SetTrigger(ExitDoorOpenTriggerName);
    }

    /// <summary>
    /// 開発者コマンド用に、進行中のステップを打ち切ってチュートリアルを完了状態にする。
    /// 通常クリアと同じ <see cref="ResumeAfterTutorial"/> を通すため、完了フラグの保存・
    /// 出口ゲートの破棄・本編用の敵の有効化・各種ガイドの後始末もまとめて実行される。
    /// </summary>
    public void SkipToComplete()
    {
        // 完了後に押されても何も起きないようにする。
        // BeginStep を再実行すると本編用の敵が二重に有効化されるため、ここで止める。
        if (_currentStep == TutorialStep.Complete)
        {
            return;
        }

        // オープニング待ち・デコイ通知・ドロップ催促など、時間差で進行を動かすコルーチンを全て止める。
        StopAllCoroutines();
        _decoyNoticeRoutine = null;
        _dropPromptRoutine = null;
        _storyStage?.SetInteriorVisible(false);
        MovePlayerTo(_movementPlayerStart);

        // 表示中の会話とヒントを閉じる。会話が握っている GameplayLock もここで解放される。
        if (MessageManager.Instance != null)
        {
            MessageManager.Instance.CancelConversation();
            MessageManager.Instance.HideAllHints();
        }

        // 保持中のシーケンス参照を切っておくと、後から SequenceFinished が届いても
        // HandleMessageSequenceFinished のどの分岐にも一致せず、勝手にステップが進まない。
        ClearPendingMessageState();

        // カメラが誘導スライムなどの一時対象を追っていると、直後の BeginStep(Complete) が
        // その対象を破棄するため、追従先を失ってカメラが停止してしまう。
        // 完了ステップへ入る前にプレイヤー追従へ戻し、その場へスナップさせる。
        // SetFollowTarget は _cameraMode も FollowTarget に戻すので、
        // CameraFixedAreaTrigger による固定に入っていた場合もここで解除される。
        if (_cameraController != null && _player != null)
        {
            _cameraController.SetFollowTarget(_player.transform);
            _cameraController.SnapToCurrentMode();
        }

        // 通常クリアと同じ順序で、ホットバーを本編用に整えてから完了ステップへ入る。
        FillHotbarForPostTutorial();
        ResumeAfterTutorial();

        Debug.Log("[TutorialController] 開発者コマンドによりチュートリアルをスキップしました。", this);
    }

    /// <summary>
    /// 進行中メッセージのフラグと、保持しているシーケンス参照をまとめて初期化する。
    /// </summary>
    private void ClearPendingMessageState()
    {
        _shopOpeningMessageActive = false;
        _shopOpeningSequence = null;
        _shopNoiseSequence = null;
        _shopAfterNoiseSequence = null;
        _waitingForShopExit = false;
        _storyTransitionActive = false;
        _waitingForOpeningClick = false;
        _openingMessageActive = false;
        _openingSequence = null;
        _approachCompleteMessageActive = false;
        _approachCompleteSequence = null;
        _combatIntroMessageActive = false;
        _combatIntroSequence = null;
        _trapBasicsMessageActive = false;
        _trapBasicsSequence = null;
        _decoyNoticeMessageActive = false;
        _decoyNoticeSequence = null;
        _dropPromptMessageActive = false;
        _dropPromptSequence = null;
        _tutorialFinishMessageActive = false;
        _tutorialFinishSequence = null;
        _pendingStep = null;
        _dropExplanationActive = false;
        _hudPresenter?.SetHudSuppressed(false);
    }

    private void HandleHotbarChanged(int index)
    {
        if (_currentStep != TutorialStep.TrapBasics
            || _basicPhase != TrapBasicsPhase.PlaceComboTraps)
        {
            return;
        }

        ShowTrapBasicsHint();
    }

    private void HandleTrapPlaced(TrapInstance placedTrap)
    {
        if (placedTrap != null)
        {
            _tutorialPlacedTraps.Add(placedTrap);
        }

        if (_attemptFailed)
        {
            return;
        }

        switch (_currentStep)
        {
            case TutorialStep.TrapBasics when _basicPhase == TrapBasicsPhase.PlaceComboTraps:
                RegisterComboTrapPlacement(placedTrap);
                break;

            case TutorialStep.SingleAttack when IsTrap(placedTrap, _bombPrefab):
                _singlePlacedTrap = placedTrap;
                _singlePlacementZone.SetAvailable(false);
                BeginEnemyRun();
                break;

            case TutorialStep.ComboAttack when IsTrap(placedTrap, _arrowPrefab):
                _comboMoveTrap = placedTrap;
                _comboPlacementZone.SetAvailable(false);
                BeginEnemyRun();
                break;
        }
    }

    private void HandleTrapRecovered(TrapInstance recoveredTrap)
    {
        if (_currentStep != TutorialStep.TrapBasics
            || _basicPhase != TrapBasicsPhase.PlaceComboTraps)
        {
            return;
        }

        _tutorialPlacedTraps.Remove(recoveredTrap);
        _misplacedComboTraps.Remove(recoveredTrap);
        ReleaseComboTrapPlacement(recoveredTrap);

        // 置き直しヒントを出した後、置きミスしたトラップが床から無くなったら
        // 通常の操作説明へ戻す。影の上に正しく置けている分は残っていてよい。
        if (_comboPlacementMissHintActive && !HasMisplacedComboTrap())
        {
            ShowTrapBasicsHint();
        }
    }

    /// <summary>
    /// 置きミスしたトラップが床に残っているかを返す。
    /// 回収以外の経路で消えたトラップが数に残らないよう、破棄済みの参照はここで取り除く。
    /// </summary>
    private bool HasMisplacedComboTrap()
    {
        _misplacedComboTraps.RemoveWhere(trap => trap == null);

        return _misplacedComboTraps.Count > 0;
    }

    private void HandleTrapBasicsMessageFinished()
    {
        _trapBasicsMessageActive = false;
        _trapBasicsSequence = null;

        switch (_basicPhase)
        {
            case TrapBasicsPhase.InventoryIntroMessage:
                _basicPhase = TrapBasicsPhase.MoveTrapsToHotbar;
                SetTutorialInventoryInputEnabled(true, true);
                ShowTrapBasicsHint();
                break;

            case TrapBasicsPhase.HotbarReadyMessage:
                _basicPhase = TrapBasicsPhase.CloseInventory;
                SetTutorialInventoryInputEnabled(true, false);
                ShowTrapBasicsHint();
                break;

            case TrapBasicsPhase.ComboPlacementIntroMessage:
                BeginComboTrapPlacementTask();
                break;

            case TrapBasicsPhase.ComboReadyMessage:
                _trapPlacement.SetInputEnabled(false);
                _basicPhase = TrapBasicsPhase.DecoyIntroMessage;
                ShowTrapBasicsMessage(
                    "TutorialDecoyIntro",
                    _decoyIntroMessages,
                    "次は<color=#8EEBFF>Qキー</color>で<color=#FFB838>身代わり人形</color>を置いて、スライムを誘導してみよう。");
                break;

            case TrapBasicsPhase.DecoyIntroMessage:
                BeginDecoyStepKeepingComboTraps();
                break;
        }
    }

    private void ShowTrapBasicsMessage(string name, string[] messages, string fallbackMessage)
    {
        if (MessageManager.Instance == null)
        {
            HandleTrapBasicsMessageFinished();
            return;
        }

        _trapBasicsSequence = CreateTutorialConversation(name, messages, fallbackMessage);
        _trapBasicsMessageActive = true;
        SetTutorialInventoryInputEnabled(false, false);
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_trapBasicsSequence);
    }

    private void BeginComboTrapPlacementTask()
    {
        // 前回の挑戦で残った置きミスの記録を持ち越さない。
        _misplacedComboTraps.Clear();
        _basicPhase = TrapBasicsPhase.PlaceComboTraps;
        _trapPlacement.AdditionalPlacementValidator = ValidatePlacement;
        _trapPlacement.SetInputEnabled(true);
        SetTutorialInventoryInputEnabled(false, false);
        BuildComboTrapGuides();
        ShowTrapBasicsHint();
    }

    private void BeginDecoyStepKeepingComboTraps()
    {
        _currentStep = TutorialStep.Decoy;
        _attemptFailed = false;
        _pendingStep = null;
        SetPlayerControlsLocked(false);
        _trapPlacement.AdditionalPlacementValidator = null;
        _trapPlacement.SetInputEnabled(false);
        SetTutorialInventoryInputEnabled(false, false);
        BeginDecoyStep();
    }

    private void SetTutorialInventoryInputEnabled(bool inputEnabled, bool interactionEnabled)
    {
        if (_inventoryWindow == null)
        {
            return;
        }

        _inventoryWindow.InputEnabled = inputEnabled;
        _inventoryWindow.SetInventoryInteractionEnabled(interactionEnabled);
    }

    private void RegisterComboTrapPlacement(TrapInstance placedTrap)
    {
        ComboTrapGuide guide = FindComboGuide(placedTrap.transform.position, placedTrap.transform.rotation, placedTrap);

        if (guide == null)
        {
            _hintView.Show(
                "罠の準備",
                "そこにも置けるけど、指定された影の位置じゃないとコンボにはならないよ。",
                "トラップに近づいて、長押しで回収しよう\nその後、影に合わせて置き直そう");

            // 置きミス分を回収し終えたときに通常の操作説明へ戻せるよう、
            // 表示中であることと、対象のトラップを覚えておく。
            _comboPlacementMissHintActive = true;
            _misplacedComboTraps.Add(placedTrap);
            return;
        }

        guide.PlacedTrap = placedTrap;
        placedTrap.transform.root.SetPositionAndRotation(guide.Position, guide.Rotation);
        PlayComboGuidePlacedEffect(guide.Position);

        if (guide.Ghost != null)
        {
            guide.Ghost.SetActive(false);
        }

        if (guide.DirectionIndicator != null)
        {
            guide.DirectionIndicator.SetActive(false);
        }

        if (!AreAllComboGuidesFilled())
        {
            return;
        }

        _basicPhase = TrapBasicsPhase.ComboReadyMessage;
        _trapPlacement.SetInputEnabled(false);
        ShowTrapBasicsMessage(
            "TutorialComboReady",
            _comboReadyMessages,
            "よし、うまくコンボになりそう。");
    }

    private void ReleaseComboTrapPlacement(TrapInstance recoveredTrap)
    {
        foreach (ComboTrapGuide guide in _comboTrapGuides)
        {
            if (guide.PlacedTrap != recoveredTrap)
            {
                continue;
            }

            guide.PlacedTrap = null;

            if (guide.Ghost != null)
            {
                guide.Ghost.SetActive(true);
            }

            if (guide.DirectionIndicator != null)
            {
                guide.DirectionIndicator.SetActive(true);
            }

            return;
        }
    }

    private void BuildComboTrapGuides()
    {
        ClearComboTrapGuides();

        Vector3 origin = _guideSlimeSpawn != null
            ? _guideSlimeSpawn.position
            : new Vector3(0f, 0f, 42f);

        origin.y = 0.15f;

        AddComboTrapGuide(
            _arrowPrefab,
            origin + _comboGuideDownArrowOffset,
            Quaternion.Euler(0f, _comboGuideDownArrowYaw, 0f));
        AddComboTrapGuide(
            _arrowPrefab,
            origin + _comboGuideRightArrowOffset,
            Quaternion.Euler(0f, _comboGuideRightArrowYaw, 0f));
        AddComboTrapGuide(
            _bombPrefab,
            origin + _comboGuideBombOffset,
            Quaternion.identity);
    }

    private void AddComboTrapGuide(TrapInstance requiredPrefab, Vector3 position, Quaternion rotation)
    {
        ComboTrapGuide guide = new ComboTrapGuide()
        {
            RequiredPrefab = requiredPrefab,
            Position = position,
            Rotation = rotation,
            Ghost = CreateTrapGhost(requiredPrefab, position, rotation),
            DirectionIndicator = CreateComboGuideDirectionIndicator(requiredPrefab, position, rotation)
        };

        _comboTrapGuides.Add(guide);
    }

    private GameObject CreateTrapGhost(TrapInstance prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject ghost = Instantiate(prefab.transform.root.gameObject, position, rotation);
        ghost.name = $"TutorialGhost_{prefab.name}";

        foreach (Collider collider in ghost.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        foreach (Rigidbody rigidbody in ghost.GetComponentsInChildren<Rigidbody>(true))
        {
            rigidbody.isKinematic = true;
            rigidbody.detectCollisions = false;
        }

        foreach (Behaviour behaviour in ghost.GetComponentsInChildren<Behaviour>(true))
        {
            behaviour.enabled = false;
        }

        foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = true;
            Material[] sourceMaterials = renderer.sharedMaterials;
            Material[] previewMaterials = new Material[sourceMaterials.Length];

            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                previewMaterials[i] = CreateComboGuidePreviewMaterial(sourceMaterials[i]);
            }

            renderer.sharedMaterials = previewMaterials;
        }

        _tutorialPlacedTraps.Remove(ghost.GetComponentInChildren<TrapInstance>());
        return ghost;
    }

    private GameObject CreateComboGuideDirectionIndicator(TrapInstance prefab, Vector3 position, Quaternion rotation)
    {
        if (!IsTrap(prefab, _arrowPrefab))
        {
            return null;
        }

        GameObject indicator = new GameObject("TutorialComboGuideDirection");
        indicator.transform.position = position + Vector3.up * _comboGuideDirectionHeightOffset;
        Material material = CreateComboGuideDirectionMaterial(_comboGuideDirectionColor);
        float directionLength = GetComboGuideDirectionLength(prefab);

        LineRenderer line = indicator.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = DirectionIndicatorPointCount;
        line.widthMultiplier = _comboGuideDirectionLineWidth;
        line.numCornerVertices = _comboGuidePlacedEffectCornerVertices;
        line.numCapVertices = _comboGuidePlacedEffectCapVertices;
        line.material = material;
        line.startColor = _comboGuideDirectionColor;
        line.endColor = _comboGuideDirectionColor;

        SetComboGuideDirectionPositions(line, position, rotation, directionLength);
        AddComboGuideDirectionChevrons(indicator.transform, position, rotation, directionLength);
        return indicator;
    }

    private Material CreateComboGuideDirectionMaterial(Color color)
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Transparent")
            ?? Shader.Find("Unlit/Color");

        Material material = new Material(shader)
        {
            name = "TutorialComboGuideDirection",
            renderQueue = TransparentRenderQueue
        };

        SetMaterialColor(material, "_BaseColor", color);
        SetMaterialColor(material, "_Color", color);
        SetMaterialFloat(material, "_Surface", 1f);
        SetMaterialFloat(material, "_Blend", 0f);
        SetMaterialInt(material, "_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        SetMaterialInt(material, "_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        SetMaterialInt(material, "_ZWrite", 0);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        return material;
    }

    private float GetComboGuideDirectionLength(TrapInstance prefab)
    {
        ILaunchPreviewProvider launchProvider = prefab != null
            ? prefab.GetComponentInChildren<ILaunchPreviewProvider>(true)
            : null;
        float predictedLength = launchProvider != null ? launchProvider.GetPredictedLaunchDistance() : 0f;
        return Mathf.Max(_comboGuideDirectionLength, predictedLength);
    }

    private void AddComboGuideDirectionChevrons(Transform parent, Vector3 position, Quaternion rotation, float directionLength)
    {
        Vector3 forward = GetFlatForward(rotation);
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        int chevronCount = Mathf.Max(1, _comboGuideDirectionChevronCount);
        Material material = CreateComboGuideDirectionMaterial(_comboGuideDirectionChevronColor);

        for (int i = 0; i < chevronCount; i++)
        {
            float t = (i + 1f) / (chevronCount + 1f);
            Vector3 center = position
                - forward * (directionLength * HalfLengthMultiplier)
                + forward * (directionLength * t)
                + Vector3.up * (_comboGuideDirectionHeightOffset + 0.01f);
            GameObject chevron = new GameObject($"TutorialComboGuideChevron_{i + 1}");
            chevron.transform.SetParent(parent, false);

            LineRenderer line = chevron.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = DirectionChevronPointCount;
            line.widthMultiplier = _comboGuideDirectionChevronLineWidth;
            line.numCornerVertices = _comboGuidePlacedEffectCornerVertices;
            line.numCapVertices = _comboGuidePlacedEffectCapVertices;
            line.material = material;
            line.startColor = _comboGuideDirectionChevronColor;
            line.endColor = _comboGuideDirectionChevronColor;

            SetComboGuideChevronPositions(line, center, forward, right);
        }
    }

    private void SetComboGuideDirectionPositions(LineRenderer line, Vector3 position, Quaternion rotation, float directionLength)
    {
        Vector3 forward = GetFlatForward(rotation);
        Vector3 rightHeadDirection =
            Quaternion.AngleAxis(ReversedDirectionDegrees - _comboGuideDirectionHeadAngle, Vector3.up) * forward;
        Vector3 leftHeadDirection =
            Quaternion.AngleAxis(ReversedDirectionDegrees + _comboGuideDirectionHeadAngle, Vector3.up) * forward;
        Vector3 center = position + Vector3.up * _comboGuideDirectionHeightOffset;
        Vector3 tail = center - forward * (directionLength * HalfLengthMultiplier);
        Vector3 head = center + forward * (directionLength * HalfLengthMultiplier);

        line.SetPosition(0, tail);
        line.SetPosition(1, head);
        line.SetPosition(2, head + rightHeadDirection.normalized * _comboGuideDirectionHeadLength);
        line.SetPosition(3, head);
        line.SetPosition(4, head + leftHeadDirection.normalized * _comboGuideDirectionHeadLength);
    }

    private void SetComboGuideChevronPositions(LineRenderer line, Vector3 center, Vector3 forward, Vector3 right)
    {
        Vector3 tip = center + forward * (_comboGuideDirectionChevronLength * HalfLengthMultiplier);
        Vector3 back = center - forward * (_comboGuideDirectionChevronLength * HalfLengthMultiplier);
        Vector3 leftBack = back - right * (_comboGuideDirectionChevronWidth * HalfLengthMultiplier);
        Vector3 rightBack = back + right * (_comboGuideDirectionChevronWidth * HalfLengthMultiplier);

        line.SetPosition(0, leftBack);
        line.SetPosition(1, tip);
        line.SetPosition(2, rightBack);
    }

    private static Vector3 GetFlatForward(Quaternion rotation)
    {
        Vector3 forward = rotation * Vector3.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude <= DirectionMagnitudeEpsilonSqr)
        {
            forward = Vector3.forward;
        }

        return forward.normalized;
    }

    private Material CreateComboGuidePreviewMaterial(Material sourceMaterial)
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Transparent")
            ?? Shader.Find("Unlit/Color");

        Material material = new Material(shader)
        {
            name = "TutorialComboGuidePreview",
            renderQueue = TransparentRenderQueue
        };

        Texture texture = null;

        if (sourceMaterial != null)
        {
            if (sourceMaterial.HasProperty("_BaseMap"))
            {
                texture = sourceMaterial.GetTexture("_BaseMap");
            }
            else if (sourceMaterial.HasProperty("_MainTex"))
            {
                texture = sourceMaterial.GetTexture("_MainTex");
            }
        }

        if (texture != null)
        {
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }

            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }
        }

        SetMaterialColor(material, "_BaseColor", _comboGuidePreviewColor);
        SetMaterialColor(material, "_Color", _comboGuidePreviewColor);
        SetMaterialFloat(material, "_Surface", 1f);
        SetMaterialFloat(material, "_Blend", 0f);
        SetMaterialInt(material, "_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        SetMaterialInt(material, "_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        SetMaterialInt(material, "_ZWrite", 0);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");

        return material;
    }

    private static void SetMaterialColor(Material material, string propertyName, Color color)
    {
        if (material != null && material.HasProperty(propertyName))
        {
            material.SetColor(propertyName, color);
        }
    }

    private static void SetMaterialFloat(Material material, string propertyName, float value)
    {
        if (material != null && material.HasProperty(propertyName))
        {
            material.SetFloat(propertyName, value);
        }
    }

    private static void SetMaterialInt(Material material, string propertyName, int value)
    {
        if (material != null && material.HasProperty(propertyName))
        {
            material.SetInt(propertyName, value);
        }
    }

    private void ClearComboTrapGuides()
    {
        foreach (ComboTrapGuide guide in _comboTrapGuides)
        {
            DestroyIfPresent(guide.Ghost);
            DestroyIfPresent(guide.DirectionIndicator);
        }

        _comboTrapGuides.Clear();
    }

    private ComboTrapGuide FindComboGuide(Vector3 position, Quaternion rotation, TrapInstance trap)
    {
        foreach (ComboTrapGuide guide in _comboTrapGuides)
        {
            if (guide.PlacedTrap == null && ComboGuideAllows(guide, position, rotation, trap))
            {
                return guide;
            }
        }

        return null;
    }

    private bool ComboGuideAllows(ComboTrapGuide guide, Vector3 position, Quaternion rotation, TrapInstance trap)
    {
        if (guide == null || guide.PlacedTrap != null || !IsTrap(trap, guide.RequiredPrefab))
        {
            return false;
        }

        Vector2 horizontalOffset = new Vector2(position.x - guide.Position.x, position.z - guide.Position.z);

        if (horizontalOffset.sqrMagnitude > _comboGuideRadius * _comboGuideRadius)
        {
            return false;
        }

        if (IsTrap(trap, _bombPrefab))
        {
            return true;
        }

        Vector3 placedForward = rotation * Vector3.forward;
        Vector3 requiredForward = guide.Rotation * Vector3.forward;
        placedForward.y = 0f;
        requiredForward.y = 0f;

        if (placedForward.sqrMagnitude <= DirectionMagnitudeEpsilonSqr
            || requiredForward.sqrMagnitude <= DirectionMagnitudeEpsilonSqr)
        {
            return true;
        }

        return Vector3.Angle(placedForward, requiredForward) <= _comboGuideDirectionTolerance;
    }

    private bool AreAllComboGuidesFilled()
    {
        return _comboTrapGuides.Count > 0 && _comboTrapGuides.TrueForAll(guide => guide.PlacedTrap != null);
    }

    private void PlayComboGuidePlacedEffect(Vector3 position)
    {
        StartCoroutine(ComboGuidePlacedEffectRoutine(position));
    }

    private IEnumerator ComboGuidePlacedEffectRoutine(Vector3 position)
    {
        GameObject effect = new GameObject("TutorialComboGuidePlacedEffect");
        effect.transform.position = position + Vector3.up * _comboGuidePlacedEffectHeightOffset;

        LineRenderer line = effect.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = _comboGuidePlacedEffectSegments;
        line.widthMultiplier = _comboGuidePlacedEffectLineWidth;
        line.numCornerVertices = _comboGuidePlacedEffectCornerVertices;
        line.numCapVertices = _comboGuidePlacedEffectCapVertices;

        Material material = CreateComboGuideEffectMaterial();
        line.material = material;

        float elapsed = 0f;

        while (elapsed < _comboGuidePlacedEffectDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _comboGuidePlacedEffectDuration);
            float radius = Mathf.Lerp(_comboGuidePlacedEffectStartRadius, _comboGuidePlacedEffectEndRadius, EaseOutCubic(t));
            Color color = _comboGuidePlacedEffectColor;
            color.a *= 1f - t;
            line.startColor = color;
            line.endColor = color;
            SetCircleLineRendererPositions(line, radius);
            yield return null;
        }

        Destroy(effect);
        Destroy(material);
    }

    private Material CreateComboGuideEffectMaterial()
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Transparent")
            ?? Shader.Find("Unlit/Color");

        Material material = new Material(shader)
        {
            name = "TutorialComboGuidePlacedEffect",
            renderQueue = TransparentRenderQueue
        };

        SetMaterialColor(material, "_BaseColor", _comboGuidePlacedEffectColor);
        SetMaterialColor(material, "_Color", _comboGuidePlacedEffectColor);
        SetMaterialFloat(material, "_Surface", 1f);
        SetMaterialFloat(material, "_Blend", 0f);
        SetMaterialInt(material, "_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        SetMaterialInt(material, "_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        SetMaterialInt(material, "_ZWrite", 0);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        return material;
    }

    private static void SetCircleLineRendererPositions(LineRenderer line, float radius)
    {
        int count = line.positionCount;

        for (int i = 0; i < count; i++)
        {
            float angle = (FullCircleRadians * i) / count;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
    }

    private static float EaseOutCubic(float value)
    {
        float inverse = 1f - value;
        return 1f - inverse * inverse * inverse;
    }

    private void BeginEnemyRun()
    {
        SetPlayerControlsLocked(true);
        _hintView.SetStatus("敵と罠の動きを見てみよう");
        _enemyPathDriver.BeginMoving();
    }

    private void SpawnTutorialEnemy(Transform spawn, Transform goal, int health)
    {
        _activeEnemy = Instantiate(_enemyPrefab, spawn.position, spawn.rotation);
        _activeEnemy.gameObject.SetActive(true);
        _activeEnemy.InitializeHealth(health);

        EnemyTrapDropper dropper = _activeEnemy.GetComponent<EnemyTrapDropper>();

        if (dropper != null)
        {
            Destroy(dropper);
        }

        _enemyPathDriver = _activeEnemy.gameObject.AddComponent<TutorialEnemyPathDriver>();
        _enemyPathDriver.Initialize(goal.position, _enemyPathSpeed);
        _enemyPathDriver.GoalReached += HandleEnemyGoalReached;
        _activeEnemy.OnDied += HandleEnemyDied;
    }

    private void SpawnDecoyEnemyNearDecoy(DecoyController decoy, Transform spawnOffsetSource)
    {
        if (decoy == null || spawnOffsetSource == null)
        {
            return;
        }

        Vector3 offset = spawnOffsetSource.position - _movementPlayerStart.position;
        offset.y = 0f;

        Vector3 spawnPosition = decoy.transform.position + offset;
        Vector3 directionToDecoy = decoy.transform.position - spawnPosition;
        directionToDecoy.y = 0f;
        Quaternion spawnRotation = directionToDecoy.sqrMagnitude > DirectionMagnitudeEpsilonSqr
            ? Quaternion.LookRotation(directionToDecoy.normalized, Vector3.up)
            : Quaternion.identity;

        EnemyController enemy = Instantiate(_enemyPrefab, spawnPosition, spawnRotation);
        enemy.gameObject.SetActive(true);
        enemy.InitializeHealth(999);

        EnemyTrapDropper dropper = enemy.GetComponent<EnemyTrapDropper>();

        if (dropper != null)
        {
            Destroy(dropper);
        }

        _decoyEnemies.Add(enemy);
    }

    private void HandleEnemyDied()
    {
        if (_activeEnemy == null)
        {
            return;
        }

        int combo = _activeEnemy.ComboTracker != null ? _activeEnemy.ComboTracker.CurrentCombo : 0;
        Vector3 deathPosition = _activeEnemy.transform.position;

        if (_currentStep == TutorialStep.SingleAttack && combo == 1)
        {
            SpawnArrowDrop(deathPosition);
            BeginDropExplanation();
        }
        else if (_currentStep == TutorialStep.ComboAttack && combo >= 2)
        {
            CompleteStep(TutorialStep.Inventory, "2 COMBO!");
        }
        else
        {
            FailAttempt("想定した罠の順序で倒せませんでした");
        }
    }

    private void SpawnArrowDrop(Vector3 position)
    {
        _ownedDrop = Instantiate(_dropPickupPrefab, position + Vector3.up * 0.5f, Quaternion.identity);
        _ownedDrop.Initialize(_arrowPrefab, Vector3.zero);
        _ownedDrop.SetAttractionEnabled(false);
        _ownedDrop.SetAttractionRange(0.75f);
    }

    private void BeginDropExplanation()
    {
        SetPlayerControlsLocked(false);
        _dropExplanationActive = true;
        _dropExplanationRemaining = _dropExplanationMinimumSeconds;
        _hintView.Show(
            "敵を撃破",
            "いい感じ！ 倒した敵からは、球になったトラップが落ちることがあるよ。",
            "クリック / Enter で次へ");
    }

    private void UpdateDropExplanation()
    {
        _dropExplanationRemaining -= Time.unscaledDeltaTime;

        if (_dropExplanationRemaining > 0f || !WasExplanationAdvancePressed())
        {
            return;
        }

        _dropExplanationActive = false;
        _ownedDrop?.SetAttractionEnabled(true);
        SetPlayerControlsLocked(false);
        _hintView.Show(
            "単発攻撃",
            "落ちた矢印トラップの球に近づいて拾ってみよう。",
            "矢印トラップを拾おう");
    }

    private void HandleTrapAdded(TrapInstance trap, int amount)
    {
        if (_currentStep == TutorialStep.Decoy && _finishDropCollectionActive)
        {
            _finishDropsCollected += Mathf.Max(1, amount);

            if (_finishDropsCollected >= _finishDrops.Count)
            {
                FinishTutorialAfterDrops();
            }

            return;
        }

        if (_currentStep == TutorialStep.SingleAttack && IsTrap(trap, _arrowPrefab))
        {
            _ownedDrop = null;
            _hintView.Show(
                "単発攻撃",
                "矢印トラップ回収OK！");
            CompleteStep(TutorialStep.ComboAttack, "OK！");
        }
    }

    private void HandleEnemyGoalReached()
    {
        FailAttempt("敵が罠を通過しました。「やり直す」で再挑戦できます");
    }

    private void HandleInventoryOpenChanged()
    {
        if (_suppressInventoryOpenChanged)
        {
            return;
        }

        if (_currentStep == TutorialStep.TrapBasics)
        {
            if (_basicPhase == TrapBasicsPhase.OpenInventory && _inventoryWindow.IsOpen)
            {
                _basicPhase = TrapBasicsPhase.InventoryIntroMessage;
                _inventoryWindow.InputEnabled = false;
                _inventoryWindow.SetInventoryInteractionEnabled(false);
                ShowTrapBasicsMessage(
                    "TutorialTrapInventoryIntro",
                    _trapInventoryIntroMessages,
                    "インベントリにある矢印トラップ×2とボムトラップ×1をスロットへ移そう。");
                return;
            }

            if (_basicPhase == TrapBasicsPhase.CloseInventory && !_inventoryWindow.IsOpen)
            {
                _basicPhase = TrapBasicsPhase.ComboPlacementIntroMessage;
                _trapPlacement.SetInputEnabled(false);
                ShowTrapBasicsMessage(
                    "TutorialComboPlacementIntro",
                    _comboPlacementIntroMessages,
                    "床の影に合わせて、矢印トラップ×2とボムトラップ×1を置いてみよう。");
                return;
            }
        }

        if (_currentStep == TutorialStep.Inventory && _inventoryWindow.IsOpen)
        {
            _inventoryWindow.InputEnabled = false;
            _inventoryWindow.SetInventoryInteractionEnabled(false);
            CompleteStep(TutorialStep.Complete);
        }
    }

    private void CompleteStep(TutorialStep nextStep, string status = "OK！")
    {
        if (_pendingStep.HasValue)
        {
            return;
        }

        SetPlayerControlsLocked(false);
        _hintView.SetStatus(status);
        _pendingStep = nextStep;
        _hintView.SetNextButtonVisible(true);
    }

    private void AdvancePendingStep()
    {
        if (!_pendingStep.HasValue)
        {
            return;
        }

        TutorialStep nextStep = _pendingStep.Value;
        _pendingStep = null;
        _hintView.SetNextButtonVisible(false);
        BeginStep(nextStep);
    }

    private void FailAttempt(string message)
    {
        _attemptFailed = true;
        SetPlayerControlsLocked(false);
        _trapPlacement.SetInputEnabled(false);
        _hintView.SetStatus(message);
    }

    private void ResetCurrentStep()
    {
        _dropExplanationActive = false;
        _pendingStep = null;
        _hintView.SetNextButtonVisible(false);
        BeginStep(_currentStep);
    }

    private bool ValidatePlacement(Vector3 position, Quaternion rotation, TrapInstance trap)
    {
        if (_currentStep == TutorialStep.TrapBasics)
        {
            return !_attemptFailed
                && _basicPhase == TrapBasicsPhase.PlaceComboTraps
                && !IsInsideComboSlimePlacementBlock(position)
                && IsExpectedComboTrap(trap);
        }

        TrapPlacementZone zone = _currentStep switch
        {
            TutorialStep.SingleAttack => _singlePlacementZone,
            TutorialStep.ComboAttack => _comboPlacementZone,
            _ => null
        };

        return !_attemptFailed && zone != null && zone.Allows(position, rotation, trap);
    }

    private bool IsInsideComboSlimePlacementBlock(Vector3 position)
    {
        if (_comboSlimePlacementBlockRadius <= 0f)
        {
            return false;
        }

        if (_basicPhase != TrapBasicsPhase.PlaceComboTraps)
        {
            return false;
        }

        Vector3 slimePosition = _guideSlime != null
            ? _guideSlime.transform.position
            : _guideSlimeSpawn != null
                ? _guideSlimeSpawn.position
                : Vector3.positiveInfinity;

        if (float.IsNaN(slimePosition.x)
            || float.IsNaN(slimePosition.z)
            || float.IsInfinity(slimePosition.x)
            || float.IsInfinity(slimePosition.z))
        {
            return false;
        }

        Vector2 horizontalOffset = new Vector2(position.x - slimePosition.x, position.z - slimePosition.z);
        return horizontalOffset.sqrMagnitude <= _comboSlimePlacementBlockRadius * _comboSlimePlacementBlockRadius;
    }

    private bool IsExpectedComboTrap(TrapInstance trap)
    {
        return IsTrap(trap, _arrowPrefab) || IsTrap(trap, _bombPrefab);
    }

    private void CleanupStepObjects()
    {
        _dropExplanationActive = false;
        _trapPlacement.AdditionalPlacementValidator = null;
        _decoySpawner.AdditionalSpawnValidator = null;
        _decoySpawner.SpawnPositionOverride = null;
        StopDecoyNoticeRoutine();
        StopDropPromptRoutine();
        HideDecoyGuideMarker();
        ClearFinishDrops();
        _basicPlacementZone.SetAvailable(false);
        _singlePlacementZone.SetAvailable(false);
        _comboPlacementZone.SetAvailable(false);
        ClearComboTrapGuides();
        ReleaseEnemySubscriptions();

        foreach (TrapInstance placedTrap in _tutorialPlacedTraps)
        {
            DestroyIfPresent(placedTrap);
        }

        _tutorialPlacedTraps.Clear();
        DestroyIfPresent(_activeEnemy);
        DestroyIfPresent(_basicPlacedTrap);
        DestroyIfPresent(_singlePlacedTrap);
        DestroyIfPresent(_comboMoveTrap);
        DestroyIfPresent(_comboFinishTrap);
        DestroyIfPresent(_ownedDrop);

        foreach (EnemyController decoyEnemy in _decoyEnemies)
        {
            DestroyIfPresent(decoyEnemy);
        }

        DestroyActiveDecoys();
        _decoyEnemies.Clear();
        _decoyEnemiesSpawned = false;
        _decoyObserveComplete = false;
        _finishDropCollectionActive = false;
        _dropPromptMessageActive = false;
        _dropPromptSequence = null;
        _finishDropsCollected = 0;
        _pendingFinishDropCenter = Vector3.zero;
        _decoyObserveRemaining = 0f;
        _activeEnemy = null;
        _enemyPathDriver = null;
        _basicPlacedTrap = null;
        _singlePlacedTrap = null;
        _comboMoveTrap = null;
        _comboFinishTrap = null;
        _ownedDrop = null;

        if (_inventoryWindow.IsOpen)
        {
            _suppressInventoryOpenChanged = true;
            try
            {
                _uiWindowManager.CloseWindow(_inventoryWindow);
            }
            finally
            {
                _suppressInventoryOpenChanged = false;
            }
        }
    }

    private void FinishTutorialAfterDrops()
    {
        if (!_finishDropCollectionActive)
        {
            return;
        }

        _finishDropCollectionActive = false;
        FillHotbarForPostTutorial();
        ShowTutorialFinishMessage();
    }

    private void FillHotbarForPostTutorial()
    {
        InventoryModel inventory = Inventory;

        if (inventory == null)
        {
            return;
        }

        for (int i = 0; i < inventory.HotbarSlotCount; i++)
        {
            inventory.SetSlot(true, i, null, 0);
        }

        for (int i = 0; i < inventory.InventorySlotCount; i++)
        {
            inventory.SetSlot(false, i, null, 0);
        }

        ApplyConfiguredSlots(inventory, true, _postTutorialHotbarSlots, inventory.HotbarSlotCount);
        ApplyConfiguredSlots(inventory, false, _postTutorialInventorySlots, inventory.InventorySlotCount);
    }

    private static void ApplyConfiguredSlots(
        InventoryModel inventory,
        bool isHotbar,
        TrapSlot[] configuredSlots,
        int slotCount)
    {
        if (configuredSlots == null)
        {
            return;
        }

        int count = Mathf.Min(configuredSlots.Length, slotCount);

        for (int i = 0; i < count; i++)
        {
            TrapSlot slot = configuredSlots[i];

            if (slot != null && !slot.IsEmpty)
            {
                inventory.SetSlot(isHotbar, i, slot.TrapPrefab, slot.Count);
            }
        }
    }

    private void ShowTutorialFinishMessage()
    {
        if (MessageManager.Instance == null)
        {
            BeginStep(TutorialStep.Complete);
            return;
        }

        _tutorialFinishSequence = CreateTutorialConversation(
            "TutorialFinish",
            _tutorialFinishMessages,
            "これでチュートリアルはおしまい。ここからは自由に進もう。");
        _tutorialFinishMessageActive = true;
        _hintView.Hide();
        MessageManager.Instance.Enqueue(_tutorialFinishSequence);
    }

    private void StopDecoyNoticeRoutine()
    {
        if (_decoyNoticeRoutine == null)
        {
            return;
        }

        StopCoroutine(_decoyNoticeRoutine);
        _decoyNoticeRoutine = null;
    }

    private void StopDropPromptRoutine()
    {
        if (_dropPromptRoutine == null)
        {
            return;
        }

        StopCoroutine(_dropPromptRoutine);
        _dropPromptRoutine = null;
    }

    private static void DestroyActiveDecoys()
    {
        DecoyController[] decoys = FindObjectsByType<DecoyController>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        foreach (DecoyController decoy in decoys)
        {
            DestroyIfPresent(decoy);
        }
    }

    private void ReleaseEnemySubscriptions()
    {
        if (_enemyPathDriver != null)
        {
            _enemyPathDriver.GoalReached -= HandleEnemyGoalReached;
        }

        if (_activeEnemy != null)
        {
            _activeEnemy.OnDied -= HandleGuideSlimeDiedDuringDecoy;
            _activeEnemy.OnDied -= HandleEnemyDied;
        }
    }

    private void SetPlayerControlsLocked(bool locked)
    {
        _controlsLocked = locked;

        if (_player != null)
        {
            if (locked)
            {
                _player.ForceIdle();
            }

            _player.enabled = !locked;
        }

        if (_trapPlacement != null)
        {
            _trapPlacement.SetInputEnabled(!locked);
        }

        if (_hud != null)
        {
            _hud.enabled = !locked;
        }

        if (_inventoryWindow != null)
        {
            _inventoryWindow.enabled = !locked;
        }
    }

    private void ClearInventory()
    {
        InventoryModel inventory = Inventory;

        for (int i = 0; i < inventory.HotbarSlotCount; i++)
        {
            inventory.SetSlot(true, i, null, 0);
        }

        for (int i = 0; i < inventory.InventorySlotCount; i++)
        {
            inventory.SetSlot(false, i, null, 0);
        }
    }

    private bool HasHotbarTrapCount(TrapInstance prefab, int requiredCount)
    {
        return CountTrapInSlots(Inventory.HotbarSlots, prefab) >= requiredCount;
    }

    private static int CountTrapInSlots(TrapSlot[] slots, TrapInstance prefab)
    {
        if (slots == null || prefab == null)
        {
            return 0;
        }

        int count = 0;

        foreach (TrapSlot slot in slots)
        {
            if (slot == null || slot.IsEmpty || slot.TrapPrefab != prefab)
            {
                continue;
            }

            count += slot.Count;
        }

        return count;
    }

    private void TeleportPlayer(Transform destination)
    {
        CharacterController characterController = _player.GetComponent<CharacterController>();

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        _player.transform.SetPositionAndRotation(destination.position, destination.rotation);

        if (characterController != null)
        {
            characterController.enabled = true;
        }

        _previousPlayerPosition = destination.position;
    }

    private static bool IsTrap(TrapInstance trap, TrapInstance prefab)
    {
        return trap != null && prefab != null && (trap == prefab || trap.SourcePrefab == prefab);
    }

    private static string Check(bool complete)
    {
        return complete ? "■" : "□";
    }

    private static bool WasExplanationAdvancePressed()
    {
        Mouse mouse = Mouse.current;

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        Keyboard keyboard = Keyboard.current;
        return keyboard != null
            && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
    }

    private bool IsBasicPhasePast(TrapBasicsPhase phase)
    {
        return (int)_basicPhase > (int)phase;
    }

    private static void DestroyIfPresent(Component component)
    {
        if (component != null)
        {
            Destroy(component.transform.root.gameObject);
        }
    }

    private static void DestroyIfPresent(GameObject gameObject)
    {
        if (gameObject != null)
        {
            Destroy(gameObject);
        }
    }

    private bool ValidateReferences()
    {
        bool valid = _player != null
            && _trapPlacement != null
            && _hud != null
            && _inventoryProvider != null
            && Inventory != null
            && _inventoryWindow != null
            && _decoySpawner != null
            && _hintView != null
            && _arrowPrefab != null
            && _bombPrefab != null
            && _enemyPrefab != null
            && _dropPickupPrefab != null
            && _movementPlayerStart != null
            && _guideSlimeSpawn != null
            && _basicPlacementZone != null
            && _singlePlacementZone != null
            && _comboPlacementZone != null
            && _comboFinishTrapPoint != null
            && _decoyEnemySpawnLeft != null
            && _decoyEnemySpawnRight != null
            && _singleEnemySpawn != null
            && _singleEnemyGoal != null
            && _comboEnemySpawn != null
            && _comboEnemyGoal != null;

        if (!valid)
        {
            Debug.LogError("TutorialController has missing scene references.", this);
        }

        return valid;
    }
}
