using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TutorialSceneBootstrap
{
    private static readonly Vector3 TutorialExitDoorPosition = new(20.5f, 0f, 45f);
    private const float TutorialExitDoorSearchRadius = 2f;
    private const string TutorialSceneName = "TutorialScene";
    private const string TutorialStageAssetsName = "TutorialStageAssets";
    private const string ArrowTrapName = "ArrowTrap";
    private const string BombTrapName = "BombTrap";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallAfterInitialSceneLoad()
    {
        InstallForActiveScene();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != TutorialSceneName)
        {
            return;
        }

        InstallForActiveScene();
    }

    private static void InstallForActiveScene()
    {
        if (SceneManager.GetActiveScene().name != TutorialSceneName
            || Object.FindFirstObjectByType<TutorialController>() != null)
        {
            return;
        }

        EnsureMessageManager();

        PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
        TrapPlacementController trapPlacement = Object.FindFirstObjectByType<TrapPlacementController>();
        HUDController hud = Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
        InventoryModelProvider inventoryProvider = Object.FindFirstObjectByType<InventoryModelProvider>();
        UIController uiController = Object.FindFirstObjectByType<UIController>(FindObjectsInactive.Include);
        InventoryWindow inventoryWindow = Object.FindFirstObjectByType<InventoryWindow>(FindObjectsInactive.Include);
        UIWindowManager uiWindowManager = Object.FindFirstObjectByType<UIWindowManager>(FindObjectsInactive.Include);
        DecoySpawner decoySpawner = Object.FindFirstObjectByType<DecoySpawner>(FindObjectsInactive.Include);
        TopDownCameraController cameraController = Camera.main != null
            ? Camera.main.GetComponent<TopDownCameraController>()
            : Object.FindFirstObjectByType<TopDownCameraController>(FindObjectsInactive.Include);

        if (player == null
            || trapPlacement == null
            || hud == null
            || inventoryProvider == null
            || uiController == null
            || decoySpawner == null)
        {
            Debug.LogError("TutorialScene is missing a required FuseScene system.");
            return;
        }

        InventoryModel inventory = inventoryProvider.Model;
        ApplyInventoryBackgroundAlpha(uiController, 0.23529412f);
        TutorialStageAssets tutorialAssets = Resources.Load<TutorialStageAssets>(TutorialStageAssetsName);
        TrapInstance arrowPrefab = tutorialAssets != null && tutorialAssets.ArrowPrefab != null
            ? tutorialAssets.ArrowPrefab
            : FindTrapPrefab(inventory, ArrowTrapName, TrapInstance.TrapCategory.Move);
        TrapInstance bombPrefab = tutorialAssets != null && tutorialAssets.BombPrefab != null
            ? tutorialAssets.BombPrefab
            : FindTrapPrefab(inventory, BombTrapName, TrapInstance.TrapCategory.Finish);
        TrapInstance[] finishDropPrefabs = tutorialAssets != null && tutorialAssets.FinishDropPrefabs != null && tutorialAssets.FinishDropPrefabs.Length > 0
            ? tutorialAssets.FinishDropPrefabs
            : new[] { arrowPrefab, bombPrefab }.Where(trap => trap != null).Distinct().ToArray();
        EnemyController[] enemies = Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EnemyController enemyTemplate = tutorialAssets != null && tutorialAssets.SlimeEnemyPrefab != null
            ? tutorialAssets.SlimeEnemyPrefab
            : FindSlimeTemplate(enemies);
        TrapDropPickup dropPickupPrefab = tutorialAssets != null && tutorialAssets.DropPickupPrefab != null
            ? tutorialAssets.DropPickupPrefab
            : FindDropPickupPrefab(enemies);

        if (arrowPrefab == null
            || bombPrefab == null
            || enemyTemplate == null
            || dropPickupPrefab == null)
        {
            Debug.LogError(
                "TutorialScene could not resolve ArrowTrap, BombTrap, Slime enemy, " +
                "or drop pickup references.");
            return;
        }

        foreach (EnemyController enemy in enemies)
        {
            enemy.gameObject.SetActive(false);
        }

        MessageSequencePlayer[] sequencePlayers = Object.FindObjectsByType<MessageSequencePlayer>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        MessageSequence guideMessage = Resources.Load<MessageSequence>("TutorialGuideMessage");
        Texture2D ihoneImage = tutorialAssets != null && tutorialAssets.IhoneImage != null
            ? tutorialAssets.IhoneImage
            : guideMessage != null ? guideMessage.CharacterImage : null;
        TutorialStoryStage storyStage = Object.FindFirstObjectByType<TutorialStoryStage>(FindObjectsInactive.Include);

        foreach (MessageSequencePlayer sequencePlayer in sequencePlayers)
        {
            sequencePlayer.enabled = false;
        }

        GameObject root = new("TutorialSystem");
        InstallMessageHudPresenter(uiController, hud);

        Transform movementStart = CreatePose(root.transform, "MovementPlayerStart", new Vector3(0f, 0f, 30f), Vector3.forward);
        Transform guideSlimeSpawn = CreatePose(root.transform, "GuideSlimeSpawn", new Vector3(0f, 0f, 42f), Vector3.back);

        TrapPlacementZone basicZone = CreateZone(
            root.transform,
            "BasicArrowZone",
            new Vector3(-10f, 0f, 36.5f),
            TrapInstance.TrapCategory.Move,
            null);

        TrapPlacementZone singleZone = CreateZone(
            root.transform,
            "SingleBombZone",
            new Vector3(0f, 0f, 36.5f),
            TrapInstance.TrapCategory.Finish,
            null);

        Transform comboFinish = CreatePose(root.transform, "ComboFinishTrapPoint", new Vector3(10f, 0.15f, 42.5f), Vector3.forward);
        TrapPlacementZone comboZone = CreateZone(
            root.transform,
            "ComboArrowZone",
            new Vector3(10f, 0f, 46.5f),
            TrapInstance.TrapCategory.Move,
            comboFinish);

        Transform singleEnemySpawn = CreatePose(root.transform, "SingleEnemySpawn", new Vector3(0f, 0f, 43f), Vector3.back);
        Transform singleEnemyGoal = CreatePose(root.transform, "SingleEnemyGoal", new Vector3(0f, 0f, 32f), Vector3.back);
        Transform decoyEnemySpawnLeft = CreatePose(root.transform, "DecoyEnemySpawnLeft", new Vector3(-5f, 0f, 34f), Vector3.right);
        Transform decoyEnemySpawnRight = CreatePose(root.transform, "DecoyEnemySpawnRight", new Vector3(5f, 0f, 34f), Vector3.left);
        Transform comboEnemySpawn = CreatePose(root.transform, "ComboEnemySpawn", new Vector3(10f, 0f, 44.5f), Vector3.forward);
        Transform comboEnemyGoal = CreatePose(root.transform, "ComboEnemyGoal", new Vector3(10f, 0f, 52f), Vector3.forward);
        GameObject exitDoor = FindExitDoor(root.transform);

        if (exitDoor == null)
        {
            Debug.LogError(
                $"TutorialScene has no Door prefab near {TutorialExitDoorPosition}.");
            Object.Destroy(root);
            return;
        }

        GameObject hintObject = new("TutorialHintView");
        TutorialHintView hintView = hintObject.AddComponent<TutorialHintView>();
        hintView.SetCharacterImage(ihoneImage);
        TutorialController controller = root.AddComponent<TutorialController>();
        controller.ApplyDialogueOverrides(tutorialAssets);
        controller.ApplyPostTutorialLoadout(tutorialAssets);
        controller.Configure(
            player,
            trapPlacement,
            hud,
            inventoryProvider,
            uiWindowManager,
            inventoryWindow,
            decoySpawner,
            cameraController,
            hintView,
            storyStage,
            tutorialAssets != null ? tutorialAssets.MeguNormalImage : null,
            tutorialAssets != null ? tutorialAssets.MeguPinchImage : null,
            tutorialAssets != null ? tutorialAssets.MeguVictoryImage : null,
            ihoneImage,
            ihoneImage,
            arrowPrefab,
            bombPrefab,
            finishDropPrefabs,
            enemyTemplate,
            dropPickupPrefab,
            movementStart,
            guideSlimeSpawn,
            basicZone,
            singleZone,
            comboZone,
            comboFinish,
            decoyEnemySpawnLeft,
            decoyEnemySpawnRight,
            singleEnemySpawn,
            singleEnemyGoal,
            comboEnemySpawn,
            comboEnemyGoal,
            exitDoor,
            enemies);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 開発者向けの即クリアコマンド。製品ビルドでは付与しない。
        root.AddComponent<TutorialSkipDevCommand>().Configure(controller);
#endif
    }

    private static void EnsureMessageManager()
    {
        if (MessageManager.Instance != null
            || Object.FindFirstObjectByType<MessageManager>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        new GameObject(nameof(MessageManager)).AddComponent<MessageManager>();
    }

    private static void InstallMessageHudPresenter(UIController uiController, HUDController hud)
    {
        Canvas hudCanvas = hud.GetComponentInParent<Canvas>();
        GameObject host = hudCanvas != null ? hudCanvas.gameObject : uiController.gameObject;
        UISlideHider slideHider = Object.FindFirstObjectByType<UISlideHider>(FindObjectsInactive.Include);

        if (slideHider == null)
        {
            slideHider = host.GetComponent<UISlideHider>();
        }

        if (slideHider == null)
        {
            // Fallback for scenes without the result HUD hider: move only the HUD canvas top-level groups.
            slideHider = host.AddComponent<UISlideHider>();
            slideHider.SetCollectRecursively(false);
        }

        TutorialMessageHudPresenter presenter = host.GetComponent<TutorialMessageHudPresenter>();

        if (presenter == null)
        {
            presenter = host.AddComponent<TutorialMessageHudPresenter>();
        }

        presenter.Configure(slideHider);
    }

    private static TrapInstance FindTrapPrefab(
        InventoryModel inventory,
        string requiredName,
        TrapInstance.TrapCategory category)
    {
        TrapInstance fallback = null;

        foreach (TrapSlot slot in inventory.HotbarSlots.Concat(inventory.InventorySlots))
        {
            TrapInstance prefab = slot.TrapPrefab;

            if (prefab == null || prefab.Category != category)
            {
                continue;
            }

            fallback ??= prefab;

            if (IsNamedTrap(prefab, requiredName))
            {
                return prefab;
            }
        }

        return fallback;
    }

    private static bool IsNamedTrap(TrapInstance prefab, string requiredName)
    {
        string rootName = prefab.transform.root.name;
        string displayName = prefab.DisplayName ?? string.Empty;

        return rootName.Contains(requiredName, System.StringComparison.OrdinalIgnoreCase)
            || prefab.name.Contains(requiredName, System.StringComparison.OrdinalIgnoreCase)
            || displayName.Contains(requiredName, System.StringComparison.OrdinalIgnoreCase);
    }

    private static EnemyController FindSlimeTemplate(EnemyController[] enemies)
    {
        return enemies.FirstOrDefault(enemy => enemy != null && enemy.GetComponent<SlimeBehaviour>() != null);
    }

    private static TrapDropPickup FindDropPickupPrefab(EnemyController[] enemies)
    {
        return enemies
            .Where(enemy => enemy != null)
            .Select(enemy => enemy.GetComponent<EnemyTrapDropper>())
            .Where(dropper => dropper != null)
            .Select(dropper => dropper.DropPickupPrefab)
            .FirstOrDefault(prefab => prefab != null);
    }

    private static TrapPlacementZone CreateZone(
        Transform parent,
        string name,
        Vector3 position,
        TrapInstance.TrapCategory category,
        Transform directionTarget)
    {
        GameObject zoneObject = new(name);
        zoneObject.transform.SetParent(parent);
        zoneObject.transform.position = position;
        TrapPlacementZone zone = zoneObject.AddComponent<TrapPlacementZone>();
        zone.Configure(category, directionTarget);
        return zone;
    }

    private static Transform CreatePose(Transform parent, string name, Vector3 position, Vector3 forward)
    {
        GameObject pose = new(name);
        pose.transform.SetParent(parent);
        pose.transform.position = position;
        pose.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        return pose.transform;
    }

    private static GameObject FindExitDoor(Transform parent)
    {
        DoorAnimationEventRelay relay = Object.FindObjectsByType<DoorAnimationEventRelay>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None)
            .Where(candidate => candidate != null)
            .OrderBy(candidate =>
                (candidate.transform.position - TutorialExitDoorPosition).sqrMagnitude)
            .FirstOrDefault();

        if (relay == null
            || (relay.transform.position - TutorialExitDoorPosition).sqrMagnitude
                > TutorialExitDoorSearchRadius * TutorialExitDoorSearchRadius)
        {
            return null;
        }

        GameObject door = relay.gameObject;
        door.name = "TutorialExitDoor";
        door.transform.SetParent(parent, true);

        // Keep the relay because the animation clip sends its completion event to this component.
        // The tutorial already releases collision itself and does not use StageEnemyClearController.
        relay.IgnoreStageClearNotification();
        return door;
    }

    private static void ApplyInventoryBackgroundAlpha(UIController uiController, float alpha)
    {
        Image[] images = uiController.GetComponentsInChildren<Image>(true);

        foreach (Image image in images)
        {
            Color color = image.color;

            if (color.r >= 0.95f && color.g >= 0.7f && color.g <= 0.85f && color.b <= 0.45f)
            {
                color.a = alpha;
                image.color = color;
                return;
            }
        }
    }
}
