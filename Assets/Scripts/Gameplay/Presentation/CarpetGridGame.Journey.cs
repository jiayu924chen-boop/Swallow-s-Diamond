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
    string selected;
    readonly HashSet<string> completedColors=new HashSet<string>();
    readonly Dictionary<string,float> recentColors=new Dictionary<string,float>();
    bool trackingColors;
    void ResetColors()
    {
        completedColors.Clear();
        recentColors.Clear();
        trackingColors=false;
        CancelInvoke(nameof(ExpireFeedback));
    }
    void ExpireFeedback()
    {
        if(state.pointerDown) {Invoke(nameof(ExpireFeedback),.1f);return;}
        foreach(var key in recentColors.Keys.ToArray())
            if(recentColors[key]<=Time.unscaledTime)recentColors.Remove(key);
        RequestRender();
        if(recentColors.Count>0)Invoke(nameof(ExpireFeedback),.1f);
    }
    bool blocked,settled;
    RectTransform journeyBoard;
    FlowPanel hud,modal;
    Text score,title;
    Button undo;
    Text undoCaption;
    ColorProgressPanel progressPanel;
    static readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
    {
        {"#e15d5d","红"},{"#2f9d55","绿"},{"#328f83","青"},{"#4b75d1","蓝"},
        {"#7b7d2b","橄榄"},{"#8b63c7","紫"},{"#d4912d","金"}
    };
    void Restore(GestureRecord record)
    {
        ResetColors();
        record.Restore();
        pendingMoveDurations.Clear(); pendingDiamondAnimations.Clear(); pendingPathAnimations.Clear();
        selected=null; ResetDrag(); RefreshVictory(false); RequestRender();
    }
    void CommitGesture()
    {
        if(pending==null)return;
        if(!pending.Changed()) {pending.Restore();pending=null;return;}
        if(!state.victory)history.Push(pending);
        pending=null;
        if(selected!=null && state.carpets.Where(c=>c.alive && c.color==selected).All(c=>c.length<=0 && Rules.IsAtAnySameColorTarget(c)))
            Invoke(nameof(ReleaseSelection),visualConfig?visualConfig.completionDisplaySeconds:.85f);
        if(state.currentLevel==1 && !Journey.Replay && Journey.Step==3 && !state.victory)
            GuideStep(4);
    }
    void ReleaseSelection()
    {
        if(!state.pointerDown && !state.victory) {selected=null;RequestRender();}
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
        CancelInvoke(nameof(ReleaseSelection));
        Restore(history.Pop());
    }
    void FitJourneyBoard()
    {
        var parent=(RectTransform)journeyBoard.parent;
        Canvas.ForceUpdateCanvases();
        Rect safe=Screen.safeArea;
        float width=parent.rect.width*safe.width/Screen.width;
        float height=parent.rect.height*safe.height/Screen.height;
        journeyBoard.anchorMin=journeyBoard.anchorMax=new Vector2(safe.center.x/Screen.width,(safe.center.y-.045f*safe.height)/Screen.height);
        journeyBoard.pivot=new Vector2(.5f,.5f);
        journeyBoard.anchoredPosition=Vector2.zero;
        playBoardFrameSize=journeyBoard.sizeDelta=new Vector2(width*.97f,height*.65f);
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
    static void HudIcon(Button button,Sprite sprite,float x,float y,float w,float h)
    {
        button.image.color=Color.clear;
        var icon=FlowPanel.Icon(button.transform,sprite,x,y,w,h,FlowPanel.Cream);
        button.targetGraphic=icon;
        var label=button.GetComponentInChildren<Text>();
        label.color=FlowPanel.Cream;
        label.rectTransform.anchorMin=new Vector2(.01f,.055f);
        label.rectTransform.anchorMax=new Vector2(.99f,.535f);
        label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
        label.resizeTextForBestFit=true;
        label.resizeTextMinSize=8;
        label.resizeTextMaxSize=Mathf.Max(20,Mathf.RoundToInt(Screen.width*.061f));
        label.horizontalOverflow=HorizontalWrapMode.Wrap;
        PosterLettering.Apply(label,true);
        icon.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
    }
    void SetupJourney(int level)
    {
        hud=new FlowPanel(transform,uiFont);
        modal=new FlowPanel(transform,uiFont,200);
        
        progressPanel=new ColorProgressPanel(hud);
        counterArea=progressPanel.Counter;
        listArea=progressPanel.List;
        score=progressPanel.Score;
        hud.Box(.445f,.207f,.11f,.004f,FlowPanel.Sun);
        title=hud.Label("",.22f,.157f,.56f,.057f,FlowPanel.Cream);
        title.resizeTextMaxSize=Mathf.RoundToInt(Screen.width*.079f);
        PosterLettering.Apply(title,true);
        var gear=hud.Key("设置",PauseMenu,.019f,.8f,.18f,.083f,captionBelow:true);
        gear.name="Action."; // Preserve the existing pause action identifier.
        HudIcon(gear,OzTheme.Current.Gear,.28f,.035f,.44f,.39f);
        restartArea=(RectTransform)hud.Key("重开",()=>Confirm(false),.895f,.02f,.18f,.083f,captionBelow:true).transform;
        HudIcon(restartArea.GetComponent<Button>(),OzTheme.Current.Retry,.28f,.035f,.44f,.39f);
        undo=hud.Key("撤回",UndoGesture,.895f,.8f,.18f,.083f,captionBelow:true);
        undoCaption=undo.GetComponentInChildren<Text>();
        HudIcon(undo,OzTheme.Current.Undo,.28f,.035f,.44f,.39f);
        OpenStage(level);
    }
    void OpenStage(int level)
    {
        CloseModal();
        CancelInvoke(nameof(ReleaseSelection));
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
        title.text=JourneyText.T("第 "+state.currentLevel+" 关").ToUpperInvariant();
        undo.interactable=history.Count>0 && !state.pointerDown && !state.victory;
        undoCaption.color=undo.interactable ? FlowPanel.Cream : new Color32(181,178,165,210);
        var colors=state.carpets.Where(c=>c.alive).GroupBy(c=>c.color).Select(g=>{
            var groups=g.GroupBy(c=>string.IsNullOrEmpty(c.groupId)?"single:"+c.id:"group:"+c.groupId).ToList();
            int total=groups.Count, left=groups.Count(group=>group.Any(c=>c.length>0 || !Rules.IsAtAnySameColorTarget(c)));
            if(left==0 && !CarpetMoveResolver.OccupiesDistinctTargetCells(g)) left=1;
            return new {color=g.Key,left,progress=1f-(float)left/total};
        }).ToList();
        score.text=colors.Count(c=>c.left==0)+" / "+colors.Count;
        foreach(var entry in colors)
        {
            if(entry.left>0){completedColors.Remove(entry.color);recentColors.Remove(entry.color);continue;}
            if(completedColors.Add(entry.color) && trackingColors && !state.victory)
            {
                float seconds=visualConfig?visualConfig.completionDisplaySeconds:.85f;
                recentColors[entry.color]=Time.unscaledTime+seconds;
                if(!IsInvoking(nameof(ExpireFeedback)))Invoke(nameof(ExpireFeedback),seconds);
            }
        }
        trackingColors=true;
        var rows=colors.Where(c=>c.left>0 || c.color==selected || recentColors.ContainsKey(c.color) || state.victory)
            .OrderByDescending(c=>c.color==selected).ThenByDescending(c=>recentColors.ContainsKey(c.color))
            .ThenBy(c=>c.progress).Take(3).ToList();
        progressPanel.Begin(rows.Count);
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];
            string name=names.TryGetValue(row.color,out string local)?JourneyText.T(local):row.color;
            string left=row.left==0?JourneyText.T("✓ 已完成"):JourneyText.English?row.left+" left":"剩余 "+row.left+" 组";
            progressPanel.Bind(row.color,i,row.progress,name+"   "+Mathf.RoundToInt(row.progress*100)+"%    "+left,row.color==selected);
        }
        progressPanel.Animate(visualConfig);
    }
    void CloseModal() { showingGuide=false; blocked=false; modal.Clear(); }
    void Update()
    {
        progressPanel?.Tick(Time.unscaledDeltaTime);
        if(modal==null || CarpetLevelFlow.IsTransitioning)return;
        if(!blocked && !showingGuide && !state.pointerDown && selected!=null && Input.GetMouseButtonDown(0) &&
           !RectTransformUtility.RectangleContainsScreenPoint(boardContent,Input.mousePosition,null))
        {
            selected=null;
            RequestRender();
        }
        if(!Input.GetKeyDown(KeyCode.Escape))return;
        if(modal.GoBack() || state.pointerDown)return;
        if(settled)CarpetLevelFlow.ReturnToMenu();
        else if(!blocked && !showingGuide)PauseMenu();
    }
    void PauseMenu()
    {
        if(state.victory || state.pointerDown)return;
        CloseModal(); blocked=true;
        modal.Shade(.84f,CloseModal);
        modal.Box(.17f,.289f,.66f,.005f,FlowPanel.Sun);
        modal.PosterAction("继续游戏",CloseModal,.31f,true);
        modal.Options(PauseMenu,.403f,poster:true);
        modal.PosterAction("退出本关",()=>Confirm(true),.651f);
        foreach(var caption in modal.root.GetComponentsInChildren<Text>())
            PosterLettering.Apply(caption);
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
        modal.Popup(yes=="重开"?"重开":yes=="退出"?"退出本关":no=="跳过引导"?"新机制":"提示",text);
        if(no=="取消" || no=="返回" || no=="返回主页")modal.Back=cancel;
        modal.Key(yes,accept,.52f,primary:true);
        modal.Key(no,cancel,.62f);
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
            Dialog("进度保存失败，请重试","重试",Settle,"保留本局",()=>{CloseModal();blocked=true;modal.Key("重试保存",Settle,.88f);});
            return;
        }
        settled=true;
        hud.root.gameObject.SetActive(false);
        if(Application.isMobilePlatform && PlayerPrefs.GetInt("carpet-setting-vibration",1)!=0) Handheld.Vibrate();
        CloseModal(); blocked=true; modal.Shade(.25f);
        bool final=!Journey.Replay && n==Journey.Last;
        if(final)
        {
            modal.Backdrop();
            modal.Box(.22f,.25f,.56f,.29f,FlowPanel.Ruby,FlowPanel.Gem);
            modal.Box(.135f,.4f,.22f,.139f,new Color32(30,120,107,255),FlowPanel.Gem);
            modal.Box(.615f,.41f,.23f,.132f,new Color32(55,101,183,255),FlowPanel.Gem);
            modal.Box(.32f,.55f,.36f,.25f,Color.white,"Menu/menu_character_chibi_static_final");
        }
        modal.Card(.1f,.06f,.8f,.105f);
        FlowPanel.Icon(modal.root,OzTheme.Current.Star,.145f,.093f,.062f,.035f,FlowPanel.Brass);
        FlowPanel.Icon(modal.root,OzTheme.Current.Star,.793f,.093f,.062f,.035f,FlowPanel.Brass);
        modal.Label(!Journey.Replay && n==Journey.Last?"已全部通关":"第 "+n+" 关完成",.215f,.074f,.57f,.062f,FlowPanel.Ruby).fontStyle=FontStyle.Bold;
        modal.Key(Journey.Replay?"再次游玩":n==Journey.Last?"选择关卡":"下一关",()=>{
            JourneyEvents.Entry=Journey.Replay?"replay":"next_level";
            if(Journey.Replay) OpenStage(n);
            else if(n<Journey.Last) OpenStage(n+1);
            else { Journey.Picker=true; CarpetLevelFlow.ReturnToMenu(); }
        },.88f,.035f,.45f,.078f,true);
        modal.Key(Journey.Replay?"返回选关":"返回主界面",CarpetLevelFlow.ReturnToMenu,.88f,.515f,.45f,.078f);
    }
}
