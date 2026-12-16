using System;
using System.IO;
using UnityEngine;

internal static class Journey
{
    public const int Last = 13;
    public static int Done { get; private set; }
    public static int Seen, Handled;
    public static int Step { get; private set; }
    public static string StoryEntry="continue";
    public static bool Story, AutoStart, Replay, Picker;
    public static bool Started => Done >= 0;
#if UNITY_EDITOR
    internal static string TestPath;
    static string FileName => TestPath ?? DefaultPath;
#else
    static string FileName => DefaultPath;
#endif
    static string DefaultPath => Path.Combine(Application.persistentDataPath, "diamond-v1.save");

    // Linear campaign. -1 = no slot, -2 = unreadable, step -1 = story pending.
    public static void Read()
    {
        Seen=Handled=0;
        Done = -1;
        Step = 0;
        try
        {
            if (!File.Exists(FileName))
            {
                int total = 0;
                for (int i=0;i<5;i++)
                {
                    int count = PlayerPrefs.GetInt("carpet-menu-progress-"+i,0);
                    total += Mathf.Clamp(count,0,i==4?1:3);
                    if (count<3) break;
                }
                if (total>0 || PlayerPrefs.GetInt("carpet-menu-first-chapter-unlocked",0)>0)
                { Done=total; Step=total>0?4:0; Seen=Handled=total>=10?3:total>=7?1:0; }
                return;
            }
            var fields = File.ReadAllText(FileName).Split('|');
            if ((fields.Length!=3 && fields.Length!=5) || fields[0]!="D1") throw new InvalidDataException();
            int n=int.Parse(fields[1]), s=int.Parse(fields[2]);
            if (n<0 || n>Last || s< -1 || s>4 || (n>0 && s!=4)) throw new InvalidDataException();
            if(fields.Length==5)
            {
                int seen=int.Parse(fields[3]),handled=int.Parse(fields[4]);
                if(seen<0 || seen>7 || (seen & handled)!=handled)throw new InvalidDataException();
                Seen=seen; Handled=handled;
            }
            Done=n; Step=s;
        }
        catch (Exception e) { Debug.LogWarning(e.Message); Done=-2; }
    }

    public static bool Commit(int level)
    {
        if(!Started || Replay || level<1 || level>Last)return false;
        if(level<=Done)return true;
        return level==Done+1 && Save(level,4);
    }
    public static bool Save(int done,int step,int encounter=0,int complete=0)
    {
        try
        {
            if(done<0 || done>Last || step< -1 || step>4 || (done>0 && step!=4))return false;
            var path=FileName;
            int seen=step<0?0:Seen|encounter, handled=step<0?0:Handled|complete;
            File.WriteAllText(path+".tmp","D1|"+done+"|"+step+"|"+seen+"|"+handled);
            if (File.Exists(path)) File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
            Done=done; Step=step; Seen=seen; Handled=handled;
            return true;
        }
        catch (Exception e) { JourneyEvents.SaveFailure(step<0?"new_game":"progress"); Debug.LogWarning(e.Message); return false; }
    }
}
