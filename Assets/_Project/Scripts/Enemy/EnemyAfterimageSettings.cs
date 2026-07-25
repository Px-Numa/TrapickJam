using UnityEngine;

/// <summary>
/// 敵の被弾残像（アフターイメージ）の設定をまとめた ScriptableObject。
///
/// 全敵の <see cref="EnemyAfterimageVFX"/> がこのアセット1つを共有参照するため、
/// このアセットを1箇所編集するだけで全敵の残像設定に反映される。
///
/// 敵プレハブごとに値を持たせると重複・ドリフトの原因になるため、
/// Resources 配下のこのアセットを単一情報源とし、Resources.Load で読み込む
/// （ComboDamageTable / TutorialLoadout と同じ方式）。配置は Resources 直下とすること。
/// </summary>
[CreateAssetMenu(
    fileName = "EnemyAfterimageSettings",
    menuName = "TrapCollector/Enemy/Afterimage Settings")]
public class EnemyAfterimageSettings : ScriptableObject
{
    [Header("見た目")]
    // 残像に使う半透明マテリアル（単色シルエット）。アルファは実行時に MPB で制御する。
    [SerializeField] private Material _material;
    // 残像の色（水色）。実行時はこの RGB を MPB で優先適用し、アルファは _startAlpha から 0 へフェードする。
    [SerializeField] private Color _color = new Color(0.3f, 0.8f, 1f, 0.5f);
    // 生成直後のアルファ（0〜1）。
    [SerializeField] [Range(0f, 1f)] private float _startAlpha = 0.5f;

    [Header("生成タイミング")]
    // 1回の被弾で生成する残像の個数。
    [SerializeField] [Min(0)] private int _spawnCount = 3;
    // 残像を1個生成してから次を生成するまでの間隔（秒）。
    // 0 なら毎フレーム生成。ただし 1 フレーム未満（60fps で約0.017秒）の値は
    // 実質「毎フレーム」と同じで効かない点に注意（生成は LateUpdate で1フレーム1回のため）。
    // 値を上げるほど残像が時間的に広がり、動いている敵の軌跡として見えやすくなる。
    [SerializeField] [Min(0f)] private float _spawnInterval = 0.1f;
    // 各残像がフェードアウトして消えるまでの時間（秒）。
    [SerializeField] [Min(0.01f)] private float _fadeDuration = 0.5f;

    public Material Material => _material;
    public Color Color => _color;
    public float StartAlpha => _startAlpha;
    public int SpawnCount => _spawnCount;
    public float SpawnInterval => _spawnInterval;
    public float FadeDuration => _fadeDuration;
}
