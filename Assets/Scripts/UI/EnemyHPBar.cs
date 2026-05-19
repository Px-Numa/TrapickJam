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
    [SerializeField] private float _delayBeforeDrain = 0.5f;
    [SerializeField] private float _drainDuration = 0.4f;

    [SerializeField] private Color _colorHigh = new Color(0.68f, 0.18f, 1.00f);   // 鮮やかな紫
    [SerializeField] private Color _colorLow  = new Color(1.00f, 0.18f, 0.18f);   // 鮮やかな赤
    [SerializeField] private float _lowHpThreshold = 0.4f;

    private EnemyController _enemy;
    private Camera _mainCamera;
    private Tween _delayedTween;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
    }

    private void Start()
    {
        _mainCamera = Camera.main;

        if (_canvas != null)
            _canvas.worldCamera = _mainCamera;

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
        // HPバーを即時更新
        _hpFill.DOFillAmount(ratio, _fillAnimDuration).SetEase(Ease.OutCubic);

        // HP残量に応じて色を変化
        Color targetColor = Color.Lerp(_colorLow, _colorHigh, Mathf.Clamp01((ratio - _lowHpThreshold) / (1f - _lowHpThreshold)));
        _hpFill.DOColor(targetColor, _fillAnimDuration);

        // 遅延バーは一定時間後にじわっと追いかける
        _delayedTween?.Kill();
        _delayedTween = DOVirtual.DelayedCall(_delayBeforeDrain, () =>
        {
            _delayedFill.DOFillAmount(ratio, _drainDuration).SetEase(Ease.InOutSine);
        });
    }

    private void OnDied()
    {
        _delayedTween?.Kill();

        if (_canvas != null)
            _canvas.GetComponent<CanvasGroup>()?.DOFade(0f, 0.25f).SetLink(_canvas.gameObject);
    }

    private void OnDestroy()
    {
        if (_enemy != null)
        {
            _enemy.OnDamaged -= OnDamaged;
            _enemy.OnDied    -= OnDied;
        }
        _delayedTween?.Kill();
    }

    private void SetFillImmediate(float ratio)
    {
        if (_hpFill    != null) { _hpFill.fillAmount    = ratio; _hpFill.color    = _colorHigh; }
        if (_delayedFill != null)  _delayedFill.fillAmount = ratio;
    }
}
