using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// プレイヤーHPをMinecraft風のハート列で表示するコンポーネント。
/// HUDPanel 内の HeartContainer にアタッチする。
///
/// 起動時にハートアイコンPrefabを最大HP分だけ複製して並べ（HUDController と同じ構築方式）、
/// PlayerHealth.OnHealthChanged を購読して差分更新する（毎フレーム更新はしない）。
/// 1ハート＝_hpPerHeart（既定2）HPで、満・半・空の3状態をスプライトと色の切替で表現する。
/// スプライトと色を常に両方適用するため、プレースホルダー（ビルトインスプライト＋着色）から
/// 本番素材（ハート画像＋白）への差し替えは Inspector の設定変更のみで完了する。
/// </summary>
public class HeartDisplay : MonoBehaviour
{
    /// <summary>
    /// ハート列の配置基準となる画面の隅。
    /// </summary>
    public enum ScreenCorner
    {
        /// <summary>左上</summary>
        TopLeft,
        /// <summary>右上</summary>
        TopRight,
        /// <summary>左下</summary>
        BottomLeft,
        /// <summary>右下</summary>
        BottomRight,
    }

    [Header("配置")]
    /// <summary>
    /// ハート列を画面のどの隅に配置するか。
    /// アンカー・ピボット・整列方向はこの設定から自動で決まる。
    /// </summary>
    [SerializeField] private ScreenCorner _screenCorner = ScreenCorner.TopLeft;
    /// <summary>
    /// 基準の隅から画面内側へ向かう余白（px）。x=横方向、y=縦方向。
    /// </summary>
    [SerializeField] private Vector2 _screenMargin = new Vector2(10f, 10f);

    [Header("構築")]
    /// <summary>
    /// ハートアイコンのPrefab（Imageのみの小オブジェクト）。
    /// HeartDisplayはこのPrefabを複製してハート列を構築する。
    /// </summary>
    [SerializeField] private Image _heartIconPrefab;
    /// <summary>
    /// ハートを並べるための親（GridLayoutGroup付き）。
    /// 複製したハートアイコンをこの中に配置する。
    /// </summary>
    [SerializeField] private RectTransform _gridParent;
    /// <summary>
    /// ハート1個あたりの表示サイズ。GridLayoutGroup の cellSize に適用する。
    /// </summary>
    [SerializeField] private Vector2 _heartSize = new Vector2(24f, 24f);
    /// <summary>
    /// ハート1個が表すHP量（2なら半ハート表現が可能）。
    /// </summary>
    [SerializeField, Min(1)] private int _hpPerHeart = 2;

    [Header("スプライト（満/半/空）")]
    // 満タン状態のハートスプライト。
    [SerializeField] private Sprite _fullHeartSprite;
    // 半分状態のハートスプライト。
    [SerializeField] private Sprite _halfHeartSprite;
    // 空状態のハートスプライト。
    [SerializeField] private Sprite _emptyHeartSprite;

    [Header("色（プレースホルダー用tint・本番素材では白にする）")]
    // 満タン状態の色。
    [SerializeField] private Color _fullColor = Color.white;
    // 半分状態の色。
    [SerializeField] private Color _halfColor = Color.white;
    // 空状態の色。
    [SerializeField] private Color _emptyColor = Color.white;

    // 監視対象のプレイヤーHP。Start でシーン内から検索してキャッシュする。
    private PlayerHealth _playerHealth;
    // 生成済みのハートアイコン群。Refresh で状態を差し替える。
    private Image[] _heartImages;

    private void Start()
    {
        if (_heartIconPrefab == null)
        {
            Debug.LogError("ハートアイコンのPrefabを設定してください。", this);
            return;
        }

        if (_gridParent == null)
        {
            Debug.LogError("ハート配置用のPanelを設定してください。", this);
            return;
        }

        // シーン内のプレイヤーHPを検索する（EnemyController がプレイヤーを見つけるのと同じ流儀）。
        // PlayerHealth の初期化（Awake）は Start より先に完了しているため順序の問題は無い。
        _playerHealth = FindFirstObjectByType<PlayerHealth>();

        if (_playerHealth == null)
        {
            Debug.LogWarning("HeartDisplay: シーン内に PlayerHealth が見つからないため、ハートUIを非表示にします。", this);
            gameObject.SetActive(false);
            return;
        }

        ApplyPosition();
        SetupGrid();

        // 編集時に置いたモック等が残っていると重複表示されるため、起動時に一度クリアしてから生成する。
        ClearExistingHearts();

        // 最大HPから必要なハート数を算出して生成する（_hpPerHeart は Min(1) 属性により0除算は起きない）。
        int heartCount = Mathf.CeilToInt((float)_playerHealth.MaxHp / _hpPerHeart);
        _heartImages = new Image[heartCount];

        for (int i = 0; i < heartCount; i++)
        {
            Image heart = Instantiate(_heartIconPrefab, _gridParent);
            _heartImages[i] = heart;
        }

        // HP変動イベントを購読し、初期状態を反映する。
        _playerHealth.OnHealthChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        // シーン破棄時に購読を解除する（EnemyHPBar と同じ後始末の流儀）。
        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged -= Refresh;
        }
    }

    /// <summary>
    /// 配置設定（_screenCorner / _screenMargin）に応じて、ハート列のアンカー・ピボット・位置を適用する。
    /// インスペクター上の値変更でも呼ばれる（OnValidate 経由）ため、エディター編集中も配置を確認できる。
    /// </summary>
    private void ApplyPosition()
    {
        if (_gridParent == null)
        {
            return;
        }

        // 基準の隅ごとのアンカー位置（0=左/下端、1=右/上端）を決める。
        float anchorX = (_screenCorner == ScreenCorner.TopLeft || _screenCorner == ScreenCorner.BottomLeft) ? 0f : 1f;
        float anchorY = (_screenCorner == ScreenCorner.TopLeft || _screenCorner == ScreenCorner.TopRight) ? 1f : 0f;
        Vector2 anchor = new Vector2(anchorX, anchorY);

        // 余白は常に「画面の内側」へ向かう符号にする（右基準なら負のx、上基準なら負のy）。
        float offsetX = anchorX == 0f ? _screenMargin.x : -_screenMargin.x;
        float offsetY = anchorY == 0f ? _screenMargin.y : -_screenMargin.y;

        // アンカーとピボットを同じ隅に揃えることで、余白の計算を単純なオフセットにする。
        _gridParent.anchorMin = anchor;
        _gridParent.anchorMax = anchor;
        _gridParent.pivot = anchor;
        _gridParent.anchoredPosition = new Vector2(offsetX, offsetY);
    }

    /// <summary>
    /// GridLayoutGroup にハートのセルサイズと1行構成を適用する（HUDController.SetupGrid と同流儀）。
    /// 整列方向は配置基準の隅に合わせる（左基準なら左詰め、右基準なら右詰め）。
    /// </summary>
    private void SetupGrid()
    {
        GridLayoutGroup gridLayout = _gridParent.GetComponent<GridLayoutGroup>();

        if (gridLayout == null) return;

        gridLayout.cellSize = _heartSize;
        gridLayout.constraint = GridLayoutGroup.Constraint.FixedRowCount;
        gridLayout.constraintCount = 1;

        // 左側の隅なら左詰め、右側の隅なら右詰めで並べる。
        bool isLeftSide = _screenCorner == ScreenCorner.TopLeft || _screenCorner == ScreenCorner.BottomLeft;
        gridLayout.childAlignment = isLeftSide ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // インスペクターで配置設定を変更した際、エディター上でも位置へ反映する。
        // OnValidate 内で直接 RectTransform を変更すると Unity が SendMessage 警告を出すことがあるため、
        // 1フレーム遅延させてから適用する（適用前に破棄された場合に備えて null チェックする）。
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || _gridParent == null)
            {
                return;
            }

            ApplyPosition();
            SetupGrid();
        };
    }
#endif

    // 起動前から _gridParent 配下に残っている子オブジェクトを全て破棄する。
    private void ClearExistingHearts()
    {
        for (int i = _gridParent.childCount - 1; i >= 0; i--)
        {
            Destroy(_gridParent.GetChild(i).gameObject);
        }
    }

    /// <summary>
    /// 現在HPに応じて全ハートの満/半/空を反映する。
    /// PlayerHealth.OnHealthChanged から呼ばれる（毎フレームは呼ばれない）。
    /// </summary>
    private void Refresh()
    {
        if (_heartImages == null || _playerHealth == null)
        {
            return;
        }

        int currentHp = _playerHealth.CurrentHp;

        for (int i = 0; i < _heartImages.Length; i++)
        {
            if (_heartImages[i] == null)
            {
                continue;
            }

            // このハートが担当するHP範囲のうち、残っている量（0〜_hpPerHeart）を求める。
            int remain = Mathf.Clamp(currentHp - i * _hpPerHeart, 0, _hpPerHeart);

            if (remain >= _hpPerHeart)
            {
                ApplyHeartState(_heartImages[i], _fullHeartSprite, _fullColor);
            }
            else if (remain > 0)
            {
                ApplyHeartState(_heartImages[i], _halfHeartSprite, _halfColor);
            }
            else
            {
                ApplyHeartState(_heartImages[i], _emptyHeartSprite, _emptyColor);
            }
        }
    }

    // ハート1個にスプライトと色を適用する（BaseSlot.Refresh のスプライト差し替えパターン）。
    private void ApplyHeartState(Image heart, Sprite sprite, Color color)
    {
        heart.sprite = sprite;
        heart.color = color;
        // スプライト未設定（素材未到着など）の場合は色のみの矩形になるのを避けて非表示にする。
        heart.enabled = sprite != null;
    }
}
