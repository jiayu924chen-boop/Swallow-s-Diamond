using UnityEngine;
using UnityEngine.UI;

// Decorative layers share the full-bleed background coordinates. The logo stays in the safe area.
internal static class HomeScenery
{
    static OzTheme Skin => OzTheme.Current;

    static Image Layer(Transform parent, string name, Sprite sprite, float x, float y,
        float width, float height, Color tint)
    {
        var image=FlowPanel.Rect(parent,name,x,y,width,height).gameObject.AddComponent<Image>();
        image.raycastTarget=false;
        image.sprite=sprite;
        image.color=tint;
        return image;
    }

    static void Loop(Image image,AnimationClip clip,float phase=0,float speed=1)
    {
        image.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
        var animation=image.gameObject.AddComponent<Animation>();
        animation.cullingType=AnimationCullingType.AlwaysAnimate;
        animation.playAutomatically=false;
        animation.AddClip(clip,clip.name);
        animation.clip=clip;
        animation.Play(clip.name);
        var state=animation[clip.name];
        state.wrapMode=WrapMode.Loop;
        state.speed=speed;
        state.normalizedTime=phase;
        animation.Sample();
    }

    public static void Build(FlowPanel page,RectTransform background)
    {
        var skin=Skin;
        Layer(background,"Forest shade",skin.EdgeLight,0,0,1,1,new Color32(24,9,40,38));
        Layer(background,"Road sunlight",skin.Halo,.07f,.68f,.86f,.43f,new Color32(255,145,126,12));
        var moon=Layer(background,"Moonlight",skin.Halo,.626f,-.059f,.41f,.23f,new Color32(255,195,170,64));
        Loop(moon,skin.MoonPulse);
        Loop(Layer(background,"Far clouds",skin.Cloud,0,.125f,.60f,.092f,new Color32(233,194,239,44)),
            skin.CloudDrift,.06f,.77f);
        Loop(Layer(background,"Valley mist",skin.Cloud,0,.31f,.60f,.094f,new Color32(242,184,221,40)),
            skin.CloudDrift,.48f,1.13f);

        var random=new System.Random();
        Vector2[] stars={new Vector2(.215f,.115f),new Vector2(.336f,.049f),new Vector2(.395f,.097f),
            new Vector2(.501f,.075f),new Vector2(.595f,.017f),new Vector2(.643f,.105f),
            new Vector2(.734f,.046f),new Vector2(.865f,.145f),new Vector2(.29f,.159f),
            new Vector2(.558f,.133f),new Vector2(.705f,.164f)};
        for(int i=0;i<stars.Length;i++)
        {
            float size=i%3==0?.064f:.041f;
            var star=Layer(background,"Twinkle "+i,skin.Star,stars[i].x-size/2,
                stars[i].y-size*.28125f,size,size*.5625f,new Color32(255,226,198,110));
            star.preserveAspect=true;
            var glow=Layer(star.transform,"Bloom",skin.Halo,-.54f,-.54f,2.08f,2.08f,new Color32(255,214,159,45));
            glow.transform.SetAsFirstSibling();
            Loop(star,skin.StarGlint,(float)random.NextDouble(),.59f+(float)random.NextDouble()*.82f);
        }
        Branch(background,-.075f,-.035f,.392f,false,.2f,.91f);
        Branch(background,1.05f,-.038f,.235f,true,.66f,1.16f);

        var shadow=Layer(page.root,"Title cast shadow",skin.Title,.039f,.165f,.932f,.246f,new Color32(0,23,44,123));
        shadow.preserveAspect=true;
        var logo=Layer(page.root,"Title",skin.Title,.034f,.154f,.932f,.246f,Color.white);
        logo.preserveAspect=true;
        // Stencil follows the title alpha including letter cutouts and the swallow wings.
        logo.gameObject.AddComponent<Mask>().showMaskGraphic=true;
        var shine=Layer(logo.transform,"Gold glint",skin.Lustre,-.35f,0,.31f,1,new Color32(255,255,219,194));
        Loop(shine,skin.TitleShine);

        // Match the visible sprite inside the letterboxed logo on tall and wide screens.
        var facets=FlowPanel.Rect(logo.transform,"Diamond facets",0,0,1,1);
        var fit=facets.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio=skin.Title.rect.width/skin.Title.rect.height;
        fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        var pulse=Layer(facets,"Diamond glow",skin.Halo,.529f,.406f,.176f,.54f,
            new Color32(99,255,216,202));
        Loop(pulse,skin.MoonPulse,0,2f);
        var glint=Layer(facets,"Diamond sparkle",skin.Star,.554f,.495f,.09f,.276f,
            new Color32(245,255,230,255));
        Loop(glint,skin.StarGlint,.82f,1.1f);
    }

    static void Branch(Transform parent,float x,float y,float w,bool mirror,float phase,float speed)
    {
        var branch=Layer(parent,"Leaves",Skin.Bough,x,y,w,w*.338f,new Color32(90,66,125,160));
        var r=branch.rectTransform;
        r.pivot=Vector2.up;
        if(mirror)r.localScale=new Vector3(-1,1,1);
        Loop(branch,Skin.LeafSway,phase,speed);
    }
}
