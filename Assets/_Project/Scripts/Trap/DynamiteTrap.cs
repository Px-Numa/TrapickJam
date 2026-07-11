using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DynamiteTrap : MonoBehaviour
{
    [SerializeField] private int _damage = 100;
    [SerializeField] private float _explosionRadius = 3f;
    [SerializeField] private float _launchDistance = 3f;
    [SerializeField] private float _igniteDelayAfterPlaced = 0.5f;
    [SerializeField] private Animator _animator;
    [SerializeField] private FeedbackCue _explosionFeedback;

    private TrapInstance _trapInstance;
    private Collider _triggerCollider;
    private Renderer[] _renderers;
    private Coroutine _blinkCoroutine;
    private float _placedTime;
    private bool _isIgnited;
    private bool _hasExploded;

    private const float LaunchDuration = 0.45f;
    private const float LaunchVerticalSpeed = 6f;
    private const float LaunchMinAirTime = 0.15f;

    private static readonly int IgniteHash = Animator.StringToHash("Ignite");

    private void Awake()
    {
        _placedTime = Time.time;
        _trapInstance = GetComponentInParent<TrapInstance>();
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
        _renderers = GetComponentsInChildren<Renderer>();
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _explosionRadius);
    }
}
