using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class TrapPlacementController : MonoBehaviour
{
    private const float MaxPlacementHeightAbovePlayer = 0.3f;
    private const string EnemyLayerName = "Enemy";
    private const string ObstacleLayerName = "Obstacle";

    public event Action<TrapInstance> TrapPlaced;
    public event Action<TrapInstance> TrapRecovered;

    public Func<Vector3, Quaternion, TrapInstance, bool> AdditionalPlacementValidator { get; set; }
    public bool HasRecoverableTrapTarget => _currentPickupTarget != null;
    public bool HasSelectedTrap => _selectedTrap != null;

    /// <summary>
    /// 設置プレビューの現在のワールドY軸角（度）。
    /// 入力手段（マウスフリック／スペース／R／右クリック）に依らず、
    /// 「プレイヤーが罠の向きを変えたか」を外部から判定するために公開する。
    /// チュートリアルの回転ステップの進行判定で使用。
    /// </summary>
    public float PlacementYawDeg => _placementYawDeg;

    [Header("References")]
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private TrapInstance _selectedTrap;
    [SerializeField] private Transform _previewParent;

    [Header("Preview")]
    // ゴーストプレビュー用のテンプレートマテリアル（M_TrapGhostPreview を設定）。
    // 全トラップのプレビューは、このマテリアルの複製に元のテクスチャ・色をコピーして表示される。
    // アセット参照として保持されるため、ゴーストシェーダーは確実にビルドに含まれる。
    [Tooltip("ゴーストプレビュー用テンプレート（M_TrapGhostPreviewを設定）。未設定だとプレビューが表示されない。")]
    [SerializeField] private Material _ghostTemplateMaterial;
    // ゴーストの見た目設定（不透明度・Tint・リム/全体発光）。
    // 演出パラメータを増やす際は GhostPreviewSettings 側にフィールドを追加するだけで済む。
    [SerializeField] private GhostPreviewSettings _ghostSettings;

    [Header("Trap Arming")]
    // 設置ディレイ（実体化までの待ち時間）で使う共有設定。
    // 実体化までの秒数はトラップ種別ごとに変えるため、各 Prefab の TrapArmingState 側に持たせている。
    // 半透明の見た目は上記のゴースト設定をそのまま流用し、設置プレビューと同じ表示にする。
    [SerializeField] private TrapArmingSettings _armingSettings = new TrapArmingSettings();

    [Header("Launch Prediction")]
    // 吹っ飛び予告線（シェブロン）に使う URP デカールマテリアル（M_KnockbackPrediction）。
    // 未設定の場合は予告線を表示しない。
    [Tooltip("吹っ飛び予告線用のデカールマテリアル（M_KnockbackPrediction）。未設定だと予告線が出ない。")]
    [SerializeField] private Material _predictionDecalMaterial;
    // 予告線の幅（メートル）。視認性のため幅広めをデフォルトにする。
    [Min(0.01f)] [SerializeField] private float _predictionLineWidth = 1.4f;
    // シェブロン模様1周期のワールド長（メートル）。線長に応じて繰り返し、模様のアスペクト比を保つ。
    // 値を小さくするほど矢羽根が密になる。
    [Min(0.01f)] [SerializeField] private float _predictionChevronWorldLength = 0.45f;
    // デカール投影の深さ（メートル）。起伏地形でも地面に届くよう上下に余裕を持たせる。
    [Min(0.01f)] [SerializeField] private float _predictionProjectionDepth = 2.0f;
    // 予告線の開始位置をフットプリント前端からさらに前方へずらす距離（メートル）。
    // 設置プレビューと予告線の間に視覚的な隙間を作る。終端（着地点）は動かないため距離の正確さは保たれる。
    [Min(0f)] [SerializeField] private float _predictionStartGap = 0.3f;
    // 模様の流れる速さ（V 方向 タイル/秒）。正で前方（吹っ飛ばし方向）へ流れる。
    [SerializeField] private float _predictionScrollSpeed = 0.9f;
    // 明滅の周期（秒）。0 以下で明滅なし。ゆっくり明滅させる。
    [Min(0f)] [SerializeField] private float _predictionBlinkPeriod = 2.0f;
    // 明滅時の最小・最大不透明度（0〜1）。半透明オレンジをゆっくり脈動させる。
    // 最小を深めに取り、明滅のコントラストを強くして視認性を上げる。
    [Range(0f, 1f)] [SerializeField] private float _predictionMinFade = 0.35f;
    [Range(0f, 1f)] [SerializeField] private float _predictionMaxFade = 1.0f;

    [Header("Placement")]
    [SerializeField] private float _placementDistance = 1.5f;
    [SerializeField] private float _groundCheckStartHeight = 5.0f;
    [SerializeField] private float _groundCheckDistance = 10.0f;
    [Min(0.1f)]
    [SerializeField] private float _enemyPlacementClearanceHeight = 1.5f;
    [SerializeField] private string _placedTrapLayerName = "Trap";
    // 設置時のレイヤー一括変更（SetLayerRecursively）から除外する、トラップ専用センサーのレイヤー名。
    // クロスボウの SensorArea のように「Trap レイヤーに含めたくない監視用トリガー」がこのレイヤーを使う。
    // ここで除外しないと設置の瞬間に Trap レイヤーへ上書きされ、回収判定などに監視エリアが写り込んでしまう
    [SerializeField] private string _sensorLayerName = "TrapSensor";

    [Header("Pickup")]
    [SerializeField] private float _pickupDuration = 0.4f;
    [SerializeField] private float _pickupDetectionDistance = 1.3f;
    [SerializeField] private Vector3 _pickupDetectionHalfExtents = new Vector3(0.7f, 0.7f, 0.7f);
    [SerializeField] private Material _pickupTargetMaterial;
    [SerializeField] private CircularProgressGauge _pickupGaugePrefab;
    [SerializeField] private CircularProgressGaugeStyle _pickupGaugeStyle = CircularProgressGaugeStyle.Recovery();

    [Header("Feedback")]
    [SerializeField] private FeedbackCue _placeFeedback;
    [SerializeField] private FeedbackCue _recoverFeedback;

    [Header("Layer Masks")]
    [SerializeField] private LayerMask _groundLayerMask;
    [Tooltip("壁設置トラップが接着面を探すレイヤー。未設定(0)ならBlocking Layer Maskを使う。")]
    [SerializeField] private LayerMask _wallLayerMask;
    [SerializeField] private LayerMask _blockingLayerMask;
    [SerializeField] private LayerMask _trapLayerMask;

    [Header("Input")]
    [SerializeField] private bool _inputEnabled = true;
    // 設置プレビューの回転方向数。8なら45度刻みの8方向回転になる。
    // 手動回転（スペース/R/右クリック）とマウスエイムのスナップの両方で使う。
    // 旧フィールド _rotationStepDeg（角度指定）からの置き換え。シリアライズ名を変えることで、
    // シーン再保存前のエディタに残留していた旧既定値（90度）が適用されるのを防いでいる。
    [Min(1)] [SerializeField] private int _rotationDirectionCount = 8;

    // 回転の刻み角度（度）。方向数から算出する。
    // （_rotationDirectionCount は [Min(1)] 属性により0にならないため、0除算は発生しない）
    private float RotationStepDeg => 360f / _rotationDirectionCount;
    // マウスエイムを発動させるマウス移動量の閾値（ピクセル/フレーム）。
    // 動いていないフレームでは回転を更新せず、手動回転（スペース/R/右クリック）を上書きしないようにする。
    [Min(0f)] [SerializeField] private float _mouseAimDeltaThreshold = 0.5f;
    // マウスエイムを適用する、プレビュー位置からカーソル投影点までの最小距離（メートル）。
    // カーソルがプレビュー直上にあると方向が不安定になるため、近すぎる場合は無視する。
    [Min(0.01f)] [SerializeField] private float _mouseAimMinDistance = 0.3f;
    // 手動回転の直後にマウスエイムを抑制する時間（秒）。
    // 手ぶれ程度のマウス移動で手動回転が即座に上書きされるのを防ぐ。
    [Min(0f)] [SerializeField] private float _mouseAimSuppressDuration = 1.5f;
    // 抑制時間内でもマウスエイムを再開させるマウス移動量の閾値（ピクセル/フレーム）。
    // 明確に大きくマウスを動かした場合は、抑制中でもマウスエイムを優先する。
    [Min(0f)] [SerializeField] private float _mouseAimResumeDeltaThreshold = 20f;
    [Min(0f)] [SerializeField] private float _placeInputCooldownAfterEnable = 0.2f;

    [SerializeField] private InventoryModelProvider _inventoryModelProvider;

    private InventoryModel Model => _inventoryModelProvider != null
        ? _inventoryModelProvider.Model
        : null;
    // 本体Prefabから自動生成した半透明プレビュー（ゴースト）。生成・可否切替・破棄を担う。
    private TrapGhostPreview _ghostPreview;
    // 設置プレビューと一緒に表示する吹っ飛び予告線（シェブロンのデカール）。
    private KnockbackPredictionLine _predictionLine;
    private Transform _previewTransform;
    private TrapInstance _currentPreviewTrap;

    // マウスエイムのカーソル投影に使うメインカメラのキャッシュ（毎フレームの Camera.main 呼び出しを避ける）
    private Camera _mainCamera;

    // 最後に手動回転（スペース/R/右クリック）した時刻。マウスエイム抑制時間の起点として使う。
    // 初期値は負の無限大とし、起動直後からマウスエイムが機能するようにする。
    private float _lastManualRotateTime = float.NegativeInfinity;
    private float _ignorePlaceInputUntil = float.NegativeInfinity;

    private bool _canPlace;
    private bool _hasPlacementPosition;
    private Vector3 _placementPosition;
    private Quaternion _placementRotation = Quaternion.identity;
    private Collider _placementSurfaceCollider;
    // 設置プレビューのワールドY軸角（度）。ワールド北（+Z）を0度とする絶対角度で保持するため、
    // プレイヤー（メグ）が向きを変えてもプレビューの角度は変わらず、設置後も次のプレビューへ引き継がれる。
    private float _placementYawDeg = 0f;
    // ワールド角の初期化済みフラグ。ゲーム開始後、最初のプレビュー更新時に
    // メグの向いている方向から初期角度を決定する（以降はワールド固定）。
    private bool _hasInitializedYaw = false;

    private TrapInstance _currentPickupTarget;
    private TrapInstance _activePickupTarget;
    private CircularProgressGauge _pickupGauge;
    private float _pickupTimer;
    private bool _isPickingUp;

    private readonly Collider[] _placementOverlapResults = new Collider[32];
    private readonly Collider[] _pickupOverlapResults = new Collider[32];
    private int _selectedHotbarIndex = -1;
    private int _enemyLayerMask;


    private void Start()
    {
        _ignorePlaceInputUntil = Time.unscaledTime + _placeInputCooldownAfterEnable;

        if (_playerMovement == null)
        {
            _playerMovement = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
            if (_playerMovement == null)
            {
                Debug.LogWarning($"{nameof(TrapPlacementController)}: PlayerMovement が見つかりませんでした。");
            }
        }

        if (_inventoryModelProvider == null)
        {
            // Systems.prefab をシーンへ配置した場合、Prefab アセットは他のシーンオブジェクト
            // （MainGameUI 配下の InventoryModelProvider）への参照を保持できないため null になる。
            // 未設定のままだと Model が null になり、ホットバーが構築されず選択罠も決まらないため、
            // 設置プレビューごと表示されなくなる。シーンごとの配線漏れで機能停止しないよう自動解決する。
            _inventoryModelProvider = UnityEngine.Object.FindFirstObjectByType<InventoryModelProvider>(FindObjectsInactive.Include);

            if (_inventoryModelProvider == null)
            {
                Debug.LogWarning(
                    $"{nameof(TrapPlacementController)}: InventoryModelProvider が見つかりませんでした。" +
                    "罠の選択・設置ができません。",
                    this
                );
            }
        }

        if (_ghostTemplateMaterial == null)
        {
            // テンプレートが無いとゴーストプレビューを生成できないため、設定漏れを警告する。
            Debug.LogWarning(
                $"{nameof(TrapPlacementController)}: ゴーストテンプレートマテリアル（M_TrapGhostPreview）が未設定です。" +
                "設置プレビューが表示されません。",
                this
            );
        }

        if (_predictionDecalMaterial == null)
        {
            // 予告線は材質未設定だと無警告で出ないため、ゴースト材質と同様に設定漏れを警告して気づけるようにする。
            Debug.LogWarning(
                $"{nameof(TrapPlacementController)}: 吹っ飛び予告線用デカールマテリアル（M_KnockbackPrediction）が未設定です。" +
                "吹っ飛ばし系トラップの予告線が表示されません。",
                this
            );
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
        if(TimeController.IsPaused) return;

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

        // スペース / Rキー / 右クリックのいずれかで設置プレビューを刻み角度（45度）ずつ回転させる
        if (WasRotateInputPressedThisFrame() && _previewTransform != null)
        {
            _placementYawDeg = Mathf.Repeat(_placementYawDeg + RotationStepDeg, 360f);

            // 直後のわずかなマウス移動で回転が上書きされないよう、マウスエイムの抑制起点を記録する
            _lastManualRotateTime = Time.time;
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
            else if (Time.unscaledTime >= _ignorePlaceInputUntil)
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

        // 選択中の罠が切り替わったので、古いゴーストを（生成したマテリアルごと）破棄する。
        if (_ghostPreview != null)
        {
            _ghostPreview.Dispose();
            _ghostPreview = null;
        }

        // 古い吹っ飛び予告線も破棄する。
        if (_predictionLine != null)
        {
            _predictionLine.Dispose();
            _predictionLine = null;
        }

        _currentPreviewTrap = _selectedTrap;

        if (_selectedTrap == null)
        {
            _previewTransform = null;
            return;
        }

        Transform parent = _previewParent != null ? _previewParent : transform;

        // 専用のプレビューPrefabではなく、トラップ本体Prefabからゴーストを自動生成する。
        // マテリアルはゴーストシェーダーのテンプレートに総取り替えされ（テクスチャ・色は引き継ぎ）、
        // 元のシェーダーが何であっても確実に半透明ホログラム風のプレビューになる。
        _ghostPreview = TrapGhostPreview.Create(
            _selectedTrap.transform.root.gameObject,
            parent,
            _ghostTemplateMaterial,
            _ghostSettings
        );

        if (_ghostPreview == null)
        {
            _previewTransform = null;
            return;
        }

        _previewTransform = _ghostPreview.Root.transform;

        // 選択中の罠が吹っ飛ばし系（ILaunchPreviewProvider 実装）なら、吹っ飛び予告線を生成する。
        // 距離は罠データから自動算出され、フットプリント前端から終端まで線を張る。
        ILaunchPreviewProvider launchProvider =
            _selectedTrap.GetComponentInChildren<ILaunchPreviewProvider>(true);

        if (launchProvider != null && _predictionDecalMaterial != null)
        {
            float predictedDistance = launchProvider.GetPredictedLaunchDistance();

            // 予告線はシーン直下に生成する（親のスケール影響を受けないよう、意図的に親付けしない）。
            _predictionLine = KnockbackPredictionLine.Create(_predictionDecalMaterial);
            // 流れ・明滅のアニメーション設定（共有マテリアルを汚さずプロジェクタ単位で制御）。
            _predictionLine?.SetAnimation(
                _predictionScrollSpeed,
                _predictionBlinkPeriod,
                _predictionMinFade,
                _predictionMaxFade
            );
            _predictionLine?.Configure(
                predictedDistance,
                // フットプリント前端＋隙間から線を開始し、設置プレビューと重ならないようにする。
                _selectedTrap.HalfExtents.z + _predictionStartGap,
                _predictionLineWidth,
                _predictionChevronWorldLength,
                _predictionProjectionDepth
            );
        }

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

        // トラップ固有の設置距離が指定されていればそちらを優先する（0 のときは共通の既定値）。
        float placementDistance = _selectedTrap.PlacementDistanceOverride > 0f
            ? _selectedTrap.PlacementDistanceOverride
            : _placementDistance;

        if (_selectedTrap.Surface == TrapInstance.PlacementSurface.Wall)
        {
            UpdateWallPlacementPreview(direction, placementDistance);
            return;
        }

        Vector3 halfExtents = CurrentHalfExtents;
        Vector3 candidatePosition = _playerMovement.transform.position + direction * placementDistance;

        if (IsWallBlockingFloorPlacement(direction, placementDistance, halfExtents.y)
            || !TryFindGroundPoint(candidatePosition, out Vector3 groundPoint))
        {
            _canPlace = false;
            _hasPlacementPosition = false;
            SetPreviewActive(false);
            return;
        }

        float playerGroundHeight = _playerMovement.transform.position.y;
        bool isWithinPlacementHeight =
            groundPoint.y <= playerGroundHeight + MaxPlacementHeightAbovePlayer;
        float previewGroundHeight = isWithinPlacementHeight
            ? groundPoint.y
            : playerGroundHeight;

        _placementPosition = new Vector3(
            groundPoint.x,
            previewGroundHeight + halfExtents.y,
            groundPoint.z
        );

        // 最初のプレビュー更新時のみ、メグの向いている方向からワールド角を初期化する。
        // 刻み角度（45度）にスナップして、以降の手動回転・マウスエイムと同じグリッドに揃える。
        if (!_hasInitializedYaw)
        {
            float initialYawDeg = Vector3.SignedAngle(Vector3.forward, direction, Vector3.up);
            _placementYawDeg = SnapYawToStep(initialYawDeg);
            _hasInitializedYaw = true;
        }

        // マウスが動いたフレームでは、カーソル方向に基づいてワールド角をスナップ更新する
        UpdateMouseAimYaw();

        // 設置回転はワールドY軸角のみで決定する（プレイヤーの向きには依存しない）。
        // これにより、メグが向きを変えてもプレビューの角度は維持される。
        _placementRotation = Quaternion.Euler(0f, _placementYawDeg, 0f);
        _hasPlacementPosition = true;

        _placementSurfaceCollider = null;
        _canPlace = isWithinPlacementHeight
            && IsPlacementAreaFree(_placementPosition, _placementRotation, halfExtents, null)
            && (AdditionalPlacementValidator == null
                || AdditionalPlacementValidator(_placementPosition, _placementRotation, _selectedTrap));

        SetPreviewActive(true);
        UpdatePreviewTransform();

        // 設置可否に応じてゴーストの見た目（素の半透明／赤Tint）を切り替える。
        _ghostPreview.SetPlacementValid(_canPlace);
    }

    private bool IsWallBlockingFloorPlacement(
        Vector3 direction,
        float placementDistance,
        float trapHalfHeight)
    {
        int wallMask = _wallLayerMask.value;

        if (wallMask == 0)
        {
            wallMask = LayerMask.GetMask(ObstacleLayerName);
        }

        if (wallMask == 0)
        {
            wallMask = _blockingLayerMask.value;
        }

        Vector3 origin = _playerMovement.transform.position
            + Vector3.up * Mathf.Max(trapHalfHeight, 0.5f);

        return Physics.Raycast(
            origin,
            direction,
            placementDistance,
            wallMask,
            QueryTriggerInteraction.Ignore);
    }

    private void UpdateWallPlacementPreview(Vector3 direction, float placementDistance)
    {
        Vector3 halfExtents = CurrentHalfExtents;
        Vector3 origin = _playerMovement.transform.position + Vector3.up * Mathf.Max(halfExtents.y, 0.5f);
        int wallMask = _wallLayerMask.value != 0 ? _wallLayerMask.value : _blockingLayerMask.value;

        if (!Physics.Raycast(origin, direction, out RaycastHit hit, placementDistance, wallMask, QueryTriggerInteraction.Ignore)
            || !IsValidWallPlacementSurface(hit)
            || IsEnemyBlockingWallPlacement(origin, direction, hit.distance))
        {
            _canPlace = false;
            _hasPlacementPosition = false;
            _placementSurfaceCollider = null;
            SetPreviewActive(false);
            return;
        }

        // Prefab の原点は壁面中央、正面は +Z。法線方向へわずかに浮かせてZ-fightingを防ぐ。
        _placementPosition = hit.point + hit.normal * 0.01f;
        Quaternion surfaceRotation = Quaternion.LookRotation(hit.normal, Vector3.up);
        _placementRotation = surfaceRotation * Quaternion.AngleAxis(_placementYawDeg, Vector3.forward);
        _placementSurfaceCollider = hit.collider;
        _hasPlacementPosition = true;

        _canPlace = IsPlacementAreaFree(
                _placementPosition + hit.normal * halfExtents.z,
                _placementRotation,
                halfExtents,
                _placementSurfaceCollider)
            && (AdditionalPlacementValidator == null
                || AdditionalPlacementValidator(_placementPosition, _placementRotation, _selectedTrap));

        SetPreviewActive(true);
        UpdatePreviewTransform();
        _ghostPreview.SetPlacementValid(_canPlace);
    }

    private static bool IsValidWallPlacementSurface(RaycastHit hit)
    {
        // 敵のColliderが壁用マスクに含まれていても、壁設置トラップの接着面にはしない。
        // 最初に当たった敵を無視して背後の壁へ設置すると、敵越しに罠を置けてしまうため、
        // Raycast自体は単発のまま、敵に当たったフレームは配置不可として扱う。
        if (hit.collider.GetComponentInParent<EnemyController>() != null)
        {
            return false;
        }

        return Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) <= 0.25f;
    }

    private bool IsEnemyBlockingWallPlacement(Vector3 origin, Vector3 direction, float wallDistance)
    {
        int enemyMask = GetEnemyLayerMask();
        return enemyMask != 0
            && Physics.Raycast(
                origin,
                direction,
                wallDistance,
                enemyMask,
                QueryTriggerInteraction.Ignore);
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

            if (trapInstance == null || !trapInstance.CanRecover)
            {
                continue;
            }

            if (trapInstance.IsPickupBlocked)
            {
                // 設置ディレイ中（実体化前）のトラップは回収対象にしない。
                // 対象から外すことで、ハイライトも回収ゲージも発生しなくなる。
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

    private bool IsPlacementAreaFree(
        Vector3 center,
        Quaternion rotation,
        Vector3 halfExtents,
        Collider allowedSurface)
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

            if (allowedSurface != null && hit == allowedSurface)
            {
                continue;
            }

            return false;
        }

        int enemyMask = GetEnemyLayerMask();
        if (enemyMask == 0)
        {
            return true;
        }

        // Trap の HalfExtents は床面すれすれの薄い範囲であることが多い。
        // そのまま敵判定にも使うと、CharacterController の足元と境界が接するだけになり、
        // 敵の真下でも OverlapBox が 0 件になることがある。設置面から上へ専用の
        // クリアランス領域を伸ばし、敵の胴体まで確実に含める。
        float enemyCheckHeight = Mathf.Max(
            _enemyPlacementClearanceHeight,
            halfExtents.y * 2f
        );
        Vector3 enemyCheckCenter = center + Vector3.up * (enemyCheckHeight * 0.5f);
        Vector3 enemyCheckHalfExtents = new Vector3(
            halfExtents.x,
            enemyCheckHeight * 0.5f,
            halfExtents.z
        );

        hitCount = Physics.OverlapBoxNonAlloc(
            enemyCheckCenter,
            enemyCheckHalfExtents,
            _placementOverlapResults,
            rotation,
            enemyMask,
            QueryTriggerInteraction.Collide
        );

        return hitCount == 0;
    }

    private int GetEnemyLayerMask()
    {
        if (_enemyLayerMask == 0)
        {
            _enemyLayerMask = LayerMask.GetMask(EnemyLayerName);
        }

        return _enemyLayerMask;
    }

    private void UpdatePreviewTransform()
    {
        _previewTransform.position = _placementPosition;
        _previewTransform.rotation = _placementRotation;

        // 吹っ飛び予告線も同じ姿勢に追従させる（トラップ回転に合わせて線も回転する）。
        if (_predictionLine != null)
        {
            _predictionLine.SetPose(_placementPosition, _placementRotation);
        }
        // スケールは変更しない。
        // ゴーストは本体Prefabの複製なので、本体の自然なサイズのまま表示することで
        // 「設置されたときと同じ見た目」を保証する（旧実装はHalfExtents×2へ強制スケールしていた）。
    }

    private void SetPreviewActive(bool active)
    {
        // ゴーストと予告線は別オブジェクトのため、それぞれ独立して表示切替する。
        if (_ghostPreview != null
            && _ghostPreview.Root != null
            && _ghostPreview.Root.activeSelf != active)
        {
            _ghostPreview.Root.SetActive(active);
        }

        if (_predictionLine != null)
        {
            _predictionLine.SetActive(active);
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
            placedTrap.MarkPlacedByPlayer();
        }

        int trapLayer = LayerMask.NameToLayer(_placedTrapLayerName);

        if (trapLayer >= 0)
        {
            // センサーレイヤーはループ内で毎回 NameToLayer を呼ばないよう、ここで一度だけ解決して渡す
            int sensorLayer = LayerMask.NameToLayer(_sensorLayerName);
            SetLayerRecursively(trapObject, trapLayer, sensorLayer);
        }

        if (placedTrap != null)
        {
            // 鳴らす設置音は Prefab ごとの個別指定を優先し、未設定なら共通の Cue を使う。
            FeedbackCue placementFeedback = placedTrap.GetPlacementFeedback(_placeFeedback);

            // 設置ディレイを開始する。TrapArmingState を持たない Prefab（ダイナマイト等）は
            // 対象外となり、従来どおり設置直後から発動可能な状態を維持する。
            // 半透明の見た目は設置プレビューと同じ設定を渡して揃える。
            // 設置音も渡し、設置した瞬間ではなく実体化した瞬間に鳴らしてもらう。
            TrapArmingState armingState = placedTrap.GetComponent<TrapArmingState>();

            bool armingStarted =
                armingState != null
                && armingState.BeginArming(_armingSettings, _ghostTemplateMaterial, _ghostSettings, placementFeedback);

            if (!armingStarted)
            {
                // 設置ディレイが無いトラップは、鳴らす相手がいないためここで即時再生する。
                FeedbackPlayer.Play(placementFeedback, placedTrap.transform.position, placedTrap.transform.forward);
            }

            TrapPlaced?.Invoke(placedTrap);
        }

        // 設置後もワールド角（_placementYawDeg）はリセットしない。
        // 次に表示されるプレビューも同じ角度を維持し、連続設置時の向き合わせの手間を減らす。
    }

    public TrapInstance RestorePlacedTrap(
        TrapInstance trapPrefab,
        Vector3 position,
        Quaternion rotation)
    {
        if (trapPrefab == null)
        {
            return null;
        }

        GameObject trapObject = Instantiate(
            trapPrefab.transform.root.gameObject,
            position,
            rotation);
        TrapInstance placedTrap =
            trapObject.GetComponentInChildren<TrapInstance>();

        if (placedTrap == null)
        {
            Destroy(trapObject);
            return null;
        }

        placedTrap.InitializeSourcePrefab(trapPrefab);
        placedTrap.MarkPlacedByPlayer();

        int trapLayer = LayerMask.NameToLayer(_placedTrapLayerName);
        if (trapLayer >= 0)
        {
            int sensorLayer = LayerMask.NameToLayer(_sensorLayerName);
            SetLayerRecursively(trapObject, trapLayer, sensorLayer);
        }

        return placedTrap;
    }

    private void StartPickup(TrapInstance pickupTarget)
    {
        _activePickupTarget = pickupTarget;
        _pickupTimer = 0.0f;
        _isPickingUp = true;
        _pickupGaugeStyle.EnsureMinimumVisibility(1.0f, 84f);
        _pickupGauge = CircularProgressGauge.Create(
            pickupTarget.transform,
            _pickupGaugeStyle,
            _pickupGaugePrefab
        );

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
        _pickupGauge?.SetProgress(_pickupTimer / Mathf.Max(0.01f, _pickupDuration));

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
        CompletePickupGauge();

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
            FeedbackPlayer.Play(_recoverFeedback, collectedTarget.transform.position, collectedTarget.transform.forward);
            TrapRecovered?.Invoke(collectedTarget);
            collectedTarget.Collect();
        }
    }

    private void CancelPickup()
    {
        _activePickupTarget = null;
        _pickupTimer = 0.0f;
        _isPickingUp = false;
        CancelPickupGauge();
    }

    private void CompletePickupGauge()
    {
        if (_pickupGauge == null)
        {
            return;
        }

        _pickupGauge.Complete();
        _pickupGauge = null;
    }

    private void CancelPickupGauge()
    {
        if (_pickupGauge == null)
        {
            return;
        }

        _pickupGauge.Cancel();
        _pickupGauge = null;
    }

    // 対象以下のレイヤーを一括変更する。
    // excludedLayer（トラップ専用センサーのレイヤー）のノードはサブツリーごとスキップし、
    // クロスボウの SensorArea のような監視用トリガーのレイヤーを設置時に潰さないようにする。
    // excludedLayer が -1（レイヤー未定義）の場合は何も除外しない
    private void SetLayerRecursively(GameObject target, int layer, int excludedLayer)
    {
        if (excludedLayer >= 0 && target.layer == excludedLayer)
        {
            return;
        }

        target.layer = layer;

        foreach (Transform child in target.transform)
        {
            SetLayerRecursively(child.gameObject, layer, excludedLayer);
        }
    }

    public void SetSelectedTrap(TrapInstance trap)
    {
        _selectedTrap = trap;
        UpdatePreviewObject();
    }

    public void SetInputEnabled(bool enabled)
    {
        bool wasEnabled = _inputEnabled;
        _inputEnabled = enabled;

        if (_inputEnabled && !wasEnabled)
        {
            _ignorePlaceInputUntil = Time.unscaledTime + _placeInputCooldownAfterEnable;
        }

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

    // マウスカーソルの方向へ設置プレビューを向けるためのワールド角を更新する。
    // カーソルを設置面の高さの水平面へ投影し、ワールド北（+Z）との差分角を
    // 刻み角度（RotationStepDeg、既定45度）に丸めてワールド角に設定する。
    // これにより、マウスをぐるぐる回すとトラップも追従して回るが、
    // 向き自体は手動回転で再現できる方向（45度の倍数）にしかならない。
    private void UpdateMouseAimYaw()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null)
        {
            return;
        }

        // マウスが動いていないフレームでは更新しない（手動回転を上書きしないため）
        Vector2 mouseDelta = mouse.delta.ReadValue();

        if (mouseDelta.sqrMagnitude < _mouseAimDeltaThreshold * _mouseAimDeltaThreshold)
        {
            return;
        }

        // 手動回転の直後は、手ぶれ程度のマウス移動で回転が上書きされないよう抑制する。
        // ただし抑制時間内でも、再開閾値以上の明確なマウス移動があればマウスエイムを優先する。
        if (Time.time - _lastManualRotateTime < _mouseAimSuppressDuration
            && mouseDelta.sqrMagnitude < _mouseAimResumeDeltaThreshold * _mouseAimResumeDeltaThreshold)
        {
            return;
        }

        // メインカメラは Start 時点で未生成の場合もあるため、未取得なら遅延取得する
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;

            if (_mainCamera == null)
            {
                return;
            }
        }

        // カーソルを設置面の高さの水平面へ投影する（地形レイヤーに依存せず常に交点が求まる）
        Ray cursorRay = _mainCamera.ScreenPointToRay(mouse.position.ReadValue());
        Plane placementPlane = new Plane(Vector3.up, _placementPosition);

        if (!placementPlane.Raycast(cursorRay, out float enterDistance))
        {
            return;
        }

        Vector3 aimPoint = cursorRay.GetPoint(enterDistance);
        Vector3 aimDirection = aimPoint - _placementPosition;
        aimDirection.y = 0f;

        // カーソルがプレビューに近すぎると方向が不安定になるため無視する
        if (aimDirection.sqrMagnitude < _mouseAimMinDistance * _mouseAimMinDistance)
        {
            return;
        }

        // ワールド北（+Z）からの符号付き角度を刻み角度に丸め、ワールド角に設定する
        float signedAngleDeg = Vector3.SignedAngle(Vector3.forward, aimDirection, Vector3.up);
        _placementYawDeg = SnapYawToStep(signedAngleDeg);
    }

    // 与えられたY軸角（度）を刻み角度（RotationStepDeg）の倍数に丸め、0〜360度に正規化して返す。
    private float SnapYawToStep(float yawDeg)
    {
        float stepDeg = RotationStepDeg;
        float snappedDeg = Mathf.Round(yawDeg / stepDeg) * stepDeg;
        return Mathf.Repeat(snappedDeg, 360f);
    }

    // 設置プレビューの手動回転入力（スペース / Rキー / 右クリックのいずれか）が
    // このフレームで押されたかどうかを判定する。
    private bool WasRotateInputPressedThisFrame()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null
            && (keyboard.spaceKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame))
        {
            return true;
        }

        Mouse mouse = Mouse.current;

        return mouse != null && mouse.rightButton.wasPressedThisFrame;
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

    private void OnDestroy()
    {
        // ゴーストが実行時に複製したマテリアルインスタンスを確実に破棄する。
        // GameObject はシーン破棄で消えるが、マテリアルは明示的に破棄しないとリークする。
        if (_ghostPreview != null)
        {
            _ghostPreview.Dispose();
            _ghostPreview = null;
        }

        // 予告線の GameObject も破棄する（マテリアルは共有アセットのため破棄しない）。
        if (_predictionLine != null)
        {
            _predictionLine.Dispose();
            _predictionLine = null;
        }

        if (_pickupGauge != null)
        {
            _pickupGauge.HideImmediate();
            _pickupGauge = null;
        }
    }
}
