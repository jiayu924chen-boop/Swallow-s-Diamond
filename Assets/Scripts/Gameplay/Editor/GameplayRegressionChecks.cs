using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEditor;
using UnityEngine;

/// <summary>Small deterministic safety net for the gameplay migration; safe to run without entering Play Mode.</summary>
public static class GameplayRegressionChecks
{
    private static int assertions;

    [MenuItem("Tools/Swallow Diamond/Validate Gameplay Rules and Level Data")]
    public static void RunAll()
    {
        assertions = 0;
        AtomicGestures();
        LessonSamples();
        MoveAndUndoRestoreOwnership();
        BorrowedPathsAndOccupants();
        BorrowDependencyProtectsUndo();
        FirstTrailMarker();
        GroupBlockingConverges();
        StackedStartsAndAdjacentSteps();
        SameColorTargetsRemainInterchangeable();
        RuntimeStateMappingPreservesLevelContract();
        LevelJsonCompatibility();
        ValidatePackagedLevels();
        Debug.Log("Gameplay regression checks passed (" + assertions + " assertions).");
    }

    private static void LessonSamples()
    {
        for(int topic=0;topic<5;topic++)
        {
            var sample=new LessonBoard(topic);
            var red=sample.board.carpets[0];
            sample.Advance();
            Check(red.col==1,"Each demonstration reaches its first waypoint.");
            if(topic==4)Check(red.length==1 && sample.board.cells[4].owner==2,"Crossing preserves steps and blue paint.");
            sample.Advance();
            Check(red.col==(topic==2?0:2),"Second tutorial step follows legal moves.");
            if(topic==3)Check(sample.board.carpets[1].col==1,"A blocked group member stays in place.");
            if(topic!=2)Check(new CarpetMoveResolver(sample.board).IsVictory(),"Demonstrated targets match real victory rules.");
        }
    }

    private static void AtomicGestures()
    {
        var board=Board(2,4);
        var a=Piece(board,1,0,0,"red",3,"pair");
        var b=Piece(board,2,1,0,"blue",3,"pair");
        var rules=new CarpetMoveResolver(board);
        rules.PaintStarts();
        var cells=board.cells;
        var action=new GestureRecord();
        void Step(int dc)
        {
            var plan=rules.PlanGroupMove(a,0,dc);
            foreach(var p in plan.movable)
            {
                action.Before(board,p.carpet,p.row,p.col,p.moveInfo);
                rules.ApplyMove(p.carpet,p.row,p.col,p.moveInfo);
            }
        }
        Check(!action.Changed(),"A tap creates no undo entry.");
        Step(1);Step(-1);
        Check(!action.Changed(),"A round trip with no board change creates no entry.");
        action.Restore();
        Check(!a.hasMoveDirection && !b.hasMoveDirection,"Empty gestures restore headings.");
        action=new GestureRecord();
        Step(1);Step(1);
        Check(action.Changed() && a.col==2 && b.col==2,"Grouped drag advances both members twice.");
        var first=action; action=new GestureRecord();
        Step(-1);
        Check(board.cells[2].owner==-1 && a.history.Count==1,"Retraction releases ownership.");
        action.Restore();
        Check(a.col==2 && b.col==2 && a.history.Count==2 && b.history.Count==2,"Undo restores both paths.");
        Check(board.cells[2].owner==1 && board.cells[6].owner==2,"Undo restores both owners.");
        first.Restore();
        Check(a.col==0 && b.col==0 && a.length==3 && b.length==3 && a.steps==0,"One undo restores an entire drag.");
        Check(cells==board.cells && cells[1].firstOwner==-1 && cells[6].color=="","Grid identity and paint restored.");
    }

    private static void MoveAndUndoRestoreOwnership()
    {
        BoardState board = Board(1, 3);
        Carpet carpet = Piece(board, 1, 0, 0, "red", 2);
        CellData original = board.cells[1];
        CarpetMoveResolver rules = new CarpetMoveResolver(board);
        MoveInfo forward = Evaluate(rules, carpet, 0, 1);
        Check(forward.ok && !forward.undo && forward.cost == 1, "Empty-cell move consumes one step.");
        MoveExecution moved = rules.ApplyMove(carpet, 0, 1, forward);
        Check(carpet.col == 1 && carpet.length == 1 && carpet.steps == 1 && carpet.history.Count == 1, "Forward move updates position, budget and history.");
        Check(original.owner == carpet.id && original.firstOwner == carpet.id && moved.revealPath, "Paint records first and current owner.");
        MoveInfo undo = Evaluate(rules, carpet, 0, 0);
        Check(undo.ok && undo.undo && undo.cost == 1, "Reverse step is an undo.");
        MoveExecution reversed = rules.ApplyMove(carpet, 0, 0, undo);
        Check(carpet.col == 0 && carpet.length == 2 && carpet.steps == 0 && carpet.history.Count == 0, "Undo restores budget and history.");
        Check(original.color == "" && original.owner == -1 && original.firstOwner == -1 && reversed.cancelPathReveal, "Undo restores the complete previous cell state.");
        Check(!Evaluate(rules, carpet, -1, 0).ok, "Out-of-bounds moves are blocked.");
    }

    private static void BorrowedPathsAndOccupants()
    {
        BoardState board = Board(1, 3);
        Carpet carpet = Piece(board, 1, 0, 0, "red", 2);
        CellData target = board.cells[1];
        target.color = "red";
        target.owner = 9;
        target.firstOwner = 8;
        CarpetMoveResolver rules = new CarpetMoveResolver(board);
        MoveInfo pass = Evaluate(rules, carpet, 0, 1);
        Check(pass.ok && pass.cost == 0, "Another same-color path is free.");
        rules.ApplyMove(carpet, 0, 1, pass);
        Check(carpet.length == 2 && target.owner == 9 && target.firstOwner == 8, "Borrowing preserves path ownership and budget.");
        rules.ApplyMove(carpet, 0, 0, Evaluate(rules, carpet, 0, 0));
        Check(target.color == "red" && target.owner == 9 && target.firstOwner == 8, "Undoing a borrow preserves the existing path.");
        target.color = "blue";
        Check(!Evaluate(rules, carpet, 0, 1).ok, "An unspecified foreign color blocks movement.");
        carpet.passColor = "blue";
        Check(Evaluate(rules, carpet, 0, 1).cost == 0 && Evaluate(rules, carpet, 0, 1).ok, "Configured foreign color is free.");
        target.color = "";
        Carpet occupant = Piece(board, 2, 0, 1, "red", 1);
        Check(!Evaluate(rules, carpet, 0, 1).ok, "An unfinished same-color piece blocks passage.");
        occupant.length = 0;
        Check(Evaluate(rules, carpet, 0, 1).ok && Evaluate(rules, carpet, 0, 1).cost == 0, "A completed same-color piece permits free passage.");
    }

    private static void BorrowDependencyProtectsUndo()
    {
        BoardState board = Board(2, 3);
        Carpet owner = Piece(board, 1, 0, 0, "red", 2);
        Carpet borrower = Piece(board, 2, 1, 1, "red", 2);
        CarpetMoveResolver rules = new CarpetMoveResolver(board);
        rules.ApplyMove(owner, 0, 1, Evaluate(rules, owner, 0, 1));
        owner.length = 0; // A finished piece can be passed by another same-color piece.
        rules.ApplyMove(borrower, 0, 1, Evaluate(rules, borrower, 0, 1));
        MoveInfo blocked = Evaluate(rules, owner, 0, 0);
        Check(!blocked.ok && blocked.message.Contains("借道"), "An active borrowed path prevents its owner from undoing.");
        rules.ApplyMove(borrower, 1, 1, Evaluate(rules, borrower, 1, 1));
        Check(Evaluate(rules, owner, 0, 0).ok, "Owner can undo after the borrower retracts.");
    }

    private static void FirstTrailMarker()
    {
        var board = Board(2, 3);
        var guest = Piece(board, 1, 1, 1, "red", 2);
        var owner = Piece(board, 2, 0, 0, "red", 2);
        var rules = new CarpetMoveResolver(board);
        rules.PaintStarts();
        rules.ApplyMove(owner, 0, 1, Evaluate(rules, owner, 0, 1));
        rules.ApplyMove(owner, 0, 2, Evaluate(rules, owner, 0, 2));
        var root = new GameObject("Trail check", typeof(RectTransform));
        try
        {
            var tile = (RectTransform)root.transform;
            RectTransform Layer(int i) => i == 1 ? tile : null;
            FlowPanel.Trails(board, Layer);
            var marker = tile.GetChild(0).GetComponent<UnityEngine.UI.Image>();
            var original = marker.sprite;
            rules.ApplyMove(guest, 0, 1, Evaluate(rules, guest, 0, 1));
            foreach (int focus in new[] { 0, guest.id, owner.id })
            {
                FlowPanel.Trails(board, Layer, focus);
                Check(original && tile.childCount == 1 && marker.sprite == original,
                    "Crossing and selection preserve the first blossom.");
            }
            rules.ApplyMove(guest, 1, 1, Evaluate(rules, guest, 1, 1));
            FlowPanel.Trails(board, Layer);
            Check(tile.childCount == 1 && marker.sprite == original, "Retracting a crossing preserves the blossom.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static void GroupBlockingConverges()
    {
        BoardState board = Board(2, 2);
        Carpet first = Piece(board, 1, 0, 0, "red", 2, "linked");
        Piece(board, 2, 1, 1, "red", 2, "linked");
        GroupMovePlan partial = new CarpetMoveResolver(board).PlanGroupMove(first, 0, 1);
        Check(partial.blockedCount == 1 && partial.movable.Count == 1 && partial.movable[0].carpet.id == 1, "A blocked group member does not stop independent members.");
        Check(first.col == 0 && first.length == 2, "Planning does not mutate board state.");
        board = Board(1, 3);
        first = Piece(board, 1, 0, 0, "red", 2, "linked");
        Piece(board, 2, 0, 1, "red", 2, "linked");
        board.cells[2].color = "blue";
        GroupMovePlan cascade = new CarpetMoveResolver(board).PlanGroupMove(first, 0, 1);
        Check(cascade.blockedCount == 2 && cascade.movable.Count == 0, "Group blocking propagates to pieces behind a blocked member.");
    }

    private static void StackedStartsAndAdjacentSteps()
    {
        BoardState board = Board(2, 4);
        Carpet active = Piece(board, 1, 0, 0, "red", 3, "group");
        Carpet front = Piece(board, 2, 0, 1, "red", 2, "group");
        Carpet hidden = Piece(board, 3, 0, 1, "red", 2);
        Carpet finished = Piece(board, 4, 0, 1, "red", 0);
        var rules = new CarpetMoveResolver(board);
        rules.PaintStarts();
        Check(board.cells[1].firstOwner == finished.id && board.cells[1].owner == front.id,
            "Stacked starts retain both the base layer and top owner.");
        Check(rules.CarpetAt(0, 1, 0) == front && rules.CarpetAt(0, 1, front.id) == hidden,
            "Selection matches rendered order, including the excluded piece.");
        GroupMovePlan plan = rules.PlanGroupMove(active, 0, 1);
        Check(plan.movable.Count == 1 && plan.movable[0].carpet == front,
            "Moving the top piece cannot bypass an unfinished piece underneath.");
        Check(rules.PlanGroupMove(active, 0, 2).movable.Count == 0 && !Evaluate(rules, active, 1, 1).ok,
            "Long and diagonal input must pass through individual adjacent steps.");
        hidden.alive = false;
        Check(rules.PlanGroupMove(active, 0, 1).movable.Count == 2,
            "Completed same-color pieces still permit passage when the top piece leaves.");
        BoardState overlap = Board(1, 1);
        Piece(overlap, 1, 0, 0, "red", 0);
        Piece(overlap, 2, 0, 0, "blue", 0);
        Check(!new CarpetMoveResolver(overlap).IsVictory(), "Different colors cannot finish on a single shared cell.");
    }

    private static void SameColorTargetsRemainInterchangeable()
    {
        BoardState board = Board(1, 2);
        Carpet first = Piece(board, 1, 0, 1, "red", 0);
        first.targetRow = 0; first.targetCol = 0;
        Carpet second = Piece(board, 2, 0, 0, "red", 0);
        second.targetRow = 0; second.targetCol = 1;
        CarpetMoveResolver rules = new CarpetMoveResolver(board);
        Check(rules.IsVictory(), "Same-color pieces can finish at each other's distinct targets.");
        second.col = first.col;
        Check(!rules.IsVictory(), "Two pieces cannot complete on the same target cell.");
        second.col = 0; second.length = 1;
        Check(!rules.IsVictory(), "A remaining step budget prevents victory.");
        board.carpets.Clear();
        Check(!rules.IsVictory(), "An empty board is not a victory.");
    }

    private static void RuntimeStateMappingPreservesLevelContract()
    {
        LevelData definition = new LevelData { rows = 2, cols = 3 };
        definition.carpets.Add(new CarpetSave { id = 9, row = -1, col = 8, targetRow = 1, targetCol = 0, length = 200, color = "", groupId = "g", passColor = "blue" });
        BoardState board = new BoardState();
        LevelStateMapper.ApplyTo(definition, board, new[] { "red" });
        Carpet carpet = board.carpets[0];
        Check(board.cells.Count == 6 && board.cells.All(c => c.owner == -1 && c.firstOwner == -1), "Level hydration creates a fresh board with unowned cells.");
        Check(carpet.id == 1 && carpet.row == 0 && carpet.col == 2 && carpet.length == 99 && carpet.color == "red", "Legacy runtime clamping, sequential IDs and palette fallback remain unchanged.");
        carpet.history.Add(new MoveRecord { cost = 1 });
        LevelData saved = LevelStateMapper.Capture(board, new[] { "red" });
        Check(saved.rows == 2 && saved.cols == 3 && saved.carpets[0].groupId == "g" && saved.carpets[0].passColor == "blue", "Capturing a runtime board preserves persistent level fields.");
        LevelStateMapper.ApplyTo(saved, board, new[] { "red" });
        Check(board.carpets[0].history.Count == 0 && board.carpets[0].length == 99, "Reloading starts with fresh move history.");
    }

    private static void LevelJsonCompatibility()
    {
        const string json = "{\"rows\":2,\"cols\":3,\"carpets\":[{\"id\":7,\"row\":0,\"col\":1,\"targetRow\":1,\"targetCol\":2,\"length\":3,\"color\":\"#e85d64\",\"groupId\":\"g\",\"passColor\":\"#fff\"}]}";
        Check(LevelRepository.TryLoadLevelJson(json, out LevelData direct, out _), "Direct level JSON is accepted.");
        Check(LevelRepository.TryLoadLevelJson("{\"level\":" + json + "}", out LevelData wrapped, out _), "Wrapped legacy level JSON is accepted.");
        Check(direct.rows == wrapped.rows && direct.carpets[0].id == 7 && direct.carpets[0].passColor == "#fff", "Persisted JSON field values remain unchanged.");
        string roundTrip = JsonUtility.ToJson(direct);
        Check(LevelRepository.TryLoadLevelJson(roundTrip, out LevelData restored, out _) && restored.carpets[0].groupId == "g" && restored.carpets[0].targetCol == 2, "Level JSON survives a serialization round trip.");
        Check(!LevelRepository.TryLoadLevelJson("{\"rows\":0,\"cols\":3,\"carpets\":[]}", out _, out _), "Invalid empty level data is rejected.");
        Check(LevelRepository.TryGetNumericLevelNumber("level-010.json", out int number) && number == 10, "Legacy padded filenames map to the same level number.");
        Check(!LevelRepository.TryGetNumericLevelNumber("menu_config.json", out _), "Non-level filenames are ignored.");
    }

    private static void ValidatePackagedLevels()
    {
        string folder = "Assets/Resources/" + LevelRepository.ResourceFolder;
        Check(AssetDatabase.IsValidFolder(folder), "Packaged level folder exists.");
        string[] paths = AssetDatabase.FindAssets("t:TextAsset", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToArray();
        Check(paths.Length > 0, "Packaged levels are present.");
        HashSet<int> numbers = new HashSet<int>();
        foreach (string path in paths)
        {
            Check(LevelRepository.TryGetNumericLevelNumber(path, out int number) && numbers.Add(number), "Packaged level numbers are valid and unique: " + path);
            Check(LevelRepository.TryLoadLevelJson(File.ReadAllText(path), out LevelData data, out string error), "Packaged level JSON is valid: " + path + " " + error);
            Check(data.carpets.All(c => c != null), "Packaged level contains no null piece entries: " + path);
        }
        Debug.Log("Validated " + paths.Length + " packaged level JSON files.");
    }

    private static BoardState Board(int rows, int cols)
    {
        BoardState state = new BoardState { rows = rows, cols = cols };
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < cols; col++) state.cells.Add(new CellData { row = row, col = col });
        return state;
    }

    private static Carpet Piece(BoardState state, int id, int row, int col, string color, int length, string group = "")
    {
        Carpet carpet = new Carpet { id = id, row = row, col = col, color = color, length = length, groupId = group };
        state.carpets.Add(carpet);
        return carpet;
    }

    private static MoveInfo Evaluate(CarpetMoveResolver rules, Carpet carpet, int row, int col)
    {
        return rules.CanMoveCarpetTo(carpet, row, col, new HashSet<int>(), new HashSet<int>());
    }

    private static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException("Gameplay regression failed: " + message);
    }
}
