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
    private const string EnemyDoorBlockerLayerName =
        "DoorEnemyBlocker";
    private const float ExclusionSafetyMargin = 0.1f;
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
        int enemyDoorBlockerLayer = LayerMask.NameToLayer(
            EnemyDoorBlockerLayerName
        );

        if (groundLayer < 0 || obstacleLayer < 0)
        {
            Debug.LogError(
                "[RuntimeNavigation] Ground/Obstacle layer is missing.",
                this
            );
            return;
        }

        int navigationLayerMask =
            (1 << groundLayer) |
            (1 << obstacleLayer);

        if (enemyDoorBlockerLayer < 0)
        {
            Debug.LogError(
                $"[RuntimeNavigation] " +
                $"{EnemyDoorBlockerLayerName} layer is missing. " +
                "Closed doors will not affect enemy navigation.",
                this
            );
        }
        else
        {
            navigationLayerMask |=
                1 << enemyDoorBlockerLayer;
        }

        if (!HasGroundCollider(groundLayer))
        {
            // タイトル等のゲームプレイ用床がないシーンでは何も構築しない。
            Destroy(gameObject);
            return;
        }

        _surface = gameObject.AddComponent<NavMeshSurface>();
        _surface.collectObjects = CollectObjects.All;
        _surface.useGeometry =
            NavMeshCollectGeometry.PhysicsColliders;
        _surface.layerMask = navigationLayerMask;
        _surface.defaultArea =
            NavMesh.GetAreaFromName("Walkable");
        _surface.buildHeightMesh = false;

        int notWalkableArea =
            NavMesh.GetAreaFromName("Not Walkable");

        CreateSpikeExclusionVolumes(
            obstacleLayer,
            notWalkableArea
        );
        CreateDoorExclusionVolumes(
            enemyDoorBlockerLayer,
            notWalkableArea
        );

        _surface.BuildNavMesh();

        _isReady = _surface.navMeshData != null;

        if (!_isReady)
        {
            Debug.LogWarning(
                "[RuntimeNavigation] NavMesh could not be built. " +
                "Navigation users will remain idle or use their fallback.",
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

    private void CreateSpikeExclusionVolumes(
        int obstacleLayer,
        int notWalkableArea)
    {
        SpikeController[] spikes =
            FindObjectsByType<SpikeController>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
        float horizontalPadding =
            CalculateExclusionPadding();

        for (int i = 0; i < spikes.Length; i++)
        {
            SpikeController spike = spikes[i];

            if (spike == null ||
                !spike.isActiveAndEnabled)
            {
                continue;
            }

            Collider spikeCollider =
                spike.GetComponent<Collider>();

            if (spikeCollider == null ||
                !spikeCollider.enabled)
            {
                continue;
            }

            Bounds bounds = spikeCollider.bounds;
            GameObject exclusionObject =
                new GameObject(
                    $"SpikeNavMeshExclusion_{i}"
                );

            exclusionObject.layer = obstacleLayer;
            exclusionObject.transform.SetParent(
                transform,
                false
            );
            exclusionObject.transform.position =
                bounds.center;

            NavMeshModifierVolume volume =
                exclusionObject.AddComponent<
                    NavMeshModifierVolume
                >();

            volume.center = Vector3.zero;
            volume.size =
                bounds.size +
                new Vector3(
                    horizontalPadding * 2f,
                    ExclusionSafetyMargin * 2f,
                    horizontalPadding * 2f
                );
            volume.area = notWalkableArea;
        }
    }

    private void CreateDoorExclusionVolumes(
        int blockerLayer,
        int notWalkableArea)
    {
        if (blockerLayer < 0)
        {
            return;
        }

        Collider[] colliders =
            FindObjectsByType<Collider>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
        float horizontalPadding =
            CalculateExclusionPadding();
        int exclusionIndex = 0;

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider blocker = colliders[i];

            if (blocker == null ||
                !blocker.enabled ||
                blocker.isTrigger ||
                blocker.gameObject.layer != blockerLayer)
            {
                continue;
            }

            Bounds bounds = blocker.bounds;
            GameObject exclusionObject = new GameObject(
                $"DoorNavMeshExclusion_{exclusionIndex++}"
            );

            exclusionObject.layer = blockerLayer;
            exclusionObject.transform.SetParent(transform, false);
            exclusionObject.transform.position = bounds.center;

            NavMeshModifierVolume volume =
                exclusionObject.AddComponent<NavMeshModifierVolume>();

            volume.center = Vector3.zero;
            volume.size = bounds.size + new Vector3(
                horizontalPadding * 2f,
                ExclusionSafetyMargin * 2f,
                horizontalPadding * 2f
            );
            volume.area = notWalkableArea;
        }
    }

    private float CalculateExclusionPadding()
    {
        NavMeshBuildSettings buildSettings =
            NavMesh.GetSettingsByID(
                _surface.agentTypeID
            );
        float maximumEnemyRadius = 0f;
        EnemyController[] enemies =
            FindObjectsByType<EnemyController>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < enemies.Length; i++)
        {
            CharacterController controller =
                enemies[i] != null
                    ? enemies[i].CharacterController
                    : null;

            if (controller == null)
            {
                continue;
            }

            Vector3 scale =
                controller.transform.lossyScale;
            float worldRadius =
                controller.radius *
                Mathf.Max(
                    Mathf.Abs(scale.x),
                    Mathf.Abs(scale.z)
                );

            maximumEnemyRadius =
                Mathf.Max(
                    maximumEnemyRadius,
                    worldRadius
                );
        }

        return
            Mathf.Max(
                0f,
                maximumEnemyRadius -
                buildSettings.agentRadius
            ) +
            ExclusionSafetyMargin;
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
