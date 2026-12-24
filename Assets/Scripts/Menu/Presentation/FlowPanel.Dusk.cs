using System;
using UnityEngine;
using UnityEngine.UI;

// Shared typography for menus, gameplay and result panels.
internal sealed partial class FlowPanel
{
    static readonly Color DuskGold = new Color32(255,228,156,255);
    static readonly Color DuskPaper = new Color32(244,231,218,255);
    DuskFocus focused;
    bool hasRows;

    internal static Sprite DuskSprite(string part) => Resources.Load<Sprite>("Art/Sprites/Oz/Dusk"+part);

    public Image DuskBackground(bool home)
    {
        focused=null;
        var bg=Backdrop(true);
        if(!home) bg.sprite=DuskSprite("Sheet");
        return bg;
    }

    internal static void DuskFace(Image image,string part,float density=900f)
    {
        image.sprite=DuskSprite(part);
        image.type=Image.Type.Sliced;
        image.pixelsPerUnitMultiplier=density/Mathf.Max(1,Screen.safeArea.width);
        image.color=Color.white;
    }

    public Text DuskText(string value,float x,float y,float w,float h,int size=20,
        TextAnchor align=TextAnchor.MiddleCenter,bool gold=false,bool action=false,bool targetLabel=false,bool heading=false)
    {
        var t=Label(value,x,y,w,h,gold?DuskGold:DuskPaper);
        t.alignByGeometry=true;
        t.alignment=align;
        heading |= size>=26;
        bool display=heading || (action && size>=22);
        if(display)t.font=Skin.headingFont;
        // Both embedded faces have fixed weights. Synthetic bold closes small counters.
        t.fontStyle=FontStyle.Normal;
        t.lineSpacing=action || heading || gold ? 1f : 1.13f;
        float spacing=heading?.115f:action?.065f:gold?.025f:.035f;
        if(JourneyText.English)spacing*=.48f;
        t.gameObject.AddComponent<JourneyLettering>().Bind(root,size,spacing,heading && gold,
            targetLabel || heading || (action && size>=22));
        return t;
    }

    Text Caption(Button b,string text,float x,float y,float w,float h,int size,TextAnchor align,bool gold=false)
    {
        var t=DuskText(text,x,y,w,h,size,align,gold,action:true);
        t.rectTransform.SetParent(b.transform,false);
        return t;
    }

    public Button DuskKey(string text,Action run,float y,float x,float w,float h,bool selected=false,int size=0)
    {
        var b=Key("",run,y,x,w,h);
        b.name="Action."+text;
        DuskFace(b.image,selected?"Active":"Cell");
        Caption(b,text,.04f,.03f,.92f,.94f,size>0?size:w<.3f?16:selected?22:19,TextAnchor.MiddleCenter,selected);
        return b;
    }

    public Button ModalKey(string text,Action run,float y,float x,float w,float h,int size=0)
    {
        var b=DuskKey(text,run,y,x,w,h,size:size);
        b.gameObject.AddComponent<DuskFocus>().BindButton(b,DuskSprite("Active"));
        return b;
    }

    public void ResumeKey(Action run)
    {
        var b=ModalKey("继续游戏",run,.31f,.14f,.72f,.072f,size:22);
        var title=b.GetComponentInChildren<Text>().rectTransform;
        title.anchorMin=new Vector2(.14f,.03f);
        var play=Caption(b,"▶",.18f,0,.14f,1,16,TextAnchor.MiddleRight,true);
        play.font=Skin.headingFont;
    }

    public void DuskHeading(string title,Action back,bool compact=false)
    {
        Back=back;
        DuskKey("返回",back,.025f,.05f,.18f,.05f).name="Action.";
        float y=compact?.077f:.104f;
        DuskText(title,.07f,y,.86f,.067f,36,TextAnchor.MiddleCenter,true);
        Box(.15f,y+.079f,.7f,.0018f,Color.white).sprite=DuskSprite("Rule");
    }

    public Button DuskRow(string text,Action run,float y,float h,bool home=false,string detail=null,int number=0)
    {
        var b=Key("",run,y,home?.04f:.06f,home?.73f:.88f,h);
        b.name="Action."+text;
        b.image.sprite=null;
        b.image.color=Color.clear;
        if(home)
        {
            DuskFace(b.image,"Focus");
            b.image.color=new Color32(75,105,62,150);
        }
        var bg=Icon(b.transform,DuskSprite("Focus"),0,.015f,1,.97f,Color.white);
        DuskFace(bg,"Focus");
        bool sub=home && detail!=null;
        // Reserve matching margins for lesson numbers and trailing controls.
        bool hasValue=!home && !string.IsNullOrEmpty(detail) && detail!="›";
        float inset=home?.06f:hasValue?.05f:.18f;
        float width=hasValue?.48f:1-2*inset;
        var title=Caption(b,text,inset,sub?.025f:0,width,sub?.54f:1,
            home?28:20,TextAnchor.MiddleCenter);
        if(sub)Caption(b,detail,inset,.59f,width,.36f,16,TextAnchor.MiddleCenter);
        if(!home)
        {
            var line=Icon(b.transform,DuskSprite("Rule"),0,0,1,.016f,new Color(1,1,1,.32f));
            line.preserveAspect=false;
            if(number>0)Caption(b,number.ToString("00"),.05f,0,.12f,1,17,TextAnchor.MiddleCenter,true);
            if(detail!=null)Caption(b,detail,hasValue?.56f:.82f,0,hasValue?.39f:.125f,1,16,TextAnchor.MiddleCenter,true);
        }
        b.transition=Selectable.Transition.None;
        var focus=b.gameObject.AddComponent<DuskFocus>();
        focus.Bind(bg,title,FocusRow);
        if(!hasRows && !focused)
        {
            focused=focus;
            focus.Show(true,true);
        }
        hasRows=true;
        return b;
    }

    void FocusRow(DuskFocus row)
    {
        if(focused && focused!=row)focused.Show(false);
        focused=row;
        row.Show(true);
    }

    public Image DuskOption(string title,string key,bool on,Action click,float y,float height,float x,float width)
    {
        // Switches should only highlight after interaction.
        hasRows=true;
        var b=DuskRow(title,click,y,height);
        b.image.rectTransform.anchorMin=new Vector2(x,1-y-height);
        b.image.rectTransform.anchorMax=new Vector2(x+width,1-y);
        b.name="Option."+key;
        return Icon(b.transform,DuskSprite(on?"On":"Off"),.82f,.24f,.125f,.52f,Color.white);
    }

    // Resolve the grid aspect inside the available rect, including when the canvas is resized.
    public void DuskBoard(RectTransform parent,Diamond.Gameplay.BoardState sample,float top,float height)
    {
        var area=Rect(parent,"Preview",.1f,top,.8f,height);
        var previous=target;
        target=Rect(area,"Grid",0,0,1,1);
        try
        {
            var fit=target.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio=(float)sample.cols/sample.rows;
            fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            DrawBoard(this,sample,0,1,1,aspect:fit.aspectRatio);
        }
        finally { target=previous; }
    }

    public void DuskLevel(int k,int done,bool current,Action click,float x,float y,float h)
    {
        bool locked=k>done+1;
        string state=k<=done?"已完成":locked?"锁定":"主线";
        var b=Key("",click,y,x,.258f,h);
        b.name="Action."+k+(k<=done?"  ✓":"  "+state);
        DuskFace(b.image,current?"Active":"Cell");
        var index=Caption(b,k.ToString(),0,.02f,1,.5f,20,TextAnchor.MiddleCenter,current);
        var caption=Caption(b,state,0,.49f,1,.47f,13,TextAnchor.MiddleCenter,current);
        if(locked)caption.color=index.color=new Color32(192,175,197,255);
    }
}
