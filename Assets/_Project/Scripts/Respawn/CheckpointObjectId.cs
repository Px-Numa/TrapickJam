using UnityEngine;

[DisallowMultipleComponent]
public sealed class CheckpointObjectId : MonoBehaviour
{
    [SerializeField, HideInInspector] private string _value;

    public string Value => _value;

#if UNITY_EDITOR
    public void EnsureValue()
    {
        if (!string.IsNullOrWhiteSpace(_value))
        {
            return;
        }

        _value = System.Guid.NewGuid().ToString("N");
        UnityEditor.EditorUtility.SetDirty(this);
    }

    public void AssignNewValue()
    {
        _value = System.Guid.NewGuid().ToString("N");
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
