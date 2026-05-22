using UnityEngine;

[CreateAssetMenu(fileName = "Element", menuName = "TrapCollector/Element")]
public class ElementDefinition : ScriptableObject
{
    [SerializeField] private string _elementName;

    public string ElementName => _elementName;
}
