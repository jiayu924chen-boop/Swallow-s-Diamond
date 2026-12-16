using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Keep a single view per color. Changing rank moves the entire card and never swaps its labels.
internal sealed class ColorProgressPanel
{
    sealed class Row
    {
        public RectTransform frame;
        public Text label;
        public Image face, fill;
        public CanvasGroup group;
        public int rank;
        public float from, to, startAlpha, startHalf;
    }

    readonly Dictionary<string,Row> cards=new Dictionary<string,Row>();
    readonly FlowPanel ui;
    readonly RectTransform panel;
    public readonly RectTransform Counter,List;
    public readonly Text Score;
    int count;
    bool initialized, running;
    float startHeight, endHeight, elapsed, duration;
    AnimationCurve ease;

    public ColorProgressPanel(FlowPanel ui)
    {
        this.ui=ui;
        panel=ui.Box(.015f,.01f,.768f,.09f,FlowPanel.Soot).rectTransform;
        panel.name="ColorProgress";
        Counter=FlowPanel.Rect(panel,"Summary",.024f,.06f,.225f,.86f);
        ChildText(Counter,"已完成",.02f,.12f,.96f,.31f,FlowPanel.Sun);
        Score=ChildText(Counter,"",0,.43f,1,.42f,FlowPanel.Cream);
        Score.fontStyle=FontStyle.Bold;
        Flat(panel,"Divider",.258f,.17f,.004f,.64f,FlowPanel.Sun);
        List=FlowPanel.Rect(panel,"Colors",.277f,.075f,.698f,.837f);
        List.gameObject.AddComponent<RectMask2D>();
    }

    static Image Flat(Transform parent,string name,float x,float y,float w,float h,Color color)
    {
        var image=FlowPanel.Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        image.color=color;
        image.raycastTarget=false;
        return image;
    }

    Text ChildText(Transform parent,string text,float x,float y,float w,float h,Color color)
    {
        var label=ui.Label(text,x,y,w,h,color);
        label.transform.SetParent(parent,false);
        label.resizeTextMaxSize=Mathf.Max(18,Mathf.RoundToInt(Screen.width*.049f));
        PosterLettering.Apply(label);
        return label;
    }

    Row Create(string key)
    {
        ColorUtility.TryParseHtmlString(key,out var tint);
        var row=new Row();
        row.face=ui.Box(0,0,1,1,Color.clear);
        row.frame=row.face.rectTransform;
        row.frame.SetParent(List,false);
        row.frame.name="Color "+key;
        row.group=row.frame.gameObject.AddComponent<CanvasGroup>();
        row.group.blocksRaycasts=false;
        row.group.alpha=0;
        var icon=ui.Box(.028f,.135f,.113f,.69f,tint,FlowPanel.Gem);
        icon.transform.SetParent(row.frame,false);
        row.label=ChildText(row.frame,"",.154f,.042f,.81f,.68f,FlowPanel.Ink);
        var track=Flat(row.frame,"Track",.17f,.73f,.77f,.076f,new Color32(73,98,103,255));
        row.fill=Flat(track.transform,"Fill",0,0,0,1,tint);
        cards.Add(key,row);
        return row;
    }

    public void Reset()
    {
        initialized=running=false;
        foreach(var row in cards.Values)
        {
            row.frame.gameObject.SetActive(false);
            row.group.alpha=0;
        }
    }

    public void Begin(int visible)
    {
        count=Mathf.Max(1,visible);
        foreach(var row in cards.Values) row.rank=-1;
    }

    public void Bind(string key,int index,float progress,string caption,bool selected)
    {
        if(!cards.TryGetValue(key,out var row)) row=Create(key);
        row.rank=index;
        row.label.text=caption.ToUpperInvariant();
        bool complete=progress>=1f;
        row.label.color=complete?new Color32(6,56,35,255):selected?FlowPanel.Soot:FlowPanel.Cream;
        row.face.color=complete?new Color32(108,255,150,255):selected?FlowPanel.Sun:new Color32(17,45,53,255);
        row.label.fontStyle=FontStyle.Bold;
        row.fill.rectTransform.anchorMax=new Vector2(progress,1);
        if(!row.frame.gameObject.activeSelf) row.frame.gameObject.SetActive(true);
        if(selected) row.frame.SetAsLastSibling();
    }

    // Row positions and heights use fractions of the safe area. A second selection
    // during a slide starts from the current on-screen pose.
    public void Animate(BoardVisualConfig config)
    {
        float height=count==1?.086f:count==2?.11f:.146f;
        bool changed=!initialized || height!=endHeight;
        foreach(var row in cards.Values)
        {
            float next=row.rank<0?-.15f:1-(row.rank+.5f)/count;
            if(row.to!=next)changed=true;
        }
        if(!changed)return;
        startHeight=panel.anchorMax.y-panel.anchorMin.y;
        endHeight=height;
        foreach(var row in cards.Values)
        {
            row.startAlpha=row.group.alpha;
            row.startHalf=row.startAlpha<=0?.47f/count:(row.frame.anchorMax.y-row.frame.anchorMin.y)*.5f;
            row.from=row.startAlpha<=0?(row.rank==0?1.08f:-.12f):(row.frame.anchorMax.y+row.frame.anchorMin.y)*.5f;
            row.to=row.rank<0?-.15f:1-(row.rank+.5f)/count;
        }
        duration=config?Mathf.Max(.01f,config.colorSlideSeconds):.3f;
        ease=config?config.movementEase:null;
        elapsed=initialized?0:duration;
        initialized=running=true;
        Tick(0);
    }

    public void Tick(float delta)
    {
        if(!running)return;
        elapsed+=delta;
        float t=Mathf.Clamp01(elapsed/duration);
        float u=t>=1?1:ease!=null?Mathf.Clamp01(ease.Evaluate(t)):Mathf.SmoothStep(0,1,t);
        panel.anchorMin=new Vector2(panel.anchorMin.x,panel.anchorMax.y-Mathf.Lerp(startHeight,endHeight,u));
        foreach(var row in cards.Values)
        {
            if(!row.frame.gameObject.activeSelf)continue;
            float y=Mathf.Lerp(row.from,row.to,u);
            float half=Mathf.Lerp(row.startHalf,.47f/count,u);
            row.frame.anchorMin=new Vector2(0,y-half);
            row.frame.anchorMax=new Vector2(1,y+half);
            row.group.alpha=Mathf.Lerp(row.startAlpha,row.rank<0?0:1,u);
            if(t>=1 && row.rank<0)row.frame.gameObject.SetActive(false);
        }
        running=t<1;
    }
}
