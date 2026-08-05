using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;

public class UISlideHider : MonoBehaviour
{
    [SerializeField] private Canvas _canvas;
    [SerializeField] private float _duration = 0.2f;
    [SerializeField] private Ease _ease = Ease.InOutQuad;
    [SerializeField] private float _margin = 30f;
    [SerializeField] private bool _collectRecursively = true;

    private RectTransform _canvasRect;

    // 対象UI一覧
    private readonly List<RectTransform> _uiElements = new();

    // 元の位置
    private readonly Dictionary<RectTransform, Vector2> _originalPositions = new();
    private bool _isHidden;

    private void Awake()
    {
        if (_canvas == null)
            _canvas = GetComponentInParent<Canvas>();

        if (_canvas == null)
        {
            Debug.LogWarning($"{nameof(UISlideHider)} requires a parent Canvas.", this);
            enabled = false;
            return;
        }

        _canvasRect = _canvas.GetComponent<RectTransform>();
    }

    /// <summary>
    /// 子UIと初期位置をキャッシュ
    /// </summary>
    private void CacheUIElements()
    {
        _uiElements.Clear();

        if (_collectRecursively)
        {
            CollectChildren(transform);
        }
        else
        {
            CollectDirectChildren(transform);
        }

        AddExternalElement(OperationHintDisplay.Root);
        AddExternalElement(MessageManager.Instance?.HintRoot);
        RemoveDestroyedOriginalEntries();

        foreach (RectTransform rt in _uiElements)
        {
            if (rt != null && !_originalPositions.ContainsKey(rt))
            {
                _originalPositions.Add(rt, rt.anchoredPosition);
            }
        }
    }

    /// <summary>
    /// 上半分は上へ、下半分は下へスライドアウト
    /// </summary>
    public void HideAllChildren()
    {
        if (_canvasRect == null || _isHidden)
        {
            return;
        }

        CacheUIElements();
        _isHidden = true;
        float canvasHalfHeight = _canvasRect.rect.height * 0.5f;

        foreach (RectTransform rt in _uiElements)
        {
            if (rt == null || !_originalPositions.TryGetValue(rt, out Vector2 originalPosition))
            {
                continue;
            }

            Bounds bounds = CalculateBoundsAtOriginalPosition(rt, originalPosition);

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

            rt.DOAnchorPos(new Vector2(originalPosition.x, originalPosition.y + delta), _duration)
              .SetEase(_ease);
        }
    }

    /// <summary>
    /// 元の位置へ戻す
    /// </summary>
    public void ShowAllChildren()
    {
        if (!_isHidden)
        {
            return;
        }

        foreach (RectTransform rt in _uiElements)
        {
            if (rt == null || !_originalPositions.TryGetValue(rt, out Vector2 originalPosition))
            {
                continue;
            }

            rt.DOKill();

            rt.DOAnchorPos(originalPosition, _duration)
              .SetEase(_ease);
        }

        _isHidden = false;
    }

    public void SetCollectRecursively(bool collectRecursively)
    {
        _collectRecursively = collectRecursively;
    }

    /// <summary>
    /// 子のRectTransformを再帰的に収集
    /// </summary>
    private void CollectDirectChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            if (child.TryGetComponent(out RectTransform rt))
            {
                _uiElements.Add(rt);
            }
        }
    }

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

    private void AddExternalElement(RectTransform rectTransform)
    {
        if (rectTransform == null
            || rectTransform == transform
            || rectTransform.IsChildOf(transform)
            || _uiElements.Contains(rectTransform))
        {
            return;
        }

        _uiElements.Add(rectTransform);
    }

    private Bounds CalculateBoundsAtOriginalPosition(RectTransform rt, Vector2 originalPosition)
    {
        Vector2 currentPosition = rt.anchoredPosition;
        rt.anchoredPosition = originalPosition;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_canvasRect, rt);
        rt.anchoredPosition = currentPosition;
        return bounds;
    }

    private void RemoveDestroyedOriginalEntries()
    {
        s_destroyedKeys.Clear();

        foreach (RectTransform rt in _originalPositions.Keys)
        {
            if (rt == null)
            {
                s_destroyedKeys.Add(rt);
            }
        }

        for (int i = 0; i < s_destroyedKeys.Count; i++)
        {
            _originalPositions.Remove(s_destroyedKeys[i]);
        }
    }

    private static readonly List<RectTransform> s_destroyedKeys = new();
}
