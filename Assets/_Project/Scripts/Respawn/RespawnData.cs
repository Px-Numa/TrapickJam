using UnityEngine;

public readonly struct RespawnData
{
    public string SceneName { get; }
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }

    public RespawnData(
        string sceneName,
        Vector3 position,
        Quaternion rotation)
    {
        SceneName = sceneName;
        Position = position;
        Rotation = rotation;
    }
}
