using System;
using UnityEngine;
using UnityEngine.UI;

// Menu-only presentation. Keep the gameplay and pause panels on the shared OZ skin.
internal sealed partial class FlowPanel
{
    static readonly Color DuskGold = new Color32(255,228,156,255);
    static readonly Color DuskPaper = new Color32(244,231,218,255);
    static Font chineseSerif, englishSerif;
    DuskFocus focused;

    internal static Sprite DuskSprite(string part) => Resources.Load<Sprite>("Art/Sprites/Oz/Dusk"+part);

    public Image DuskBackground(bool home)
    {
        focused=null;
        var bg=Backdrop(true);
        bg.sprite=DuskSprite(home?"Home":"Sheet");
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
        TextAnchor align=TextAnchor.MiddleCenter,bool gold=false)
    {
        var t=Label(value,x,y,w,h,gold?DuskGold:DuskPaper);
        if(!chineseSerif) chineseSerif=Font.CreateDynamicFontFromOSFont(new[]{
            "Noto Serif SC","Noto Serif CJK SC","Songti SC","SimSun","STSong","PingFang SC","Microsoft YaHei"},32);
        if(!englishSerif) englishSerif=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","serif"},32);
        var face=JourneyText.English && value!="简体中文"?englishSerif:chineseSerif;
        if(face && face.HasCharacter(face==chineseSerif?'中':'A'))t.font=face;
        t.alignment=align;
        t.fontStyle=size>=15?FontStyle.Bold:FontStyle.Normal;
        float scale=Screen.safeArea.width/450f;
        t.resizeTextMaxSize=Mathf.Max(12,Mathf.RoundToInt(size*scale));
        var shadow=t.gameObject.AddComponent<Shadow>();
        shadow.effectColor=new Color32(23,9,30,170);
        shadow.effectDistance=new Vector2(0,-Mathf.Max(1,scale));
        return t;
    }

    Text Caption(Button b,string text,float x,float y,float w,float h,int size,TextAnchor align,bool gold=false)
    {
        var t=DuskText(text,x,y,w,h,size,align,gold);
        t.rectTransform.SetParent(b.transform,false);
        return t;
    }

    public Button DuskKey(string text,Action run,float y,float x,float w,float h,bool selected=false)
    {
        var b=Key("",run,y,x,w,h);
        b.name="Action."+text;
        DuskFace(b.image,selected?"Active":"Cell");
        Caption(b,text,.04f,.03f,.92f,.94f,w<.3f?16:19,TextAnchor.MiddleCenter,selected);
        return b;
    }

    public void DuskHeading(string title,Action back,bool compact=false)
    {
        Back=back;
        DuskKey("返回",back,.025f,.05f,.18f,.05f).name="Action.";
        float y=compact?.077f:.104f;
        DuskText(title,.07f,y,.86f,.067f,34,TextAnchor.MiddleCenter,true);
        Box(.15f,y+.079f,.7f,.0018f,Color.white).sprite=DuskSprite("Rule");
    }

    public Button DuskRow(string text,Action run,float y,float h,bool home=false,string detail=null,int number=0)
    {
        var b=Key("",run,y,home?.04f:.06f,home?.69f:.88f,h);
        b.name="Action."+text;
        b.image.sprite=null;
        b.image.color=Color.clear;
        var bg=Icon(b.transform,DuskSprite("Focus"),0,.015f,1,.97f,Color.white);
        DuskFace(bg,"Focus");
        float left=number>0?.18f:home?.08f:.05f;
        bool sub=home && detail!=null;
        var title=Caption(b,text,left,0,home?.88f:number>0?.72f:.57f,sub?.55f:1,
            sub?24:21,TextAnchor.MiddleLeft);
        if(sub)Caption(b,detail,left,.52f,.85f,.4f,15,TextAnchor.MiddleLeft);
        if(!home)
        {
            var line=Icon(b.transform,DuskSprite("Rule"),0,0,1,.016f,new Color(1,1,1,.32f));
            line.preserveAspect=false;
            if(number>0)Caption(b,number.ToString("00"),.05f,0,.12f,1,17,TextAnchor.MiddleLeft,true);
            if(detail!=null)Caption(b,detail,.56f,0,.39f,1,16,TextAnchor.MiddleRight,true);
        }
        b.transition=Selectable.Transition.None;
        var focus=b.gameObject.AddComponent<DuskFocus>();
        focus.Bind(bg,title,FocusRow);
        if(!focused)
        {
            focused=focus;
            focus.Show(true,true);
        }
        return b;
    }

    void FocusRow(DuskFocus row)
    {
        if(focused && focused!=row)focused.Show(false);
        focused=row;
        row.Show(true);
    }

    public void DuskOption(string title,string key,bool on,Action click,float y,float height,float x,float width)
    {
        var b=DuskRow(title,click,y,height);
        b.image.rectTransform.anchorMin=new Vector2(x,1-y-height);
        b.image.rectTransform.anchorMax=new Vector2(x+width,1-y);
        b.name="Option."+key;
        Icon(b.transform,DuskSprite(on?"On":"Off"),.82f,.24f,.125f,.52f,Color.white);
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
