using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class HoeTrapAnimatorSetup
{
    private const string ModelPath = "Assets/_Project/Models/Traps/Hoe/Mulberry 2.fbx";
    private const string ControllerPath = "Assets/_Project/Models/Traps/Hoe/HoeTrapAnimator.controller";
    private const string PrefabPath = "Assets/_Project/Prefabs/Trap/HoeTrap.prefab";

    [MenuItem("Tools/TrapickJam/Setup Hoe Trap Animator")]
    public static void Setup()
    {
        AnimationClip activeClip = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(clip => clip.name.Contains("HoeHandle") && !clip.name.StartsWith("__preview__"));
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        if (activeClip == null || controller == null)
        {
            Debug.LogError("[HoeTrap] Mulberry 2 handle Action or Animator Controller was not found.");
            return;
        }

        AnimatorState idleState = controller.layers[0].stateMachine.defaultState;
        AnimatorState activeState = idleState != null && idleState.transitions.Length > 0
            ? idleState.transitions[0].destinationState
            : null;

        if (idleState == null || activeState == null)
        {
            Debug.LogError("[HoeTrap] idle or active state was not found.");
            return;
        }

        idleState.motion = null;
        idleState.writeDefaultValues = false;
        activeState.motion = activeClip;
        activeState.writeDefaultValues = false;
        AnimatorStateTransition transition = idleState.transitions[0];
        transition.hasExitTime = false;
        transition.duration = 0f;
        EditorUtility.SetDirty(controller);

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform modelRoot = prefabRoot.transform.Cast<Transform>()
                .FirstOrDefault(child => child.name.StartsWith("Mulberry 2"));
            if (modelRoot == null)
            {
                Debug.LogError("[HoeTrap] Mulberry 2 model root was not found in the prefab.");
                return;
            }

            Animator modelAnimator = modelRoot.GetComponent<Animator>();
            if (modelAnimator == null)
            {
                modelAnimator = modelRoot.gameObject.AddComponent<Animator>();
            }

            modelAnimator.runtimeAnimatorController = controller;
            modelAnimator.applyRootMotion = false;
            modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            HoeTrap trap = prefabRoot.GetComponent<HoeTrap>();
            SerializedObject trapData = new SerializedObject(trap);
            trapData.FindProperty("_animator").objectReferenceValue = modelAnimator;
            trapData.ApplyModifiedPropertiesWithoutUndo();

            Animator outerAnimator = prefabRoot.GetComponent<Animator>();
            if (outerAnimator != null && outerAnimator != modelAnimator)
            {
                Object.DestroyImmediate(outerAnimator);
            }

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[HoeTrap] Animator now uses '{activeClip.name}' from Mulberry 2.fbx.");
    }
}
