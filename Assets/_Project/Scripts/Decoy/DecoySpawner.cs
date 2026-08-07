using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using System;

/// <summary>
/// プレイヤーに付与し、Qキーでプレイヤーの目の前にデコイ（おとり人形）を生成する。
/// デコイは同時に1体のみ。設置時に再配置クールダウンが始まり、完了後は生存中でも置き換えられる。
///
/// 生成位置の決定（前方向＋接地レイキャスト）は TrapPlacementController の設置位置決定と同じ流儀。
/// 前方向は PlayerMovement.LastMoveDirection（設置方向と共通）を使う。
/// </summary>
public class DecoySpawner : MonoBehaviour
{
    public enum AvailabilityState
    {
        Ready,
        Cooldown
    }

    public event Action<DecoyController> DecoySpawned;
    public event Action<AvailabilityState> AvailabilityChanged;
    public Func<Vector3, bool> AdditionalSpawnValidator { get; set; }
    public Func<Vector3> SpawnPositionOverride { get; set; }

    [Header("References")]
    // プレイヤーの移動コンポーネント。前方向（LastMoveDirection）と基準位置の取得に使う。
    [SerializeField] private PlayerMovement _playerMovement;
    // 生成するデコイ Prefab（ルートに DecoyController を持つもの）。
    [SerializeField] private DecoyController _decoyPrefab;

    [Header("Spawn")]
    // プレイヤーの前方どれだけ離れた位置に生成するか。
    [SerializeField] private float _spawnDistance = 1.5f;
    // 設置してから再配置できるまでのクールダウン（秒）。デコイの消滅時刻には依存しない。
    [FormerlySerializedAs("_cooldown")]
    [SerializeField, Min(0f), Tooltip("デコイを設置してから、次に再配置できるまでの秒数")]
    private float _repositionCooldown = 1.0f;

    [Header("Ground Check")]
    // 接地判定レイの開始高さ（生成候補位置の真上この高さからレイを下ろす）。
    [SerializeField] private float _groundCheckStartHeight = 5.0f;
    // 接地判定レイの最大距離。
    [SerializeField] private float _groundCheckDistance = 10.0f;
    // 地面と見なすレイヤー。TrapPlacementController の _groundLayerMask と同じものを設定する。
    [SerializeField] private LayerMask _groundLayerMask;

    [Header("Input")]
    // デコイ生成の起動キー。
    [SerializeField] private Key _spawnKey = Key.Q;

    // 現在生存しているデコイ。再配置時はこのデコイを無効化・破棄して新しい1体へ置き換える。
    private DecoyController _activeDecoy;
    // 次に生成可能になる時刻（Time.time 基準）。クールダウン管理に使う。
    private float _nextSpawnTime;
    private AvailabilityState _lastAvailability;
    private bool _hasAvailabilityState;

    public AvailabilityState CurrentAvailability
    {
        get
        {
            return Time.time < _nextSpawnTime
                ? AvailabilityState.Cooldown
                : AvailabilityState.Ready;
        }
    }

    public bool IsReady => CurrentAvailability == AvailabilityState.Ready;
    public float CooldownRemaining => Mathf.Max(0f, _nextSpawnTime - Time.time);
    public DecoyController DecoyPrefab => _decoyPrefab;

    private void Start()
    {
        if (_playerMovement == null)
        {
            // 同じオブジェクト階層から探す。見つからなければ警告（前方向が取れず原点方向になる）。
            _playerMovement = GetComponentInParent<PlayerMovement>();

            if (_playerMovement == null)
            {
                _playerMovement = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
            }

            if (_playerMovement == null)
            {
                Debug.LogWarning($"{nameof(DecoySpawner)}: PlayerMovement が見つかりませんでした。", this);
            }
        }

        if (_decoyPrefab == null)
        {
            Debug.LogWarning($"{nameof(DecoySpawner)}: デコイPrefabが未設定です。Qキーを押してもデコイは生成されません。", this);
        }

        NotifyAvailabilityIfChanged();
    }

    private void Update()
    {
        NotifyAvailabilityIfChanged();

        // 会話中などゲームプレイがロックされている間は入力を受け付けない。
        if (GameplayLock.IsLocked)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        if (keyboard[_spawnKey].wasPressedThisFrame)
        {
            TrySpawnDecoy();
        }
    }

    // 生成条件（Prefab設定・クールダウン・接地）を満たす場合のみデコイを生成する。
    private void TrySpawnDecoy()
    {
        if (_decoyPrefab == null || _playerMovement == null)
        {
            return;
        }

        // クールダウン中は生成しない。
        if (Time.time < _nextSpawnTime)
        {
            return;
        }

        Vector3 forward = GetForwardDirection();
        Vector3 candidatePosition = SpawnPositionOverride != null
            ? SpawnPositionOverride.Invoke()
            : _playerMovement.transform.position + forward * _spawnDistance;

        // 候補位置の真上から地面へレイを下ろし、接地点に生成する。地面が無ければ生成しない。
        if (!TryFindGroundPoint(candidatePosition, out Vector3 groundPoint))
        {
            return;
        }

        if (AdditionalSpawnValidator != null && !AdditionalSpawnValidator(groundPoint))
        {
            return;
        }

        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);

        DecoyController previousDecoy = _activeDecoy;
        if (previousDecoy != null)
        {
            previousDecoy.OnDied -= HandleDecoyDied;
            // Destroy はフレーム終端まで遅延するため、先に無効化して検知レジストリから即時除外する。
            previousDecoy.gameObject.SetActive(false);
        }

        DecoyController newDecoy = Instantiate(_decoyPrefab, groundPoint, rotation);

        // 接地補正: Prefabのピボットが中心にあると下半分が地面に埋まるため、
        // コライダーの下端が接地点に一致するよう持ち上げる（Prefabのサイズに依存しない）。
        SnapToGround(newDecoy, groundPoint.y);

        if (previousDecoy != null)
        {
            Destroy(previousDecoy.gameObject);
        }

        _activeDecoy = newDecoy;

        // 再配置クールダウンはデコイの生存時間と独立し、設置成功時に開始する。
        _activeDecoy.OnDied += HandleDecoyDied;
        _nextSpawnTime = Time.time + _repositionCooldown;
        DecoySpawned?.Invoke(_activeDecoy);
        NotifyAvailabilityIfChanged();
    }

    public void RestoreCheckpointDecoy(
        Vector3 position,
        Quaternion rotation,
        float remainingLifetime,
        float cooldownRemaining)
    {
        RemoveActiveDecoyImmediately();

        if (_decoyPrefab == null)
        {
            return;
        }

        _activeDecoy = Instantiate(_decoyPrefab, position, rotation);
        _activeDecoy.RestoreCheckpointLifetime(remainingLifetime);
        _activeDecoy.OnDied += HandleDecoyDied;
        _nextSpawnTime = Time.time + Mathf.Max(0f, cooldownRemaining);
        NotifyAvailabilityIfChanged();
    }

    public void RestoreCheckpointWithoutDecoy(float cooldownRemaining)
    {
        RemoveActiveDecoyImmediately();
        _nextSpawnTime = Time.time + Mathf.Max(0f, cooldownRemaining);
        NotifyAvailabilityIfChanged();
    }

    private void RemoveActiveDecoyImmediately()
    {
        if (_activeDecoy != null)
        {
            _activeDecoy.OnDied -= HandleDecoyDied;
            _activeDecoy.gameObject.SetActive(false);
            Destroy(_activeDecoy.gameObject);
            _activeDecoy = null;
        }

        foreach (DecoyController decoy in
                 UnityEngine.Object.FindObjectsByType<DecoyController>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (decoy != null)
            {
                decoy.gameObject.SetActive(false);
                Destroy(decoy.gameObject);
            }
        }
    }

    // 生成したデコイを、コライダーの下端が接地点の高さ（groundY）に乗るよう持ち上げる。
    // コライダーの実寸（bounds）から補正量を算出するため、Prefabの大きさやピボット位置に依存しない。
    private static void SnapToGround(DecoyController decoy, float groundY)
    {
        if (decoy == null)
        {
            return;
        }

        Collider decoyCollider = decoy.GetComponentInChildren<Collider>();

        if (decoyCollider == null)
        {
            return;
        }

        // bounds はワールド空間。下端（min.y）を groundY に合わせるために必要な上方向の移動量。
        float lift = groundY - decoyCollider.bounds.min.y;
        Vector3 liftedPosition = decoy.transform.position + Vector3.up * lift;
        decoy.transform.position = liftedPosition;

        // 非kinematic Rigidbody は transform.position だけ動かすと物理ボディ（rb.position）と
        // 同期がズレる（Physics.autoSyncTransforms が既定で false のため）。
        // そのズレが Interpolate（描画が rb.position 基準で transform を上書き）と
        // FreezePositionY（埋没した Y をロック）と重なり、生成時にデコイが地面へ埋まり
        // 押し出しも効かなくなることがある。物理ボディ側も同じ位置へテレポートして同期させる
        // （rb.position への代入は補間履歴もリセットするため、生成直後の位置飛びも防ぐ）。
        Rigidbody decoyRigidbody = decoy.GetComponent<Rigidbody>();
        if (decoyRigidbody != null)
        {
            decoyRigidbody.position = liftedPosition;
        }
    }

    // デコイ消滅時のコールバック。クールダウンには干渉せず、参照だけを解放する。
    private void HandleDecoyDied()
    {
        if (_activeDecoy != null)
        {
            _activeDecoy.OnDied -= HandleDecoyDied;
            _activeDecoy = null;
        }

        NotifyAvailabilityIfChanged();
    }

    private void NotifyAvailabilityIfChanged()
    {
        AvailabilityState availability = CurrentAvailability;
        if (_hasAvailabilityState && availability == _lastAvailability)
        {
            return;
        }

        _hasAvailabilityState = true;
        _lastAvailability = availability;
        AvailabilityChanged?.Invoke(availability);
    }

    // プレイヤーの前方向（水平）を返す。TrapPlacementController.GetPlayerForwardDirection と同ロジック。
    private Vector3 GetForwardDirection()
    {
        if (_playerMovement == null)
        {
            return Vector3.forward;
        }

        Vector3 direction = _playerMovement.LastMoveDirection;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
        {
            return Vector3.forward;
        }

        return direction.normalized;
    }

    // 候補位置の真上からレイを下ろし、地面との交点を返す。TrapPlacementController.TryFindGroundPoint と同パターン。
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

    private void OnDestroy()
    {
        AdditionalSpawnValidator = null;
        SpawnPositionOverride = null;

        // 購読の解除漏れを防ぐ。
        if (_activeDecoy != null)
        {
            _activeDecoy.OnDied -= HandleDecoyDied;
        }
    }
}
