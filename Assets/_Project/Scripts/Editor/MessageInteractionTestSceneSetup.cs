using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MessageInteractionTestSceneSetup
{
    private const string SourceScenePath = "Assets/_Project/Scenes/FuseScene.unity";
    private const string TestScenePath = "Assets/_Project/Scenes/MessageInteractionTestScene.unity";
    private const string MessageFolderPath = "Assets/_Project/ScriptableObjects/Messages/InteractionTest";
    private const string NpcMessagePath = MessageFolderPath + "/NpcConversation.asset";
    private const string ForcedMessagePath = MessageFolderPath + "/ForcedEventConversation.asset";
    private const string HintMessagePath = MessageFolderPath + "/AreaHint.asset";
    private const string MeguImagePath = "Assets/_Project/Images/megu/megu_v1.16_bust_up.png";
    private const string IHoneImagePath = "Assets/_Project/Images/IHone/IHone_main_omote.png";

    [InitializeOnLoadMethod]
    private static void ScheduleAutomaticSetup()
    {
        EditorApplication.delayCall += SetupIfNeeded;
    }

    [MenuItem("Tools/TrapickJam/Create Message Interaction Test Scene")]
    public static void CreateOrRecreateTestScene()
    {
        SetupTestContent(true);
    }

    private static void SetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            return;
        }

        if (!File.Exists(TestScenePath))
        {
            SetupTestContent(false);
        }
    }

    private static void SetupTestContent(bool recreate)
    {
        if (!File.Exists(SourceScenePath))
        {
            Debug.LogWarning($"[MessageInteractionTestSceneSetup] Source scene not found: {SourceScenePath}");
            return;
        }

        if (!recreate && File.Exists(TestScenePath))
        {
            return;
        }

        EnsureFolder(MessageFolderPath);
        Texture2D meguImage = AssetDatabase.LoadAssetAtPath<Texture2D>(MeguImagePath);
        Texture2D iHoneImage = AssetDatabase.LoadAssetAtPath<Texture2D>(IHoneImagePath);

        MessageSequence npcMessage = CreateSequence(
            NpcMessagePath,
            MessageDisplayMode.Conversation,
            meguImage,
            new[]
            {
                ("テストNPC", "こんにちは。私は近距離会話を確認するための仮NPCです。"),
                ("テストNPC", "文章の表示中に左クリックすると、全文がすぐに表示されます。"),
                ("テストNPC", "もう一度クリックすると、次の文章へ進みます。")
            }
        );
        MessageSequence forcedMessage = CreateSequence(
            ForcedMessagePath,
            MessageDisplayMode.Conversation,
            meguImage,
            new[]
            {
                ("", "強制イベント用のエリアに入りました。"),
                ("", "このメッセージの表示中は、プレイヤーと敵の動作が停止します。")
            }
        );
        MessageSequence hintMessage = CreateSequence(
            HintMessagePath,
            MessageDisplayMode.Hint,
            iHoneImage,
            new[]
            {
                ("", "ヒント：青い球体へ近づいて左クリックすると会話できます。"),
                ("", "ヒント表示中もプレイヤーは移動できます。")
            }
        );

        if (File.Exists(TestScenePath))
        {
            AssetDatabase.DeleteAsset(TestScenePath);
        }

        if (!AssetDatabase.CopyAsset(SourceScenePath, TestScenePath))
        {
            Debug.LogError("[MessageInteractionTestSceneSetup] Failed to copy the source scene.");
            return;
        }

        AssetDatabase.Refresh();
        Scene testScene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Additive);
        PlayerMovement player = FindInScene<PlayerMovement>(testScene);

        if (player == null)
        {
            Debug.LogError("[MessageInteractionTestSceneSetup] PlayerMovement was not found in the copied scene.");
            EditorSceneManager.CloseScene(testScene, true);
            return;
        }

        Vector3 origin = player.transform.position;
        GameObject root = new("Message Interaction Test");
        SceneManager.MoveGameObjectToScene(root, testScene);

        CreateNpc(root.transform, origin + new Vector3(3.5f, 0.7f, 2.0f), npcMessage);
        CreateTriggerZone(
            root.transform,
            "Forced Conversation Zone (Red)",
            origin + new Vector3(-3.0f, 0.5f, 4.0f),
            new Vector3(2.5f, 1.0f, 2.5f),
            new Color(0.9f, 0.15f, 0.15f, 0.45f),
            forcedMessage
        );
        CreateTriggerZone(
            root.transform,
            "Hint Zone (Green)",
            origin + new Vector3(3.0f, 0.5f, 5.5f),
            new Vector3(2.5f, 1.0f, 2.5f),
            new Color(0.15f, 0.85f, 0.25f, 0.45f),
            hintMessage
        );

        EditorSceneManager.MarkSceneDirty(testScene);
        EditorSceneManager.SaveScene(testScene);
        EditorSceneManager.CloseScene(testScene, true);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[MessageInteractionTestSceneSetup] Created {TestScenePath}");
    }

    private static MessageSequence CreateSequence(
        string assetPath,
        MessageDisplayMode mode,
        Texture2D characterImage,
        (string speaker, string text)[] pages)
    {
        MessageSequence sequence = AssetDatabase.LoadAssetAtPath<MessageSequence>(assetPath);

        if (sequence == null)
        {
            sequence = ScriptableObject.CreateInstance<MessageSequence>();
            AssetDatabase.CreateAsset(sequence, assetPath);
        }

        SerializedObject serializedSequence = new(sequence);
        serializedSequence.FindProperty("_displayMode").enumValueIndex = (int)mode;
        serializedSequence.FindProperty("_charactersPerSecond").floatValue = 40.0f;
        serializedSequence.FindProperty("_hintDisplaySeconds").floatValue = 3.0f;
        serializedSequence.FindProperty("_characterImage").objectReferenceValue = characterImage;

        SerializedProperty pageList = serializedSequence.FindProperty("_pages");
        pageList.arraySize = pages.Length;

        for (int i = 0; i < pages.Length; i++)
        {
            SerializedProperty page = pageList.GetArrayElementAtIndex(i);
            page.FindPropertyRelative("_speaker").stringValue = pages[i].speaker;
            page.FindPropertyRelative("_text").stringValue = pages[i].text;
            page.FindPropertyRelative("_characterImageOverride").objectReferenceValue = null;
        }

        serializedSequence.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sequence);
        return sequence;
    }

    private static void CreateNpc(Transform parent, Vector3 position, MessageSequence sequence)
    {
        GameObject npc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        npc.name = "Clickable Test NPC (Blue Sphere)";
        npc.transform.SetParent(parent);
        npc.transform.position = position;
        npc.transform.localScale = Vector3.one * 1.4f;
        npc.GetComponent<Renderer>().sharedMaterial = CreateMaterial(
            MessageFolderPath + "/NpcBlue.mat",
            new Color(0.1f, 0.45f, 1.0f, 1.0f)
        );

        MessageClickTarget target = npc.AddComponent<MessageClickTarget>();
        SetObjectReference(target, "_sequence", sequence);
        CreateWorldLabel(npc.transform, "近づいて左クリック", new Vector3(0.0f, 1.0f, 0.0f));
    }

    private static void CreateTriggerZone(
        Transform parent,
        string objectName,
        Vector3 position,
        Vector3 scale,
        Color color,
        MessageSequence sequence)
    {
        GameObject zone = GameObject.CreatePrimitive(PrimitiveType.Cube);
        zone.name = objectName;
        zone.transform.SetParent(parent);
        zone.transform.position = position;
        zone.transform.localScale = scale;

        BoxCollider collider = zone.GetComponent<BoxCollider>();
        collider.isTrigger = true;

        zone.GetComponent<Renderer>().sharedMaterial = CreateMaterial(
            MessageFolderPath + "/" + objectName.Replace(" ", string.Empty).Replace("(", string.Empty).Replace(")", string.Empty) + ".mat",
            color
        );

        MessageTrigger trigger = zone.AddComponent<MessageTrigger>();
        SetObjectReference(trigger, "_sequence", sequence);
        CreateWorldLabel(zone.transform, objectName, new Vector3(0.0f, 0.8f, 0.0f));
    }

    private static Material CreateMaterial(string path, Color color)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", color.a < 1.0f ? 1.0f : 0.0f);
        }

        material.renderQueue = color.a < 1.0f ? 3000 : -1;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void CreateWorldLabel(Transform parent, string label, Vector3 localPosition)
    {
        GameObject labelObject = new("Label", typeof(TextMeshPro));
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = localPosition;
        labelObject.transform.localRotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
        labelObject.transform.localScale = Vector3.one * 0.25f;

        TextMeshPro text = labelObject.GetComponent<TextMeshPro>();
        text.text = label;
        text.fontSize = 5.0f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.enableAutoSizing = false;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);

            if (component != null)
            {
                return component;
            }
        }

        return null;
    }

    private static void SetObjectReference(Object target, string propertyName, Object value)
    {
        SerializedObject serializedTarget = new(target);
        serializedTarget.FindProperty(propertyName).objectReferenceValue = value;
        serializedTarget.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];

        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];

            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }
}
