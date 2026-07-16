using DG.Tweening;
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

    [Header("演出（被弾時の振動）")]
    // 被弾時にハート列全体を揺らす時間（秒）。
    [SerializeField, Min(0.05f)] private float _shakeDuration = 0.35f;
    // 振動の強さ（px）。ハート列がこの範囲でランダムに揺れる。
    [SerializeField, Min(0f)] private float _shakeStrength = 6f;
    // 振動の細かさ（1秒あたりの揺れ回数の目安）。
    [SerializeField, Min(1)] private int _shakeVibrato = 30;

    [Header("演出（減ったハートのパンチスケール）")]
    // パンチスケールの膨らみ量（1.0基準の加算量。0.4なら最大1.4倍）。
    [SerializeField, Min(0f)] private float _punchScale = 0.4f;
    // パンチスケールの再生時間（秒）。
    [SerializeField, Min(0.05f)] private float _punchDuration = 0.3f;

    [Header("演出（減ったハートの白フラッシュ）")]
    // 白フラッシュ用マテリアル（TrapCollector/UIHeartFlash シェーダー）。未割当ならフラッシュは行わない。
    [SerializeField] private Material _flashMaterial;
    // フラッシュが白から通常表示へ戻るまでの時間（秒）。
    [SerializeField, Min(0.05f)] private float _flashDuration = 0.25f;

    [Header("演出（低HP警告の脈動）")]
    // この値以下のHP（0は除く）でハート列が脈動を開始する（4=ハート2個分）。
    [SerializeField, Min(1)] private int _lowHpThreshold = 4;
    // 脈動時の最大スケール倍率。
    [SerializeField, Min(1f)] private float _pulseScale = 1.08f;
    // 脈動の片道時間（秒）。往復でこの2倍の周期になる。
    [SerializeField, Min(0.1f)] private float _pulseHalfDuration = 0.5f;

    // フラッシュシェーダーのプロパティID（毎回の文字列引きを避けるためキャッシュ）。
    private static readonly int _flashAmountId = Shader.PropertyToID("_FlashAmount");

    // 監視対象のプレイヤーHP。Start でシーン内から検索してキャッシュする。
    private PlayerHealth _playerHealth;
    // 生成済みのハートアイコン群。Refresh で状態を差し替える。
    private Image[] _heartImages;
    // 振動Tween。連続被弾時は Kill→位置復帰→再開始する。
    private Tween _shakeTween;
    // 低HP脈動Tween。閾値を跨いだタイミングで開始/停止する。
    private Tween _pulseTween;
    // ハートごとのフラッシュTween。再フラッシュ時に前回分を Kill する。
    private Tween[] _flashTweens;
    // ハートごとのフラッシュ用マテリアルインスタンス（初回フラッシュ時に遅延生成、OnDestroy で破棄）。
    private Material[] _flashMaterialInstances;
    // 振動の基準となるハート列の初期位置（ApplyPosition で決まる値）。
    private Vector2 _containerBasePosition;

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
        _flashTweens = new Tween[heartCount];
        _flashMaterialInstances = new Material[heartCount];

        for (int i = 0; i < heartCount; i++)
        {
            Image heart = Instantiate(_heartIconPrefab, _gridParent);
            _heartImages[i] = heart;
        }

        // HP変動イベントを購読し、初期状態を反映する。被弾専用イベントは演出用に別途購読する。
        _playerHealth.OnHealthChanged += Refresh;
        _playerHealth.OnDamaged += OnPlayerDamaged;
        Refresh();
    }

    private void OnDestroy()
    {
        // シーン破棄時に購読を解除する（EnemyHPBar と同じ後始末の流儀）。
        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged -= Refresh;
            _playerHealth.OnDamaged -= OnPlayerDamaged;
        }

        // 実行中のTweenを全て停止する（SetLink による自動Killの二重防御）。
        _shakeTween?.Kill();
        _pulseTween?.Kill();

        if (_flashTweens != null)
        {
            for (int i = 0; i < _flashTweens.Length; i++)
            {
                _flashTweens[i]?.Kill();
            }
        }

        // フラッシュ用に生成したマテリアルインスタンスを破棄する（リーク防止）。
        if (_flashMaterialInstances != null)
        {
            for (int i = 0; i < _flashMaterialInstances.Length; i++)
            {
                if (_flashMaterialInstances[i] != null)
                {
                    Destroy(_flashMaterialInstances[i]);
                }
            }
        }
    }

    /// <summary>
    /// 被弾時の演出一式（振動・パンチスケール・白フラッシュ）。
    /// PlayerHealth.OnDamaged から呼ばれる（OnHealthChanged による表示更新の後）。
    /// </summary>
    private void OnPlayerDamaged()
    {
        if (_playerHealth == null || _heartImages == null || _heartImages.Length == 0)
        {
            return;
        }

        // --- 振動: ハート列全体（コンテナ）を揺らす ---
        // GridLayoutGroup が子の位置を管理しているため、個々のハートではなくコンテナを揺らす。
        // Shake は終了時に開始位置へ戻るが、連続被弾で途中 Kill するとズレるため、毎回基準位置へ復帰してから開始する。
        _shakeTween?.Kill();
        _gridParent.anchoredPosition = _containerBasePosition;
        _shakeTween = _gridParent.DOShakeAnchorPos(_shakeDuration, _shakeStrength, _shakeVibrato)
            .SetLink(gameObject);

        // --- 変化したハートの特定 ---
        // 現在HPが属するハート（例: HP20→18 なら index9、HP3→2 なら index1）が「今回減ったハート」。
        int index = Mathf.Min(_playerHealth.CurrentHp / _hpPerHeart, _heartImages.Length - 1);

        if (_heartImages[index] == null)
        {
            return;
        }

        // --- パンチスケール: 減ったハートが一瞬膨らんで戻る ---
        // GridLayoutGroup はスケールを管理しないためレイアウトと競合しない。
        RectTransform heartRect = _heartImages[index].rectTransform;
        heartRect.DOKill();
        heartRect.localScale = Vector3.one;
        heartRect.DOPunchScale(Vector3.one * _punchScale, _punchDuration)
            .SetLink(gameObject);

        // --- 白フラッシュ: 減ったハートが白く光ってから通常表示に戻る ---
        PlayFlash(index);
    }

    // 指定ハートの白フラッシュを再生する。専用マテリアル未割当の場合は何もしない。
    private void PlayFlash(int index)
    {
        if (_flashMaterial == null)
        {
            return;
        }

        // マテリアルインスタンスは初回フラッシュ時に生成してハートに割り当てる
        // （_FlashAmount=0 なら UI/Default と同じ見た目のため、以降は付けたままで問題ない）。
        if (_flashMaterialInstances[index] == null)
        {
            _flashMaterialInstances[index] = new Material(_flashMaterial);
            _heartImages[index].material = _flashMaterialInstances[index];
        }

        Material instance = _flashMaterialInstances[index];

        // 前回のフラッシュが残っていれば止め、白（1）から通常（0）へ減衰させる。
        _flashTweens[index]?.Kill();
        instance.SetFloat(_flashAmountId, 1f);
        _flashTweens[index] = DOTween.To(
                () => instance.GetFloat(_flashAmountId),
                value => instance.SetFloat(_flashAmountId, value),
                0f,
                _flashDuration)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    /// <summary>
    /// 低HP警告の脈動を現在HPに応じて開始/停止する。Refresh のたびに評価される。
    /// </summary>
    private void UpdateLowHpPulse()
    {
        // HP0（死亡）では脈動しない。閾値以下かつ生存中のみ脈動する。
        bool shouldPulse = _playerHealth != null
            && _playerHealth.CurrentHp > 0
            && _playerHealth.CurrentHp <= _lowHpThreshold;

        if (shouldPulse && _pulseTween == null)
        {
            // ゆっくり拡大縮小を無限に繰り返す（配置基準の隅を支点に脈動する）。
            _pulseTween = _gridParent.DOScale(_pulseScale, _pulseHalfDuration)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetLink(gameObject);
        }
        else if (!shouldPulse && _pulseTween != null)
        {
            // 閾値を上回った（将来の回復）か死亡したら停止して等倍へ戻す。
            _pulseTween.Kill();
            _pulseTween = null;
            _gridParent.localScale = Vector3.one;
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

        // 振動演出の基準位置として記録する（振動後・連続被弾時にこの位置へ復帰する）。
        _containerBasePosition = _gridParent.anchoredPosition;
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

        // HPの増減に応じて低HP警告の脈動を開始/停止する。
        UpdateLowHpPulse();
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
