using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class SpringTrapSetup
{
    private const string ModelPath = "Assets/_Project/Models/Traps/Spring/SpringTrap.fbx";
    private const string ControllerPath = "Assets/_Project/Models/Traps/Spring/SpringTrapAnimator.controller";
    private const string PrefabPath = "Assets/_Project/Prefabs/Trap/SpringTrap.prefab";

    [InitializeOnLoadMethod]
    private static void CreateMissingPrefabAfterReload()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            EditorApplication.delayCall += Setup;
        }
    }

    [MenuItem("Tools/TrapickJam/Setup Spring Trap")]
    public static void Setup()
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(candidate => !candidate.name.StartsWith("__preview__"));
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);

        if (model == null || clip == null)
        {
            Debug.LogError("[SpringTrap] Model or animation clip was not found in SpringTrap.fbx.");
            return;
        }

        AnimatorController controller = CreateController(clip);
        GameObject root = new GameObject("SpringTrap");

        try
        {
            root.layer = LayerMask.NameToLayer("Trap");
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            modelInstance.name = "SpringTrapModel";
            modelInstance.transform.SetParent(root.transform, false);
            SetLayerRecursively(modelInstance, root.layer);

            Animator animator = modelInstance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = modelInstance.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            Bounds bounds = CalculateBounds(modelInstance);
            collider.center = root.transform.InverseTransformPoint(bounds.center);
            collider.size = bounds.size;

            TrapInstance instance = root.AddComponent<TrapInstance>();
            SpringTrap trap = root.AddComponent<SpringTrap>();

            SerializedObject instanceData = new SerializedObject(instance);
            instanceData.FindProperty("_displayName").stringValue = "スプリングトラップ";
            instanceData.FindProperty("_halfExtents").vector3Value = bounds.extents;
            instanceData.FindProperty("_category").enumValueIndex = (int)TrapInstance.TrapCategory.Move;
            instanceData.FindProperty("_overview").stringValue = "踏んだ敵を前方と上方へ跳ね飛ばす罠。";
            instanceData.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject trapData = new SerializedObject(trap);
            trapData.FindProperty("_animator").objectReferenceValue = animator;
            trapData.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            TrapInstance prefabInstance = prefab.GetComponent<TrapInstance>();
            SerializedObject prefabData = new SerializedObject(prefabInstance);
            prefabData.FindProperty("_sourcePrefab").objectReferenceValue = prefabInstance;
            prefabData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(prefabInstance);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SpringTrap] Created {PrefabPath} with animation '{clip.name}'.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static AnimatorController CreateController(AnimationClip clip)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Activate", AnimatorControllerParameterType.Trigger);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = machine.AddState("Idle");
        AnimatorState activate = machine.AddState("Activate");
        idle.writeDefaultValues = false;
        activate.motion = clip;
        activate.writeDefaultValues = false;
        machine.defaultState = idle;
        AnimatorStateTransition transition = idle.AddTransition(activate);
        transition.AddCondition(AnimatorConditionMode.If, 0f, "Activate");
        transition.hasExitTime = false;
        transition.duration = 0f;
        return controller;
    }

    private static Bounds CalculateBounds(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers.Skip(1))
        {
            bounds.Encapsulate(renderer.bounds);
        }
        return bounds;
    }

    private static void SetLayerRecursively(GameObject target, int layer)
    {
        target.layer = layer;
        foreach (Transform child in target.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }
}
