using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public sealed class CarpetSceneTransitionRunner : MonoBehaviour
{
    public void SwitchTo(string sceneName, Action onComplete)
    {
        StopAllCoroutines();
        StartCoroutine(SwitchRoutine(sceneName, onComplete));
    }

    public void LoadLevelAdditive(string sceneName, Action onComplete)
    {
        StopAllCoroutines();
        StartCoroutine(LoadLevelAdditiveRoutine(sceneName, onComplete));
    }

    public void UnloadLevel(string sceneName, Action onComplete)
    {
        StopAllCoroutines();
        StartCoroutine(UnloadLevelRoutine(sceneName, onComplete));
    }

    private IEnumerator SwitchRoutine(string sceneName, Action onComplete)
    {
        ClearEventSystemSelection();
        yield return null;

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (operation == null)
        {
            Debug.LogError("Failed to start loading scene: " + sceneName);
            onComplete?.Invoke();
            yield break;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        ClearEventSystemSelection();
        yield return null;
        onComplete?.Invoke();
    }

    private IEnumerator LoadLevelAdditiveRoutine(string sceneName, Action onComplete)
    {
        ClearEventSystemSelection();
        SetSceneRootsActive(CarpetLevelFlow.MenuSceneName, false);
        yield return null;

        Scene existingScene = SceneManager.GetSceneByName(sceneName);
        if (existingScene.IsValid() && existingScene.isLoaded)
        {
            SceneManager.SetActiveScene(existingScene);
            ClearEventSystemSelection();
            yield return null;
            onComplete?.Invoke();
            yield break;
        }

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        if (operation == null)
        {
            Debug.LogError("Failed to start loading scene: " + sceneName);
            SetSceneRootsActive(CarpetLevelFlow.MenuSceneName, true);
            onComplete?.Invoke();
            yield break;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        Scene loadedScene = SceneManager.GetSceneByName(sceneName);
        if (loadedScene.IsValid() && loadedScene.isLoaded)
        {
            SceneManager.SetActiveScene(loadedScene);
        }

        ClearEventSystemSelection();
        yield return null;
        onComplete?.Invoke();
    }

    private IEnumerator UnloadLevelRoutine(string sceneName, Action onComplete)
    {
        ClearEventSystemSelection();
        yield return null;

        Scene menuScene = SceneManager.GetSceneByName(CarpetLevelFlow.MenuSceneName);
        if (!menuScene.IsValid() || !menuScene.isLoaded)
        {
            AsyncOperation menuOperation = SceneManager.LoadSceneAsync(CarpetLevelFlow.MenuSceneName, LoadSceneMode.Single);
            if (menuOperation == null)
            {
                Debug.LogError("Failed to start loading scene: " + CarpetLevelFlow.MenuSceneName);
                onComplete?.Invoke();
                yield break;
            }

            while (!menuOperation.isDone)
            {
                yield return null;
            }

            ClearEventSystemSelection();
            yield return null;
            onComplete?.Invoke();
            yield break;
        }

        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (scene.IsValid() && scene.isLoaded)
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                Debug.LogError("Failed to start unloading scene: " + sceneName);
            }
            else
            {
                while (!operation.isDone)
                {
                    yield return null;
                }
            }
        }

        menuScene = SceneManager.GetSceneByName(CarpetLevelFlow.MenuSceneName);
        if (menuScene.IsValid() && menuScene.isLoaded)
        {
            SceneManager.SetActiveScene(menuScene);
        }
        SetSceneRootsActive(CarpetLevelFlow.MenuSceneName, true);
        CarpetLevelMenu.RefreshMenuState();

        ClearEventSystemSelection();
        yield return null;
        onComplete?.Invoke();
    }

    private static void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private static void SetSceneRootsActive(string sceneName, bool active)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root != null && root.GetComponent<EventSystem>() == null)
            {
                root.SetActive(active);
            }
        }
    }
}
