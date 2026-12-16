using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public static class CarpetLevelFlow
{
    public const string IntroSceneName = "Intro";
    public const string MenuSceneName = "LevelSelectMenu";
    public const string GameSceneName = "Main";
    public const string EndingSceneName = "ENDING";

    private static CarpetSceneTransitionRunner runner;
    private static bool transitionInProgress;
    private static bool hasPendingMenuGuide;
    private static GuideTextType pendingMenuGuideType;

    public static int RequestedLevel { get; private set; }
    public static int RequestedButtonIndex { get; private set; } = -1;

    public static bool IsTransitioning => transitionInProgress;

    public static void RequestMenuGuide(GuideTextType guideType)
    {
        hasPendingMenuGuide = true;
        pendingMenuGuideType = guideType;
    }

    public static bool TryConsumePendingMenuGuide(out GuideTextType guideType)
    {
        guideType = pendingMenuGuideType;
        if (!hasPendingMenuGuide)
        {
            return false;
        }

        hasPendingMenuGuide = false;
        return true;
    }

    public static void EnterMenuFromIntro()
    {
        if (transitionInProgress)
        {
            return;
        }

        RequestedButtonIndex = -1;
        RequestedLevel = 0;
        LoadSceneDeferred(MenuSceneName);
    }

    public static void StartLevel(int buttonIndex, int level)
    {
        if (transitionInProgress)
        {
            return;
        }

        RequestedButtonIndex = buttonIndex;
        RequestedLevel = level;
        LoadLevelSceneDeferred(GameSceneName);
    }

    public static int ConsumeRequestedLevel()
    {
        int level = RequestedLevel;
        RequestedLevel = 0;
        return level;
    }

    public static void CompleteActiveLevelAndReturn()
    {
        if (transitionInProgress)
        {
            return;
        }

        if (RequestedButtonIndex >= 0)
        {
            CarpetLevelMenu.AdvanceButtonProgress(RequestedButtonIndex);
        }
        RequestedButtonIndex = -1;
        RequestedLevel = 0;
        UnloadLevelSceneDeferred(GameSceneName);
    }

    public static bool CompleteActiveLevelAndTryGetNextLevel(out int nextLevel)
    {
        nextLevel = 0;
        if (transitionInProgress)
        {
            return false;
        }

        if (RequestedButtonIndex >= 0 && CarpetLevelMenu.CompleteButtonProgressAndTryGetNextLevel(RequestedButtonIndex, out nextLevel))
        {
            return true;
        }

        RequestedButtonIndex = -1;
        RequestedLevel = 0;
        UnloadLevelSceneDeferred(GameSceneName);
        return false;
    }

    public static void ReturnToMenu()
    {
        if (transitionInProgress)
        {
            return;
        }

        RequestedButtonIndex = -1;
        RequestedLevel = 0;
        UnloadLevelSceneDeferred(GameSceneName);
    }

    public static void EnterEnding()
    {
        if (transitionInProgress)
        {
            return;
        }

        RequestedButtonIndex = -1;
        RequestedLevel = 0;
        LoadSceneDeferred(EndingSceneName);
    }

    public static void ResetGameAndReturnToIntro()
    {
        if (transitionInProgress) return;
        hasPendingMenuGuide = false;
        RequestedButtonIndex = -1;
        RequestedLevel = 0;
        CarpetLevelMenu.ResetSavedProgress();
        CarpetBgmPlayer.RestartFromBeginning();
        LoadSceneDeferred(IntroSceneName);
    }

    private static void LoadSceneDeferred(string sceneName)
    {
        transitionInProgress = true;
        GetRunner().SwitchTo(sceneName, () => transitionInProgress = false);
    }

    private static void LoadLevelSceneDeferred(string sceneName)
    {
        transitionInProgress = true;
        GetRunner().LoadLevelAdditive(sceneName, () => transitionInProgress = false);
    }

    private static void UnloadLevelSceneDeferred(string sceneName)
    {
        transitionInProgress = true;
        GetRunner().UnloadLevel(sceneName, () => transitionInProgress = false);
    }

    private static CarpetSceneTransitionRunner GetRunner()
    {
        if (runner != null)
        {
            return runner;
        }

        GameObject host = new GameObject("Carpet Scene Transition Runner");
        UnityEngine.Object.DontDestroyOnLoad(host);
        runner = host.AddComponent<CarpetSceneTransitionRunner>();
        return runner;
    }
}

