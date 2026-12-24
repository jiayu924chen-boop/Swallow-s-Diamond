using System;
using System.Collections.Generic;
using System.IO;
using Diamond.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DiamondLevelEditorChecks
{
    private static int assertions;

    [MenuItem("Tools/Swallow Diamond/Validate Independent Level Editor")]
    public static void RunAll()
    {
        assertions = 0;
        GameplayRegressionChecks.RunAll();
        string activeScene = SceneManager.GetActiveScene().path;
        int sceneCount = SceneManager.sceneCount;
        string progress = JsonUtility.ToJson(ReadProgress());
        VictoryUndoAndDefinitionIsolation();
        BorrowDependencies();
        PartialGroupMoveAndSnapshots();
        FileCompatibility();
        Require(activeScene == SceneManager.GetActiveScene().path && sceneCount == SceneManager.sceneCount, "Sandbox must not change loaded scenes");
        Require(progress == JsonUtility.ToJson(ReadProgress()), "Sandbox must not alter chapter or guide progress");
        DiamondProjectValidation.ValidateAssets();
        Debug.Log("DIAMOND LEVEL EDITOR CHECKS PASSED (" + assertions + " assertions; production rule regressions and native assets also passed)");
    }

    private static void VictoryUndoAndDefinitionIsolation()
    {
        LevelData definition = DiamondLevelEditorFiles.Read("Assets/Resources/Data/Levels/level-001.json");
        string before = DiamondLevelEditorFiles.Json(definition);
        var session = new DiamondLevelEditorSession(); session.Restart(definition);
        Require(session.Board.cells[1].color == definition.carpets[0].color && session.Board.cells[1].owner == 1, "Start cell paint matches the game");
        for (int i = 0; i < 4; i++) Require(session.Move(0, 1, 0), "Production level 1 moves downward");
        Require(session.Board.victory && session.Board.carpets[0].length == 0, "Real rule resolver detects victory");
        Require(before == DiamondLevelEditorFiles.Json(definition), "Playing must not modify the level definition or its step budgets");
        session.UndoAction();
        Require(!session.Board.victory && session.Board.carpets[0].row == 3 && session.Board.carpets[0].length == 1, "Undo clears victory and restores remaining steps");
        session.RedoAction();
        Require(session.Board.victory && session.Board.carpets[0].history.Count == 4, "Redo restores victory and full move history");
        Require(session.Move(0, -1, 0) && !session.Board.victory, "A winning sandbox remains inspectable and can retract without a menu transition");
        session.Restart(definition);
        Require(session.ActionCount == 0 && !session.CanUndo && session.Board.carpets[0].row == 0, "Restart uses original layout, not played state");
        definition.carpets[0].length = 3; session.Restart(definition);
        Require(session.Board.carpets[0].length == 3, "Unsaved edits apply directly to the next test");
        Require(!session.Move(0, 2, 0) && session.ActionCount == 0, "Nonadjacent test input cannot bypass the controller's movement guard");
        session.DragTo(0, 2, 2);
        Require(session.ActionCount == 0, "Dragging diagonally does not invent a path");
        session.DragTo(0, 4, 1);
        Require(session.ActionCount == 3 && session.Board.carpets[0].row == 3, "Fast drag stops when steps run out");
        session.UndoAction();
        Require(session.Board.carpets[0].row == 2 && session.Board.carpets[0].length == 1, "Drag remains undoable per cell");
    }

    private static void BorrowDependencies()
    {
        var d = new LevelData { rows = 2, cols = 3, carpets = new List<CarpetSave> {
            P(0, 0, 0, 1, 1), P(1, 1, 1, 2, 2)
        }};
        var s = new DiamondLevelEditorSession(); s.Restart(d);
        Require(s.Move(0, 0, 1), "Owner paints a shared path");
        Require(s.Move(1, -1, 0) && s.Board.carpets[1].length == 2, "Same-color borrowing uses the production zero-cost rule");
        Require(!s.Move(0, 0, -1) && s.Status.Contains("借道"), "Debug status explains a blocked borrow dependency");
        Require(s.Move(1, 1, 0) && s.Move(0, 0, -1), "Owner may retract only after borrower retracts");
        Require(s.Board.cells[1].owner == -1 && s.Board.cells[1].firstOwner == -1 && s.Board.cells[1].color == "", "Rule retraction restores all cell ownership");
        d.carpets[0].color = "#0000ff";
        d.carpets[1].passColor = "#0000ff";
        s.Restart(d); s.Move(0, 0, 1); s.Move(0, 0, -1);
        // A foreign painted path without an occupant is borrowed through passColor.
        s.Board.cells[1].color = "#0000ff"; s.Board.cells[1].owner = 1; s.Board.cells[1].firstOwner = 1;
        Require(s.Move(1, -1, 0) && s.Board.carpets[1].length == 2, "Configured foreign-color path has zero cost");
    }

    private static void PartialGroupMoveAndSnapshots()
    {
        var d = new LevelData { rows = 2, cols = 2, carpets = new List<CarpetSave> {
            P(0, 0, 0, 1, 1, "a"), P(1, 1, 1, 0, 1, "a")
        }};
        var s = new DiamondLevelEditorSession(); s.Restart(d);
        Require(s.Move(0, 0, 1) && s.Board.carpets[0].col == 1 && s.Board.carpets[1].col == 1 && s.Status.Contains("阻挡"), "Partial group movement and blocked-member facts match production");
        s.UndoAction();
        Require(s.Board.carpets[0].col == 0 && s.Board.carpets[0].history.Count == 0 && s.Board.cells[1].color == "", "Atomic undo restores group paint and histories");
        s.RedoAction();
        Require(s.Board.carpets[0].col == 1 && s.Board.carpets[0].history.Count == 1 && s.Board.cells[1].owner == 1, "Atomic redo restores group paint and histories");
    }

    private static void FileCompatibility()
    {
        foreach (string path in Directory.GetFiles(DiamondLevelEditorFiles.Folder, "*.json"))
        {
            LevelData d = DiamondLevelEditorFiles.Read(path);
            string json = DiamondLevelEditorFiles.Json(d);
            Require(LevelRepository.TryLoadLevelJson(json, out LevelData parsed, out _) && DiamondLevelEditorFiles.Json(parsed) == json, "Game loader accepts editor output: " + path);
        }
        var invalid = new LevelData { rows = 1, cols = 1 };
        Require(DiamondLevelEditorFiles.Validate(invalid) != "", "Empty drafts cannot be exported or played");
        invalid.carpets.Add(P(0, 0, 1, 0, 1));
        Require(DiamondLevelEditorFiles.Validate(invalid).Contains("越界"), "Editor refuses out-of-bounds coordinates instead of silently clipping");
    }

    private static CarpetSave P(int r, int c, int tr, int tc, int length, string group = "") => new CarpetSave {
        row = r, col = c, targetRow = tr, targetCol = tc, length = length, color = "#e15d5d", groupId = group
    };
    private static void Require(bool ok, string reason) { assertions++; if (!ok) throw new InvalidOperationException(reason); }

    [Serializable] private sealed class Progress { public List<string> values = new List<string>(); }
    private static Progress ReadProgress()
    {
        var result = new Progress();
        var keys = new List<string> { "carpet-menu-first-chapter-unlocked", "carpet-menu-chapter-five-statue-pending", "carpet-menu-chapter-five-statue-completed", "carpet-menu-swallows-ending-pending", "carpet-menu-swallows-ending-completed" };
        for (int i = 0; i < 5; i++) { keys.Add("carpet-menu-progress-" + i); keys.Add("carpet-menu-chapter-state-" + i); keys.Add("carpet-menu-chapter-transition-" + i); }
        for (int i = 1; i <= 4; i++) keys.Add(GuildPopup.SaveKeyForIndex(i));
        foreach (string key in keys) result.values.Add(key + "=" + PlayerPrefs.HasKey(key) + ":" + PlayerPrefs.GetInt(key, 0));
        return result;
    }
}
