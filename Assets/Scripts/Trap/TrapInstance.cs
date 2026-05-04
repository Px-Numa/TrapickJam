using UnityEngine;

public class TrapInstance : MonoBehaviour
{
    [SerializeField] private TrapDefinition _definition;

    public TrapDefinition Definition => _definition;

    private Renderer[] _renderers;
    private Material[][] _originalSharedMaterials;

    private void Awake()
    {
        CacheOriginalMaterials();
    }

    public void Initialize(TrapDefinition definition)
    {
        _definition = definition;
    }

    public void SetPickupHighlighted(bool highlighted, Material highlightMaterial)
    {
        if (_renderers == null || _originalSharedMaterials == null)
        {
            CacheOriginalMaterials();
        }

        if (_renderers == null)
        {
            return;
        }

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null)
            {
                continue;
            }

            if (highlighted && highlightMaterial != null)
            {
                Material[] highlightMaterials = new Material[_renderers[i].sharedMaterials.Length];

                for (int j = 0; j < highlightMaterials.Length; j++)
                {
                    highlightMaterials[j] = highlightMaterial;
                }

                _renderers[i].sharedMaterials = highlightMaterials;
            }
            else
            {
                _renderers[i].sharedMaterials = _originalSharedMaterials[i];
            }
        }
    }

    public void Collect()
    {
        Destroy(gameObject);
    }

    private void CacheOriginalMaterials()
    {
        _renderers = GetComponentsInChildren<Renderer>();

        if (_renderers == null)
        {
            return;
        }

        _originalSharedMaterials = new Material[_renderers.Length][];

        for (int i = 0; i < _renderers.Length; i++)
        {
            _originalSharedMaterials[i] = _renderers[i].sharedMaterials;
        }
    }
}