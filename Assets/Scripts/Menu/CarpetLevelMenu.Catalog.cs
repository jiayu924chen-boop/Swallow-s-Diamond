using Diamond.Gameplay;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CarpetLevelMenu
{
    float stageScroll=1;
    readonly LevelRepository catalog=new LevelRepository();
    readonly System.Collections.Generic.Dictionary<int,LevelData> previews=new System.Collections.Generic.Dictionary<int,LevelData>();
    void SelectStage(int n,string message="")
    {
        if(n==Journey.Last && Journey.Done==Journey.Last && picked!=Journey.Last)stageScroll=0;
        n=Mathf.Clamp(n,1,Mathf.Min(Journey.Last,Journey.Done+1));
        picked=n;
        BeginPage("");
        page.MenuSheet("选择关卡",Home,.055f,.844f);
        page.Card(.089f,.144f,.822f,.306f,FlowPanel.Brass);
        bool ready=false;
        try
        {
            if(previews.Count==0)catalog.LoadInto(previews);
            if(previews.TryGetValue(n,out var level))
            {
                var sample=new BoardState();
                LevelStateMapper.ApplyTo(level,sample,new[]{"#e15d5d"});
                new CarpetMoveResolver(sample).PaintStarts();
                FlowPanel.DrawBoard(page,sample,.154f,.285f,.79f);
                ready=true;
            }
        }
        catch(System.Exception e){Debug.LogWarning(e.Message);}
        if(!ready)page.Key("预览失败，重试",()=>{previews.Clear();SelectStage(n);},.268f);
        page.Label(message!=""?message:Journey.Done==0?"暂无通关记录，可挑战第一关":"第 "+n+" 关",.1f,.452f,.8f,.05f,FlowPanel.Ink);
        int rows=(Journey.Last+2)/3;
        if(picked>9 && stageScroll>=.999f)stageScroll=0;
        page.Scroll(.511f,.238f,rows*.103f,stageScroll,p=>stageScroll=p);
        for(int i=1;i<=Journey.Last;i++)
        {
            int k=i;
            bool open=k<=Journey.Done+1;
            float x=.09f+(i-1)%3*.277f,y=((i-1)/3+.05f)/rows;
            var button=page.Key(k+(k<=Journey.Done?"  ✓":open?"  主线":"  锁定"),
                ()=>SelectStage(open?k:n,open?"":"请通过主线继续挑战"),y,x,.266f,.88f/rows,k==n);
            if(!open)FlowPanel.Slice(button.image,OzTheme.Current.Slate,.68f);
        }
        page.EndScroll();
        if(ready)page.MenuRow("游玩第 "+n+" 关",()=>{
            JourneyEvents.Entry="level_select";
            if(n==1 && Journey.Step<0) ContinueRun(); else PlayStage(n,n<=Journey.Done);
        },.767f,.066f,true);
    }
    static readonly string[] lessonNames={"移动","目标","回退","联动钻石","颜色通行"};
    static readonly string[][] tips={
        new[]{"按住钻石，向相邻格拖动。","每走过一个空格，剩余步数减少一。"},
        new[]{"观察同色目标的位置。","用完步数，并停在同色目标上。"},
        new[]{"沿走过的路径反向移动。","反向退回起点可恢复消耗的步数。"},
        new[]{"同组钻石会一起尝试向同一方向移动。","绿钻已用完步数，红钻仍可继续前进。"},
        new[]{"红钻经过允许通行的蓝色路径时保留步数。","再前进一格，消耗最后一步到达目标。"}
    };
    void Lessons()
    {
        BeginPage("");
        page.MenuSheet("教程",Home,.204f,.683f);
        page.Label("基础规则",.15f,.299f,.7f,.047f,FlowPanel.Ruby);
        for(int i=0;i<lessonNames.Length;i++)
        {
            int k=i;
            bool available=i<3 || (Journey.Seen & (1<<(i-3)))!=0;
            var button=page.MenuRow(available?lessonNames[i]:"未解锁",()=>{
                JourneyEvents.Tutorial("independent","basic_"+k);
                Lesson(k,0);
            },.351f+i*.064f,.062f);
            button.name="Action.Lesson."+k;
            button.interactable=available;
        }
    }
    void Lesson(int k,int step)
    {
        BeginPage("");
        page.MenuSheet(lessonNames[k],Lessons,.066f,.832f);
        page.Card(.085f,.16f,.83f,.41f,FlowPanel.Brass);
        page.Label(tips[k][step],.105f,.578f,.79f,.092f,FlowPanel.Ink);
        page.Label((step+1)+" / 2",.32f,.67f,.36f,.04f,FlowPanel.Ruby);
        page.MenuRow("重播",()=>Lesson(k,step),.713f,.05f);
        page.MenuRow("上一步",()=>Lesson(k,0),.766f,.059f,false,.11f,.37f).interactable=step>0;
        page.MenuRow(step==0?"下一步":"完成",()=>{
            if(step==0) Lesson(k,1);
            else {JourneyEvents.EndTutorial(); Lessons();}
        },.766f,.059f,true,.52f,.37f);
        demo=StartCoroutine(Demonstrate(k,step));
    }
    IEnumerator Demonstrate(int k,int step)
    {
        var board=new LessonBoard(k);
        if(step==1)board.Advance();
        var frame=FlowPanel.Rect(page.root,"Read only",0,0,1,1);
        page.DrawSample(frame,board.board);
        yield return new WaitForSecondsRealtime(.75f);
        frame.gameObject.SetActive(false);
        Destroy(frame.gameObject);
        board.Advance();
        page.DrawSample(FlowPanel.Rect(page.root,"Result",0,0,1,1),board.board);
        demo=null;
    }
}
