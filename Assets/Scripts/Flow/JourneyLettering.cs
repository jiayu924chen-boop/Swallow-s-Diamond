using UnityEngine;
using UnityEngine.UI;

// Keep uGUI wrapping and Best Fit. Add tracking only inside the remaining line width.
[RequireComponent(typeof(Text))]
public sealed class JourneyLettering : BaseMeshEffect
{
    RectTransform safe;
    Text label;
    Shadow depth;
    int size;
    float tracking;
    bool gilded;

    internal void Bind(RectTransform area, int points, float spacing, bool gold, bool outlined)
    {
        safe = area;
        label = (Text)graphic;
        size = points;
        tracking = spacing;
        gilded = gold;
        depth = outlined ? gameObject.AddComponent<Outline>() : gameObject.AddComponent<Shadow>();
        depth.effectColor = outlined ? new Color32(42, 21, 35, 223) : new Color32(12, 9, 26, 190);
        Refresh();
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        if (safe && depth) Refresh();
    }

    void Refresh()
    {
        Vector2 area = safe.rect.size;
        float scale = Mathf.Min(area.x / 405f, area.y / 720f);
        int pixels = Mathf.Max(10, Mathf.RoundToInt(size * scale));
        label.resizeTextMaxSize = pixels;
        label.fontSize = pixels;
        float edge = Mathf.Clamp(pixels * (depth is Outline ? .044f : .075f), 1f, 5f);
        depth.effectDistance = new Vector2(depth is Outline ? edge : 0, -edge);
    }

    internal void SetTarget(Color tint)
    {
        label.color = Color.Lerp(tint, Color.white, .57f);
        depth.effectColor = TargetInk(tint);
    }

    internal static Color TargetInk(Color tint) =>
        Color.Lerp(new Color32(11, 7, 23, 255), tint, .28f);

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || !label || mesh.currentVertCount == 0 || mesh.currentVertCount % 4 != 0) return;
        int count = mesh.currentVertCount / 4;
        float gap = 0;
        UIVertex vertex = default;
        if (tracking > 0 && count > 1 && label.cachedTextGenerator.lineCount == 1)
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                min = Mathf.Min(min, vertex.position.x);
                max = Mathf.Max(max, vertex.position.x);
            }
            Rect rect = label.rectTransform.rect;
            float spare = Mathf.Max(0, Mathf.Min(min - rect.xMin, rect.xMax - max) - 2);
            gap = Mathf.Min(tracking * label.cachedTextGenerator.fontSizeUsedForBestFit, 2 * spare / (count - 1));
        }

        if (gap == 0 && !gilded) return;
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            vertex.position.x += (i / 4 - (count - 1) * .5f) * gap;
            if (gilded)
            {
                Color32 tone = i % 4 < 2 ? new Color32(255, 248, 211, 255) : new Color32(241, 179, 91, 255);
                tone.a = vertex.color.a;
                vertex.color = tone;
            }
            mesh.SetUIVertex(vertex, i);
        }
    }
}
