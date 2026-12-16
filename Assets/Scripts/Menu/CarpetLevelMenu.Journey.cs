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
        var backdrop=page.Backdrop(clear);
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
            page.Note("无法读取存档");
            page.Key("重试",()=>{Journey.Read();Home();},.44f);
            page.Key("开始新游戏",ConfirmNew,.54f);
            return;
        }
        int count=!Journey.Started?2:Journey.Done==0?4:5;
        const float menuHeight=.45f;
        float length=Mathf.Max(menuHeight,count*60f/Mathf.Max(1,Screen.safeArea.height));
        page.Scroll(.416f,menuHeight,length,1,p=>{});
        if(!Journey.Started)
        {
            HomeButton("开始游戏",ConfirmNew,.217f,.269f,true);
            HomeButton("设置",Preferences,.552f,.174f);
        }
        else
        {
            float y=count==4?.095f:.01f;
            const float primaryHeight=.218f;
            HomeButton(Journey.Done==Journey.Last?"已全部通关":"继续游戏",ContinueRun,y,primaryHeight,true);
            HomeButton("开始游戏",ConfirmNew,y+.244f,primaryHeight,false,true);
            y+=.488f;
            if(Journey.Done>0)
            {
                HomeButton("教程",Lessons,y,.146f);
                y+=.17f;
            }
            HomeButton("选择关卡",()=>SelectStage(Journey.Done),y,.146f);
            HomeButton("设置",Preferences,y+.17f,.146f);
        }
        page.EndScroll();
        AddShare();
    }

    static Font homeCaption;
    static Font HomeCaption()
    {
        if(!homeCaption)
            homeCaption=Font.CreateDynamicFontFromOSFont(new[]{
                "YouYuan","幼圆","Yuanti SC","Hiragino Maru Gothic ProN",
                "Microsoft YaHei UI","PingFang SC","Noto Sans CJK SC","SimHei"},32);
        return homeCaption;
    }

    void HomeButton(string text,System.Action click,float y,float h,bool main=false,bool gold=false)
    {
        var skin=OzTheme.Current;
        bool featured=main || gold;
        float width=featured?.82f:.62f;
        var button=page.Key(text,click,y,(1-width)*.5f,width,h,main,ornaments:false);
        // Keep the whole row tappable while fitting the artwork and caption together.
        var hit=button.image;
        hit.sprite=null;
        hit.type=Image.Type.Simple;
        hit.color=Color.clear;
        var face=FlowPanel.Rect(button.transform,"Face",0,0,1,1).gameObject.AddComponent<Image>();
        face.raycastTarget=false;
        button.targetGraphic=face;
        face.sprite=main?skin.Vine:gold?skin.Sunflower:skin.Scrollwork;
        var fit=face.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio=face.sprite.rect.width/face.sprite.rect.height;
        fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        var relief=face.gameObject.AddComponent<Shadow>();
        relief.effectColor=new Color32(9,23,29,55);
        relief.effectDistance=new Vector2(0,-Mathf.Clamp(Screen.width*.0035f,1,4));
        button.gameObject.AddComponent<UiPressScale>();
        var label=button.GetComponentInChildren<Text>();
        label.rectTransform.SetParent(face.transform,false);
        // Only space the localized caption. The action name is stable for input and tests.
        if(!JourneyText.English)
        {
            var caption=HomeCaption();
            if(caption && caption.HasCharacter(text[0])) label.font=caption;
            label.text=string.Join(" ",System.Array.ConvertAll(label.text.ToCharArray(),c=>c.ToString()));
        }
        label.alignment=TextAnchor.MiddleCenter;
        label.alignByGeometry=true;
        label.color=gold?new Color32(64,31,10,255):main?FlowPanel.Paper:new Color32(255,226,158,255);
        label.resizeTextMaxSize=Mathf.Max(18,Mathf.RoundToInt(Screen.width*(featured?.061f:.044f)));
        label.rectTransform.anchorMin=new Vector2(.195f,.14f);
        label.rectTransform.anchorMax=new Vector2(.805f,.86f);
        label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
        label.verticalOverflow=VerticalWrapMode.Truncate;
        var shadow=label.GetComponent<Shadow>();
        if(!shadow) shadow=label.gameObject.AddComponent<Shadow>();
        shadow.effectColor=gold?new Color32(255,236,136,98):new Color32(0,23,33,120);
        shadow.effectDistance=new Vector2(0,-Mathf.Max(1,Screen.width/540f));
    }
    void ConfirmNew()
    {
        if(Journey.Done==-1) { NewRun(); return; }
        page.MenuDialog("开始新游戏","将覆盖当前进度、通关和引导记录。\n是否继续？",Home,"取消");
        page.MenuRow("开始新游戏",NewRun,.52f,.066f,true);
    }
    void NewRun()
    {
        if(Journey.Save(0,-1)) {JourneyEvents.Entry="new_game"; ContinueRun();}
        else
        {
            BeginPage("");
            page.MenuSheet("进度保存失败",Home,.32f,.56f);
            page.MenuRow("重试",NewRun,.44f,.075f,true);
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
            page.MenuSheet("关卡加载失败",()=>{if(replay)SelectStage(n);else Home();},.32f,.56f);
            page.MenuRow("重试",()=>{JourneyEvents.Entry="retry";PlayStage(n,replay);},.44f,.075f,true);
            return;
        }
        CarpetLevelFlow.StartLevel(FindChapterForLevel(n),n);
    }
}
