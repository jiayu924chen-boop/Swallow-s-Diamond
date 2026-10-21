using System;
using System.Collections.Generic;
using System.Linq;

namespace Diamond.Gameplay
{
    /// <summary>Maps persisted level definitions to a fresh runtime board without referencing Unity objects.</summary>
    internal static class LevelStateMapper
    {
        public static LevelData Capture(BoardState state, string[] palette)
        {
            LevelData data = new LevelData { rows = state.rows, cols = state.cols };
            for (int i = 0; i < state.carpets.Count; i++)
            {
                Carpet carpet = state.carpets[i];
                if (!carpet.alive) continue;
                data.carpets.Add(new CarpetSave
                {
                    id = i + 1,
                    row = carpet.row,
                    col = carpet.col,
                    targetRow = carpet.targetRow,
                    targetCol = carpet.targetCol,
                    length = Clamp(carpet.length, 0, 99),
                    color = string.IsNullOrEmpty(carpet.color) ? palette[i % palette.Length] : carpet.color,
                    groupId = carpet.groupId ?? "",
                    passColor = carpet.passColor ?? ""
                });
            }
            return data;
        }

        public static void ApplyTo(LevelData data, BoardState state, string[] palette)
        {
            state.rows = Clamp(data.rows, 1, 99);
            state.cols = Clamp(data.cols, 1, 99);
            state.cells = MakeCells(state.rows, state.cols);
            state.carpets.Clear();
            int index = 0;
            foreach (CarpetSave item in data.carpets.Take(Math.Min(99, state.rows * state.cols)))
            {
                state.carpets.Add(new Carpet
                {
                    id = index + 1,
                    row = Clamp(item.row, 0, state.rows - 1),
                    col = Clamp(item.col, 0, state.cols - 1),
                    targetRow = Clamp(item.targetRow, 0, state.rows - 1),
                    targetCol = Clamp(item.targetCol, 0, state.cols - 1),
                    length = Clamp(item.length, 0, 99),
                    color = string.IsNullOrEmpty(item.color) ? palette[index % palette.Length] : item.color,
                    groupId = item.groupId ?? "",
                    passColor = item.passColor ?? "",
                    alive = true
                });
                index++;
            }
        }

        public static List<CellData> MakeCells(int rows, int cols)
        {
            List<CellData> result = new List<CellData>(rows * cols);
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                    result.Add(new CellData { row = row, col = col, color = "", owner = -1, firstOwner = -1 });
            return result;
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }
    }
}
