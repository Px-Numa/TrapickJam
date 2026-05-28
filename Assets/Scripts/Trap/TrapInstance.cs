using UnityEngine;

public class TrapInstance : MonoBehaviour
{
    [Header("トラップ定義")]
    [SerializeField] private string _displayName = "";
    [SerializeField] private Sprite _icon;
    [SerializeField] private GameObject _previewPrefab;
    [SerializeField] private Vector3 _halfExtents = new Vector3(0.5f, 0.15f, 0.5f);

    public string DisplayName => _displayName;
    public Sprite Icon => _icon;
    public GameObject PreviewPrefab => _previewPrefab;
    public Vector3 HalfExtents => _halfExtents;

    private Renderer[] _renderers;
    private Material[][] _originalSharedMaterials;

    private void Awake()
    {
        CacheOriginalMaterials();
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