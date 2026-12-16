using UnityEngine;
using UnityEngine.UI;

// The corner remains circular when the safe-area aspect ratio changes.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ProgressCorner : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds=rectTransform.rect;
        Vector2 origin=new Vector2(bounds.xMin,bounds.yMax);
        float radius=Mathf.Min(bounds.width,bounds.height);
        mesh.AddVert(origin,color,Vector2.zero);
        const int segments=32;
        for(int i=0;i<=segments;i++)
        {
            float a=i*Mathf.PI/(2*segments);
            mesh.AddVert(origin+radius*new Vector2(Mathf.Cos(a),-Mathf.Sin(a)),color,Vector2.zero);
            if(i>0)mesh.AddTriangle(0,i+1,i);
        }
    }
}
