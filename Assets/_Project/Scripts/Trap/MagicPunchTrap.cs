using System.Collections;
using UnityEngine;

// 壁の魔法陣から拳を発射する使い切りトラップ。
// Prefab の +Z（transform.forward）が壁の外向き・攻撃方向になる。
public sealed class MagicPunchTrap : MonoBehaviour
{
    private static readonly int FireHash = Animator.StringToHash("MagicPunch_Fire");

    // セットアップが生成するアニメーションの基準速度（5mを5フレームで移動）。
    private const float AuthoredPunchSpeed = 30f;
    private const float AuthoredWindupDuration = 3f / 30f;
    private const float AuthoredClipDuration = 15f / 30f;

    [Header("Combat")]
    [SerializeField, Min(0)] private int _damage = 2;
    [SerializeField, Min(0f)] private float _stunDuration = 1.5f;
    [SerializeField, Min(0.01f)] private float _punchSpeed = 30f;
    [SerializeField, Min(0f)] private float _enemyLaunchSpeed = 14f;
    [SerializeField, Min(0f)] private float _launchVerticalSpeed = 1.5f;
    [SerializeField, Min(0f)] private float _launchDeceleration = 8f;
    [SerializeField, Min(0f)] private float _minAirTime = 0.15f;

    [Header("Detection / Damage Range")]
    [SerializeField, Min(0.1f)] private float _attackDistance = 5f;
    [SerializeField, Min(0f)] private float _sensorStartOffset = 0.3f;
    [SerializeField, Min(0.1f)] private float _areaWidth = 1.6f;
    [SerializeField, Min(0.1f)] private float _areaHeight = 2.2f;

    [Header("Activation")]
    // 設置直後の発動防止は、全トラップ共通の設置ディレイ（TrapArmingState）へ一本化した。
    // ディレイ中は MagicPunchSensorRelay が無効化されるため、ここでの時間判定は不要。
    [SerializeField, Min(0f)] private float _postFirePadding = 0.05f;
    [SerializeField] private BoxCollider _sensorCollider;

    [Header("Visual")]
    [SerializeField] private Animator _animator;
    [SerializeField] private GameObject _storedArmVisual;
    [SerializeField] private GameObject _detectionLineVisual;
    [SerializeField] private FeedbackCue _hitFeedback;

    private TrapInstance _trapInstance;
    private Collider _pickupCollider;
    private bool _hasFired;

    private void Awake()
    {
        _trapInstance = GetComponent<TrapInstance>();
        _pickupCollider = GetComponent<Collider>();

        if (_sensorCollider != null)
        {
            _sensorCollider.isTrigger = true;
        }

        ApplyDimensions();

        // 仮モデルや後から差し替えるFBXの収納腕は、発動まで描画しない。
        if (_storedArmVisual != null)
        {
            _storedArmVisual.SetActive(false);
        }
    }

    public void OnSensorDetected(Collider other)
    {
        if (_hasFired)
        {
            return;
        }

        EnemyController enemy = other.GetComponentInParent<EnemyController>();
        if (enemy == null)
        {
            return;
        }

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f) forward = transform.forward.normalized;
        float targetDistance = Mathf.Clamp(
            Vector3.Dot(enemy.transform.position - transform.position, forward),
            _sensorStartOffset,
            _attackDistance);

        _hasFired = true;
        if (_sensorCollider != null) _sensorCollider.enabled = false;
        if (_pickupCollider != null) _pickupCollider.enabled = false;
        if (_detectionLineVisual != null) _detectionLineVisual.SetActive(false);
        if (_storedArmVisual != null) _storedArmVisual.SetActive(true);

        if (_animator != null)
        {
            _animator.speed = _punchSpeed / AuthoredPunchSpeed;
            _animator.Play(FireHash, 0, 0f);
        }

        if (_trapInstance != null)
        {
            _trapInstance.SetPickupHighlighted(false, null);
            _trapInstance.InitializeSourcePrefab(null);
        }

        StartCoroutine(FireSequence(enemy, forward, targetDistance));
    }

    private IEnumerator FireSequence(EnemyController enemy, Vector3 forward, float targetDistance)
    {
        float speedRatio = _punchSpeed / AuthoredPunchSpeed;
        float windup = AuthoredWindupDuration / speedRatio;
        float travelTime = targetDistance / _punchSpeed;
        yield return new WaitForSeconds(windup + travelTime);

        // 発動時点でSensorArea内にいた敵へ、拳がその距離へ到達した瞬間に命中させる。
        // 壁の設置高さと敵Collider中心の差による二重判定は行わない。
        if (enemy != null)
        {
            Vector3 centerLinePosition = transform.position + forward * targetDistance;
            centerLinePosition.y = enemy.transform.position.y;
            enemy.WarpTo(centerLinePosition);

            Vector3 velocity = forward * _enemyLaunchSpeed + Vector3.up * _launchVerticalSpeed;
            enemy.BeginExternalMovement(new LaunchMovement(velocity, _launchDeceleration, 0f), _minAirTime);
            enemy.ComboTracker?.IncrementCombo();
            int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
            if (_hitFeedback != null) enemy.SuppressNextDamageFeedback();
            bool damageApplied = enemy.TakeDamage(
                _damage,
                null,
                combo,
                fromTrap: true
            );
            if (!damageApplied && _hitFeedback != null)
            {
                enemy.ConsumeSuppressNextDamageFeedback();
            }
            enemy.ReserveStun(_stunDuration);

            if (damageApplied && _hitFeedback != null)
            {
                FeedbackPlayer.Play(_hitFeedback, enemy.transform.position, forward, combo);
            }
        }

        float elapsed = windup + travelTime;
        float clipDuration = AuthoredClipDuration / speedRatio;
        yield return new WaitForSeconds(Mathf.Max(0f, clipDuration - elapsed) + _postFirePadding);

        // 往復アニメーションで魔法陣内へ戻った腕を先に消し、その後トラップ全体を削除する。
        if (_storedArmVisual != null) _storedArmVisual.SetActive(false);
        _trapInstance?.Collect();
    }

    private void ApplyDimensions()
    {
        float start = Mathf.Clamp(_sensorStartOffset, 0f, _attackDistance - 0.01f);
        float length = Mathf.Max(0.01f, _attackDistance - start);

        if (_sensorCollider != null)
        {
            _sensorCollider.center = new Vector3(0f, 0f, start + length * 0.5f);
            _sensorCollider.size = new Vector3(_areaWidth, _areaHeight, length);
        }

        if (_detectionLineVisual != null)
        {
            int count = _detectionLineVisual.transform.childCount;
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : i / (float)(count - 1);
                Transform dash = _detectionLineVisual.transform.GetChild(i);
                Vector3 position = dash.localPosition;
                position.z = Mathf.Lerp(start, _attackDistance, t);
                dash.localPosition = position;
            }
        }
    }

    private void OnValidate()
    {
        ApplyDimensions();
    }
}
