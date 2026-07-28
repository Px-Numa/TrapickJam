using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 敵がトラップを喰らったとき、動きの軌跡を示す残像（アフターイメージ）を生成する。
///
/// 被弾（EnemyController.OnDamaged）を起点に、その次のフレームから毎フレーム
/// （_spawnInterval を上げれば間引いて）残像を生成し、_spawnCount 個で止まる。
/// 各残像はそのフレームの敵モデルのスナップショットで、単色の半透明水色シルエットとして
/// EnemyAfterimageInstance が 0.5 秒かけてフェードアウトさせ自己破棄する。
/// 次のトラップを喰らうと生成カウンタがリセットされ、新しく作り直す（上書き）。
///
/// EnemyVFX とは分離した独立コンポーネント（責務を詰め込みすぎない）。
/// レンダラー型が敵ごとに異なる（スライム/ゴーレム=SkinnedMeshRenderer、
/// Enemy系=MeshRenderer）ため、撮影時に型で分岐する。
/// </summary>
[RequireComponent(typeof(EnemyController))]
public class EnemyAfterimageVFX : MonoBehaviour
{
    // 残像設定は全敵で共有するため Resources から一度だけ読み込む。
    // 敵プレハブごとに値を持たせるとドリフトするので、このアセット1つを単一情報源とする
    // （このアセットを編集すれば全敵に反映される）。
    private static EnemyAfterimageSettings _settings;
    private static bool _settingsResolved;
    // Resources 直下のアセット名（拡張子なし）。
    private const string SettingsResourceName = "EnemyAfterimageSettings";

    private EnemyController _enemy;
    // 撮影対象のレンダラー（VisualRoot 配下の Mesh / SkinnedMesh のみ）。
    private Renderer[] _sourceRenderers;

    // 残りの生成回数。被弾で _spawnCount にリセットされる。
    private int _pendingSpawns;
    // 被弾したフレーム。次フレームから撮影を始めるための基準。
    private int _hitFrame = -1;
    // _spawnInterval > 0 のときの、次の生成までの残り時間。
    private float _spawnTimer;

    private void Awake()
    {
        _enemy = GetComponent<EnemyController>();
        CacheSourceRenderers();
    }

    // 共有設定を Resources から解決する（全インスタンスで1回だけ）。
    // 見つからない場合は警告して null を返し、残像を出さない（演出なので停止しても安全）。
    private static EnemyAfterimageSettings ResolveSettings()
    {
        if (_settingsResolved)
        {
            return _settings;
        }

        _settings = Resources.Load<EnemyAfterimageSettings>(SettingsResourceName);
        _settingsResolved = true;

        if (_settings == null)
        {
            Debug.LogWarning(
                $"[EnemyAfterimageVFX] Resources/{SettingsResourceName} が見つからないため、被弾残像を出しません。"
            );
        }

        return _settings;
    }

    private void OnEnable()
    {
        if (_enemy != null)
        {
            // トラップ被弾のときだけ発火する専用イベントを購読する。
            // OnDamaged（全ダメージ源）ではなく OnTrapDamaged を使うことで、
            // スパイクなどトラップ以外の被弾では残像を出さない。
            _enemy.OnTrapDamaged += HandleTrapDamaged;
        }
    }

    private void OnDisable()
    {
        if (_enemy != null)
        {
            _enemy.OnTrapDamaged -= HandleTrapDamaged;
        }
    }

    // 見た目のルート配下から、残像の元にする Renderer（MeshRenderer / SkinnedMeshRenderer）を集める。
    // HPバー（CanvasRenderer）やパーティクル等は除外するため、この2型に限定する。
    private void CacheSourceRenderers()
    {
        Transform visualRoot = _enemy != null ? _enemy.VisualRoot : transform;

        List<Renderer> collected = new List<Renderer>();

        SkinnedMeshRenderer[] skinned = visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            collected.Add(skinned[i]);
        }

        MeshRenderer[] meshes = visualRoot.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < meshes.Length; i++)
        {
            collected.Add(meshes[i]);
        }

        _sourceRenderers = collected.ToArray();
    }

    // トラップ被弾時（OnTrapDamaged）に呼ばれる。生成フローを（再）開始する。
    // OnTrapDamaged はトラップ由来かつ生存時のみ発火するため、スポーン時（InitializeHealth）や
    // スパイク被弾では呼ばれない。よってスポーン時ガードは不要。
    private void HandleTrapDamaged()
    {
        EnemyAfterimageSettings settings = ResolveSettings();
        if (settings == null || settings.Material == null || _sourceRenderers == null || _sourceRenderers.Length == 0)
        {
            return;
        }

        // 生成フローの上書き：カウンタと基準フレーム・タイマーをリセットする。
        _pendingSpawns = settings.SpawnCount;
        _hitFrame = Time.frameCount;
        _spawnTimer = 0f;
    }

    // SkinnedMesh のポーズと transform が確定する LateUpdate で撮影する。
    private void LateUpdate()
    {
        if (_pendingSpawns <= 0)
        {
            return;
        }

        // 被弾と同じフレームでは撮らず、次フレームから始める。
        if (Time.frameCount <= _hitFrame)
        {
            return;
        }

        float spawnInterval = ResolveSettings() != null ? _settings.SpawnInterval : 0f;

        if (spawnInterval <= 0f)
        {
            // 毎フレーム生成。
            SpawnSnapshot();
            _pendingSpawns--;
            return;
        }

        // 間隔指定あり。初回は _spawnTimer が 0 のため即発火する。
        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer <= 0f)
        {
            SpawnSnapshot();
            _pendingSpawns--;
            _spawnTimer += spawnInterval;
        }
    }

    // 現在の敵モデルのスナップショットを1個生成する。
    private void SpawnSnapshot()
    {
        EnemyAfterimageSettings settings = ResolveSettings();
        if (settings == null || settings.Material == null)
        {
            return;
        }

        GameObject root = new GameObject("EnemyAfterimage");
        // 残像は敵に追従させず、生成時点の姿をワールドに固定するため親を持たせない。
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        List<Renderer> imageRenderers = new List<Renderer>();
        // BakeMesh で作った動的メッシュ（破棄対象）。共有メッシュはここに入れない。
        List<Mesh> ownedMeshes = new List<Mesh>();

        for (int i = 0; i < _sourceRenderers.Length; i++)
        {
            Renderer source = _sourceRenderers[i];
            if (source == null)
            {
                continue;
            }

            Mesh mesh = null;
            bool owned = false;

            SkinnedMeshRenderer smr = source as SkinnedMeshRenderer;
            if (smr != null)
            {
                // 現在のポーズを固定メッシュとして焼き付ける（スケール込み）。
                mesh = new Mesh();
                smr.BakeMesh(mesh, true);
                owned = true;
            }
            else
            {
                MeshFilter filter = source.GetComponent<MeshFilter>();
                if (filter != null)
                {
                    // 静的メッシュはそのまま流用（破棄しない）。
                    mesh = filter.sharedMesh;
                }
            }

            if (mesh == null)
            {
                continue;
            }

            GameObject child = new GameObject("AfterimagePart");
            child.transform.SetParent(root.transform, false);

            if (owned)
            {
                // BakeMesh はスケールを焼き込むため、位置・回転のみ合わせスケールは1にする。
                child.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                child.transform.localScale = source.transform.lossyScale;
                ownedMeshes.Add(mesh);
            }
            else
            {
                // 静的メッシュは元 transform のスケールも合わせる。
                child.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                child.transform.localScale = source.transform.lossyScale;
            }

            MeshFilter childFilter = child.AddComponent<MeshFilter>();
            childFilter.sharedMesh = mesh;

            MeshRenderer childRenderer = child.AddComponent<MeshRenderer>();
            // サブメッシュ数に合わせて同じ残像マテリアルを並べる。
            int subMeshCount = Mathf.Max(1, mesh.subMeshCount);
            Material[] materials = new Material[subMeshCount];
            for (int m = 0; m < subMeshCount; m++)
            {
                materials[m] = settings.Material;
            }
            childRenderer.sharedMaterials = materials;

            // 残像は影を落とさない・受けない。
            childRenderer.shadowCastingMode = ShadowCastingMode.Off;
            childRenderer.receiveShadows = false;

            imageRenderers.Add(childRenderer);
        }

        // 撮影対象が1つも無ければ空の残像を作らない。
        if (imageRenderers.Count == 0)
        {
            Destroy(root);
            return;
        }

        EnemyAfterimageInstance instance = root.AddComponent<EnemyAfterimageInstance>();
        instance.Initialize(settings.FadeDuration, settings.StartAlpha, settings.Color, imageRenderers.ToArray(), ownedMeshes);
    }
}
