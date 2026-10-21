using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class CarpetLevelMenu
{
    private void BuildUi()
    {
        GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = AddRect("Root", canvasObject.transform);
        Stretch(root);
        Image background = root.gameObject.AddComponent<Image>();
        background.color = backgroundColor;
        background.raycastTarget = false;
        AddCoverBackground(root);

        RectTransform decorationLayer = AddRect("DecorationLayer", root);
        Stretch(decorationLayer);
        BuildDecorations(decorationLayer);

        RectTransform animationLayer = AddRect("AnimationLayer", root);
        Stretch(animationLayer);
        BuildBackgroundAnimations(animationLayer);

        RectTransform buttonLayer = AddRect("ButtonLayer", root);
        Stretch(buttonLayer);

        for (int i = 0; i < ChapterButtonCount; i++)
        {
            int index = i;
            MenuButtonConfig config = GetButtonConfig(index);
            ChapterState chapterState = GetChapterState(index);
            Button button = AddButton(buttonLayer, BuildChapterLabel(config, chapterState), ChapterButtonColor(chapterState), () => StartConfiguredLevel(index));
            button.interactable = chapterState == ChapterState.Open;

            RectTransform buttonRect = button.transform as RectTransform;
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            Vector2 buttonSize = ResolveButtonSize(config);
            buttonRect.sizeDelta = buttonSize;
            buttonRect.anchoredPosition = ResolveButtonPosition(config, index, buttonSize);
            buttonRect.localEulerAngles = new Vector3(0f, 0f, config.rotation);
        }

        Button settingsButton = AddImageButton(root, "Settings", settingsButtonSprite, ToggleSettingsPanel);
        RectTransform settingsButtonRect = settingsButton.transform as RectTransform;
        settingsButtonRect.anchorMin = new Vector2(1f, 1f);
        settingsButtonRect.anchorMax = new Vector2(1f, 1f);
        settingsButtonRect.pivot = new Vector2(1f, 1f);
        settingsButtonRect.anchoredPosition = new Vector2(-36, -36);
        settingsButtonRect.sizeDelta = new Vector2(92, 92);

        BuildSettingsPanel(root);
    }

    private void AddCoverBackground(RectTransform root)
    {
        if (backgroundSprite == null)
        {
            return;
        }

        RectTransform backgroundRect = AddRect("MenuBackgroundImage", root);
        backgroundRect.anchorMin = new Vector2(0.5f, 0.5f);
        backgroundRect.anchorMax = new Vector2(0.5f, 0.5f);
        backgroundRect.pivot = new Vector2(0.5f, 0.5f);
        backgroundRect.anchoredPosition = Vector2.zero;

        float spriteAspect = backgroundSprite.rect.width / Mathf.Max(1f, backgroundSprite.rect.height);
        float screenAspect = 1080f / 1920f;
        float width = 1080f;
        float height = 1920f;
        if (spriteAspect > screenAspect)
        {
            width = height * spriteAspect;
        }
        else
        {
            height = width / Mathf.Max(0.01f, spriteAspect);
        }
        backgroundRect.sizeDelta = new Vector2(width, height);

        Image backgroundImage = backgroundRect.gameObject.AddComponent<Image>();
        backgroundImage.sprite = backgroundSprite;
        backgroundImage.color = Color.white;
        backgroundImage.preserveAspect = true;
        backgroundImage.raycastTarget = false;
    }

    private void BuildDecorations(RectTransform layer)
    {
        foreach (MenuDecorationConfig config in decorationConfigs)
        {
            if (config == null || string.IsNullOrEmpty(config.image))
            {
                continue;
            }

            Sprite sprite = LoadSpriteResource(config.image);
            if (sprite == null)
            {
                Debug.LogWarning("Menu decoration resource not found: " + Path.ChangeExtension(config.image.Replace('\\', '/'), null));
                continue;
            }

            Vector2 size = ResolveDecorationSize(config, sprite);
            if (config.shadow)
            {
                RectTransform shadow = AddRect("MenuDecorationShadow " + config.id, layer);
                ConfigureDecorationRect(shadow, config.position + config.shadowOffset, ScaleDecorationSize(size, config.shadowScale), config.rotation);

                Image shadowImage = shadow.gameObject.AddComponent<Image>();
                shadowImage.sprite = sprite;
                shadowImage.color = ParseColor(config.shadowColor, new Color(0.10f, 0.07f, 0.08f, 0.40f));
                shadowImage.preserveAspect = false;
                shadowImage.raycastTarget = false;
            }

            RectTransform item = AddRect("MenuDecoration " + config.id, layer);
            ConfigureDecorationRect(item, config.position, size, config.rotation);

            Image image = item.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = ParseColor(config.color, Color.white);
            image.preserveAspect = true;
            image.raycastTarget = false;

            BuildDecorationFrameAnimation(item, image, config);
        }
    }

    private void BuildBackgroundAnimations(RectTransform layer)
    {
        foreach (MenuAnimationConfig config in animationConfigs)
        {
            CreateBuiltInAnimation(layer, config);
        }

        foreach (MonoBehaviour hook in backgroundAnimationHooks)
        {
            if (hook is ICarpetMenuBackgroundAnimation animationHook)
            {
                foreach (MenuAnimationConfig config in animationConfigs)
                {
                    animationHook.BuildAnimation(layer, config);
                }
            }
        }
    }

    private void BuildSettingsPanel(RectTransform root)
    {
        settingsPanel = AddRect("SettingsPanel", root);
        settingsPanel.anchorMin = new Vector2(0f, 1f);
        settingsPanel.anchorMax = new Vector2(1f, 1f);
        settingsPanel.pivot = new Vector2(0.5f, 1f);
        settingsPanel.anchoredPosition = new Vector2(0f, -148f);
        settingsPanel.sizeDelta = new Vector2(-72f, 260f);

        Image panelImage = settingsPanel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.14f, 0.13f, 0.12f, 0.90f);

        VerticalLayoutGroup panelLayout = settingsPanel.gameObject.AddComponent<VerticalLayoutGroup>();
        panelLayout.padding = new RectOffset(18, 18, 18, 18);
        panelLayout.spacing = 16;
        panelLayout.childAlignment = TextAnchor.MiddleCenter;
        panelLayout.childControlWidth = true;
        panelLayout.childControlHeight = true;
        panelLayout.childForceExpandWidth = true;
        panelLayout.childForceExpandHeight = false;

        RectTransform toggleRow = AddRect("SettingToggles", settingsPanel);
        toggleRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
        HorizontalLayoutGroup rowLayout = toggleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 10;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = false;

        AddSettingToggle(toggleRow, "音效", SfxKey, true, null);
        AddSettingToggle(toggleRow, "声音", SoundKey, true, ApplySoundSetting);
        AddSettingToggle(toggleRow, "震动", VibrationKey, true, null);

        Button resetButton = AddButton(settingsPanel, "重置游戏", new Color(0.72f, 0.27f, 0.27f, 0.96f), ResetAllProgress);
        resetButton.gameObject.GetComponent<LayoutElement>().preferredHeight = 58;

        settingsPanel.gameObject.SetActive(false);
    }

    private Button AddSettingToggle(RectTransform parent, string label, string key, bool defaultValue, Action onChanged)
    {
        RectTransform item = AddRect("Toggle " + label, parent);
        item.gameObject.AddComponent<LayoutElement>().preferredHeight = 46;

        Button button = item.gameObject.AddComponent<Button>();
        Image image = item.gameObject.AddComponent<Image>();
        button.targetGraphic = image;
        Text text = AddText(item, "", 18, FontStyle.Bold, Color.white);
        Fill(text.rectTransform, 6);

        Action refresh = () =>
        {
            bool enabled = GetBoolSetting(key, defaultValue);
            image.color = enabled ? new Color(0.18f, 0.48f, 0.42f, 0.96f) : new Color(0.38f, 0.38f, 0.38f, 0.96f);
            text.text = label + (enabled ? " \u5f00" : " \u5173");
        };

        button.onClick.AddListener(() =>
        {
            SetBoolSetting(key, !GetBoolSetting(key, defaultValue));
            refresh();
            onChanged?.Invoke();
        });
        refresh();
        return button;
    }

    private void CreateBuiltInAnimation(RectTransform layer, MenuAnimationConfig config)
    {
        if (config == null || string.Equals(config.type, "custom", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        RectTransform item = AddRect("MenuAnimation " + config.id, layer);
        item.anchorMin = new Vector2(0.5f, 0.5f);
        item.anchorMax = new Vector2(0.5f, 0.5f);
        item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = config.position;
        item.sizeDelta = config.size;

        Image image = item.gameObject.AddComponent<Image>();
        image.color = ParseColor(config.color, new Color(1f, 1f, 1f, 0.18f));
        item.gameObject.AddComponent<CarpetMenuBackgroundTween>().Init(config.position, config.speed);
    }
}
