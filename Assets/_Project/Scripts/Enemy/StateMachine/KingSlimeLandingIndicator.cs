using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// キングスライムのStamp着地点と衝撃波範囲を示す、再利用可能な予告リング。
/// StampごとのInstantiate/Destroyを避け、表示中だけ明滅を更新する。
/// </summary>
public sealed class KingSlimeLandingIndicator :
    MonoBehaviour
{
    private const int SegmentCount = 64;

    private LineRenderer _outerRing;
    private LineRenderer _centerRing;
    private Material _material;
    private Color _color;
    private float _lineWidth;
    private float _pulsePeriod;

    public static KingSlimeLandingIndicator Create(
        string ownerName,
        float outerRadius,
        float centerRadius,
        float lineWidth,
        float pulsePeriod,
        Color color)
    {
        GameObject indicatorObject =
            new GameObject(
                $"{ownerName}_StampLandingIndicator"
            );

        KingSlimeLandingIndicator indicator =
            indicatorObject.AddComponent<
                KingSlimeLandingIndicator
            >();

        if (!indicator.Initialize(
                outerRadius,
                centerRadius,
                lineWidth,
                pulsePeriod,
                color
            ))
        {
            Destroy(indicatorObject);
            return null;
        }

        indicator.Hide();
        return indicator;
    }

    public void Show(Vector3 position)
    {
        transform.position = position;

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void Dispose()
    {
        if (this != null)
        {
            Destroy(gameObject);
        }
    }

    private bool Initialize(
        float outerRadius,
        float centerRadius,
        float lineWidth,
        float pulsePeriod,
        Color color)
    {
        Shader shader =
            Shader.Find("Sprites/Default");

        if (shader == null)
        {
            shader = Shader.Find(
                "Universal Render Pipeline/Unlit"
            );
        }

        if (shader == null)
        {
            Debug.LogWarning(
                $"[{nameof(KingSlimeLandingIndicator)}] " +
                "予告リング用Shaderが見つかりません。"
            );
            return false;
        }

        _material = new Material(shader);
        _material.name =
            "KingSlimeLandingIndicator_Runtime";
        _material.color = color;

        _color = color;
        _lineWidth = Mathf.Max(0.02f, lineWidth);
        _pulsePeriod = Mathf.Max(0.1f, pulsePeriod);

        _outerRing =
            CreateRing(
                "ShockwaveRange",
                Mathf.Max(0.1f, outerRadius)
            );
        _centerRing =
            CreateRing(
                "LandingPoint",
                Mathf.Max(0.1f, centerRadius)
            );

        return true;
    }

    private LineRenderer CreateRing(
        string ringName,
        float radius)
    {
        GameObject ringObject =
            new GameObject(ringName);
        ringObject.transform.SetParent(
            transform,
            false
        );

        LineRenderer line =
            ringObject.AddComponent<LineRenderer>();

        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = SegmentCount;
        line.textureMode =
            LineTextureMode.Stretch;
        line.alignment = LineAlignment.View;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        line.shadowCastingMode =
            ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = _material;
        line.startWidth = _lineWidth;
        line.endWidth = _lineWidth;
        line.startColor = _color;
        line.endColor = _color;

        for (int i = 0; i < SegmentCount; i++)
        {
            float angle =
                i *
                Mathf.PI *
                2f /
                SegmentCount;

            line.SetPosition(
                i,
                new Vector3(
                    Mathf.Cos(angle) * radius,
                    0f,
                    Mathf.Sin(angle) * radius
                )
            );
        }

        return line;
    }

    private void Update()
    {
        float pulse =
            0.5f +
            0.5f *
            Mathf.Sin(
                Time.time *
                Mathf.PI *
                2f /
                _pulsePeriod
            );
        Color currentColor = _color;
        currentColor.a *=
            Mathf.Lerp(0.45f, 1f, pulse);

        ApplyPulse(
            _outerRing,
            currentColor,
            Mathf.Lerp(
                _lineWidth * 0.75f,
                _lineWidth * 1.35f,
                pulse
            )
        );
        ApplyPulse(
            _centerRing,
            currentColor,
            Mathf.Lerp(
                _lineWidth * 1.25f,
                _lineWidth * 2f,
                1f - pulse
            )
        );
    }

    private static void ApplyPulse(
        LineRenderer line,
        Color color,
        float width)
    {
        if (line == null)
        {
            return;
        }

        line.startColor = color;
        line.endColor = color;
        line.startWidth = width;
        line.endWidth = width;
    }

    private void OnDestroy()
    {
        if (_material != null)
        {
            Destroy(_material);
        }
    }
}
