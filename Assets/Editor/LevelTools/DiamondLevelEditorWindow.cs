using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEditor;
using UnityEngine;

public sealed partial class DiamondLevelEditorWindow : EditorWindow
{
    [SerializeField] private LevelData draft;
    [SerializeField] private int number = 1, selected, testSelected;
    [SerializeField] private string sourcePath = "", savedJson = "";
    [SerializeField] private bool autoRestart = true, showDebug;
    [SerializeField] private int tool;
    [SerializeField] private float cellSize = 42;
    private DiamondLevelEditorSession session;
    private bool stale;
    private Vector2 libraryScroll, inspectorScroll, logScroll, editScroll, testScroll;
    private string[] paths = Array.Empty<string>();
    private string message = "";
    [SerializeField] private bool fitBoard = true;
    private int dragControl, dragTool;
    private Vector2Int anchor, lastCell;
    private const string MenuPath = "Tools/Swallow Diamond/关卡编辑器（独立试玩）";
    private static string RecoveryPath => Path.GetFullPath("Library/DiamondLevelEditor/draft.json");

    [Serializable] private sealed class Recovery
    {
        public LevelData data;
        public int number;
        public string sourcePath, savedJson;
    }

    [MenuItem(MenuPath)]
    public static void Open()
    {
        var window = GetWindow<DiamondLevelEditorWindow>("Diamond 关卡工坊");
        window.minSize = new Vector2(1080, 700);
        window.Show();
    }

    private void OnEnable()
    {
        wantsMouseMove = true;
        Undo.undoRedoPerformed += OnUndo;
        RefreshFiles();
        if (draft == null)
        {
            try
            {
                if (File.Exists(RecoveryPath))
                {
                    Recovery r = JsonUtility.FromJson<Recovery>(File.ReadAllText(RecoveryPath));
                    if (r.data != null && r.data.carpets != null && r.data.rows >= 1 && r.data.rows <= 99 && r.data.cols >= 1 && r.data.cols <= 99)
                    { draft = r.data; number = r.number; sourcePath = r.sourcePath ?? ""; savedJson = r.savedJson ?? ""; }
                }
                if (draft == null && paths.Length > 0) LoadPath(paths[0]);
            }
            catch (Exception e) { message = "草稿恢复失败：" + e.Message; }
            if (draft == null) draft = new LevelData { rows = 7, cols = 7 };
        }
        Restart();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndo;
        RecoverDraft();
    }

    private void RecoverDraft()
    {
        if (draft == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RecoveryPath));
            File.WriteAllText(RecoveryPath, JsonUtility.ToJson(new Recovery {
                data = draft, number = number, sourcePath = sourcePath, savedJson = savedJson
            }), new System.Text.UTF8Encoding(false));
        }
        catch (Exception e) { Debug.LogWarning("Diamond 关卡草稿备份失败：" + e.Message); }
    }

    private void RefreshFiles()
    {
        paths = Directory.Exists(DiamondLevelEditorFiles.Folder)
            ? Directory.GetFiles(DiamondLevelEditorFiles.Folder, "*.json").OrderBy(p => {
                LevelRepository.TryGetNumericLevelNumber(p, out int n); return n;
            }).ToArray() : Array.Empty<string>();
    }

    private bool Dirty => draft != null && DiamondLevelEditorFiles.Json(draft) != savedJson;
    private void Change(string label, Action action)
    {
        Undo.RecordObject(this, label);
        action();
        for (int i = 0; i < draft.carpets.Count; i++) draft.carpets[i].id = i + 1;
        selected = Mathf.Clamp(selected, 0, Math.Max(0, draft.carpets.Count - 1));
        if (autoRestart) Restart(); else stale = true;
        EditorUtility.SetDirty(this);
        RecoverDraft(); Repaint();
    }

    private void OnUndo()
    {
        if (draft == null) return;
        // Undo may be triggered by another editor; rebuilding remains sandbox-local.
        Restart(); RecoverDraft(); Repaint();
    }

    private bool ConfirmReplace()
    {
        if (!Dirty) return true;
        int choice = EditorUtility.DisplayDialogComplex("当前关卡尚未保存", "保存当前布局后再切换，或放弃当前布局？", "保存", "取消", "放弃");
        return choice == 2 || (choice == 0 && SaveProject());
    }

    private void LoadPath(string path)
    {
        LevelData loaded = DiamondLevelEditorFiles.Read(path);
        Undo.RecordObject(this, "载入关卡");
        draft = loaded; sourcePath = path;
        if (LevelRepository.TryGetNumericLevelNumber(path, out int n)) number = n;
        selected = testSelected = 0; savedJson = DiamondLevelEditorFiles.Json(draft);
        Restart(); RecoverDraft();
    }

    private void Restart()
    {
        session = null;
        string error = DiamondLevelEditorFiles.Validate(draft);
        if (error != "") { stale = true; return; }
        session = new DiamondLevelEditorSession(); session.Restart(draft);
        testSelected = Mathf.Clamp(testSelected, 0, draft.carpets.Count - 1); stale = false;
    }

    private bool SaveProject()
    {
        if (number < 1) { message = "关卡编号必须为正整数"; return false; }
        string path = DiamondLevelEditorFiles.Folder + "/level-" + number.ToString("D3") + ".json";
        if (File.Exists(path) && !EditorUtility.DisplayDialog("保存关卡", "写入 " + path + "？已有布局将被替换。", "保存", "取消")) return false;
        try
        {
            DiamondLevelEditorFiles.Write(path, draft); sourcePath = path; savedJson = DiamondLevelEditorFiles.Json(draft);
            message = "已保存 " + path; RefreshFiles(); RecoverDraft(); return true;
        }
        catch (Exception e) { message = "保存失败：" + e.Message; return false; }
    }

    private void Import()
    {
        if (!ConfirmReplace()) return;
        string path = EditorUtility.OpenFilePanel("导入关卡 JSON", DiamondLevelEditorFiles.Folder, "json");
        if (path == "") return;
        try { LoadPath(path); message = "已导入 " + path; }
        catch (Exception e) { message = "导入失败：" + e.Message; }
    }

    private void Export()
    {
        string error = DiamondLevelEditorFiles.Validate(draft);
        if (error != "") { message = error; return; }
        string path = EditorUtility.SaveFilePanel("导出游戏关卡 JSON", DiamondLevelEditorFiles.Folder, "level-" + number.ToString("D3"), "json");
        if (path == "") return;
        try { DiamondLevelEditorFiles.Write(path, draft); message = "已导出 " + path; RefreshFiles(); }
        catch (Exception e) { message = "导出失败：" + e.Message; }
    }

    private void OnGUI()
    {
        if (draft == null) return;
        if (Event.current.type == EventType.MouseMove) Repaint();
        HandleKeys();
        DrawHeader();
        EditorGUILayout.BeginHorizontal();
        DrawLibrary();
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        DrawSettings();
        EditorGUILayout.BeginHorizontal();
        DrawBoard(false); DrawBoard(true);
        EditorGUILayout.EndHorizontal();
        DrawTestControls();
        EditorGUILayout.EndVertical();
        DrawInspector();
        EditorGUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("DIAMOND  ·  独立关卡工坊" + (Dirty ? " *" : ""), EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        GUILayout.Label("编号", GUILayout.Width(30));
        int n = EditorGUILayout.DelayedIntField(number, GUILayout.Width(50));
        if (n != number) Change("修改编号", () => number = Math.Max(1, n));
        if (GUILayout.Button("导入 JSON", EditorStyles.toolbarButton)) { Import(); GUIUtility.ExitGUI(); }
        using (new EditorGUI.DisabledScope(DiamondLevelEditorFiles.Validate(draft) != ""))
        {
            if (GUILayout.Button("保存至游戏目录", EditorStyles.toolbarButton)) SaveProject();
            if (GUILayout.Button("导出 JSON…", EditorStyles.toolbarButton)) Export();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("选择模式：拖钻石改起点，拖目标色条或右键点格设目标。添加模式：从起点拖到目标。数字 1–5 切工具，Esc 返回选择。", MessageType.None);
    }

    private void DrawLibrary()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(155));
        GUILayout.Label("项目关卡", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("新建"))
        {
            if (ConfirmReplace()) Change("新建关卡", () => {
                int max = 0; foreach (string path in paths) { if (LevelRepository.TryGetNumericLevelNumber(path, out int n)) max = Math.Max(n, max); }
                number = max + 1; draft = new LevelData { rows = 7, cols = 7 }; sourcePath = savedJson = ""; selected = testSelected = 0;
            });
            GUIUtility.ExitGUI();
        }
        if (GUILayout.Button("刷新")) RefreshFiles();
        EditorGUILayout.EndHorizontal();
        libraryScroll = EditorGUILayout.BeginScrollView(libraryScroll);
        foreach (string path in paths)
        {
            GUI.backgroundColor = Path.GetFullPath(path) == (sourcePath == "" ? "" : Path.GetFullPath(sourcePath)) ? new Color(.55f, .85f, .7f) : Color.white;
            if (GUILayout.Button(Path.GetFileNameWithoutExtension(path), GUILayout.Height(28)))
            {
                if (ConfirmReplace()) { try { LoadPath(path); message = "已载入 " + path; } catch (Exception e) { message = e.Message; } }
                GUIUtility.ExitGUI();
            }
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndScrollView();
        GUILayout.Label("唯一正式目录\nResources/Data/Levels\n\n草稿自动备份于 Library\n试玩状态不会写入 JSON", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndVertical();
    }

    private void DrawSettings()
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("行", GUILayout.Width(18)); int rows = EditorGUILayout.DelayedIntField(draft.rows, GUILayout.Width(45));
        GUILayout.Label("列", GUILayout.Width(18)); int cols = EditorGUILayout.DelayedIntField(draft.cols, GUILayout.Width(45));
        if (rows != draft.rows || cols != draft.cols)
        {
            rows = Mathf.Clamp(rows, 1, 99); cols = Mathf.Clamp(cols, 1, 99);
            if (draft.carpets.Any(p => p.row >= rows || p.col >= cols || p.targetRow >= rows || p.targetCol >= cols) || draft.carpets.Count > rows * cols)
                message = "不能缩小：请先调整越界钻石/目标，或减少钻石数量。";
            else Change("调整棋盘尺寸", () => { draft.rows = rows; draft.cols = cols; });
        }
        GUILayout.FlexibleSpace();
        GUILayout.Label("格大小", GUILayout.Width(42)); float size = EditorGUILayout.Slider(cellSize, 20, 64, GUILayout.Width(150));
        if (size != cellSize) { cellSize = size; fitBoard = false; }
        fitBoard = GUILayout.Toggle(fitBoard, "自动适配", "Button", GUILayout.Width(80));
        EditorGUILayout.EndHorizontal();
        tool = GUILayout.Toolbar(tool, new[] { "1  选择 / 拖动", "2  添加钻石", "3  设置起点", "4  设置目标", "5  删除" });
        string error = DiamondLevelEditorFiles.Validate(draft);
        string warning = error == "" ? DiamondLevelEditorFiles.Warning(draft) : "";
        if (error != "") EditorGUILayout.HelpBox(error, MessageType.Warning);
        else if (warning != "") EditorGUILayout.HelpBox(warning, MessageType.Warning);
    }

    private void DrawTestControls()
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("重开试玩", GUILayout.Width(85))) Restart();
        bool live = GUILayout.Toggle(autoRestart, "编辑后自动重开试玩");
        if (live != autoRestart) { autoRestart = live; if (live) Restart(); }
        showDebug = GUILayout.Toggle(showDebug, "颜色归属调试");
        GUILayout.FlexibleSpace();
        using (new EditorGUI.DisabledScope(session == null || !session.CanUndo))
            if (GUILayout.Button("撤销试玩动作")) session.UndoAction();
        using (new EditorGUI.DisabledScope(session == null || !session.CanRedo))
            if (GUILayout.Button("重做试玩动作")) session.RedoAction();
        EditorGUILayout.EndHorizontal();
        if (stale) EditorGUILayout.HelpBox("试玩未同步当前草稿。点击“重开试玩”应用修改。", MessageType.Warning);
        EditorGUILayout.HelpBox(session == null ? "添加至少一个钻石后开始试玩。" : session.Status, session != null && session.Board.victory ? MessageType.Info : MessageType.None);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("选择试玩钻石后：方向键 / WASD；点击或拖过相邻格也可移动。", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        using (new EditorGUI.DisabledScope(session == null))
        {
            if (GUILayout.Button("←", GUILayout.Width(30))) Move(0, -1);
            if (GUILayout.Button("↑", GUILayout.Width(30))) Move(-1, 0);
            if (GUILayout.Button("↓", GUILayout.Width(30))) Move(1, 0);
            if (GUILayout.Button("→", GUILayout.Width(30))) Move(0, 1);
        }
        EditorGUILayout.EndHorizontal();
        logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.Height(85));
        if (session != null)
            for (int i = session.Log.Count - 1; i >= 0; i--) GUILayout.Label((i + 1) + ". " + session.Log[i], EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndScrollView();
    }

    private void Move(int dr, int dc)
    {
        GUI.FocusControl(null); session?.Move(testSelected, dr, dc); Repaint();
    }

    private void HandleKeys()
    {
        Event e = Event.current;
        if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField || e.control || e.command || e.alt) return;
        if (e.keyCode == KeyCode.Escape)
        {
            CancelDrag();
            tool = 0;
            e.Use(); Repaint(); return;
        }
        if (GUIUtility.hotControl != 0) return;
        int shortcut = (int)e.keyCode - (int)KeyCode.Alpha1;
        if (shortcut >= 0 && shortcut <= 4)
        {
            tool = shortcut;
            e.Use(); Repaint(); return;
        }
        if (session == null) return;
        switch (e.keyCode)
        {
            case KeyCode.UpArrow: case KeyCode.W: Move(-1, 0); break;
            case KeyCode.DownArrow: case KeyCode.S: Move(1, 0); break;
            case KeyCode.LeftArrow: case KeyCode.A: Move(0, -1); break;
            case KeyCode.RightArrow: case KeyCode.D: Move(0, 1); break;
            default: return;
        }
        e.Use();
    }
}
