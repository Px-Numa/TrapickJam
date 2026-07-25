using UnityEditor;
using UnityEngine;

internal static class KingSlimeIdlePatrolSetup
{
    private const string ModelPath =
        "Assets/_Project/Models/Slime/slime(King).fbx";
    private const string PrefabPath =
        "Assets/_Project/Prefabs/Enemy/KingSlimeEnemy.prefab";

    [InitializeOnLoadMethod]
    private static void QueueSetup()
    {
        EditorApplication.delayCall += ApplySetup;
    }

    private static void ApplySetup()
    {
        bool animationChanged =
            ConfigureAnimationLoops();
        bool prefabChanged =
            ConfigurePatrol();

        if (animationChanged || prefabChanged)
        {
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[KingSlimeIdlePatrolSetup] " +
                "King Slime idle animation and patrol configured."
            );
        }
        else
        {
            Debug.Log(
                "[KingSlimeIdlePatrolSetup] " +
                "King Slime is already configured."
            );
        }
    }

    private static bool ConfigureAnimationLoops()
    {
        ModelImporter importer =
            AssetImporter.GetAtPath(ModelPath) as
                ModelImporter;

        if (importer == null)
        {
            Debug.LogError(
                "[KingSlimeIdlePatrolSetup] " +
                $"Model was not found: {ModelPath}"
            );
            return false;
        }

        ModelImporterClipAnimation[] clips =
            importer.clipAnimations;

        if (clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        bool changed = false;

        for (int i = 0; i < clips.Length; i++)
        {
            bool shouldLoop =
                clips[i].name == "body|slime_Idle" ||
                clips[i].name == "body|Slime_Jump" ||
                clips[i].name == "body|Slime_attack";

            if (clips[i].loopTime == shouldLoop)
            {
                continue;
            }

            clips[i].loopTime = shouldLoop;
            changed = true;
        }

        if (!changed &&
            importer.clipAnimations.Length > 0)
        {
            return false;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return true;
    }

    private static bool ConfigurePatrol()
    {
        GameObject prefabRoot =
            PrefabUtility.LoadPrefabContents(
                PrefabPath
            );

        if (prefabRoot == null)
        {
            Debug.LogError(
                "[KingSlimeIdlePatrolSetup] " +
                $"Prefab was not found: {PrefabPath}"
            );
            return false;
        }

        bool changed = false;

        try
        {
            EnemyPatrol patrol =
                prefabRoot.GetComponent<EnemyPatrol>();

            if (patrol == null)
            {
                patrol =
                    prefabRoot.AddComponent<EnemyPatrol>();
                changed = true;
            }

            SerializedObject serializedPatrol =
                new SerializedObject(patrol);
            changed |= SetFloat(
                serializedPatrol,
                "_patrolRadius",
                4f
            );
            changed |= SetFloat(
                serializedPatrol,
                "_minimumTravelDistance",
                1f
            );
            changed |= SetFloat(
                serializedPatrol,
                "_destinationSampleRadius",
                0.75f
            );
            changed |= SetFloat(
                serializedPatrol,
                "_boundaryTolerance",
                0.35f
            );
            changed |= SetFloat(
                serializedPatrol,
                "_moveSpeed",
                1.4f
            );
            changed |= SetFloat(
                serializedPatrol,
                "_cornerReachDistance",
                0.3f
            );
            changed |= SetFloat(
                serializedPatrol,
                "_maximumPatrolDuration",
                8f
            );
            changed |= SetVector2(
                serializedPatrol,
                "_waitDurationRange",
                new Vector2(1.5f, 3.5f)
            );
            changed |= SetFloat(
                serializedPatrol,
                "_pathRetryDelay",
                1f
            );
            changed |= SetInteger(
                serializedPatrol,
                "_destinationAttempts",
                8
            );

            if (!changed)
            {
                return false;
            }

            serializedPatrol.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(
                prefabRoot,
                PrefabPath
            );
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(
                prefabRoot
            );
        }
    }

    private static bool SetFloat(
        SerializedObject target,
        string propertyName,
        float value)
    {
        SerializedProperty property =
            target.FindProperty(propertyName);

        if (property == null ||
            Mathf.Approximately(
                property.floatValue,
                value
            ))
        {
            return false;
        }

        property.floatValue = value;
        return true;
    }

    private static bool SetInteger(
        SerializedObject target,
        string propertyName,
        int value)
    {
        SerializedProperty property =
            target.FindProperty(propertyName);

        if (property == null ||
            property.intValue == value)
        {
            return false;
        }

        property.intValue = value;
        return true;
    }

    private static bool SetVector2(
        SerializedObject target,
        string propertyName,
        Vector2 value)
    {
        SerializedProperty property =
            target.FindProperty(propertyName);

        if (property == null ||
            property.vector2Value == value)
        {
            return false;
        }

        property.vector2Value = value;
        return true;
    }
}
