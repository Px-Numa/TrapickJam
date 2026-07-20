using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class PlayerFaceFeedback : MonoBehaviour
{
    public enum FaceState
    {
        Normal,
        Pinch,
        Damage,
        Defeat,
    }

    [Header("References")]
    [SerializeField] private Image _faceImage;
    [SerializeField] private RectTransform _shakeRoot;

    [Header("Sprites")]
    [SerializeField] private Sprite _normalSprite;
    [SerializeField] private Sprite _pinchSprite;
    [SerializeField] private Sprite _damageSprite;
    [SerializeField] private Sprite _defeatSprite;

    [Header("Layout")]
    [SerializeField] private Vector2 _screenMargin = new Vector2(18f, 18f);
    [SerializeField, Min(1f)] private float _diameter = 192f;
    [SerializeField] private Color _backgroundColor = new Color(0.08f, 0.08f, 0.1f, 0.72f);
    [SerializeField] private Color _pinchBackgroundColor = new Color(0.42f, 0.04f, 0.06f, 0.28f);
    [SerializeField] private Color _pinchPulseColor = new Color(0.72f, 0.07f, 0.08f, 0.42f);
    [SerializeField] private Color _defeatBackgroundColor = new Color(0.98f, 0.78f, 0.24f, 0.42f);
    [SerializeField] private Color _defeatFlashColor = new Color(1f, 0.96f, 0.64f, 0.82f);
    [SerializeField] private Color _ringColor = new Color(1f, 1f, 1f, 0.82f);
    [SerializeField, Min(0f)] private float _ringThickness = 5f;
    [SerializeField, Range(0.05f, 1f)] private float _pinchHpRatio = 0.5f;
    [SerializeField, Min(0.1f)] private float _pinchPulseHalfDuration = 0.55f;

    [Header("Damage Feedback")]
    [SerializeField, Min(0.05f)] private float _damageFaceDuration = 0.45f;
    [SerializeField, Min(0.05f)] private float _shakeDuration = 0.35f;
    [SerializeField, Min(0f)] private float _shakeStrength = 7f;
    [SerializeField, Min(1)] private int _shakeVibrato = 30;

    [Header("Defeat Feedback")]
    [SerializeField, Min(0.05f)] private float _defeatFaceDuration = 2f;
    [SerializeField, Min(0.01f)] private float _defeatFlashInDuration = 0.08f;
    [SerializeField, Min(0.01f)] private float _defeatFlashOutDuration = 0.34f;

    private PlayerHealth _playerHealth;
    private RectTransform _rectTransform;
    private MiniMapCircleGraphic _background;
    private Vector2 _basePosition;
    private Tween _shakeTween;
    private Tween _returnNormalTween;
    private Tween _pinchPulseTween;
    private Tween _backgroundFlashTween;
    private FaceState _currentState;
    private bool _isShowingTemporaryFace;

    private void Awake()
    {
        _rectTransform = (RectTransform)transform;
        _shakeRoot = _shakeRoot != null ? _shakeRoot : _rectTransform;

        ApplyLayout();
        EnsureGeneratedView();
        SetFace(FaceState.Normal, false);
    }

    private void Start()
    {
        _playerHealth = FindFirstObjectByType<PlayerHealth>();

        if (_playerHealth == null)
        {
            Debug.LogWarning("PlayerFaceFeedback: PlayerHealth was not found, so the face UI is hidden.", this);
            gameObject.SetActive(false);
            return;
        }

        _playerHealth.OnHealthChanged += RefreshBaseState;
        _playerHealth.OnDamaged += OnPlayerDamaged;
        EnemyController.OnAnyEnemyDied += OnAnyEnemyDied;
        RefreshBaseState();
    }

    private void OnDestroy()
    {
        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged -= RefreshBaseState;
            _playerHealth.OnDamaged -= OnPlayerDamaged;
        }

        EnemyController.OnAnyEnemyDied -= OnAnyEnemyDied;
        _shakeTween?.Kill();
        _returnNormalTween?.Kill();
        _pinchPulseTween?.Kill();
        _backgroundFlashTween?.Kill();
    }

    public void SetFace(FaceState state, bool restartTemporaryTimer = true)
    {
        _currentState = state;

        if (_faceImage != null)
        {
            _faceImage.sprite = GetSprite(state);
            _faceImage.enabled = _faceImage.sprite != null;
        }

        UpdateBackgroundFeedback(state);

        if (state == FaceState.Normal || !restartTemporaryTimer)
        {
            return;
        }

        _returnNormalTween?.Kill();
        _returnNormalTween = DOVirtual.DelayedCall(GetTemporaryDuration(state), () =>
            {
                _isShowingTemporaryFace = false;
                RefreshBaseState();
            })
            .SetLink(gameObject);
    }

    private void OnPlayerDamaged()
    {
        _isShowingTemporaryFace = true;
        SetFace(FaceState.Damage);

        if (_shakeRoot == null)
        {
            return;
        }

        _shakeTween?.Kill();
        _shakeRoot.anchoredPosition = _basePosition;
        _shakeTween = _shakeRoot.DOShakeAnchorPos(_shakeDuration, _shakeStrength, _shakeVibrato)
            .OnComplete(() => _shakeRoot.anchoredPosition = _basePosition)
            .SetLink(gameObject);
    }

    private void OnAnyEnemyDied(EnemyController enemy)
    {
        _isShowingTemporaryFace = true;
        SetFace(FaceState.Defeat);
    }

    private Sprite GetSprite(FaceState state)
    {
        return state switch
        {
            FaceState.Defeat => _defeatSprite != null ? _defeatSprite : _normalSprite,
            FaceState.Damage => _damageSprite,
            FaceState.Pinch => _pinchSprite != null ? _pinchSprite : _normalSprite,
            _ => _normalSprite,
        };
    }

    private float GetTemporaryDuration(FaceState state)
    {
        return state == FaceState.Defeat ? _defeatFaceDuration : _damageFaceDuration;
    }

    private void RefreshBaseState()
    {
        if (_isShowingTemporaryFace)
        {
            return;
        }

        SetFace(GetBaseFaceState(), false);
    }

    private FaceState GetBaseFaceState()
    {
        if (_playerHealth == null)
        {
            return FaceState.Normal;
        }

        return _playerHealth.HpRatio <= _pinchHpRatio ? FaceState.Pinch : FaceState.Normal;
    }

    private void UpdateBackgroundFeedback(FaceState state)
    {
        if (_background == null)
        {
            return;
        }

        if (state == FaceState.Pinch)
        {
            if (_pinchPulseTween == null)
            {
                _background.color = _pinchBackgroundColor;
                _pinchPulseTween = DOTween.To(
                        () => _background.color,
                        value => _background.color = value,
                        _pinchPulseColor,
                        _pinchPulseHalfDuration)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine)
                    .SetLink(gameObject);
            }

            return;
        }

        if (_pinchPulseTween != null)
        {
            _pinchPulseTween.Kill();
            _pinchPulseTween = null;
        }

        if (state == FaceState.Defeat)
        {
            PlayDefeatBackgroundFlash();
            return;
        }

        _backgroundFlashTween?.Kill();
        _background.color = state == FaceState.Damage ? _pinchPulseColor : _backgroundColor;
    }

    private void PlayDefeatBackgroundFlash()
    {
        _backgroundFlashTween?.Kill();
        _background.color = _defeatFlashColor;
        _backgroundFlashTween = DOTween.Sequence()
            .Append(DOTween.To(
                () => _background.color,
                value => _background.color = value,
                _defeatBackgroundColor,
                _defeatFlashInDuration))
            .Append(DOTween.To(
                () => _background.color,
                value => _background.color = value,
                _backgroundColor,
                _defeatFlashOutDuration))
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    private void ApplyLayout()
    {
        _rectTransform.anchorMin = new Vector2(0f, 1f);
        _rectTransform.anchorMax = new Vector2(0f, 1f);
        _rectTransform.pivot = new Vector2(0f, 1f);
        _rectTransform.sizeDelta = new Vector2(_diameter, _diameter);
        _rectTransform.anchoredPosition = new Vector2(_screenMargin.x, -_screenMargin.y);
        _basePosition = _rectTransform.anchoredPosition;
    }

    private void EnsureGeneratedView()
    {
        _background = GetOrAddComponent<MiniMapCircleGraphic>(gameObject);
        _background.color = _backgroundColor;
        _background.Thickness = 0f;
        _background.raycastTarget = false;

        Mask mask = GetOrAddComponent<Mask>(gameObject);
        mask.showMaskGraphic = true;

        _faceImage = _faceImage != null ? _faceImage : EnsureFaceImage();
        _faceImage.preserveAspect = true;
        _faceImage.raycastTarget = false;

        MiniMapCircleGraphic ring = EnsureRing();
        ring.color = _ringColor;
        ring.Thickness = _ringThickness;
    }

    private Image EnsureFaceImage()
    {
        Transform existing = transform.Find("FaceImage");
        GameObject faceObject = existing != null ? existing.gameObject : new GameObject("FaceImage", typeof(RectTransform));
        faceObject.layer = gameObject.layer;
        faceObject.transform.SetParent(transform, false);

        RectTransform faceRect = (RectTransform)faceObject.transform;
        faceRect.anchorMin = Vector2.zero;
        faceRect.anchorMax = Vector2.one;
        faceRect.offsetMin = new Vector2(16f, 6f);
        faceRect.offsetMax = new Vector2(10f, -6f);
        faceRect.pivot = new Vector2(0.5f, 0.5f);

        return GetOrAddComponent<Image>(faceObject);
    }

    private MiniMapCircleGraphic EnsureRing()
    {
        Transform existing = transform.Find("Ring");
        GameObject ringObject = existing != null ? existing.gameObject : new GameObject("Ring", typeof(RectTransform));
        ringObject.layer = gameObject.layer;
        ringObject.transform.SetParent(transform, false);

        RectTransform ringRect = (RectTransform)ringObject.transform;
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = Vector2.zero;
        ringRect.offsetMax = Vector2.zero;
        ringRect.pivot = new Vector2(0.5f, 0.5f);

        MiniMapCircleGraphic ring = GetOrAddComponent<MiniMapCircleGraphic>(ringObject);
        ring.raycastTarget = false;
        return ring;
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null)
                {
                    return;
                }

                _rectTransform = (RectTransform)transform;
                ApplyLayout();
            };
        }
    }
#endif
}
