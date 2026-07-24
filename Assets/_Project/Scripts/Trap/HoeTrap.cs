using System.Collections;
using UnityEngine;

/// <summary>
/// The blade stays on the ground. Stepping on it snaps the handle upright and launches the enemy.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class HoeTrap : MonoBehaviour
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

    private void OnTriggerEnter(Collider other)
    {
        if (_hasTriggered || _launchSettings == null)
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

        if (_animator != null)
        {
            _animator.SetTrigger(ActivateHash);
        }

        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        enemy.TakeDamage(_damage);
        Vector3 metalForward = transform.TransformDirection(_metalForwardLocal.normalized);
        enemy.BeginExternalMovement(
            _launchSettings.BuildLaunchMovement(metalForward),
            _launchSettings.MinAirTime
        );

        FeedbackPlayer.Play(_triggerFeedback, transform.position, metalForward, combo);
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
