using UnityEngine;

public readonly struct RespawnData
{
    public string SceneName { get; }
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }
    public bool TutorialCompleted { get; }

    public RespawnData(
        string sceneName,
        Vector3 position,
        Quaternion rotation,
        bool tutorialCompleted)
    {
        SceneName = sceneName;
        Position = position;
        Rotation = rotation;
        TutorialCompleted = tutorialCompleted;
    }
}
