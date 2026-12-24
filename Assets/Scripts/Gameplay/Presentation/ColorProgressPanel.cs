using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Both views occupy the same HUD band. Only individual chips intercept touches.
internal sealed class ColorProgressPanel
{
    sealed class Card
    {
        public Button button;
        public Text count;
        public Image seal;
    }

    readonly FlowPanel ui;
    readonly Action<string> select;
    readonly Dictionary<string,Card> cards=new Dictionary<string,Card>();
    readonly RectTransform single, grid;
    readonly Image flower, arrow, check;
    readonly Text colorName, moves, prefix, suffix;
    readonly JourneyLettering colorStyle;
    readonly Button summary;
    public readonly RectTransform Counter,List;
    public readonly Text Score;
    public bool Expanded { get; private set; }

    public ColorProgressPanel(FlowPanel ui,Action<string> select)
    {
        this.ui=ui;
        this.select=select;
        summary=ui.Key("",Toggle,.028f,.298f,.404f,.061f);
        summary.name="Action.已完成";
        Counter=summary.image.rectTransform;
        FlowPanel.DuskFace(summary.image,"Active");
        Label(Counter,"已完成",.06f,.05f,.465f,.9f,16);
        Score=Label(Counter,"",.573f,.05f,.255f,.9f,17);
        arrow=Icon(Counter,"Arrow",.865f,.32f,.066f,.36f);
        List=FlowPanel.Rect(ui.root,"Colors",.04f,.097f,.92f,.055f);
        grid=FlowPanel.Rect(List,"All colors",0,0,1,1);
        var chip=ui.Key("",Toggle,0,JourneyText.English?.135f:.19f,JourneyText.English?.73f:.62f,1);
        chip.name="Action.剩余步数";
        chip.transform.SetParent(List,false);
        single=chip.image.rectTransform;
        FlowPanel.DuskFace(chip.image,"Focus");
        flower=FlowPanel.Icon(single,Resources.Load<Sprite>("Art/Sprites/Gameplay/FlowerNest"),.04f,.19f,.115f,.62f,Color.white);
        colorName=Label(single,"",.16f,0,.25f,1,19,true);
        colorStyle=colorName.GetComponent<JourneyLettering>();
        var divider=ui.Box(.425f,.24f,.004f,.52f,new Color(1,.85f,.6f,.55f));
        divider.transform.SetParent(single,false);
        bool en=JourneyText.English;
        prefix=Label(single,"剩余",.45f,0,.155f,1,16);
        moves=Label(single,"",en?.44f:.61f,0,.14f,1,23);
        suffix=Label(single,"步",en?.58f:.75f,0,en?.38f:.12f,1,16);
        check=Icon(single,"Seal",.45f,.21f,.12f,.58f);
        Reset();
    }

    Image Icon(Transform parent,string part,float x,float y,float w,float h)
        =>FlowPanel.Icon(parent,FlowPanel.DuskSprite(part),x,y,w,h,Color.white);

    Text Label(Transform parent,string s,float x,float y,float w,float h,int size,bool targetLabel=false)
    {
        var t=ui.DuskText(s,x,y,w,h,size,TextAnchor.MiddleCenter,true,targetLabel:targetLabel);
        t.transform.SetParent(parent,false);
        return t;
    }

    void Toggle()
    {
        Expanded=!Expanded;
        grid.gameObject.SetActive(Expanded);
        single.gameObject.SetActive(!Expanded);
        summary.image.color=Expanded?Color.white:Color.clear;
        arrow.rectTransform.localScale=new Vector3(1,Expanded?-1:1,1);
    }

    public void Collapse() { if(Expanded)Toggle(); }

    public void Reset()
    {
        Expanded=true;
        Collapse();
        foreach(var card in cards.Values) card.button.gameObject.SetActive(false);
    }

    public void Bind(string key,string name,int index,int colors,int finished,int total)
    {
        if(!cards.TryGetValue(key,out var card))
        {
            var b=ui.Key("",()=>select(key),0,0,1,1);
            b.name="Action.Color "+key;
            b.transform.SetParent(grid,false);
            var icon=Resources.Load<Sprite>("Art/Sprites/Gameplay/FlowerNest");
            FlowPanel.Icon(b.transform,icon,.04f,.19f,.2f,.62f,FlowPanel.GardenTint(key));
            Label(b.transform,name,.235f,.055f,.395f,.89f,14,true)
                .GetComponent<JourneyLettering>().SetTarget(FlowPanel.GardenTint(key));
            card=new Card{
                button=b,
                count=Label(b.transform,"",.64f,.055f,.30f,.89f,13),
                seal=Icon(b.transform,"Seal",.7f,.22f,.2f,.56f)
            };
            cards.Add(key,card);
        }
        int columns=Math.Min(3,colors);
        float w=colors==1?.43f:1f/columns-.014f;
        int row=index/columns;
        int rows=(colors+columns-1)/columns;
        int inRow=Math.Min(columns,colors-row*columns);
        float x=.5f+(index%columns-(inRow-1)*.5f)/columns-w*.5f;
        float h=(1f-.06f*(rows-1))/rows;
        float y=1-row*(h+.06f);
        var r=card.button.image.rectTransform;
        r.anchorMin=new Vector2(x,y-h);
        r.anchorMax=new Vector2(x+w,y);
        r.gameObject.SetActive(true);
        bool done=finished==total;
        if(card.button.image.sprite==null || card.seal.enabled!=done)
            FlowPanel.DuskFace(card.button.image,done?"Complete":"Glass",1350f);
        card.count.text=finished+" / "+total;
        card.count.enabled=!done;
        card.seal.enabled=done;
    }

    public void Focus(string key,string name,int remaining,bool done)
    {
        flower.color=FlowPanel.GardenTint(key);
        if(colorName.text!=name)
        {
            colorName.text=name;
            colorStyle.SetTarget(flower.color);
        }
        check.enabled=done;
        prefix.enabled=!done && !JourneyText.English;
        moves.enabled=!done;
        moves.text=remaining.ToString();
        bool wide=done || JourneyText.English;
        suffix.rectTransform.anchorMin=new Vector2(wide?.58f:.75f,0);
        suffix.rectTransform.anchorMax=new Vector2(wide?.96f:.87f,1);
        suffix.text=done ? JourneyText.T("已完成")
            : JourneyText.English ? (remaining==1?"move left":"moves left") : "步";
    }
}
