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
        page.DuskHeading("选择关卡",Home,true);
        bool ready=false;
        try
        {
            if(previews.Count==0)catalog.LoadInto(previews);
            if(previews.TryGetValue(n,out var level))
            {
                var sample=new BoardState();
                LevelStateMapper.ApplyTo(level,sample,new[]{"#e15d5d"});
                new CarpetMoveResolver(sample).PaintStarts();
                page.DuskBoard(page.root,sample,.174f,.216f);
                ready=true;
            }
        }
        catch(System.Exception e){Debug.LogWarning(e.Message);}
        if(!ready)page.DuskKey("预览失败，重试",()=>{previews.Clear();SelectStage(n);},.268f,.17f,.66f,.07f);
        page.DuskText(message!=""?message:Journey.Done==0?"暂无通关记录，可挑战第一关":"第 "+n+" 关",.06f,.394f,.88f,.046f,16,TextAnchor.MiddleCenter,true);
        int rows=(Journey.Last+2)/3;
        if(picked>9 && stageScroll>=.999f)stageScroll=0;
        page.Scroll(.447f,.357f,rows*34f/Mathf.Max(1,Screen.safeArea.height),stageScroll,p=>stageScroll=p);
        for(int i=1;i<=Journey.Last;i++)
        {
            int k=i;
            bool open=k<=Journey.Done+1;
            float x=.085f+(i-1)%3*.286f,y=((i-1)/3+.05f)/rows;
            page.DuskLevel(k,Journey.Done,k==n,
                ()=>SelectStage(open?k:n,open?"":"请通过主线继续挑战"),x,y,.87f/rows);
        }
        page.EndScroll();
        if(ready)page.DuskKey("游玩第 "+n+" 关",()=>{
            JourneyEvents.Entry="level_select";
            if(n==1 && Journey.Step<0) ContinueRun(); else PlayStage(n,n<=Journey.Done);
        },.835f,.21f,.58f,.07f,true);
    }
    static readonly string[] lessonNames={"移动","目标","回退","联动精灵","颜色通行"};
    static readonly string[][] tips={
        new[]{"按住精灵，向相邻格拖动。","每走过一个空格，剩余步数减少一。"},
        new[]{"观察同色目标的位置。","用完步数，并停在同色目标上。"},
        new[]{"沿走过的路径反向移动。","反向退回起点可恢复消耗的步数。"},
        new[]{"同组精灵会一起尝试向同一方向移动。","绿色精灵已用完步数，红色精灵仍可继续前进。"},
        new[]{"红色精灵经过允许通行的蓝色路径时保留步数。","再前进一格，消耗最后一步到达目标。"}
    };
    void Lessons()
    {
        BeginPage("");
        page.DuskHeading("教程",Home);
        page.DuskText("基础规则",.1f,.26f,.8f,.047f,17,TextAnchor.MiddleCenter,true);
        for(int i=0;i<lessonNames.Length;i++)
        {
            int k=i;
            bool available=i<3 || (Journey.Seen & (1<<(i-3)))!=0;
            var button=page.DuskRow(available?lessonNames[i]:"未解锁",()=>{
                JourneyEvents.Tutorial("independent","basic_"+k);
                Lesson(k,0);
            },.323f+i*.083f,.082f,detail:available?"›":null,number:i+1);
            button.name="Action.Lesson."+k;
            button.interactable=available;
        }
    }
    void Lesson(int k,int step)
    {
        BeginPage("");
        page.DuskHeading(lessonNames[k],Lessons,true);
        page.DuskText(tips[k][step],.075f,.578f,.85f,.092f);
        page.DuskText((step+1)+" / 2",.32f,.67f,.36f,.04f,16,TextAnchor.MiddleCenter,true);
        page.DuskKey("重播",()=>Lesson(k,step),.733f,.28f,.44f,.06f);
        page.DuskKey("上一步",()=>Lesson(k,0),.82f,.11f,.37f,.07f).interactable=step>0;
        page.DuskKey(step==0?"下一步":"完成",()=>{
            if(step==0) Lesson(k,1);
            else {JourneyEvents.EndTutorial(); Lessons();}
        },.82f,.52f,.37f,.07f,true);
        demo=StartCoroutine(Demonstrate(k,step));
    }
    IEnumerator Demonstrate(int k,int step)
    {
        var board=new LessonBoard(k);
        if(step==1)board.Advance();
        var frame=FlowPanel.Rect(page.root,"Read only",0,0,1,1);
        page.DuskBoard(frame,board.board,.173f,.385f);
        yield return new WaitForSecondsRealtime(.75f);
        frame.gameObject.SetActive(false);
        Destroy(frame.gameObject);
        board.Advance();
        page.DuskBoard(page.root,board.board,.173f,.385f);
        demo=null;
    }
}
