using System;
using UnityEngine;

// Optional sink for the platform bridge. Never block gameplay on a listener.
public static class JourneyEvents
{
    [Serializable] public sealed class Record
    {
        public string event_id=Id(), event_time=DateTime.UtcNow.ToString("o"), app_version=Application.version, session_id=session;
        public string event_name, load_id, attempt_id, entry_source, level_role, level_id;
        public string tutorial_run_id, tutorial_mode, tutorial_id, step_id;
        public string invoke_id,result;
        public string reason, resource_scope, save_kind, save_request_id;
    }
    public static event Action<string> Recorded;
    static bool completed;
    static string Id()=>Guid.NewGuid().ToString("N");
    static string session,load,attempt,role,level,source,run,mode,lesson;
    public static string Entry="continue";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Launch()
    {
        session=Id(); Entry="continue"; run=attempt=load=level=null; completed=false;
        Journey.Replay=Journey.Picker=Journey.AutoStart=Journey.Story=false;
        Emit(new Record{event_name="app_launch"});
    }
    static void Emit(Record record)
    {
        try
        {
            string json=JsonUtility.ToJson(record);
            if(Debug.isDebugBuild) Debug.Log(json);
            Recorded?.Invoke(json);
        }
        catch(Exception e) { Debug.LogWarning(e.Message); }
    }
    public static void Load(int n)
    {
        completed=false; load=Id(); attempt=null; level=n.ToString(); source=Entry; role=Journey.Replay?"replay":"current";
        Stage("level_load_start");
    }
    public static void Enter(){if(attempt!=null)return;attempt=Id(); Stage("level_enter");}
    public static void Stage(string name)
    {
        if(name=="level_complete")
        {
            if(completed || attempt==null)return;
            completed=true;
        }
        Emit(new Record{event_name=name,load_id=load,attempt_id=attempt,level_id=level,entry_source=source,level_role=role,
            resource_scope=name=="load_fail"?"level":null,reason=name=="load_fail"?"missing_or_invalid":null});
    }
    public static void Share(string result)
    {
        Emit(new Record{event_name="share_invoke",invoke_id=Id(),result=result});
    }
    public static void LoadFailure(string scope,string reason)
    {
        Emit(new Record{event_name="load_fail",load_id=Id(),resource_scope=scope,reason=reason});
    }
    public static void SaveFailure(string kind)
    {
        Emit(new Record{event_name="save_fail",save_kind=kind,save_request_id=Id(),reason="write_failed",attempt_id=kind=="progress"?attempt:null});
    }
    public static void Tutorial(string kind,string id)
    {
        run=Id(); mode=kind; lesson=id; EndTutorial("tutorial_show");
    }
    public static void EndTutorial(string name="tutorial_complete",int step=-1)
    {
        if(run==null)return;
        Emit(new Record{event_name=name,tutorial_run_id=run,tutorial_mode=mode,tutorial_id=lesson,
            level_id=mode=="main"?level:null,step_id=step<0?null:step.ToString()});
        if(name!="tutorial_show")run=null;
    }
}
