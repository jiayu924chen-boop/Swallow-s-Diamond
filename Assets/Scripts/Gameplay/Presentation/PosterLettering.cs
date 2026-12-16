using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Local to gameplay. Keep the source Text and its layout intact for localization.
[RequireComponent(typeof(Text))]
public sealed class PosterLettering : BaseMeshEffect
{
    static Font latin, chinese;
    readonly List<UIVertex> source = new List<UIVertex>();
    readonly UIVertex[] quad = new UIVertex[4];

    public static void Apply(Text label, bool onScene = false)
    {
        bool english = JourneyText.English;
        if (english && !latin)
            latin = Font.CreateDynamicFontFromOSFont(new[] {
                "Impact", "Roboto Condensed", "Arial Black", "Arial" }, 32);
        if (!english && !chinese)
            chinese = Font.CreateDynamicFontFromOSFont(new[] {
                "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" }, 32);
        Font face = english ? latin : chinese;
        if (face) label.font = face;
        label.fontStyle = FontStyle.Bold;
        label.text = label.text.ToUpperInvariant();
        label.gameObject.AddComponent<PosterLettering>();
        if (!onScene) return;
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(20, 26, 26, 255);
        float edge = Mathf.Max(1, Mathf.Round(Screen.width / 360f));
        outline.effectDistance = new Vector2(edge, -edge);
    }

    static UIVertex Edge(UIVertex a, UIVertex b, float t, float offset)
    {
        a.position = Vector3.Lerp(a.position, b.position, t);
        a.position.x += offset;
        a.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
        return a;
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount == 0 || mesh.currentVertCount % 4 != 0) return;
        source.Clear();
        float width = graphic.rectTransform.rect.width;
        TextAnchor align = ((Text)graphic).alignment;
        float pivot = align == TextAnchor.MiddleLeft ? -width*.5f :
                      align == TextAnchor.MiddleRight ? width*.5f : 0;
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            UIVertex v = default;
            mesh.PopulateUIVertex(ref v, i);
            v.position.x = pivot + (v.position.x - pivot) * .84f;
            source.Add(v);
        }
        mesh.Clear();
        for (int i = 0; i < source.Count; i += 4)
        {
            var tl = source[i]; var tr = source[i+1];
            var br = source[i+2]; var bl = source[i+3];
            float height = Mathf.Abs(tl.position.y - bl.position.y);
            // Small counters stay solid. Larger letters have a stepped print edge.
            float step = height < 22 ? 0 : Mathf.Max(1, Mathf.Round(height / 34));
            float cut = (5 + i/4 % 6) / 16f;
            int bands = step == 0 ? 1 : 3;
            for (int band = 0; band < bands; band++)
            {
                float top = band == 0 ? 0 : band == 1 ? cut : cut + .125f;
                float bottom = band == bands-1 ? 1 : band == 0 ? cut : cut + .125f;
                float shift = band == 1 ? ((i & 4) == 0 ? step : -step) : 0;
                quad[0] = Edge(tl, bl, top, shift);
                quad[1] = Edge(tr, br, top, shift);
                quad[2] = Edge(tr, br, bottom, shift);
                quad[3] = Edge(tl, bl, bottom, shift);
                mesh.AddUIVertexQuad(quad);
            }
        }
    }
}
