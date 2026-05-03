using UnityEngine;

public class TrapInstance : MonoBehaviour
{
    [SerializeField] private TrapDefinition _definition;

    public TrapDefinition Definition => _definition;

    public void Initialize(TrapDefinition definition)
    {
        _definition = definition;
    }
}