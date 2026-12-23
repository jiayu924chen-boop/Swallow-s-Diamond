using Diamond.Gameplay;
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class FlowPanel
{
    public static readonly Color Paper=new Color32(255,241,198,255);
    public static readonly Color Ruby=new Color32(150,49,35,255);
    public static readonly Color Brass=new Color32(174,125,60,255);
    public static readonly Color Frost=new Color32(255,250,235,232);
    RectTransform target;
    public void Card(float x,float y,float w,float h,Color? fill=null)
    {
        Frame(fill==Brass?Skin.Night:Skin.Parchment,x,y,w,h,.66f);
    }
    static readonly Color32 Emerald=new Color32(16,65,59,255);

    // Coordinates stay relative to the safe area, including the footer.
    public void MenuSheet(string title,Action back,float top,float bottom,string footer="返回")
    {
        Back=back;
        float edge=top-.017f;
        float height=bottom+.114f-edge;
        var sheet=Rect(root,"Paper sheet",.058f,edge,.884f,height);
        sheet.gameObject.AddComponent<OzPaperPanel>().raycastTarget=true;

        // Keep the ornament within the safe area on tall pages.
        if(Skin.MenuCrest)
        {
            float crestHeight=Mathf.Min(.094f,edge*1.65f);
            Icon(root,Skin.MenuCrest,.255f,edge-.59f*crestHeight,.49f,crestHeight,Color.white);
        }
        var heading=Label(title,.135f,top+.009f,.73f,.058f,Emerald);
        heading.fontStyle=FontStyle.Bold;
        heading.resizeTextMaxSize=Mathf.RoundToInt(Mathf.Min(Screen.width*.059f,Screen.height*.038f));
        var relief=heading.gameObject.AddComponent<Shadow>();
        relief.effectColor=new Color32(255,254,222,210);
        relief.effectDistance=new Vector2(0,-Mathf.Max(1,Screen.width*.002f));
        MenuRule(top+.075f,.54f);
        MenuRule(bottom+.004f,.68f);
        var exit=MenuRow(footer,back,bottom+.013f,.077f);
        if(footer=="返回")exit.name="Action."; // Existing menu back action.
    }

    void MenuRule(float y,float width)
    {
        float stroke=Mathf.Max(1,Mathf.Round(Screen.safeArea.width*.002f))/Mathf.Max(1,Screen.safeArea.height);
        foreach(float x in new[]{.5f-width*.5f,.522f})
        {
            Box(x,y,width*.5f-.022f,stroke,Brass);
            Box(x,y+stroke,width*.5f-.022f,stroke,Cream);
        }
        Icon(root,Skin.Star,.484f,y-.008f,.032f,.016f,Brass);
    }

    public Button MenuRow(string text,Action click,float y,float height,bool selected=false,
                          float x=.11f,float width=.78f)
    {
        var button=Key("",click,y,x,width,height);
        button.name="Action."+text;
        StyleMenuRow(button,text,selected);
        return button;
    }

    void StyleMenuRow(Button button,string text,bool selected)
    {
        var bg=button.image;
        bg.sprite=null;
        bg.type=Image.Type.Simple;
        bg.color=Color.clear;
        if(selected)Slice(bg,Skin.Jade,.37f);
        var label=Label(text,.09f,.04f,.82f,.92f,selected?Paper:Emerald);
        label.transform.SetParent(button.transform,false);
        label.fontStyle=selected?FontStyle.Bold:FontStyle.Normal;
        button.targetGraphic=label;
        var colors=button.colors;
        colors.pressedColor=new Color(.68f,.57f,.35f);
        colors.disabledColor=new Color(.8f,.8f,.8f,.52f);
        button.colors=colors;
        if(!selected)return;
        Icon(button.transform,Skin.Back,.04f,.3f,.054f,.4f,Gold);
        Icon(button.transform,Skin.Back,.906f,.3f,.054f,.4f,Gold).rectTransform.localScale=new Vector3(-1,1,1);
    }

    public void MenuDialog(string title,string body,Action back,string footer="返回")
    {
        Shade(.68f);
        MenuSheet(title,back,.296f,.604f,footer);
        Label(body,.126f,.389f,.748f,.124f,Ink);
    }

    public void Header(string caption,Action back)
    {
        Back=back;
        Frame(Skin.Night,.195f,.022f,.61f,.081f,.65f);
        Icon(root,Skin.Star,.224f,.043f,.046f,.027f,Gold);
        Icon(root,Skin.Star,.73f,.043f,.046f,.027f,Gold);
        Label(caption,.275f,.031f,.45f,.047f,Gold).fontStyle=FontStyle.Bold;
        if(back!=null)
        {
            var arrow=Key("",back,.028f,.028f,.14f,.071f);
            Icon(arrow.transform,Skin.Back,.17f,.09f,.66f,.68f,Ink);
        }
        Frame(Skin.Parchment,.016f,.117f,.968f,.866f);
    }
    public void Scroll(float top,float height,float length,float position,Action<float> changed)
    {
        var window=Rect(root,"Scroll area",.015f,top,.97f,height);
        var hit=window.gameObject.AddComponent<Image>();
        hit.color=Color.clear;
        window.gameObject.AddComponent<RectMask2D>();
        var scroll=window.gameObject.AddComponent<ScrollRect>();
        float ratio=Mathf.Max(1,length/height);
        target=Rect(window,"Rows",0,0,1,ratio);
        target.pivot=new Vector2(.5f,1);
        target.offsetMin=target.offsetMax=Vector2.zero;
        scroll.horizontal=false;
        scroll.vertical=true;
        scroll.viewport=window;
        scroll.content=target;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity=Mathf.Max(20,Screen.height*.055f);
        scroll.verticalNormalizedPosition=Mathf.Clamp01(position);
        scroll.onValueChanged.AddListener(p=>{if(window && window.gameObject.activeInHierarchy) changed(Mathf.Clamp01(p.y));});
    }
    public void EndScroll(){target=null;}
    public Image Backdrop(bool clear=false)
    {
        var bg=Box(0,0,1,1,Color.white);
        bg.sprite=Skin.EmeraldCity;
        bg.raycastTarget=true;
        var s=Screen.safeArea;
        if(s.width>0 && s.height>0)
        {
            bg.rectTransform.anchorMin=new Vector2(-s.xMin/s.width,-s.yMin/s.height);
            bg.rectTransform.anchorMax=new Vector2((Screen.width-s.xMin)/s.width,(Screen.height-s.yMin)/s.height);
        }
        if(!clear)Box(-1,-1,3,3,Skin.veil);
        return bg;
    }
    public void Popup(string title,string body)
    {
        Shade(.62f);
        Card(.072f,.212f,.856f,.568f);
        Label(title,.115f,.249f,.77f,.068f,Ink);
        Box(.17f,.332f,.66f,.0015f,Brass);
        Label(body,.126f,.348f,.748f,.145f,Ink);
    }
    public void Note(string message)
    {
        Card(.05f,.79f,.9f,.086f);
        Label(message,.08f,.796f,.84f,.073f,Ruby);
    }
    internal static void Badges(RectTransform root,BoardState board,Carpet piece,Font face)
    {
        int flower=FlowerIndex(board,piece);
        if(flower>=0)
            Icon(root,Blossom(flower),.31f,-.075f,.38f,.38f,Petals(flower));
        if(!string.IsNullOrEmpty(piece.groupId))
        {
            var groups=new System.Collections.Generic.List<string>();
            foreach(var c in board.carpets)
                if(!string.IsNullOrEmpty(c.groupId) && !groups.Contains(c.groupId))groups.Add(c.groupId);
            int i=groups.IndexOf(piece.groupId);
            var badge=Icon(root,Skin.Chip,-.04f,-.03f,.38f,.36f,Color.white);
            badge.preserveAspect=false;
            badge.color=Color.HSVToRGB((.62f+i*.382f)%1,.77f,.55f);
            var t=Rect(badge.transform,"Group",0,0,1,1).gameObject.AddComponent<Text>();
            t.text=i<26?((char)('A'+i)).ToString():(i+1).ToString();
            t.font=face;
            t.alignment=TextAnchor.MiddleCenter;
            t.fontStyle=FontStyle.Bold;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=5;
            t.resizeTextMaxSize=80;
            t.raycastTarget=false;
        }
        if(!string.IsNullOrEmpty(piece.passColor))
        {
            var rim=Rect(root,"Pass",.71f,.02f,.28f,.28f);
            rim.localRotation=Quaternion.Euler(0,0,45);
            Stripe(rim,0,0,1,1,Ink);
            Stripe(rim,.06f,.06f,.88f,.88f,Color.white);
            Stripe(rim,.15f,.15f,.70f,.70f,GardenTint(piece.passColor));
        }
    }
    static void Stripe(RectTransform root,float x,float y,float w,float h,Color color)
    {
        var bar=Rect(root,"Mark",x,y,w,h).gameObject.AddComponent<Image>();
        bar.color=color;
        bar.raycastTarget=false;
    }

    // Use stable level order, independent of draw order and progress.
    internal static int FlowerIndex(BoardState board,Carpet piece)
    {
        int index=-1,count=0;
        foreach(var other in board.carpets)
        {
            if(other.color!=piece.color)continue;
            if(other==piece)index=count;
            count++;
        }
        return count>1?index:-1;
    }

    static readonly Sprite[] blossoms=new Sprite[4];
    static Sprite Blossom(int id)
    {
        int slot=id%4;
        if(!blossoms[slot])
        {
            var sheet=Resources.Load<Texture2D>("Art/Sprites/Gameplay/RouteFlowers");
            int w=sheet.width/2,h=sheet.height/2;
            blossoms[slot]=Sprite.Create(sheet,new Rect(slot%2*w,(1-slot/2)*h,w,h),
                new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            blossoms[slot].name="Blossom "+slot;
        }
        return blossoms[slot];
    }

    static Color Petals(int index)
    {
        if(index<4)return Color.white;
        if(index<8)return new Color32(133,215,255,255);
        if(index<12)return new Color32(255,147,195,255);
        return Color.HSVToRGB((index/4*.618f)%1,.55f,1);
    }

    // Each route contributes at most one blossom per tile, including free crossings.
    internal static void Trails(BoardState board,Func<int,RectTransform> layer,int activeId=0)
    {
        var visits=new Dictionary<int,List<int>>();
        var flowers=new Dictionary<int,int>();
        int focus=-1;
        foreach(var p in board.carpets)
        {
            if(!p.alive)continue;
            int index=FlowerIndex(board,p);
            if(index<0)continue;
            flowers[p.id]=index;
            if(p.id==activeId)focus=p.id;
            foreach(var step in p.history)
            {
                Visit(step.fromRow*board.cols+step.fromCol);
                Visit(step.toRow*board.cols+step.toCol);
            }
            void Visit(int cell)
            {
                if(!visits.TryGetValue(cell,out var ids))visits[cell]=ids=new List<int>();
                if(!ids.Contains(p.id))ids.Add(p.id);
            }
        }
        foreach(var entry in visits)
        {
            var root=layer(entry.Key);
            if(!root)continue;
            var ids=entry.Value;
            bool highlighted=ids.Contains(focus);
            int n=highlighted?1:ids.Count;
            int cols=Mathf.CeilToInt(Mathf.Sqrt(n));
            int rows=(n+cols-1)/cols;
            float size=highlighted?.66f:n==1?.43f:.87f/cols;
            for(int i=0;i<n;i++)
            {
                int id=highlighted?focus:ids[i];
                int index=flowers[id];
                int inRow=Mathf.Min(cols,n-i/cols*cols);
                float x=.5f+(i%cols-(inRow-1)*.5f)*size*.91f;
                float y=.5f+(i/cols-(rows-1)*.5f)*size*.85f;
                if(n==2)y+=i==0?-.10f:.10f;
                var color=Petals(index);
                if(focus>=0 && !highlighted)color.a=.21f;
                var flower=i<root.childCount?root.GetChild(i).GetComponent<Image>():
                    Icon(root,Blossom(index),0,0,1,1,color);
                flower.gameObject.SetActive(true);
                flower.sprite=Blossom(index);
                flower.color=color;
                var center=new Vector2(x,1-y);
                flower.rectTransform.anchorMin=center-Vector2.one*(size*.5f);
                flower.rectTransform.anchorMax=center+Vector2.one*(size*.5f);
            }
            for(int i=n;i<root.childCount;i++)root.GetChild(i).gameObject.SetActive(false);
        }
    }

    internal static void DrawBoard(FlowPanel view,BoardState board,float top,float height,float width,bool garden=true,float? aspect=null)
    {
        float screenRatio=aspect??Screen.safeArea.width/Mathf.Max(1,Screen.safeArea.height);
        float size=Mathf.Min(width/board.cols,height/(board.rows*screenRatio));
        float dy=size*screenRatio;
        float left=.5f-size*board.cols*.5f, y=top+(height-board.rows*dy)*.5f;
        bool Filled(int row,int col,string key) => board.carpets.Exists(c=>c.alive && c.length<=0 &&
            c.color==key && c.row==row && c.col==col);
        foreach(var c in board.cells)
        {
            if(garden)
            {
                float sx=left+c.col*size,sy=y+c.row*dy;
                view.Box(sx,sy,size*.98f,dy*.98f,Color.white,"Gameplay/SoilA");
                if(c.owner>=0 && !string.IsNullOrEmpty(c.color) &&
                    !board.carpets.Exists(p=>p.alive && p.targetRow==c.row && p.targetCol==c.col && Filled(c.row,c.col,p.color)))
                    view.Box(sx,sy,size*.98f,dy*.98f,GardenTint(c.color),"Gameplay/Grass");
                continue;
            }
            Color fill=FlowPanel.Paper;
            if(ColorUtility.TryParseHtmlString(c.color,out var paint))fill=Color.Lerp(fill,paint,.45f);
            view.Box(left+c.col*size,y+c.row*dy,size*.98f,dy*.98f,fill).sprite=Skin.Tile;
        }
        foreach(var p in board.carpets)
        {
            ColorUtility.TryParseHtmlString(p.color,out var tint);
            float x=left+p.targetCol*size,ty=y+p.targetRow*dy;
            if(garden)
            {
                var slot=Rect(view.target?view.target:view.root,"Garden goal",x,ty,size*.98f,dy*.98f);
                var nest=GardenNest.Create(slot,p.color);
                nest.Sync(Filled(p.targetRow,p.targetCol,p.color),0);
                continue;
            }
            view.Box(x+size*.22f,ty+dy*.22f,size*.51f,dy*.51f,tint).rectTransform.localRotation=Quaternion.Euler(0,0,45);
            view.Box(x+size*.31f,ty+dy*.31f,size*.33f,dy*.33f,FlowPanel.Paper).rectTransform.localRotation=Quaternion.Euler(0,0,45);
        }
        if(garden)Trails(board,i=>Rect(view.target?view.target:view.root,"Route",
            left+(i%board.cols)*size,y+(i/board.cols)*dy,size,dy));
        foreach(var p in board.carpets)
        {
            ColorUtility.TryParseHtmlString(p.color,out var tint);
            float x=left+p.col*size,ty=y+p.row*dy;
            if(garden)
            {
                bool landed=p.length<=0 && board.carpets.Exists(c=>c.alive && c.color==p.color &&
                    c.targetRow==p.row && c.targetCol==p.col);
                float scale=landed?.58f:.82f;
                var body=view.Box(x+(.5f-scale*.5f)*size,ty+(landed?.21f:0)*dy,size*scale,dy*scale,GardenTint(p.color,true),"Gameplay/Spirit");
                var rim=body.gameObject.AddComponent<Outline>();
                rim.effectColor=string.IsNullOrEmpty(p.groupId)?Paper:Gold;
                if(!string.IsNullOrEmpty(p.passColor))
                    GardenWings(body.rectTransform,body.sprite,GardenTint(p.passColor));
                Badges(body.rectTransform,board,p,view.font);
                if(p.length>0)
                {
                    var steps=view.Label(p.length.ToString(),x+.23f*size,ty+.58f*dy,.54f*size,.4f*dy,Color.white);
                    steps.gameObject.AddComponent<Outline>().effectColor=Color.black;
                }
                continue;
            }
            view.Box(x,ty,size*.95f,dy*.95f,tint,FlowPanel.Gem);
            if(size>.065f)view.Label(p.length.ToString(),x+.21f*size,ty+.21f*dy,.52f*size,.52f*dy,Color.white);
        }
    }
}
