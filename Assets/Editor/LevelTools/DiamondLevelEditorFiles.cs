using System;
using System.IO;
using System.Linq;
using System.Text;
using Diamond.Gameplay;
using UnityEditor;
using UnityEngine;

internal static class DiamondLevelEditorFiles
{
    internal const string Folder = "Assets/Resources/Data/Levels";
    internal static LevelData Copy(LevelData data) => JsonUtility.FromJson<LevelData>(JsonUtility.ToJson(data));
    internal static string Json(LevelData data)
    {
        LevelData copy = Copy(data);
        for (int i = 0; i < copy.carpets.Count; i++) copy.carpets[i].id = i + 1;
        return JsonUtility.ToJson(copy, true) + "\n";
    }

    internal static LevelData Read(string path)
    {
        if (!LevelRepository.TryLoadLevelJson(File.ReadAllText(path, Encoding.UTF8), out LevelData data, out string error))
            throw new InvalidDataException(error);
        // Default fields exactly as the runtime mapper does, without clipping invalid data.
        for (int i = 0; i < data.carpets.Count; i++)
        {
            CarpetSave p = data.carpets[i];
            if (p == null) throw new InvalidDataException("钻石数据为空");
            p.id = i + 1;
            if (string.IsNullOrEmpty(p.color)) p.color = DiamondLevelEditorSession.Palette[i % DiamondLevelEditorSession.Palette.Length];
            p.groupId = p.groupId ?? ""; p.passColor = p.passColor ?? "";
        }
        error = Validate(data);
        if (error != "") throw new InvalidDataException(error);
        return data;
    }

    internal static string Validate(LevelData data)
    {
        if (data == null || data.rows < 1 || data.rows > 99 || data.cols < 1 || data.cols > 99) return "行列必须为 1–99";
        if (data.carpets == null || data.carpets.Count == 0) return "至少添加一个钻石后再试玩或保存";
        if (data.carpets.Count > Math.Min(99, data.rows * data.cols)) return "钻石数量超过游戏上限（99 或格数）";
        for (int i = 0; i < data.carpets.Count; i++)
        {
            CarpetSave p = data.carpets[i];
            string prefix = "钻石 #" + (i + 1) + "：";
            if (p == null) return prefix + "数据为空";
            if (p.row < 0 || p.row >= data.rows || p.col < 0 || p.col >= data.cols ||
                p.targetRow < 0 || p.targetRow >= data.rows || p.targetCol < 0 || p.targetCol >= data.cols) return prefix + "起点或目标越界，请调整坐标或增大棋盘";
            if (p.length < 0 || p.length > 99) return prefix + "步数必须为 0–99";
            if (!ColorUtility.TryParseHtmlString(p.color, out _)) return prefix + "颜色不合法";
            if (!string.IsNullOrEmpty(p.passColor) && !ColorUtility.TryParseHtmlString(p.passColor, out _)) return prefix + "借道颜色不合法";
        }
        return "";
    }

    internal static string Warning(LevelData data)
    {
        if (data.carpets.GroupBy(p => p.targetRow + "," + p.targetCol).Any(g => g.Count() > 1)) return "有目标格重叠，可能无法同时获胜；请试玩确认。";
        if (data.carpets.GroupBy(p => p.row + "," + p.col).Any(g => g.Count() > 1)) return "有起点叠放，点击同格可循环选择，也可从右侧列表选择。";
        return "";
    }

    internal static void Write(string path, LevelData data)
    {
        string error = Validate(data);
        if (error != "") throw new InvalidDataException(error);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        // Replace file contents only; preserve existing Unity .meta/GUID files.
        File.WriteAllText(path, Json(data), new UTF8Encoding(false));
        AssetDatabase.Refresh();
    }
}
