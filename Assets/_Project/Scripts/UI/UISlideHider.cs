using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;

public class UISlideHider : MonoBehaviour
{
    [SerializeField] private Canvas _canvas;
    [SerializeField] private float _duration = 0.2f;
    [SerializeField] private Ease _ease = Ease.InOutQuad;
    [SerializeField] private float _margin = 30f;

    private RectTransform _canvasRect;

    // 対象UI一覧
    private readonly List<RectTransform> _uiElements = new();

    // 元の位置
    private readonly Dictionary<RectTransform, Vector2> _originalPositions = new();

    private void Awake()
    {
        if (_canvas == null)
            _canvas = GetComponentInParent<Canvas>();

        _canvasRect = _canvas.GetComponent<RectTransform>();
    }

    /// <summary>
    /// 子UIと初期位置をキャッシュ
    /// </summary>
    private void CacheUIElements()
    {
        _uiElements.Clear();
        _originalPositions.Clear();

        CollectChildren(transform);

        foreach (RectTransform rt in _uiElements)
        {
            _originalPositions.Add(rt, rt.anchoredPosition);
        }
    }

    /// <summary>
    /// 上半分は上へ、下半分は下へスライドアウト
    /// </summary>
    public void HideAllChildren()
    {
        CacheUIElements();
        float canvasHalfHeight = _canvasRect.rect.height * 0.5f;

        foreach (RectTransform rt in _uiElements)
        {
            Bounds bounds =
                RectTransformUtility.CalculateRelativeRectTransformBounds(
                    _canvasRect,
                    rt);

            bool isUpper = bounds.center.y >= 0f;

            float delta;

            if (isUpper)
            {
                // 上端が画面上端を越えるまで移動
                delta = canvasHalfHeight - bounds.min.y + _margin;
            }
            else
            {
                // 下端が画面下端を越えるまで移動
                delta = -canvasHalfHeight - bounds.max.y - _margin;
            }

            rt.DOKill();

            rt.DOAnchorPosY(rt.anchoredPosition.y + delta, _duration)
              .SetEase(_ease);
        }
    }

    /// <summary>
    /// 元の位置へ戻す
    /// </summary>
    public void ShowAllChildren()
    {
        foreach (RectTransform rt in _uiElements)
        {
            rt.DOKill();

            rt.DOAnchorPos(_originalPositions[rt], _duration)
              .SetEase(_ease);
        }
    }

    /// <summary>
    /// 子のRectTransformを再帰的に収集
    /// </summary>
    private void CollectChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            if (child.TryGetComponent(out RectTransform rt))
            {
                _uiElements.Add(rt);
            }

            CollectChildren(child);
        }
    }
}