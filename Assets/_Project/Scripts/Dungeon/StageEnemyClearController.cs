using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StageEnemyClearController : MonoBehaviour
{
    [Header("Clear Targets")]
    [SerializeField] private EnemyController[] _targetEnemies;

    [Header("Door")]
    [SerializeField] private Animator _doorAnimator;
    [SerializeField] private string _openTriggerName = "Open";

    [Header("Door Collision")]
    [SerializeField] private Collider _playerBlocker;
    [SerializeField] private Collider _enemyBlocker;

    [Header("Clear Cutscene")]
    // 全滅後に「カメラをドアへ寄せる → 開く → カメラを戻す」の演出を挟むかどうか。
    [SerializeField] private bool _playClearCutscene = true;
    // 未設定なら Camera.main から自動解決する。
    [SerializeField] private TopDownCameraController _cameraController;
    // 未設定ならドア Animator の Transform を注視点にする。
    [SerializeField] private Transform _cameraFocusTarget;
    [SerializeField, Min(0f)] private float _cameraArrivalTimeout = 2f;
    // カメラが寄り切ってからドアを開けるまでの待ち時間。
    [SerializeField, Min(0f)] private float _doorOpenDelay = 0.1f;
    // ドアが開き切ってからカメラを戻すまでの余韻。開閉アニメが短いので少し置く。
    [SerializeField, Min(0f)] private float _doorOpenedHoldDuration = 0.6f;
    // 開き終わりのアニメーションイベントが来ない場合に、待ち続けないための保険。
    [SerializeField, Min(0f)] private float _doorOpenTimeout = 1.5f;
    // 演出中はプレイヤー操作・敵の思考・罠設置を止める。
    [SerializeField] private bool _lockGameplayDuringCutscene = true;

    [Header("Clear Hint")]
    // クリア後に表示する IHone のヒント。空なら何も表示しない。
    // 部屋ごとに内容が変わるため、既定は空にしてドア単位で設定する。
    [TextArea(2, 4)]
    [SerializeField] private string _clearHintMessage;
    // 未設定なら IhoneHintSettings の共通キャラ画像が使われる。
    [SerializeField] private Texture2D _clearHintCharacterImage;
    // 0 なら共通デフォルトの表示秒数を使う。
    [SerializeField, Min(0f)] private float _clearHintDisplayDuration;

    private readonly HashSet<EnemyController> _remainingEnemies =
        new HashSet<EnemyController>();
    private bool _hasValidTargets;
    private bool _isCleared;
    private bool _isDoorOpeningFinished;
    private Coroutine _cutsceneRoutine;
    private IDisposable _gameplayLockToken;
    private WaitForSecondsRealtime _doorOpenDelayWait;
    private WaitForSecondsRealtime _doorOpenedHoldWait;

    public bool IsCleared => _isCleared;
    public int RemainingEnemyCount => _remainingEnemies.Count;

    private void Awake()
    {
        // Capture the fallback ID before a sibling enemy can be destroyed.
        CheckpointObjectKey.For(transform);

        // コルーチン内で毎回 new しないよう、待機オブジェクトを先に作っておく。
        // 秒数はインスペクタ値から決まり、実行中に変化しない。
        if (_doorOpenDelay > 0f)
        {
            _doorOpenDelayWait = new WaitForSecondsRealtime(_doorOpenDelay);
        }

        if (_doorOpenedHoldDuration > 0f)
        {
            _doorOpenedHoldWait =
                new WaitForSecondsRealtime(_doorOpenedHoldDuration);
        }
    }

    private void OnEnable()
    {
        if (!ValidateReferences())
        {
            enabled = false;
            return;
        }

        if (_isCleared)
        {
            OpenDoor();
            return;
        }

        SetDoorCollisionForClosedState();
        RegisterTargetEnemies();
        EvaluateClearCondition();
    }

    private void OnDisable()
    {
        UnsubscribeFromEnemies();
        StopClearCutscene();
    }

    private bool ValidateReferences()
    {
        if (_doorAnimator == null)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "ドアのAnimatorが設定されていません。",
                this);
            return false;
        }

        if (string.IsNullOrWhiteSpace(_openTriggerName))
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "ドアを開くAnimator Trigger名が設定されていません。",
                this);
            return false;
        }

        if (!HasAnimatorTrigger(_openTriggerName))
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                $"AnimatorにTrigger '{_openTriggerName}' がありません。",
                this);
            return false;
        }

        if (_playerBlocker == null || _enemyBlocker == null)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "プレイヤー用とモンスター用のColliderを設定してください。",
                this);
            return false;
        }

        if (_playerBlocker == _enemyBlocker)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "プレイヤー用とモンスター用には別々のColliderが必要です。",
                this);
            return false;
        }

        if (_targetEnemies == null || _targetEnemies.Length == 0)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "クリア対象の敵が設定されていません。",
                this);
            return false;
        }

        return true;
    }

    private void RegisterTargetEnemies()
    {
        _remainingEnemies.Clear();
        _hasValidTargets = false;

        foreach (EnemyController enemy in _targetEnemies)
        {
            if (enemy == null)
            {
                continue;
            }

            _hasValidTargets = true;

            if (enemy.IsDead || !_remainingEnemies.Add(enemy))
            {
                continue;
            }

            enemy.OnDied += HandleEnemyDied;
        }

        if (!_hasValidTargets)
        {
            Debug.LogError(
                $"[{nameof(StageEnemyClearController)}] " +
                "有効なクリア対象の敵が1体もありません。",
                this);
        }
    }

    private void HandleEnemyDied()
    {
        RemoveDefeatedEnemies();
        EvaluateClearCondition();
    }

    private void RemoveDefeatedEnemies()
    {
        _remainingEnemies.RemoveWhere(enemy =>
        {
            if (enemy == null)
            {
                return true;
            }

            if (!enemy.IsDead)
            {
                return false;
            }

            enemy.OnDied -= HandleEnemyDied;
            return true;
        });
    }

    private void EvaluateClearCondition()
    {
        if (!_hasValidTargets ||
            _remainingEnemies.Count > 0 ||
            _isCleared)
        {
            return;
        }

        _isCleared = true;
        BeginClearSequence();
    }

    /// <summary>
    /// デバッグ用に、対象敵を残したままでもステージを即座にクリア状態へ移す。
    /// 生き残っている対象敵はその場で取り除くため、撃破演出・ドロップ・スコアは発生しない。
    /// ドアの開演出とクリア後ヒントは通常どおり再生される。
    /// </summary>
    public void ForceClear()
    {
        if (_isCleared)
        {
            return;
        }

        // 先に購読を解除してから消す。Destroy では OnDied が飛ばないため、
        // 残数の管理はここで完結させる。
        UnsubscribeFromEnemies();
        DestroyRemainingTargetEnemies();

        _isCleared = true;
        BeginClearSequence();
    }

    public void RestoreClearedCheckpointState()
    {
        StopClearCutscene();
        UnsubscribeFromEnemies();
        DestroyRemainingTargetEnemies();
        _remainingEnemies.Clear();
        _hasValidTargets = true;
        _isCleared = true;

        // リトライ時はクリア演出や報酬を再生せず、扉だけを開いた状態へ戻す。
        OpenDoor();
    }

    public void RefreshAfterCheckpointRestore()
    {
        if (_isCleared)
        {
            return;
        }

        UnsubscribeFromEnemies();
        _remainingEnemies.Clear();
        _hasValidTargets = false;

        foreach (EnemyController enemy in _targetEnemies)
        {
            if (enemy == null
                || !enemy.gameObject.activeInHierarchy
                || enemy.IsDead)
            {
                continue;
            }

            _hasValidTargets = true;
            if (_remainingEnemies.Add(enemy))
            {
                enemy.OnDied += HandleEnemyDied;
            }
        }

        if (_remainingEnemies.Count == 0)
        {
            _hasValidTargets = true;
        }

        EvaluateClearCondition();
    }

    private void DestroyRemainingTargetEnemies()
    {
        if (_targetEnemies == null)
        {
            return;
        }

        foreach (EnemyController enemy in _targetEnemies)
        {
            // 敵は親のコンテナ配下に置かれているため、root ではなく自身の GameObject だけを消す。
            if (enemy != null && !enemy.IsDead)
            {
                Destroy(enemy.gameObject);
            }
        }
    }

    /// <summary>
    /// クリア確定時の入口。演出が有効ならカメラ演出付きで、無効なら従来どおり即座にドアを開ける。
    /// </summary>
    private void BeginClearSequence()
    {
        if (!_playClearCutscene)
        {
            OpenDoor();
            ShowClearHint();
            return;
        }

        ResolveCameraController();

        // カメラや注視点が用意できない場合は演出を諦め、開扉とヒントだけは必ず行う。
        if (_cameraController == null || ResolveCameraFocusTarget() == null)
        {
            OpenDoor();
            ShowClearHint();
            return;
        }

        _cutsceneRoutine = StartCoroutine(PlayClearCutsceneAsync());
    }

    /// <summary>
    /// 「カメラをドアへ寄せる → 少し待つ → ドアを開ける → 余韻 → カメラを戻す」の順に演出を再生する。
    /// GameplayLock は Time.timeScale を触らないため、この間もドアのアニメーションは通常どおり再生される。
    /// </summary>
    private IEnumerator PlayClearCutsceneAsync()
    {
        Transform focusTarget = ResolveCameraFocusTarget();

        if (_lockGameplayDuringCutscene)
        {
            _gameplayLockToken = GameplayLock.Acquire();
        }

        // 戻り先を先に確保しておく。ReturnToFollowTarget だけに頼ると、
        // 追従先が未設定のカメラでは戻り先を失ってカメラが停止してしまう。
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();

        _cameraController.FocusTemporaryTarget(focusTarget);
        yield return WaitForCameraAsync();

        if (_doorOpenDelayWait != null)
        {
            yield return _doorOpenDelayWait;
        }

        OpenDoor();
        yield return WaitForDoorOpeningAsync();

        if (_doorOpenedHoldWait != null)
        {
            yield return _doorOpenedHoldWait;
        }

        RestoreCamera(player);
        yield return WaitForCameraAsync();

        ReleaseGameplayLock();

        // カメラが通常の追従へ戻り切ってから案内を出す。
        // ヒントは操作をロックしないため、読みながら移動・回収ができる。
        ShowClearHint();

        _cutsceneRoutine = null;
    }

    /// <summary>
    /// クリア後の IHone ヒントを表示する。文面が未設定の部屋では何もしない。
    /// </summary>
    private void ShowClearHint()
    {
        if (string.IsNullOrWhiteSpace(_clearHintMessage))
        {
            return;
        }

        if (_clearHintDisplayDuration > 0f)
        {
            IhoneHint.Show(
                _clearHintMessage,
                _clearHintDisplayDuration,
                _clearHintCharacterImage);
            return;
        }

        IhoneHint.Show(_clearHintMessage, _clearHintCharacterImage);
    }

    /// <summary>
    /// カメラが目標の位置・角度へ十分近づくまで待つ。届かない場合もタイムアウトで打ち切る。
    /// </summary>
    private IEnumerator WaitForCameraAsync()
    {
        float elapsed = 0f;

        while (_cameraController != null
            && !_cameraController.IsNearDesiredView()
            && elapsed < _cameraArrivalTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    /// <summary>
    /// ドアが開き切る（アニメーションイベントから CompleteDoorOpening が呼ばれる）まで待つ。
    /// イベントが設定されていないドアでも止まらないよう、タイムアウトを併用する。
    /// </summary>
    private IEnumerator WaitForDoorOpeningAsync()
    {
        float elapsed = 0f;

        while (!_isDoorOpeningFinished && elapsed < _doorOpenTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private void RestoreCamera(PlayerMovement player)
    {
        if (_cameraController == null)
        {
            return;
        }

        if (player != null)
        {
            _cameraController.SetFollowTarget(player.transform);
            return;
        }

        _cameraController.ReturnToFollowTarget();
    }

    private void ResolveCameraController()
    {
        if (_cameraController == null && Camera.main != null)
        {
            _cameraController =
                Camera.main.GetComponent<TopDownCameraController>();
        }
    }

    private Transform ResolveCameraFocusTarget()
    {
        if (_cameraFocusTarget != null)
        {
            return _cameraFocusTarget;
        }

        return _doorAnimator != null ? _doorAnimator.transform : null;
    }

    /// <summary>
    /// 演出を中断し、ゲームプレイのロックとカメラを元に戻す。
    /// 途中でシーン遷移や無効化が起きても操作不能のまま取り残されないようにする。
    /// </summary>
    private void StopClearCutscene()
    {
        if (_cutsceneRoutine != null)
        {
            StopCoroutine(_cutsceneRoutine);
            _cutsceneRoutine = null;

            // 演出途中で止まった場合はカメラがドアに寄ったままになるため、追従へ戻す。
            _cameraController?.ReturnToFollowTarget();
        }

        ReleaseGameplayLock();
    }

    private void ReleaseGameplayLock()
    {
        _gameplayLockToken?.Dispose();
        _gameplayLockToken = null;
    }

    private void OpenDoor()
    {
        // ドアが完全に開くまでは両方のColliderを残す。
        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = true;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }

        if (_doorAnimator != null)
        {
            int openTriggerHash =
                Animator.StringToHash(_openTriggerName);

            _doorAnimator.ResetTrigger(openTriggerHash);
            _doorAnimator.SetTrigger(openTriggerHash);
        }
    }

    private void SetDoorCollisionForClosedState()
    {
        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = true;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }
    }

    private void SetDoorCollisionForOpenState()
    {
        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = false;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }
    }

    private bool HasAnimatorTrigger(string triggerName)
    {
        foreach (AnimatorControllerParameter parameter in
            _doorAnimator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Trigger &&
                parameter.name == triggerName)
            {
                return true;
            }
        }

        return false;
    }

    private void UnsubscribeFromEnemies()
    {
        foreach (EnemyController enemy in _remainingEnemies)
        {
            if (enemy != null)
            {
                enemy.OnDied -= HandleEnemyDied;
            }
        }

        _remainingEnemies.Clear();
    }

    public void CompleteDoorOpening()
    {
        if (!_isCleared)
        {
            return;
        }

        // 演出側がドアの開き終わりを検知するためのフラグ。
        _isDoorOpeningFinished = true;

        if (_playerBlocker != null)
        {
            _playerBlocker.enabled = false;
        }

        if (_enemyBlocker != null)
        {
            _enemyBlocker.enabled = true;
        }
    }
}
