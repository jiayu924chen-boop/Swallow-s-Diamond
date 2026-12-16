using UnityEngine;
using UnityEngine.UI;

// Concentric contours share their vertices along each straight edge.
// Dimensions in the theme are specified for a 480-unit-wide sheet.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class OzPaperPanel : MaskableGraphic
{
    const int Steps = 12;
    const int Count = 4 * (Steps + 1);

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0 || rect.height <= 0) return;
        var theme = OzTheme.Current;
        float scale = Mathf.Min(rect.width / 480f, rect.height / 200f);
        float radius = theme.sheetRadius * scale;
        float soft = 1f / Mathf.Max(.01f, canvas ? canvas.scaleFactor : 1f);
        float depth = theme.sheetDepth * scale;
        float blur = theme.sheetShadow * scale;
        var paper = theme.sheetPaper;
        var ink = theme.sheetTrim;
        var light = new Color32(255, 251, 225, 255);

        void Ring(float inset, float drop, Color32 tint, bool connect = true)
        {
            int start = mesh.currentVertCount;
            float r = Mathf.Max(0, radius - inset);
            float x = rect.width * .5f - inset - r;
            float y = rect.height * .5f - inset - r;
            for (int corner = 0; corner < 4; corner++)
            {
                var center = rect.center + new Vector2(corner == 0 || corner == 3 ? x : -x,
                                                       (corner < 2 ? y : -y) - drop);
                for (int j = 0; j <= Steps; j++)
                {
                    float angle = (corner + j / (float)Steps) * Mathf.PI * .5f;
                    var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
                    mesh.AddVert(point, tint, Vector2.zero);
                }
            }
            if (!connect) return;
            for (int i = 0; i < Count; i++)
            {
                int a = start + i, b = start + (i + 1) % Count;
                mesh.AddTriangle(a - Count, a, b);
                mesh.AddTriangle(a - Count, b, b - Count);
            }
        }

        // Shadows fade outside the sheet, with more weight below the lip.
        float offset = depth + blur * .23f;
        Ring(-blur, offset, new Color32(37, 23, 10, 0), false);
        Ring(-blur * .66f, offset, new Color32(37, 23, 10, 10));
        Ring(-blur * .35f, offset, new Color32(37, 23, 10, 36));
        Ring(-blur * .12f, offset, new Color32(37, 23, 10, 68));
        Ring(0, offset, new Color32(37, 23, 10, 82));
        Ring(offset, 0, new Color32(37, 23, 10, 82));

        // One physical pixel of coverage at the silhouette, even at low DPI.
        Ring(-soft * .5f, depth, new Color32(94, 63, 32, 0), false);
        Ring(soft * .5f, depth, new Color32(94, 63, 32, 255));
        Ring(soft * .5f + depth, 0, new Color32(191, 147, 82, 255));
        Ring(-soft * .5f, 0, new Color32(104, 74, 37, 0), false);
        Ring(soft * .5f, 0, ink);
        float rim = Mathf.Max(1.25f * scale, soft * .65f);
        Ring(rim, 0, ink);
        Ring(rim + soft, 0, light);
        Ring(rim + soft + scale, 0, light);
        float line = Mathf.Max(7 * scale, rim + 2 * soft + scale);
        Ring(line - soft, 0, paper);
        Ring(line, 0, Color32.Lerp(paper, ink, .60f));
        Ring(line + Mathf.Max(0, scale - soft), 0, Color32.Lerp(paper, ink, .60f));
        Ring(line + Mathf.Max(scale, soft), 0, light);
        Ring(line + Mathf.Max(scale, soft) + 2 * scale, 0, paper);
        int middle = mesh.currentVertCount;
        mesh.AddVert(rect.center, paper, Vector2.zero);
        for (int i = 0; i < Count; i++)
            mesh.AddTriangle(middle, middle - Count + (i + 1) % Count, middle - Count + i);
    }
}
