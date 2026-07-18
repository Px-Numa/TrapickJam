using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class MiniMapCircleGraphic : MaskableGraphic
{
    [SerializeField, Min(0f)] private float _thickness;
    [SerializeField, Range(12, 96)] private int _segments = 48;

    public float Thickness
    {
        get => _thickness;
        set
        {
            _thickness = Mathf.Max(0f, value);
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();

        Rect rect = rectTransform.rect;
        float outerRadius = Mathf.Min(rect.width, rect.height) * 0.5f;
        float innerRadius = _thickness > 0f ? Mathf.Max(0f, outerRadius - _thickness) : 0f;
        Vector2 center = rect.center;
        int segments = Mathf.Max(3, _segments);

        if (innerRadius <= 0f)
        {
            DrawFilledCircle(vertexHelper, center, outerRadius, segments);
        }
        else
        {
            DrawRing(vertexHelper, center, outerRadius, innerRadius, segments);
        }
    }

    private void DrawFilledCircle(VertexHelper vertexHelper, Vector2 center, float radius, int segments)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = center;
        vertexHelper.AddVert(vertex);

        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            vertex.position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            vertexHelper.AddVert(vertex);
        }

        for (int i = 1; i <= segments; i++)
        {
            vertexHelper.AddTriangle(0, i, i + 1);
        }
    }

    private void DrawRing(VertexHelper vertexHelper, Vector2 center, float outerRadius, float innerRadius, int segments)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));

            vertex.position = center + direction * outerRadius;
            vertexHelper.AddVert(vertex);

            vertex.position = center + direction * innerRadius;
            vertexHelper.AddVert(vertex);
        }

        for (int i = 0; i < segments; i++)
        {
            int index = i * 2;
            vertexHelper.AddTriangle(index, index + 1, index + 2);
            vertexHelper.AddTriangle(index + 2, index + 1, index + 3);
        }
    }
}
