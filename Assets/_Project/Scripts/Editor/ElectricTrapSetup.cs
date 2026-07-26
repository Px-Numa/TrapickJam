using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class ElectricTrapSetup
{
    private const string ModelPath = "Assets/_Project/Models/Traps/Electric/ElectricTrap.fbx";
    private const string PrefabPath = "Assets/_Project/Prefabs/Trap/ElectricTrap.prefab";
    private const string ControllerPath =
        "Assets/_Project/Models/Traps/Electric/ElectricTrapAnimator.controller";
    // ElectricTrap.fbx is authored in centimetres. These values keep the imported
    // visual at the same size as the prefab and put its visual centre on the trap root.
    private const float ModelScale = 26.55f;
    private const float ModelCenterY = 0.2296575f;
    private static readonly Vector3 ModelHalfExtents =
        new Vector3(0.353115f, 0.4951575f, 0.353115f);

    private static readonly string[] StateNames =
    {
        "ElectricTrap_Idle",
        "ElectricTrap_Charge",
        "ElectricTrap_Discharge",
        "ElectricTrap_WaterDischarge",
        "ElectricTrap_Cooldown",
        "ElectricTrap_Ready"
    };

    [InitializeOnLoadMethod]
    private static void ScheduleImportedModelSetup()
    {
        EditorApplication.delayCall += EnsureImportedModel;
    }

    [MenuItem("Tools/TrapickJam/Apply Imported Electric Trap Model")]
    private static void EnsureImportedModel()
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (modelAsset == null || prefabAsset == null || UsesImportedModel(prefabAsset, modelAsset))
        {
            return;
        }

        AnimatorController controller = CreateAnimatorController();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            ElectricTrap trap = root.GetComponent<ElectricTrap>();
            Transform oldModel = root.transform.Find("ElectricTrapModel");
            PreserveRuntimeVisuals(root.transform, trap, oldModel);

            if (oldModel != null)
            {
                UnityEngine.Object.DestroyImmediate(oldModel.gameObject);
            }

            GameObject importedModel =
                PrefabUtility.InstantiatePrefab(modelAsset, root.transform) as GameObject;
            if (importedModel == null)
            {
                throw new InvalidOperationException("ElectricTrap.fbxをPrefabへ配置できませんでした。");
            }

            importedModel.name = "ElectricTrapModel";
            importedModel.transform.SetLocalPositionAndRotation(
                new Vector3(0f, -ModelCenterY, 0f),
                Quaternion.Euler(-90f, 0f, 0f));
            importedModel.transform.localScale = Vector3.one * ModelScale;

            Animator animator = importedModel.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                animator = importedModel.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = controller;

            SerializedObject trapData = new SerializedObject(trap);
            trapData.FindProperty("_animator").objectReferenceValue = animator;
            trapData.ApplyModifiedPropertiesWithoutUndo();

            TrapInstance trapInstance = root.GetComponent<TrapInstance>();
            if (trapInstance != null)
            {
                SerializedObject instanceData = new SerializedObject(trapInstance);
                instanceData.FindProperty("_halfExtents").vector3Value = ModelHalfExtents;
                instanceData.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[ElectricTrap] FBXモデルへ置き換えました。", prefabAsset);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool UsesImportedModel(GameObject prefabAsset, GameObject modelAsset)
    {
        Transform model = prefabAsset.transform.Find("ElectricTrapModel");
        if (model == null)
        {
            return false;
        }

        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject);
        return source == modelAsset;
    }

    private static void PreserveRuntimeVisuals(
        Transform root,
        ElectricTrap trap,
        Transform oldModel)
    {
        if (trap == null)
        {
            throw new InvalidOperationException("ElectricTrapコンポーネントが見つかりません。");
        }

        SerializedObject trapData = new SerializedObject(trap);
        ReparentReferencedComponent<ParticleSystem>(
            trapData.FindProperty("_normalDischargeEffect"), root, "NormalDischargeFX");
        ReparentReferencedComponent<ParticleSystem>(
            trapData.FindProperty("_waterDischargeEffect"), root, "WaterDischargeFX");

        Light oldLight = trapData.FindProperty("_warningLight").objectReferenceValue as Light;
        if (oldLight != null && oldModel != null && oldLight.transform.IsChildOf(oldModel))
        {
            GameObject lightObject = new GameObject("WarningLight");
            lightObject.transform.SetParent(root, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.65f, -0.9f);
            Light newLight = lightObject.AddComponent<Light>();
            newLight.type = oldLight.type;
            newLight.color = oldLight.color;
            newLight.intensity = oldLight.intensity;
            newLight.range = oldLight.range;
            trapData.FindProperty("_warningLight").objectReferenceValue = newLight;
        }

        Transform gaugeTarget =
            trapData.FindProperty("_cooldownGaugeTarget").objectReferenceValue as Transform;
        if (gaugeTarget == null || (oldModel != null && gaugeTarget.IsChildOf(oldModel)))
        {
            GameObject targetObject = new GameObject("CooldownGaugeTarget");
            targetObject.transform.SetParent(root, false);
            targetObject.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            trapData.FindProperty("_cooldownGaugeTarget").objectReferenceValue =
                targetObject.transform;
        }

        trapData.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ReparentReferencedComponent<T>(
        SerializedProperty property,
        Transform root,
        string objectName) where T : Component
    {
        T component = property.objectReferenceValue as T;
        if (component == null)
        {
            return;
        }

        component.gameObject.name = objectName;
        component.transform.SetParent(root, true);
    }

    private static AnimatorController CreateAnimatorController()
    {
        AnimatorController controller =
            AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        while (controller.parameters.Length > 0)
        {
            controller.RemoveParameter(0);
        }
        controller.AddParameter("State", AnimatorControllerParameterType.Int);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState child in machine.states)
        {
            machine.RemoveState(child.state);
        }
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
        {
            machine.RemoveAnyStateTransition(transition);
        }

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            .ToArray();

        for (int i = 0; i < StateNames.Length; i++)
        {
            string stateName = StateNames[i];
            AnimationClip clip = clips.FirstOrDefault(candidate =>
                candidate.name.Equals(stateName, StringComparison.OrdinalIgnoreCase)
                || candidate.name.EndsWith("|" + stateName, StringComparison.OrdinalIgnoreCase));

            AnimatorState state = machine.AddState(stateName);
            state.motion = clip;
            state.writeDefaultValues = false;
            if (i == 0)
            {
                machine.defaultState = state;
            }

            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.Equals, i, "State");
            transition.hasExitTime = false;
            transition.duration = 0.08f;
            transition.canTransitionToSelf = false;

            if (clip == null)
            {
                Debug.LogWarning($"[ElectricTrap] FBX内に{stateName}が見つかりません。");
            }
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

}
