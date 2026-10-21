using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Batch integration check. Snapshots and restores every project PlayerPrefs key it may touch.</summary>
[InitializeOnLoad]
public static class DiamondPlayModeSmoke
{
    private const string Active = "DiamondSmoke.Active";
    private const string Snapshot = "DiamondSmoke.Prefs";
    private const string Stage = "DiamondSmoke.Stage";
    private const string Result = "DiamondSmoke.Result";
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Serializable] private sealed class Entry { public string key; public bool exists; public int value; }
    [Serializable] private sealed class Prefs { public List<Entry> entries = new List<Entry>(); }
    [Serializable] private sealed class Report { public bool passed; public string detail; public string[] checks; }

    static DiamondPlayModeSmoke()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnPlayState;
        Application.logMessageReceived += OnLog;
    }

    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Smoke check requires edit mode.");
        var keys = new List<string> {
            "carpet-menu-first-chapter-unlocked", "carpet-menu-chapter-five-statue-pending", "carpet-menu-chapter-five-statue-completed",
            "carpet-menu-swallows-ending-pending", "carpet-menu-swallows-ending-completed", "carpet-setting-sound", "carpet-setting-sfx", "carpet-setting-vibration"
        };
        for (int i = 0; i < 5; i++)
        {
            keys.Add("carpet-menu-progress-" + i);
            keys.Add("carpet-menu-chapter-state-" + i);
            keys.Add("carpet-menu-chapter-transition-" + i);
        }
        for (int i = 1; i <= 4; i++) keys.Add(GuildPopup.SaveKeyForIndex(i));
        Prefs prefs = new Prefs();
        foreach (string key in keys) prefs.entries.Add(new Entry { key = key, exists = PlayerPrefs.HasKey(key), value = PlayerPrefs.GetInt(key, 0) });
        SessionState.SetString(Snapshot, JsonUtility.ToJson(prefs));
        foreach (string key in keys) PlayerPrefs.DeleteKey(key);
        // Skip modal popups for this interaction check; their prefabs are checked separately.
        for (int i = 1; i <= 4; i++) PlayerPrefs.SetInt(GuildPopup.SaveKeyForIndex(i), 1);
        PlayerPrefs.Save();
        SessionState.SetBool(Active, true);
        SessionState.SetInt(Stage, 0);
        SessionState.SetString(Result, "");
        SessionState.SetFloat("DiamondSmoke.Start", (float)EditorApplication.timeSinceStartup);
        SessionState.SetFloat("DiamondSmoke.Next", 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Intro.unity");
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Active, false)) return;
        if (EditorApplication.timeSinceStartup - SessionState.GetFloat("DiamondSmoke.Start", 0) > 180)
        {
            Finish(false, "Timed out at stage " + SessionState.GetInt(Stage, 0));
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < SessionState.GetFloat("DiamondSmoke.Next", 0)) return;
        try
        {
            int stage = SessionState.GetInt(Stage, 0);
            switch (stage)
            {
                case 0:
                    IntroView intro = UnityEngine.Object.FindObjectOfType<IntroView>();
                    if (intro == null) return;
                    Require(intro.HasRequiredBindings, "Intro prefab bindings");
                    Require(intro.storyHint.font != null && intro.transitionText.font != null, "Intro prefab text fonts resolved");
                    Capture("intro");
                    intro.startButton.onClick.Invoke();
                    Require(intro.overlayLayer.gameObject.activeSelf, "Intro start button opens story");
                    // Exercise the same guide request as the end of the intro,
                    // while avoiding a video-duration dependency in this check.
                    CarpetLevelFlow.RequestMenuGuide(GuideTextType.StartGame);
                    CarpetLevelFlow.EnterMenuFromIntro();
                    Next(1);
                    break;
                case 1:
                    CarpetLevelMenu menu = UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>();
                    if (menu == null || CarpetLevelFlow.IsTransitioning) return;
                    Button[] buttons = (Button[])typeof(CarpetLevelMenu).GetField("chapterButtons", Fields).GetValue(menu);
                    Require(buttons.Length == 5 && buttons.All(button => button != null), "Five explicit chapter bindings");
                    Require(!buttons[0].interactable, "Fresh first chapter waits for the start guide");
                    GuideLayerController guide = menu.GetComponentInChildren<GuideLayerController>(true);
                    Require(guide != null, "Initial menu guide is present");
                    GuideDialogueConfig dialogue = (GuideDialogueConfig)Get(guide, "activeDialogue");
                    Require(dialogue != null && dialogue.lines != null && dialogue.lines.Length > 0, "Initial guide dialogue started");
                    Button next = (Button)Get(guide, "nextButton");
                    Require(next != null && next.interactable, "Initial guide next button is bound");
                    for (int line = 0; line < dialogue.lines.Length; line++) next.onClick.Invoke();
                    Require(PlayerPrefs.GetInt("carpet-menu-first-chapter-unlocked", 0) == 1, "Guide completion unlocks first chapter");
                    Require(buttons[0].interactable && buttons.Skip(1).All(button => !button.interactable), "Only first chapter is open");
                    // Let the authored unlock transition advance before checking
                    // the settled visual state or taking a preview.
                    Next(10, 1.5f);
                    break;
                case 10:
                    CarpetLevelMenu settledMenu = UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>();
                    Require(settledMenu != null, "Menu remains active after guide unlock");
                    Button[] settledButtons = (Button[])typeof(CarpetLevelMenu).GetField("chapterButtons", Fields).GetValue(settledMenu);
                    ChapterButtonStateController chapterView = settledButtons[0].GetComponent<ChapterButtonStateController>();
                    Require(chapterView != null && chapterView.CurrentState == ChapterButtonState.Unlock, "First chapter has authored unlocked state");
                    Require(settledButtons[0].gameObject.activeInHierarchy && settledButtons[0].transform.lossyScale.sqrMagnitude > 0.01f, "First chapter visual is active");
                    Animator chapterAnimator = settledButtons[0].GetComponent<Animator>();
                    Require(chapterAnimator != null && chapterAnimator.GetCurrentAnimatorStateInfo(0).IsName("Unlock"), "Chapter Animator settles in Unlock without being interrupted");
                    GameObject unlockedVisual = (GameObject)Get(chapterView, "unlockState");
                    Image unlockedImage = unlockedVisual.GetComponent<Image>();
                    Require(unlockedVisual.activeInHierarchy && unlockedImage != null && unlockedImage.sprite != null && unlockedImage.color.a > 0.9f && unlockedImage.fillAmount > 0.99f, "Unlocked chapter artwork is fully visible");
                    Capture("menu");
                    settledButtons[0].onClick.Invoke();
                    Require(CarpetLevelFlow.IsTransitioning, "First chapter button starts gameplay");
                    Next(2);
                    break;
                case 2:
                    CarpetGridGame game = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if (game == null || CarpetLevelFlow.IsTransitioning) return;
                    GameHudView hud = game.GetComponentInChildren<GameHudView>();
                    Require(hud != null && hud.HasRequiredBindings, "Gameplay native HUD");
                    object state = typeof(CarpetGridGame).GetField("state", Fields).GetValue(game);
                    Require((int)Get(state, "currentLevel") == 1, "Resources level 1 loaded");
                    Require(hud.BoardContent.childCount == 15, "Five by three board rendered");
                    Capture("gameplay");
                    Set(state, "activeId", 1);
                    Set(state, "dragging", true);
                    MethodInfo move = typeof(CarpetGridGame).GetMethod("MoveActiveTo", Fields);
                    for (int row = 1; row <= 4; row++) move.Invoke(game, new object[] { row, 1 });
                    Require((bool)Get(state, "victory"), "Level 1 moves reach victory");
                    Next(3, 2.5f);
                    break;
                case 3:
                    CarpetGridGame nextGame = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if (nextGame == null) return;
                    object nextState = typeof(CarpetGridGame).GetField("state", Fields).GetValue(nextGame);
                    if ((int)Get(nextState, "currentLevel") != 2) return;
                    Require(PlayerPrefs.GetInt("carpet-menu-progress-0", 0) == 1, "Chapter progression recorded");
                    GameHudView nextHud = nextGame.GetComponentInChildren<GameHudView>();
                    object piece = GetCarpet(nextState, 1);
                    Require((int)Get(piece, "row") == 4 && (int)Get(piece, "col") == 4 && (int)Get(piece, "length") == 6, "Level 2 starts in its authored state");
                    Set(nextState, "activeId", 1);
                    Set(nextState, "dragging", true);
                    typeof(CarpetGridGame).GetMethod("MoveActiveTo", Fields).Invoke(nextGame, new object[] { 3, 4 });
                    Require((int)Get(piece, "row") == 3 && (int)Get(piece, "length") == 5, "Level 2 board changes before restart");
                    Button restart = (Button)typeof(GameHudView).GetField("restartButton", Fields).GetValue(nextHud);
                    restart.onClick.Invoke();
                    Require((int)Get(nextState, "currentLevel") == 2, "Restart keeps active level");
                    Require(!(bool)Get(nextState, "victory"), "Restart clears victory");
                    object resetPiece = GetCarpet(nextState, 1);
                    Require((int)Get(resetPiece, "row") == 4 && (int)Get(resetPiece, "col") == 4 && (int)Get(resetPiece, "length") == 6, "Restart restores the authored board");
                    Require(((ICollection)Get(resetPiece, "history")).Count == 0, "Restart clears movement history");
                    Require(PlayerPrefs.GetInt("carpet-menu-progress-0", 0) == 1, "Restart preserves chapter progress at one completed level");
                    Button back = (Button)typeof(GameHudView).GetField("backButton", Fields).GetValue(nextHud);
                    back.onClick.Invoke();
                    Next(4);
                    break;
                case 4:
                    if (CarpetLevelFlow.IsTransitioning || UnityEngine.Object.FindObjectOfType<CarpetGridGame>() != null) return;
                    Require(UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>() != null, "Menu restored after additive gameplay unload");
                    Require(SceneManager.GetActiveScene().name == CarpetLevelFlow.MenuSceneName, "Menu scene active");
                    Require(PlayerPrefs.GetInt("carpet-menu-progress-0", 0) == 1, "Returning to menu preserves chapter progress");
                    CarpetLevelMenu resumedMenu = UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>();
                    Button[] resumedButtons = (Button[])Get(resumedMenu, "chapterButtons");
                    Require(resumedButtons[0].interactable, "Partially completed first chapter remains open");
                    resumedButtons[0].onClick.Invoke();
                    Require(CarpetLevelFlow.IsTransitioning, "Chapter button resumes saved progress");
                    Next(5);
                    break;
                case 5:
                    CarpetGridGame resumedGame = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if (resumedGame == null || CarpetLevelFlow.IsTransitioning) return;
                    object resumedState = Get(resumedGame, "state");
                    Require((int)Get(resumedState, "currentLevel") == 2, "Reopening first chapter resumes level 2");
                    Require(PlayerPrefs.GetInt("carpet-menu-progress-0", 0) == 1, "Reopening a chapter does not advance progress");
                    GameHudView resumedHud = resumedGame.GetComponentInChildren<GameHudView>();
                    ((Button)Get(resumedHud, "backButton")).onClick.Invoke();
                    Next(6);
                    break;
                case 6:
                    if (CarpetLevelFlow.IsTransitioning || UnityEngine.Object.FindObjectOfType<CarpetGridGame>() != null) return;
                    Require(UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>() != null, "Menu restored after resumed gameplay");
                    Require(PlayerPrefs.GetInt("carpet-menu-progress-0", 0) == 1, "Second return preserves chapter progress");
                    CarpetLevelFlow.EnterEnding();
                    Next(7);
                    break;
                case 7:
                    if (CarpetLevelFlow.IsTransitioning || SceneManager.GetActiveScene().name != CarpetLevelFlow.EndingSceneName) return;
                    Require(UnityEngine.Object.FindObjectOfType<EndingSceneActions>() != null, "Ending scene controller");
                    Require(UnityEngine.Object.FindObjectsOfType<AudioManager>().Length == 1, "Single persistent audio manager");
                    Finish(true, "Intro → guide unlock → chapter button → level 1 victory → level 2 move/restart → menu → resume level 2 → menu → ending passed.");
                    break;
            }
        }
        catch (Exception error)
        {
            Finish(false, error.ToString());
        }
    }

    private static object Get(object value, string name) => value.GetType().GetField(name, Fields).GetValue(value);
    private static object GetCarpet(object state, int id) => ((IEnumerable)Get(state, "carpets")).Cast<object>().Single(piece => (int)Get(piece, "id") == id);
    private static void Set(object value, string name, object fieldValue) => value.GetType().GetField(name, Fields).SetValue(value, fieldValue);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); Debug.Log("SMOKE: " + message); }
    private static void Next(int stage, float delay = 0.5f) { SessionState.SetInt(Stage, stage); SessionState.SetFloat("DiamondSmoke.Next", (float)EditorApplication.timeSinceStartup + delay); }

    private static void Finish(bool passed, string detail)
    {
        if (!string.IsNullOrEmpty(SessionState.GetString(Result, ""))) return;
        SessionState.SetString(Result, JsonUtility.ToJson(new Report { passed = passed, detail = detail, checks = new[] { "native view bindings and fonts", "initial guide unlock", "chapter button entry", "level loading", "movement and victory", "chapter progress", "restart restores board and preserves progress", "chapter resume", "additive unload", "ending", "audio lifecycle" } }, true));
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        else Complete();
    }

    private static void OnLog(string message, string stack, LogType type)
    {
        if (SessionState.GetBool(Active, false) && (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)) Finish(false, message + "\n" + stack);
    }

    private static void OnPlayState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Active, false)) Complete();
    }

    private static void Complete()
    {
        Prefs prefs = JsonUtility.FromJson<Prefs>(SessionState.GetString(Snapshot, "{}"));
        if (prefs != null) foreach (Entry entry in prefs.entries)
        {
            if (entry.exists) PlayerPrefs.SetInt(entry.key, entry.value); else PlayerPrefs.DeleteKey(entry.key);
        }
        PlayerPrefs.Save();
        string result = SessionState.GetString(Result, "");
        if (string.IsNullOrEmpty(result)) result = JsonUtility.ToJson(new Report { passed = false, detail = "Play mode exited unexpectedly." });
        SessionState.SetBool(Active, false);
        Directory.CreateDirectory("Logs/Validation");
        File.WriteAllText("Logs/Validation/play-smoke.json", result);
        Report report = JsonUtility.FromJson<Report>(result);
        Debug.Log("DIAMOND PLAY SMOKE: " + result);
        EditorApplication.Exit(report.passed ? 0 : 1);
    }

    private static void Capture(string name)
    {
        Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>().Where(canvas => canvas.isRootCanvas).ToArray();
        GameObject host = new GameObject("Validation Preview Camera");
        Camera camera = host.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.transform.position = new Vector3(0, 0, -10);
        camera.orthographic = true;
        RenderTexture texture = new RenderTexture(540, 960, 24);
        camera.targetTexture = texture;
        RenderTexture previous = RenderTexture.active;
        var modes = canvases.Select(canvas => canvas.renderMode).ToArray();
        var cameras = canvases.Select(canvas => canvas.worldCamera).ToArray();
        var distances = canvases.Select(canvas => canvas.planeDistance).ToArray();
        Texture2D image = null;
        try
        {
            foreach (Canvas canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5; }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = texture;
            image = new Texture2D(540, 960, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
            image.Apply();
            Directory.CreateDirectory("Logs/Validation");
            File.WriteAllBytes("Logs/Validation/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance = distances[i]; }
            RenderTexture.active = previous;
            camera.targetTexture = null;
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(host);
            Canvas.ForceUpdateCanvases();
        }
    }
}
