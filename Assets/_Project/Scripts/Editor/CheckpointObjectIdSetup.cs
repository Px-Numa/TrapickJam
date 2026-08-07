using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckpointObjectIdSetup
{
    private const string RespawnPointScriptPath =
        "Assets/_Project/Scripts/Respawn/RespawnPoint.cs";

    [MenuItem("Tools/Checkpoint/Assign Persistent Object IDs")]
    public static void AssignAllSceneObjectIds()
    {
        SceneSetup[] originalSetup = EditorSceneManager.GetSceneManagerSetup();
        HashSet<string> assignedIds = new(System.StringComparer.Ordinal);
#pragma warning disable CS0618
        Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;
#pragma warning restore CS0618

        try
        {
            foreach (string sceneGuid in AssetDatabase.FindAssets(
                         "t:Scene",
                         new[] { "Assets/_Project/Scenes" }))
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(sceneGuid);
                if (!SceneUsesCheckpoints(scenePath))
                {
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                Lightmapping.Cancel();
                bool changed = AssignSceneObjectIds(scene, assignedIds);

                if (changed)
                {
                    EditorSceneManager.SaveScene(scene);
                }
            }
        }
        finally
        {
            if (originalSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(originalSetup);
            }
        }

        AssetDatabase.SaveAssets();
    }

    private static bool SceneUsesCheckpoints(string scenePath)
    {
        foreach (string dependency in AssetDatabase.GetDependencies(scenePath, true))
        {
            if (dependency == RespawnPointScriptPath)
            {
                return true;
            }
        }

        return false;
    }

    private static bool AssignSceneObjectIds(Scene scene, HashSet<string> assignedIds)
    {
        bool changed = false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (EnemyController enemy in root.GetComponentsInChildren<EnemyController>(true))
            {
                changed |= EnsureId(enemy.gameObject, assignedIds);
            }

            foreach (StageEnemyClearController stage in
                     root.GetComponentsInChildren<StageEnemyClearController>(true))
            {
                changed |= EnsureId(stage.gameObject, assignedIds);
            }

            foreach (TrapInstance trap in root.GetComponentsInChildren<TrapInstance>(true))
            {
                changed |= EnsureId(trap.gameObject, assignedIds);
            }
        }

        return changed;
    }

    private static bool EnsureId(GameObject target, HashSet<string> assignedIds)
    {
        CheckpointObjectId id = target.GetComponent<CheckpointObjectId>();
        bool changed = false;

        if (id == null)
        {
            id = target.AddComponent<CheckpointObjectId>();
            changed = true;
        }

        string previousValue = id.Value;
        id.EnsureValue();
        changed |= previousValue != id.Value;

        while (!assignedIds.Add(id.Value))
        {
            id.AssignNewValue();
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(target);
            EditorUtility.SetDirty(id);
        }

        return changed;
    }
}
