using UnityEngine;
using UnityEngine.UI;

// Split a simple title quad along the dark cheek contours. Using the same UVs
// on the foreground and shadow keeps both aligned with the animated stencil.
internal sealed class TitleWingMesh : BaseMeshEffect
{
    internal bool FadeAtGrass { get; set; }
    Quaternion left = Quaternion.identity, right = Quaternion.identity;
    static readonly Vector3[] seams = {
        // Source y, left and right edges of the stationary head, in title pixels.
        new(150,728,850), new(174,728,850), new(192,720,855),
        new(210,714,863), new(235,714,863)
    };

    internal static Vector2 Pivot(bool isLeft) =>
        new((isLeft ? 719f : 859f)/1536f,1-210f/1024f);

    internal void SetPose(Quaternion a, Quaternion b)
    {
        if(left.Equals(a) && right.Equals(b)) return;
        left=a;
        right=b;
        graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if(!IsActive() || mesh.currentVertCount!=4) return;
        UIVertex bottom=default,top=default;
        mesh.PopulateUIVertex(ref bottom,0);
        mesh.PopulateUIVertex(ref top,2);
        mesh.Clear();
        var width=top.position.x-bottom.position.x;
        var height=top.position.y-bottom.position.y;

        void Vertex(float x,float y,int side)
        {
            var vertex=bottom;
            // Fade only the cast shadow before the two horizontal artwork cuts.
            if(FadeAtGrass && (y==511 || y==865)) vertex.color.a=0;
            var uv=new Vector2(x/1536f,1-y/1024f);
            vertex.uv0=new Vector4(Mathf.Lerp(bottom.uv0.x,top.uv0.x,uv.x),
                Mathf.Lerp(bottom.uv0.y,top.uv0.y,uv.y),0,0);
            Vector3 position=new Vector3(uv.x*width,uv.y*height,0);
            if(side!=0)
            {
                var anchor=Pivot(side<0);
                var root=new Vector3(anchor.x*width,anchor.y*height,0);
                position=root+(side<0?left:right)*(position-root);
            }
            vertex.position=bottom.position+position;
            mesh.AddVert(vertex);
        }

        void Strip(float y0,float y1,float x0,float x1,float x2,float x3,int side=0)
        {
            int n=mesh.currentVertCount;
            Vertex(x2,y1,side);
            Vertex(x0,y0,side);
            Vertex(x1,y0,side);
            Vertex(x3,y1,side);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n+2,n+3,n);
        }

        // Tuck a few pixels of each wing root behind the face.
        for(int i=1;i<seams.Length;i++)
        {
            var a=seams[i-1];
            var b=seams[i];
            // The sprout leaves come close to the upper corners of both cuts.
            float overlap=i==1 ? -6 : 5;
            Strip(a.x,b.x,650,a.y+overlap,650,b.y+5,-1);
            Strip(a.x,b.x,a.z-overlap,923,b.z-5,923,1);
            Strip(a.x,b.x,a.y,a.z,b.y,b.z);
        }
        Strip(0,150,0,1536,0,1536);
        // Skip the two painted lawns in the menu, its shadow and the shine mask.
        // The static loading screen continues to use the entire uncut sprite.
        if(FadeAtGrass) Strip(235,464,0,1536,0,1536);
        Strip(FadeAtGrass ? 464 : 235,511,0,1536,0,1536);
        Strip(595,804,0,1536,0,1536);
        if(FadeAtGrass) Strip(804,818,222,1296,222,1296);
        Strip(FadeAtGrass ? 818 : 804,865,222,1296,222,1296);

        Strip(150,235,0,650,0,650);
        Strip(150,235,923,1536,923,1536);
    }
}
