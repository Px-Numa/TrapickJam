using System.Collections;
using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(EnemyController))]
public class EnemySightSurpriseVFX : MonoBehaviour
{
    public event Action Played;
    public static event Action<EnemySightSurpriseVFX, bool>
        TrackingPlayerChanged;

    public bool IsTrackingPlayer => _isTrackingPlayer;
    public bool ContributesToTrackingAlert =>
        _contributesToTrackingAlert;
    public Texture2D IconTexture => _iconTexture;
    public Shader IconShader => _iconShader;
    public AudioClip AppearSound => _appearSound;

    [SerializeField] private bool _contributesToTrackingAlert;
    [SerializeField] private Texture2D _iconTexture;
    [SerializeField] private Shader _iconShader;
    [SerializeField] private Camera _targetCamera;
    [SerializeField, Min(0.001f)] private float _canvasScale = 0.015f;
    [SerializeField] private Vector2 _iconSize = new Vector2(96f, 96f);
    [SerializeField] private Color _outlineColor = new Color(1f, 0.96f, 0.72f, 1f);
    [SerializeField, Range(0f, 12f)] private float _outlineWidth = 5f;
    [SerializeField, Min(0f)] private float _topOffset = 0.35f;
    [SerializeField, Min(0f)] private float _extendHeight = 0.55f;
    [SerializeField, Min(0.01f)] private float _extendDuration = 0.32f;
    [SerializeField, Min(0.01f)] private float _holdDuration = 0.16f;
    [SerializeField, Min(0.01f)] private float _retractDuration = 0.44f;
    [SerializeField, Min(0f)] private float _retriggerCooldown = 0.45f;
    [Header("Sound")]
    [SerializeField] private AudioClip _appearSound;
    [SerializeField, Range(0f, 3f)] private float _appearSoundVolume = 1f;
    [SerializeField] private Vector3 _soundOffset = Vector3.zero;

    private EnemyController _enemy;
    private CharacterController _characterController;
    private Renderer[] _renderers;
    private CanvasGroup _canvasGroup;
    private RectTransform _effectRoot;
    private RawImage _iconImage;
    private Material _iconMaterial;
    private Coroutine _effectCoroutine;
    private bool _isTrackingPlayer;
    private float _lastTriggeredTime = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        TrackingPlayerChanged = null;
    }

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        _characterController = GetComponent<CharacterController>();
        CacheRenderers();
        CreateEffectView();
    }

    private void OnEnable()
    {
        SetTrackingPlayer(false);
    }

    private void OnDisable()
    {
        if (_effectCoroutine != null)
        {
            StopCoroutine(_effectCoroutine);
            _effectCoroutine = null;
        }

        SetEffectVisible(false);
        SetTrackingPlayer(false);
    }

    private void OnDestroy()
    {
        if (_effectRoot != null)
        {
            Destroy(_effectRoot.gameObject);
        }

        if (_iconMaterial != null)
        {
            Destroy(_iconMaterial);
        }
    }

    private void Update()
    {
        bool isPlayerDetected = _enemy != null && _enemy.IsPlayerInRange();
        if (_isTrackingPlayer)
        {
            SetTrackingPlayer(
                _enemy != null && _enemy.IsPlayerInChaseRange()
            );
            return;
        }

        if (!isPlayerDetected)
        {
            return;
        }

        SetTrackingPlayer(true);
        if (Time.time - _lastTriggeredTime >= _retriggerCooldown)
        {
            Play(GetTargetCamera());
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_isTrackingPlayer ||
            !other.GetComponentInParent<PlayerMovement>() ||
            _enemy == null ||
            !_enemy.IsPlayerInRange())
        {
            return;
        }

        SetTrackingPlayer(true);

        if (Time.time - _lastTriggeredTime < _retriggerCooldown)
        {
            return;
        }

        Play(GetTargetCamera());
    }

    public void PlayNow()
    {
        Play(GetTargetCamera());
    }

    private void SetTrackingPlayer(bool isTracking)
    {
        if (_isTrackingPlayer == isTracking)
        {
            return;
        }

        _isTrackingPlayer = isTracking;
        TrackingPlayerChanged?.Invoke(this, isTracking);
    }

    private void Play(Camera camera)
    {
        if (_iconTexture == null || _effectRoot == null)
        {
            return;
        }

        _lastTriggeredTime = Time.time;
        Played?.Invoke();
        PlayAppearSound();

        if (_effectCoroutine != null)
        {
            StopCoroutine(_effectCoroutine);
        }

        _effectCoroutine = StartCoroutine(EffectRoutine(camera));
    }

    private IEnumerator EffectRoutine(Camera camera)
    {
        SetEffectVisible(true);

        float elapsed = 0f;
        while (elapsed < _extendDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _extendDuration);
            float eased = EaseOutBack(t);
            ApplyEffectPose(camera, Mathf.Lerp(0f, _extendHeight, Mathf.Clamp01(eased)), new Vector2(1f, eased), 1f);
            yield return null;
        }

        ApplyEffectPose(camera, _extendHeight, Vector2.one, 1f);

        if (_holdDuration > 0f)
        {
            yield return new WaitForSeconds(_holdDuration);
        }

        elapsed = 0f;
        while (elapsed < _retractDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _retractDuration);
            float eased = t * t * (3f - 2f * t);
            float height = Mathf.Lerp(_extendHeight, 0f, eased);
            Vector2 scale = new Vector2(Mathf.Lerp(1f, 0.8f, eased), Mathf.Lerp(1f, 0.02f, eased));
            float alpha = 1f - eased;
            ApplyEffectPose(camera, height, scale, alpha);
            yield return null;
        }

        SetEffectVisible(false);
        _effectCoroutine = null;
    }

    private void ApplyEffectPose(Camera camera, float extraHeight, Vector2 scale, float alpha)
    {
        if (_effectRoot == null)
        {
            return;
        }

        _effectRoot.position = GetTopPoint() + Vector3.up * (_topOffset + extraHeight);
        if (camera != null)
        {
            _effectRoot.rotation = camera.transform.rotation;
        }

        _effectRoot.localScale = new Vector3(
            _canvasScale * Mathf.Max(0.001f, scale.x),
            _canvasScale * Mathf.Max(0.001f, scale.y),
            _canvasScale
        );

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = alpha;
        }
    }

    private void CreateEffectView()
    {
        GameObject root = new GameObject("EnemySightSurprise");

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 50;

        _canvasGroup = root.AddComponent<CanvasGroup>();
        _effectRoot = root.GetComponent<RectTransform>();
        _effectRoot.pivot = new Vector2(0.5f, 0f);
        _effectRoot.sizeDelta = _iconSize;
        _effectRoot.localScale = Vector3.one * _canvasScale;

        GameObject iconObject = new GameObject("BikkuriIcon");
        iconObject.transform.SetParent(root.transform, false);

        RectTransform iconRect = iconObject.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = _iconSize;

        _iconImage = iconObject.AddComponent<RawImage>();
        _iconImage.texture = _iconTexture;
        _iconImage.raycastTarget = false;

        Shader shader = _iconShader != null ? _iconShader : Shader.Find("TrapCollector/UIAlphaOutline");
        if (shader != null)
        {
            _iconMaterial = new Material(shader);
            _iconMaterial.SetColor("_OutlineColor", _outlineColor);
            _iconMaterial.SetFloat("_OutlineWidth", _outlineWidth);
            _iconImage.material = _iconMaterial;
        }

        SetEffectVisible(false);
    }

    private void SetEffectVisible(bool visible)
    {
        if (_effectRoot != null)
        {
            _effectRoot.gameObject.SetActive(visible);
        }
    }

    private Camera GetTargetCamera()
    {
        if (_targetCamera != null)
        {
            return _targetCamera;
        }

        _targetCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        return _targetCamera;
    }

    private void PlayAppearSound()
    {
        if (_appearSound == null || _appearSoundVolume <= 0f)
        {
            return;
        }

        Vector3 soundPosition = transform.position + _soundOffset;
        float remainingVolume = _appearSoundVolume;

        while (remainingVolume > 0f)
        {
            float layerVolume = Mathf.Min(remainingVolume, 1f);
            AudioSource.PlayClipAtPoint(_appearSound, soundPosition, layerVolume);
            remainingVolume -= layerVolume;
        }
    }

    private Vector3 GetTopPoint()
    {
        Bounds bounds = GetEnemyBounds();
        return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
    }

    private Bounds GetEnemyBounds()
    {
        bool hasBounds = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);

        if (_renderers != null)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer target = _renderers[i];
                if (target == null || !target.enabled || target is ParticleSystemRenderer)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = target.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(target.bounds);
                }
            }
        }

        if (hasBounds)
        {
            return bounds;
        }

        if (_characterController != null)
        {
            Vector3 center = transform.TransformPoint(_characterController.center);
            return new Bounds(center, new Vector3(
                _characterController.radius * 2f,
                _characterController.height,
                _characterController.radius * 2f
            ));
        }

        return new Bounds(transform.position, Vector3.one);
    }

    private void CacheRenderers()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }
}
