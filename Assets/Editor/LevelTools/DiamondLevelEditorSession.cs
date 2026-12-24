using System;
using System.Collections.Generic;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;

// Editor-only sandbox. Only the production data mapper and rule resolver are reused;
// no scene controller, audio, chapter flow or PlayerPrefs is involved.
internal sealed class DiamondLevelEditorSession
{
    internal static readonly string[] Palette = {
        "#e85d64", "#2a9d8f", "#457b9d", "#f4a261", "#8b6fd8",
        "#d66ba0", "#00a6a6", "#b56576", "#118ab2", "#6a994e"
    };

    [Serializable] private sealed class Snapshot
    {
        public int rows, cols;
        public bool victory;
        public List<CellData> cells;
        public List<Carpet> carpets;
    }

    internal BoardState Board { get; private set; }
    internal string Status { get; private set; } = "尚未开始试玩";
    internal readonly List<string> Log = new List<string>();
    internal int ActionCount { get; private set; }
    internal bool CanUndo => undo.Count > 0;
    internal bool CanRedo => redo.Count > 0;
    private readonly List<string> undo = new List<string>();
    private readonly List<string> redo = new List<string>();
    private CarpetMoveResolver rules;

    internal void Restart(LevelData definition)
    {
        string error = DiamondLevelEditorFiles.Validate(definition);
        if (error != "") throw new ArgumentException(error);
        Board = new BoardState();
        LevelStateMapper.ApplyTo(definition, Board, Palette);
        rules = new CarpetMoveResolver(Board);
        rules.PaintStarts();
        Board.victory = rules.IsVictory();
        undo.Clear(); redo.Clear(); Log.Clear(); ActionCount = 0;
        Status = Board.victory ? "初始布局已经胜利" : "试玩已重置，选择钻石后用方向键、WASD 或相邻格移动";
    }

    internal void DragTo(int index, int row, int col)
    {
        if (Board == null || index < 0 || index >= Board.carpets.Count ||
            row < 0 || row >= Board.rows || col < 0 || col >= Board.cols) return;
        Carpet piece = Board.carpets[index];
        int dr = row - piece.row, dc = col - piece.col;
        if (dr != 0 && dc != 0) return;
        int steps = Math.Abs(dr) + Math.Abs(dc);
        for (int i = 0; i < steps; i++)
        {
            int oldRow = piece.row, oldCol = piece.col;
            if (!Move(index, Math.Sign(dr), Math.Sign(dc))) break;
            // A group action can succeed while the dragged member is blocked.
            if (piece.row == oldRow && piece.col == oldCol) break;
        }
    }

    internal bool Move(int index, int deltaRow, int deltaCol)
    {
        if (Board == null || index < 0 || index >= Board.carpets.Count) return false;
        if (Math.Abs(deltaRow) + Math.Abs(deltaCol) != 1) return Note("只能移动到上下左右相邻格");
        Carpet active = Board.carpets[index];
        GroupMovePlan plan = rules.PlanGroupMove(active, deltaRow, deltaCol);
        if (plan.movable.Count == 0)
            return Note(string.IsNullOrEmpty(plan.message) ? "没有可移动成员：可能已用尽步数，可沿最近一步撤回" : plan.message);
        undo.Add(Capture());
        if (undo.Count > 500) undo.RemoveAt(0);
        redo.Clear();
        List<string> facts = new List<string>();
        foreach (MovePlan move in plan.movable)
        {
            rules.ApplyMove(move.carpet, move.row, move.col, move.moveInfo);
            facts.Add("#" + move.carpet.id + " → (" + move.carpet.row + "," + move.carpet.col + ") " +
                (move.moveInfo.undo ? "撤回" : move.moveInfo.cost == 0 ? "借道" : "铺色") + " / 剩余 " + move.carpet.length);
        }
        ActionCount++;
        Board.victory = rules.IsVictory();
        string suffix = plan.blockedCount > 0 ? "；" + plan.blockedCount + " 个组员阻挡：" + plan.message : "";
        Note(string.Join("；", facts) + suffix + (Board.victory ? "；胜利！所有钻石步数用尽并占据不同的同色目标" : ""));
        return true;
    }

    internal void UndoAction()
    {
        if (!CanUndo) return;
        redo.Add(Capture()); Restore(undo[undo.Count - 1]); undo.RemoveAt(undo.Count - 1);
        ActionCount--; Note("已撤销整个联动动作，恢复颜色、归属和借道历史");
    }

    internal void RedoAction()
    {
        if (!CanRedo) return;
        undo.Add(Capture()); Restore(redo[redo.Count - 1]); redo.RemoveAt(redo.Count - 1);
        ActionCount++; Note("已重做整个联动动作" + (Board.victory ? "；胜利！" : ""));
    }

    private bool Note(string text)
    {
        Status = text; Log.Add(text);
        if (Log.Count > 200) Log.RemoveAt(0);
        return false;
    }

    private string Capture() => JsonUtility.ToJson(new Snapshot {
        rows = Board.rows, cols = Board.cols, victory = Board.victory, cells = Board.cells, carpets = Board.carpets
    });

    private void Restore(string json)
    {
        Snapshot s = JsonUtility.FromJson<Snapshot>(json);
        Board = new BoardState { rows = s.rows, cols = s.cols, victory = s.victory, cells = s.cells, carpets = s.carpets };
        rules = new CarpetMoveResolver(Board);
    }
}
