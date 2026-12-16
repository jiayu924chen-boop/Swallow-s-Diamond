using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Diamond.Gameplay;

// Legacy authoring commands stay separate from the player input and level flow.
public sealed partial class CarpetGridGame
{
    private void CreateBoard()
    {
        int cols = Mathf.Clamp(ReadInt(colsInput, 8), 1, 99);
        int rows = Mathf.Clamp(ReadInt(rowsInput, 8), 1, 99);
        int count = Mathf.Clamp(ReadInt(carpetCountInput, 3), 1, Mathf.Min(99, rows * cols));
        int length = Mathf.Clamp(ReadInt(lengthInput, 4), 0, 99);

        state.cols = cols;
        state.rows = rows;
        if (colsInput != null) colsInput.text = cols.ToString();
        if (rowsInput != null) rowsInput.text = rows.ToString();
        if (carpetCountInput != null) carpetCountInput.text = count.ToString();
        if (lengthInput != null) lengthInput.text = length.ToString();
        state.cells = MakeCells(rows, cols);
        state.carpets.Clear();
        state.editLastCarpetByColor.Clear();

        HashSet<string> used = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            Vector2Int start = FindUnusedStart(used, rows, cols, i);
            Vector2Int target = CreateTargetFromWalk(start, length, rows, cols);
            Carpet carpet = new Carpet
            {
                id = GetNextCarpetId(),
                row = start.x,
                col = start.y,
                targetRow = target.x,
                targetCol = target.y,
                length = length,
                color = palette[i % palette.Length],
                groupId = "",
                passColor = "",
                alive = true
            };
            state.carpets.Add(carpet);
        }

        ResetRuntimeFlags();
        Rules.PaintStarts();
        SetToast("");
        RequestRender();
    }

    private Vector2Int FindUnusedStart(HashSet<string> used, int rows, int cols, int index)
    {
        for (int attempt = 0; attempt < rows * cols * 2; attempt++)
        {
            int row = UnityEngine.Random.Range(0, rows);
            int col = UnityEngine.Random.Range(0, cols);
            string key = CellKey(row, col);
            if (!used.Contains(key))
            {
                used.Add(key);
                return new Vector2Int(row, col);
            }
        }

        int fallback = index % (rows * cols);
        return new Vector2Int(fallback / cols, fallback % cols);
    }

    private Vector2Int CreateTargetFromWalk(Vector2Int start, int length, int rows, int cols)
    {
        Vector2Int[] directions =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
        };

        Vector2Int best = start;
        for (int attempt = 0; attempt < 80; attempt++)
        {
            Vector2Int current = start;
            HashSet<string> visited = new HashSet<string> { CellKey(current.x, current.y) };
            bool complete = true;
            for (int step = 0; step < length; step++)
            {
                List<Vector2Int> candidates = directions
                    .Select(d => current + d)
                    .Where(p => p.x >= 0 && p.y >= 0 && p.x < rows && p.y < cols && !visited.Contains(CellKey(p.x, p.y)))
                    .ToList();
                if (candidates.Count == 0)
                {
                    complete = false;
                    break;
                }
                current = candidates[UnityEngine.Random.Range(0, candidates.Count)];
                visited.Add(CellKey(current.x, current.y));
            }

            if (complete)
            {
                return current;
            }
            best = current;
        }
        return best;
    }

    private void SetMode(GameMode mode)
    {
        state.mode = GameMode.Play;
        ClearLevelView("");
    }

    private void SaveCurrentLevel()
    {
        if (state.cells.Count == 0)
        {
            SetToast("请先生成或载入一个关卡。");
            return;
        }

        int level = Mathf.Clamp(ReadInt(levelInput, 1), 1, LevelCount);
        state.currentLevel = level;
        savedLevels[level] = SerializeLevel();
        PersistSavedLevels();
        SetToast("关卡 " + level + " 已保存。");
        Render();
    }

    private void RebuildEditCarpetMemory()
    {
        state.editLastCarpetByColor.Clear();
        foreach (Carpet carpet in state.carpets)
        {
            if (carpet.alive)
            {
                state.editLastCarpetByColor[carpet.color] = carpet.id;
            }
        }
    }

    private void PlaceEditTool(int row, int col)
    {
        if (state.mode != GameMode.Edit || state.cells.Count == 0)
        {
            return;
        }

        string color = palette[state.editColorIndex];
        int editLength = Mathf.Clamp(ReadInt(lengthInput, 1), 0, 99);
        if (state.editTool == EditTool.Carpet)
        {
            if (Rules.CarpetAt(row, col, 0) != null)
            {
                SetToast("目标格已有地毯。");
                return;
            }

            Carpet carpet = new Carpet
            {
                id = GetNextCarpetId(),
                row = row,
                col = col,
                targetRow = row,
                targetCol = col,
                length = editLength,
                color = color,
                groupId = "",
                passColor = "",
                alive = true
            };
            state.carpets.Add(carpet);
            state.editLastCarpetByColor[color] = carpet.id;
            ResetPaintToCarpetPositions("地毯 #" + carpet.id + " 已放置。");
            return;
        }

        Carpet target = GetEditableCarpetForColor(color);
        if (target == null)
        {
            if (Rules.CarpetAt(row, col, 0) != null)
            {
                SetToast("目标格已有地毯。");
                return;
            }
            target = new Carpet
            {
                id = GetNextCarpetId(),
                row = row,
                col = col,
                targetRow = row,
                targetCol = col,
                length = editLength,
                color = color,
                groupId = "",
                passColor = "",
                alive = true
            };
            state.carpets.Add(target);
        }

        target.targetRow = row;
        target.targetCol = col;
        target.length = editLength;
        target.history.Clear();
        target.steps = 0;
        state.editLastCarpetByColor[color] = target.id;
        ResetPaintToCarpetPositions("目标 #" + target.id + " 已放置。");
    }

    private Carpet GetEditableCarpetForColor(string color)
    {
        if (state.editLastCarpetByColor.ContainsKey(color))
        {
            int preferredId = state.editLastCarpetByColor[color];
            Carpet preferred = state.carpets.FirstOrDefault(c => c.id == preferredId && c.alive && c.color == color);
            if (preferred != null)
            {
                return preferred;
            }
        }
        return state.carpets.LastOrDefault(c => c.alive && c.color == color);
    }

    private void ConfigureCarpet(int id, string field, int value)
    {
        Carpet carpet = state.carpets.FirstOrDefault(c => c.id == id);
        if (carpet == null)
        {
            return;
        }

        if (field == "length")
        {
            carpet.length = Mathf.Clamp(value, 0, 99);
        }
        else if (field == "groupId")
        {
            carpet.groupId = value > 0 ? Mathf.Clamp(value, 1, 99).ToString() : "";
        }
        else if (field == "targetRow")
        {
            carpet.targetRow = Mathf.Clamp(value, 1, state.rows) - 1;
        }
        else if (field == "targetCol")
        {
            carpet.targetCol = Mathf.Clamp(value, 1, state.cols) - 1;
        }
        else
        {
            int nextRow = field == "row" ? Mathf.Clamp(value, 1, state.rows) - 1 : carpet.row;
            int nextCol = field == "col" ? Mathf.Clamp(value, 1, state.cols) - 1 : carpet.col;
            Carpet occupant = Rules.CarpetAt(nextRow, nextCol, carpet.id);
            if (occupant != null)
            {
                SetToast("该格已有地毯 #" + occupant.id + "。");
                Render();
                return;
            }
            carpet.row = nextRow;
            carpet.col = nextCol;
            carpet.history.Clear();
            carpet.steps = 0;
            ResetPaintToCarpetPositions("地毯 #" + carpet.id + " 位置已更新。");
            return;
        }

        ResetPaintToCarpetPositions("地毯 #" + carpet.id + " 已更新。");
    }

    private void ConfigurePassColor(int id, string color)
    {
        Carpet carpet = state.carpets.FirstOrDefault(c => c.id == id);
        if (carpet == null)
        {
            return;
        }
        carpet.passColor = color == carpet.color ? "" : color;
        SetToast(string.IsNullOrEmpty(carpet.passColor) ? "地毯 #" + carpet.id + " 已取消异色通行。" : "地毯 #" + carpet.id + " 可通过指定异色。");
        Render();
    }

    private void DeleteCarpet(int id)
    {
        Carpet carpet = state.carpets.FirstOrDefault(c => c.id == id);
        if (carpet == null)
        {
            return;
        }
        state.carpets.Remove(carpet);
        RebuildEditCarpetMemory();
        ResetPaintToCarpetPositions("地毯与目标 #" + id + " 已删除。");
    }
}
