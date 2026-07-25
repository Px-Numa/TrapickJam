using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// 各ゲームシーンのGround/ObstacleコライダーからNavMeshを一度だけ構築する。
/// シーン個別のベイク作業を不要にし、将来ステージを差し替えても同じ設定を利用できる。
/// </summary>
public sealed class RuntimeNavigation : MonoBehaviour
{
    private const string GroundLayerName = "Ground";
    private const string ObstacleLayerName = "Obstacle";
    private static RuntimeNavigation _instance;

    public static bool IsReady =>
        _instance != null && _instance._isReady;

    private NavMeshSurface _surface;
    private bool _isReady;

    public static void EnsureCreated(Scene scene)
    {
        if (_instance != null)
        {
            return;
        }

        GameObject navigationObject =
            new GameObject("RuntimeNavigation");

        SceneManager.MoveGameObjectToScene(
            navigationObject,
            scene
        );

        _instance =
            navigationObject.AddComponent<RuntimeNavigation>();
    }

    private IEnumerator Start()
    {
        // Start/Awakeで生成されるステージオブジェクトを収集対象へ含めるため、
        // 最初のフレーム終端まで待ってから一度だけ構築する。
        yield return new WaitForEndOfFrame();

        Build();
    }

    private void Build()
    {
        int groundLayer = LayerMask.NameToLayer(
            GroundLayerName
        );
        int obstacleLayer = LayerMask.NameToLayer(
            ObstacleLayerName
        );

        if (groundLayer < 0 || obstacleLayer < 0)
        {
            Debug.LogError(
                "[RuntimeNavigation] Ground/Obstacle layer is missing.",
                this
            );
            return;
        }

        if (!HasGroundCollider(groundLayer))
        {
            // タイトル等のゲームプレイ用床がないシーンでは何も構築しない。
            Destroy(gameObject);
            return;
        }

        MarkSpikesNotWalkable();

        _surface = gameObject.AddComponent<NavMeshSurface>();
        _surface.collectObjects = CollectObjects.All;
        _surface.useGeometry =
            NavMeshCollectGeometry.PhysicsColliders;
        _surface.layerMask =
            (1 << groundLayer) |
            (1 << obstacleLayer);
        _surface.defaultArea =
            NavMesh.GetAreaFromName("Walkable");
        _surface.buildHeightMesh = false;
        _surface.BuildNavMesh();

        _isReady = _surface.navMeshData != null;

        if (!_isReady)
        {
            Debug.LogWarning(
                "[RuntimeNavigation] NavMesh could not be built. " +
                "Metal slime will use direct flee movement.",
                this
            );
        }
    }

    private static bool HasGroundCollider(int groundLayer)
    {
        Collider[] colliders =
            FindObjectsByType<Collider>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null &&
                colliders[i].gameObject.layer == groundLayer &&
                !colliders[i].isTrigger)
            {
                return true;
            }
        }

        return false;
    }

    private static void MarkSpikesNotWalkable()
    {
        int notWalkableArea =
            NavMesh.GetAreaFromName("Not Walkable");

        SpikeController[] spikes =
            FindObjectsByType<SpikeController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < spikes.Length; i++)
        {
            SpikeController spike = spikes[i];

            if (spike == null)
            {
                continue;
            }

            NavMeshModifier modifier =
                spike.GetComponent<NavMeshModifier>();

            if (modifier == null)
            {
                modifier =
                    spike.gameObject.AddComponent<NavMeshModifier>();
            }

            modifier.overrideArea = true;
            modifier.area = notWalkableArea;
        }
    }

    private void OnDestroy()
    {
        if (_surface != null &&
            _surface.navMeshData != null)
        {
            _surface.RemoveData();
        }

        if (_instance == this)
        {
            _instance = null;
        }
    }
}
