using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class ElectricTrapSetup
{
    private const string Folder = "Assets/_Project/Models/Traps/Electric";
    private const string PrefabPath = "Assets/_Project/Prefabs/Trap/ElectricTrap.prefab";
    private const string ControllerPath = Folder + "/ElectricTrapAnimator.controller";
    private const string WaterPath = "Assets/_Project/ScriptableObjects/Elements/Water.asset";

    [InitializeOnLoadMethod]
    private static void CreateMissingPrefabAfterReload()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            EditorApplication.delayCall += Setup;
        }
    }

    [MenuItem("Tools/TrapickJam/Setup Electric Trap")]
    public static void Setup()
    {
        EnsureFolder("Assets/_Project/Models/Traps", "Electric");
        Material metal = CreateMaterial("ElectricTrap_Metal", new Color(0.22f, 0.25f, 0.28f), 0.75f, 0.7f);
        Material dark = CreateMaterial("ElectricTrap_Dark", new Color(0.055f, 0.07f, 0.085f), 0.35f, 0.75f);
        Material copper = CreateMaterial("ElectricTrap_Copper", new Color(0.55f, 0.24f, 0.07f), 0.7f, 0.65f);
        Material glow = CreateMaterial("ElectricTrap_BlueGlow", new Color(0.02f, 0.3f, 0.8f), 0.25f, 0.35f, new Color(0.02f, 1.2f, 4f));
        Material warning = CreateMaterial("ElectricTrap_Warning", new Color(0.9f, 0.22f, 0.02f), 0.15f, 0.3f, new Color(3f, 0.35f, 0.01f));
        AnimatorController controller = CreateAnimator();

        GameObject root = new GameObject("ElectricTrap");
        try
        {
            root.layer = LayerMask.NameToLayer("Trap");
            TrapInstance instance = root.AddComponent<TrapInstance>();
            root.AddComponent<TrapArmingState>();
            SphereCollider sensor = root.AddComponent<SphereCollider>();
            sensor.isTrigger = true;
            sensor.radius = 3f;

            GameObject model = new GameObject("ElectricTrapModel");
            model.transform.SetParent(root.transform, false);
            // TrapPlacementController places floor traps at ground + HalfExtents.y.
            // Keep the model centered around the prefab root so its base touches the floor.
            model.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            Animator animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            CreatePrimitive("HeavyBase", PrimitiveType.Cylinder, model.transform,
                new Vector3(0f, 0.18f, 0f), new Vector3(1.5f, 0.18f, 1.5f), metal);
            CreatePrimitive("LowerHousing", PrimitiveType.Cylinder, model.transform,
                new Vector3(0f, 0.43f, 0f), new Vector3(1.12f, 0.18f, 1.12f), dark);
            CreatePrimitive("CoolingPanelL", PrimitiveType.Cube, model.transform,
                new Vector3(-0.82f, 0.46f, 0f), new Vector3(0.12f, 0.34f, 0.72f), metal);
            CreatePrimitive("CoolingPanelR", PrimitiveType.Cube, model.transform,
                new Vector3(0.82f, 0.46f, 0f), new Vector3(0.12f, 0.34f, 0.72f), metal);

            Transform coilRoot = new GameObject("CoilRoot").transform;
            coilRoot.SetParent(model.transform, false);
            CreatePrimitive("Core", PrimitiveType.Cylinder, coilRoot,
                new Vector3(0f, 1.22f, 0f), new Vector3(0.34f, 0.85f, 0.34f), dark);
            for (int i = 0; i < 8; i++)
            {
                CreatePrimitive("CopperCoil_" + i, PrimitiveType.Cylinder, coilRoot,
                    new Vector3(0f, 0.66f + i * 0.16f, 0f), new Vector3(0.48f, 0.035f, 0.48f), copper);
            }

            Transform ring = new GameObject("RotationRing").transform;
            ring.SetParent(model.transform, false);
            ring.localPosition = new Vector3(0f, 1.45f, 0f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f * Mathf.Deg2Rad;
                CreatePrimitive("RingSegment_" + i, PrimitiveType.Sphere, ring,
                    new Vector3(Mathf.Cos(angle) * 0.72f, 0f, Mathf.Sin(angle) * 0.72f),
                    Vector3.one * 0.13f, glow);
            }

            Transform electrodes = new GameObject("Electrodes").transform;
            electrodes.SetParent(model.transform, false);
            CreateElectrode(electrodes, -0.43f, metal, glow);
            CreateElectrode(electrodes, 0.43f, metal, glow);
            CreatePrimitive("WarningLamp", PrimitiveType.Sphere, model.transform,
                new Vector3(0f, 0.62f, -0.93f), Vector3.one * 0.18f, warning);
            Light light = model.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3f;
            light.intensity = 2f;
            light.color = new Color(0.1f, 0.65f, 1f);

            Transform gaugeTarget = new GameObject("ChargeGaugeTarget").transform;
            gaugeTarget.SetParent(model.transform, false);
            gaugeTarget.localPosition = new Vector3(0f, 2.75f, 0f);

            ParticleSystem normalFx = CreateDischargeEffect("NormalDischargeFX", model.transform, new Color(0.2f, 0.65f, 1f), 22, 1.7f);
            ParticleSystem wetFx = CreateDischargeEffect("WaterDischargeFX", model.transform, new Color(0.55f, 0.9f, 1f), 55, 2.8f);

            ElectricTrap trap = root.AddComponent<ElectricTrap>();
            SerializedObject instanceData = new SerializedObject(instance);
            instanceData.FindProperty("_displayName").stringValue = "電撃トラップ";
            instanceData.FindProperty("_halfExtents").vector3Value = new Vector3(0.78f, 1.25f, 0.78f);
            instanceData.FindProperty("_category").enumValueIndex = (int)TrapInstance.TrapCategory.Move;
            instanceData.FindProperty("_maxStack").intValue = 1;
            instanceData.FindProperty("_placementSurface").enumValueIndex = (int)TrapInstance.PlacementSurface.Floor;
            instanceData.FindProperty("_overview").stringValue = "敵を自動検知して範囲放電する再利用型コイル。水状態を消費して強力な感電を起こす。";
            instanceData.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject trapData = new SerializedObject(trap);
            trapData.FindProperty("_enemyLayers").intValue = LayerMask.GetMask("Enemy");
            trapData.FindProperty("_waterElement").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ElementDefinition>(WaterPath);
            trapData.FindProperty("_animator").objectReferenceValue = animator;
            trapData.FindProperty("_rotationRing").objectReferenceValue = ring;
            trapData.FindProperty("_electrodes").objectReferenceValue = electrodes;
            trapData.FindProperty("_normalDischargeEffect").objectReferenceValue = normalFx;
            trapData.FindProperty("_waterDischargeEffect").objectReferenceValue = wetFx;
            trapData.FindProperty("_warningLight").objectReferenceValue = light;
            trapData.FindProperty("_chargeGaugeTarget").objectReferenceValue = gaugeTarget;
            trapData.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            TrapInstance prefabInstance = prefab.GetComponent<TrapInstance>();
            SerializedObject prefabData = new SerializedObject(prefabInstance);
            prefabData.FindProperty("_sourcePrefab").objectReferenceValue = prefabInstance;
            prefabData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(prefabInstance);
            AssetDatabase.SaveAssets();
            Debug.Log("[ElectricTrap] Created " + PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void CreateElectrode(Transform parent, float x, Material metal, Material glow)
    {
        CreatePrimitive(x < 0 ? "LeftArm" : "RightArm", PrimitiveType.Cylinder, parent,
            new Vector3(x, 2.12f, 0f), new Vector3(0.13f, 0.42f, 0.13f), metal);
        CreatePrimitive(x < 0 ? "LeftTip" : "RightTip", PrimitiveType.Sphere, parent,
            new Vector3(x, 2.58f, 0f), Vector3.one * 0.25f, glow);
    }

    private static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent,
        Vector3 position, Vector3 scale, Material material)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = scale;
        Object.DestroyImmediate(item.GetComponent<Collider>());
        item.GetComponent<Renderer>().sharedMaterial = material;
        item.layer = LayerMask.NameToLayer("Trap");
        return item;
    }

    private static ParticleSystem CreateDischargeEffect(string name, Transform parent, Color color, int burstCount, float radius)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 2.45f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.28f;
        main.startLifetime = 0.22f;
        main.startSpeed = 10f;
        main.startSize = 0.08f;
        main.startColor = color;
        main.maxParticles = 128;
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius * 0.2f;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.radial = 5f * radius;
        return ps;
    }

    private static AnimatorController CreateAnimator()
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("State", AnimatorControllerParameterType.Int);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        string[] names = { "ElectricTrap_Idle", "ElectricTrap_Charge", "ElectricTrap_Discharge",
            "ElectricTrap_WaterDischarge", "ElectricTrap_Cooldown" };
        for (int i = 0; i < names.Length; i++)
        {
            AnimationClip clip = CreateClip(names[i], i);
            AnimatorState state = machine.AddState(names[i]);
            state.motion = clip;
            state.writeDefaultValues = false;
            if (i == 0) machine.defaultState = state;
            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.Equals, i, "State");
            transition.hasExitTime = false;
            transition.duration = 0.08f;
            transition.canTransitionToSelf = false;
        }
        return controller;
    }

    private static AnimationClip CreateClip(string name, int state)
    {
        string path = Folder + "/" + name + ".anim";
        AssetDatabase.DeleteAsset(path);
        AnimationClip clip = new AnimationClip { name = name, frameRate = 30f };
        float length = state == 1 ? 0.65f : state == 4 ? 1f : 0.35f;
        float turns = state == 0 ? 45f : state == 1 ? 240f : state == 4 ? 20f : 540f;
        AnimationCurve rotation = AnimationCurve.Linear(0f, 0f, length, turns);
        clip.SetCurve("RotationRing", typeof(Transform), "localEulerAnglesRaw.y", rotation);
        AnimationCurve pulse = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(length * 0.5f, state == 4 ? 0.82f : 1.18f),
            new Keyframe(length, 1f));
        clip.SetCurve("Electrodes", typeof(Transform), "m_LocalScale.x", pulse);
        clip.SetCurve("Electrodes", typeof(Transform), "m_LocalScale.y", pulse);
        clip.SetCurve("Electrodes", typeof(Transform), "m_LocalScale.z", pulse);
        AnimationUtility.SetAnimationClipSettings(clip, new AnimationClipSettings { loopTime = state == 0 || state == 4 });
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static Material CreateMaterial(string name, Color color, float metallic, float smoothness, Color? emission = null)
    {
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
