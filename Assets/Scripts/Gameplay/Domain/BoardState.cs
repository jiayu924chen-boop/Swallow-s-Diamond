using System;
using System.Collections.Generic;

namespace Diamond.Gameplay
{
    // Runtime board data contains no scene objects, input, audio or UI references.
    internal class BoardState
    {
        public int rows = 8;
        public int cols = 8;
        public List<CellData> cells = new List<CellData>();
        public List<Carpet> carpets = new List<Carpet>();
        public bool victory;
    }
    [Serializable]
    internal sealed class CellData
    {
        public int row;
        public int col;
        public string color = "";
        public int owner = -1;
        public int firstOwner = -1;
    }

    [Serializable]
    internal sealed class Carpet
    {
        public int id;
        public int row;
        public int col;
        public int targetRow;
        public int targetCol;
        public int length;
        public string color = "";
        public string groupId = "";
        public string passColor = "";
        public bool alive = true;
        public int steps;
        public bool hasMoveDirection;
        public int lastDirectionRow;
        public int lastDirectionCol;
        public List<MoveRecord> history = new List<MoveRecord>();
    }

    [Serializable]
    internal sealed class MoveRecord
    {
        public int fromRow;
        public int fromCol;
        public int toRow;
        public int toCol;
        public string previousColor = "";
        public int previousOwner = -1;
        public int previousFirstOwner = -1;
        public string borrowedColor = "";
        public int borrowedOwner = -1;
        public int carpetId;
        public int cost;
    }

    internal sealed class MoveInfo
    {
        public bool ok;
        public bool undo;
        public int cost;
        public string message = "";

        public static MoveInfo Ok(bool undo, int cost)
        {
            return new MoveInfo { ok = true, undo = undo, cost = cost };
        }

        public static MoveInfo Blocked(string message)
        {
            return new MoveInfo { ok = false, message = message };
        }
    }

    internal sealed class MovePlan
    {
        public Carpet carpet;
        public int row;
        public int col;
        public MoveInfo moveInfo;
    }
}
