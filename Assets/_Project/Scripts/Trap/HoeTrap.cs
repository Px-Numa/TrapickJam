using System.Collections;
using UnityEngine;

/// <summary>
/// The blade stays on the ground. Stepping on it snaps the handle upright and launches the enemy.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class HoeTrap : MonoBehaviour, ITrapArmingTarget
{
    [Header("Trap Settings")]
    [SerializeField] private int _damage = 30;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _triggerFeedback;
    [Tooltip("金属部が向いている方向（トラップのローカル座標）")]
    [SerializeField] private Vector3 _metalForwardLocal = Vector3.forward;
    [Min(0f)] [SerializeField] private float _collectDelay = 1f;

    private static readonly int ActivateHash = Animator.StringToHash("Activate");

    private TrapInstance _trapInstance;
    private LaunchSettings _launchSettings;
    private bool _isArmed = true;
    private Collider _triggerCollider;
    private bool _hasTriggered;

    private void Awake()
    {
        _trapInstance = GetComponentInParent<TrapInstance>();
        _launchSettings = GetComponent<LaunchSettings>();
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;

        if (_launchSettings == null)
        {
            Debug.LogError(
                "[HoeTrap] LaunchSettings が設定されていません。HoeTrap と同じ GameObject に追加してください。",
                this
            );
        }
    }

    // 設置ディレイ（アーミング）中の発動を止める。
    // Collider は設置可否判定に使われるため無効化しないこと（詳細は ITrapArmingTarget 参照）。
    public void SetTrapArmed(bool armed)
    {
        _isArmed = armed;
    }

    // 実体化した瞬間に既にトリガー内へ居座っていた敵を、通常の発動処理へ流す。
    // _hasTriggered ガードにより二重発動にはならない。
    public void ForceActivateForOverlappingEnemy(Collider enemyCollider)
    {
        HandleEnemyDetected(enemyCollider);
    }

    private void OnTriggerEnter(Collider other)
    {
        HandleEnemyDetected(other);
    }

    private void OnTriggerStay(Collider other)
    {
        HandleEnemyDetected(other);
    }

    // 敵の接触を検知したときの発動処理本体。
    // 通常のトリガー検知と、実体化時の居座り敵チェックの両方から呼ばれる。
    private void HandleEnemyDetected(Collider other)
    {
        if (!_isArmed || _hasTriggered || _launchSettings == null)
        {
            return;
        }

        EnemyController enemy = other.GetComponentInParent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        _hasTriggered = true;
        _triggerCollider.enabled = false;
        _trapInstance?.CenterEnemy(enemy);

        if (_animator != null)
        {
            _animator.SetTrigger(ActivateHash);
        }

        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        bool damageApplied = enemy.TakeDamage(
            _damage,
            null,
            combo,
            fromTrap: true
        );
        Vector3 metalForward = transform.TransformDirection(_metalForwardLocal.normalized);
        enemy.BeginExternalMovement(
            _launchSettings.BuildLaunchMovement(metalForward),
            _launchSettings.MinAirTime
        );

        if (damageApplied)
        {
            FeedbackPlayer.Play(_triggerFeedback, transform.position, metalForward, combo);
        }
        StartCoroutine(CollectAfterDelay());
    }

    private IEnumerator CollectAfterDelay()
    {
        if (_collectDelay > 0f)
        {
            yield return new WaitForSeconds(_collectDelay);
        }

        _trapInstance?.Collect();
    }
}
