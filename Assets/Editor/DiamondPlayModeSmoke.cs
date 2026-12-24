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
using UnityEngine.EventSystems;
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

    private const string PreviousScene = "DiamondSmoke.PreviousScene";

    [MenuItem("Tools/Swallow Diamond/Validate Campaign %#&F8")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Smoke check requires edit mode.");
        var scene = SceneManager.GetActiveScene();
        if (!Application.isBatchMode && (SceneManager.sceneCount != 1 || scene.isDirty || string.IsNullOrEmpty(scene.path)
            || PrefabStageUtility.GetCurrentPrefabStage() != null))
            throw new InvalidOperationException("Open one saved, clean scene before running campaign validation.");
        SessionState.SetString(PreviousScene, scene.path);
        GameplayRegressionChecks.RunAll();
        DiamondProjectValidation.ValidateAssets();
        Directory.CreateDirectory("Logs/Validation");
        File.WriteAllText("Logs/Validation/play-smoke.json", "{\"passed\":false,\"detail\":\"Running\"}");
        var keys = new List<string> {
            "carpet-menu-first-chapter-unlocked", "carpet-menu-chapter-five-statue-pending", "carpet-menu-chapter-five-statue-completed",
            "carpet-menu-swallows-ending-pending", "carpet-menu-swallows-ending-completed", "carpet-setting-sound", "carpet-setting-sfx", "carpet-setting-vibration", "diamond-language", "diamond-garden"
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
        SessionState.SetString("DiamondSmoke.Id",Guid.NewGuid().ToString("N"));
        SessionState.SetBool(Active, true);
        SessionState.SetInt(Stage, 0);
        SessionState.SetString(Result, "");
        SessionState.SetFloat("DiamondSmoke.Start", (float)EditorApplication.timeSinceStartup);
        SessionState.SetFloat("DiamondSmoke.Next", 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Intro.unity");
        EditorApplication.isPlaying = true;
    }

    private static void Click(string label)
    {
        Button b=UnityEngine.Object.FindObjectsOfType<Button>().Where(x=>x.name=="Action."+label && x.interactable)
            .OrderByDescending(x=>x.GetComponentInParent<Canvas>().sortingOrder).First();
        b.onClick.Invoke();
    }
    private static string TestPath => Path.GetFullPath("Temp/DiamondSmoke-"+SessionState.GetString("DiamondSmoke.Id","")+".save");

    private static void Tick()
    {
        if (!SessionState.GetBool(Active, false)) return;
        Journey.TestPath=TestPath;
        if (EditorApplication.timeSinceStartup - SessionState.GetFloat("DiamondSmoke.Start", 0) > 180)
        {
            Finish(false, "Timed out at stage " + SessionState.GetInt(Stage, 0));
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < SessionState.GetFloat("DiamondSmoke.Next", 0)) return;
        try
        {
            int stage = SessionState.GetInt(Stage, 0);
            // Editor wall time advances even if gameplay pauses when the editor loses focus.
            if (stage==12 || stage==14 || stage==16)
            {
                var settling=UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                if (!settling || !(bool)Get(settling,"settled")) return;
            }
            switch (stage)
            {
                case 0:
                    if(UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>()==null || CarpetLevelFlow.IsTransitioning)return;
                    Require(!Journey.Started,"Fresh campaign");
                    Capture("menu"); Capture("home-hd",1080,1920);
                    CheckHomeMotion();
                    Click("设置");
                    Capture("settings");
                    Click("语言    简体中文"); Click("English");
                    Require(JourneyText.English,"English language choice saved");
                    Capture("english");
                    Click("语言    English"); Click("简体中文");
                    Require(!JourneyText.English,"Chinese language choice saved");
                    var music = UnityEngine.Object.FindObjectsOfType<Button>().Single(b => b.name=="Option.sound");
                    music.onClick.Invoke();
                    Require(PlayerPrefs.GetInt("carpet-setting-sound",1)==0,"Music switch muted");
                    UnityEngine.Object.FindObjectsOfType<Button>().Single(b => b.name=="Option.sound").onClick.Invoke();
                    Click(""); Click("开始游戏"); Next(2); break;
                case 2:
                    CarpetGridGame game = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if (game == null || CarpetLevelFlow.IsTransitioning) return;
                    GameHudView hud = game.GetComponentInChildren<GameHudView>();
                    Require(hud != null && hud.HasRequiredBindings, "Gameplay native HUD");
                    object state = typeof(CarpetGridGame).GetField("state", Fields).GetValue(game);
                    Require((int)Get(state, "currentLevel") == 1, "Resources level 1 loaded");
                    Require(hud.BoardContent.childCount == 15, "Five by three board rendered");
                    Capture("guide");
                    Click("下一步"); Click("下一步"); Click("下一步");
                    Require(Journey.Step==3,"Spotlight reaches first move");
                    Click("跳过引导");
                    Capture("gameplay");
                    Capture("gameplay-reference-size", 1080, 1920);
                    Texture2D word = ((Image)Get(hud, "levelWord")).sprite.texture;
                    Debug.Log($"HUD title: {word.width} x {word.height}, {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(word)} runtime bytes");
                    CheckLargeBoard(game, hud.BoardContent);
                    Next(11);
                    break;
                case 11:
                    CarpetGridGame dragGame = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    object dragState = Get(dragGame, "state");
                    DragFirstLevel(dragGame.GetComponentInChildren<GameHudView>().BoardContent, dragState);
                    Require((bool)Get(dragState, "victory"), "Level 1 moves reach victory");
                    Next(12,.4f); break;
                case 12:
                    Require(Journey.Done==1,"First clear saved");
                    Require(!UnityEngine.Object.FindObjectsOfType<Button>().Any(b=>b.name=="Action.撤回"),"HUD hidden at settlement");
                    Capture("settlement"); Click("下一关"); Next(3); break;
                case 3:
                    CarpetGridGame nextGame = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if (nextGame == null) return;
                    object nextState = typeof(CarpetGridGame).GetField("state", Fields).GetValue(nextGame);
                    if ((int)Get(nextState, "currentLevel") != 2) return;
                    Require(Journey.Done == 1, "Chapter progression recorded");
                    GameHudView nextHud = nextGame.GetComponentInChildren<GameHudView>();
                    var switchLevel=typeof(CarpetGridGame).GetMethod("LoadLevel",Fields);
                    switchLevel.Invoke(nextGame,new object[]{3});
                    Next(18);
                    break;
                case 18:
                    var testGame=UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    CheckColorProgress(testGame,testGame.GetComponentInChildren<GameHudView>().BoardContent);
                    Next(20,1.5f);
                    break;
                case 20:
                    FinishColorProgress(UnityEngine.Object.FindObjectOfType<CarpetGridGame>());
                    Next(19);
                    break;
                case 19:
                    nextGame=UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    nextState=Get(nextGame,"state");
                    nextHud=nextGame.GetComponentInChildren<GameHudView>();
                    CheckColorSelection(nextGame,nextHud.BoardContent);
                    object piece = GetCarpet(nextState, 1);
                    Require((int)Get(piece, "row") == 4 && (int)Get(piece, "col") == 4 && (int)Get(piece, "length") == 6, "Level 2 starts in its authored state");
                    using (var mouse = new BoardMouse(nextHud.BoardContent))
                    {
                        mouse.Point(4, 4, down: true);
                        mouse.Point(0, 4);
                        Require((int)Get(piece, "row") == 1 && (int)Get(piece, "length") == 3,
                            "Fast drag stops at the blocking diamond");
                        mouse.Point(1, 3);
                        Require((int)Get(piece, "col") == 3, "A blocked drag can immediately turn");
                        mouse.Point(1, 4);
                        mouse.Point(3, 4, up: true);
                    }
                    Require((int)Get(piece, "row") == 3 && (int)Get(piece, "length") == 5,
                        "Level 2 backtracking before restart");
                    Next(13); break;
                case 13:
                    var current=UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    object currentState=Get(current,"state");
                    CheckGarden(current);
                    Click("撤回");
                    current.GetType().GetMethod("RenderBoard",Fields).Invoke(current,null);
                    Require(current.GetComponentInChildren<GameHudView>().BoardContent.GetComponentsInChildren<RectTransform>().Count(t=>t.name=="Grass #1")==1,
                        "Undo keeps the starting tile");
                    Require(current.GetComponentInChildren<GameHudView>().BoardContent.GetComponentsInChildren<GardenSprigs>().Count(g=>g.Reversing)==1,
                        "Undo reverses growth on the vacated tile");
                    Click(""); Click("继续游戏");
                    Require(FlowPanel.GardenEnabled,"Spirit mode stays active");
                    Require((int)Get(GetCarpet(currentState,1),"row")==4,"One undo restores whole gesture");
                    Click("重开"); Click("重开");
                    Require((int)Get(currentState,"currentLevel")==2 && Journey.Done==1,"Restart preserves progress");
                    Click(""); Capture("pause"); Click("退出本关"); Click("退出");
                    Next(4);
                    break;
                case 4:
                    if (CarpetLevelFlow.IsTransitioning || UnityEngine.Object.FindObjectOfType<CarpetGridGame>() != null) return;
                    Require(UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>() != null, "Menu restored after additive gameplay unload");
                    Require(SceneManager.GetActiveScene().name == CarpetLevelFlow.MenuSceneName, "Menu scene active");
                    Require(Journey.Done == 1, "Returning to menu preserves chapter progress");
                    Click("设置"); Click("语言    简体中文"); Click("English"); Click("");
                    Click("继续游戏");
                    Next(5);
                    break;
                case 5:
                    CarpetGridGame resumedGame = UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if (resumedGame == null || CarpetLevelFlow.IsTransitioning) return;
                    object resumedState = Get(resumedGame, "state");
                    Require((int)Get(resumedState, "currentLevel") == 2, "Reopening first chapter resumes level 2");
                    Require(Journey.Done == 1, "Reopening a chapter does not advance progress");
                    Capture("hud-en");
                    Require(resumedGame.GetComponentInChildren<GameHudView>() &&
                        ((ColorProgressPanel)Get(resumedGame,"progressPanel")).List.GetComponentsInChildren<Text>()
                        .Any(t=>t.text=="moves left"),"English remaining moves");
                    Click("已完成"); Capture("hud-progress-en"); Click("已完成");
                    Click(""); Capture("hud-pause-en"); Click("继续游戏");
                    GameHudView resumedHud = resumedGame.GetComponentInChildren<GameHudView>();
                    using (var mouse = new BoardMouse(resumedHud.BoardContent))
                    {
                        mouse.Drag((4, 4), (4, 3), (3, 3), (3, 4), (2, 4), (2, 3), (1, 3));
                        mouse.Drag((0, 0), (0, 1), (1, 1), (1, 0), (2, 0), (2, 1), (3, 1));
                        mouse.Drag((0, 4), (0, 2), (4, 2));
                    }
                    Require((bool)Get(resumedState, "victory"), "Level 2 solved through pointer input");
                    Next(14,.4f); break;
                case 14:
                    Click("返回主界面"); Next(6); break;
                case 6:
                    if (CarpetLevelFlow.IsTransitioning || UnityEngine.Object.FindObjectOfType<CarpetGridGame>() != null) return;
                    Require(UnityEngine.Object.FindObjectOfType<CarpetLevelMenu>() != null, "Menu restored after resumed gameplay");
                    Require(Journey.Done == 2, "Two levels completed");
                    Click("设置"); Click("语言    English"); Click("简体中文"); Click("");
                    Capture("saved-menu");
                    var resume=UnityEngine.Object.FindObjectsOfType<Button>().Single(b=>b.name=="Action.继续游戏");
                    var start=UnityEngine.Object.FindObjectsOfType<Button>().Single(b=>b.name=="Action.开始游戏");
                    Require(resume.image.rectTransform.rect.size==start.image.rectTransform.rect.size,"Equal home actions");
                    Require(resume.GetComponentInChildren<Text>().text.Replace(" ","")=="继续游戏","Continue caption without level");
                    Require(resume.GetComponentsInChildren<Text>().Any(t=>t.text=="第 3 关"),"Continue shows current level");
                    Click("设置"); Click("语言    简体中文"); Click("English"); Click("");
                    Capture("dusk-home-en");
                    Click("选择关卡"); Capture("dusk-picker-en");
                    Require(UnityEngine.Object.FindObjectsOfType<Text>().Any(t=>t.text=="Play Level 3"),"English current level");
                    Click(""); Click("教程"); Capture("dusk-lessons-en");
                    Click("Lesson.0"); Capture("dusk-lesson-en"); Click("下一步"); Click("完成"); Click("");
                    Click("设置"); Click("语言    English"); Click("简体中文"); Click("");
                    Click("教程"); Capture("lessons"); Click("Lesson.0"); Click("重播"); Click("下一步"); Click("完成");
                    Require(Journey.Done==2,"Tutorial leaves the campaign unchanged");
                    Click(""); Click("开始游戏"); Capture("overwrite"); Click("取消");
                    Require(Journey.Done==2,"Cancelling overwrite leaves both clears intact");
                    Click("选择关卡"); Click("1  ✓"); Click("游玩第 1 关");
                    Next(15);
                    break;
                case 15:
                    var replay=UnityEngine.Object.FindObjectOfType<CarpetGridGame>();
                    if(!replay || CarpetLevelFlow.IsTransitioning)return;
                    Require(Journey.Replay && !(bool)Get(replay,"showingGuide"),"Replay bypasses guide");
                    Click(""); Click("继续游戏");
                    var replayBoard=replay.GetComponentInChildren<GameHudView>().BoardContent;
                    var drawReplay=replay.GetType().GetMethod("RenderBoard",Fields);
                    drawReplay.Invoke(replay,null);
                    Canvas.ForceUpdateCanvases();
                    DragFirstLevel(replayBoard,Get(replay,"state"));
                    drawReplay.Invoke(replay,null);
                    var nestCell=replayBoard.GetComponentInChildren<GardenNest>().transform.parent;
                    Require(!nestCell.GetComponentInChildren<GardenSprigs>() &&
                        !nestCell.GetComponentsInChildren<Image>().Any(i=>i.sprite && i.sprite.name=="Grass"),
                        "Final tile keeps only the flower under the spirit");
                    Require(replayBoard.GetComponentsInChildren<GardenSprigs>().Length==4,
                        "The four preceding tiles retain grass");
                    Next(16,.4f);
                    break;
                case 16:
                    Require(Journey.Done==2,"Replay does not advance progress");
                    Click("返回选关"); Next(17);
                    break;
                case 17:
                    if(CarpetLevelFlow.IsTransitioning || UnityEngine.Object.FindObjectOfType<CarpetGridGame>())return;
                    Require(UnityEngine.Object.FindObjectsOfType<Button>().Any(b=>b.name=="Action.游玩第 1 关"),"Picker selection retained");
                    Capture("picker");
                    Click("");
                    Require(Journey.Save(Journey.Last,4,3,3),"Seed cleared campaign in test slot");
                    CarpetLevelMenu.RefreshMenuState();
                    Click("已全部通关");
                    Require(UnityEngine.Object.FindObjectsOfType<Button>().Any(b=>b.name=="Action.游玩第 13 关"),"Final stage selected");
                    CarpetLevelFlow.EnterEnding();
                    Next(7);
                    break;
                case 7:
                    if (CarpetLevelFlow.IsTransitioning || SceneManager.GetActiveScene().name != CarpetLevelFlow.EndingSceneName) return;
                    Require(UnityEngine.Object.FindObjectOfType<EndingSceneActions>() != null, "Ending scene controller");
                    Require(UnityEngine.Object.FindObjectsOfType<AudioManager>().Length == 1, "Single persistent audio manager");
                    Finish(true, "Campaign smoke passed.");
                    break;
            }
        }
        catch (Exception error)
        {
            Finish(false, error.ToString());
        }
    }

    private sealed class BoardMouse : IDisposable
    {
        private readonly RectTransform board;
        private readonly int columns;
        private readonly StandaloneInputModule module;
        private readonly BaseInput originalInput;
        private readonly DiamondSmokePointerInput input;
        private readonly Action processMouse;

        public BoardMouse(RectTransform board)
        {
            Canvas.ForceUpdateCanvases();
            this.board = board;
            columns = board.GetComponent<GridLayoutGroup>().constraintCount;
            module = EventSystem.current.GetComponent<StandaloneInputModule>();
            processMouse = (Action)Delegate.CreateDelegate(typeof(Action), module,
                typeof(StandaloneInputModule).GetMethod("ProcessMouseEvent", Fields, null, Type.EmptyTypes, null));
            originalInput = module.inputOverride;
            input = module.gameObject.AddComponent<DiamondSmokePointerInput>();
            module.inputOverride = input;
        }

        public void Point(int row, int col, bool down = false, bool up = false, float offset = 0)
        {
            RectTransform cell = (RectTransform)board.GetChild(row * columns + col);
            input.position = RectTransformUtility.WorldToScreenPoint(null, cell.TransformPoint(cell.rect.center))
                + Vector2.right * offset;
            input.pressed = down;
            input.released = up;
            processMouse();

        }

        public void Drag(params (int row, int col)[] path)
        {
            for (int i = 0; i < path.Length; i++)
                Point(path[i].row, path[i].col, down: i == 0, up: i == path.Length - 1);
        }

        public void Dispose()
        {
            module.inputOverride = originalInput;
            UnityEngine.Object.Destroy(input);
        }
    }

    private static void DragFirstLevel(RectTransform board, object state)
    {
        using (var mouse = new BoardMouse(board))
        {
            object piece = GetCarpet(state, 1);
            mouse.Point(0, 1, down: true);
            mouse.Point(0, 1, offset: EventSystem.current.pixelDragThreshold + 1);
            Require((bool)Get(state, "pointerDown"), "Crossing drag threshold keeps the diamond selected");
            var otherPointer = new PointerEventData(EventSystem.current) { pointerId = 2, position = Vector2.one };
            var game = board.GetComponentInParent<CarpetGridGame>();
            if ((bool)Get(game, "gardenBoard"))
            {
                var render = game.GetType().GetMethod("RenderBoard", Fields);
                render.Invoke(game, null);
                var held = (RectTransform)board.GetChild(1).Find("Carpet #1");
                var before = RectTransformUtility.WorldToScreenPoint(null, held.position);
                mouse.Point(0, 1, offset: EventSystem.current.pixelDragThreshold + 5);
                var after = RectTransformUtility.WorldToScreenPoint(null, held.position);
                Require(Mathf.Abs(after.x - before.x - 4f) < .5f && (int)Get(piece, "row") == 0,
                    "Held spirit follows a small pointer delta without committing a step");
            }
            game.OnCellDrag(2, 1, otherPointer);
            game.OnCellPointerUp(otherPointer);
            Require((bool)Get(state, "pointerDown") && (int)Get(piece, "row") == 0,
                "Another pointer cannot redirect or release an active gesture");
            mouse.Point(1, 1);
            Require((int)Get(piece, "row") == 1, "Dragging into the next cell moves the diamond");
            mouse.Point(1, 1, up: true);
            mouse.Point(2, 1);
            Require(!(bool)Get(state, "pointerDown") && (int)Get(piece, "row") == 1,
                "Release stops movement");
            mouse.Point(1, 1, down: true);
            mouse.Point(0, 1);
            Require((int)Get(piece, "row") == 0, "Second drag retracts the path");
            mouse.Point(3, 1);
            mouse.Point(3, 1, up: true);
            Require((int)Get(piece, "row") == 3 && (int)Get(piece, "length") == 1,
                "A fast three-cell swipe counts every crossed cell before release");
            mouse.Drag((3, 1), (0, 1));
            Require((int)Get(piece, "length") == 4, "A swipe sampled only at press and release restores all steps");
            mouse.Drag((0, 1), (1, 1), (2, 1));
            Require((int)Get(piece, "row") == 2, "A final cell reported only on release is honored");
            mouse.Drag((2, 1), (3, 1), (4, 1));
        }
    }

    private static void CheckGarden(CarpetGridGame game)
    {
        Click(""); Click("继续游戏");
        game.GetType().GetMethod("RenderBoard",Fields).Invoke(game,null);
        var board=game.GetComponentInChildren<GameHudView>().BoardContent;
        var images=board.GetComponentsInChildren<Image>();
        Require(board.GetComponentsInChildren<SpiritAnimator>().Length==3,"Garden uses animated spirits");
        Require(FlowPanel.GardenEnabled && images.Count(i=>i.sprite && i.sprite.name=="Spirit")==3,
            "Garden renders three spirits");
        Require(images.Count(i=>i.enabled && i.sprite && i.sprite.name=="FlowerNest")==3 &&
            !images.Any(i=>i.enabled && i.sprite && i.sprite.name=="NestDone"),"Three vacant flower nests");
        Require(images.Count(i=>i.sprite && i.sprite.name=="Grass")==4,
            "Garden keeps the existing path after backtracking");
        Require((int)Get(GetCarpet(Get(game,"state"),1),"length")==5,"Switch preserves moves");
        Capture("garden");
    }

    private static void CheckHomeMotion()
    {
        var layers=UnityEngine.Object.FindObjectsOfType<Animation>();
        foreach (var name in new[]{"Moonlight","Far clouds","Twinkle 0","Gold glint","Diamond glow","Diamond sparkle",
            "Meadow wind","Wing light","Firefly","Window light","Lantern light"})
        {
            var player=layers.First(a=>a.name==name);
            var clip=player.clip;
            Require(clip && clip.legacy && clip.length>0 && player.isPlaying,"Playing "+name);
            var rect=(RectTransform)player.transform;
            var alpha=player.GetComponent<CanvasGroup>();
            clip.SampleAnimation(player.gameObject,0);
            var position=rect.anchorMin;
            var rotation=rect.localRotation;
            float light=alpha.alpha;
            float sample = name=="Wing light" ? 2.42f : name=="Lantern light" ? 5.9f : 2.9f;
            clip.SampleAnimation(player.gameObject,(name=="Twinkle 0" || name=="Diamond sparkle")?.32f:sample);
            Require(position!=rect.anchorMin || Quaternion.Angle(rotation,rect.localRotation)>.1f ||
                Mathf.Abs(alpha.alpha-light)>.05f,"Animated pose for "+name);
        }
        var home=UnityEngine.Object.FindObjectOfType<HomeScenery>();
        var face=layers.First(a=>a.name=="Spirit expressions");
        Require(face.isPlaying && face.clip.legacy,"Playing title expressions");
        var leftWing=face.transform.Find("Left wing");
        var rightWing=face.transform.Find("Right wing");
        home.SamplePose(1.5);
        Require(Mathf.DeltaAngle(0,leftWing.localEulerAngles.z)<-10 &&
                Mathf.DeltaAngle(0,rightWing.localEulerAngles.z)>0,"Spirit lifts wings while looking left");
        Require(face.transform.Find("Gaze").GetComponent<RectTransform>().anchorMin.x<0,"Spirit looks left");
        home.SamplePose(10.4);
        Require(face.transform.Find("Pout/Mouth area/Mouth").GetComponent<RectTransform>().anchorMax.y>.9f,"Spirit yawns");
        Require(Mathf.DeltaAngle(0,rightWing.localEulerAngles.z)>15,"Spirit stretches wings while yawning");
        home.SamplePose(12);
        Require(Mathf.DeltaAngle(0,leftWing.localEulerAngles.z)>8 &&
                Mathf.DeltaAngle(0,rightWing.localEulerAngles.z)<-8,"Spirit folds wings while sleeping");
        Require(face.transform.Find("Dream").GetComponent<CanvasGroup>().alpha>.8f,"Spirit naps");
        home.SamplePose(19);
        Require(face.transform.Find("Joy").GetComponent<CanvasGroup>().alpha>.9f,"Spirit smiles");
        home.SamplePose(24);
        Require(Quaternion.Angle(leftWing.localRotation,Quaternion.identity)<.1f &&
                Quaternion.Angle(rightWing.localRotation,Quaternion.identity)<.1f,"Wings return to rest");
        Require(face.transform.Find("Joy").GetComponent<CanvasGroup>().alpha==0,"Spirit returns to rest");
        var parts=UnityEngine.Object.FindObjectsOfType<RectTransform>();
        var branches=parts.Where(r=>r.name=="Leaves").OrderBy(r=>r.position.x).ToArray();
        var flowers=parts.Where(r=>r.name=="Path flowers").OrderBy(r=>r.position.x).ToArray();
        Require(branches.Length==2 && flowers.Length==4,"Menu foliage");
        float Tilt(RectTransform r) => Mathf.DeltaAngle(0,r.localEulerAngles.z);
        double period=OzTheme.Current.GrassBreeze.length;
        home.SamplePose(.14*period);
        Require(Tilt(branches[0])>1 && Mathf.Abs(Tilt(branches[1]))<.01f &&
            flowers.All(r=>Mathf.Abs(Tilt(r))<.01f),"Wind starts at left");
        home.SamplePose(.26*period);
        Require(Tilt(flowers[0])<-.4f && Mathf.Abs(Tilt(flowers[3]))<.05f,"Wind reaches near flowers first");
        home.SamplePose(.41*period);
        Require(branches.All(r=>Tilt(r)>1 && Tilt(r)<1.5f) &&
            flowers.All(r=>Tilt(r)<-1.5f && Tilt(r)>-2.2f),"Hanging and upright plants lean right together");
        home.SamplePose(.224*period);
        float lull=Tilt(branches[0]);
        home.SamplePose(.304*period);
        Require(lull>0 && Tilt(branches[0])>lull+.15f,"Leaves sway while leaning");
        home.SamplePose(.62*period);
        Require(Tilt(branches[0])<-.08f && Tilt(branches[0])>-.25f && Tilt(branches[1])>1,
            "Left branch rebounds while right remains tilted");
        home.SamplePose(.70*period);
        Require(Mathf.Abs(Tilt(branches[0]))<.01f && Tilt(branches[1])>1 &&
            Tilt(flowers[0])>Tilt(flowers[3]),"Wind releases from left to right");
        home.SamplePose(.99*period);
        Require(branches.Concat(flowers).All(r=>Mathf.Abs(Tilt(r))<.01f),"Wind rests before loop");
        double thirdStart=period*1.72+.72+1.85;
        home.SamplePose(thirdStart+period*1.19*.16);
        Require(Tilt(branches[1])<-.5f && Tilt(flowers[3])>.5f &&
            Mathf.Abs(Tilt(branches[0]))<.01f,"Reverse gust starts at right");
        home.SamplePose(thirdStart+period*1.19*.74);
        Require(Mathf.Abs(Tilt(branches[1]))<.01f && Tilt(branches[0])<-.5f,
            "Reverse gust releases right first");
        Canvas.ForceUpdateCanvases();
        var meadow=UnityEngine.Object.FindObjectOfType<TitleMeadow>();
        Require(meadow && meadow.mainTexture==OzTheme.Current.TitleMeadow.texture &&
            !meadow.raycastTarget && meadow.TryGetComponent<CanvasRenderer>(out var meadowRenderer) &&
            meadowRenderer.GetMesh() is Mesh lawn && lawn.vertexCount>4,"Visible menu meadow mesh");
        var branch=branches[0];
        var grass=parts.First(r=>r.name=="Meadow wind");
        const double start=.31;
        home.SamplePose(start);
        var branchStart=branch.localRotation;
        var grassStart=grass.localRotation;
        home.SamplePose(start+.04);
        Require(Quaternion.Angle(branchStart,branch.localRotation)>.1f &&
            Quaternion.Angle(grassStart,grass.localRotation)>.1f,"Continuous branch and grass motion");
        Capture("home-shine");
    }

    private static void CheckColorProgress(CarpetGridGame game,RectTransform board)
    {
        var panel=(ColorProgressPanel)Get(game,"progressPanel");
        var refresh=typeof(CarpetGridGame).GetMethod("UpdateStats",Fields);
        Canvas.ForceUpdateCanvases();
        Vector2 size=board.rect.size;
        Click("已完成");
        Canvas.ForceUpdateCanvases();
        Require(panel.Expanded && panel.Score.text=="0 / 6" && panel.List.GetComponentsInChildren<Button>().Length==6,
            "All six colors visible");
        Require(size==board.rect.size,"Overlay preserves board size");
        Click("Color #328f83");
        refresh.Invoke(game,null);
        Require(!panel.Expanded && panel.List.GetComponentsInChildren<Text>().Any(t=>t.text=="4"),"Select teal by color");
        using(var mouse=new BoardMouse(board))
        {
            mouse.Point(6,5,down:true);
            Require((bool)Get(Get(game,"state"),"pointerDown"),"Teal pressed");
            mouse.Point(5,5); mouse.Point(2,5,up:true);
            Require((int)Get(GetCarpet(Get(game,"state"),2),"length")==0,"Teal arrived");
            mouse.Drag((2,1),(3,1),(4,1),(5,1),(6,1));
        }
        refresh.Invoke(game,null);
        Click("已完成");
        typeof(CarpetGridGame).GetMethod("RenderBoard",Fields).Invoke(game,null);
    }

    private static void FinishColorProgress(CarpetGridGame game)
    {
        var panel=(ColorProgressPanel)Get(game,"progressPanel");
        var refresh=typeof(CarpetGridGame).GetMethod("UpdateStats",Fields);
        var load=typeof(CarpetGridGame).GetMethod("LoadLevel",Fields);
        Capture("dusk-progress");
        Require(panel.Score.text=="2 / 6" && panel.List.GetComponentsInChildren<Image>()
            .Count(i=>i.enabled && i.sprite && i.sprite.name=="DuskSeal")==2,"Completed colors stay marked: "+panel.Score.text);
        Click("撤回");
        refresh.Invoke(game,null);
        Require(panel.Score.text=="1 / 6" && !panel.Expanded,"Undo restores color progress");
        Require(panel.List.GetComponentsInChildren<Text>().Any(t=>t.text=="4"),"Undo restores the selected spirit's moves");
        load.Invoke(game,new object[]{2});
    }

    private static void CheckColorSelection(CarpetGridGame game, RectTransform board)
    {
        var panel=(ColorProgressPanel)Get(game,"progressPanel");
        var refresh=typeof(CarpetGridGame).GetMethod("UpdateStats",Fields);
        Canvas.ForceUpdateCanvases();
        using(var mouse=new BoardMouse(board))mouse.Drag((0,0),(0,0));
        refresh.Invoke(game,null);
        Require(panel.List.GetComponentsInChildren<Text>().Any(t=>t.text=="蓝"),"Blue selected");
        Click("已完成");
        Capture("dusk-colors");
        Click("已完成");
    }

    private static void CheckLargeBoard(CarpetGridGame game, RectTransform board)
    {
        MethodInfo load = typeof(CarpetGridGame).GetMethod("LoadLevel", Fields);
        var move = (Action<int, int>)Delegate.CreateDelegate(typeof(Action<int, int>), game,
            typeof(CarpetGridGame).GetMethod("MoveActiveTo", Fields));
        var render = (Action)Delegate.CreateDelegate(typeof(Action), game,
            typeof(CarpetGridGame).GetMethod("RenderBoard", Fields));
        load.Invoke(game, new object[] { 13 });
        Capture("board13");
        var panel=(ColorProgressPanel)Get(game,"progressPanel");
        using(var mouse=new BoardMouse(board))mouse.Drag((7,6),(7,6));
        typeof(CarpetGridGame).GetMethod("UpdateStats",Fields).Invoke(game,null);
        Require(panel.List.GetComponentsInChildren<Text>().Any(t=>t.text=="4"),"Same-color steps follow the tapped spirit");
        Click("已完成");
        Require(panel.List.GetComponentsInChildren<Text>().Any(t=>t.text=="0 / 5"),
            "Eleven linked spirits count as five groups");
        Click("已完成");
        Transform[] cells = board.Cast<Transform>().ToArray();
        Transform[] pieces = board.GetComponentsInChildren<CarpetPieceMotion>().Select(p => p.transform).ToArray();
        Require(cells.Length == 225 && pieces.Length == 11, "Level 13 has 225 cells and 11 diamonds");
        object state = Get(game, "state");
        Set(state, "activeId", 1);
        Set(state, "dragging", true);
        long probeStart = GC.GetAllocatedBytesForCurrentThread();
        byte[] probe = new byte[4096];
        bool allocationCounterAvailable = GC.GetAllocatedBytesForCurrentThread() - probeStart >= probe.Length;
        GC.KeepAlive(probe);
        double[] elapsed = new double[12];
        long[] allocations = new long[12];
        var timer = new System.Diagnostics.Stopwatch();
        for (int i = 0; i < elapsed.Length + 2; i++)
        {
            bool forward = i % 2 == 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            timer.Restart();
            move(10, forward ? 4 : 3);
            render();
            timer.Stop();
            if (i >= 2)
            {
                allocations[i - 2] = GC.GetAllocatedBytesForCurrentThread() - before;
                elapsed[i - 2] = timer.Elapsed.TotalMilliseconds;
            }
            for (int id = 1; id <= 3; id++)
            {
                object carpet = GetCarpet(state, id);
                if ((int)Get(carpet, "col") != id + (forward ? 3 : 2) ||
                    (int)Get(carpet, "length") != (forward ? 4 : 5))
                    throw new InvalidOperationException("Level 13 group move/retraction failed");
            }
        }
        Array.Sort(elapsed);
        Array.Sort(allocations);
        string memory = allocationCounterAvailable ? $"{(allocations[5] + allocations[6]) / 2} managed bytes" : "allocation counter unavailable";
        Debug.Log($"Level 13 move + render, 12 samples: median {(elapsed[5] + elapsed[6]) / 2:F2} ms, {memory}");
        Require(cells.SequenceEqual(board.Cast<Transform>()) && pieces.All(piece => piece && piece.IsChildOf(board)),
            "Group moves and retractions preserve every board cell and diamond instance");
        load.Invoke(game, new object[] { 1 });
    }

    private static object Get(object value, string name) => value.GetType().GetField(name, Fields).GetValue(value);
    private static object GetCarpet(object state, int id) => ((IEnumerable)Get(state, "carpets")).Cast<object>().Single(piece => (int)Get(piece, "id") == id);
    private static void Set(object value, string name, object fieldValue) => value.GetType().GetField(name, Fields).SetValue(value, fieldValue);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); Debug.Log("SMOKE: " + message); }
    private static void Next(int stage, float delay = 0.5f) { SessionState.SetInt(Stage, stage); SessionState.SetFloat("DiamondSmoke.Next", (float)EditorApplication.timeSinceStartup + delay); }

    private static void Finish(bool passed, string detail)
    {
        if (!string.IsNullOrEmpty(SessionState.GetString(Result, ""))) return;
        SessionState.SetString(Result, JsonUtility.ToJson(new Report { passed = passed, detail = detail, checks = new[] { "home", "home animation", "settings", "language", "direct start", "guide skip", "15x15 board", "color progress", "drag", "settlement", "gesture undo", "restart", "exit", "continue", "second clear", "tutorial", "cancel overwrite", "replay", "picker", "cleared campaign", "ending", "audio" } }, true));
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
        Journey.TestPath=null;
        if(File.Exists(TestPath))File.Delete(TestPath);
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
        if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        else
        {
            string path = SessionState.GetString(PreviousScene, "");
            if (File.Exists(path)) EditorApplication.delayCall += () => EditorSceneManager.OpenScene(path);
        }
    }

    private static void Capture(string name, int width = 540, int height = 960)
    {
        Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>().Where(canvas => canvas.isRootCanvas).ToArray();
        GameObject host = new GameObject("Validation Preview Camera");
        Camera camera = host.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.transform.position = new Vector3(0, 0, -10);
        camera.orthographic = true;
        RenderTexture texture = new RenderTexture(width, height, 24);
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
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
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
