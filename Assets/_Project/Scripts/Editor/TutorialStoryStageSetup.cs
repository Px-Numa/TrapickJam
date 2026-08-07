using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TutorialStoryStageSetup
{
    private const string TutorialScenePath = "Assets/_Project/Scenes/TutorialScene.unity";
    private const string TrapHouseModelPath = "Assets/_Project/Models/Dungeon/TrapHouse.fbx";
    private const string StoryStagePrefabPath = "Assets/_Project/Prefabs/Tutorial/TrapHouseStoryStage.prefab";
    private const string TutorialStageAssetsPath = "Assets/Resources/TutorialStageAssets.asset";
    private const string MeguNormalPath = "Assets/_Project/Images/yukkuri_megu/yukkuri_megu_normal.png";
    private const string MeguPinchPath = "Assets/_Project/Images/yukkuri_megu/yukkuri_megu_pinch.png";
    private const string MeguVictoryPath = "Assets/_Project/Images/yukkuri_megu/yukkuri_megu_gekiha.png";
    private const string IhonePath = "Assets/_Project/Images/IHone/IHone.png";

    [MenuItem("TrapickJam/Tutorial/Setup Story Stage")]
    public static void SetupStoryStage()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(TrapHouseModelPath);
        if (model == null)
        {
            throw new FileNotFoundException("TrapHouse model was not found.", TrapHouseModelPath);
        }

        EnsureFolder("Assets/_Project/Prefabs", "Tutorial");
        GameObject prefab = CreateOrReplaceStagePrefab(model);
        WireStoryPortraits();
        EnsureStageInTutorialScene(prefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[TutorialStoryStageSetup] TrapHouse story stage and portraits are ready.");
    }

    // Unity -executeMethod entry point.
    public static void SetupStoryStageBatch()
    {
        SetupStoryStage();
    }

    // Unity -executeMethod entry point. Read-only validation; it does not save assets or scenes.
    public static void ValidateStoryStageBatch()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StoryStagePrefabPath);
        if (prefab == null)
        {
            throw new FileNotFoundException("Story stage prefab was not found.", StoryStagePrefabPath);
        }

        TutorialStoryStage prefabStage = prefab.GetComponent<TutorialStoryStage>();
        if (prefabStage == null || prefabStage.PlayerStart == null || prefabStage.ExitPoint == null)
        {
            throw new MissingReferenceException("Story stage markers are not fully wired.");
        }

        BoxCollider[] colliders = prefab.GetComponentsInChildren<BoxCollider>(true);
        if (colliders.Length < 10)
        {
            throw new UnityException($"Expected persistent mesh-fitted shop colliders, but found only {colliders.Length}.");
        }

        Transform strayCube = FindDescendant(prefab.transform, "Cube");
        if (strayCube != null && strayCube.gameObject.activeSelf)
        {
            throw new UnityException("The unintended default Cube must be disabled in the story stage prefab.");
        }

        TutorialStageAssets assets = AssetDatabase.LoadAssetAtPath<TutorialStageAssets>(TutorialStageAssetsPath);
        if (assets == null || assets.MeguNormalImage == null || assets.MeguPinchImage == null ||
            assets.MeguVictoryImage == null || assets.IhoneImage == null)
        {
            throw new MissingReferenceException("Story dialogue portraits are not fully wired.");
        }

        EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);
        TutorialStoryStage[] sceneStages = Object.FindObjectsByType<TutorialStoryStage>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        if (sceneStages.Length != 1)
        {
            throw new UnityException("TutorialScene must contain exactly one story stage.");
        }

        if (!PrefabUtility.IsPartOfPrefabInstance(sceneStages[0]))
        {
            throw new UnityException("TutorialScene story stage must remain a prefab instance.");
        }

        Debug.Log($"[TutorialStoryStageSetup] Validation passed: prefab, {colliders.Length} fitted colliders, portraits, and scene instance are ready.");
    }

    private static GameObject CreateOrReplaceStagePrefab(GameObject model)
    {
        GameObject root = new("TrapHouseStoryStage");

        try
        {
            TutorialStoryStage stage = root.AddComponent<TutorialStoryStage>();
            GameObject interior = new("InteriorRoot");
            interior.transform.SetParent(root.transform, false);

            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            modelInstance.name = "TrapHouseVisual";
            modelInstance.transform.SetParent(interior.transform, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            Transform strayCube = FindDescendant(modelInstance.transform, "Cube");
            if (strayCube != null)
            {
                strayCube.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(strayCube.gameObject);
            }

            AddMeshFittedColliders(modelInstance);
            Vector3 exitPosition = ResolveDoorExitPosition(root.transform, modelInstance);
            Vector3 exitDirection = new Vector3(exitPosition.x, 0f, exitPosition.z).normalized;

            Transform playerStart = CreateMarker(root.transform, "PlayerStart", new Vector3(0f, 0f, 0f), Vector3.forward);
            Transform exitPoint = CreateMarker(root.transform, "ExitPoint", exitPosition, exitDirection);
            stage.Configure(interior, playerStart, exitPoint, 0.85f);

            return PrefabUtility.SaveAsPrefabAsset(root, StoryStagePrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void EnsureStageInTutorialScene(GameObject prefab)
    {
        string prefabGuid = AssetDatabase.AssetPathToGUID(StoryStagePrefabPath);
        string sceneYaml = File.ReadAllText(TutorialScenePath);
        if (sceneYaml.Contains(prefabGuid))
        {
            // Preserve scene-instance position and scale tuned by the level author.
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = "TrapHouseStoryStage";
        instance.transform.SetPositionAndRotation(new Vector3(0f, 0f, -30f), Quaternion.identity);
        EditorSceneManager.MarkSceneDirty(scene);

        if (!EditorSceneManager.SaveScene(scene))
        {
            throw new IOException($"Failed to save scene: {TutorialScenePath}");
        }
    }

    private static void WireStoryPortraits()
    {
        TutorialStageAssets assets = AssetDatabase.LoadAssetAtPath<TutorialStageAssets>(TutorialStageAssetsPath);
        if (assets == null)
        {
            throw new FileNotFoundException("TutorialStageAssets was not found.", TutorialStageAssetsPath);
        }

        SerializedObject serialized = new(assets);
        SetObjectReference(serialized, "_meguNormalImage", MeguNormalPath);
        SetObjectReference(serialized, "_meguPinchImage", MeguPinchPath);
        SetObjectReference(serialized, "_meguVictoryImage", MeguVictoryPath);
        SetObjectReference(serialized, "_ihoneImage", IhonePath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(assets);
    }

    private static void SetObjectReference(SerializedObject serialized, string propertyName, string assetPath)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        Object asset = AssetDatabase.LoadAssetAtPath<Object>(assetPath);

        if (property == null || asset == null)
        {
            throw new MissingReferenceException($"Could not wire {propertyName} from {assetPath}.");
        }

        property.objectReferenceValue = asset;
    }

    private static void AddMeshFittedColliders(GameObject modelInstance)
    {
        foreach (MeshFilter filter in modelInstance.GetComponentsInChildren<MeshFilter>(true))
        {
            string name = filter.name;
            bool isArchitecture = name.StartsWith("ENV_", System.StringComparison.Ordinal);
            bool isFixture = name.StartsWith("FIX_", System.StringComparison.Ordinal);
            bool isCrate = name.StartsWith("PROP_Crate_B", System.StringComparison.Ordinal);
            if ((!isArchitecture && !isFixture && !isCrate) || filter.sharedMesh == null)
            {
                continue;
            }

            BoxCollider collider = filter.gameObject.AddComponent<BoxCollider>();
            collider.center = filter.sharedMesh.bounds.center;
            collider.size = filter.sharedMesh.bounds.size;
        }
    }

    private static Vector3 ResolveDoorExitPosition(Transform stageRoot, GameObject modelInstance)
    {
        Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
        Bounds doorBounds = default;
        bool foundDoor = false;

        foreach (Renderer renderer in renderers)
        {
            if (!renderer.name.StartsWith("ENV_DoorFrame_", System.StringComparison.Ordinal))
            {
                continue;
            }

            if (foundDoor)
            {
                doorBounds.Encapsulate(renderer.bounds);
            }
            else
            {
                doorBounds = renderer.bounds;
                foundDoor = true;
            }
        }

        if (!foundDoor)
        {
            throw new MissingReferenceException("TrapHouse door frame meshes were not found.");
        }

        Vector3 doorCenter = stageRoot.InverseTransformPoint(doorBounds.center);
        doorCenter.y = 0f;
        Vector3 direction = new Vector3(doorCenter.x, 0f, doorCenter.z).normalized;
        return doorCenter - direction * 0.35f;
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
            {
                return child;
            }
        }

        return null;
    }

    private static Transform CreateMarker(Transform parent, string name, Vector3 position, Vector3 forward)
    {
        GameObject marker = new(name);
        marker.transform.SetParent(parent, false);
        marker.transform.localPosition = position;
        marker.transform.localRotation = Quaternion.LookRotation(forward, Vector3.up);
        return marker.transform;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
