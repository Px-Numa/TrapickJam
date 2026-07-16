using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Collider))]
public class DynamiteTrap : MonoBehaviour
{
    [SerializeField] private int _damage = 100;
    [SerializeField] private float _explosionRadius = 3f;
    [SerializeField] private float _launchDistance = 3f;
    // 設置からプレイヤー接触による点火を受け付けるまでの遅延（秒）。
    // 現仕様は「置いた瞬間にタイマー開始」: Prefab 側でこの値を 0 にし、
    // トリガーを 20×20 に拡大することで、設置した瞬間に必ずプレイヤー自身が点火する。
    // 従来の「踏んだら点火」に戻す場合は、この値と Prefab のトリガーサイズを元に戻せばよい。
    [SerializeField] private float _igniteDelayAfterPlaced = 0.5f;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _explosionFeedback;
    [Header("Progress Gauge")]
    [SerializeField] private CircularProgressGauge _progressGaugePrefab;
    [SerializeField] private Transform _progressGaugeTarget;
    [SerializeField] private CircularProgressGaugeStyle _explosionGaugeStyle = CircularProgressGaugeStyle.Danger();
    [Tooltip("爆発AnimationEventの時刻が取得できない場合だけ使うゲージ用の予備時間。")]
    [FormerlySerializedAs("_explosionDelay")]
    [SerializeField, Min(0.01f)] private float _explosionGaugeDurationFallback = 1.5f;

    private TrapInstance _trapInstance;
    private Collider _triggerCollider;
    private Renderer[] _renderers;
    private Coroutine _blinkCoroutine;
    private CircularProgressGauge _progressGauge;
    private float _placedTime;
    private float _igniteTime;
    private float _explosionGaugeDuration;
    private float _explosionEventClipTime;
    private bool _hasResolvedAnimatorStateSpeed;
    private bool _isIgnited;
    private bool _hasExploded;

    private const float LaunchDuration = 0.45f;
    private const float LaunchVerticalSpeed = 6f;
    private const float LaunchMinAirTime = 0.15f;

    private static readonly int IgniteHash = Animator.StringToHash("Ignite");
    private static readonly int IgniteStateHash = Animator.StringToHash("Base Layer.Ignite");

    private void Awake()
    {
        _placedTime = Time.time;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
        _renderers = GetComponentsInChildren<Renderer>();
    }

    private void Update()
    {
        if (!_isIgnited || _hasExploded)
        {
            return;
        }

        UpdateExplosionGaugeDurationFromAnimatorState();

        float elapsed = Time.time - _igniteTime;
        _progressGauge?.SetProgress(elapsed / _explosionGaugeDuration);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_isIgnited)
        {
            return;
        }

        if (Time.time < _placedTime + _igniteDelayAfterPlaced)
        {
            return;
        }

        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player == null)
        {
            return;
        }

        Ignite();
    }

    private void Ignite()
    {
        _isIgnited = true;
        _igniteTime = Time.time;
        _explosionGaugeDuration = ResolveExplosionGaugeDuration();
        _hasResolvedAnimatorStateSpeed = false;

        if (_triggerCollider != null)
        {
            _triggerCollider.enabled = false;
        }

        if (_trapInstance != null)
        {
            _trapInstance.SetPickupHighlighted(false, null);
            _trapInstance.InitializeSourcePrefab(null);
        }

        if (_animator != null)
        {
            _animator.ResetTrigger(IgniteHash);
            _animator.SetTrigger(IgniteHash);
        }

        StartProgressGauge();
    }

    public void StartBlinkFromAnimationEvent()
    {
        if (!_isIgnited || _hasExploded)
        {
            return;
        }

        if (_blinkCoroutine != null)
        {
            return;
        }

        _blinkCoroutine = StartCoroutine(BlinkUntilExplosion());
    }

    public void ExplodeFromAnimationEvent()
    {
        if (!_isIgnited || _hasExploded)
        {
            return;
        }

        _hasExploded = true;

        if (_triggerCollider != null)
        {
            _triggerCollider.enabled = false;
        }

        if (_blinkCoroutine != null)
        {
            StopCoroutine(_blinkCoroutine);
            _blinkCoroutine = null;
        }

        SetRenderersEnabled(false);
        CompleteProgressGauge();

        int maxCombo = DamageEnemiesInRange();
        FeedbackPlayer.Play(_explosionFeedback, transform.position, transform.forward, maxCombo);

        if (_trapInstance != null)
        {
            _trapInstance.Collect();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private int DamageEnemiesInRange()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, _explosionRadius);
        HashSet<EnemyController> damagedEnemies = new HashSet<EnemyController>();
        int maxCombo = 0;

        foreach (Collider hit in hits)
        {
            EnemyController enemy = hit.GetComponentInParent<EnemyController>();
            if (enemy == null || !damagedEnemies.Add(enemy))
            {
                continue;
            }

            LaunchEnemy(enemy);
            enemy.ComboTracker?.IncrementCombo();
            if (enemy.ComboTracker != null)
            {
                maxCombo = Mathf.Max(maxCombo, enemy.ComboTracker.CurrentCombo);
            }
            enemy.TakeDamage(_damage);
        }

        return maxCombo;
    }

    private void LaunchEnemy(EnemyController enemy)
    {
        Vector3 launchDirection = enemy.transform.position - transform.position;
        launchDirection.y = 0f;

        if (launchDirection.sqrMagnitude <= 0.001f)
        {
            launchDirection = transform.forward;
            launchDirection.y = 0f;
        }

        launchDirection.Normalize();

        float horizontalSpeed = 2f * _launchDistance / LaunchDuration;
        float deceleration = horizontalSpeed / LaunchDuration;
        Vector3 initialVelocity = launchDirection * horizontalSpeed + Vector3.up * LaunchVerticalSpeed;

        LaunchMovement movement = new LaunchMovement(
            initialVelocity,
            deceleration,
            0f
        );

        enemy.BeginExternalMovement(movement, LaunchMinAirTime);
    }

    private IEnumerator BlinkUntilExplosion()
    {
        const float BlinkInterval = 0.08f;
        bool visible = true;

        while (!_hasExploded)
        {
            visible = !visible;
            SetRenderersEnabled(visible);
            yield return new WaitForSeconds(BlinkInterval);
        }
    }

    private void SetRenderersEnabled(bool enabled)
    {
        if (_renderers == null)
        {
            return;
        }

        foreach (Renderer renderer in _renderers)
        {
            if (renderer != null)
            {
                renderer.enabled = enabled;
            }
        }
    }

    private void StartProgressGauge()
    {
        Transform target = _progressGaugeTarget != null ? _progressGaugeTarget : transform;
        _explosionGaugeStyle.EnsureMinimumVisibility(1.15f, 92f);
        _progressGauge = CircularProgressGauge.Create(target, _explosionGaugeStyle, _progressGaugePrefab);
    }

    private float ResolveExplosionGaugeDuration()
    {
        float fallback = Mathf.Max(0.01f, _explosionGaugeDurationFallback);

        if (_animator == null || _animator.runtimeAnimatorController == null)
        {
            return fallback;
        }

        _explosionEventClipTime = 0f;
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        foreach (AnimationClip clip in clips)
        {
            if (clip == null)
            {
                continue;
            }

            foreach (AnimationEvent animationEvent in clip.events)
            {
                if (animationEvent == null
                    || animationEvent.functionName != nameof(ExplodeFromAnimationEvent))
                {
                    continue;
                }

                _explosionEventClipTime = Mathf.Max(_explosionEventClipTime, animationEvent.time);
            }
        }

        if (_explosionEventClipTime <= 0f)
        {
            return fallback;
        }

        float playbackSpeed = Mathf.Abs(_animator.speed);
        if (playbackSpeed <= 0f)
        {
            return _explosionEventClipTime;
        }

        return Mathf.Max(0.01f, _explosionEventClipTime / playbackSpeed);
    }

    private void UpdateExplosionGaugeDurationFromAnimatorState()
    {
        if (_hasResolvedAnimatorStateSpeed
            || _animator == null
            || _explosionEventClipTime <= 0f)
        {
            return;
        }

        if (!TryGetIgniteStateInfo(out AnimatorStateInfo stateInfo))
        {
            return;
        }

        float stateSpeed = Mathf.Abs(stateInfo.speed * stateInfo.speedMultiplier);
        float animatorSpeed = Mathf.Abs(_animator.speed);
        float playbackSpeed = stateSpeed * animatorSpeed;

        if (playbackSpeed <= 0f)
        {
            return;
        }

        _explosionGaugeDuration = Mathf.Max(0.01f, _explosionEventClipTime / playbackSpeed);
        _hasResolvedAnimatorStateSpeed = true;
    }

    private bool TryGetIgniteStateInfo(out AnimatorStateInfo stateInfo)
    {
        stateInfo = default;

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo nextStateInfo = _animator.GetNextAnimatorStateInfo(0);
            if (nextStateInfo.fullPathHash == IgniteStateHash
                || nextStateInfo.shortNameHash == IgniteHash)
            {
                stateInfo = nextStateInfo;
                return true;
            }
        }

        AnimatorStateInfo currentStateInfo = _animator.GetCurrentAnimatorStateInfo(0);
        if (currentStateInfo.fullPathHash == IgniteStateHash
            || currentStateInfo.shortNameHash == IgniteHash)
        {
            stateInfo = currentStateInfo;
            return true;
        }

        return false;
    }

    private void CompleteProgressGauge()
    {
        if (_progressGauge == null)
        {
            return;
        }

        _progressGauge.Complete();
        _progressGauge = null;
    }

    private void OnDestroy()
    {
        if (_progressGauge != null)
        {
            _progressGauge.HideImmediate();
            _progressGauge = null;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _explosionRadius);
    }
}
