using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(SphereCollider))]
public sealed class ElectricTrap : MonoBehaviour, ITrapArmingTarget
{
    private enum State { Idle, Charging, Discharging, Cooldown, Ready }

    [Header("Detection")]
    [SerializeField, Min(0.1f)] private float _detectionRadius = 3f;
    [SerializeField, Min(0.1f)] private float _pickupRadius = 0.5f;
    [SerializeField] private LayerMask _enemyLayers = 1 << 8;
    [SerializeField] private bool _showDetectionRange = true;
    [SerializeField] private Color _detectionRangeColor = new Color(0.1f, 0.7f, 1f, 0.7f);
    [SerializeField, Min(0.005f)] private float _detectionRangeWidth = 0.045f;
    [SerializeField, Min(0f)] private float _chargeDuration = 0.65f;
    [SerializeField, Min(0f)] private float _dischargeDuration = 0.35f;
    [SerializeField, Min(0.1f)] private float _cooldownDuration = 5f;
    [SerializeField, Min(0f)] private float _readyDuration = 0.8f;

    [Header("Normal hit")]
    [SerializeField, Min(0)] private int _damage = 18;
    [SerializeField, Min(0f)] private float _stunDuration = 0.8f;

    [Header("Element")]
    [SerializeField] private ElementDefinition _electricElement;
    [SerializeField] private ElementDefinition _waterElement;

    [Header("Visuals")]
    [SerializeField] private Animator _animator;
    [SerializeField, Min(0.01f)] private float _chargeAnimationReferenceDuration = 0.65f;
    [SerializeField] private ParticleSystem _normalDischargeEffect;
    [SerializeField] private ParticleSystem _waterDischargeEffect;
    [SerializeField] private Light _warningLight;
    [SerializeField] private Color _readyColor = new Color(0.1f, 0.65f, 1f);
    [SerializeField] private Color _cooldownColor = new Color(1f, 0.25f, 0.03f);

    [Header("Cooldown Gauge")]
    [FormerlySerializedAs("_chargeGaugePrefab")]
    [SerializeField] private CircularProgressGauge _cooldownGaugePrefab;
    [FormerlySerializedAs("_chargeGaugeTarget")]
    [SerializeField] private Transform _cooldownGaugeTarget;
    [FormerlySerializedAs("_chargeGaugeStyle")]
    [SerializeField] private CircularProgressGaugeStyle _cooldownGaugeStyle =
        CircularProgressGaugeStyle.ElectricCooldown();

    private static readonly int StateHash = Animator.StringToHash("State");
    private readonly Collider[] _overlaps = new Collider[64];
    private readonly HashSet<EnemyController> _targets = new HashSet<EnemyController>();
    private SphereCollider _sensor;
    private TrapInstance _trapInstance;
    private State _state;
    private bool _armed;
    private Coroutine _cycle;
    private CircularProgressGauge _cooldownGauge;
    private float _nextDetectionTime;
    private LineRenderer _detectionRangeVisual;

    public bool IsReady => _armed && _state == State.Idle;

    private void Awake()
    {
        _sensor = GetComponent<SphereCollider>();
        _sensor.isTrigger = true;
        // This collider belongs to the Trap layer and is therefore used for pickup.
        // Enemy detection itself uses OverlapSphereNonAlloc with _detectionRadius.
        _sensor.radius = _pickupRadius;
        _trapInstance = GetComponentInParent<TrapInstance>();
        // Prefabs without the common placement-delay component must be ready immediately.
        // When TrapArmingState exists it explicitly enables this trap after its delay.
        _armed = GetComponent<TrapArmingState>() == null;
        CreateDetectionRangeVisual();
        SetState(State.Idle);
    }

    private void Update()
    {
        if (IsReady && Time.time >= _nextDetectionTime)
        {
            _nextDetectionTime = Time.time + 0.1f;
            DetectAlreadyOverlappingEnemy();
        }
    }

    private void OnValidate()
    {
        SphereCollider sensor = GetComponent<SphereCollider>();
        if (sensor != null)
        {
            sensor.isTrigger = true;
            sensor.radius = _pickupRadius;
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
        yield return new WaitForSeconds(_chargeDuration);

        bool hasWetTarget = CollectTargetsAndCheckWet();
        SetState(State.Discharging, hasWetTarget);
        ApplyDischarge();
        yield return new WaitForSeconds(_dischargeDuration);

        SetState(State.Cooldown);
        StartCooldownGauge();
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, _cooldownDuration);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _cooldownGauge?.SetProgress(elapsed / duration);
            yield return null;
        }
        CompleteCooldownGauge();

        SetState(State.Ready);
        yield return new WaitForSeconds(_readyDuration);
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
        ElementalHitContext hitContext = new ElementalHitContext(
            _damage,
            0,
            true,
            _electricElement);

        foreach (EnemyController enemy in _targets)
        {
            if (enemy == null
                || enemy.IsDead
                || hitContext.HasReacted(enemy))
            {
                continue;
            }

            bool wet = IsWet(enemy);
            ApplyElectricHit(enemy, wet, hitContext);
            anyWet |= wet;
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

    private void ApplyElectricHit(
        EnemyController enemy,
        bool wet,
        ElementalHitContext hitContext)
    {
        if (enemy == null || enemy.IsDead)
        {
            return;
        }

        enemy.ComboTracker?.IncrementCombo();
        int combo = enemy.ComboTracker != null ? enemy.ComboTracker.CurrentCombo : 0;
        enemy.TakeDamage(
            _damage,
            _electricElement,
            combo,
            fromTrap: true,
            hitContext);
        if (!enemy.IsDead && !wet)
        {
            enemy.ApplyStun(_stunDuration);
        }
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
        bool pickupBlocked = state != State.Idle;
        _trapInstance?.SetPickupBlocked(pickupBlocked);
        if (_animator != null)
        {
            int animatorState;
            if (state == State.Discharging)
            {
                animatorState = waterDischarge ? 3 : 2;
            }
            else if (state == State.Cooldown)
            {
                animatorState = 4;
            }
            else if (state == State.Ready)
            {
                animatorState = 5;
            }
            else
            {
                animatorState = (int)state;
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

    private void OnDisable()
    {
        if (_cycle != null)
        {
            StopCoroutine(_cycle);
            _cycle = null;
        }
        CancelCooldownGauge();
        SetState(State.Idle);
    }

    private void OnDestroy()
    {
        if (_detectionRangeVisual != null && _detectionRangeVisual.material != null)
        {
            Destroy(_detectionRangeVisual.material);
        }
    }

    private void StartCooldownGauge()
    {
        CancelCooldownGauge();
        Transform target = _cooldownGaugeTarget != null ? _cooldownGaugeTarget : transform;
        if (_cooldownGaugeStyle == null)
        {
            _cooldownGaugeStyle = CircularProgressGaugeStyle.ElectricCooldown();
        }
        _cooldownGaugeStyle.EnsureMinimumVisibility(1.2f, 104f);
        _cooldownGauge = CircularProgressGauge.Create(
            target, _cooldownGaugeStyle, _cooldownGaugePrefab);
    }

    private void CompleteCooldownGauge()
    {
        if (_cooldownGauge == null)
        {
            return;
        }
        _cooldownGauge.Complete();
        _cooldownGauge = null;
    }

    private void CancelCooldownGauge()
    {
        if (_cooldownGauge == null)
        {
            return;
        }
        _cooldownGauge.Cancel();
        _cooldownGauge = null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.15f, 0.65f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, _detectionRadius);
    }
}
