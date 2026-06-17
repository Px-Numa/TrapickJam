using UnityEngine;
using UnityEngine.InputSystem;

public class TrapPlacementController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private TrapInstance _selectedTrap;
    [SerializeField] private Transform _previewParent;

    [Header("Preview Materials")]
    [SerializeField] private Material _validPreviewMaterial;
    [SerializeField] private Material _invalidPreviewMaterial;

    [Header("Placement")]
    [SerializeField] private float _placementDistance = 1.5f;
    [SerializeField] private float _groundCheckStartHeight = 5.0f;
    [SerializeField] private float _groundCheckDistance = 10.0f;
    [SerializeField] private string _placedTrapLayerName = "Trap";

    [Header("Pickup")]
    [SerializeField] private float _pickupDuration = 1.2f;
    [SerializeField] private float _pickupDetectionDistance = 1.3f;
    [SerializeField] private Vector3 _pickupDetectionHalfExtents = new Vector3(0.7f, 0.7f, 0.7f);
    [SerializeField] private Material _pickupTargetMaterial;

    [Header("Layer Masks")]
    [SerializeField] private LayerMask _groundLayerMask;
    [SerializeField] private LayerMask _blockingLayerMask;
    [SerializeField] private LayerMask _trapLayerMask;

    [Header("Input")]
    [SerializeField] private bool _inputEnabled = true;

    [SerializeField] private InventoryModelProvider _inventoryModelProvider;

    private InventoryModel Model => _inventoryModelProvider != null
        ? _inventoryModelProvider.Model
        : null;
    private GameObject _currentPreviewObject;
    private Transform _previewTransform;
    private Renderer[] _previewRenderers;
    private TrapInstance _currentPreviewTrap;

    private bool _canPlace;
    private bool _hasPlacementPosition;
    private Vector3 _placementPosition;
    private Quaternion _placementRotation = Quaternion.identity;
    private float _rotationOffsetDeg = 0f;

    private TrapInstance _currentPickupTarget;
    private TrapInstance _activePickupTarget;
    private float _pickupTimer;
    private bool _isPickingUp;

    private readonly Collider[] _placementOverlapResults = new Collider[32];
    private readonly Collider[] _pickupOverlapResults = new Collider[32];
    private Material _currentPreviewMaterial;
    private int _selectedHotbarIndex = -1;


    private void Start()
    {
        if (_playerMovement == null)
        {
            _playerMovement = Object.FindFirstObjectByType<PlayerMovement>();
            if (_playerMovement == null)
            {
                Debug.LogWarning($"{nameof(TrapPlacementController)}: PlayerMovement が見つかりませんでした。");
            }
        }
    }

    private Vector3 CurrentHalfExtents
    {
        get
        {
            if (_selectedTrap == null)
            {
                return new Vector3(0.5f, 0.15f, 0.5f);
            }

            return _selectedTrap.HalfExtents;
        }
    }

    private void Update()
    {
        // 会話可能なNPCの近くでは、左クリックを会話入力として扱いたいので罠プレビューも消す。
        // 強制会話・ヒントのTrigger範囲は対象外。
        if (!_inputEnabled || GameplayLock.IsLocked || MessageClickTarget.IsPlayerNearAnyTarget(_playerMovement))
        {
            SetPreviewActive(false);
            _hasPlacementPosition = false;
            ClearPickupTarget();
            CancelPickup();
            return;
        }

        UpdatePreviewObject();

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && _previewTransform != null)
        {
            _rotationOffsetDeg = (_rotationOffsetDeg + 90f) % 360f;
        }

        UpdatePlacementPreview();
        UpdatePickupTarget();

        Mouse mouse = Mouse.current;

        if (mouse == null)
        {
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (_currentPickupTarget != null)
            {
                StartPickup(_currentPickupTarget);
            }
            else
            {
                TryPlaceTrap();
            }
        }

        if (_isPickingUp && mouse.leftButton.isPressed)
        {
            if (_currentPickupTarget != _activePickupTarget)
            {
                CancelPickup();
            }
            else
            {
                UpdatePickup();
            }
        }

        if (_isPickingUp && mouse.leftButton.wasReleasedThisFrame)
        {
            CancelPickup();
        }
    }

    private void ClearPickupTarget()
    {
        if (_currentPickupTarget != null)
        {
            _currentPickupTarget.SetPickupHighlighted(false, null);
        }

        _currentPickupTarget = null;
    }

    private void UpdatePreviewObject()
    {
        if (_selectedTrap == _currentPreviewTrap)
        {
            return;
        }

        if (_currentPreviewObject != null)
        {
            Destroy(_currentPreviewObject);
        }

        _currentPreviewTrap = _selectedTrap;

        if (_selectedTrap == null || _selectedTrap.PreviewPrefab == null)
        {
            _currentPreviewObject = null;
            _previewTransform = null;
            _previewRenderers = null;
            return;
        }

        Transform parent = _previewParent != null ? _previewParent : transform;

        _currentPreviewObject = Instantiate(
            _selectedTrap.PreviewPrefab,
            parent
        );

        _currentPreviewObject.name = "TrapPlacementPreview";

        _previewTransform = _currentPreviewObject.transform;
        _previewRenderers = _currentPreviewObject.GetComponentsInChildren<Renderer>();
        _currentPreviewMaterial = null;

        SetPreviewActive(false);
    }

    private void UpdatePlacementPreview()
    {
        if (_playerMovement == null || _previewTransform == null || _selectedTrap == null)
        {
            _canPlace = false;
            _hasPlacementPosition = false;
            SetPreviewActive(false);
            return;
        }

        Vector3 direction = GetPlayerForwardDirection();

        Vector3 candidatePosition = _playerMovement.transform.position + direction * _placementDistance;

        if (!TryFindGroundPoint(candidatePosition, out Vector3 groundPoint))
        {
            _canPlace = false;
            _hasPlacementPosition = false;
            SetPreviewActive(false);
            return;
        }

        Vector3 halfExtents = CurrentHalfExtents;

        _placementPosition = groundPoint + Vector3.up * halfExtents.y;
        _placementRotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, _rotationOffsetDeg, 0f);
        _hasPlacementPosition = true;

        _canPlace = IsPlacementAreaFree(_placementPosition, _placementRotation, halfExtents);

        SetPreviewActive(true);
        UpdatePreviewTransform(halfExtents);
        UpdatePreviewMaterial();
    }

    private void UpdatePickupTarget()
    {
        TrapInstance newTarget = FindPickupTarget();

        if (_currentPickupTarget == newTarget)
        {
            if (_currentPickupTarget != null)
            {
                SetPreviewActive(false);
            }

            return;
        }

        if (_currentPickupTarget != null)
        {
            _currentPickupTarget.SetPickupHighlighted(false, null);
        }

        _currentPickupTarget = newTarget;

        if (_currentPickupTarget != null)
        {
            _currentPickupTarget.SetPickupHighlighted(true, _pickupTargetMaterial);
            SetPreviewActive(false);
        }
    }

    private TrapInstance FindPickupTarget()
    {
        if (_playerMovement == null)
        {
            return null;
        }

        Vector3 direction = GetPlayerForwardDirection();

        Vector3 detectionCenter =
            _playerMovement.transform.position
            + direction * _pickupDetectionDistance
            + Vector3.up * _pickupDetectionHalfExtents.y;

        Quaternion detectionRotation = Quaternion.LookRotation(direction, Vector3.up);

        int hitCount = Physics.OverlapBoxNonAlloc(
            detectionCenter,
            _pickupDetectionHalfExtents,
            _pickupOverlapResults,
            detectionRotation,
            _trapLayerMask,
            QueryTriggerInteraction.Collide
        );

        TrapInstance nearestTrap = null;
        float nearestDistanceSqr = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _pickupOverlapResults[i];

            if (hit == null)
            {
                continue;
            }

            TrapInstance trapInstance = hit.GetComponentInParent<TrapInstance>();

            if (trapInstance == null)
            {
                continue;
            }

            if (_previewTransform != null && trapInstance.transform.IsChildOf(_previewTransform))
            {
                // 実装意図:
                // 設置プレビューは見た目と設置可否表示のためだけに存在する。
                // 回収対象として扱うと、左クリックが配置ではなく回収処理へ分岐してしまうため除外する。
                continue;
            }

            float distanceSqr = (trapInstance.transform.position - detectionCenter).sqrMagnitude;

            if (distanceSqr < nearestDistanceSqr)
            {
                nearestDistanceSqr = distanceSqr;
                nearestTrap = trapInstance;
            }
        }

        return nearestTrap;
    }

    private bool TryFindGroundPoint(Vector3 candidatePosition, out Vector3 groundPoint)
    {
        Vector3 rayOrigin = candidatePosition + Vector3.up * _groundCheckStartHeight;
        Ray ray = new Ray(rayOrigin, Vector3.down);

        if (Physics.Raycast(ray, out RaycastHit hit, _groundCheckDistance, _groundLayerMask, QueryTriggerInteraction.Ignore))
        {
            groundPoint = hit.point;
            return true;
        }

        groundPoint = Vector3.zero;
        return false;
    }

    private bool IsPlacementAreaFree(Vector3 center, Quaternion rotation, Vector3 halfExtents)
    {
        int hitCount = Physics.OverlapBoxNonAlloc(
            center,
            halfExtents,
            _placementOverlapResults,
            rotation,
            _blockingLayerMask,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _placementOverlapResults[i];

            if (hit == null)
            {
                continue;
            }

            if (_previewTransform != null && hit.transform.IsChildOf(_previewTransform))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private void UpdatePreviewTransform(Vector3 halfExtents)
    {
        _previewTransform.position = _placementPosition;
        _previewTransform.rotation = _placementRotation;
        _previewTransform.localScale = halfExtents * 2.0f;
    }

    private void UpdatePreviewMaterial()
    {
        if (_previewRenderers == null)
        {
            return;
        }

        Material nextMaterial = _canPlace
            ? _validPreviewMaterial
            : _invalidPreviewMaterial;

        if (_currentPreviewMaterial == nextMaterial)
        {
            return;
        }

        _currentPreviewMaterial = nextMaterial;

        foreach (Renderer previewRenderer in _previewRenderers)
        {
            if (previewRenderer == null)
            {
                continue;
            }

            previewRenderer.sharedMaterial = nextMaterial;
        }
    }

    private void SetPreviewActive(bool active)
    {
        if (_currentPreviewObject == null)
        {
            return;
        }

        if (_currentPreviewObject.activeSelf != active)
        {
            _currentPreviewObject.SetActive(active);
        }
    }

    private void TryPlaceTrap()
    {
        if (!_canPlace)
        {
            return;
        }

        if (_selectedTrap == null)
        {
            Debug.LogWarning("[TrapPlacementController] 選択中の罠が設定されていません。", this);
            return;
        }

        TrapInstance trapPrefab = _selectedTrap;

        InventoryModel model = Model;

        if (model == null)
        {
            Debug.LogWarning("[TrapPlacementController] InventoryModelProviderまたはInventoryModelが未設定です。", this);
            return;
        }

        if (!model.TryConsumeHotbarItem(_selectedHotbarIndex))
        {
            Debug.LogWarning($"[TrapPlacementController] ホットバースロット {_selectedHotbarIndex} の所持数が不足しています。", this);
            return;
        }

        // 在庫消費時のOnSlotChangedによって_selectedTrapがnullに更新される可能性がある。
        // そのため、消費前に退避したtrapPrefabを使って生成し、最後の1個でも正しく配置できるようにする。
        GameObject trapObject = Instantiate(
            trapPrefab.transform.root.gameObject,
            _placementPosition,
            _placementRotation
        );

        TrapInstance placedTrap = trapObject.GetComponentInChildren<TrapInstance>();

        if (placedTrap != null)
        {
            // Scene上の配置済み罠へ元Prefab参照を記録し、
            // 回収時にScene実体ではなくPrefab種別として在庫へ戻せるようにする。
            placedTrap.InitializeSourcePrefab(trapPrefab);
        }

        int trapLayer = LayerMask.NameToLayer(_placedTrapLayerName);

        if (trapLayer >= 0)
        {
            SetLayerRecursively(trapObject, trapLayer);
        }

        _rotationOffsetDeg = 0f;
    }

    private void StartPickup(TrapInstance pickupTarget)
    {
        _activePickupTarget = pickupTarget;
        _pickupTimer = 0.0f;
        _isPickingUp = true;

        SetPreviewActive(false);
    }

    private void UpdatePickup()
    {
        if (_activePickupTarget == null)
        {
            CancelPickup();
            return;
        }

        _pickupTimer += Time.deltaTime;

        if (_pickupTimer >= _pickupDuration)
        {
            CompletePickup();
        }
    }

    private void CompletePickup()
    {
        TrapInstance collectedTarget = _activePickupTarget;

        _activePickupTarget = null;
        _currentPickupTarget = null;
        _pickupTimer = 0.0f;
        _isPickingUp = false;

        if (collectedTarget == null)
        {
            return;
        }

        TrapInstance inventoryPrefab = collectedTarget.GetInventoryPrefab();

        if (inventoryPrefab == null)
        {
            return;
        }

        // 回収したScene実体をそのまま在庫に入れず、
        // 元になったPrefab参照としてInventoryModelへ戻す。
        // これにより、次回配置時もPrefabから正しくInstantiateできる。
        InventoryModel model = Model;

        if (model != null && model.TryAddTrap(inventoryPrefab))
        {
            collectedTarget.Collect();
        }
    }

    private void CancelPickup()
    {
        _activePickupTarget = null;
        _pickupTimer = 0.0f;
        _isPickingUp = false;
    }

    private void SetLayerRecursively(GameObject target, int layer)
    {
        target.layer = layer;

        foreach (Transform child in target.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    public void SetSelectedTrap(TrapInstance trap)
    {
        _selectedTrap = trap;
        UpdatePreviewObject();
    }

    public void SetInputEnabled(bool enabled)
    {
        _inputEnabled = enabled;

        if (!_inputEnabled)
        {
            SetPreviewActive(false);
            _hasPlacementPosition = false;
            ClearPickupTarget();
            CancelPickup();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || !_hasPlacementPosition)
        {
            return;
        }

        Gizmos.color = _canPlace ? Color.cyan : Color.red;

        Matrix4x4 oldMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(_placementPosition, _placementRotation, Vector3.one);

        Gizmos.DrawWireCube(Vector3.zero, CurrentHalfExtents * 2.0f);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(Vector3.zero, _pickupDetectionHalfExtents * 2.0f);

        Gizmos.matrix = oldMatrix;
    }

    private Vector3 GetPlayerForwardDirection()
    {
        if (_playerMovement == null)
        {
            return Vector3.forward;
        }

        Vector3 direction = _playerMovement.LastMoveDirection;
        direction.y = 0.0f;

        if (direction.sqrMagnitude <= 0.001f)
        {
            return Vector3.forward;
        }

        return direction.normalized;
    }

    public void SetSelectedHotbarSlot(int index)
    {
        // 配置時にどのホットバースロットから所持数を消費するかを保持する。
        // 選択中の罠Prefab自体はTrapHotbarBridgeからSetSelectedTrapで同期される。
        _selectedHotbarIndex = index;
    }
}
