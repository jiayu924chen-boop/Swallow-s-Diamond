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
    private void LoadBackgroundSprite(string relativePath)
    {
        backgroundSprite = LoadSpriteResource(relativePath);
        if (backgroundSprite == null)
        {
            Debug.LogWarning("Menu background resource not found: " + Path.ChangeExtension(relativePath.Replace('\\', '/'), null));
        }
    }

    private static Sprite LoadSpriteResource(string relativePath)
    {
        string resourcePath = Path.ChangeExtension(relativePath.Replace('\\', '/'), null);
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

        return null;
    }

    private void BindExistingUi()
    {
        EnsureEventSystemExists();

        root = root != null ? root : FindRect("Root");
        buttonLayer = buttonLayer != null ? buttonLayer : FindRect("ButtonLayer");
        decorationLayer = decorationLayer != null ? decorationLayer : FindRect("DecorationLayer");
        animationLayer = animationLayer != null ? animationLayer : FindRect("AnimationLayer");
        settingsPanel = settingsPanel != null ? settingsPanel : FindRect("SettingsPanel");
        backgroundImage = backgroundImage != null ? backgroundImage : FindImage("Root");
        coverBackgroundImage = coverBackgroundImage != null ? coverBackgroundImage : FindImage("MenuBackgroundImage");
        mainCharacterImage = mainCharacterImage != null ? mainCharacterImage : FindImage("MainCharacter");
        workbenchImage = workbenchImage != null ? workbenchImage : FindImage("workbench");
        statueNewObject = statueNewObject != null ? statueNewObject : FindChildRecursive(transform, "Statue_new", "StatueNew")?.gameObject;
        swallowsObject = swallowsObject != null ? swallowsObject : FindChildRecursive(transform, "Swallows", "Swallow")?.gameObject;

        ApplyExistingBackground();
        BindSettingsControls();
        if (IsSwallowsEndingPending())
        {
            StopNonSwallowsMenuAnimations();
        }
        else
        {
            BindChapterButtons();
            BindExistingDecorations();
            BindExistingAnimations();
        }
    }

    private static void EnsureEventSystemExists()
    {
        if (FindObjectOfType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        DontDestroyOnLoad(eventSystem);
    }

    private void ApplyExistingBackground()
    {
        if (backgroundImage != null)
        {
            backgroundImage.color = backgroundColor;
            backgroundImage.raycastTarget = false;
        }
        if (coverBackgroundImage != null && backgroundSprite != null)
        {
            coverBackgroundImage.sprite = backgroundSprite;
            coverBackgroundImage.color = Color.white;
            coverBackgroundImage.preserveAspect = true;
            coverBackgroundImage.raycastTarget = false;
        }
    }

    private void BindChapterButtons()
    {
        Button[] resolvedButtons = ResolveChapterButtons();
        chapterButtons = resolvedButtons;

        for (int i = 0; i < ChapterButtonCount; i++)
        {
            if (i >= resolvedButtons.Length || resolvedButtons[i] == null)
            {
                Debug.LogWarning("CarpetLevelMenu chapter button is missing: " + (i + 1));
                continue;
            }

            int index = i;
            MenuButtonConfig config = GetButtonConfig(index);
            ChapterState chapterState = GetChapterState(index);
            Button button = resolvedButtons[index];
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => StartConfiguredLevel(index));
            button.interactable = chapterState == ChapterState.Open;
            ApplyChapterButtonState(button, index, chapterState);

            Text text = button.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.font = uiFont;
                text.text = BuildChapterLabel(config, chapterState);
            }
        }
    }

    private static void ApplyChapterButtonState(Button button, int index, ChapterState chapterState)
    {
        if (button == null)
        {
            return;
        }

        ChapterButtonStateController stateController = button.GetComponent<ChapterButtonStateController>();
        if (stateController == null)
        {
            return;
        }

        int transition = ConsumePendingChapterTransition(index);
        switch (chapterState)
        {
            case ChapterState.Open:
                if (transition == ChapterTransitionLockToUnlock)
                {
                    stateController.PlayLockToUnlock(index < ChapterFiveIndex);
                }
                else
                {
                    stateController.SetUnlockState();
                }
                break;
            case ChapterState.Completed:
                if (transition == ChapterTransitionUnlockToFinish)
                {
                    stateController.PlayUnlockToFinish();
                }
                else
                {
                    stateController.SetFinishState();
                }
                break;
            default:
                stateController.SetLockState();
                break;
        }
    }

    private Button[] ResolveChapterButtons()
    {
        // Explicit prefab references remain stable when artists rename or move nodes.
        if (chapterButtons != null && chapterButtons.Length == ChapterButtonCount && chapterButtons.All(button => button != null))
        {
            return chapterButtons;
        }
        Button[] resolved = new Button[ChapterButtonCount];
        if (chapterButtons != null)
        {
            for (int i = 0; i < Mathf.Min(chapterButtons.Length, resolved.Length); i++)
            {
                resolved[i] = chapterButtons[i];
            }
        }

        Button[] candidates = (buttonLayer != null ? buttonLayer : transform).GetComponentsInChildren<Button>(true)
            .Where(button => button != null && IsChapterButtonName(button.name))
            .OrderByDescending(button => ((RectTransform)button.transform).anchoredPosition.y)
            .ToArray();

        for (int i = 0; i < resolved.Length && i < candidates.Length; i++)
        {
            if (resolved[i] == null)
            {
                resolved[i] = candidates[i];
            }
        }
        return resolved;
    }

    private static bool IsChapterButtonName(string value)
    {
        return !string.IsNullOrEmpty(value) && value.StartsWith("Button ", StringComparison.OrdinalIgnoreCase);
    }

    private void BindSettingsControls()
    {
        settingsButton = settingsButton != null ? settingsButton : FindButton("ImageButton Settings", "Settings");
        sfxButton = sfxButton != null ? sfxButton : FindButton("Toggle 音效");
        soundButton = soundButton != null ? soundButton : FindButton("Toggle 声音");
        vibrationButton = vibrationButton != null ? vibrationButton : FindButton("Toggle 震动");
        resetButton = resetButton != null ? resetButton : FindButton("Button 重置游戏");

        if (settingsButton != null)
        {
            if (settingsButtonSprite != null)
            {
                Image image = settingsButton.targetGraphic as Image ?? settingsButton.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = settingsButtonSprite;
                    image.preserveAspect = true;
                }
            }
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(ToggleSettingsPanel);
        }

        BindSettingButton(sfxButton, "音效", SfxKey, true, null);
        BindSettingButton(soundButton, "声音", SoundKey, true, ApplySoundSetting);
        BindSettingButton(vibrationButton, "震动", VibrationKey, true, null);

        if (resetButton != null)
        {
            resetButton.onClick.RemoveAllListeners();
            resetButton.onClick.AddListener(ResetAllProgress);
            Text text = resetButton.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.font = uiFont;
                text.text = "重置游戏";
            }
        }

        if (settingsPanel != null)
        {
            settingsPanel.gameObject.SetActive(false);
        }
    }

    private void BindSettingButton(Button button, string label, string key, bool defaultValue, Action onChanged)
    {
        if (button == null)
        {
            Debug.LogWarning("CarpetLevelMenu setting button is missing: " + label);
            return;
        }

        Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
        Text text = button.GetComponentInChildren<Text>(true);
        if (text != null)
        {
            text.font = uiFont;
        }

        Action refresh = () =>
        {
            bool enabled = GetBoolSetting(key, defaultValue);
            if (image != null)
            {
                image.color = enabled ? new Color(0.18f, 0.48f, 0.42f, 0.96f) : new Color(0.38f, 0.38f, 0.38f, 0.96f);
            }
            if (text != null)
            {
                text.text = label + (enabled ? " 开" : " 关");
            }
        };

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            SetBoolSetting(key, !GetBoolSetting(key, defaultValue));
            refresh();
            onChanged?.Invoke();
        });
        refresh();
    }

    private void BindExistingDecorations()
    {
        foreach (MenuDecorationConfig config in decorationConfigs)
        {
            if (config == null || string.IsNullOrEmpty(config.image))
            {
                continue;
            }

            Image image = ResolveDecorationImage(config);
            if (image == null)
            {
                Debug.LogWarning("CarpetLevelMenu decoration object is missing: " + config.id);
                continue;
            }

            Sprite sprite = LoadSpriteResource(config.image);
            if (sprite != null)
            {
                image.sprite = sprite;
            }
            image.color = ParseColor(config.color, Color.white);
            image.preserveAspect = true;
            image.raycastTarget = false;

            BindDecorationShadow(config, sprite);
            BuildDecorationFrameAnimation(image.rectTransform, image, config);
        }
    }

    private void BindDecorationShadow(MenuDecorationConfig config, Sprite sprite)
    {
        if (!config.shadow)
        {
            return;
        }

        Image shadowImage = FindImage("MenuDecorationShadow " + config.id);
        if (shadowImage == null)
        {
            return;
        }
        if (sprite != null)
        {
            shadowImage.sprite = sprite;
        }
        shadowImage.color = ParseColor(config.shadowColor, new Color(0.10f, 0.07f, 0.08f, 0.40f));
        shadowImage.raycastTarget = false;
    }

    private Image ResolveDecorationImage(MenuDecorationConfig config)
    {
        if (config.id.IndexOf("character", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return mainCharacterImage != null ? mainCharacterImage : FindImage("MainCharacter");
        }
        if (config.id.IndexOf("workbench", StringComparison.OrdinalIgnoreCase) >= 0 || config.id.IndexOf("bench", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return workbenchImage != null ? workbenchImage : FindImage("workbench");
        }

        return FindImage(config.id) ?? FindImage("MenuDecoration " + config.id);
    }

    private void BindExistingAnimations()
    {
        if (animationLayer == null)
        {
            return;
        }

        foreach (MonoBehaviour hook in backgroundAnimationHooks)
        {
            if (hook is ICarpetMenuBackgroundAnimation animationHook)
            {
                foreach (MenuAnimationConfig config in animationConfigs)
                {
                    animationHook.BuildAnimation(animationLayer, config);
                }
            }
        }
    }

    private RectTransform FindRect(params string[] names)
    {
        Transform found = FindChildRecursive(transform, names);
        return found as RectTransform;
    }

    private Image FindImage(params string[] names)
    {
        Transform found = FindChildRecursive(transform, names);
        return found != null ? found.GetComponent<Image>() : null;
    }

    private Button FindButton(params string[] names)
    {
        Transform found = FindChildRecursive(transform, names);
        return found != null ? found.GetComponent<Button>() : null;
    }

    private static Transform FindChildRecursive(Transform parent, params string[] names)
    {
        if (parent == null || names == null || names.Length == 0)
        {
            return null;
        }

        foreach (Transform child in parent)
        {
            foreach (string name in names)
            {
                if (string.Equals(child.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }

            Transform found = FindChildRecursive(child, names);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    private void BuildDecorationFrameAnimation(RectTransform item, Image image, MenuDecorationConfig config)
    {
        // Authored clips own visual properties. Legacy JSON frame playback is only
        // retained for decorations which have not been migrated to an Animator.
        Animator authoredAnimator = item.GetComponent<Animator>();
        if (authoredAnimator != null && authoredAnimator.runtimeAnimatorController != null)
        {
            return;
        }
        if (config.triggerSequences?.Length > 0 || config.triggerAnimationFolders?.Length > 0)
        {
            List<Sprite[]> sequences = new List<Sprite[]>();
            foreach (MenuFrameSequence sequence in config.triggerSequences ?? Array.Empty<MenuFrameSequence>())
            {
                if (sequence?.frames == null) continue;
                List<Sprite> framesByTick = new List<Sprite>();
                foreach (MenuFrameRun run in sequence.frames)
                {
                    if (run == null) continue;
                    Sprite sprite = LoadSpriteResource(run.image);
                    if (sprite == null) continue;
                    for (int tick = 0; tick < run.ticks; tick++) framesByTick.Add(sprite);
                }
                if (framesByTick.Count > 0) sequences.Add(framesByTick.ToArray());
            }
            foreach (string folder in config.triggerAnimationFolders ?? Array.Empty<string>())
            {
                Sprite[] sequence = LoadSpriteSequenceFolder(folder);
                if (sequence.Length > 0)
                {
                    sequences.Add(sequence);
                }
                else
                {
                    Debug.LogWarning("Menu decoration trigger animation folder has no frames: " + folder);
                }
            }

            if (sequences.Count > 0)
            {
                MenuDecorationTriggeredFrameAnimator triggeredAnimator = item.GetComponent<MenuDecorationTriggeredFrameAnimator>();
                if (triggeredAnimator == null)
                {
                    triggeredAnimator = item.gameObject.AddComponent<MenuDecorationTriggeredFrameAnimator>();
                }
                triggeredAnimator.Init(
                    item,
                    image,
                    image.sprite,
                    sequences.ToArray(),
                    item.anchoredPosition,
                    config.triggerIntervalSeconds,
                    config.triggerFrameSeconds,
                    config.breathAmplitude,
                    config.breathScale,
                    config.breathSeconds,
                    config.frameFadeSeconds);
                return;
            }
        }

        if (config.animationFrames == null || config.animationFrames.Length == 0)
        {
            return;
        }

        List<Sprite> frames = new List<Sprite>();
        foreach (string framePath in config.animationFrames)
        {
            Sprite frame = LoadSpriteResource(framePath);
            if (frame != null)
            {
                frames.Add(frame);
            }
            else
            {
                Debug.LogWarning("Menu decoration animation frame not found: " + Path.ChangeExtension(framePath.Replace('\\', '/'), null));
            }
        }

        if (frames.Count == 0)
        {
            return;
        }

        MenuDecorationFrameAnimator frameAnimator = item.GetComponent<MenuDecorationFrameAnimator>();
        if (frameAnimator == null)
        {
            frameAnimator = item.gameObject.AddComponent<MenuDecorationFrameAnimator>();
        }
        frameAnimator.Init(
            item,
            image,
            frames.ToArray(),
            config.animationDurations,
            item.anchoredPosition,
            config.breathAmplitude,
            config.breathScale,
            config.breathSeconds,
            config.frameFadeSeconds);
    }

    private static Sprite[] LoadSpriteSequenceFolder(string relativeFolder)
    {
        if (string.IsNullOrEmpty(relativeFolder))
        {
            return Array.Empty<Sprite>();
        }

        string resourcePath = Path.ChangeExtension(relativeFolder.Replace('\\', '/'), null).TrimEnd('/');
        Sprite[] sprites = Resources.LoadAll<Sprite>(resourcePath);
        if (sprites != null && sprites.Length > 0)
        {
            return sprites
                .OrderBy(sprite => ParseNumericSortKey(sprite.name))
                .ThenBy(sprite => sprite.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        Texture2D[] textures = Resources.LoadAll<Texture2D>(resourcePath);
        if (textures == null || textures.Length == 0)
        {
            return Array.Empty<Sprite>();
        }

        return textures
            .OrderBy(texture => ParseNumericSortKey(texture.name))
            .ThenBy(texture => texture.name, StringComparer.OrdinalIgnoreCase)
            .Select(texture => Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f)))
            .Where(sprite => sprite != null)
            .ToArray();
    }

    private static int ParseNumericSortKey(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return int.MaxValue;
        }

        int end = value.Length - 1;
        while (end >= 0 && !char.IsDigit(value[end]))
        {
            end--;
        }
        if (end < 0)
        {
            return int.MaxValue;
        }

        int start = end;
        while (start >= 0 && char.IsDigit(value[start]))
        {
            start--;
        }
        return int.TryParse(value.Substring(start + 1, end - start), out int number) ? number : int.MaxValue;
    }

    private static void ConfigureDecorationRect(RectTransform item, Vector2 position, Vector2 size, float rotation)
    {
        item.anchorMin = new Vector2(0.5f, 0.5f);
        item.anchorMax = new Vector2(0.5f, 0.5f);
        item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = position;
        item.sizeDelta = size;
        item.localEulerAngles = new Vector3(0f, 0f, rotation);
    }

    private static Vector2 ScaleDecorationSize(Vector2 size, Vector2 scale)
    {
        float x = scale.x > 0f ? scale.x : 1f;
        float y = scale.y > 0f ? scale.y : 1f;
        return new Vector2(size.x * x, size.y * y);
    }

    private static Vector2 ResolveDecorationSize(MenuDecorationConfig config, Sprite sprite)
    {
        float spriteWidth = Mathf.Max(1f, sprite.rect.width);
        float spriteHeight = Mathf.Max(1f, sprite.rect.height);
        float aspect = spriteHeight / spriteWidth;

        if (config.size.x > 0f)
        {
            return new Vector2(config.size.x, config.size.x * aspect);
        }
        if (config.size.y > 0f)
        {
            return new Vector2(config.size.y / aspect, config.size.y);
        }
        return new Vector2(spriteWidth, spriteHeight);
    }

    private void ToggleSettingsPanel()
    {
        AudioManager.PlaySfx(AudioSfx.UI);

        if (settingsPanel != null)
        {
            settingsPanel.gameObject.SetActive(!settingsPanel.gameObject.activeSelf);
        }
    }

    private static string BuildChapterLabel(MenuButtonConfig config, ChapterState chapterState)
    {
        string label = string.IsNullOrEmpty(config.label) ? "\u7ae0\u8282" : config.label;
        if (chapterState == ChapterState.Completed)
        {
            return label + "\n\u5df2\u5b8c\u6210";
        }
        if (chapterState == ChapterState.Locked)
        {
            return label + "\n\u672a\u89e3\u9501";
        }
        return label;
    }

    private static Color ChapterButtonColor(ChapterState chapterState)
    {
        switch (chapterState)
        {
            case ChapterState.Open:
                return new Color(0.18f, 0.43f, 0.50f, 0.96f);
            case ChapterState.Completed:
                return new Color(0.52f, 0.56f, 0.57f, 0.72f);
            default:
                return new Color(0.24f, 0.24f, 0.24f, 0.60f);
        }
    }

    private static Vector2 ResolveButtonSize(MenuButtonConfig config)
    {
        if (config != null && config.size.x > 0f && config.size.y > 0f)
        {
            return config.size;
        }
        return new Vector2(560f, 108f);
    }

    private static Vector2 ResolveButtonPosition(MenuButtonConfig config, int index, Vector2 size)
    {
        if (config != null && config.size.x > 0f && config.size.y > 0f)
        {
            return config.position;
        }

        float spacing = 42f;
        float totalHeight = ChapterButtonCount * size.y + (ChapterButtonCount - 1) * spacing;
        float topY = totalHeight * 0.5f - size.y * 0.5f;
        return new Vector2(0f, topY - index * (size.y + spacing));
    }

    private Button AddButton(RectTransform parent, string label, Color color, Action onClick)
    {
        RectTransform rect = AddRect("Button " + label, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        Text text = AddText(rect, label, 26, FontStyle.Bold, Color.white);
        Fill(text.rectTransform, 8);
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 72;
        return button;
    }

    private Button AddImageButton(RectTransform parent, string name, Sprite sprite, Action onClick)
    {
        if (sprite == null)
        {
            return AddButton(parent, name, new Color(0.30f, 0.30f, 0.30f, 0.92f), onClick);
        }

        RectTransform rect = AddRect("ImageButton " + name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = true;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 118;
        return button;
    }

    private Text AddText(RectTransform parent, string value, int size, FontStyle style, Color color)
    {
        RectTransform rect = AddRect("Text", parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = uiFont;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        Stretch(rect);
        return text;
    }

    private static RectTransform AddRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Fill(RectTransform rect, float inset = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Font LoadUiFont()
    {
        string[] candidates =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "SimHei",
            "Noto Sans CJK SC",
            "Arial"
        };

        Font font = Font.CreateDynamicFontFromOSFont(candidates, 16);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static Color ParseColor(string value, Color fallback)
    {
        if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out Color parsed))
        {
            return parsed;
        }
        return fallback;
    }
}
