using System.Collections;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class CarpetLevelMenu
{
    FlowPanel page;
    static int picked;
    Coroutine demo;
    void LateUpdate()
    {
        page?.Fit();
        if(!CarpetLevelFlow.IsTransitioning && Input.GetKeyDown(KeyCode.Escape))page?.GoBack();
    }
    Image BeginPage(string title,bool clear=false)
    {
        if(demo!=null) { StopCoroutine(demo); demo=null; }
        page.Clear();
        var backdrop=page.DuskBackground(clear);
        if(title!="") page.Label(title,.1f,.065f,.8f,.075f,FlowPanel.Paper);
        return backdrop;
    }
    void Home()
    {
        JourneyEvents.Entry="continue";
        stageScroll=1;
        Journey.Picker=false;
        Journey.Replay=false;
        HomeScenery.Build(page,BeginPage("",true).rectTransform);
        if(Journey.Done==-2)
        {
            page.DuskText("无法读取存档",.1f,.38f,.8f,.06f);
            page.DuskKey("重试",()=>{Journey.Read();Home();},.46f,.17f,.66f,.07f,true);
            page.DuskKey("开始新游戏",ConfirmNew,.56f,.17f,.66f,.07f);
            return;
        }
        int count=!Journey.Started?2:Journey.Done==0?4:5;
        const float menuHeight=.514f;
        // Binary fractions keep all hit areas equal after anchor conversion.
        const float height=.171875f, step=.203125f;
        float length=Mathf.Max(menuHeight,48f/(height*Mathf.Max(1,Screen.safeArea.height)));
        page.Scroll(.456f,menuHeight,length,1,p=>{});
        float y=count==2?.2109375f:count==4?.109375f:.0078125f;
        if(Journey.Started)
        {
            bool complete=Journey.Done==Journey.Last;
            page.DuskRow(complete?"已全部通关":"继续游戏",ContinueRun,y,height,true,
                complete?null:"第 "+(Journey.Done+1)+" 关");
            y+=step;
        }
        page.DuskRow("开始游戏",ConfirmNew,y,height,true);
        y+=step;
        if(Journey.Done>0)
        {
            page.DuskRow("教程",Lessons,y,height,true);
            y+=step;
        }
        if(Journey.Started)
        {
            page.DuskRow("选择关卡",()=>SelectStage(Mathf.Min(Journey.Last,Journey.Done+1)),y,height,true);
            y+=step;
        }
        page.DuskRow("设置",Preferences,y,height,true);
        page.EndScroll();
        AddShare();
    }

    void ConfirmNew()
    {
        if(Journey.Done==-1) { NewRun(); return; }
        BeginPage("");
        page.DuskHeading("开始新游戏",Home);
        page.DuskText("将覆盖当前进度、通关和引导记录。\n是否继续？",.1f,.31f,.8f,.15f);
        page.DuskKey("取消",Home,.62f,.2f,.6f,.07f);
        page.DuskKey("开始新游戏",NewRun,.52f,.2f,.6f,.07f,true);
    }
    void NewRun()
    {
        if(Journey.Save(0,-1)) {JourneyEvents.Entry="new_game"; ContinueRun();}
        else
        {
            BeginPage("");
            page.DuskHeading("进度保存失败",Home);
            page.DuskKey("重试",NewRun,.44f,.2f,.6f,.075f,true);
        }
    }
    void ContinueRun()
    {
        if(Journey.Done==Journey.Last) { SelectStage(Journey.Last); return; }
        // Preserve the new-game reset and migrate pending comic saves into the guide.
        if(Journey.Step<0 && !Journey.Save(Journey.Done,0))
        {
            page.Note("进度保存失败");
            return;
        }
        PlayStage(Journey.Done+1,false);
    }
    void PlayStage(int n,bool replay)
    {
        Journey.Replay=Journey.Picker=replay;
        if(!Application.CanStreamedLevelBeLoaded(CarpetLevelFlow.GameSceneName))
        {
            JourneyEvents.Load(n); JourneyEvents.Stage("load_fail");
            BeginPage("");
            page.DuskHeading("关卡加载失败",()=>{if(replay)SelectStage(n);else Home();});
            page.DuskKey("重试",()=>{JourneyEvents.Entry="retry";PlayStage(n,replay);},.44f,.2f,.6f,.075f,true);
            return;
        }
        CarpetLevelFlow.StartLevel(FindChapterForLevel(n),n);
    }
}
