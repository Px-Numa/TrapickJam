using UnityEngine;

public class ElementComponent : MonoBehaviour
{
    [SerializeField] private ElementDefinition _element;

    public ElementDefinition Element => _element;
}
