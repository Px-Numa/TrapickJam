using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ComboDisplay : MonoBehaviour
{
    [Header("Text")]
    [SerializeField] private TextMeshProUGUI _comboText;
    [SerializeField] private float _hideDelay = 1.5f;

    [Header("Confetti")]
    [SerializeField] private bool _enableConfetti = true;
    [SerializeField] private int _confettiComboStart = 2;
    [SerializeField, Range(0f, 1f)] private float _confettiOpacity = 0.78f;
    [SerializeField, Min(0)] private int _maxConfetti = 80;
    [SerializeField] private Vector2 _confettiSizeRange = new Vector2(9f, 20f);
    [SerializeField] private float _confettiLifetime = 1.05f;

    private static readonly Color[] ConfettiColors =
    {
        new Color(1.00f, 0.86f, 0.16f, 1f),
        new Color(1.00f, 0.25f, 0.20f, 1f),
        new Color(0.45f, 0.88f, 1.00f, 1f),
        new Color(0.56f, 1.00f, 0.55f, 1f),
        new Color(1.00f, 0.58f, 0.92f, 1f),
        new Color(1.00f, 0.95f, 0.72f, 1f),
    };

    private readonly List<ConfettiPiece> _confetti = new List<ConfettiPiece>();
    private RectTransform _confettiRoot;
    private float _hideTimer;

    private void OnEnable()
    {
        ComboTracker.OnAnyComboChanged += HandleComboChanged;
    }

    private void OnDisable()
    {
        ComboTracker.OnAnyComboChanged -= HandleComboChanged;
    }

    private void OnDestroy()
    {
        DestroyConfettiOverlay();
    }

    private void Start()
    {
        if (_comboText == null)
        {
            Debug.LogError($"{nameof(ComboDisplay)}: Combo text is not assigned.", this);
            enabled = false;
            return;
        }

        if (_enableConfetti)
        {
            BuildConfettiOverlay();
        }

        SetVisible(false);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (_hideTimer > 0.0f)
        {
            _hideTimer -= dt;
            if (_hideTimer <= 0.0f)
            {
                SetVisible(false);
            }
        }

        UpdateConfetti(dt);
    }

    private void HandleComboChanged(int combo)
    {
        if (combo > 0)
        {
            _comboText.text = combo >= 2 ? $"{combo} HIT!!" : $"{combo} HIT";
            SetVisible(true);

            if (_enableConfetti && combo >= _confettiComboStart)
            {
                SpawnConfetti(GetConfettiBurstCount(combo), combo);
            }
        }

        _hideTimer = _hideDelay;
    }

    private void BuildConfettiOverlay()
    {
        DestroyConfettiOverlay();

        if (!(transform is RectTransform))
        {
            return;
        }

        GameObject rootObject = new GameObject("ComboConfettiOverlay", typeof(RectTransform), typeof(CanvasGroup));
        rootObject.layer = gameObject.layer;
        rootObject.transform.SetParent(transform, false);
        rootObject.transform.SetAsLastSibling();

        _confettiRoot = rootObject.GetComponent<RectTransform>();
        _confettiRoot.anchorMin = Vector2.zero;
        _confettiRoot.anchorMax = Vector2.one;
        _confettiRoot.offsetMin = Vector2.zero;
        _confettiRoot.offsetMax = Vector2.zero;
        _confettiRoot.pivot = new Vector2(0.5f, 0.5f);

        CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 1f;

        for (int i = 0; i < _maxConfetti; i++)
        {
            Image image = CreateConfettiImage(_confettiRoot);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.gameObject.SetActive(false);

            _confetti.Add(new ConfettiPiece
            {
                Rect = rect,
                Image = image
            });
        }
    }

    private void DestroyConfettiOverlay()
    {
        _confetti.Clear();

        if (_confettiRoot == null)
        {
            return;
        }

        GameObject rootObject = _confettiRoot.gameObject;
        _confettiRoot = null;

        if (Application.isPlaying)
        {
            Destroy(rootObject);
        }
        else
        {
            DestroyImmediate(rootObject);
        }
    }

    private Image CreateConfettiImage(Transform parent)
    {
        GameObject imageObject = new GameObject("Confetti", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = gameObject.layer;
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        image.color = Color.clear;
        return image;
    }

    private void SpawnConfetti(int count, int combo)
    {
        if (_confettiRoot == null)
        {
            return;
        }

        Vector2 size = _confettiRoot.rect.size;
        float combo01 = Mathf.Clamp01((combo - _confettiComboStart) / 3f);

        for (int i = 0; i < count; i++)
        {
            ConfettiPiece piece = GetInactiveConfetti();
            if (piece == null)
            {
                return;
            }

            bool fromLeft = Random.value < 0.5f;
            float edgeX = fromLeft ? -size.x * 0.54f : size.x * 0.54f;
            float y = Random.Range(-size.y * 0.18f, size.y * 0.38f);
            float inward = fromLeft ? Random.Range(190f, 440f) : Random.Range(-440f, -190f);
            float upward = Random.Range(70f, 250f) + combo01 * 90f;

            piece.Active = true;
            piece.Age = 0f;
            piece.Lifetime = _confettiLifetime + Random.Range(-0.22f, 0.32f);
            piece.Velocity = new Vector2(inward, upward);
            piece.Gravity = Random.Range(500f, 720f);
            piece.AngularVelocity = Random.Range(-500f, 500f);
            piece.BaseColor = ConfettiColors[Random.Range(0, ConfettiColors.Length)];

            float confettiSize = Random.Range(_confettiSizeRange.x, _confettiSizeRange.y);
            piece.Rect.gameObject.SetActive(true);
            piece.Rect.anchoredPosition = new Vector2(edgeX, y);
            piece.Rect.sizeDelta = new Vector2(confettiSize * Random.Range(0.55f, 1.15f), confettiSize);
            piece.Rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));
            piece.Image.color = WithAlpha(piece.BaseColor, _confettiOpacity);
        }
    }

    private ConfettiPiece GetInactiveConfetti()
    {
        for (int i = 0; i < _confetti.Count; i++)
        {
            if (!_confetti[i].Active)
            {
                return _confetti[i];
            }
        }

        return null;
    }

    private void UpdateConfetti(float dt)
    {
        for (int i = 0; i < _confetti.Count; i++)
        {
            ConfettiPiece piece = _confetti[i];
            if (!piece.Active)
            {
                continue;
            }

            piece.Age += dt;
            if (piece.Age >= piece.Lifetime)
            {
                piece.Active = false;
                piece.Rect.gameObject.SetActive(false);
                continue;
            }

            piece.Velocity += Vector2.down * piece.Gravity * dt;
            piece.Rect.anchoredPosition += piece.Velocity * dt;
            piece.Rect.localEulerAngles += new Vector3(0f, 0f, piece.AngularVelocity * dt);

            float fade = 1f - Mathf.SmoothStep(0.68f, 1f, piece.Age / piece.Lifetime);
            piece.Image.color = WithAlpha(piece.BaseColor, fade * _confettiOpacity);
        }
    }

    private int GetConfettiBurstCount(int combo)
    {
        int bonus = Mathf.Clamp(combo - _confettiComboStart, 0, 3) * 5;
        return 14 + bonus;
    }

    private Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private void SetVisible(bool visible)
    {
        if (_comboText != null)
        {
            _comboText.gameObject.SetActive(visible);
        }
    }

    private sealed class ConfettiPiece
    {
        public RectTransform Rect;
        public Image Image;
        public Vector2 Velocity;
        public Color BaseColor;
        public float Gravity;
        public float AngularVelocity;
        public float Lifetime;
        public float Age;
        public bool Active;
    }
}
