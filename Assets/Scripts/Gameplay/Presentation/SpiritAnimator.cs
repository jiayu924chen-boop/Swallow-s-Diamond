using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.UI;

// The motion component owns cell-to-cell travel. Only the body and its wing masks change pose.
public sealed class SpiritAnimator : MonoBehaviour
{
    private static Sprite[] frames;
    private Image[] layers;
    private RectTransform body;
    private float phase, flightUntil, reactionUntil;
    private bool selected, home, returning, initialized, tired, crossing, bumped;
    private int trailLength, frame=-1;
    private float facing=1;

    internal static Sprite[] GetFrames()
    {
        if(frames==null || !frames[0])
        {
            var texture=Resources.Load<Texture2D>("Art/Sprites/Gameplay/SpiritFrames");
            frames=new Sprite[16];
            for(int i=0;i<frames.Length;i++)
            {
                // Small gutters keep adjacent wings out of the crop.
                int left=SpiritPoses.Left(i), top=SpiritPoses.Top(i);
                var rect=new Rect(left,texture.height-top-302,302,302);
                frames[i]=Sprite.Create(texture,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                frames[i].name="Spirit";
            }
        }
        return frames;
    }

    internal void Bind(Image image,int id)
    {
        GetFrames();
        body=image.rectTransform;
        layers=image.GetComponentsInChildren<Image>(true);
        phase=id*.73f;
    }

    internal void Sync(Carpet piece,bool held,bool docked,bool moved,float duration)
    {
        float now=Time.unscaledTime;
        if(moved)
        {
            returning=piece.history.Count<trailLength;
            crossing=!returning && piece.history.Count>0 && piece.history[piece.history.Count-1].cost==0;
            flightUntil=now+Mathf.Max(.22f,duration);
            facing=piece.lastDirectionCol<0?-1:1;
            reactionUntil=0;
        }
        else if(held && !selected && !docked)
        {
            bumped=false;
            reactionUntil=now+.13f;
        }
        selected=held;
        home=docked;
        tired=piece.length<=0 && !docked;
        trailLength=piece.history.Count;
        initialized=true;
        Update();
    }

    internal void Bump()
    {
        if(home) return;
        reactionUntil=Time.unscaledTime+.23f;
        flightUntil=0;
        bumped=true;
    }

    private void Update()
    {
        if(!initialized) return;
        float now=Time.unscaledTime;
        bool flying=now<flightUntil;
        int next;
        if(flying) next=SpiritPoses.Flight(now,returning);
        else if(home) next=SpiritPoses.Rest;
        else if(now<reactionUntil) next=bumped?14:12;
        else if(tired) next=14;
        else if(selected) next=SpiritPoses.Ready(now);
        else next=SpiritPoses.Idle(now+phase);

        if(next!=frame)
        {
            frame=next;
            foreach(var layer in layers) layer.sprite=frames[next];
        }
        // Fold the wings during approach. Once seated, only the flower animates.
        float settle=home?Mathf.SmoothStep(0,1,Mathf.Clamp01(1-(flightUntil-now)/.22f)):0;
        float scale=1-.24f*settle;
        body.localScale=new Vector3((flying?facing:1)*scale,scale,1);
        float lift=SpiritPoses.Lift(now+phase,flying,home,selected);
        lift=Mathf.Lerp(lift,-.095f,settle);
        if(flying && crossing && !home)
            lift+=.085f*Mathf.Sin(Mathf.Clamp01((flightUntil-now)/.22f)*Mathf.PI);
        body.anchoredPosition=Vector2.up*(body.rect.height*lift);
    }
}

// Frame indices follow the four rows of the artist sheet.
internal static class SpiritPoses
{
    public static int Left(int i) => 11+313*(i%4);
    public static int Top(int i) => (i/4)*313;
    static readonly int[] idle={0,1,1,0,3,0,1,2,1,0,0,3,0,1,0,0};
    static readonly int[] flight={4,5,6,7,6,5};
    static readonly int[] ready={1,0,12,0,1,3};
    public const int Rest=15;
    public static int Idle(float time) => idle[(int)(time*6)%idle.Length];
    public static int Ready(float time) => ready[(int)(time*9)%ready.Length];
    public static int Flight(float time,bool reverse) =>
        reverse?((int)(time*12)%2==0?13:12):flight[(int)(time*16)%flight.Length];
    public static float Lift(float time,bool flying,bool home,bool held)
    {
        if(flying) return .055f;
        if(home) return 0;
        return (held?.045f:0)+.023f*(float)System.Math.Sin(time*(held?8:3));
    }
}
