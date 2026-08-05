using UnityEngine;

[CreateAssetMenu(
    fileName = "IhoneHintSettings",
    menuName = "TrapickJam/IHone Hint Settings")]
public sealed class IhoneHintSettings : ScriptableObject
{
    [SerializeField] private Texture2D _defaultCharacterImage;
    [SerializeField, Min(0.1f)] private float _defaultDisplayDuration = 4f;

    public Texture2D DefaultCharacterImage => _defaultCharacterImage;
    public float DefaultDisplayDuration =>
        Mathf.Max(0.1f, _defaultDisplayDuration);
}
