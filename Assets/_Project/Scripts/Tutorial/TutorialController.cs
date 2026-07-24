using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class TutorialController : MonoBehaviour
{
    private enum TrapBasicsPhase
    {
        SelectArrow,
        Rotate,
        Place,
        Recover,
        Strafe
    }

    [Header("Scene References")]
    [SerializeField] private PlayerMovement _player;
    [SerializeField] private TrapPlacementController _trapPlacement;
    [SerializeField] private HUDController _hud;
    [SerializeField] private InventoryModelProvider _inventoryProvider;
    [SerializeField] private UIWindowManager _uiWindowManager;
    [SerializeField] private InventoryWindow _inventoryWindow;
    [SerializeField] private TutorialHintView _hintView;
    [SerializeField] private GameObject _exitGate;
    [SerializeField] private EnemyController[] _postTutorialEnemies;

    [Header("Prefabs")]
    [SerializeField] private TrapInstance _arrowPrefab;
    [SerializeField] private TrapInstance _bombPrefab;
    [SerializeField] private EnemyController _enemyPrefab;
    [SerializeField] private TrapDropPickup _dropPickupPrefab;

    [Header("Player Starts")]
    [SerializeField] private Transform _movementPlayerStart;

    [Header("Placement")]
    [SerializeField] private TrapPlacementZone _basicPlacementZone;
    [SerializeField] private TrapPlacementZone _singlePlacementZone;
    [SerializeField] private TrapPlacementZone _comboPlacementZone;
    [SerializeField] private Transform _comboFinishTrapPoint;

    [Header("Enemy Paths")]
    [SerializeField] private Transform _singleEnemySpawn;
    [SerializeField] private Transform _singleEnemyGoal;
    [SerializeField] private Transform _comboEnemySpawn;
    [SerializeField] private Transform _comboEnemyGoal;
    [SerializeField] [Min(0.1f)] private float _enemyPathSpeed = 3f;

    [Header("Progress")]
    [SerializeField] [Min(0.1f)] private float _movementDistancePerDirection = 0.6f;
    [SerializeField] [Min(0.1f)] private float _strafeDistance = 1.2f;
    [SerializeField] [Min(0f)] private float _successDelay = 3f;
    [SerializeField] [Min(0f)] private float _dropExplanationMinimumSeconds = 1f;
    [SerializeField] [Min(0f)] private float _completionHintSeconds = 2.5f;

    private TutorialStep _currentStep;
    private TutorialStep? _pendingStep;
    private float _transitionRemaining;
    private string _transitionStatus = "完了";
    private Vector3 _previousPlayerPosition;
    private readonly float[] _movementProgress = new float[4];
    private TrapBasicsPhase _basicPhase;
    private int _requiredHotbarIndex;
    private float _strafeProgress;
    private TrapInstance _basicPlacedTrap;
    private TrapInstance _singlePlacedTrap;
    private TrapInstance _comboMoveTrap;
    private TrapInstance _comboFinishTrap;
    private EnemyController _activeEnemy;
    private TutorialEnemyPathDriver _enemyPathDriver;
    private TrapDropPickup _ownedDrop;
    private bool _attemptFailed;
    private bool _controlsLocked;
    private bool _initialPositionApplied;
    private bool _dropExplanationActive;
    private float _dropExplanationRemaining;
    private float _completionHintRemaining;
    private bool _completionHintVisible;
    private readonly HashSet<TrapInstance> _tutorialPlacedTraps = new();

    public TutorialStep CurrentStep => _currentStep;

    private InventoryModel Inventory => _inventoryProvider != null ? _inventoryProvider.Model : null;

    public void Configure(
        PlayerMovement player,
        TrapPlacementController trapPlacement,
        HUDController hud,
        InventoryModelProvider inventoryProvider,
        UIWindowManager uiWindowManager,
        InventoryWindow inventoryWindow,
        TutorialHintView hintView,
        TrapInstance arrowPrefab,
        TrapInstance bombPrefab,
        EnemyController enemyPrefab,
        TrapDropPickup dropPickupPrefab,
        Transform movementPlayerStart,
        TrapPlacementZone basicPlacementZone,
        TrapPlacementZone singlePlacementZone,
        TrapPlacementZone comboPlacementZone,
        Transform comboFinishTrapPoint,
        Transform singleEnemySpawn,
        Transform singleEnemyGoal,
        Transform comboEnemySpawn,
        Transform comboEnemyGoal,
        GameObject exitGate,
        EnemyController[] postTutorialEnemies)
    {
        _player = player;
        _trapPlacement = trapPlacement;
        _hud = hud;
        _inventoryProvider = inventoryProvider;
        _uiWindowManager = uiWindowManager;
        _inventoryWindow = inventoryWindow;
        _hintView = hintView;
        _arrowPrefab = arrowPrefab;
        _bombPrefab = bombPrefab;
        _enemyPrefab = enemyPrefab;
        _dropPickupPrefab = dropPickupPrefab;
        _movementPlayerStart = movementPlayerStart;
        _basicPlacementZone = basicPlacementZone;
        _singlePlacementZone = singlePlacementZone;
        _comboPlacementZone = comboPlacementZone;
        _comboFinishTrapPoint = comboFinishTrapPoint;
        _singleEnemySpawn = singleEnemySpawn;
        _singleEnemyGoal = singleEnemyGoal;
        _comboEnemySpawn = comboEnemySpawn;
        _comboEnemyGoal = comboEnemyGoal;
        _exitGate = exitGate;
        _postTutorialEnemies = postTutorialEnemies;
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
        _hud.OnCurrentSlotChanged += HandleHotbarChanged;
        _inventoryWindow.OpenChanged += HandleInventoryOpenChanged;
        Inventory.OnTrapAdded += HandleTrapAdded;
        _hintView.ResetRequested += ResetCurrentStep;

        BeginStep(TutorialStep.Movement);
    }

    private void OnDestroy()
    {
        if (_trapPlacement != null)
        {
            _trapPlacement.TrapPlaced -= HandleTrapPlaced;
            _trapPlacement.TrapRecovered -= HandleTrapRecovered;
            _trapPlacement.AdditionalPlacementValidator = null;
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
        }

        ReleaseEnemySubscriptions();
        SetPlayerControlsLocked(false);
    }

    private void Update()
    {
        if (_dropExplanationActive)
        {
            UpdateDropExplanation();
            _previousPlayerPosition = _player.transform.position;
            return;
        }

        if (_pendingStep.HasValue)
        {
            _transitionRemaining -= Time.unscaledDeltaTime;
            _hintView.SetStatus($"{_transitionStatus}  次へ: {Mathf.Max(0, Mathf.CeilToInt(_transitionRemaining))}");

            if (_transitionRemaining <= 0f)
            {
                TutorialStep nextStep = _pendingStep.Value;
                _pendingStep = null;
                BeginStep(nextStep);
            }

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
        _inventoryWindow.SetInventoryInteractionEnabled(true);
        _inventoryWindow.InputEnabled = (step == TutorialStep.Inventory || step == TutorialStep.Complete);

        switch (step)
        {
            case TutorialStep.Movement:
                BeginMovementStep();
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

    private void BeginMovementStep()
    {
        ClearInventory();

        if (!_initialPositionApplied)
        {
            TeleportPlayer(_movementPlayerStart);
            _initialPositionApplied = true;
        }

        System.Array.Clear(_movementProgress, 0, _movementProgress.Length);
        _previousPlayerPosition = _player.transform.position;
        _hintView.SetResetButtonVisible(true);
        ShowMovementHint();
    }

    private void UpdateMovementStep()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        Vector3 delta = _player.transform.position - _previousPlayerPosition;
        delta.y = 0f;

        if (keyboard.wKey.isPressed && delta.z > 0f) _movementProgress[0] += delta.z;
        if (keyboard.aKey.isPressed && delta.x < 0f) _movementProgress[1] -= delta.x;
        if (keyboard.sKey.isPressed && delta.z < 0f) _movementProgress[2] -= delta.z;
        if (keyboard.dKey.isPressed && delta.x > 0f) _movementProgress[3] += delta.x;

        ShowMovementHint();

        if (AllMovementDirectionsComplete())
        {
            CompleteStep(TutorialStep.TrapBasics);
        }
    }

    private void ShowMovementHint()
    {
        _hintView.Show(
            "1 / 5  移動",
            $"{Check(_movementProgress[0] >= _movementDistancePerDirection)} Wで前へ移動\n"
            + $"{Check(_movementProgress[1] >= _movementDistancePerDirection)} Aで左へ移動\n"
            + $"{Check(_movementProgress[2] >= _movementDistancePerDirection)} Sで後ろへ移動\n"
            + $"{Check(_movementProgress[3] >= _movementDistancePerDirection)} Dで右へ移動");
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

    private void BeginTrapBasicsStep()
    {
        ClearInventory();
        _basicPhase = TrapBasicsPhase.SelectArrow;
        _strafeProgress = 0f;
        _requiredHotbarIndex = (_hud.CurrentSlotIndex + 1) % Inventory.HotbarSlotCount;
        Inventory.SetSlot(true, _requiredHotbarIndex, _arrowPrefab, 1);
        _basicPlacementZone.SetAvailable(false);
        _trapPlacement.AdditionalPlacementValidator = ValidatePlacement;
        ShowTrapBasicsHint();
    }

    private void UpdateTrapBasicsStep()
    {
        Keyboard keyboard = Keyboard.current;

        if (_basicPhase == TrapBasicsPhase.Rotate
            && keyboard != null
            && keyboard.spaceKey.wasPressedThisFrame)
        {
            _basicPhase = TrapBasicsPhase.Place;
            _basicPlacementZone.SetAvailable(true);
            ShowTrapBasicsHint();
        }

        if (_basicPhase != TrapBasicsPhase.Strafe
            || keyboard == null
            || !keyboard.shiftKey.isPressed)
        {
            return;
        }

        Vector3 delta = _player.transform.position - _previousPlayerPosition;
        delta.y = 0f;
        _strafeProgress += delta.magnitude;
        ShowTrapBasicsHint();

        if (_strafeProgress >= _strafeDistance)
        {
            CompleteStep(TutorialStep.SingleAttack);
        }
    }

    private void ShowTrapBasicsHint()
    {
        string instruction = _basicPhase switch
        {
            TrapBasicsPhase.SelectArrow => $"ホットバーのArrowを選択しよう（スロット {_requiredHotbarIndex + 1}）",
            TrapBasicsPhase.Rotate => "スペースキーでArrowを回転させよう",
            TrapBasicsPhase.Place => "マーカー内へArrowを設置しよう",
            TrapBasicsPhase.Recover => "設置したArrowへ近づき、左クリック長押しで回収しよう",
            TrapBasicsPhase.Strafe => "Shiftで向きを固定したまま移動しよう",
            _ => string.Empty
        };

        _hintView.Show(
            "2 / 5  罠の基本",
            $"{Check(IsBasicPhasePast(TrapBasicsPhase.SelectArrow))} Arrowを選択\n"
            + $"{Check(IsBasicPhasePast(TrapBasicsPhase.Rotate))} 罠を回転\n"
            + $"{Check(IsBasicPhasePast(TrapBasicsPhase.Place))} 罠を設置\n"
            + $"{Check(IsBasicPhasePast(TrapBasicsPhase.Recover))} 罠を回収\n"
            + $"{Check(_strafeProgress >= _strafeDistance)} カニ歩きで移動",
            instruction);
    }

    private void BeginSingleAttackStep()
    {
        ClearInventory();
        Inventory.SetSlot(true, _hud.CurrentSlotIndex, _bombPrefab, 1);
        _singlePlacementZone.SetAvailable(true);
        _trapPlacement.AdditionalPlacementValidator = ValidatePlacement;
        SpawnTutorialEnemy(_singleEnemySpawn, _singleEnemyGoal, 100);
        _hintView.Show("3 / 5  単発攻撃", "マーカー内へBombを設置し、敵を倒そう");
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
        SpawnTutorialEnemy(_comboEnemySpawn, _comboEnemyGoal, 130);
        _hintView.Show("4 / 5  トラップコンボ", "Rで向きを合わせてArrowを設置し、敵をBombへ飛ばそう");
    }

    private void BeginInventoryStep()
    {
        ClearInventory();
        Inventory.SetSlot(true, 0, _arrowPrefab, 3);
        Inventory.SetSlot(true, 1, _bombPrefab, 2);
        Inventory.SetSlot(false, 0, _arrowPrefab, 5);
        Inventory.SetSlot(false, 1, _bombPrefab, 3);
        _trapPlacement.SetInputEnabled(false);
        _hintView.Show("5 / 5  インベントリ", "Eキーでインベントリを開こう");
    }

    private void BeginCompleteStep()
    {
        if (_exitGate != null)
        {
            Destroy(_exitGate);
            _exitGate = null;
        }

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
        _hintView.Show("チュートリアル終了", "基本操作は以上です。", "本編へ進もう");
        _completionHintRemaining = _completionHintSeconds;
        _completionHintVisible = true;
    }

    private void HandleHotbarChanged(int index)
    {
        if (_currentStep != TutorialStep.TrapBasics
            || _basicPhase != TrapBasicsPhase.SelectArrow
            || index != _requiredHotbarIndex)
        {
            return;
        }

        _basicPhase = TrapBasicsPhase.Rotate;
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
            case TutorialStep.TrapBasics when _basicPhase == TrapBasicsPhase.Place && IsTrap(placedTrap, _arrowPrefab):
                _basicPlacedTrap = placedTrap;
                _basicPlacementZone.SetAvailable(false);
                _basicPhase = TrapBasicsPhase.Recover;
                ShowTrapBasicsHint();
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
            || _basicPhase != TrapBasicsPhase.Recover
            || recoveredTrap != _basicPlacedTrap)
        {
            return;
        }

        _basicPlacedTrap = null;
        _tutorialPlacedTraps.Remove(recoveredTrap);
        _basicPhase = TrapBasicsPhase.Strafe;
        _previousPlayerPosition = _player.transform.position;
        ShowTrapBasicsHint();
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
            "3 / 5  敵を撃破",
            "■ 敵を倒した\n■ Arrowがドロップした\n□ Arrowを回収する",
            "クリック / Enter で回収へ");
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
            "3 / 5  単発攻撃",
            "敵が落としたArrowへ近づいて回収しよう",
            "Arrowを拾おう");
    }

    private void HandleTrapAdded(TrapInstance trap, int amount)
    {
        if (_currentStep == TutorialStep.SingleAttack && IsTrap(trap, _arrowPrefab))
        {
            _ownedDrop = null;
            _hintView.Show(
                "3 / 5  単発攻撃",
                "■ 敵を倒した\n■ Arrowがドロップした\n■ Arrowを回収した");
            CompleteStep(TutorialStep.ComboAttack, "Arrow GET!");
        }
    }

    private void HandleEnemyGoalReached()
    {
        FailAttempt("敵が罠を通過しました。「やり直す」で再挑戦できます");
    }

    private void HandleInventoryOpenChanged()
    {
        if (_currentStep == TutorialStep.Inventory && _inventoryWindow.IsOpen)
        {
            _inventoryWindow.InputEnabled = false;
            _inventoryWindow.SetInventoryInteractionEnabled(false);
            CompleteStep(TutorialStep.Complete);
        }
    }

    private void CompleteStep(TutorialStep nextStep, string status = "完了")
    {
        if (_pendingStep.HasValue)
        {
            return;
        }

        SetPlayerControlsLocked(false);
        _hintView.SetStatus(status);
        _transitionStatus = status;
        _pendingStep = nextStep;
        _transitionRemaining = _successDelay;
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
        BeginStep(_currentStep);
    }

    private bool ValidatePlacement(Vector3 position, Quaternion rotation, TrapInstance trap)
    {
        TrapPlacementZone zone = _currentStep switch
        {
            TutorialStep.TrapBasics => _basicPlacementZone,
            TutorialStep.SingleAttack => _singlePlacementZone,
            TutorialStep.ComboAttack => _comboPlacementZone,
            _ => null
        };

        return !_attemptFailed && zone != null && zone.Allows(position, rotation, trap);
    }

    private void CleanupStepObjects()
    {
        _dropExplanationActive = false;
        _trapPlacement.AdditionalPlacementValidator = null;
        _basicPlacementZone.SetAvailable(false);
        _singlePlacementZone.SetAvailable(false);
        _comboPlacementZone.SetAvailable(false);
        ReleaseEnemySubscriptions();

        foreach (TrapInstance placedTrap in _tutorialPlacedTraps)
        {
            DestroyIfPresent(placedTrap);
        }

        _tutorialPlacedTraps.Clear();
        DestroyTrapsRemainingInTutorialArea();
        DestroyIfPresent(_activeEnemy);
        DestroyIfPresent(_basicPlacedTrap);
        DestroyIfPresent(_singlePlacedTrap);
        DestroyIfPresent(_comboMoveTrap);
        DestroyIfPresent(_comboFinishTrap);
        DestroyIfPresent(_ownedDrop);
        _activeEnemy = null;
        _enemyPathDriver = null;
        _basicPlacedTrap = null;
        _singlePlacedTrap = null;
        _comboMoveTrap = null;
        _comboFinishTrap = null;
        _ownedDrop = null;

        if (_inventoryWindow.IsOpen)
        {
            _uiWindowManager.CloseWindow(_inventoryWindow);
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
            _activeEnemy.OnDied -= HandleEnemyDied;
        }
    }

    private void SetPlayerControlsLocked(bool locked)
    {
        _controlsLocked = locked;

        if (_player != null)
        {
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

    private void DestroyTrapsRemainingInTutorialArea()
    {
        TrapInstance[] traps = FindObjectsByType<TrapInstance>(FindObjectsSortMode.None);

        foreach (TrapInstance trap in traps)
        {
            Vector3 position = trap.transform.position;

            if (position.x >= -20f && position.x <= 20f
                && position.z >= 20f && position.z <= 60f)
            {
                Destroy(trap.transform.root.gameObject);
            }
        }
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

    private bool ValidateReferences()
    {
        bool valid = _player != null
            && _trapPlacement != null
            && _hud != null
            && _inventoryProvider != null
            && Inventory != null
            && _inventoryWindow != null
            && _hintView != null
            && _arrowPrefab != null
            && _bombPrefab != null
            && _enemyPrefab != null
            && _dropPickupPrefab != null
            && _movementPlayerStart != null
            && _basicPlacementZone != null
            && _singlePlacementZone != null
            && _comboPlacementZone != null
            && _comboFinishTrapPoint != null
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
