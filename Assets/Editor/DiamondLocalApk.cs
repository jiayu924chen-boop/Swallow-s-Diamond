using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Build;

public static class DiamondLocalApk
{
    const string Request="Temp/DiamondLocalApk.request", Log="Logs/AndroidLocal.log";
    const string Switch="DiamondLocalApk.Switching";
    static void Note(string text) => File.AppendAllText(Log,DateTime.Now+" "+text+"\n");

    [InitializeOnLoadMethod]
    static void Check()
    {
        if(File.Exists(Request) && (DateTime.UtcNow-File.GetLastWriteTimeUtc(Request)).TotalMinutes<12)
            EditorApplication.delayCall+=Run;
    }

    [MenuItem("Tools/Swallow Diamond/Build Android APK")]
    static void Run()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall+=Run;
            return;
        }
        if(EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            Note("Editor busy. Exit play mode and select Build Android APK.");
            return;
        }
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
        {
            if(SessionState.GetBool(Switch,false)){ Note("Android switch incomplete"); return; }
            Note("Switch to Android");
            File.WriteAllText(Request,"apk");
            SessionState.SetBool(Switch,true);
            if(!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Android,BuildTarget.Android))
                Note("Failed to queue Android switch");
            return;
        }
        SessionState.EraseBool(Switch);
        if(File.Exists(Request))File.Delete(Request);
        var android=NamedBuildTarget.Android;
        var backend=PlayerSettings.GetScriptingBackend(android);
        var cpu=PlayerSettings.Android.targetArchitectures;
        bool bundle=EditorUserBuildSettings.buildAppBundle;
        bool export=EditorUserBuildSettings.exportAsGoogleAndroidProject;
        var oldTemp=Environment.GetEnvironmentVariable("TEMP");
        var oldTmp=Environment.GetEnvironmentVariable("TMP");
        Application.logMessageReceived+=Record;
        try
        {
            Note("Preparing Android APK with ARM64 and ARMv7");
            if(!File.ReadAllText("Packages/packages-lock.json").Contains("com.unity.modules.androidjni"))
            {
                Note("Resolving Android JNI before building.");
                File.WriteAllText(Request,"apk");
                UnityEditor.PackageManager.Client.Resolve();
                return;
            }
            string temp=Path.GetFullPath("Library/AndroidTemp");
            Directory.CreateDirectory(temp);
            Environment.SetEnvironmentVariable("TEMP",temp);
            Environment.SetEnvironmentVariable("TMP",temp);
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle=false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
            PlayerSettings.SetScriptingBackend(android,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64|AndroidArchitecture.ARMv7;
            Directory.CreateDirectory("Builds/Android");
            var path="Builds/Android/SwallowDiamond.apk";
            if(File.Exists(path))path=path.Replace(".apk","-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".apk");
            Note("Building "+path);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                locationPathName=path, target=BuildTarget.Android,
                scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                options=BuildOptions.None
            });
            Note(report.summary.result+" "+report.summary.totalSize+" bytes, errors "+report.summary.totalErrors);
        }
        catch(Exception e){Note(e.ToString());}
        finally
        {
            Application.logMessageReceived-=Record;
            Environment.SetEnvironmentVariable("TEMP",oldTemp);
            Environment.SetEnvironmentVariable("TMP",oldTmp);
            EditorUserBuildSettings.buildAppBundle=bundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject=export;
            PlayerSettings.Android.targetArchitectures=cpu;
            PlayerSettings.SetScriptingBackend(android,backend);
            Note("Finished");
        }
    }
    static void Record(string message,string trace,LogType type)
    {
        if(type==LogType.Error || type==LogType.Exception || message.StartsWith("Building "))
            Note(message);
    }
}
