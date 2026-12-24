using UnityEngine;
using UnityEngine.UI;

// Both lawns are authored as continuous illustrations on one 1536 x 1024 sheet.
// Each patch turns around its own root. The moss below stays planted.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class TitleMeadow : MaskableGraphic
{
    // Source coordinates, with lift defining the fixed slope of the lawn.
    readonly struct Edge
    {
        public readonly float u,v,overlap,lift;
        public Edge(float u,float v,float overlap,float lift)
        { this.u=u; this.v=v; this.overlap=overlap; this.lift=lift; }
    }

    readonly struct Patch
    {
        public readonly float x,y,angle,lift;
        public readonly Edge[] edges;
        public Patch(float x,float y,float angle,float lift,params Edge[] edges)
        { this.x=x; this.y=y; this.angle=angle; this.lift=lift; this.edges=edges; }
    }

    static readonly Patch[] upper = {
        new(0,0,0,0,
            new Edge(0,280,0,38), new Edge(8,280,0,37), new Edge(29,280,0,35), new Edge(37,345,14,34),
            new Edge(72,349,18,30), new Edge(109,352,21,26), new Edge(164,337,6,18), new Edge(216,332,2,10),
            new Edge(224,280,0,9), new Edge(280,280,0,9), new Edge(288,334,3,10), new Edge(309,345,14,11),
            new Edge(329,336,5,11), new Edge(362,332,2,8), new Edge(370,280,0,7), new Edge(429,280,0,3),
            new Edge(437,338,7,4), new Edge(448,351,20,4), new Edge(474,349,18,5), new Edge(524,334,3,6),
            new Edge(581,332,2,2), new Edge(589,280,0,1), new Edge(611,280,0,-2), new Edge(619,337,6,-2),
            new Edge(626,346,15,-1), new Edge(657,332,2,0), new Edge(692,332,2,1), new Edge(700,280,0,0),
            new Edge(738,280,0,1), new Edge(746,332,2,1), new Edge(782,346,15,3), new Edge(806,340,9,3),
            new Edge(834,332,2,2), new Edge(842,280,0,1), new Edge(892,280,0,0), new Edge(900,338,7,0),
            new Edge(911,344,13,1), new Edge(947,333,2,3), new Edge(999,335,4,6), new Edge(1055,332,2,3),
            new Edge(1063,280,0,3), new Edge(1118,280,0,3), new Edge(1126,332,2,4), new Edge(1174,345,14,8),
            new Edge(1199,337,6,7), new Edge(1229,332,2,6), new Edge(1237,280,0,6), new Edge(1276,280,0,7),
            new Edge(1284,337,6,8), new Edge(1291,345,14,9), new Edge(1325,332,2,14), new Edge(1380,332,2,19),
            new Edge(1388,280,0,20), new Edge(1413,280,0,21), new Edge(1421,333,2,23), new Edge(1454,337,6,27),
            new Edge(1477,345,14,31), new Edge(1505,345,14,35), new Edge(1513,280,0,36), new Edge(1528,280,0,38),
            new Edge(1536,280,0,39)),
        new(103,349,10,27,
            new Edge(37,345,0,34), new Edge(72,349,0,30), new Edge(109,352,0,26), new Edge(164,337,0,18),
            new Edge(216,328,0,10)),
        new(312,343,19,11,
            new Edge(288,334,0,10), new Edge(309,345,0,11), new Edge(329,336,0,11), new Edge(362,322,0,8)),
        new(448,348,8,4,
            new Edge(437,338,0,4), new Edge(448,351,0,4), new Edge(474,349,0,5), new Edge(524,334,0,6),
            new Edge(581,329,0,2)),
        new(624,344,15,-1,
            new Edge(619,337,0,-2), new Edge(626,346,0,-1), new Edge(657,327,0,0), new Edge(692,315,0,1)),
        new(785,345,18,3,
            new Edge(746,330,0,1), new Edge(782,346,0,3), new Edge(806,340,0,3), new Edge(834,331,0,2)),
        new(909,342,8,1,
            new Edge(900,338,0,0), new Edge(911,344,0,1), new Edge(947,333,0,3), new Edge(999,335,0,6),
            new Edge(1055,322,0,3)),
        new(1176,344,18,8,
            new Edge(1126,323,0,4), new Edge(1174,345,0,8), new Edge(1199,337,0,7), new Edge(1229,327,0,6)),
        new(1289,344,12,9,
            new Edge(1284,337,0,8), new Edge(1291,345,0,9), new Edge(1325,327,0,14), new Edge(1380,317,0,19)),
        new(1443,345,13,26,
            new Edge(1421,333,0,23), new Edge(1454,337,0,27), new Edge(1477,345,0,31), new Edge(1505,345,0,35))
    };
    static readonly Patch[] lower = {
        new(0,0,0,0,
            new Edge(0,685,0,45), new Edge(8,685,0,44), new Edge(37,685,0,41), new Edge(45,772,11,40),
            new Edge(77,781,20,36), new Edge(111,776,15,32), new Edge(166,762,2,24), new Edge(218,761,2,15),
            new Edge(226,685,0,14), new Edge(270,685,0,11), new Edge(278,770,9,11), new Edge(285,779,18,11),
            new Edge(323,777,16,13), new Edge(371,765,4,15), new Edge(424,761,2,10), new Edge(432,685,0,9),
            new Edge(465,685,0,7), new Edge(473,761,2,6), new Edge(506,761,2,5), new Edge(533,775,14,7),
            new Edge(540,765,4,7), new Edge(548,685,0,8), new Edge(612,685,0,7), new Edge(620,761,2,6),
            new Edge(644,771,10,3), new Edge(666,777,16,2), new Edge(686,766,5,1), new Edge(709,761,2,1),
            new Edge(717,685,0,1), new Edge(804,685,0,2), new Edge(812,767,6,3), new Edge(838,778,17,4),
            new Edge(862,767,6,3), new Edge(870,685,0,3), new Edge(962,685,0,3), new Edge(970,768,7,4),
            new Edge(976,776,15,4), new Edge(1013,765,4,7), new Edge(1053,761,2,8), new Edge(1112,761,2,4),
            new Edge(1120,685,0,4), new Edge(1126,685,0,5), new Edge(1134,761,2,6), new Edge(1179,762,2,10),
            new Edge(1216,777,16,11), new Edge(1227,765,4,11), new Edge(1237,764,3,12), new Edge(1272,766,5,15),
            new Edge(1300,779,18,19), new Edge(1301,762,2,19), new Edge(1322,764,3,22), new Edge(1353,779,18,25),
            new Edge(1380,772,11,28), new Edge(1407,761,2,31), new Edge(1410,778,17,32), new Edge(1442,766,5,35),
            new Edge(1499,761,2,33), new Edge(1507,685,0,33), new Edge(1528,685,0,32), new Edge(1536,685,0,32)),
        new(82,779,9,35,
            new Edge(45,772,0,40), new Edge(77,781,0,36), new Edge(111,776,0,32), new Edge(166,762,0,24),
            new Edge(218,754,0,15)),
        new(284,777,8,11,
            new Edge(278,770,0,11), new Edge(285,779,0,11), new Edge(323,777,0,13), new Edge(371,765,0,15),
            new Edge(424,761,0,10)),
        new(532,772,17,7,
            new Edge(473,737,0,6), new Edge(506,760,0,5), new Edge(533,775,0,7), new Edge(540,765,0,7)),
        new(665,776,16,2,
            new Edge(620,760,0,6), new Edge(644,771,0,3), new Edge(666,777,0,2), new Edge(686,766,0,1),
            new Edge(709,754,0,1)),
        new(838,777,22,4,
            new Edge(812,767,0,3), new Edge(838,778,0,4), new Edge(862,767,0,3)),
        new(975,774,9,4,
            new Edge(970,768,0,4), new Edge(976,776,0,4), new Edge(1013,765,0,7), new Edge(1053,759,0,8),
            new Edge(1112,756,0,4)),
        new(1217,775,14,11,
            new Edge(1134,754,0,6), new Edge(1179,762,0,10), new Edge(1216,777,0,11), new Edge(1227,765,0,11)),
        new(1300,777,11,19,
            new Edge(1237,764,0,12), new Edge(1272,766,0,15), new Edge(1300,779,0,19), new Edge(1301,762,0,19)),
        new(1352,779,10,25,
            new Edge(1301,762,0,19), new Edge(1322,764,0,22), new Edge(1353,779,0,25), new Edge(1380,772,0,28),
            new Edge(1407,761,0,31)),
        new(1404,777,9,31,
            new Edge(1407,761,0,31), new Edge(1410,778,0,32), new Edge(1442,766,0,35), new Edge(1499,746,0,33))
    };

    Texture sheet;
    (float time,float force) phase;

    static float LeafWind((float time,float force) phase,Patch patch)
    {
        float position=.06f+.88f*patch.x/1536f+(patch.y>512 ? .035f : 0f);
        float recovery=Mathf.Lerp(.245f,.15f,Mathf.InverseLerp(8f,22f,patch.angle));
        return HomeScenery.WindAt(phase,position,recovery);
    }

    public override Texture mainTexture => sheet;

    internal void Bind(Sprite artwork)
    {
        useLegacyMeshGeneration=false;
        sheet=artwork.texture;
        raycastTarget=false;
        SetAllDirty();
    }

    internal void SetWindPhase((float time,float force) value)
    {
        if(phase==value) return;
        phase=value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(!sheet) return;
        var rect=rectTransform.rect;
        Band(mesh,rect,upper,280,370,0,451,1536);
        Band(mesh,rect,lower,685,800,0,784,1536);
    }

    void Band(VertexHelper mesh,Rect rect,Patch[] patches,float top,float bottom,
              float left,float y,float width)
    {
        float scale=width/1536f;
        foreach(var patch in patches)
        {
            // First patch is the stationary moss. Rotate each cutout as one rigid piece.
            bool moss=patch.angle==0;
            float radians=moss ? 0f : LeafWind(phase,patch)*patch.angle*Mathf.Deg2Rad;
            float sn=Mathf.Sin(radians), cs=Mathf.Cos(radians);
            float px=left+patch.x*scale, py=y+patch.y-top-patch.lift;
            int start=mesh.currentVertCount;
            foreach(var edge in patch.edges)
            {
                int n=mesh.currentVertCount;
                float dx=(edge.u-patch.x)*scale;
                int rows=moss ? 3 : 2;
                for(int k=0;k<rows;k++)
                {
                    float v=moss ? (k==0 ? edge.v : k==1 ? bottom-16 : bottom) : (k==0 ? top : edge.v);
                    float dy=v-patch.y+patch.lift-edge.lift-(k==0 ? edge.overlap : 0);
                    Add(mesh,rect,px+cs*dx-sn*dy,py+sn*dx+cs*dy,edge.u,v);
                }
                if(n==start) continue;
                for(int j=n;j<n+rows-1;j++)
                {
                    mesh.AddTriangle(j-rows,j,j-rows+1);
                    mesh.AddTriangle(j-rows+1,j,j+1);
                }
            }
        }
    }

    void Add(VertexHelper mesh,Rect rect,float x,float y,float u,float v)
    {
        mesh.AddVert(new Vector3(rect.xMin+rect.width*x/1536f,rect.yMax-rect.height*y/1024f),
            color,new Vector2(u/1536f,1-v/1024f));
    }
}
