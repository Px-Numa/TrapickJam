using UnityEngine;
using TMPro;

// ComboTracker の静的イベントを購読し、コンボ数をスクリーン上に表示する。
public class ComboDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _comboText; // コンボ数表示テキスト
    [SerializeField] private float _hideDelay = 1.5f;   // コンボ終了後に非表示にするまでの秒数

    private float _hideTimer = 0.0f;

    private void OnEnable()
    {
        ComboTracker.OnAnyComboChanged += HandleComboChanged;
    }

    private void OnDisable()
    {
        ComboTracker.OnAnyComboChanged -= HandleComboChanged;
    }

    private void Start()
    {
        if (_comboText == null)
        {
            Debug.LogError($"{nameof(ComboDisplay)}: _comboText が未設定です。", this);
            enabled = false;
            return;
        }
        SetVisible(false);
    }

    private void Update()
    {
        if (_hideTimer <= 0.0f) return;

        _hideTimer -= Time.deltaTime;
        if (_hideTimer <= 0.0f)
        {
            SetVisible(false);
        }
    }

    private void HandleComboChanged(int combo)
    {
        if (combo > 0)
        {
            _comboText.text = combo >= 2 ? $"{combo} HIT!!" : $"{combo} HIT";
            SetVisible(true);
        }
        // combo == 0（リセット時）: テキストはそのまま残してタイマーで消す
        _hideTimer = _hideDelay;
    }

    private void SetVisible(bool visible)
    {
        if (_comboText != null)
        {
            _comboText.gameObject.SetActive(visible);
        }
    }
}
