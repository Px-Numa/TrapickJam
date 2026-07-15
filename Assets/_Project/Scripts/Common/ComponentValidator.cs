using UnityEngine;

/// <summary>
/// [SerializeField]されているオブジェクトのnullチェックを行う
/// </summary>
public static class ComponentValidator
{
    public static bool Validate<T>(T obj, MonoBehaviour owner)
    {
        if (obj == null)
        {
            Debug.LogError($"{typeof(T).Name} がセットされていません", owner);
            return false;
        }
        return true;
    }
}
