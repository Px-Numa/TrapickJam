using UnityEngine;

[CreateAssetMenu(fileName = "RimLightSettings", menuName = "TrapCollector/Visual/Rim Light Settings")]
public sealed class RimLightSettings : ScriptableObject
{
    [SerializeField] private Color _rimColor = new Color(0.55f, 0.85f, 1f, 1f);
    [SerializeField, Range(0f, 3f)] private float _rimStrength = 0.25f;
    [SerializeField, Range(0.5f, 8f)] private float _rimPower = 2.4f;

    public Color RimColor => _rimColor;
    public float RimStrength => _rimStrength;
    public float RimPower => _rimPower;
}
