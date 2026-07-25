using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public sealed class ElectricTrap : MonoBehaviour, ITrapArmingTarget
{
    private enum State { Idle, Charging, Discharging, Cooldown }

    [Header("Detection")]
    [SerializeField, Min(0.1f)] private float _detectionRadius = 3f;
    [SerializeField] private LayerMask _enemyLayers = 1 << 8;
    [SerializeField] private bool _showDetectionRange = true;
    [SerializeField] private Color _detectionRangeColor = new Color(0.1f, 0.7f, 1f, 0.7f);
    [SerializeField, Min(0.005f)] private float _detectionRangeWidth = 0.045f;
    [SerializeField, Min(0f)] private float _chargeDuration = 0.65f;
    [SerializeField, Min(0f)] private float _dischargeDuration = 0.35f;
    [SerializeField, Min(0.1f)] private float _cooldownDuration = 5f;

    [Header("Normal hit")]
    [SerializeField, Min(0)] private int _damage = 18;
    [SerializeField, Min(0f)] private float _stunDuration = 0.8f;

    [Header("Wet bonus")]
    [SerializeField] private ElementDefinition _waterElement;
    [SerializeField, Min(0)] private int _wetBonusDamage = 22;
    [SerializeField, Min(0f)] private float _wetBonusStunDuration = 1.2f;
    [SerializeField, Min(1)] private int _maxChainTargets = 4;
    [SerializeField, Min(0.1f)] private float _chainDistance = 4f;

    [Header("Visuals")]
    [SerializeField] private Animator _animator;
    [SerializeField, Min(0.01f)] private float _chargeAnimationReferenceDuration = 0.65f;
    [SerializeField] private Transform _rotationRing;
    [SerializeField] private Transform _electrodes;
    [SerializeField] private ParticleSystem _normalDischargeEffect;
    [SerializeField] private ParticleSystem _waterDischargeEffect;
    [SerializeField] private Light _warningLight;
    [SerializeField] private Color _readyColor = new Color(0.1f, 0.65f, 1f);
    [SerializeField] private Color _cooldownColor = new Color(1f, 0.25f, 0.03f);

    [Header("Charge Gauge")]
    [SerializeField] private CircularProgressGauge _chargeGaugePrefab;
    [SerializeField] private Transform _chargeGaugeTarget;
    [SerializeField] private CircularProgressGaugeStyle _chargeGaugeStyle =
        CircularProgressGaugeStyle.ElectricCharge();

    private static readonly int StateHash = Animator.StringToHash("State");
    private readonly Collider[] _overlaps = new Collider[64];
    private readonly HashSet<EnemyController> _targets = new HashSet<EnemyController>();
    private readonly HashSet<EnemyController> _hitThisDischarge = new HashSet<EnemyController>();
    private readonly List<EnemyController> _wetChainOrigins = new List<EnemyController>();
    private SphereCollider _sensor;
    private TrapInstance _trapInstance;
    private State _state;
    private bool _armed;
    private Coroutine _cycle;
    private CircularProgressGauge _chargeGauge;
    private Vector3 _electrodesBaseScale = Vector3.one;
    private float _stateElapsed;
    private float _visualRotation;
    private float _nextDetectionTime;
    private LineRenderer _detectionRangeVisual;

    public bool IsReady => _armed && _state == State.Idle;

    private void Awake()
    {
        _sensor = GetComponent<SphereCollider>();
        _sensor.isTrigger = true;
        _sensor.radius = _detectionRadius;
        _trapInstance = GetComponentInParent<TrapInstance>();
        // Prefabs without the common placement-delay component must be ready immediately.
        // When TrapArmingState exists it explicitly enables this trap after its delay.
        _armed = GetComponent<TrapArmingState>() == null;
        ResolveAnimatedParts();
        CreateDetectionRangeVisual();
        SetState(State.Idle);
    }

    private void Update()
    {
        _stateElapsed += Time.deltaTime;
        if (IsReady && Time.time >= _nextDetectionTime)
        {
            _nextDetectionTime = Time.time + 0.1f;
            DetectAlreadyOverlappingEnemy();
        }
    }

    private void LateUpdate()
    {
        AnimateParts();
    }

    private void OnValidate()
    {
        SphereCollider sensor = GetComponent<SphereCollider>();
        if (sensor != null)
        {
            sensor.isTrigger = true;
            sensor.radius = _detectionRadius;
        }
    }

    public void SetTrapArmed(bool armed)
    {
        _armed = armed;
        enabled = armed;
        if (armed && _state == State.Idle)
        {
            DetectAlreadyOverlappingEnemy();
        }
    }

    public void ForceActivateForOverlappingEnemy(Collider enemyCollider)
    {
        TryBeginCharge(enemyCollider != null
            ? enemyCollider.GetComponentInParent<EnemyController>()
            : null);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryBeginCharge(other.GetComponentInParent<EnemyController>());
    }

    private void TryBeginCharge(EnemyController enemy)
    {
        if (!IsReady || enemy == null || enemy.IsDead)
        {
            return;
        }

        _cycle = StartCoroutine(ActivationCycle());
    }

    private IEnumerator ActivationCycle()
    {
        SetState(State.Charging);
        StartChargeGauge();

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, _chargeDuration);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _chargeGauge?.SetProgress(elapsed / duration);
            yield return null;
        }

        bool hasWetTarget = CollectTargetsAndCheckWet();
        CompleteChargeGauge();
        SetState(State.Discharging, hasWetTarget);
        ApplyDischarge();
        yield return new WaitForSeconds(_dischargeDuration);

        SetState(State.Cooldown);
        yield return new WaitForSeconds(_cooldownDuration);

        SetState(State.Idle);
        _cycle = null;
        DetectAlreadyOverlappingEnemy();
    }

    private bool CollectTargetsAndCheckWet()
    {
        _targets.Clear();
        int count = Physics.OverlapSphereNonAlloc(
            transform.position, _detectionRadius, _overlaps, _enemyLayers,
            QueryTriggerInteraction.Collide);
        bool hasWetTarget = false;
        for (int i = 0; i < count; i++)
        {
            EnemyController enemy = _overlaps[i].GetComponentInParent<EnemyController>();
            if (enemy == null || enemy.IsDead || !_targets.Add(enemy))
            {
                continue;
            }

            EnemyElementStatus status = enemy.GetComponent<EnemyElementStatus>();
            hasWetTarget |= status != null && status.CurrentElement == _waterElement;
        }
        return hasWetTarget;
    }

    private void ApplyDischarge()
    {
        // Re-sample at the actual discharge moment so enemies can enter/leave while charging.
        CollectTargetsAndCheckWet();
        bool anyWet = false;
        _hitThisDischarge.Clear();
        _wetChainOrigins.Clear();

        foreach (EnemyController enemy in _targets)
        {
            if (enemy == null || enemy.IsDead)
            {
                continue;
            }

            bool wet = IsWet(enemy);
            _hitThisDischarge.Add(enemy);
            ApplyElectricHit(enemy, wet);
            if (wet)
            {
                _wetChainOrigins.Add(enemy);
            }
            anyWet |= wet;
        }

        int shockedWetTargets = _wetChainOrigins.Count;
        for (int i = 0; i < _wetChainOrigins.Count && shockedWetTargets < _maxChainTargets; i++)
        {
            EnemyController origin = _wetChainOrigins[i];
            EnemyController next = FindNearestWetChainTarget(origin);
            if (next == null)
            {
                continue;
            }

            _hitThisDischarge.Add(next);
            _wetChainOrigins.Add(next);
            ApplyElectricHit(next, true);
            shockedWetTargets++;
            anyWet = true;
        }

        ParticleSystem effect = anyWet ? _waterDischargeEffect : _normalDischargeEffect;
        if (effect != null)
        {
            effect.Play(true);
        }
    }

    private bool IsWet(EnemyController enemy)
    {
        EnemyElementStatus status = enemy != null ? enemy.GetComponent<EnemyElementStatus>() : null;
        return status != null && status.CurrentElement == _waterElement;
    }

    private void ApplyElectricHit(EnemyController enemy, bool wet)
    {
        if (enemy == null || enemy.IsDead)
        {
            return;
        }

        EnemyElementStatus status = enemy.GetComponent<EnemyElementStatus>();
        int damage = _damage + (wet ? _wetBonusDamage : 0);
        float stun = _stunDuration + (wet ? _wetBonusStunDuration : 0f);
        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        enemy.TakeDamage(damage, null, combo, fromTrap: true);
        if (!enemy.IsDead)
        {
            enemy.ApplyStun(stun);
        }

        // Water is consumed after shock damage and stun have been resolved.
        if (wet)
        {
            status?.TryConsume(_waterElement);
        }
    }

    private EnemyController FindNearestWetChainTarget(EnemyController origin)
    {
        if (origin == null)
        {
            return null;
        }

        int count = Physics.OverlapSphereNonAlloc(
            origin.transform.position,
            _chainDistance,
            _overlaps,
            _enemyLayers,
            QueryTriggerInteraction.Collide);
        EnemyController nearest = null;
        float nearestSqrDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            EnemyController candidate = _overlaps[i].GetComponentInParent<EnemyController>();
            if (candidate == null
                || candidate.IsDead
                || _hitThisDischarge.Contains(candidate)
                || !IsWet(candidate))
            {
                continue;
            }

            float sqrDistance = (candidate.transform.position - origin.transform.position).sqrMagnitude;
            if (sqrDistance < nearestSqrDistance)
            {
                nearest = candidate;
                nearestSqrDistance = sqrDistance;
            }
        }
        return nearest;
    }

    private void DetectAlreadyOverlappingEnemy()
    {
        if (!IsReady)
        {
            return;
        }

        int count = Physics.OverlapSphereNonAlloc(
            transform.position, _detectionRadius, _overlaps, _enemyLayers,
            QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            EnemyController enemy = _overlaps[i].GetComponentInParent<EnemyController>();
            if (enemy != null && !enemy.IsDead)
            {
                TryBeginCharge(enemy);
                return;
            }
        }
    }

    private void SetState(State state, bool waterDischarge = false)
    {
        _state = state;
        _stateElapsed = 0f;
        bool pickupBlocked = state != State.Idle;
        _trapInstance?.SetPickupBlocked(pickupBlocked);
        if (_animator != null)
        {
            int animatorState;
            if (state == State.Discharging)
            {
                animatorState = waterDischarge ? 3 : 2;
            }
            else
            {
                animatorState = state == State.Cooldown ? 4 : (int)state;
            }
            _animator.speed = state == State.Charging
                ? Mathf.Max(0.01f, _chargeAnimationReferenceDuration) / Mathf.Max(0.01f, _chargeDuration)
                : 1f;
            _animator.SetInteger(StateHash, animatorState);
        }
        if (_warningLight != null)
        {
            _warningLight.color = state == State.Cooldown ? _cooldownColor : _readyColor;
            _warningLight.enabled = state != State.Discharging;
        }
        UpdateDetectionRangeColor();
    }

    private void CreateDetectionRangeVisual()
    {
        if (!_showDetectionRange)
        {
            return;
        }

        const int segmentCount = 64;
        GameObject visual = new GameObject("DetectionRange");
        visual.transform.SetParent(transform, false);
        float floorOffset = _trapInstance != null ? -_trapInstance.HalfExtents.y + 0.035f : 0.035f;
        visual.transform.localPosition = new Vector3(0f, floorOffset, 0f);

        _detectionRangeVisual = visual.AddComponent<LineRenderer>();
        _detectionRangeVisual.useWorldSpace = false;
        _detectionRangeVisual.loop = true;
        _detectionRangeVisual.positionCount = segmentCount;
        _detectionRangeVisual.startWidth = _detectionRangeWidth;
        _detectionRangeVisual.endWidth = _detectionRangeWidth;
        _detectionRangeVisual.numCornerVertices = 2;
        _detectionRangeVisual.numCapVertices = 2;
        _detectionRangeVisual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _detectionRangeVisual.receiveShadows = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            _detectionRangeVisual.material = new Material(shader);
        }

        for (int i = 0; i < segmentCount; i++)
        {
            float angle = i * Mathf.PI * 2f / segmentCount;
            _detectionRangeVisual.SetPosition(
                i,
                new Vector3(Mathf.Cos(angle) * _detectionRadius, 0f, Mathf.Sin(angle) * _detectionRadius)
            );
        }
        UpdateDetectionRangeColor();
    }

    private void UpdateDetectionRangeColor()
    {
        if (_detectionRangeVisual == null)
        {
            return;
        }

        Color color = _detectionRangeColor;
        if (_state == State.Charging)
        {
            color = new Color(1f, 0.82f, 0.12f, 0.95f);
        }
        else if (_state == State.Cooldown)
        {
            color = new Color(1f, 0.22f, 0.04f, 0.38f);
        }
        _detectionRangeVisual.startColor = color;
        _detectionRangeVisual.endColor = color;
    }

    private void ResolveAnimatedParts()
    {
        Transform model = transform.Find("ElectricTrapModel");
        if (model == null)
        {
            return;
        }

        if (_rotationRing == null)
        {
            _rotationRing = model.Find("RotationRing");
        }
        if (_electrodes == null)
        {
            _electrodes = model.Find("Electrodes");
        }
        if (_electrodes != null)
        {
            _electrodesBaseScale = _electrodes.localScale;
        }
    }

    private void AnimateParts()
    {
        if (_rotationRing == null || _electrodes == null)
        {
            ResolveAnimatedParts();
        }

        float speed;
        float pulse;
        switch (_state)
        {
            case State.Charging:
                float chargeT = Mathf.Clamp01(_stateElapsed / Mathf.Max(0.01f, _chargeDuration));
                speed = Mathf.Lerp(120f, 720f, chargeT);
                pulse = 1f + Mathf.Sin(_stateElapsed * Mathf.Lerp(10f, 32f, chargeT)) * (0.04f + chargeT * 0.12f);
                break;
            case State.Discharging:
                speed = 1080f;
                pulse = 1.25f + Mathf.Sin(_stateElapsed * 48f) * 0.12f;
                break;
            case State.Cooldown:
                speed = 25f;
                pulse = 0.88f + Mathf.Sin(_stateElapsed * 4f) * 0.025f;
                break;
            default:
                speed = 45f;
                pulse = 1f + Mathf.Sin(_stateElapsed * 3f) * 0.025f;
                break;
        }

        _visualRotation = Mathf.Repeat(_visualRotation + speed * Time.deltaTime, 360f);
        if (_rotationRing != null)
        {
            _rotationRing.localRotation = Quaternion.Euler(0f, _visualRotation, 0f);
        }
        if (_electrodes != null)
        {
            _electrodes.localScale = _electrodesBaseScale * pulse;
        }
    }

    private void OnDisable()
    {
        if (_cycle != null)
        {
            StopCoroutine(_cycle);
            _cycle = null;
        }
        CancelChargeGauge();
        SetState(State.Idle);
    }

    private void OnDestroy()
    {
        if (_detectionRangeVisual != null && _detectionRangeVisual.material != null)
        {
            Destroy(_detectionRangeVisual.material);
        }
    }

    private void StartChargeGauge()
    {
        CancelChargeGauge();
        Transform target = _chargeGaugeTarget != null ? _chargeGaugeTarget : transform;
        if (_chargeGaugeStyle == null)
        {
            _chargeGaugeStyle = CircularProgressGaugeStyle.ElectricCharge();
        }
        _chargeGaugeStyle.EnsureMinimumVisibility(1.2f, 104f);
        _chargeGauge = CircularProgressGauge.Create(target, _chargeGaugeStyle, _chargeGaugePrefab);
    }

    private void CompleteChargeGauge()
    {
        if (_chargeGauge == null)
        {
            return;
        }
        _chargeGauge.Complete();
        _chargeGauge = null;
    }

    private void CancelChargeGauge()
    {
        if (_chargeGauge == null)
        {
            return;
        }
        _chargeGauge.Cancel();
        _chargeGauge = null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.15f, 0.65f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _detectionRadius);
    }
}
