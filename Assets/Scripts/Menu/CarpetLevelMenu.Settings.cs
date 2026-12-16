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
        page.MenuSheet("设置",Home,.174f,.715f);
        page.Scroll(.273f,.427f,Mathf.Max(.427f,336f/Mathf.Max(1,Screen.safeArea.height)),settingsScroll,v=>settingsScroll=v);
        const float gap=1f/7;
        page.Options(Preferences,0,.115f,.77f,gap);
        page.MenuRow("语言    "+(JourneyText.English?"English":"简体中文"),Languages,3*gap,gap);
        page.MenuRow("反馈",()=>OpenInfo("反馈",links.feedback),4*gap,gap);
        page.MenuRow("使用条款",()=>OpenInfo("使用条款",links.terms),5*gap,gap);
        page.MenuRow("隐私政策",()=>OpenInfo("隐私政策",links.privacy),6*gap,gap);
        page.EndScroll();
    }
    void Languages()
    {
        BeginPage("");
        page.MenuSheet("语言",Preferences,.296f,.604f);
        page.MenuRow("简体中文",()=>SetLanguage(0),.404f,.075f,!JourneyText.English);
        page.MenuRow("English",()=>SetLanguage(1),.498f,.075f,JourneyText.English);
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
        page.MenuDialog(label,"暂未开放",Preferences);
    }
    void AddShare()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ReadLinks();
        if(string.IsNullOrWhiteSpace(links.shareText))return;
        page.Key("分享",Share,.019f,.78f,.192f,.06f);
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
