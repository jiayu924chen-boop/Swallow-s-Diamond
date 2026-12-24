using System;
using System.Collections.Generic;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CarpetGridGame
{
    readonly Stack<GestureRecord> history=new Stack<GestureRecord>();
    GestureRecord pending;
    Carpet selected;
    bool blocked,settled;
    RectTransform journeyBoard;
    FlowPanel hud,modal;
    Text score,title;
    Button undo;
    ColorProgressPanel progressPanel;
    static readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
    {
        {"#e15d5d","红"},{"#2f9d55","绿"},{"#328f83","青"},{"#4b75d1","蓝"},
        {"#7b7d2b","橄榄"},{"#8b63c7","紫"},{"#d4912d","金"}
    };
    void Restore(GestureRecord record)
    {
        record.Restore();
        pendingMoveDurations.Clear(); pendingDiamondAnimations.Clear(); pendingPathAnimations.Clear();
        progressPanel?.Collapse(); ResetDrag(); RefreshVictory(false); RequestRender();
    }
    void CommitGesture()
    {
        if(pending==null)return;
        if(!pending.Changed()) {pending.Restore();pending=null;return;}
        if(!state.victory)history.Push(pending);
        pending=null;
        if(state.currentLevel==1 && !Journey.Replay && Journey.Step==3 && !state.victory)
            GuideStep(4);
    }
    void CancelGesture()
    {
        if(!state.pointerDown || state.victory)return;
        if(pending!=null) Restore(pending);
        pending=null; ResetDrag(); RequestRender();
    }
    void UndoGesture()
    {
        if(blocked || state.victory || state.pointerDown || history.Count==0)return;
        Restore(history.Pop());
        AudioManager.PlaySfx(AudioSfx.Undo);
    }
    void FitJourneyBoard()
    {
        Rect safe=Screen.safeArea;
        float top=state.rows>state.cols?.168f:.18f;
        var min=new Vector2((safe.xMin+.013f*safe.width)/Screen.width,(safe.yMin+.135f*safe.height)/Screen.height);
        var max=new Vector2((safe.xMax-.013f*safe.width)/Screen.width,(safe.yMax-top*safe.height)/Screen.height);
        journeyBoard.anchorMin=min;
        journeyBoard.anchorMax=max;
        journeyBoard.offsetMin=journeyBoard.offsetMax=Vector2.zero;
        Canvas.ForceUpdateCanvases();
        playBoardFrameSize=journeyBoard.rect.size;
    }
    Rect fittedSafe;
    Vector2Int fittedScreen;
    void RefreshSafeArea()
    {
        if(hud==null || journeyBoard==null)return;
        var size=new Vector2Int(Screen.width,Screen.height);
        if(fittedSafe==Screen.safeArea && fittedScreen==size)return;
        fittedSafe=Screen.safeArea; fittedScreen=size;
        hud.Fit(); modal.Fit(); FitJourneyBoard(); RequestRender();
    }
    Button HudIcon(string action,string part,Action run,float x,float top)
    {
        var b=hud.Key("",run,top,x,.126f,.07f);
        b.name="Action."+action;
        b.image.sprite=null;
        b.image.color=Color.clear;
        if(part!="Gear")FlowPanel.Icon(b.transform,FlowPanel.DuskSprite("Corner"),0,0,1,1,Color.white);
        var icon=FlowPanel.Icon(b.transform,FlowPanel.DuskSprite(part),.24f,.24f,.52f,.52f,Color.white);
        b.targetGraphic=icon;
        return b;
    }

    void ChooseColor(string key)
    {
        if(blocked || state.pointerDown || state.victory)return;
        var same=state.carpets.Where(c=>c.alive && c.color==key);
        selected=same.FirstOrDefault(c=>c.length>0)??same.FirstOrDefault();
        progressPanel.Collapse();
        RequestRender();
    }

    void SetupJourney(int level)
    {
        hud=new FlowPanel(transform,uiFont);
        modal=new FlowPanel(transform,uiFont,200);

        progressPanel=new ColorProgressPanel(hud,ChooseColor);
        counterArea=progressPanel.Counter;
        listArea=progressPanel.List;
        score=progressPanel.Score;
        title=hud.DuskText("",.04f,.028f,.25f,.061f,22,TextAnchor.MiddleCenter,true);
        HudIcon("","Gear",PauseMenu,.84f,.0235f);
        restartArea=HudIcon("重开","Restart",()=>Confirm(false),.036f,.906f).image.rectTransform;
        undo=HudIcon("撤回","Undo",UndoGesture,.838f,.906f);
        OpenStage(level);
    }
    void OpenStage(int level)
    {
        CloseModal();
        hud.root.gameObject.SetActive(true);
        settled=false;
        JourneyEvents.Load(level);
        ApplyGameArtConfig(level);
        ApplyRootBackground();
        if(!Journey.Replay && savedLevels.TryGetValue(level,out LevelData data) && data?.carpets!=null)
        {
            int features=(level==4?4:0) | (data.carpets.Any(c=>c!=null && !string.IsNullOrEmpty(c.groupId))?1:0)
                |(data.carpets.Any(c=>c!=null && !string.IsNullOrEmpty(c.passColor))?2:0);
            if((features & ~Journey.Seen)!=0 && !Journey.Save(Journey.Done,Journey.Step,features))
            {
                Dialog("教程进度保存失败","重试",()=>OpenStage(level),"返回主页",CarpetLevelFlow.ReturnToMenu);
                return;
            }
        }
        if(!LoadLevel(level))
        {
            JourneyEvents.Stage("load_fail");
            Dialog("第 "+level+" 关加载失败","重试",()=>{JourneyEvents.Entry="retry";LoadSavedLevels();OpenStage(level);},"返回",CarpetLevelFlow.ReturnToMenu);
            return;
        }
        JourneyEvents.Enter();
        if(level==1 && !Journey.Replay && Journey.Step<4) {JourneyEvents.Tutorial("main","first_move");ShowStep();}
        else if(!Journey.Replay) TeachMechanic();
    }
    void TeachMechanic()
    {
        int bit=state.currentLevel==4?4:state.currentLevel==7?1:state.currentLevel==10?2:0;
        if((Journey.Seen & ~Journey.Handled & bit)==0)return;
        JourneyEvents.Tutorial("main",bit==4?"sameColor":bit==1?"group":"passColor");
        MechanicSample(bit);
    }
    void DismissMechanic(int bit,bool skip)
    {
        if(!Journey.Save(Journey.Done,Journey.Step,bit,bit))
        {
            Dialog("引导进度保存失败","重试",()=>DismissMechanic(bit,skip),"返回主页",CarpetLevelFlow.ReturnToMenu);
            return;
        }
        JourneyEvents.EndTutorial(skip?"tutorial_skip":"tutorial_complete",0);
        CloseModal(); TeachMechanic();
    }
    void UpdateStats()
    {
        if(hud==null)return;
        title.text=JourneyText.T("第 "+state.currentLevel+" 关");
        undo.interactable=history.Count>0 && !state.pointerDown && !state.victory;
        if(selected==null || !selected.alive)
            selected=state.carpets.FirstOrDefault(c=>c.alive && c.length>0)??state.carpets.FirstOrDefault(c=>c.alive);
        var colors=state.carpets.Where(c=>c.alive).GroupBy(c=>c.color).ToList();
        int finished=0;
        for(int i=0;i<colors.Count;i++)
        {
            var color=colors[i];
            var groups=color.GroupBy(c=>string.IsNullOrEmpty(c.groupId)?"single:"+c.id:"group:"+c.groupId).ToList();
            int complete=groups.Count(group=>group.All(c=>c.length<=0 && Rules.IsAtAnySameColorTarget(c)));
            if(complete==groups.Count && !CarpetMoveResolver.OccupiesDistinctTargetCells(color))complete--;
            bool done=complete==groups.Count;
            if(done)finished++;
            string name=names.TryGetValue(color.Key,out var local)?JourneyText.T(local):color.Key;
            progressPanel.Bind(color.Key,name,i,colors.Count,complete,groups.Count);
            if(selected!=null && selected.color==color.Key)
                progressPanel.Focus(color.Key,name,selected.length,done);
        }
        score.text=finished+" / "+colors.Count;
    }
    void CloseModal() { showingGuide=false; blocked=false; modal.Clear(); }
    void Update()
    {
        if(modal==null || CarpetLevelFlow.IsTransitioning)return;
        if(!Input.GetKeyDown(KeyCode.Escape))return;
        if(modal.GoBack() || state.pointerDown)return;
        if(progressPanel.Expanded){progressPanel.Collapse();return;}
        if(settled)CarpetLevelFlow.ReturnToMenu();
        else if(!blocked && !showingGuide)PauseMenu();
    }
    void PauseMenu()
    {
        if(state.victory || state.pointerDown)return;
        CloseModal(); blocked=true;
        modal.Shade(.68f,CloseModal);
        FlowPanel.DuskFace(modal.Box(.076f,.188f,.848f,.624f,Color.white),"Modal",1350f);
        modal.DuskText("暂停",.15f,.219f,.7f,.065f,28,TextAnchor.MiddleCenter,true);
        modal.ResumeKey(CloseModal);
        modal.Options(PauseMenu,.4f,.14f,.72f,.086f,dusk:true,pointerOnly:true,jump:level=>{
            JourneyEvents.Entry="gm";
            Journey.Replay=Journey.Picker=true;
            OpenStage(level);
        });
        modal.ModalKey("退出本关",()=>Confirm(true),.69f,.14f,.72f,.072f);
    }
    void Confirm(bool exit)
    {
        if(state.victory || state.pointerDown)return;
        Dialog(exit?"本关操作不会保留。\n再次进入将从本关开头开始。":"重开将清除本关操作和撤回记录。",exit?"退出":"重开",
            ()=>{if(exit) CarpetLevelFlow.ReturnToMenu();else {JourneyEvents.Entry="restart";OpenStage(state.currentLevel);}},"取消",CloseModal);
    }
    void Dialog(string text,string yes,Action accept,string no,Action cancel)
    {
        CloseModal(); blocked=true;
        modal.Shade(.7f);
        FlowPanel.DuskFace(modal.Box(.08f,.24f,.84f,.51f,Color.white),"Modal",1350f);
        modal.DuskText(yes=="重开"?"重开":yes=="退出"?"退出本关":no=="跳过引导"?"新机制":"提示",.15f,.28f,.7f,.07f,26,TextAnchor.MiddleCenter,true);
        modal.DuskText(text,.13f,.36f,.74f,.13f,18);
        if(no=="取消" || no=="返回" || no=="返回主页")modal.Back=cancel;
        if(no=="取消")
        {
            modal.ModalKey(yes,accept,.52f,.16f,.68f,.07f);
            modal.ModalKey(no,cancel,.62f,.16f,.68f,.07f);
        }
        else
        {
            modal.DuskKey(yes,accept,.52f,.16f,.68f,.07f,true);
            modal.DuskKey(no,cancel,.62f,.16f,.68f,.07f);
        }
    }
    void GuideStep(int step)
    {
        if(!Journey.Save(0,step))
        {
            Dialog("引导进度保存失败","重试",()=>GuideStep(step),"返回主页",CarpetLevelFlow.ReturnToMenu);
            return;
        }
        if(step==4) JourneyEvents.EndTutorial();
        ShowStep();
    }
    void Settle()
    {
        if(!state.victory || settled)return;
        int n=state.currentLevel;
        if(!Journey.Replay && !Journey.Commit(n))
        {
            Dialog("进度保存失败，请重试","重试",Settle,"保留本局",()=>{CloseModal();blocked=true;modal.DuskKey("重试保存",Settle,.88f,.17f,.66f,.07f,true);});
            return;
        }
        settled=true;
        hud.root.gameObject.SetActive(false);
        if(Application.isMobilePlatform && PlayerPrefs.GetInt("carpet-setting-vibration",1)!=0) Handheld.Vibrate();
        CloseModal(); blocked=true;
        modal.Backdrop(true).sprite=Resources.Load<Sprite>("Art/Sprites/Oz/SpiritTrailClearing");
        modal.DuskText("关卡完成",.04f,.089f,.92f,.094f,49,TextAnchor.MiddleCenter,true);
        modal.Box(.16f,.194f,.68f,.003f,Color.white).sprite=FlowPanel.DuskSprite("Rule");
        if(!Journey.Replay && n==Journey.Last)
            modal.DuskText("已全部通关",.08f,.207f,.84f,.052f,21);
        VictorySpirit.Celebrate(modal);
        modal.DuskKey(Journey.Replay?"再次游玩":n==Journey.Last?"选择关卡":"下一关",()=>{
            JourneyEvents.Entry=Journey.Replay?"replay":"next_level";
            if(Journey.Replay) OpenStage(n);
            else if(n<Journey.Last) OpenStage(n+1);
            else { Journey.Picker=true; CarpetLevelFlow.ReturnToMenu(); }
        },.725f,.16f,.68f,.096f,true,size:26);
        modal.DuskKey(Journey.Replay?"返回选关":"返回主界面",CarpetLevelFlow.ReturnToMenu,.847f,.275f,.45f,.065f);
    }
}
