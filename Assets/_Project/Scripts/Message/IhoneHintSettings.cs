using UnityEngine;

[CreateAssetMenu(
    fileName = "IhoneHintSettings",
    menuName = "TrapickJam/IHone Hint Settings")]
public sealed class IhoneHintSettings : ScriptableObject
{
    // Resources 直下から読み込むため、拡張子なしのパスで指定する。
    private const string SettingsResourcePath = "IhoneHintSettings";

    private static IhoneHintSettings _cachedInstance;

    [Header("Character")]
    [SerializeField] private Texture2D _defaultCharacterImage;
    [SerializeField, Min(0.1f)] private float _defaultDisplayDuration = 4f;

    [Header("Hint Panel Layout")]
    // 画面全体に対するヒントパネルの位置と大きさ（0〜1の比率）。
    // x の差が横幅、y の差が高さになる。既定は画面幅の 48%〜78%（幅30%）。
    [SerializeField] private Vector2 _panelAnchorMin = new Vector2(0.48f, 0.77f);
    [SerializeField] private Vector2 _panelAnchorMax = new Vector2(0.78f, 0.94f);

    [Header("Hint Body Layout")]
    // パネル内での本文の描画範囲（比率）。既定の右端 0.76 から先は
    // チュートリアル専用ボタン（やり直す／次へ）用の余白なので、
    // 通常のヒントしか使わないなら 0.95 付近まで広げて本文に回せる。
    [SerializeField] private Vector2 _bodyAnchorMin = new Vector2(0.28f, 0.13f);
    [SerializeField] private Vector2 _bodyAnchorMax = new Vector2(0.76f, 0.77f);
    // 本文はオートサイズ有効。枠に収まる範囲でこの上下限の間を自動で行き来する。
    // 文字を大きくしたい場合は上限を上げる。
    [SerializeField, Min(1f)] private float _bodyFontSizeMin = 18f;
    [SerializeField, Min(1f)] private float _bodyFontSizeMax = 25f;

    [Header("Hint Speaker Layout")]
    // 話者名（IHone）の描画範囲とフォントサイズ。
    // 本文の横幅を変えたときは、こちらの x も揃えると見た目が崩れない。
    [SerializeField] private Vector2 _speakerAnchorMin = new Vector2(0.28f, 0.67f);
    [SerializeField] private Vector2 _speakerAnchorMax = new Vector2(0.76f, 0.90f);
    [SerializeField, Min(1f)] private float _speakerFontSize = 23f;

    public Texture2D DefaultCharacterImage => _defaultCharacterImage;
    public float DefaultDisplayDuration =>
        Mathf.Max(0.1f, _defaultDisplayDuration);

    public Vector2 PanelAnchorMin => _panelAnchorMin;
    public Vector2 PanelAnchorMax => _panelAnchorMax;
    public Vector2 BodyAnchorMin => _bodyAnchorMin;
    public Vector2 BodyAnchorMax => _bodyAnchorMax;
    public float BodyFontSizeMin => Mathf.Max(1f, _bodyFontSizeMin);
    // 上限が下限を下回るとオートサイズが破綻するため、必ず下限以上に丸める。
    public float BodyFontSizeMax => Mathf.Max(BodyFontSizeMin, _bodyFontSizeMax);
    public Vector2 SpeakerAnchorMin => _speakerAnchorMin;
    public Vector2 SpeakerAnchorMax => _speakerAnchorMax;
    public float SpeakerFontSize => Mathf.Max(1f, _speakerFontSize);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        _cachedInstance = null;
    }

    /// <summary>
    /// Resources から設定アセットを読み込む。結果はキャッシュするため、
    /// 表示のたびに呼んでも Resources.Load の負荷はかからない。
    /// アセットが存在しない場合は null を返すので、呼び出し側で既定値へフォールバックすること。
    /// </summary>
    public static IhoneHintSettings GetOrLoad()
    {
        if (_cachedInstance == null)
        {
            _cachedInstance =
                Resources.Load<IhoneHintSettings>(SettingsResourcePath);
        }

        return _cachedInstance;
    }
}
