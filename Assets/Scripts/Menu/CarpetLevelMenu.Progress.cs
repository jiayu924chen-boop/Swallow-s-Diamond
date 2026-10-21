using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class CarpetLevelMenu
{
    public static void AdvanceButtonProgress(int buttonIndex)
    {
        if (buttonIndex >= 0 && buttonIndex < buttonProgress.Length)
        {
            buttonProgress[buttonIndex]++;
            SaveProgress();
            RefreshChapterUnlockStates(true);
        }
    }

    public static bool CompleteButtonProgressAndTryGetNextLevel(int buttonIndex, out int nextLevel)
    {
        nextLevel = 0;
        if (buttonIndex < 0 || buttonIndex >= buttonProgress.Length)
        {
            return false;
        }

        int[] levels = GetConfiguredLevels(buttonIndex);
        if (levels.Length == 0)
        {
            return false;
        }

        int completedProgress = Mathf.Clamp(buttonProgress[buttonIndex], 0, levels.Length);
        if (completedProgress < levels.Length)
        {
            completedProgress++;
        }

        buttonProgress[buttonIndex] = completedProgress;
        SaveProgress();
        RefreshChapterUnlockStates(true);

        if (completedProgress >= levels.Length)
        {
            return false;
        }

        nextLevel = levels[completedProgress];
        return nextLevel > 0;
    }

    public static void ResetSavedProgress()
    {
        for (int i = 0; i < buttonProgress.Length; i++)
        {
            buttonProgress[i] = 0;
            PlayerPrefs.DeleteKey(ProgressKeyPrefix + i);
            chapterUnlockStates[i] = ChapterStateLocked;
            PlayerPrefs.SetInt(ChapterStateKeyPrefix + i, ChapterStateLocked);
            PlayerPrefs.DeleteKey(ChapterTransitionKeyPrefix + i);
        }
        PlayerPrefs.DeleteKey(FirstChapterUnlockedKey);
        PlayerPrefs.DeleteKey(ChapterFiveStatuePendingKey);
        PlayerPrefs.DeleteKey(ChapterFiveStatueCompletedKey);
        PlayerPrefs.DeleteKey(SwallowsEndingPendingKey);
        PlayerPrefs.DeleteKey(SwallowsEndingCompletedKey);
        GuildPopup.ResetConfirmedStates(ChapterButtonCount);
        PlayerPrefs.Save();
    }

    public static bool HasStartedGameProgress()
    {
        if (PlayerPrefs.GetInt(FirstChapterUnlockedKey, 0) != 0)
        {
            return true;
        }

        for (int i = 0; i < buttonProgress.Length; i++)
        {
            if (PlayerPrefs.GetInt(ProgressKeyPrefix + i, 0) > 0)
            {
                return true;
            }

            if (PlayerPrefs.GetInt(ChapterStateKeyPrefix + i, ChapterStateLocked) != ChapterStateLocked)
            {
                return true;
            }
        }

        return false;
    }

    private static void LoadProgress()
    {
        for (int i = 0; i < buttonProgress.Length; i++)
        {
            buttonProgress[i] = Mathf.Max(0, PlayerPrefs.GetInt(ProgressKeyPrefix + i, 0));
            int savedState = PlayerPrefs.GetInt(ChapterStateKeyPrefix + i, -1);
            chapterUnlockStates[i] = savedState >= 0
                ? Mathf.Clamp(savedState, ChapterStateLocked, ChapterStateFinished)
                : DeriveChapterUnlockState(i);
            PlayerPrefs.SetInt(ChapterStateKeyPrefix + i, chapterUnlockStates[i]);
        }
        if (chapterUnlockStates.Length > ChapterFiveIndex && chapterUnlockStates[ChapterFiveIndex] >= ChapterStateUnlocked)
        {
            PlayerPrefs.SetInt(ChapterFiveStatueCompletedKey, 1);
            PlayerPrefs.SetInt(ChapterFiveStatuePendingKey, 0);
        }
        RefreshChapterUnlockStates(false);
        PlayerPrefs.Save();
    }

    private static void SaveProgress()
    {
        for (int i = 0; i < buttonProgress.Length; i++)
        {
            PlayerPrefs.SetInt(ProgressKeyPrefix + i, Mathf.Max(0, buttonProgress[i]));
        }
        PlayerPrefs.Save();
    }

    private static int DeriveChapterUnlockState(int index)
    {
        if (index < 0 || index >= buttonProgress.Length)
        {
            return ChapterStateLocked;
        }

        int levelCount = GetConfiguredLevelCount(index);
        if (levelCount <= 0 || buttonProgress[index] >= levelCount)
        {
            return ChapterStateFinished;
        }
        if (index == 0)
        {
            bool firstChapterUnlocked = PlayerPrefs.GetInt(FirstChapterUnlockedKey, 0) != 0 || chapterUnlockStates[index] >= ChapterStateUnlocked;
            return firstChapterUnlocked ? ChapterStateUnlocked : ChapterStateLocked;
        }

        int previousLevelCount = GetConfiguredLevelCount(index - 1);
        if (index == ChapterFiveIndex && previousLevelCount > 0 && buttonProgress[index - 1] >= previousLevelCount && !IsChapterFiveStatueCompleted())
        {
            return ChapterStateLocked;
        }
        return previousLevelCount > 0 && buttonProgress[index - 1] >= previousLevelCount ? ChapterStateUnlocked : ChapterStateLocked;
    }

    private static int GetConfiguredLevelCount(int index)
    {
        return GetConfiguredLevels(index).Length;
    }

    private static int[] GetConfiguredLevels(int index)
    {
        CarpetLevelMenu menu = instance != null ? instance : FindObjectOfType<CarpetLevelMenu>();
        MenuButtonConfig config = menu != null ? menu.GetButtonConfig(index) : CreateDefaultButtonConfig(index);
        return config.levels == null ? Array.Empty<int>() : config.levels.Where(level => level > 0).ToArray();
    }

    public static bool TryGetEntryChapterIndexForLevel(int level, out int chapterIndex)
    {
        chapterIndex = -1;
        if (level <= 0)
        {
            return false;
        }

        for (int i = 0; i < ChapterButtonCount; i++)
        {
            int[] levels = GetConfiguredLevels(i);
            if (levels.Length > 0 && levels[0] == level)
            {
                chapterIndex = i;
                return true;
            }
        }

        return false;
    }

    private static void RefreshChapterUnlockStates(bool markTransitions)
    {
        MarkChapterFiveStatuePendingIfNeeded();
        MarkSwallowsEndingPendingIfNeeded();
        for (int i = 0; i < chapterUnlockStates.Length; i++)
        {
            SetChapterUnlockState(i, DeriveChapterUnlockState(i), markTransitions);
        }
        PlayerPrefs.Save();
    }

    private static void MarkChapterFiveStatuePendingIfNeeded()
    {
        if (ChapterFiveIndex >= chapterUnlockStates.Length || IsChapterFiveStatueCompleted())
        {
            return;
        }
        if (HasChapterFiveProgress())
        {
            ClearChapterFiveStatueGate();
            return;
        }

        int chapterFourLevelCount = GetConfiguredLevelCount(ChapterFourIndex);
        if (chapterFourLevelCount <= 0 || buttonProgress[ChapterFourIndex] < chapterFourLevelCount)
        {
            return;
        }

        if (chapterUnlockStates[ChapterFiveIndex] >= ChapterStateUnlocked)
        {
            return;
        }

        PlayerPrefs.SetInt(ChapterFiveStatuePendingKey, 1);
    }

    private static void ClearChapterFiveStatueGate()
    {
        PlayerPrefs.SetInt(ChapterFiveStatuePendingKey, 0);
        PlayerPrefs.SetInt(ChapterFiveStatueCompletedKey, 1);
        PlayerPrefs.Save();
    }

    private static bool HasChapterFiveProgress()
    {
        return ChapterFiveIndex < buttonProgress.Length && buttonProgress[ChapterFiveIndex] > 0;
    }

    private static bool IsChapterFiveStatuePending()
    {
        return PlayerPrefs.GetInt(ChapterFiveStatuePendingKey, 0) != 0;
    }

    private static bool IsChapterFiveStatueCompleted()
    {
        return PlayerPrefs.GetInt(ChapterFiveStatueCompletedKey, 0) != 0;
    }

    private static void MarkSwallowsEndingPendingIfNeeded()
    {
        if (ChapterFiveIndex >= buttonProgress.Length || IsSwallowsEndingCompleted())
        {
            return;
        }

        int chapterFiveLevelCount = GetConfiguredLevelCount(ChapterFiveIndex);
        if (chapterFiveLevelCount <= 0 || buttonProgress[ChapterFiveIndex] < chapterFiveLevelCount)
        {
            return;
        }

        PlayerPrefs.SetInt(SwallowsEndingPendingKey, 1);
    }

    private static bool IsSwallowsEndingPending()
    {
        return PlayerPrefs.GetInt(SwallowsEndingPendingKey, 0) != 0;
    }

    private static bool IsSwallowsEndingCompleted()
    {
        return PlayerPrefs.GetInt(SwallowsEndingCompletedKey, 0) != 0;
    }

    private static void SetChapterUnlockState(int index, int state, bool markTransition)
    {
        if (index < 0 || index >= chapterUnlockStates.Length)
        {
            return;
        }

        int nextState = Mathf.Clamp(state, ChapterStateLocked, ChapterStateFinished);
        int previousState = Mathf.Clamp(chapterUnlockStates[index], ChapterStateLocked, ChapterStateFinished);
        if (previousState == nextState)
        {
            return;
        }

        chapterUnlockStates[index] = nextState;
        PlayerPrefs.SetInt(ChapterStateKeyPrefix + index, nextState);

        if (!markTransition)
        {
            return;
        }

        if (previousState == ChapterStateLocked && nextState == ChapterStateUnlocked)
        {
            PlayerPrefs.SetInt(ChapterTransitionKeyPrefix + index, ChapterTransitionLockToUnlock);
        }
        else if (previousState == ChapterStateUnlocked && nextState == ChapterStateFinished && index != ChapterFiveIndex)
        {
            PlayerPrefs.SetInt(ChapterTransitionKeyPrefix + index, ChapterTransitionUnlockToFinish);
        }
    }

    private static int ConsumePendingChapterTransition(int index)
    {
        if (index < 0 || index >= ChapterButtonCount)
        {
            return ChapterTransitionNone;
        }

        string key = ChapterTransitionKeyPrefix + index;
        int transition = PlayerPrefs.GetInt(key, ChapterTransitionNone);
        if (transition != ChapterTransitionNone)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
        return transition;
    }

    private static void UnlockFirstChapter()
    {
        PlayerPrefs.SetInt(FirstChapterUnlockedKey, 1);
        SetChapterUnlockState(0, ChapterStateUnlocked, true);
        PlayerPrefs.Save();
    }

    private static bool GetBoolSetting(string key, bool defaultValue)
    {
        return PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) != 0;
    }

    private static void SetBoolSetting(string key, bool value)
    {
        PlayerPrefs.SetInt(key, value ? 1 : 0);
        PlayerPrefs.Save();
    }

    private static void ApplySoundSetting()
    {
        PlayerPrefs.SetInt(SoundKey, GetBoolSetting(SoundKey, true) ? 1 : 0);
        PlayerPrefs.Save();
        CarpetBgmPlayer.ApplySavedSetting();
    }
}
