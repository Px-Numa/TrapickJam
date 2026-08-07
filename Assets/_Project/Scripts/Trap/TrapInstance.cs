using UnityEngine;

/// <summary>
/// Prefab に保存された固有外観を、実体化前の見た目複製にも適用する契約。
/// </summary>
public interface ITrapVisualSetup
{
    void ApplyVisualSetup();
}

public static class TrapVisualSetup
{
    public static void Apply(GameObject root)
    {
        if (root == null)
        {
            return;
        }

        MonoBehaviour[] behaviours =
            root.GetComponentsInChildren<MonoBehaviour>(true);

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is ITrapVisualSetup setup)
            {
                setup.ApplyVisualSetup();
            }
        }
    }
}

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
    public enum PlacementSurface { Floor, Wall }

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
    [SerializeField, Min(1)] private int _maxStack = 999;
    [Tooltip("床置きか壁付けかを指定する。壁付けは正面（transform.forward）が壁の外向きになる。")]
    [SerializeField] private PlacementSurface _placementSurface = PlacementSurface.Floor;
    [SerializeField, TextArea(2, 5)] private string _overview;
    // このトラップ固有の設置距離（メートル）。0 のときは TrapPlacementController 側の共通既定値を使う。
    // ダイナマイトのように「設置直後に自分で踏んで点火してしまう事故」を避けたいトラップで、
    // 共通値より遠い距離を Prefab ごとに指定するために使う。
    [Min(0f)] [SerializeField] private float _placementDistanceOverride = 0f;

    [Header("Feedback")]
    [SerializeField] private FeedbackCue _placementFeedback;

    public string DisplayName => _displayName;
    public Sprite Icon => _icon;
    public Vector3 HalfExtents => _halfExtents;
    public TrapCategory Category => _category;
    // Prefabs saved before this field existed deserialize it as 0 in some Unity versions.
    public int MaxStack => _maxStack > 0 ? _maxStack : 999;
    public PlacementSurface Surface => _placementSurface;
    public string Overview => _overview;
    public float PlacementDistanceOverride => _placementDistanceOverride;
    public FeedbackCue PlacementFeedback => _placementFeedback;

    // 子オブジェクトを含む全 Renderer のキャッシュ。
    // ハイライト ON のたびに取得し直す（Awake 固定にすると、Awake 以降に
    // 動的追加・非活性化された子オブジェクトを追従できないため）。
    private Renderer[] _renderers;
    // 各 Renderer が持つ元のマテリアル配列を保存しておく二次元配列。
    // Renderer ごとに複数マテリアルを持てるため [Renderer][マテリアル] の構造になっている。
    // ハイライト解除時にここから元の状態を復元する。
    // Awake 時点ではなく「ハイライト ON の瞬間」の状態をキャッシュする点が重要。
    // CrossbowCenterLineVisual のように各トラップの演出スクリプトが Awake で
    // renderer.material（複製インスタンス）を割り当てるため、Awake 時点のアセット参照を
    // 復元してしまうと演出用インスタンスが Renderer から切り離され、
    // 以降アニメーションが見えなくなる不具合が起きる（実際に発生した）。
    private Material[][] _originalSharedMaterials;
    // 現在ハイライト中かどうか。
    // ・ON の二重呼び出しで「ハイライト用マテリアル自体」を元マテリアルとして誤キャッシュする事故を防ぐ
    // ・ON を経ていない OFF で復元処理を走らせ、演出スクリプトのマテリアルを巻き戻す事故を防ぐ
    private bool _isHighlighted = false;

    // 回収を一時的に受け付けない状態かどうか。設置ディレイ（TrapArmingState）中に true になる。
    // TrapPlacementController の回収対象探索がこのフラグを見て対象外にするため、
    // ディレイ中はハイライトも回収ゲージも発生しない。
    // Collider を無効化する方式にしないのは、設置可否判定（重ね置きの禁止）が
    // Trap レイヤーの Collider に依存しており、無効化すると重ね置きできてしまうため。
    // TrapArmingState の型には依存させず bool 1つに留め、TrapInstance の責務肥大を避けている。
    private bool _isPickupBlocked = false;

    /// <summary>回収を受け付けない状態か（設置ディレイ中は true）。</summary>
    public bool IsPickupBlocked => _isPickupBlocked;

    /// <summary>
    /// 回収の可否を切り替える。設置ディレイの開始時に true、実体化時に false を設定する。
    /// </summary>
    public void SetPickupBlocked(bool blocked)
    {
        _isPickupBlocked = blocked;
    }
        // Scene上に生成された罠が、回収時にどのPrefabとして在庫へ戻るべきかを保持する。
    // 在庫やホットバーにはScene実体ではなく、このSourcePrefab側のTrapInstanceを格納する。
    [SerializeField] private TrapInstance _sourcePrefab;
    public TrapInstance SourcePrefab => _sourcePrefab;
    public bool WasPlacedByPlayer { get; private set; }
    public bool CanRecover { get; private set; } = true;


    // プレイヤーがトラップに近づいたとき、拾える状態であることを視覚的に伝えるハイライトを切り替える。
    // highlighted が true のとき全マテリアルをハイライト用マテリアルで上書きし、
    // false のとき ON の瞬間にキャッシュした元のマテリアルを復元する。
    // TrapPlacementController から毎フレームではなく状態変化時のみ呼ばれる。
    public void SetPickupHighlighted(bool highlighted, Material highlightMaterial)
    {
        if (highlighted && highlightMaterial != null)
        {
            // すでにハイライト中なら何もしない。
            // ここで再キャッシュすると「ハイライト用マテリアル」を元マテリアルとして
            // 誤保存してしまい、解除時に元へ戻せなくなるため。
            if (_isHighlighted)
            {
                return;
            }

            // ON の瞬間の Renderer 構成・マテリアルを正としてキャッシュする。
            // これにより、各トラップの演出スクリプトが Awake 以降に割り当てた
            // ランタイム複製マテリアルも解除時にそのまま復元される。
            CacheOriginalMaterials();

            // Renderer が一つも存在しないトラップ（不可視トリガーのみの構成）の場合は処理不要。
            if (_renderers == null || _renderers.Length == 0)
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

            _isHighlighted = true;
        }
        else
        {
            // ON を経ていない OFF では復元しない。
            // ここで復元してしまうと、演出スクリプトが割り当てたマテリアルを
            // 古いキャッシュ（またはキャッシュなし）で上書きする事故につながるため。
            if (!_isHighlighted)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null)
                {
                    continue;
                }

                // ON の瞬間にキャッシュしておいた元のマテリアル配列をそのまま復元する。
                _renderers[i].sharedMaterials = _originalSharedMaterials[i];
            }

            _isHighlighted = false;
        }
    }

    public void InitializeSourcePrefab(TrapInstance sourcePrefab)
    {
        // 配置時に生成されたScene実体へ、元になったPrefab参照を注入する。
        // これにより、回収処理はScene実体ではなくPrefab種別として在庫へ戻せる。
        _sourcePrefab = sourcePrefab;
    }

    public void MarkPlacedByPlayer()
    {
        WasPlacedByPlayer = true;
    }

    public void DisableRecovery()
    {
        CanRecover = false;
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

    public FeedbackCue GetPlacementFeedback(FeedbackCue defaultFeedback)
    {
        return _placementFeedback != null ? _placementFeedback : defaultFeedback;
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

    // トラップの発動時に付与する属性（火・水など）。未アタッチなら null＝無属性。
    // 各罠 Prefab のルート（＝この TrapInstance と同じ GameObject）に ElementComponent を置く運用。
    private ElementComponent _elementComponent;

    private void Awake()
    {
        // Capture the fallback ID while the original scene hierarchy is intact.
        CheckpointObjectKey.For(transform);

        // ホットパスで GetComponent しないよう、属性コンポーネントは Awake で一度だけ取得する。
        _elementComponent = GetComponent<ElementComponent>();
    }

    // アウトライン（輪郭線）の色・太さを Renderer へ流し込む。
    // 線そのものは PC_Renderer の Render Objects がレイヤー Trap を対象に描くが、
    // トラップごとの色分けは MaterialPropertyBlock でしか行えないためここで注入する。
    // TrapInstance は全トラップ Prefab のルートに必ず付くため、ここを起点にすることで
    // 新しいトラップを追加しても Prefab 側の設定なしに自動でカテゴリ色が付く。
    //
    // Awake ではなく Start で呼ぶ理由：
    // RimLightApplier が OnEnable で MaterialPropertyBlock へ書き込むため、
    // それが済んだ後（＝同フレームの Start）でないと読み書きの順序が保証されない。
    private void Start()
    {
        if (!WasPlacedByPlayer && _sourcePrefab != null)
        {
            RespawnSession.RegisterSceneTrap(
                gameObject.scene.name,
                CheckpointObjectKey.For(transform));
        }

        ApplyOutline();
    }

    // アウトラインの色・太さを流し込む。現状の呼び出しは上の Start のみ。
    // 実行時に Renderer を追加した場合や設定アセットを変えて即座に反映したい場合の
    // 再適用口として切り出してあるが、外部から呼ぶ必要が生じるまでは private に留める。
    private void ApplyOutline()
    {
        TrapOutlineApplier.Apply(gameObject, _category);
    }

    // トラップのダメージ適用の単一経路（全トラップ共通）。付与された属性（無ければ null）を敵へ渡し、
    // 属性状態・属性反応の発生を成立させる。各罠は enemy.TakeDamage を直接呼ばず、このメソッドを経由する。
    // combo はコンボ倍率用（各罠が計算した被弾側のコンボ数）。トラップ由来のため fromTrap:true を渡し、
    // 残像などトラップ被弾専用の演出（OnTrapDamaged）の起点にする。
    public bool DealDamage(EnemyController enemy, int amount, int combo)
    {
        if (enemy == null)
        {
            return false;
        }

        return enemy.TakeDamage(amount, _elementComponent != null ? _elementComponent.Element : null, combo, fromTrap: true);
    }

    // 自身および子オブジェクト全体の Renderer を取得し、
    // 各 Renderer が現在持つ sharedMaterials をキャッシュする。
    // GetComponentsInChildren は比較的重い処理のため、呼び出しはハイライト ON の
    // 状態変化時のみに限定している（毎フレームは呼ばれない）。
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
