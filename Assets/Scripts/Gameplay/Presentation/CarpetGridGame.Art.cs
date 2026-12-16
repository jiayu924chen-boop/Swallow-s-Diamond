using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Art configuration and asset loading. Empty JSON fields preserve Unity asset overrides.
public sealed partial class CarpetGridGame
{
    private GameArtConfig gameArtConfig;
    private bool artConfigLoaded;

    private void ApplyGameArtConfig(int requestedLevel)
    {
        ApplyBoardVisualConfig();
        if (!artConfigLoaded)
        {
            artConfigLoaded = true;
            string path = Path.Combine(Application.streamingAssetsPath, GameArtConfigPath);
            try
            {
                if (File.Exists(path))
                    gameArtConfig = JsonUtility.FromJson<GameArtConfig>(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Failed to read game art config: " + exception.Message);
            }
        }
        if (gameArtConfig == null) return;

        ApplyBaseArtConfig(gameArtConfig);
        GameArtChapterConfig chapter = ResolveChapterArtConfig(gameArtConfig, requestedLevel);
        if (chapter != null) ApplyChapterArtConfig(chapter);
    }

    private void ApplyBaseArtConfig(GameArtConfig config)
    {
        Sprite sprite = LoadSpriteResource(config.sceneBackground);
        if (sprite != null) sceneBackgroundSprite = sprite;
        sprite = LoadSpriteResource(config.boardBackground);
        if (sprite != null) boardBackgroundSprite = sprite;
        sprite = LoadSpriteResource(config.boardCell);
        if (sprite != null) boardCellSprite = sprite;
        sprite = LoadSpriteResource(config.carpet);
        if (sprite != null) carpetSprite = sprite;
        sprite = LoadSpriteResource(config.target);
        if (sprite != null) targetSprite = sprite;
        sprite = LoadSpriteResource(config.backIcon);
        if (sprite != null) backIconSprite = sprite;
        sprite = LoadSpriteResource(config.restartIcon);
        if (sprite != null) restartIconSprite = sprite;
        sceneBackgroundColor = ParseColor(config.sceneBackgroundColor, sceneBackgroundColor);
        boardBackgroundColor = ParseColor(config.boardBackgroundColor, boardBackgroundColor);
        emptyCellColor = ParseColor(config.emptyCellColor, emptyCellColor);
    }

    private void ApplyChapterArtConfig(GameArtChapterConfig config)
    {
        Sprite sprite = LoadSpriteResource(config.sceneBackground);
        if (sprite != null) sceneBackgroundSprite = sprite;
        sprite = LoadSpriteResource(config.boardBackground);
        if (sprite != null) boardBackgroundSprite = sprite;
        sprite = LoadSpriteResource(config.boardCell);
        if (sprite != null) boardCellSprite = sprite;
        sprite = LoadSpriteResource(config.carpet);
        if (sprite != null) carpetSprite = sprite;
        sprite = LoadSpriteResource(config.target);
        if (sprite != null) targetSprite = sprite;
        sceneBackgroundColor = ParseColor(config.sceneBackgroundColor, sceneBackgroundColor);
        boardBackgroundColor = ParseColor(config.boardBackgroundColor, boardBackgroundColor);
        emptyCellColor = ParseColor(config.emptyCellColor, emptyCellColor);
    }

    private void ApplyBoardVisualConfig()
    {
        visualConfig = Resources.Load<BoardVisualConfig>(BoardVisualConfigResourcePath);
        BoardVisualConfig config = visualConfig;
        if (config == null)
        {
            return;
        }

        targetCornerTrianglesSprite = config.targetCornerSprite;
        diamondHighlightSprite = config.diamondHighlightSprite;
        if (config.overrideBackgroundColor)
        {
            sceneBackgroundColor = config.backgroundColor;
            boardBackgroundColor = config.backgroundColor;
        }
        if (config.backgroundSprite != null)
        {
            sceneBackgroundSprite = config.backgroundSprite;
            boardBackgroundSprite = config.backgroundSprite;
        }
        if (config.boardCellSprite != null)
        {
            boardCellSprite = config.boardCellSprite;
        }
        if (config.overrideCellTint)
        {
            emptyCellColor = config.cellTint;
        }
    }

    private void LoadLevelDisplaySprites()
    {
        levelWordSprite = LoadSpriteResource("Art/Sprites/Gameplay/LevelDisplay/level_word");
        ApplyPointFilter(levelWordSprite);
        for (int i = 0; i < levelDigitSprites.Length; i++)
        {
            levelDigitSprites[i] = LoadSpriteResource("Art/Sprites/Gameplay/LevelDisplay/digit_" + i);
            ApplyPointFilter(levelDigitSprites[i]);
        }
        renderedLevelTitle = int.MinValue;
    }

    private static void ApplyPointFilter(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null)
        {
            return;
        }

        sprite.texture.filterMode = FilterMode.Point;
        sprite.texture.wrapMode = TextureWrapMode.Clamp;
    }

    private static GameArtChapterConfig ResolveChapterArtConfig(GameArtConfig config, int requestedLevel)
    {
        if (config.chapters == null || config.chapters.Length == 0)
        {
            return null;
        }

        int requestedChapter = CarpetLevelMenu.FindChapterForLevel(requestedLevel);
        if (requestedChapter < 0) requestedChapter = CarpetLevelFlow.RequestedButtonIndex;
        if (requestedChapter >= 0)
        {
            bool legacyZeroBased = config.chapters.Any(c => c != null && c.chapterIndex == 0);
            int index = legacyZeroBased ? requestedChapter : requestedChapter + 1;
            GameArtChapterConfig chapter = config.chapters.FirstOrDefault(c => c != null && c.chapterIndex == index);
            if (chapter != null) return chapter;
        }

        if (requestedLevel > 0)
        {
            return config.chapters.FirstOrDefault(c => c != null && c.levels != null && c.levels.Contains(requestedLevel));
        }
        return null;
    }

    private static Sprite LoadSpriteResource(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        string resourcePath = Path.ChangeExtension(path.Replace('\\', '/'), null);
        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite != null)
        {
            return sprite;
        }

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture != null)
        {
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        Debug.LogWarning("Game art resource not found: " + resourcePath);
        return null;
    }

    private static Color ParseColor(string value, Color fallback)
    {
        if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out Color parsed))
        {
            return parsed;
        }
        return fallback;
    }

    private static void ApplySprite(Image image, Sprite sprite)
    {
        if (image == null || sprite == null)
        {
            return;
        }
        image.sprite = sprite;
        image.type = Image.Type.Simple;
    }

    private Sprite GetBoardCellSprite(int row, int col)
    {
        return boardCellSprite != null ? boardCellSprite : visualConfig != null ? visualConfig.GetFallbackCell(row, col) : null;
    }

    private void ApplyRootBackground()
    {
        if (rootBackgroundImage == null)
        {
            return;
        }

        rootBackgroundImage.color = sceneBackgroundColor;
        rootBackgroundImage.sprite = sceneBackgroundSprite;
        rootBackgroundImage.type = Image.Type.Simple;
    }

    [Serializable]
    private sealed class GameArtConfig
    {
        public string sceneBackground = "";
        public string boardBackground = "";
        public string boardCell = "";
        public string carpet = "";
        public string target = "";
        public string backIcon = "Art/Sprites/Gameplay/icon_back_arrow.png";
        public string restartIcon = "Art/Sprites/Gameplay/icon_restart_arrow.png";
        public string sceneBackgroundColor = "";
        public string boardBackgroundColor = "";
        public string emptyCellColor = "";
        public GameArtChapterConfig[] chapters = Array.Empty<GameArtChapterConfig>();
    }

    [Serializable]
    private sealed class GameArtChapterConfig
    {
        public int chapterIndex;
        public int[] levels = Array.Empty<int>();
        public string sceneBackground = "";
        public string boardBackground = "";
        public string boardCell = "";
        public string carpet = "";
        public string target = "";
        public string sceneBackgroundColor = "";
        public string boardBackgroundColor = "";
        public string emptyCellColor = "";
    }
}
