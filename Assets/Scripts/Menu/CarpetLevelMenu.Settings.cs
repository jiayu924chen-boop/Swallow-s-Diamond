using System;
using UnityEngine;

public sealed partial class CarpetLevelMenu
{
    [Serializable] sealed class PlatformLinks
    {
        public string feedback="",terms="",privacy="",shareText="";
    }
    PlatformLinks links;
    float settingsScroll=1;
    void ReadLinks()
    {
        if(links!=null)return;
        var data=Resources.Load<TextAsset>("Config/JourneyLinks");
        try { if(data)links=JsonUtility.FromJson<PlatformLinks>(data.text); }
        catch(Exception e){Debug.LogWarning(e.Message);}
        if(links==null)links=new PlatformLinks();
    }
    void Preferences()
    {
        ReadLinks();
        BeginPage("");
        page.DuskHeading("设置",Home);
        page.Scroll(.276f,.574f,Mathf.Max(.574f,266f/Mathf.Max(1,Screen.safeArea.height)),settingsScroll,v=>settingsScroll=v);
        const float gap=1f/7;
        page.Options(Preferences,0,.06f,.88f,gap,dusk:true,jump:level=>{
            JourneyEvents.Entry="gm";
            picked=level;
            PlayStage(level,true);
        });
        string language=JourneyText.English?"English":"简体中文";
        var languageRow=page.DuskRow("语言",Languages,3*gap,gap,detail:language+"  ›");
        languageRow.name="Action.语言    "+language;
        page.DuskRow("反馈",()=>OpenInfo("反馈",links.feedback),4*gap,gap,detail:"›");
        page.DuskRow("使用条款",()=>OpenInfo("使用条款",links.terms),5*gap,gap,detail:"›");
        page.DuskRow("隐私政策",()=>OpenInfo("隐私政策",links.privacy),6*gap,gap,detail:"›");
        page.EndScroll();
    }
    void Languages()
    {
        BeginPage("");
        page.DuskHeading("语言",Preferences);
        page.DuskKey("简体中文",()=>SetLanguage(0),.38f,.17f,.66f,.075f,!JourneyText.English);
        page.DuskKey("English",()=>SetLanguage(1),.48f,.17f,.66f,.075f,JourneyText.English);
    }
    void SetLanguage(int language)
    {
        bool ok=JourneyText.Preference("diamond-language",language);
        Preferences();
        if(!ok)page.Note("设置保存失败");
    }
    void OpenInfo(string label,string url)
    {
        if(Uri.TryCreate(url,UriKind.Absolute,out var link) &&
          (link.Scheme=="https" || (label=="反馈" && link.Scheme=="mailto")))
        {
            Application.OpenURL(url);
            return;
        }
        BeginPage("");
        page.DuskHeading(label,Preferences);
        page.DuskText("暂未开放",.1f,.4f,.8f,.08f);
    }
    void AddShare()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ReadLinks();
        if(string.IsNullOrWhiteSpace(links.shareText))return;
        page.DuskKey("分享",Share,.019f,.78f,.192f,.06f);
#endif
    }
#if UNITY_ANDROID && !UNITY_EDITOR
    void Share()
    {
        string result="failed";
        try
        {
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var intent=new AndroidJavaObject("android.content.Intent","android.intent.action.SEND"))
            using(var type=intent.Call<AndroidJavaObject>("setType","text/plain"))
            using(var payload=intent.Call<AndroidJavaObject>("putExtra","android.intent.extra.TEXT",links.shareText))
            using(var chooser=intent.CallStatic<AndroidJavaObject>("createChooser",intent,JourneyText.T("分享")))
            {
                activity.Call("startActivity",chooser);
                result="opened";
            }
        }
        catch(Exception e){ Debug.LogWarning(e.Message); page.Note("暂未开放"); }
        JourneyEvents.Share(result);
    }
#endif
}
