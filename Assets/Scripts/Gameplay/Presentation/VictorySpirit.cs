using UnityEngine;
using UnityEngine.UI;

public sealed class VictorySpirit : MonoBehaviour
{
    [Range(0,15)] public float pose;
    public float lift, slide;

    static readonly (string clip, Color32 tint)[] dances =
    {
        ("WinWag", new Color32(255,151,185,255)),
        ("WinFlutter", new Color32(110,233,255,255)),
        ("WinHop", new Color32(255,217,102,255))
    };
    static int previous=-1;
    Image body;
    Sprite[] frames;

    internal static void Celebrate(FlowPanel panel)
    {
        var skin=OzTheme.Current;
        // Draw once per settlement, skipping the last dance in this session.
        int pick=Random.Range(0,previous<0 ? dances.Length : dances.Length-1);
        if(previous>=0 && pick>=previous) pick++;
        previous=pick;
        var (dance,tint)=dances[pick];

        var halo=panel.Box(.06f,.275f,.88f,.39f,new Color32(tint.r,tint.g,tint.b,96));
        halo.sprite=skin.Halo;
        halo.preserveAspect=true;
        var image=panel.Box(.26f,.34f,.48f,.28f,tint);
        image.name=dance;
        image.preserveAspect=true;
        image.gameObject.AddComponent<VictorySpirit>().Play(image,SpiritAnimator.GetFrames(),dance);

        void Star(float x,float y,float size)
        {
            FlowPanel.Icon(panel.root,skin.Star,x-size/2,y-size/2,size,size,FlowPanel.Gold);
        }
        Star(.14f,.405f,.046f);
        Star(.267f,.317f,.075f);
        Star(.749f,.326f,.045f);
        Star(.87f,.403f,.069f);
        Star(.24f,.563f,.038f);
        Star(.76f,.59f,.054f);
    }

    void Play(Image image, Sprite[] sprites, string dance)
    {
        body=image;
        frames=sprites;
        var clip=Resources.Load<AnimationClip>("Art/Victory/"+dance);
        var player=gameObject.AddComponent<Animation>();
        player.cullingType=AnimationCullingType.AlwaysAnimate;
        player.AddClip(clip,dance);
        player.Play(dance);
        player.Sample();
        LateUpdate();
    }

    void LateUpdate()
    {
        body.sprite=frames[Mathf.RoundToInt(pose)];
        var rect=body.rectTransform;
        // Stepped clip keys use a 32-unit grid. Snap the translation to canvas pixels.
        float unit=Mathf.Min(rect.rect.width,rect.rect.height)/32f;
        rect.anchoredPosition=new Vector2(Mathf.Round(slide*unit),Mathf.Round(lift*unit));
    }
}
