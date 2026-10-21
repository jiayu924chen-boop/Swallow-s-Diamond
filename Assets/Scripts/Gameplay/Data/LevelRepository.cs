using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Diamond.Gameplay
{
    // All packaged/legacy level access and JSON parsing is isolated from the controller.
    internal sealed class LevelRepository
    {
        internal const string ResourceFolder = "Data/Levels";
        private const string LegacyLevelFolder = "levels";
        private const string SaveKey = "carpet-grid-unity-levels-v1";

        public void LoadInto(IDictionary<int, LevelData> levels)
        {
            levels.Clear();
            foreach (LevelJsonSource entry in GetLevelJsonSources())
            {
                if (!TryGetNumericLevelNumber(entry.name, out int number)) continue;
                if (TryLoadLevelJson(entry.json, out LevelData data, out string error)) levels[number] = data;
                else Debug.LogWarning("Failed to load level JSON " + entry.name + ": " + error);
            }
        }
        private IEnumerable<LevelJsonSource> GetLevelJsonSources()
        {
            foreach (TextAsset levelAsset in Resources.LoadAll<TextAsset>(ResourceFolder))
            {
                if (levelAsset != null && !string.IsNullOrWhiteSpace(levelAsset.text))
                {
                    yield return new LevelJsonSource(levelAsset.name, levelAsset.text);
                }
            }

            foreach (string path in GetLegacyLevelJsonPaths())
            {
                string json;
                string error;
                if (TryReadLevelJsonFile(path, out json, out error))
                {
                    yield return new LevelJsonSource(path, json);
                }
                else
                {
                    Debug.LogWarning("Failed to read level JSON " + path + ": " + error);
                }
            }
        }

        private IEnumerable<string> GetLegacyLevelJsonPaths()
        {
            string assetLevelFolder = Path.Combine(Application.dataPath, LegacyLevelFolder);
            if (Directory.Exists(assetLevelFolder))
            {
                foreach (string path in Directory.GetFiles(assetLevelFolder, "*.json", SearchOption.TopDirectoryOnly))
                {
                    yield return path;
                }
                yield break;
            }

            string streamingLevelFolder = Path.Combine(Application.streamingAssetsPath, "Levels");
            if (Directory.Exists(streamingLevelFolder))
            {
                foreach (string path in Directory.GetFiles(streamingLevelFolder, "*.json", SearchOption.TopDirectoryOnly))
                {
                    yield return path;
                }
            }
        }

        internal static bool TryGetNumericLevelNumber(string path, out int levelNumber)
        {
            levelNumber = 0;
            string name = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (name.All(char.IsDigit))
            {
                return int.TryParse(name, out levelNumber) && levelNumber > 0;
            }

            int end = name.Length - 1;
            while (end >= 0 && !char.IsDigit(name[end]))
            {
                end--;
            }
            if (end < 0)
            {
                return false;
            }

            int start = end;
            while (start >= 0 && char.IsDigit(name[start]))
            {
                start--;
            }

            string digits = name.Substring(start + 1, end - start);
            return int.TryParse(digits, out levelNumber) && levelNumber > 0;
        }

        private static bool TryReadLevelJsonFile(string path, out string json, out string error)
        {
            json = "";
            error = "";
            try
            {
                json = File.ReadAllText(path);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        internal static bool TryLoadLevelJson(string json, out LevelData data, out string error)
        {
            data = null;
            error = "";
            try
            {
                LevelData direct = JsonUtility.FromJson<LevelData>(json);
                if (IsUsableLevelData(direct))
                {
                    data = direct;
                    return true;
                }

                LevelFile wrapped = JsonUtility.FromJson<LevelFile>(json);
                if (wrapped != null && IsUsableLevelData(wrapped.level))
                {
                    data = wrapped.level;
                    return true;
                }

                error = "Expected LevelData JSON with rows, cols and carpets.";
                return false;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        internal static bool IsUsableLevelData(LevelData data)
        {
            return data != null && data.rows > 0 && data.cols > 0 && data.carpets != null && data.carpets.Count > 0;
        }

        public void PersistSavedLevels(IDictionary<int, LevelData> savedLevels)
        {
            LevelBank bank = new LevelBank();
            foreach (KeyValuePair<int, LevelData> pair in savedLevels.OrderBy(p => p.Key))
            {
                bank.levels.Add(new LevelSlot { number = pair.Key, data = pair.Value });
            }
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(bank));
            PlayerPrefs.Save();
        }

    }
}
