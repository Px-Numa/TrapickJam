using UnityEngine;

// トラップ Prefab のルートに付けるコンポーネント。
// ホットバー表示に必要なデータ（表示名・アイコン・設置判定サイズ）を定義
// トラップの発動後に自身を破棄する Collect() と、
// プレイヤーが拾える状態を視覚的に示すハイライト切替も担う。
// 設置プレビューは TrapGhostPreview が本体 Prefab から自動生成するため、専用のプレビュー Prefab は不要。
public class TrapInstance : MonoBehaviour
{
    // トラップの分類。アイテムインベントリ・Hotbar のスロット枠（分類枠）の表示に使うほか、
    // 将来的に HIT エフェクトやコンボ表示など挙動面の分岐にも参照できるよう public で公開する。
    // Finish＝フィニッシュトラップ（高火力・吹っ飛ばし弱）／Move＝ムーブトラップ（低火力・吹っ飛ばし強）。
    public enum TrapCategory { Finish, Move }

    [Header("トラップ定義")]
    // ホットバーや UI に表示するトラップ名（例：「矢トラップ」「ダイナマイト」）
    [SerializeField] private string _displayName = "";
    // ホットバースロットに表示するアイコン画像
    [SerializeField] private Sprite _icon;
    // 設置可能判定に使う OverlapBox の半サイズ（XYZ）。
    // トラップの実寸の半分を設定する。Y は地面からの高さの半分。
    [SerializeField] private Vector3 _halfExtents = new Vector3(0.5f, 0.15f, 0.5f);
    // トラップの分類（フィニッシュ／ムーブ）。Prefab ごとに Inspector で設定する。
    [SerializeField] private TrapCategory _category = TrapCategory.Move;
    [SerializeField] private string _overview;
    // このトラップ固有の設置距離（メートル）。0 のときは TrapPlacementController 側の共通既定値を使う。
    // ダイナマイトのように「設置直後に自分で踏んで点火してしまう事故」を避けたいトラップで、
    // 共通値より遠い距離を Prefab ごとに指定するために使う。
    [Min(0f)] [SerializeField] private float _placementDistanceOverride = 0f;

    public string DisplayName => _displayName;
    public Sprite Icon => _icon;
    public Vector3 HalfExtents => _halfExtents;
    public TrapCategory Category => _category;
    public string Overview => _overview;
    public float PlacementDistanceOverride => _placementDistanceOverride;

    // 子オブジェクトを含む全 Renderer のキャッシュ。
    // ハイライト処理で毎フレーム GetComponentsInChildren を呼ばないようにするため Awake で取得する。
    private Renderer[] _renderers;
    // 各 Renderer が持つ元のマテリアル配列を保存しておく二次元配列。
    // Renderer ごとに複数マテリアルを持てるため [Renderer][マテリアル] の構造になっている。
    // ハイライト解除時にここから元の状態を復元する。
    private Material[][] _originalSharedMaterials;
        // Scene上に生成された罠が、回収時にどのPrefabとして在庫へ戻るべきかを保持する。
    // 在庫やホットバーにはScene実体ではなく、このSourcePrefab側のTrapInstanceを格納する。
    [SerializeField] private TrapInstance _sourcePrefab;
    public TrapInstance SourcePrefab => _sourcePrefab;


    private void Awake()
    {
        // 起動時に Renderer と元マテリアルをキャッシュしておく。
        // ハイライト処理が呼ばれた際に確実にキャッシュが存在するようにするため
        // OnTriggerEnter などより先に実行される Awake で行う。
        CacheOriginalMaterials();
    }

    // プレイヤーがトラップに近づいたとき、拾える状態であることを視覚的に伝えるハイライトを切り替える。
    // highlighted が true のとき全マテリアルをハイライト用マテリアルで上書きし、
    // false のとき元のマテリアルを復元する。
    // TrapPlacementController から毎フレームではなく状態変化時のみ呼ばれる。
    public void SetPickupHighlighted(bool highlighted, Material highlightMaterial)
    {
        // Awake 後に動的に子オブジェクトが追加された場合などキャッシュが無効になっていることがあるため
        // null チェックを行い、必要であれば再取得する。
        if (_renderers == null || _originalSharedMaterials == null)
        {
            CacheOriginalMaterials();
        }

        // Renderer が一つも存在しない場合は処理不要。
        if (_renderers == null)
        {
            return;
        }

        for (int i = 0; i < _renderers.Length; i++)
        {
            // 子オブジェクトの破棄などで Renderer が null になっている場合はスキップ。
            if (_renderers[i] == null)
            {
                continue;
            }

            if (highlighted && highlightMaterial != null)
            {
                // 元の Renderer が持つマテリアル数と同じ長さの配列を作り、全スロットをハイライト用で埋める。
                // materials（インスタンスコピー）ではなく sharedMaterials（アセット参照）を使うことで
                // 不要なマテリアルインスタンスの生成（メモリリーク）を防ぐ。
                Material[] highlightMaterials = new Material[_renderers[i].sharedMaterials.Length];

                for (int j = 0; j < highlightMaterials.Length; j++)
                {
                    highlightMaterials[j] = highlightMaterial;
                }

                _renderers[i].sharedMaterials = highlightMaterials;
            }
            else
            {
                // キャッシュしておいた元のマテリアル配列をそのまま復元する。
                _renderers[i].sharedMaterials = _originalSharedMaterials[i];
            }
        }
    }

    public void InitializeSourcePrefab(TrapInstance sourcePrefab)
    {
        // 配置時に生成されたScene実体へ、元になったPrefab参照を注入する。
        // これにより、回収処理はScene実体ではなくPrefab種別として在庫へ戻せる。
        _sourcePrefab = sourcePrefab;
    }

    public TrapInstance GetInventoryPrefab()
    {
        if (_sourcePrefab != null)
        {
            return _sourcePrefab;
        }

        // Scene手置き罠にSourcePrefabが設定されていない場合、
        // Scene実体を在庫へ入れると次回配置時に不正な複製元になる。
        // そのため警告を出し、呼び出し側で回収失敗として扱えるようnullを返す。
        Debug.LogWarning(
            $"[TrapInstance] {name} のSourcePrefabが未設定です。Scene配置罠には対応する罠Prefabを設定してください。",
            this
        );

        return null;
    }

    // トラップが発動した、またはプレイヤーに回収されたときに呼ばれる。
    // gameObject ごと破棄することでシーン上からトラップを取り除く。
    // 各トラップスクリプト（ArrowTrap 等）の OnTriggerEnter 末尾から _trapInstance?.Collect() として呼ばれる。
    public void Collect()
    {
        Destroy(gameObject);
    }

    // 発動したトラップの中央へ敵を引き寄せる共通処理。
    // トリガーのどこに触れても同一位置から効果（吹っ飛ばし・拘束など）が始まるよう、
    // 各トラップの発動処理の冒頭（効果適用の前）から呼ぶ。
    // トラップのルートは設置時に「接地点 + _halfExtents.y」の高さに置かれる
    // （TrapPlacementController.UpdatePlacementPreview 参照）ため、
    // ルート y から _halfExtents.y を引いた接地点へワープさせることで、
    // 足元ピボットの敵が宙に浮かず、吹っ飛び予告線の起点とも水平位置が一致する。
    public void CenterEnemy(EnemyController enemy)
    {
        if (enemy == null)
        {
            return;
        }

        Vector3 destination = transform.position;
        destination.y -= _halfExtents.y;
        enemy.WarpTo(destination);
    }

    // 自身および子オブジェクト全体の Renderer を取得し、
    // 各 Renderer が現在持つ sharedMaterials をキャッシュする。
    // GetComponentsInChildren は比較的重い処理のため、呼び出しを Awake の1回に限定している。
    private void CacheOriginalMaterials()
    {
        _renderers = GetComponentsInChildren<Renderer>();

        // Renderer が存在しないトラップ（不可視トリガーのみの構成）の場合は早期リターン。
        if (_renderers == null)
        {
            return;
        }

        // Renderer ごとに元のマテリアル配列を保存する。
        // 各 Renderer は複数マテリアルを持てるため、ジャグ配列（配列の配列）で管理する。
        _originalSharedMaterials = new Material[_renderers.Length][];

        for (int i = 0; i < _renderers.Length; i++)
        {
            _originalSharedMaterials[i] = _renderers[i].sharedMaterials;
        }
    }
}
