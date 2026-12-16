using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public sealed partial class CarpetGridGame
{
    RectTransform counterArea, listArea, restartArea;
    bool showingGuide;
    readonly Vector3[] corners=new Vector3[4];
    Rect BoundsOf(RectTransform item)
    {
        item.GetWorldCorners(corners);
        var low=modal.root.InverseTransformPoint(corners[0]);
        var high=modal.root.InverseTransformPoint(corners[2]);
        Rect r=modal.root.rect;
        return Rect.MinMaxRect((low.x-r.xMin)/r.width,(r.yMax-high.y)/r.height,
                               (high.x-r.xMin)/r.width,(r.yMax-low.y)/r.height);
    }
    void Dim(float x,float y,float w,float h)
    {
        if(w<=0 || h<=0)return;
        modal.Box(x,y,w,h,new Color(.055f,.035f,.025f,.69f)).raycastTarget=true;
    }
    void ShowStep()
    {
        CloseModal();
        int step=Journey.Step;
        if(step<0 || step>=4)return;
        showingGuide=true;
        blocked=step<3;
        Canvas.ForceUpdateCanvases();
        Rect area;
        if(step==0)area=BoundsOf(counterArea);
        else if(step==1)area=BoundsOf(listArea);
        else if(step==2)
        {
            area=BoundsOf(restartArea);
            var right=BoundsOf((RectTransform)undo.transform);
            Dim(area.xMax,area.yMin,right.xMin-area.xMax,area.height);
            area.xMax=right.xMax;
        }
        else
        {
            var gem=state.carpets[0];
            area=BoundsOf(cellVisuals[gem.row*state.cols+gem.col].rect);
            var end=BoundsOf(cellVisuals[gem.targetRow*state.cols+gem.targetCol].rect);
            area=Rect.MinMaxRect(Mathf.Min(area.xMin,end.xMin),Mathf.Min(area.yMin,end.yMin),
                                 Mathf.Max(area.xMax,end.xMax),Mathf.Max(area.yMax,end.yMax));
        }
        Dim(-1,-1,3,area.yMin+1);
        Dim(-1,area.yMax,3,2-area.yMax);
        Dim(-1,area.yMin,area.xMin+1,area.height);
        Dim(area.xMax,area.yMin,2-area.xMax,area.height);
        if(blocked)modal.Box(-1,-1,3,3,Color.clear).raycastTarget=true;
        string[] hints={"左上角显示已完成颜色数与总数。","顶部列出剩余目标，点选精灵可置顶。","左下重开本关，右下撤回整次拖动。",FlowPanel.GardenEnabled?"按住红色精灵，向下拖动种草，直到同色目标。":"按住红钻，向下拖到同色目标。"};
        float y=step==3?.072f:.345f;
        modal.Card(.082f,y,.836f,.113f);
        modal.Label(hints[step],.109f,y+.01f,.782f,.093f,FlowPanel.Ink);
        if(step==3)
        {
            var gem=state.carpets[0];
            var start=BoundsOf(cellVisuals[gem.row*state.cols+gem.col].rect).center;
            var finish=BoundsOf(cellVisuals[gem.targetRow*state.cols+gem.targetCol].rect).center;
            var travel=FlowPanel.Rect(modal.root,"Gesture",start.x,start.y,.1f,finish.y-start.y);
            var cursor=FlowPanel.Rect(travel,"Tap",0,0,1,1);
            cursor.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
            var hand=FlowPanel.Icon(cursor,Resources.Load<Sprite>("Art/Sprites/Gameplay/GuideHand"),0,0,1,1,Color.white).rectTransform;
            hand.name="Finger";
            hand.anchorMin=hand.anchorMax=Vector2.up;
            hand.pivot=new Vector2(.46f,.74f);
            hand.sizeDelta=Vector2.one*modal.root.rect.width*.32f;
            var anim=cursor.gameObject.AddComponent<Animation>();
            anim.cullingType=AnimationCullingType.AlwaysAnimate;
            anim.AddClip(Resources.Load<AnimationClip>("Config/GuideTap"),"Tap");
            anim.Play("Tap");
            StartCoroutine(HideOnTouch(hand.gameObject));
        }
        if(step<3)modal.Key("下一步",()=>GuideStep(step+1),.53f,primary:true);
        modal.Key("跳过引导",()=>{JourneyEvents.EndTutorial("tutorial_skip",step);GuideStep(4);},step==3?.91f:.64f,.29f,.42f,.056f);
    }
    IEnumerator HideOnTouch(GameObject hand)
    {
        while(hand && hand.transform.parent.gameObject.activeInHierarchy)
        {
            if(hand.activeSelf==state.pointerDown)hand.SetActive(!state.pointerDown);
            yield return null;
        }
    }
    void MechanicSample(int bit)
    {
        modal.Clear(); blocked=true;
        modal.Shade();
        modal.Card(.07f,.153f,.86f,.706f);
        modal.Label(bit==4?"同色穿过":bit==1?"同步移动":"异色穿过",.1f,.196f,.8f,.06f,FlowPanel.Ink);
        modal.Frame(OzTheme.Current.Night,.14f,.26f,.72f,.32f);
        string tip=bit==4?"按住精灵，沿着头顶同款小花看路线。\n穿过同色伙伴的草地不扣步数。":
            bit==1?"字母相同的精灵是一组。\n拖动一只，同组伙伴会尝试同向移动。":
            "身体颜色对应目标，菱形表示可穿过的颜色。\n红色精灵穿过蓝色草地不扣步数。";
        modal.Label(tip,.10f,.58f,.80f,.103f,FlowPanel.Ink);
        modal.Key("跳过引导",()=>DismissMechanic(bit,true),.766f,h:.052f);
        StartCoroutine(ShowSample(bit));
    }
    IEnumerator ShowSample(int bit)
    {
        var sample=new LessonBoard(bit==4?5:bit==1?3:4);
        RectTransform frame=null;
        for(int i=0;i<3;i++)
        {
            if(frame){frame.gameObject.SetActive(false);Destroy(frame.gameObject);}
            frame=FlowPanel.Rect(modal.root,"Example",.14f,.16f,.72f,.70f);
            modal.DrawSample(frame,sample.board,FlowPanel.GardenEnabled);
            if(i==2)break;
            yield return new WaitForSecondsRealtime(.78f);
            if(!frame || !frame.gameObject.activeInHierarchy)yield break;
            sample.Advance();
        }
        modal.Key("知道了",()=>DismissMechanic(bit,false),.687f,primary:true);
    }
}
