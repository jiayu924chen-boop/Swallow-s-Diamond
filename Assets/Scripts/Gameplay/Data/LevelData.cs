using System;
using System.Collections.Generic;

namespace Diamond.Gameplay
{
    // JSON field names are a persisted compatibility contract.
    [Serializable]
    internal sealed class CarpetSave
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
    }

    internal sealed class LevelJsonSource
    {
        public readonly string name;
        public readonly string json;

        public LevelJsonSource(string name, string json)
        {
            this.name = name;
            this.json = json;
        }
    }

    [Serializable]
    internal sealed class LevelData
    {
        public int rows;
        public int cols;
        public List<CarpetSave> carpets = new List<CarpetSave>();
    }

    [Serializable]
    internal sealed class LevelFile
    {
        public LevelData level = new LevelData();
    }

    [Serializable]
    internal sealed class LevelSlot
    {
        public int number;
        public LevelData data;
    }

    [Serializable]
    internal sealed class LevelBank
    {
        public List<LevelSlot> levels = new List<LevelSlot>();
    }
}
