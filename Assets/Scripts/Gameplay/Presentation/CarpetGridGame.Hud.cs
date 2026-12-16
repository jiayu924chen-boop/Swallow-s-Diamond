using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Gameplay HUD content and the legacy missing-prefab fallback.
public sealed partial class CarpetGridGame
{
    private void BuildMinimalGameUi(RectTransform root)
    {
        RectTransform levelTitle = AddRect("LevelTitle", root);
        levelTitle.anchorMin = new Vector2(0.5f, 1f);
        levelTitle.anchorMax = new Vector2(0.5f, 1f);
        levelTitle.pivot = new Vector2(0.5f, 1f);
        levelTitle.anchoredPosition = new Vector2(0, -28);
        levelTitle.sizeDelta = new Vector2(700, 136);
        if (levelWordSprite != null && levelDigitSprites.Any(sprite => sprite != null))
        {
            BuildLevelTitleImages(levelTitle);
        }
        else
        {
            currentLevelText = AddText(levelTitle, LevelTitleLabel, 54, FontStyle.Bold, Hex("#2b2b2b"));
            ApplyPixelLevelTitleStyle(currentLevelText);
            Fill(currentLevelText.rectTransform);
        }

        Button backButton = AddIconOnlyButton(root, "Back", Hex("#6a994e"), ReturnToMenuFromUi, 0);
        RectTransform backRect = backButton.transform as RectTransform;
        backRect.anchorMin = new Vector2(0f, 1f);
        backRect.anchorMax = new Vector2(0f, 1f);
        backRect.pivot = new Vector2(0f, 1f);
        backRect.anchoredPosition = new Vector2(26, -34);
        backRect.sizeDelta = new Vector2(186, 116);

        Button restartButton = AddIconOnlyButton(root, "Restart", Hex("#b56576"), RestartCurrentLevel, 1);
        RectTransform restartRect = restartButton.transform as RectTransform;
        restartRect.anchorMin = new Vector2(1f, 1f);
        restartRect.anchorMax = new Vector2(1f, 1f);
        restartRect.pivot = new Vector2(1f, 1f);
        restartRect.anchoredPosition = new Vector2(-34, -20);
        restartRect.sizeDelta = new Vector2(138, 154);

        RectTransform boardFrame = AddRect("BoardFrame", root);
        boardFrame.anchorMin = new Vector2(0.5f, 0.5f);
        boardFrame.anchorMax = new Vector2(0.5f, 0.5f);
        boardFrame.pivot = new Vector2(0.5f, 0.5f);
        boardFrame.anchoredPosition = new Vector2(0, -28);
        boardFrame.sizeDelta = new Vector2(1040, 1680);
        playBoardFrameSize = boardFrame.sizeDelta;

        RectTransform scroll = CreateBoardScroll(boardFrame);
        Stretch(scroll);

        backRect.SetAsLastSibling();
        restartRect.SetAsLastSibling();
    }

    private void BuildLevelTitleImages(RectTransform parent)
    {
        HorizontalLayoutGroup layout = parent.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = 10f;

        RectTransform wordRect = AddRect("LevelWord", parent);
        Image wordImage = wordRect.gameObject.AddComponent<Image>();
        wordImage.sprite = levelWordSprite;
        wordImage.color = Color.white;
        wordImage.preserveAspect = true;
        wordImage.raycastTarget = false;
        LayoutElement wordLayout = wordRect.gameObject.AddComponent<LayoutElement>();
        wordLayout.preferredWidth = SpriteWidthForHeight(levelWordSprite, LevelTitleArtHeight, 348);
        wordLayout.preferredHeight = LevelTitleArtHeight;

        levelTitleDigits = AddRect("LevelDigits", parent);
        HorizontalLayoutGroup digitLayout = levelTitleDigits.gameObject.AddComponent<HorizontalLayoutGroup>();
        digitLayout.childAlignment = TextAnchor.MiddleCenter;
        digitLayout.childControlWidth = true;
        digitLayout.childControlHeight = true;
        digitLayout.childForceExpandWidth = false;
        digitLayout.childForceExpandHeight = false;
        digitLayout.spacing = -6f;
        LayoutElement digitsLayout = levelTitleDigits.gameObject.AddComponent<LayoutElement>();
        digitsLayout.preferredHeight = LevelTitleArtHeight;
    }

    private void RenderHeader()
    {
        if (modeTitle != null) modeTitle.text = "关卡模式";
        if (activeHint != null)
        {
            int unfinished = state.carpets.Count(c => c.alive && (c.length > 0 || !Rules.IsAtAnySameColorTarget(c)));
            activeHint.text = state.victory ? "已通关" : (state.cells.Count == 0 ? "未载入关卡" : "剩余目标 " + unfinished);
        }
        if (boardInfo != null) boardInfo.text = state.cells.Count == 0 ? "棋盘未载入" : state.cols + " x " + state.rows + " | 当前关卡 " + (state.currentLevel > 0 ? state.currentLevel.ToString() : "未载入");
        if (paintedText != null) paintedText.text = "染色 " + state.cells.Count(c => !string.IsNullOrEmpty(c.color));
        if (carpetText != null) carpetText.text = "钻石 " + state.carpets.Count(c => c.alive);
        if (currentLevelText != null) currentLevelText.text = state.currentLevel > 0 ? LevelTitleLabel + " " + state.currentLevel : LevelTitleLabel;
        RenderLevelTitleSprites();
    }

    private void RenderLevelTitleSprites()
    {
        if (levelTitleDigits == null || renderedLevelTitle == state.currentLevel)
        {
            return;
        }

        renderedLevelTitle = state.currentLevel;
        ClearChildren(levelTitleDigits);

        if (state.currentLevel <= 0)
        {
            return;
        }

        string value = state.currentLevel.ToString();
        LayoutElement digitsLayout = levelTitleDigits.GetComponent<LayoutElement>();
        if (digitsLayout != null)
        {
            float preferredWidth = 0f;
            foreach (char ch in value)
            {
                int digit = ch - '0';
                if (digit >= 0 && digit < levelDigitSprites.Length)
                {
                    preferredWidth += SpriteWidthForHeight(levelDigitSprites[digit], LevelTitleArtHeight, digit == 1 ? 74 : 96);
                }
            }
            preferredWidth += Mathf.Max(0, value.Length - 1) * -6f;
            digitsLayout.preferredWidth = Mathf.Max(98, preferredWidth);
        }

        foreach (char ch in value)
        {
            int digit = ch - '0';
            if (digit < 0 || digit >= levelDigitSprites.Length || levelDigitSprites[digit] == null)
            {
                continue;
            }

            RectTransform digitRect = AddRect("Digit " + ch, levelTitleDigits);
            Image digitImage = digitRect.gameObject.AddComponent<Image>();
            digitImage.sprite = levelDigitSprites[digit];
            digitImage.color = Color.white;
            digitImage.preserveAspect = true;
            digitImage.raycastTarget = false;

            LayoutElement digitLayout = digitRect.gameObject.AddComponent<LayoutElement>();
            digitLayout.preferredWidth = SpriteWidthForHeight(levelDigitSprites[digit], LevelTitleArtHeight, digit == 1 ? 74 : 96);
            digitLayout.preferredHeight = LevelTitleArtHeight;
        }
    }

    private static float SpriteWidthForHeight(Sprite sprite, float height, float fallbackWidth)
    {
        if (sprite == null || sprite.rect.height <= 0f)
        {
            return fallbackWidth;
        }

        return sprite.rect.width / sprite.rect.height * height;
    }

    private void SetToast(string message)
    {
        if (toastText != null)
        {
            toastText.text = gardenBoard && message!=null ? message.Replace("颗钻石","只精灵").Replace("钻石","精灵") : message;
        }
    }
}
