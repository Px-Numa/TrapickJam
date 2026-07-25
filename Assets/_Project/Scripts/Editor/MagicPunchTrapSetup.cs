#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class MagicPunchTrapSetup
{
    private const string ModelFolder = "Assets/_Project/Models/Traps/MagicPunchTrap";
    private const string MaterialFolder = ModelFolder + "/Materials";
    private const string PrefabPath = "Assets/_Project/Prefabs/Trap/MagicPunchTrap.prefab";
    private const string ClipPath = ModelFolder + "/MagicPunch_Fire.anim";
    private const string ControllerPath = ModelFolder + "/MagicPunchTrap.controller";
    private const string BaseModelPath = ModelFolder + "/RocketPunch.fbx";
    private const string PunchModelPath = ModelFolder + "/RocketPunch 1.fbx";
    private const string SetupVersionKey = "TrapickJam.MagicPunchTrapSetup.v7";

    [InitializeOnLoadMethod]
    private static void CreateMissingPrefabOnReload()
    {
        // 既にPrefabが存在する場合は起動時に作り直さない。
        // 毎回一時GameObjectを生成・破棄すると、Inspectorが破棄済みTransformを
        // 参照したままになりSerializedObjectNotCreatableExceptionが発生することがある。
        bool prefabIsMissing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null;
        if (prefabIsMissing && !SessionState.GetBool(SetupVersionKey, false))
        {
            SessionState.SetBool(SetupVersionKey, true);
            EditorApplication.delayCall += CreateAssets;
        }
    }

    [MenuItem("Tools/TrapickJam/Setup Magic Punch Trap")]
    public static void CreateAssets()
    {
        EnsureFolder("Assets/_Project/Models", "Traps");
        EnsureFolder("Assets/_Project/Models/Traps", "MagicPunchTrap");
        EnsureFolder(ModelFolder, "Materials");

        Material purple = CreateMaterial("MAT_MagicPunch_Purple", new Color(0.45f, 0.03f, 0.9f), 3f);
        Material blue = CreateMaterial("MAT_MagicPunch_Blue", new Color(0.02f, 0.35f, 1f), 2f);
        Material dark = CreateMaterial("MAT_MagicPunch_Portal", new Color(0.015f, 0.002f, 0.03f), 0.2f);
        Material skin = CreateMaterial("MAT_MagicPunch_Skin", new Color(0.58f, 0.24f, 0.12f), 0f);
        Material skinLight = CreateMaterial("MAT_MagicPunch_SkinLight", new Color(0.78f, 0.39f, 0.2f), 0f);

        AnimationClip clip = CreateFireClip();
        AnimatorController controller = CreateController(clip);
        GameObject root = BuildPrefabContents(purple, blue, dark, skin, skinLight, controller);

        // Prefabの上書き保存では、既存Prefab自身や内部のRendererが置き換えられる。
        // 保存後に選択解除するとInspectorのOnEnableが先に走ってしまうため、
        // 保存前に選択対象とEditorキャッシュを空にする。
        Selection.objects = new Object[0];
        ActiveEditorTracker.sharedTracker.ForceRebuild();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);

        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MagicPunchTrap] Created {PrefabPath}");
    }

    private static GameObject BuildPrefabContents(
        Material purple,
        Material blue,
        Material dark,
        Material skin,
        Material skinLight,
        RuntimeAnimatorController controller)
    {
        GameObject root = new GameObject("MagicPunchTrap");
        int trapLayer = LayerMask.NameToLayer("Trap");
        if (trapLayer >= 0) root.layer = trapLayer;

        BoxCollider pickup = root.AddComponent<BoxCollider>();
        pickup.isTrigger = true;
        pickup.center = new Vector3(0f, 0f, 0.08f);
        pickup.size = new Vector3(2.8f, 2.8f, 0.28f);

        TrapInstance instance = root.AddComponent<TrapInstance>();
        MagicPunchTrap trap = root.AddComponent<MagicPunchTrap>();
        TrapArmingState armingState = root.AddComponent<TrapArmingState>();

        SerializedObject instanceData = new SerializedObject(instance);
        instanceData.FindProperty("_displayName").stringValue = "魔法拳トラップ";
        instanceData.FindProperty("_halfExtents").vector3Value = new Vector3(1.4f, 1.4f, 0.14f);
        instanceData.FindProperty("_category").enumValueIndex = (int)TrapInstance.TrapCategory.Finish;
        instanceData.FindProperty("_placementSurface").enumValueIndex = (int)TrapInstance.PlacementSurface.Wall;
        instanceData.FindProperty("_overview").stringValue = "壁の魔法陣から高威力の拳を放ち、敵を壁の反対方向へ吹き飛ばす。";
        instanceData.FindProperty("_placementDistanceOverride").floatValue = 4f;
        instanceData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject armingData = new SerializedObject(armingState);
        armingData.FindProperty("_armDuration").floatValue = 0.6f;
        armingData.ApplyModifiedPropertiesWithoutUndo();

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);

        GameObject importedModel = AssetDatabase.LoadAssetAtPath<GameObject>(BaseModelPath);
        GameObject modelInstance = importedModel != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(importedModel)
            : null;

        if (modelInstance != null)
        {
            modelInstance.name = "RocketPunchModel";
            modelInstance.transform.SetParent(visual.transform, false);
            // FBXのPrefabインスタンスを展開し、Arm/Fistの移動や不要物削除を安全に行えるようにする。
            PrefabUtility.UnpackPrefabInstance(
                modelInstance,
                PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction);
            RemoveImportedHelper(modelInstance.transform, "Camera");
            RemoveImportedHelper(modelInstance.transform, "Light");
            RemoveImportedHelper(modelInstance.transform, "Cube");
            // 魔法陣側FBXに含まれる旧Arm/Fistは、新しいパンチモデルへ置き換える。
            RemoveImportedHelper(modelInstance.transform, "Arm");
            RemoveImportedHelper(modelInstance.transform, "Fist");
        }
        else
        {
            Debug.LogWarning($"[MagicPunchTrap] {BaseModelPath} が未インポートのため仮の魔法陣を使います。");
            CreateCylinder("OuterMagicCircle", visual.transform, 1.45f, 0.06f, -0.025f, purple);
            CreateCylinder("InnerMagicCircle", visual.transform, 1.15f, 0.07f, -0.065f, blue);
            CreateCylinder("Portal", visual.transform, 0.92f, 0.08f, -0.105f, dark);
            CreateRunes(visual.transform, purple, blue);
        }

        GameObject armVisual = new GameObject("StoredArmVisual");
        armVisual.transform.SetParent(visual.transform, false);
        armVisual.AddComponent<TrapPreviewExcluded>();
        armVisual.AddComponent<TrapIconExcluded>();
        Animator animator = armVisual.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;

        GameObject mover = new GameObject("PunchMover");
        mover.transform.SetParent(armVisual.transform, false);
        mover.transform.localPosition = new Vector3(0f, 0f, -2.2f);

        GameObject punchSource = InstantiateAndUnpackModel(PunchModelPath, visual.transform, "PunchModelSource");
        if (punchSource != null)
        {
            RemoveImportedHelper(punchSource.transform, "Camera");
            RemoveImportedHelper(punchSource.transform, "Light");
            RemoveImportedHelper(punchSource.transform, "Cube");
        }

        Transform importedArm = punchSource != null ? FindDeepChild(punchSource.transform, "Arm") : null;
        Transform importedFist = punchSource != null ? FindDeepChild(punchSource.transform, "Fist") : null;
        if (importedArm != null)
        {
            importedArm.SetParent(mover.transform, true);
            ApplySkinMaterials(importedArm, skin, skinLight);
        }
        if (importedFist != null)
        {
            importedFist.SetParent(mover.transform, true);
            ApplySkinMaterials(importedFist, skin, skinLight);
        }
        if (punchSource != null) Object.DestroyImmediate(punchSource);
        if (importedArm == null && importedFist == null)
        {
            CreateCapsule("UpperArm", mover.transform, new Vector3(0f, 0f, 0.7f), new Vector3(0.65f, 0.65f, 1.15f), skin);
            CreateCapsule("Forearm", mover.transform, new Vector3(0f, 0f, 1.65f), new Vector3(0.58f, 0.58f, 1.05f), skin);
            CreateFist(mover.transform, skin, skinLight);
        }
        armVisual.SetActive(false);

        GameObject detectionLine = CreateDetectionLine(root.transform, blue);

        GameObject sensor = new GameObject("SensorArea");
        sensor.transform.SetParent(root.transform, false);
        int sensorLayer = LayerMask.NameToLayer("TrapSensor");
        if (sensorLayer >= 0) sensor.layer = sensorLayer;
        BoxCollider sensorCollider = sensor.AddComponent<BoxCollider>();
        sensorCollider.isTrigger = true;
        sensorCollider.center = new Vector3(0f, 0f, 2.65f);
        sensorCollider.size = new Vector3(1.6f, 2.2f, 4.7f);
        MagicPunchSensorRelay relay = sensor.AddComponent<MagicPunchSensorRelay>();

        SerializedObject relayData = new SerializedObject(relay);
        relayData.FindProperty("_owner").objectReferenceValue = trap;
        relayData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject trapData = new SerializedObject(trap);
        trapData.FindProperty("_sensorCollider").objectReferenceValue = sensorCollider;
        trapData.FindProperty("_animator").objectReferenceValue = animator;
        trapData.FindProperty("_storedArmVisual").objectReferenceValue = armVisual;
        trapData.FindProperty("_detectionLineVisual").objectReferenceValue = detectionLine;
        trapData.FindProperty("_attackDistance").floatValue = 5f;
        trapData.FindProperty("_sensorStartOffset").floatValue = 0.3f;
        trapData.FindProperty("_areaWidth").floatValue = 1.6f;
        trapData.FindProperty("_areaHeight").floatValue = 2.2f;
        trapData.FindProperty("_punchSpeed").floatValue = 30f;
        trapData.FindProperty("_postFirePadding").floatValue = 0.05f;
        trapData.ApplyModifiedPropertiesWithoutUndo();

        return root;
    }

    private static GameObject InstantiateAndUnpackModel(string path, Transform parent, string name)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) return null;
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        instance.name = name;
        instance.transform.SetParent(parent, false);
        PrefabUtility.UnpackPrefabInstance(
            instance,
            PrefabUnpackMode.Completely,
            InteractionMode.AutomatedAction);
        return instance;
    }

    private static void ApplySkinMaterials(Transform target, Material skin, Material skinLight)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] materials = renderers[i].sharedMaterials;
            for (int j = 0; j < materials.Length; j++)
            {
                materials[j] = j % 2 == 0 ? skin : skinLight;
            }
            renderers[i].sharedMaterials = materials;
        }
    }

    private static GameObject CreateDetectionLine(Transform parent, Material material)
    {
        GameObject group = new GameObject("DetectionRangeVisual");
        group.transform.SetParent(parent, false);
        group.AddComponent<TrapIconExcluded>();

        const int dashCount = 12;
        const float start = 0.3f;
        const float end = 5f;
        for (int i = 0; i < dashCount; i++)
        {
            float t = i / (float)(dashCount - 1);
            GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dash.name = $"DetectionDash_{i:00}";
            dash.transform.SetParent(group.transform, false);
            dash.transform.localPosition = new Vector3(0f, 0f, Mathf.Lerp(start, end, t));
            dash.transform.localScale = new Vector3(0.08f, 0.08f, 0.24f);
            SetRenderer(dash, material);
        }
        return group;
    }

    private static Transform FindDeepChild(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindDeepChild(root.GetChild(i), name);
            if (result != null) return result;
        }
        return null;
    }

    private static void RemoveImportedHelper(Transform root, string name)
    {
        Transform target = FindDeepChild(root, name);
        if (target != null) Object.DestroyImmediate(target.gameObject);
    }

    private static void CreateRunes(Transform parent, Material purple, Material blue)
    {
        GameObject group = new GameObject("Runes");
        group.transform.SetParent(parent, false);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI * 2f / 12f;
            GameObject rune = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rune.name = $"Rune_{i:00}";
            rune.transform.SetParent(group.transform, false);
            rune.transform.localPosition = new Vector3(Mathf.Sin(angle) * 1.28f, Mathf.Cos(angle) * 1.28f, -0.16f);
            rune.transform.localRotation = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg);
            rune.transform.localScale = new Vector3(0.06f, 0.22f, 0.035f);
            SetRenderer(rune, i % 3 == 0 ? blue : purple);
        }
    }

    private static void CreateFist(Transform parent, Material skin, Material skinLight)
    {
        GameObject palm = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        palm.name = "Palm";
        palm.transform.SetParent(parent, false);
        palm.transform.localPosition = new Vector3(0f, 0f, 2.55f);
        palm.transform.localScale = new Vector3(1.25f, 1.05f, 0.85f);
        SetRenderer(palm, skin);

        for (int i = 0; i < 4; i++)
        {
            GameObject finger = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            finger.name = $"Finger_{i + 1}";
            finger.transform.SetParent(parent, false);
            finger.transform.localPosition = new Vector3(-0.48f + i * 0.32f, 0.35f, 3.0f);
            finger.transform.localScale = new Vector3(0.32f, 0.42f, 0.5f);
            SetRenderer(finger, skinLight);
        }

        GameObject thumb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        thumb.name = "Thumb";
        thumb.transform.SetParent(parent, false);
        thumb.transform.localPosition = new Vector3(0.62f, -0.25f, 2.85f);
        thumb.transform.localRotation = Quaternion.Euler(0f, 25f, 20f);
        thumb.transform.localScale = new Vector3(0.38f, 0.42f, 0.55f);
        SetRenderer(thumb, skin);
    }

    private static void CreateCylinder(string name, Transform parent, float radius, float depth, float z, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(0f, 0f, z);
        obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        obj.transform.localScale = new Vector3(radius, depth * 0.5f, radius);
        SetRenderer(obj, material);
    }

    private static void CreateCapsule(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        obj.transform.localScale = scale;
        SetRenderer(obj, material);
    }

    private static void SetRenderer(GameObject obj, Material material)
    {
        Collider collider = obj.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        obj.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material CreateMaterial(string name, Color color, float emission)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetColor("_BaseColor", color);
        if (emission > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
        }
        material.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static AnimationClip CreateFireClip()
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            clip = new AnimationClip { name = "MagicPunch_Fire", frameRate = 30f };
            AssetDatabase.CreateAsset(clip, ClipPath);
        }

        // 以前の長いアニメーションカーブを残さず、今回の同期済みカーブだけを作り直す。
        clip.ClearCurves();

        // 5mを5フレーム（30m/s）で発射し、すぐに同じ経路を戻る。
        AnimationCurve z = new AnimationCurve(
            new Keyframe(0f, -2.2f),
            new Keyframe(2f / 30f, -2.35f),
            new Keyframe(3f / 30f, -2.2f),
            new Keyframe(8f / 30f, 2.8f),
            new Keyframe(9f / 30f, 2.8f),
            new Keyframe(14f / 30f, -2.2f),
            new Keyframe(15f / 30f, -2.2f));
        for (int i = 0; i < z.keys.Length; i++) AnimationUtility.SetKeyBroken(z, i, false);
        clip.SetCurve("PunchMover", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0f, 0.5f, 0f));
        clip.SetCurve("PunchMover", typeof(Transform), "m_LocalPosition.y", AnimationCurve.Constant(0f, 0.5f, 0f));
        clip.SetCurve("PunchMover", typeof(Transform), "m_LocalPosition.z", z);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AnimatorController CreateController(AnimationClip clip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = null;
        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state.name == "MagicPunch_Fire") state = child.state;
        }
        if (state == null) state = machine.AddState("MagicPunch_Fire");
        state.motion = clip;
        machine.defaultState = state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
    }
}
#endif
