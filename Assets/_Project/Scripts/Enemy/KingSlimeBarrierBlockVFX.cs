using UnityEngine;
using UnityEngine.Rendering;

public sealed class KingSlimeBarrierBlockVFX : MonoBehaviour
{
    private const float StartScale = 2.2f;
    private const float EndScale = 8.5f;

    private Material _material;
    private Color _color;
    private float _duration;
    private float _elapsed;

    public static void Spawn(
        Vector3 position,
        Color color,
        float duration)
    {
        GameObject shell = GameObject.CreatePrimitive(
            PrimitiveType.Sphere
        );
        shell.name = "KingSlimeBarrierBlock";
        shell.transform.position = position;
        shell.transform.localScale = Vector3.one * StartScale;

        Collider collider = shell.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }

        KingSlimeBarrierBlockVFX effect =
            shell.AddComponent<KingSlimeBarrierBlockVFX>();
        effect.Initialize(color, duration);
    }

    private void Initialize(Color color, float duration)
    {
        _color = color;
        _duration = Mathf.Max(0.05f, duration);

        Renderer renderer = GetComponent<Renderer>();
        Shader shader = Shader.Find(
            "Universal Render Pipeline/Unlit"
        );
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        if (renderer == null || shader == null)
        {
            Destroy(gameObject);
            return;
        }

        _material = new Material(shader);
        _material.renderQueue = 3100;
        if (_material.HasProperty("_Surface"))
        {
            _material.SetFloat("_Surface", 1f);
        }
        if (_material.HasProperty("_SrcBlend"))
        {
            _material.SetFloat(
                "_SrcBlend",
                (float)BlendMode.SrcAlpha
            );
        }
        if (_material.HasProperty("_DstBlend"))
        {
            _material.SetFloat(
                "_DstBlend",
                (float)BlendMode.OneMinusSrcAlpha
            );
        }
        if (_material.HasProperty("_ZWrite"))
        {
            _material.SetFloat("_ZWrite", 0f);
        }
        _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        SetMaterialColor(_color);
        renderer.sharedMaterial = _material;
    }

    private void Update()
    {
        _elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float eased = 1f - Mathf.Pow(1f - t, 3f);

        transform.localScale = Vector3.one * Mathf.Lerp(
            StartScale,
            EndScale,
            eased
        );

        Color faded = _color;
        faded.a *= 1f - t;
        SetMaterialColor(faded);

        if (t >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private void SetMaterialColor(Color color)
    {
        if (_material == null)
        {
            return;
        }

        _material.color = color;
        if (_material.HasProperty("_BaseColor"))
        {
            _material.SetColor("_BaseColor", color);
        }
        if (_material.HasProperty("_Color"))
        {
            _material.SetColor("_Color", color);
        }
    }

    private void OnDestroy()
    {
        if (_material != null)
        {
            Destroy(_material);
            _material = null;
        }
    }
}
