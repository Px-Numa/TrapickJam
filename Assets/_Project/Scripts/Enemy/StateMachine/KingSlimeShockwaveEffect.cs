using UnityEngine;

/// <summary>
/// Stamp着地点から広がる軽量なリング表示。生成物とMaterialは自身で破棄する。
/// </summary>
public sealed class KingSlimeShockwaveEffect :
    MonoBehaviour
{
    private const int SegmentCount = 64;
    private const float RingHeight = 0.08f;
    private const float MinimumWidth = 0.04f;

    private LineRenderer _line;
    private Material _material;
    private float _radius;
    private float _duration;
    private float _elapsedTime;
    private Color _color;

    public static void Create(
        Vector3 position,
        float radius,
        float duration,
        Color color)
    {
        GameObject effectObject =
            new GameObject("KingSlimeShockwave");

        effectObject.transform.position =
            position + Vector3.up * RingHeight;

        KingSlimeShockwaveEffect effect =
            effectObject.AddComponent<
                KingSlimeShockwaveEffect
            >();

        effect.Initialize(
            radius,
            duration,
            color
        );
    }

    private void Initialize(
        float radius,
        float duration,
        Color color)
    {
        _radius = Mathf.Max(0.1f, radius);
        _duration = Mathf.Max(0.05f, duration);
        _color = color;

        _line =
            gameObject.AddComponent<LineRenderer>();
        _line.useWorldSpace = false;
        _line.loop = true;
        _line.positionCount = SegmentCount;
        _line.textureMode =
            LineTextureMode.Stretch;
        _line.numCornerVertices = 2;
        _line.numCapVertices = 2;

        Shader shader =
            Shader.Find(
                "Universal Render Pipeline/Unlit"
            );

        if (shader == null)
        {
            shader = Shader.Find(
                "Sprites/Default"
            );
        }

        if (shader != null)
        {
            _material = new Material(shader);
            _material.color = color;
            _line.material = _material;
        }

        UpdateRing(0f);
    }

    private void Update()
    {
        _elapsedTime += Time.deltaTime;
        float progress =
            Mathf.Clamp01(
                _elapsedTime / _duration
            );

        UpdateRing(progress);

        if (progress >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private void UpdateRing(float progress)
    {
        float currentRadius =
            Mathf.Lerp(
                _radius * 0.15f,
                _radius,
                progress
            );
        float alpha =
            1f - progress;
        Color currentColor = _color;
        currentColor.a *= alpha;

        _line.startColor = currentColor;
        _line.endColor = currentColor;

        float width =
            Mathf.Lerp(
                _radius * 0.12f,
                MinimumWidth,
                progress
            );

        _line.startWidth = width;
        _line.endWidth = width;

        for (int i = 0; i < SegmentCount; i++)
        {
            float angle =
                i *
                Mathf.PI *
                2f /
                SegmentCount;

            _line.SetPosition(
                i,
                new Vector3(
                    Mathf.Cos(angle) *
                    currentRadius,
                    0f,
                    Mathf.Sin(angle) *
                    currentRadius
                )
            );
        }
    }

    private void OnDestroy()
    {
        if (_material != null)
        {
            Destroy(_material);
        }
    }
}
