using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(EnemyController))]
public class EnemyHPBar : MonoBehaviour
{
    [SerializeField] private Canvas _canvas;
    [SerializeField] private Image _hpFill;
    [SerializeField] private Image _delayedFill;
    [SerializeField] private Vector3 _offset = new Vector3(0f, 2.2f, 0f);

    [SerializeField] private float _fillAnimDuration = 0.12f;
    [SerializeField] private float _delayBeforeDrain = 0.4f;
    [SerializeField] private float _drainDuration = 0.3f;

    [SerializeField] private Color _colorHigh = new Color(0.00f, 1.00f, 0.39f);
    [SerializeField] private Color _colorLow  = new Color(0.61f, 0.12f, 0.12f);
    [Range(0f, 0.99f)]
    [SerializeField] private float _lowHpThreshold = 0.1f;

    private EnemyController _enemy;
    private Camera _mainCamera;
    private CanvasGroup _canvasGroup;
    private Tween _delayedTween;
    private Tween _drainTween;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
    }

    private void Start()
    {
        _mainCamera = Camera.main;

        if (_canvas != null)
        {
            _canvas.worldCamera = _mainCamera;
            _canvasGroup = _canvas.GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                Debug.LogWarning("[EnemyHPBar] CanvasGroup が Canvas に見つかりません。死亡時フェードが機能しません。", this);
        }

        if (_hpFill == null)
            Debug.LogWarning("[EnemyHPBar] _hpFill が未設定です。", this);
        if (_delayedFill == null)
            Debug.LogWarning("[EnemyHPBar] _delayedFill が未設定です。", this);

        if (_enemy != null)
        {
            _enemy.OnDamaged += OnDamaged;
            _enemy.OnDied    += OnDied;
        }

        SetFillImmediate(1f);
    }

    private void LateUpdate()
    {
        if (_canvas == null || _mainCamera == null) return;

        Transform ct = _canvas.transform;
        ct.position = transform.position + _offset;
        ct.forward  = _mainCamera.transform.forward;
    }

    private void OnDamaged()
    {
        float ratio = _enemy.HpRatio;

        if (_hpFill != null)
        {
            _hpFill.DOFillAmount(ratio, _fillAnimDuration).SetEase(Ease.OutCubic);
            Color targetColor = Color.Lerp(_colorLow, _colorHigh,
                Mathf.Clamp01((ratio - _lowHpThreshold) / (1f - _lowHpThreshold)));
            _hpFill.DOColor(targetColor, _fillAnimDuration);
        }

        _delayedTween?.Kill();
        _drainTween?.Kill();
        _delayedTween = DOVirtual.DelayedCall(_delayBeforeDrain, () =>
        {
            if (_delayedFill != null)
                _drainTween = _delayedFill.DOFillAmount(ratio, _drainDuration).SetEase(Ease.InOutSine);
        });
    }

    private void OnDied()
    {
        _delayedTween?.Kill();
        _drainTween?.Kill();
        _canvasGroup?.DOFade(0f, 0.25f).SetLink(_canvas.gameObject);
    }

    private void OnDestroy()
    {
        if (_enemy != null)
        {
            _enemy.OnDamaged -= OnDamaged;
            _enemy.OnDied    -= OnDied;
        }
        _delayedTween?.Kill();
        _drainTween?.Kill();
    }

    private void SetFillImmediate(float ratio)
    {
        if (_hpFill != null)
        {
            _hpFill.fillAmount = ratio;
            _hpFill.color      = _colorHigh;
        }
        if (_delayedFill != null)
            _delayedFill.fillAmount = ratio;
    }
}
