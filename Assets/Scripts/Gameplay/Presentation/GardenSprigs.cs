using UnityEngine;
using UnityEngine.UI;

// Nine independently rooted tufts share one UI mesh per cell.
public sealed class GardenSprigs : Image
{
    public const float Duration=.78f;
    private float age=Duration;
    private Vector2Int travel;
    private int seed;

    private Image turf;
    private float lead;
    private Coroutine playback;
    public bool Reversing { get; private set; }

    public void Bind(Image ground,Vector2Int delta,int variation,bool fresh,float advance)
    {
        turf=ground;
        age=fresh?0:Duration;
        lead=advance;
        travel=delta;
        seed=variation;
        Paint();
        if(fresh) ResumeGrowth();
    }

    public void Reverse()
    {
        Reversing=true;
        lead=0;
        if(playback==null) playback=StartCoroutine(Play());
    }

    public void ResumeGrowth()
    {
        Reversing=false;
        if(playback==null) playback=StartCoroutine(Play());
    }

    private System.Collections.IEnumerator Play()
    {
        while(true)
        {
            yield return null;
            float speed=1+(age<.25f?lead/.25f:0);
            age=Mathf.MoveTowards(age,Reversing?0:Duration,Time.unscaledDeltaTime*speed);
            Paint();
            if(Reversing && age<=0)
            {
                transform.parent.gameObject.SetActive(false);
                Destroy(transform.parent.gameObject);
                yield break;
            }
            if(!Reversing && age>=Duration) break;
        }
        playback=null;
    }

    private void Paint()
    {
        var tint=turf.color;
        tint.a=GardenGrowth.Cover(age);
        turf.color=tint;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(!sprite) return;
        var rect=rectTransform.rect;
        var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
        for(int i=0;i<9;i++)
        {
            float x,y,w,h,opacity;
            GardenGrowth.Tuft(i,seed,age,travel.x,travel.y,out x,out y,out w,out h,out opacity);
            if(opacity<=0) continue;
            float left=rect.xMin+x*rect.width, bottom=rect.yMax-y*rect.height;
            float right=left+w*rect.width, top=bottom+h*rect.height;
            var tint=color;
            tint.a*=opacity;
            int n=mesh.currentVertCount;
            mesh.AddVert(new Vector3(left,bottom),tint,new Vector2(uv.x,uv.y));
            mesh.AddVert(new Vector3(left,top),tint,new Vector2(uv.x,uv.w));
            mesh.AddVert(new Vector3(right,top),tint,new Vector2(uv.z,uv.w));
            mesh.AddVert(new Vector3(right,bottom),tint,new Vector2(uv.z,uv.y));
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n+2,n+3,n);
        }
    }
}

// Normalized coordinates, top to bottom. The roots stay fixed as the leaves unfold.
internal static class GardenGrowth
{
    static float Ease(float t)
    {
        t=System.Math.Max(0f,System.Math.Min(1f,t));
        return t*t*(3-2*t);
    }

    public static float Cover(float seconds) => Ease((seconds-.11f)/.58f);

    public static void Tuft(int i,int seed,float age,int dr,int dc,
        out float x,out float y,out float width,out float height,out float opacity)
    {
        int row=i/3,col=i%3;
        int wave=1+(row-1)*dr+(col-1)*dc;
        float variation=((i*7+seed)%11)*.1f;
        float t=(age-.035f-wave*.112f-variation*.065f)/.45f;
        float grow=Ease(t);
        opacity=Ease(t*3);
        width=(.34f+.04f*variation)*(.18f+.82f*grow);
        height=(.32f+.05f*variation)*grow*(1+.09f*(float)System.Math.Sin(grow*System.Math.PI));
        x=.195f+col*.305f-width*.5f;
        y=.37f+row*.295f+.024f*variation;
    }
}
