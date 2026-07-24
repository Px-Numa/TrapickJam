using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TutorialSceneBootstrap
{
    private const string TutorialSceneName = "TutorialScene";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (SceneManager.GetActiveScene().name != TutorialSceneName
            || Object.FindFirstObjectByType<TutorialController>() != null)
        {
            return;
        }

        PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
        TrapPlacementController trapPlacement = Object.FindFirstObjectByType<TrapPlacementController>();
        HUDController hud = Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
        InventoryModelProvider inventoryProvider = Object.FindFirstObjectByType<InventoryModelProvider>();
        UIController uiController = Object.FindFirstObjectByType<UIController>(FindObjectsInactive.Include);
        InventoryWindow inventoryWindow = Object.FindFirstObjectByType<InventoryWindow>(FindObjectsInactive.Include);
        UIWindowManager uiWindowManager = Object.FindFirstObjectByType<UIWindowManager>(FindObjectsInactive.Include);

        if (player == null || trapPlacement == null || hud == null || inventoryProvider == null || uiController == null)
        {
            Debug.LogError("TutorialScene is missing a required FuseScene system.");
            return;
        }

        InventoryModel inventory = inventoryProvider.Model;
        ApplyInventoryBackgroundAlpha(uiController, 0.23529412f);
        TrapInstance arrowPrefab = FindTrapPrefab(inventory, TrapInstance.TrapCategory.Move);
        TrapInstance bombPrefab = FindTrapPrefab(inventory, TrapInstance.TrapCategory.Finish);
        EnemyController[] enemies = Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EnemyController enemyTemplate = enemies.FirstOrDefault(enemy => enemy.name == "Enemy") ?? enemies.FirstOrDefault();
        TrapDropPickup dropPickupPrefab = enemies
            .Select(enemy => enemy.GetComponent<EnemyTrapDropper>())
            .Where(dropper => dropper != null)
            .Select(dropper => dropper.DropPickupPrefab)
            .FirstOrDefault(prefab => prefab != null);

        if (arrowPrefab == null || bombPrefab == null || enemyTemplate == null || dropPickupPrefab == null)
        {
            Debug.LogError("TutorialScene could not resolve trap or enemy prefab references from FuseScene.");
            return;
        }

        foreach (EnemyController enemy in enemies)
        {
            enemy.gameObject.SetActive(false);
        }

        foreach (TrapInstance trap in Object.FindObjectsByType<TrapInstance>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Object.Destroy(trap.transform.root.gameObject);
        }

        MessageSequencePlayer[] sequencePlayers = Object.FindObjectsByType<MessageSequencePlayer>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        MessageSequence guideMessage = Resources.Load<MessageSequence>("TutorialGuideMessage");
        Texture ihoneImage = guideMessage != null ? guideMessage.CharacterImage : null;

        foreach (MessageSequencePlayer sequencePlayer in sequencePlayers)
        {
            sequencePlayer.enabled = false;
        }

        GameObject root = new("TutorialSystem");

        Transform movementStart = CreatePose(root.transform, "MovementPlayerStart", new Vector3(0f, 0f, 30f), Vector3.forward);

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
        Transform comboEnemySpawn = CreatePose(root.transform, "ComboEnemySpawn", new Vector3(10f, 0f, 44.5f), Vector3.forward);
        Transform comboEnemyGoal = CreatePose(root.transform, "ComboEnemyGoal", new Vector3(10f, 0f, 52f), Vector3.forward);
        GameObject exitGate = CreateExitGate(root.transform);

        GameObject hintObject = new("TutorialHintView");
        TutorialHintView hintView = hintObject.AddComponent<TutorialHintView>();
        hintView.SetCharacterImage(ihoneImage);
        TutorialController controller = root.AddComponent<TutorialController>();
        controller.Configure(
            player,
            trapPlacement,
            hud,
            inventoryProvider,
            uiWindowManager,
            inventoryWindow,
            hintView,
            arrowPrefab,
            bombPrefab,
            enemyTemplate,
            dropPickupPrefab,
            movementStart,
            basicZone,
            singleZone,
            comboZone,
            comboFinish,
            singleEnemySpawn,
            singleEnemyGoal,
            comboEnemySpawn,
            comboEnemyGoal,
            exitGate,
            enemies);
    }

    private static TrapInstance FindTrapPrefab(InventoryModel inventory, TrapInstance.TrapCategory category)
    {
        foreach (TrapSlot slot in inventory.HotbarSlots)
        {
            if (slot.TrapPrefab != null && slot.TrapPrefab.Category == category)
            {
                return slot.TrapPrefab;
            }
        }

        foreach (TrapSlot slot in inventory.InventorySlots)
        {
            if (slot.TrapPrefab != null && slot.TrapPrefab.Category == category)
            {
                return slot.TrapPrefab;
            }
        }

        return null;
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

    private static GameObject CreateExitGate(Transform parent)
    {
        GameObject gate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gate.name = "TutorialExitGate";
        gate.transform.SetParent(parent);
        gate.transform.position = new Vector3(20f, 1.5f, 45f);
        gate.transform.localScale = new Vector3(1f, 3f, 9f);
        Renderer renderer = gate.GetComponent<Renderer>();

        if (renderer != null)
        {
            renderer.material.color = new Color(0.12f, 0.16f, 0.24f);
        }

        return gate;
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
