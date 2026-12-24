using UnityEngine;
using UnityEngine.UI;
using System;

// Coordinates expressed in fractions of the safe area, from the top left.
internal sealed partial class FlowPanel
{
    public readonly RectTransform root;
    readonly Font font;
    internal static Font JourneyFont => Skin.font;
    public Action Back;
    public bool GoBack()
    {
        if(Back==null)return false;
        Back();
        return true;
    }
    public static readonly Color32 Cream = new Color32(255,249,226,255);
    public static readonly Color32 Sun = new Color32(255,111,22,255);
    public static readonly Color32 Soot = new Color32(9,13,15,255);

    public Button PosterAction(string text,Action run,float top,bool primary=false)
    {
        var button=Key(text,run,top,.17f,.66f,.078f);
        button.image.sprite=null;
        button.image.color=primary?Sun:Soot;
        var label=button.GetComponentInChildren<Text>();
        label.color=primary?Soot:Cream;
        label.rectTransform.anchorMin=Vector2.zero;
        label.rectTransform.anchorMax=Vector2.one;
        return button;
    }

    public static Color Ink = new Color32(36,48,46,255);
    public static Color Gold = new Color32(255,217,144,255);
    public FlowPanel(Transform parent, Font face, int order=100)
    {
        font=Skin.font ? Skin.font : face;
        var go=new GameObject("Journey",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
        go.transform.SetParent(parent,false);
        var canvas=go.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting=true;
        canvas.sortingOrder=order;
        root=Rect(go.transform,"Safe",0,0,1,1);
        Fit();
    }
    public void Fit()
    {
        var s=Screen.safeArea;
        if(Screen.width<=0 || Screen.height<=0 || s.width<=0 || s.height<=0)return;
        var min=new Vector2(s.xMin/Screen.width,s.yMin/Screen.height);
        var max=new Vector2(s.xMax/Screen.width,s.yMax/Screen.height);
        if(root.anchorMin!=min)root.anchorMin=min;
        if(root.anchorMax!=max)root.anchorMax=max;
    }
    public void Clear()
    {
        focused=null;
        hasRows=false;
        vibrationTaps=0;
        Back=null;
        for(int i=root.childCount-1;i>=0;i--)
        {
            var g=root.GetChild(i).gameObject;
            g.SetActive(false);
            UnityEngine.Object.Destroy(g);
        }
    }
    public static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin=new Vector2(x,1-y-h); r.anchorMax=new Vector2(x+w,1-y);
        r.offsetMin=r.offsetMax=Vector2.zero;
        return r;
    }
    static OzTheme Skin => OzTheme.Current;

    public static void Slice(Image image, Sprite sprite, float scale=1)
    {
        image.sprite=sprite;
        image.type=Image.Type.Sliced;
        image.preserveAspect=false;
        image.pixelsPerUnitMultiplier=1f/(Skin.pixelScale*scale*Mathf.Clamp(Screen.width/540f,.55f,2.5f));
        image.color=Color.white;
    }

    public Image Frame(Sprite sprite,float x,float y,float w,float h,float scale=1)
    {
        var image=Box(x,y,w,h,Color.white);
        Slice(image,sprite,scale);
        return image;
    }

    public static Image Icon(Transform parent,Sprite sprite,float x,float y,float w,float h,Color tint)
    {
        var img=Rect(parent,sprite.name,x,y,w,h).gameObject.AddComponent<Image>();
        img.raycastTarget=false;
        img.sprite=sprite;
        img.preserveAspect=true;
        img.color=tint;
        return img;
    }
    public void Logo(float top)
    {
        var logo=Box(.05f,top,.90f,.35f,Color.white);
        logo.sprite=Skin.Title;
        logo.preserveAspect=true;
    }

    public Image Box(float x,float y,float w,float h,Color color,string art=null)
    {
        var a=Rect(target?target:root,art??"Panel",x,y,w,h).gameObject.AddComponent<Image>();
        a.color=color; a.raycastTarget=false;
        if(art!=null) { a.sprite=Resources.Load<Sprite>("Art/Sprites/"+art); a.preserveAspect=true; if(!a.sprite)
            {
                var texture=Resources.Load<Texture2D>("Art/Sprites/"+art);
                if(texture)
                {
                    var raw=Rect(a.transform,"Artwork",0,0,1,1).gameObject.AddComponent<RawImage>();
                    raw.texture=texture; raw.color=color; raw.raycastTarget=false;
                    var fit=raw.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
                    fit.aspectRatio=(float)texture.width/texture.height;
                }
                a.enabled=false;
            } }
        return a;
    }
    public Text Label(string value,float x,float y,float w,float h,Color? color=null)
    {
        var t=Rect(target?target:root,value,x,y,w,h).gameObject.AddComponent<Text>();
        t.font=font; t.text=JourneyText.T(value); t.color=color??Color.white; t.alignment=TextAnchor.MiddleCenter;
        t.horizontalOverflow=HorizontalWrapMode.Wrap;
        t.resizeTextForBestFit=true; t.resizeTextMinSize=8;
        t.resizeTextMaxSize=Mathf.Max(18,Mathf.RoundToInt(Mathf.Min(Screen.width*.046f,Screen.height*h*.62f)));
        t.raycastTarget=false;
        return t;
    }
    public Button Key(string text,Action run,float y,float x=.17f,float w=.66f,float h=.065f,bool primary=false,bool captionBelow=false,bool ornaments=true)
    {
        var a=Frame(primary?Skin.Jade:Skin.Ivory,x,y,w,h,w<.32f?.44f:.57f);
        a.name="Action."+text;
        a.raycastTarget=true;
        var b=a.gameObject.AddComponent<Button>(); b.targetGraphic=a;
        var navigation=b.navigation; navigation.mode=Navigation.Mode.None; b.navigation=navigation;
        var colors=b.colors; colors.disabledColor=new Color(.66f,.62f,.58f,.82f); colors.pressedColor=new Color(.79f,.72f,.61f);colors.fadeDuration=.08f;
        b.colors=colors;
        b.onClick.AddListener(()=>{if(!CarpetLevelFlow.IsTransitioning && b && b.isActiveAndEnabled && b.interactable) { AudioManager.PlaySfx(AudioSfx.UI); run(); }});
        if(!string.IsNullOrEmpty(text))
        {
            var t=Label(text,0,0,1,h,primary?Paper:Ink);
            t.transform.SetParent(a.transform,false);
            var r=t.rectTransform;
            r.anchorMin=new Vector2(.078f,captionBelow?.24f:.35f);
            r.anchorMax=new Vector2(.922f,captionBelow?.55f:.835f);
            r.offsetMin=r.offsetMax=Vector2.zero;
            t.fontStyle=FontStyle.Bold;
            if(ornaments && primary && w>.60f)
            {
                Icon(a.transform,Skin.Star,.036f,.27f,.052f,.34f,Gold);
                Icon(a.transform,Skin.Star,.912f,.27f,.052f,.34f,Gold);
                r.anchorMin=new Vector2(.106f,r.anchorMin.y);
                r.anchorMax=new Vector2(.894f,r.anchorMax.y);
            }
            if(primary)
            {
                var shadow=t.gameObject.AddComponent<Shadow>();
                shadow.effectColor=new Color32(8,46,49,245);
                shadow.effectDistance=new Vector2(0,-Mathf.Max(1,Screen.width/240));
            }
        }
        return b;
    }
    public void Shade(float alpha=.72f, Action close=null)
    {
        var a=Box(-1,-1,3,3,new Color(.012f,.075f,.115f,alpha));
        a.raycastTarget=true;
        Back=close;
        if(close!=null) a.gameObject.AddComponent<Button>().onClick.AddListener(()=>{ AudioManager.PlaySfx(AudioSfx.UI); close(); });
    }
    public static bool GardenEnabled => true;
    int vibrationTaps;
    float lastVibrationTap;

    void GmLevels(Action back,Action<int> jump)
    {
        Clear();
        Shade(.86f,back);
        DuskFace(Box(.076f,.15f,.848f,.70f,Color.white),"Modal",1350f);
        DuskText("GM",.15f,.19f,.7f,.065f,28,TextAnchor.MiddleCenter,true);
        DuskText("选择关卡",.15f,.255f,.7f,.05f);
        for(int i=0;i<Journey.Last;i++)
        {
            int level=i+1;
            DuskKey(level.ToString(),()=>jump(level),.33f+i/4*.095f,
                .14f+i%4*.185f,.165f,.077f).name="GM.Level."+level;
        }
        DuskKey("返回",back,.73f,.14f,.72f,.075f);
    }

    public void Options(Action refresh,float top,float x=.17f,float width=.66f,float gap=.079f,bool poster=false,bool dusk=false,Action<int> jump=null,bool pointerOnly=false)
    {
        string[] names={"音乐","音效","震动"}, keys={"sound","sfx","vibration"};
        for(int i=0;i<3;i++)
        {
            string key="carpet-setting-"+keys[i];
            bool on=PlayerPrefs.GetInt(key,1)!=0;
            float y=top+i*gap;
            Image indicator=null;
            void Toggle()
            {
                bool ok=JourneyText.Preference(key,on?0:1);
                AudioManager.ApplySavedSetting();
                // Keep the focused row and scroll position when changing a switch.
                float now=Time.unscaledTime;
                int taps=key=="carpet-setting-vibration" && jump!=null
                    ? (now-lastVibrationTap<=1f?vibrationTaps+1:1) : 0;
                if(taps==6) GmLevels(refresh,jump);
                else
                {
                    if(indicator)
                    {
                        on=PlayerPrefs.GetInt(key,1)!=0;
                        indicator.sprite=DuskSprite(on?"On":"Off");
                    }
                    else refresh();
                    vibrationTaps=taps;
                    lastVibrationTap=now;
                }
                if(!ok)Note("设置保存失败");
            }
            if(dusk)
            {
                indicator=DuskOption(names[i],keys[i],on,Toggle,y,gap,x,width);
                if(pointerOnly)indicator.GetComponentInParent<DuskFocus>().UsePointerOnly();
                continue;
            }
            var option=Key("",Toggle,y,x,width,gap*.86f);
            option.name="Option."+keys[i];
            if(poster)
            {
                option.image.sprite=null;
                option.image.color=new Color32(10,30,37,244);
                var left=Label(names[i],x+width*.04f,y,width*.42f,gap*.86f,Cream);
                left.alignment=TextAnchor.MiddleRight;
                var right=Label(on?"开":"关",x+width*.55f,y,width*.4f,gap*.86f,on?Sun:Cream);
                right.alignment=TextAnchor.MiddleLeft;
                left.fontStyle=right.fontStyle=FontStyle.Bold;
                Box(x+width*.495f,y+gap*.29f,width*.01f,gap*.28f,Sun);
                continue;
            }
            StyleMenuRow(option,names[i],false);
            var title=option.GetComponentInChildren<Text>();
            title.rectTransform.anchorMax=new Vector2(.57f,.96f);
            title.alignment=TextAnchor.MiddleRight;
            var state=Label(on?"开":"关",.63f,.04f,.22f,.92f,on?Emerald:Ruby);
            state.transform.SetParent(option.transform,false);
            state.alignment=TextAnchor.MiddleLeft;
            state.fontStyle=title.fontStyle;
            Icon(option.transform,Skin.Back,.05f,.32f,.05f,.36f,Brass);
            Icon(option.transform,Skin.Back,.90f,.32f,.05f,.36f,Brass).rectTransform.localScale=new Vector3(-1,1,1);
        }
    }
    // Keep game color IDs unchanged. Preserve the green/teal and gold/olive distinction.
    public static Color GardenTint(string key,bool spirit=false)
    {
        Color tint;
        switch(key.ToLowerInvariant())
        {
            case "#e15d5d": tint=new Color32(255,100,107,255); break;
            case "#4b75d1": tint=new Color32(92,164,255,255); break;
            case "#2f9d55": tint=new Color32(88,237,106,255); break;
            case "#328f83": tint=new Color32(47,231,213,255); break;
            case "#7b7d2b": tint=new Color32(196,218,62,255); break;
            case "#8b63c7": tint=new Color32(195,130,255,255); break;
            case "#d4912d": tint=new Color32(255,184,48,255); break;
            default:
                if(!ColorUtility.TryParseHtmlString(key,out tint)) tint=Color.white;
                break;
        }
        return spirit?Color.Lerp(tint,Color.white,.24f):tint;
    }

    public static void GardenWings(RectTransform body,Sprite sprite,Color passColor)
    {
        // Only the outer edges of the silhouette carry the crossing color.
        for(int side=0;side<2;side++)
        {
            var wing=Icon(body,sprite,0,0,1,1,passColor);
            wing.type=Image.Type.Filled;
            wing.fillMethod=Image.FillMethod.Horizontal;
            wing.fillOrigin=side;
            wing.fillAmount=.19f;
        }
    }
    public void DrawSample(RectTransform frame,Diamond.Gameplay.BoardState sample,bool garden=true)
    {
        target=frame;
        try { FlowPanel.DrawBoard(this,sample,.173f,.385f,.81f,garden); }
        finally { target=null; }
    }
    public const string Gem="Gameplay/Diamond/DiamondNormal";
}
