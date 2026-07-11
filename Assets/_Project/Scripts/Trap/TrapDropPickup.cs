using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class TrapDropPickup : MonoBehaviour
{
    private static readonly List<TrapDropPickup> _activePickupList = new();

    [Header("Pickup")]
    [Min(0f)] [SerializeField] private float _pickupDelay = 0.45f;
    [Min(0.1f)] [SerializeField] private float _attractionStartSpeed = 4f;
    [Min(0f)] [SerializeField] private float _attractionAcceleration = 18f;
    [Min(0.01f)] [SerializeField] private float _collectDistance = 0.25f;
    [Min(0f)] [SerializeField] private float _retryDelayWhenFull = 1f;
    [SerializeField] private FeedbackCue _collectFeedback;

    [Header("Visual")]
    [SerializeField] private TrapCategoryVisualSettings _categoryVisualSettings;
    [SerializeField] private Renderer _visualRenderer;
    [SerializeField] private Transform _visualTransform;
    [Tooltip("光の明るさ。高すぎるとBloomで色が白く見えます。")]
    [Min(0f)] [SerializeField] private float _emissionIntensity = 2f;
    [Min(0f)] [SerializeField] private float _pulseAmount = 0.12f;
    [Min(0f)] [SerializeField] private float _pulseSpeed = 4f;
    [Min(0f)] [SerializeField] private float _spinSpeed = 120f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Rigidbody _rigidbody;
    private SphereCollider _collider;
    private PlayerTrapCollector _collector;
    private TrapInstance _trapPrefab;
    private Vector3 _visualBaseScale;
    private float _pickupAvailableAt;
    private float _attractionSpeed;
    private bool _settleRequested;
    private bool _attractionEnabled = true;
    private float _attractionRangeOverrideSqr = -1f;
    private Color _glowColor = Color.white;

    public static IReadOnlyList<TrapDropPickup> ActivePickups => _activePickupList;
    public TrapInstance TrapPrefab => _trapPrefab;
    public bool IsAttracting => _collector != null;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        _collider = GetComponent<SphereCollider>();
        ApplyCollisionFilter();

        if (_visualTransform != null)
        {
            _visualBaseScale = _visualTransform.localScale;
        }

        ApplyGlowColor();
    }

    private void ApplyCollisionFilter()
    {
        int groundLayer = LayerMask.NameToLayer("Ground");

        if (groundLayer < 0)
        {
            return;
        }

        LayerMask excludedLayers = ~(1 << groundLayer);
        _rigidbody.excludeLayers = excludedLayers;
        _collider.excludeLayers = excludedLayers;
    }

    private void OnEnable()
    {
        foreach (TrapDropPickup other in _activePickupList)
        {
            if (other != null && other._collider != null)
            {
                Physics.IgnoreCollision(_collider, other._collider, true);
            }
        }

        _activePickupList.Add(this);
    }

    private void OnDisable()
    {
        _activePickupList.Remove(this);
    }

    public void Initialize(TrapInstance trapPrefab, Vector3 launchVelocity)
    {
        _trapPrefab = trapPrefab;
        _glowColor = _categoryVisualSettings != null
            ? _categoryVisualSettings.GetDropGlowColor(trapPrefab.Category)
            : Color.white;
        _pickupAvailableAt = Time.time + _pickupDelay;
        _settleRequested = false;
        _attractionEnabled = true;
        _attractionRangeOverrideSqr = -1f;
        _rigidbody.isKinematic = false;
        _rigidbody.linearVelocity = launchVelocity;
        ApplyGlowColor();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsAttracting)
        {
            return;
        }

        foreach (ContactPoint contact in collision.contacts)
        {
            if (Vector3.Dot(contact.normal, Vector3.up) >= 0.5f)
            {
                _settleRequested = true;
                return;
            }
        }
    }

    private void FixedUpdate()
    {
        if (!_settleRequested || IsAttracting)
        {
            return;
        }

        _settleRequested = false;
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
    }

    public bool CanBeginAttraction(Vector3 targetPosition, float attractionRangeSqr)
    {
        float effectiveRangeSqr = _attractionRangeOverrideSqr >= 0f
            ? _attractionRangeOverrideSqr
            : attractionRangeSqr;

        return _trapPrefab != null
            && _attractionEnabled
            && !IsAttracting
            && Time.time >= _pickupAvailableAt
            && (transform.position - targetPosition).sqrMagnitude <= effectiveRangeSqr;
    }

    public void SetAttractionEnabled(bool enabled)
    {
        _attractionEnabled = enabled;
    }

    public void SetAttractionRange(float range)
    {
        float safeRange = Mathf.Max(0.1f, range);
        _attractionRangeOverrideSqr = safeRange * safeRange;
    }

    public void BeginAttraction(PlayerTrapCollector collector)
    {
        if (collector == null || IsAttracting)
        {
            return;
        }

        _collector = collector;
        _attractionSpeed = _attractionStartSpeed;
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
        _collider.enabled = false;
    }

    private void Update()
    {
        AnimateVisual();

        if (_collector == null)
        {
            return;
        }

        Transform target = _collector.AttractionTarget;

        if (target == null)
        {
            CancelAttraction();
            return;
        }

        _attractionSpeed += _attractionAcceleration * Time.deltaTime;
        transform.position = Vector3.MoveTowards(
            transform.position,
            target.position,
            _attractionSpeed * Time.deltaTime
        );

        if ((transform.position - target.position).sqrMagnitude <= _collectDistance * _collectDistance)
        {
            if (_collector.TryCollect(this))
            {
                FeedbackPlayer.Play(_collectFeedback, transform.position, Vector3.up);
                Destroy(gameObject);
            }
            else
            {
                CancelAttraction();
            }
        }
    }

    private void CancelAttraction()
    {
        _collector = null;
        _pickupAvailableAt = Time.time + _retryDelayWhenFull;
        _settleRequested = false;
        _collider.enabled = true;
        _rigidbody.isKinematic = false;

        Vector2 away = Random.insideUnitCircle.normalized;
        _rigidbody.linearVelocity = new Vector3(away.x, 1.5f, away.y);
    }

    private void AnimateVisual()
    {
        if (_visualTransform == null)
        {
            return;
        }

        float pulse = 1f + Mathf.Sin(Time.time * _pulseSpeed) * _pulseAmount;
        _visualTransform.localScale = _visualBaseScale * pulse;
        _visualTransform.Rotate(Vector3.up, _spinSpeed * Time.deltaTime, Space.Self);
    }

    private void ApplyGlowColor()
    {
        if (_visualRenderer == null)
        {
            return;
        }

        MaterialPropertyBlock properties = new();
        _visualRenderer.GetPropertyBlock(properties);
        properties.SetColor(BaseColorId, _glowColor);
        properties.SetColor(EmissionColorId, _glowColor * _emissionIntensity);
        _visualRenderer.SetPropertyBlock(properties);
    }
}
