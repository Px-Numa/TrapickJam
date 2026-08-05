using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Collider))]
public class SpikeController : MonoBehaviour
{
    [Header("Damage")]
    [FormerlySerializedAs("_damage")]
    [SerializeField, Min(1)] private int _enemyDamage = 20;
    [SerializeField, Min(1)] private int _playerDamage = 2;

    [Header("Enemy Launch")]
    [SerializeField, Min(0f)] private float _launchDistance = 2.5f;
    [SerializeField, Min(0.01f)] private float _launchDuration = 0.35f;
    [SerializeField, Min(0f)] private float _launchVerticalSpeed = 3.5f;
    [SerializeField, Min(0f)] private float _launchMinAirTime = 0.15f;

    [Header("Feedback")]
    [SerializeField] private FeedbackCue _hitFeedback;

    private Collider _triggerCollider;

    private void Awake()
    {
        _triggerCollider = GetComponent<Collider>();
        _triggerCollider.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        EnemyController enemy =
            other.GetComponentInParent<EnemyController>();

        if (enemy != null)
        {
            LaunchEnemy(enemy);

            enemy.ComboTracker?.IncrementCombo();

            int combo = enemy.ComboTracker != null
                ? enemy.ComboTracker.CurrentCombo
                : 1;

            if (_hitFeedback != null)
            {
                enemy.SuppressNextDamageFeedback();
            }

            // コンボ倍率は TakeDamage 側の共通テーブルへ一本化した。
            // 以前ここで行っていた damage = _enemyDamage * combo の線形倍率は撤廃している。
            enemy.TakeDamage(_enemyDamage, null, combo);
            PlayHitFeedback(enemy.transform.position, combo);
            return;
        }

        PlayerHealth playerHealth =
            other.GetComponentInParent<PlayerHealth>();

        if (playerHealth != null)
        {
            DamagePlayer(playerHealth);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        PlayerHealth playerHealth =
        other.GetComponentInParent<PlayerHealth>();

        if (playerHealth == null)
        {
            return;
        }

        DamagePlayer(playerHealth);
    }

    private void DamagePlayer(PlayerHealth playerHealth)
    {
        int hpBeforeDamage = playerHealth.CurrentHp;

        playerHealth.TakeDamage(_playerDamage);

        if (playerHealth.CurrentHp < hpBeforeDamage)
        {
            PlayHitFeedback(playerHealth.transform.position);
        }
    }

    private void PlayHitFeedback(Vector3 hitPosition, int combo = 0)
    {
        Vector3 hitDirection =
            hitPosition - _triggerCollider.bounds.center;

        hitDirection.y = 0f;

        if (hitDirection.sqrMagnitude <= 0.001f)
        {
            hitDirection = transform.forward;
            hitDirection.y = 0f;
        }

        if (hitDirection.sqrMagnitude > 0.001f)
        {
            hitDirection.Normalize();
        }
        else
        {
            hitDirection = Vector3.forward;
        }

        FeedbackPlayer.Play(
            _hitFeedback,
            hitPosition,
            hitDirection,
            combo
        );
    }

    private void LaunchEnemy(EnemyController enemy)
    {
        Vector3 spikeCenter = _triggerCollider.bounds.center;
        Vector3 launchDirection =
            enemy.transform.position - spikeCenter;

        launchDirection.y = 0f;

        if (launchDirection.sqrMagnitude <= 0.001f)
        {
            launchDirection = transform.forward;
            launchDirection.y = 0f;
        }

        launchDirection.Normalize();

        float launchDuration =
            Mathf.Max(0.01f, _launchDuration);

        float horizontalSpeed =
            2f * _launchDistance / launchDuration;

        float deceleration =
            horizontalSpeed / launchDuration;

        Vector3 initialVelocity =
            launchDirection * horizontalSpeed
            + Vector3.up * 0f;

        LaunchMovement movement = new LaunchMovement(
            initialVelocity,
            deceleration,
            0f
        );

        enemy.BeginExternalMovement(
            movement,
            _launchMinAirTime,
            fallDamageFromTrap: false
        );
    }
}
