using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Decorative layers share the full-bleed background coordinates. The logo stays in the safe area.
internal sealed class HomeScenery : MonoBehaviour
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

    // Sample every clip from the same unscaled render clock.
    readonly List<(Animation player, AnimationState state, float rate, float offset)> tracks = new();
    readonly List<(RectTransform rect, float position, float degrees, float recovery)> foliage = new();
    RectTransform windSource, leftWing, rightWing;
    TitleWingMesh titleMesh, shadowMesh;
    TitleMeadow meadow;
    double windCycle;
    double started;

    void LateUpdate() => SamplePose(Time.unscaledTimeAsDouble-started);

    internal void SamplePose(double elapsed)
    {
        foreach(var track in tracks)
        {
            track.state.time=(float)((elapsed*track.rate+track.offset)%track.state.length);
            track.player.Sample();
        }

        titleMesh.SetPose(leftWing.localRotation,rightWing.localRotation);
        shadowMesh.SetPose(leftWing.localRotation,rightWing.localRotation);

        var phase=SampleWind(elapsed);
        meadow.SetWindPhase(phase);
        foreach(var member in foliage)
        {
            float strength=WindAt(phase,member.position,member.recovery);
            member.rect.localRotation=Quaternion.Euler(0,0,strength*member.degrees);
        }
    }

    // Independent patterns keep a given duration from always having the same force or pause.
    // Durations scale with the authored breeze clip. Gaps are in seconds.
    static readonly float[] durations={1f,.72f,1.19f,.83f,.67f,1.08f,.91f,1.24f};
    static readonly float[] forces={1f,.48f,.93f,.68f,.41f,1.04f,.76f};
    static readonly float[] gaps={.72f,1.85f,.34f,1.16f,2.25f};

    readonly double[] onsets=new double[durations.Length*gaps.Length];
    readonly float[] spans=new float[durations.Length*gaps.Length];

    void PrepareWind(float length)
    {
        windCycle=0;
        for(int i=0;i<onsets.Length;i++)
        {
            onsets[i]=windCycle;
            spans[i]=length*durations[i%durations.Length];
            windCycle+=spans[i]+gaps[i%gaps.Length];
        }
    }

    (float time,float force) SampleWind(double elapsed)
    {
        // Seek directly for preview scrubbing without depending on the previous frame.
        long block=(long)(elapsed/windCycle);
        double t=elapsed%windCycle;
        int i=System.Array.BinarySearch(onsets,t);
        if(i<0) i=~i-1;
        if(i<0 || t-onsets[i]>=spans[i]) return (1f,0f);
        long gust=block*onsets.Length+i;
        // Occasional gentler gusts from the right. Sign controls travel and tilt together.
        long slot=gust%11;
        float direction=slot==2 || slot==8 ? -.72f : 1f;
        return ((float)((t-onsets[i])/spans[i]),direction*forces[gust%forces.Length]);
    }

    // The trailing edge follows the leading edge at the same speed.
    // Hold long enough for the far side to reach full deflection before release.
    static readonly AnimationCurve pressure = new AnimationCurve(
        new Keyframe(0,0), new Keyframe(.12f,1), new Keyframe(.21f,.77f),
        new Keyframe(.29f,.955f), new Keyframe(.38f,.79f), new Keyframe(.45f,.89f));

    // Match the final pressure key, then overshoot once and ease back to rest.
    static readonly AnimationCurve release = new AnimationCurve(
        new Keyframe(0,.89f), new Keyframe(.68f,-.115f), new Keyframe(1,0));

    internal static float WindAt((float time,float force) phase,float position,float recovery)
    {
        float distance=phase.force<0f ? 1f-position : position;
        float age=phase.time-.28f*distance;
        if(age<=0f) return 0f;
        if(age<.45f) return phase.force*pressure.Evaluate(age);
        return phase.force*release.Evaluate(Mathf.Clamp01((age-.45f)/recovery));
    }

    void Loop(Component image,AnimationClip clip,float rate=1f,float offset=0f)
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
        state.speed=0;
        tracks.Add((animation,state,rate,offset));
    }

    public static void Build(FlowPanel page,RectTransform background)
    {
        background.gameObject.AddComponent<HomeScenery>().Compose(page,background);
    }

    void Compose(FlowPanel page,RectTransform background)
    {
        var skin=Skin;
        started=Time.unscaledTimeAsDouble;
        Layer(background,"Forest shade",skin.EdgeLight,0,0,1,1,new Color32(24,9,40,38));
        Layer(background,"Road sunlight",skin.Halo,.07f,.68f,.86f,.43f,new Color32(255,145,126,12));
        var moon=Layer(background,"Moonlight",skin.Halo,.626f,-.059f,.41f,.23f,new Color32(255,195,170,64));
        Loop(moon,skin.MoonPulse);
        Loop(Layer(background,"Far clouds",skin.Cloud,0,.125f,.60f,.092f,new Color32(233,194,239,44)),
            skin.CloudDrift);
        Loop(Layer(background,"Valley mist",skin.Cloud,0,.31f,.60f,.094f,new Color32(242,184,221,40)),
            skin.CloudDrift);

        // Keep movement on the cottage side, clear of the menu text.
        Loop(Layer(background,"Window light",skin.Halo,.731f,.504f,.253f,.173f,
            new Color32(255,175,63,104)),skin.HearthLight);
        Loop(Layer(background,"Lantern light",skin.Halo,.71f,.555f,.116f,.079f,
            new Color32(255,204,85,122)),skin.HearthLight);
        // Low, shallow flights along the ridge and down the open side of the field.
        FieldFirefly(background,skin,0.005f,0.427f,0.115f,1.6f,0.88f);
        FieldFirefly(background,skin,0.115f,0.412f,0.09f,10.7f,0.74f);
        FieldFirefly(background,skin,0.17f,0.43f,0.13f,5.2f,1.12f);
        FieldFirefly(background,skin,0.25f,0.416f,0.1f,13f,0.94f);
        FieldFirefly(background,skin,0.34f,0.425f,0.128f,2.1f,1.05f);
        FieldFirefly(background,skin,0.422f,0.41f,0.092f,7.4f,0.84f);
        FieldFirefly(background,skin,0.485f,0.43f,0.11f,4.9f,0.92f);
        FieldFirefly(background,skin,0.555f,0.419f,0.088f,11.4f,1.16f);
        FieldFirefly(background,skin,0.62f,0.433f,0.126f,0.7f,0.79f);
        FieldFirefly(background,skin,0.695f,0.46f,0.104f,5.7f,1.08f);
        FieldFirefly(background,skin,0.677f,0.495f,0.115f,12.1f,0.97f);
        FieldFirefly(background,skin,0.604f,0.476f,0.112f,4.1f,0.85f);
        FieldFirefly(background,skin,0.704f,0.524f,0.092f,1.9f,1.09f);
        FieldFirefly(background,skin,0.516f,0.529f,0.105f,10.9f,0.91f);
        Firefly(background,skin,.60f,.42f);
        Firefly(background,skin,.72f,.68f);

        // Keep both cut edges offscreen even at peak reverse wind, retaining the tip at x=.374.
        Branch(background,-.066f,-.012f,.44f,false);
        Branch(background,1.035f,-.008f,.365f,true);
        Flowers(background,.713f,.677f,.098f,false);
        Flowers(background,.913f,.745f,.124f,true);
        Flowers(background,.698f,.832f,.114f,false);
        Flowers(background,.909f,.93f,.14f,true);

        var shadow=Layer(page.root,"Title cast shadow",skin.Title,.053f,.105f,.90f,.35f,new Color32(0,23,44,78));
        shadow.preserveAspect=true;
        var logo=Layer(page.root,"Title",skin.Title,.05f,.102f,.90f,.35f,Color.white);
        logo.preserveAspect=true;
        shadowMesh=shadow.gameObject.AddComponent<TitleWingMesh>();
        shadowMesh.FadeAtGrass=true;
        titleMesh=logo.gameObject.AddComponent<TitleWingMesh>();
        // Stencil follows the title alpha including letter cutouts and the spirit wings.
        logo.gameObject.AddComponent<Mask>().showMaskGraphic=true;
        var shine=Layer(logo.transform,"Gold glint",skin.Lustre,-.35f,0,.31f,1,new Color32(255,255,240,255));
        Loop(shine,skin.TitleShine);

        // Match the visible sprite inside the letterboxed logo on tall and wide screens.
        var facets=FlowPanel.Rect(logo.transform,"Diamond facets",0,0,1,1);
        var fit=facets.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio=skin.Title.rect.width/skin.Title.rect.height;
        fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        var pulse=Layer(facets,"Diamond glow",skin.Halo,.565f,.039f,.088f,.132f,
            new Color32(255,225,152,182));
        Loop(pulse,skin.MoonPulse);
        var glint=Layer(facets,"Diamond sparkle",skin.Star,.584f,.0675f,.05f,.075f,
            new Color32(255,255,246,255));
        Loop(glint,skin.StarGlint);
        // Sibling of the masked artwork so the star points can extend beyond the letters.
        var frame=FlowPanel.Rect(page.root,"Title lights",.05f,.102f,.90f,.35f);
        var stars=FlowPanel.Rect(frame,"Title stars",0,0,1,1);
        var starFit=stars.gameObject.AddComponent<AspectRatioFitter>();
        starFit.aspectRatio=fit.aspectRatio;
        starFit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        windSource=FlowPanel.Rect(stars,"Meadow wind",0,0,0,0);
        PrepareWind(skin.GrassBreeze.length);
        Loop(windSource,skin.GrassBreeze);
        meadow=FlowPanel.Rect(stars,"Meadow",0,0,1,1).gameObject.AddComponent<TitleMeadow>();
        meadow.Bind(skin.TitleMeadow);
        Sparkle(stars,"Twinkle 0",.118f,.265f,.081f);
        Sparkle(stars,"Twinkle 1",.855f,.279f,.066f);
        Sparkle(stars,"Twinkle 2",.374f,.649f,.064f);
        Sparkle(stars,"Twinkle 3",.8f,.81f,.072f);
        Spirit(page,stars,skin);
        SamplePose(0);
    }

    void FieldFirefly(Transform background,OzTheme skin,float x,float y,float width,float offset,float rate)
    {
        var path=FlowPanel.Rect(background,"Field flight",x,y,width,width*.49f);
        var mote=FlowPanel.Rect(path,"Field firefly",0,0,.14f,.072f);
        Layer(mote,"Warm halo",skin.Halo,-.65f,-1.75f,2.3f,4.5f,new Color32(255,213,48,200));
        Layer(mote,"Glow",skin.Halo,-.02f,-.52f,1.04f,2.04f,new Color32(255,245,95,255));
        Layer(mote,"Spark",skin.Halo,.22f,-.05f,.56f,1.1f,new Color32(255,255,214,255));
        Loop(mote,skin.FireflyDrift,rate,offset);
    }

    void Firefly(Transform background,OzTheme skin,float x,float y)
    {
        var area=FlowPanel.Rect(background,"Firefly path",x,y,.22f,.20f);
        var mote=Layer(area,"Firefly",skin.Halo,0,0,.14f,.072f,new Color32(255,227,98,130));
        Layer(mote.transform,"Light",skin.Halo,.29f,.29f,.42f,.42f,new Color32(255,248,163,248));
        Loop(mote,skin.FireflyDrift);
    }

    // Use the original face artwork for the moving eyes and inverted smile arcs.
    // All coordinates are relative to the 1536 x 1024 title, including letterboxing.
    static RectTransform FaceRect(Transform parent,string name,float x,float y,float w,float h)
        => FlowPanel.Rect(parent,name,x/1536f,y/1024f,w/1536f,h/1024f);

    static RectTransform ExpressionLayer(Transform parent,string name)
    {
        var rect=FlowPanel.Rect(parent,name,0,0,1,1);
        rect.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
        return rect;
    }

    static void Detail(RectTransform rect,Sprite source,Rect pixels,bool invert=false)
    {
        var art=rect.gameObject.AddComponent<RawImage>();
        art.raycastTarget=false;
        art.texture=source.texture;
        art.uvRect=new Rect(pixels.x/1536f,1-pixels.yMax/1024f,pixels.width/1536f,pixels.height/1024f);
        if(invert)rect.localScale=new Vector3(1,-1,1);
    }

    void Spirit(FlowPanel page,Transform title,OzTheme skin)
    {
        var face=FlowPanel.Rect(title,"Spirit expressions",0,0,1,1);
        Color mint=new Color32(222,233,209,255);
        foreach(int x in new[]{740,804})
            Layer(face,"Cheek",null,x/1536f,193/1024f,31/1536f,39/1024f,mint);

        var gaze=FlowPanel.Rect(face,"Gaze",0,0,1,1);
        foreach(int x in new[]{742,806})
        {
            var eye=FaceRect(gaze,x==742?"Left":"Right",x,194,27,37);
            Detail(eye,skin.Title,new Rect(x,194,27,37));
            var lid=FaceRect(gaze,x==742?"Left lid":"Right lid",x-1,193,29,28);
            Layer(lid,"Lid",null,0,0,1,0,mint);
        }

        var pout=ExpressionLayer(face,"Pout");
        Layer(pout,"Chin",null,770/1536f,219/1024f,36/1536f,25/1024f,mint);
        var mouth=FaceRect(pout,"Mouth area",777,219,22,29);
        var lips=Layer(mouth,"Mouth",skin.Knob,0,0,1,1,new Color32(48,18,28,255));
        Layer(lips.transform,"Tongue",skin.Knob,.21f,.58f,.58f,.31f,new Color32(255,151,147,255));

        var joy=ExpressionLayer(face,"Joy");
        foreach(int x in new[]{740,804})
        {
            Layer(joy,"Cheek",null,x/1536f,193/1024f,31/1536f,39/1024f,mint);
            Detail(FaceRect(joy,"Smile",x,207,31,19),skin.Title,new Rect(771,223,34,19),true);
        }
        var blush=ExpressionLayer(face,"Blush");
        foreach(int x in new[]{730,817})
            Layer(blush,"Rose",skin.Knob,x/1536f,226/1024f,24/1536f,10/1024f,new Color32(255,131,128,205));

        var dream=ExpressionLayer(face,"Dream");
        for(int i=0;i<2;i++)
        {
            var z=page.Label("Z",0,0,1,.075f,FlowPanel.Cream);
            var box=FaceRect(dream,"Sleep",i==0?625:574,i==0?97:49,i==0?47:59,i==0?55:70);
            z.transform.SetParent(box,false);
            z.rectTransform.anchorMin=Vector2.zero;
            z.rectTransform.anchorMax=Vector2.one;
            z.fontStyle=FontStyle.Bold;
            z.gameObject.AddComponent<Outline>().effectColor=new Color32(13,62,57,255);
        }
        leftWing=Wing(face,skin,true);
        rightWing=Wing(face,skin,false);
        Loop(face,skin.SpiritExpressions);
    }

    RectTransform Wing(Transform face,OzTheme skin,bool left)
    {
        var wing=FlowPanel.Rect(face,left?"Left wing":"Right wing",0,0,1,1);
        wing.pivot=TitleWingMesh.Pivot(left);
        Loop(Layer(wing,"Wing light",skin.Halo,(left?650:842)/1536f,143/1024f,86/1536f,92/1024f,
            new Color32(205,255,237,160)),skin.WingLight);
        return wing;
    }

    void Sparkle(Transform parent,string name,float x,float y,float size)
    {
        var star=Layer(parent,name,Skin.Star,x-size/2,y-size*.75f,size,size*1.5f,Color.white);
        star.preserveAspect=true;
        Layer(star.transform,"Bloom",Skin.Halo,-.4f,-.4f,1.8f,1.8f,new Color32(255,237,152,110));
        Loop(star,Skin.StarGlint);
    }

    void Branch(Transform parent,float x,float y,float w,bool mirror)
    {
        var branch=Layer(parent,"Leaves",Skin.OrchardBranch,x,y,w,w*.265f,Color.white);
        var r=branch.rectTransform;
        r.pivot=new Vector2(0,.8f);
        if(mirror)r.localScale=new Vector3(-1,1,1);
        // Hanging branches rotate opposite to upright stems in the same wind.
        foliage.Add((r,mirror ? .84f : .05f,1.35f,.23f));
    }

    void Flowers(Transform parent,float x,float ground,float width,bool mirror)
    {
        float height=width*.54f;
        var flower=Layer(parent,"Path flowers",Skin.PathDaisies,x-width/2,ground-height,width,height,Color.white);
        flower.rectTransform.pivot=new Vector2(.5f,0);
        if(mirror)flower.rectTransform.localScale=new Vector3(-1,1,1);
        foliage.Add((flower.rectTransform,x+.20f*(ground-.67f),-2.1f,.17f+width*.3f));
    }
}
