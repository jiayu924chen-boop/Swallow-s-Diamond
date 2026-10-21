using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class IconButtonGraphic : Graphic
{
    public int icon;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        float width = rect.width;
        float height = rect.height;
        float thickness = Mathf.Max(2.5f, Mathf.Min(width, height) * 0.14f);
        Vector2 center = rect.center;

        if (icon == 0)
        {
            float left = rect.xMin + width * 0.24f;
            float right = rect.xMax - width * 0.22f;
            AddLine(vh, new Vector2(right, center.y), new Vector2(left, center.y), thickness);
            AddLine(vh, new Vector2(left, center.y), new Vector2(center.x, rect.yMax - height * 0.22f), thickness);
            AddLine(vh, new Vector2(left, center.y), new Vector2(center.x, rect.yMin + height * 0.22f), thickness);
            return;
        }

        float radius = Mathf.Min(width, height) * 0.34f;
        float startAngle = 220f * Mathf.Deg2Rad;
        float sweepAngle = 280f * Mathf.Deg2Rad;
        Vector2 previous = center + new Vector2(Mathf.Cos(startAngle), Mathf.Sin(startAngle)) * radius;
        for (int i = 1; i <= 24; i++)
        {
            float t = startAngle + sweepAngle * (i / 24f);
            Vector2 next = center + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius;
            AddLine(vh, previous, next, thickness);
            previous = next;
        }

        Vector2 tip = center + new Vector2(Mathf.Cos(startAngle + sweepAngle), Mathf.Sin(startAngle + sweepAngle)) * radius;
        AddLine(vh, tip, tip + new Vector2(radius * 0.54f, radius * 0.05f), thickness);
        AddLine(vh, tip, tip + new Vector2(radius * 0.20f, -radius * 0.50f), thickness);
    }

    private void AddLine(VertexHelper vh, Vector2 from, Vector2 to, float thickness)
    {
        Vector2 delta = to - from;
        if (delta.sqrMagnitude <= 0.001f)
        {
            return;
        }

        Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (thickness * 0.5f);
        int start = vh.currentVertCount;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = from + normal;
        vh.AddVert(vertex);
        vertex.position = from - normal;
        vh.AddVert(vertex);
        vertex.position = to - normal;
        vh.AddVert(vertex);
        vertex.position = to + normal;
        vh.AddVert(vertex);

        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }
}
