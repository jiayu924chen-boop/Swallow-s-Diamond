using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One-time migration of the web prototype's generated visuals into editable Unity assets.</summary>
public static class DiamondPresentationBaker
{
    private const string GeneratedDirectory = "Assets/Art/Sprites/Gameplay/Generated";
    private const string AnimationDirectory = "Assets/Art/Animation/UI";
    private const string ConfigDirectory = "Assets/Resources/Config";
    private const string HudPath = "Assets/Resources/Prefabs/Gameplay/GameHud.prefab";
    private const string ArrowPath = "Assets/Resources/Prefabs/UI/UnlockArrowPointer.prefab";
    private const int ProceduralBoardCellSize = 64;
    private const int TileColumns = 16;
    private const int TileRows = 16;

    [MenuItem("Swallow Diamond/Presentation/Bake Missing Native Assets")]
    public static void BakeMissingAssets()
    {
        Directory.CreateDirectory(GeneratedDirectory);
        Directory.CreateDirectory(AnimationDirectory);
        Directory.CreateDirectory(ConfigDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(HudPath));
        Directory.CreateDirectory(Path.GetDirectoryName(ArrowPath));
        AssetDatabase.Refresh();
        BakeTextureAssets();
        BakeUiAnimations();
        BakeHud();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        ValidateGeneratedAssets();
    }

    [MenuItem("Swallow Diamond/Presentation/Validate Native Assets")]
    public static void ValidateGeneratedAssets()
    {
        BoardVisualConfig visuals = AssetDatabase.LoadAssetAtPath<BoardVisualConfig>(ConfigDirectory + "/BoardVisualConfig.asset");
        Require(visuals != null && visuals.targetCornerSprite != null && visuals.diamondHighlightSprite != null,
            "BoardVisualConfig overlay sprites are missing.");
        Require(visuals.fallbackCellSprites != null && visuals.fallbackCellSprites.Length >= TileColumns * TileRows,
            "BoardVisualConfig baked tile atlas is incomplete.");
        GameObject hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
        Require(hud != null && hud.GetComponent<GameHudView>() != null && hud.GetComponent<GameHudView>().HasRequiredBindings,
            "GameHud prefab is missing required serialized bindings.");
        UiAnimationConfig ui = AssetDatabase.LoadAssetAtPath<UiAnimationConfig>(ConfigDirectory + "/UiAnimationConfig.asset");
        Require(ui != null && ui.buttonPressController != null && ui.unlockArrowPrefab != null,
            "UI animation config is incomplete.");
        Require(ui.unlockArrowPrefab.GetComponent<UnlockArrowPointerMotion>() != null
            && ui.unlockArrowPrefab.GetComponentInChildren<RawImage>(true) != null,
            "Unlock-arrow prefab needs its motion component and graphic.");
        Debug.Log("Diamond native presentation validation passed: HUD bindings, baked sprites and UI animation resources.");
    }

    private static void BakeTextureAssets()
    {
        string atlasPath = GeneratedDirectory + "/BoardMarbleTiles.png";
        if (!File.Exists(atlasPath))
        {
            int width = TileColumns * ProceduralBoardCellSize;
            int height = TileRows * ProceduralBoardCellSize;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[width * height];
            for (int row = 0; row < TileRows; row++)
            for (int col = 0; col < TileColumns; col++)
            for (int y = 0; y < ProceduralBoardCellSize; y++)
            for (int x = 0; x < ProceduralBoardCellSize; x++)
                pixels[(row * ProceduralBoardCellSize + y) * width + col * ProceduralBoardCellSize + x] = BoardCellPixel(row, col, x, y);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(atlasPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = ConfigureSpriteImporter(atlasPath);
            importer.spriteImportMode = SpriteImportMode.Multiple;
            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            Require(provider != null, "The 2D Sprite package did not supply a texture data provider.");
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] slices = new SpriteRect[TileColumns * TileRows];
            for (int row = 0; row < TileRows; row++)
            for (int col = 0; col < TileColumns; col++)
            {
                string sliceName = "BoardCell_r" + row.ToString("00") + "_c" + col.ToString("00");
                slices[row * TileColumns + col] = new SpriteRect
                {
                    name = sliceName,
                    // Stable IDs survive a clean reimport. Existing atlases are never resliced by this command.
                    spriteID = new GUID(Hash128.Compute("SwallowDiamond/BoardMarbleTiles/" + sliceName).ToString()),
                    rect = new Rect(col * ProceduralBoardCellSize, row * ProceduralBoardCellSize, ProceduralBoardCellSize, ProceduralBoardCellSize),
                    pivot = new Vector2(0.5f, 0.5f), alignment = SpriteAlignment.Center
                };
            }
            provider.SetSpriteRects(slices);
            ISpriteNameFileIdDataProvider names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            Require(names != null, "The sprite importer did not supply stable name-to-ID mappings.");
            names.SetNameFileIdPairs(slices.Select(slice => new SpriteNameFileIdPair(slice.name, slice.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        string cornersPath = GeneratedDirectory + "/TargetCorners.png";
        WriteSpriteIfMissing(cornersPath, (x, y) =>
        {
            float center = (ProceduralBoardCellSize - 1) * 0.5f;
            float distance = Mathf.Abs(x - center) / center + Mathf.Abs(y - center) / center;
            return distance > 1f ? Color.white : new Color(1f, 1f, 1f, 0f);
        });
        string highlightPath = GeneratedDirectory + "/DiamondHighlight.png";
        WriteSpriteIfMissing(highlightPath, HighlightPixel);

        BoardVisualConfig config = GetOrCreate<BoardVisualConfig>(ConfigDirectory + "/BoardVisualConfig.asset");
        if (config.fallbackCellSprites == null || config.fallbackCellSprites.Length == 0)
        {
            config.variantColumns = TileColumns;
            config.variantRows = TileRows;
            config.fallbackCellSprites = AssetDatabase.LoadAllAssetsAtPath(atlasPath).OfType<Sprite>().OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();
        }
        if (config.targetCornerSprite == null) config.targetCornerSprite = AssetDatabase.LoadAssetAtPath<Sprite>(cornersPath);
        if (config.diamondHighlightSprite == null) config.diamondHighlightSprite = AssetDatabase.LoadAssetAtPath<Sprite>(highlightPath);
        EditorUtility.SetDirty(config);
    }

    private static Color HighlightPixel(int x, int y)
    {
        float center = (ProceduralBoardCellSize - 1) * 0.5f;
        float dx = x - center;
        float dy = y - center;
        bool inside = Mathf.Abs(dx) + Mathf.Abs(dy) <= ProceduralBoardCellSize * 0.43f;
        Color pixel = new Color(1f, 1f, 1f, 0f);
        if (inside && dx < -4f && dy > 5f && Mathf.Repeat(x, 4) < 2f) pixel.a = 0.22f;
        if (inside && Mathf.Abs(dx + dy) < 3.2f && dy > -8f) pixel.a = 0.16f;
        if (inside && x >= 20 && x <= 30 && y >= 39 && y <= 49 && Mathf.Abs((x - 20) - (y - 39)) <= 2) pixel.a = 0.58f;
        return pixel;
    }

    private static void WriteSpriteIfMissing(string path, Func<int, int, Color> pixel)
    {
        if (File.Exists(path)) return;
        Texture2D texture = new Texture2D(ProceduralBoardCellSize, ProceduralBoardCellSize, TextureFormat.RGBA32, false);
        for (int y = 0; y < ProceduralBoardCellSize; y++)
        for (int x = 0; x < ProceduralBoardCellSize; x++) texture.SetPixel(x, y, pixel(x, y));
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        ConfigureSpriteImporter(path).SaveAndReimport();
    }

    private static TextureImporter ConfigureSpriteImporter(string path)
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ProceduralBoardCellSize;
        importer.filterMode = FilterMode.Point;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.isReadable = false;
        return importer;
    }

    private static void BakeUiAnimations()
    {
        AnimationClip normal = GetPoseClip("ButtonNormal", 1f);
        AnimationClip pressed = GetPoseClip("ButtonPressed", 0.9f);
        string controllerPath = AnimationDirectory + "/ButtonPress.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Pressed", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState normalState = machine.AddState("Normal");
            normalState.motion = normal;
            AnimatorState pressedState = machine.AddState("Pressed");
            pressedState.motion = pressed;
            machine.defaultState = normalState;
            AddButtonTransition(normalState, pressedState, AnimatorConditionMode.If);
            AddButtonTransition(pressedState, normalState, AnimatorConditionMode.IfNot);
        }

        string arrowClipPath = AnimationDirectory + "/UnlockArrowPulse.anim";
        AnimationClip arrowClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(arrowClipPath);
        if (arrowClip == null)
        {
            arrowClip = new AnimationClip { name = "UnlockArrowPulse", frameRate = 60f };
            Keyframe[] frames = new Keyframe[61];
            for (int i = 0; i <= 60; i++)
            {
                float t = i / 60f;
                float slope = Mathf.Cos(t * Mathf.PI * 2f) * Mathf.PI * 2f * 20f / 0.9f;
                frames[i] = new Keyframe(t * 0.9f, Mathf.Sin(t * Mathf.PI * 2f) * 20f, slope, slope);
            }
            arrowClip.SetCurve("Visual", typeof(RectTransform), "m_AnchoredPosition.x", new AnimationCurve(frames));
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(arrowClip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(arrowClip, settings);
            AssetDatabase.CreateAsset(arrowClip, arrowClipPath);
        }
        string arrowControllerPath = AnimationDirectory + "/UnlockArrow.controller";
        AnimatorController arrowController = AssetDatabase.LoadAssetAtPath<AnimatorController>(arrowControllerPath);
        if (arrowController == null)
        {
            arrowController = AnimatorController.CreateAnimatorControllerAtPath(arrowControllerPath);
            AnimatorState state = arrowController.layers[0].stateMachine.AddState("Pulse");
            state.motion = arrowClip;
            arrowController.layers[0].stateMachine.defaultState = state;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPath) == null)
        {
            GameObject root = new GameObject("UnlockArrowPointer", typeof(RectTransform), typeof(Animator), typeof(UnlockArrowPointerMotion));
            try
            {
                Animator animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = arrowController;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                RectTransform visual = Rect("Visual", root.transform);
                Stretch(visual);
                RawImage graphic = visual.gameObject.AddComponent<RawImage>();
                graphic.texture = Resources.Load<Texture2D>("Art/Sprites/Menu/unlock_arrow");
                Require(graphic.texture != null, "Unlock arrow texture could not be loaded.");
                graphic.raycastTarget = false;
                PrefabUtility.SaveAsPrefabAsset(root, ArrowPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        UiAnimationConfig config = GetOrCreate<UiAnimationConfig>(ConfigDirectory + "/UiAnimationConfig.asset");
        if (config.buttonPressController == null) config.buttonPressController = controller;
        if (config.unlockArrowPrefab == null) config.unlockArrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPath);
        EditorUtility.SetDirty(config);
    }

    private static AnimationClip GetPoseClip(string name, float scale)
    {
        string path = AnimationDirectory + "/" + name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null) return clip;
        clip = new AnimationClip { name = name, frameRate = 60f };
        foreach (string axis in new[] { "x", "y", "z" })
            clip.SetCurve("", typeof(RectTransform), "m_LocalScale." + axis, AnimationCurve.Constant(0f, 1f, scale));
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static void AddButtonTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode condition)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = 0.08f;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        transition.AddCondition(condition, 0f, "Pressed");
    }

    private static void BakeHud()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(HudPath) != null) return;
        GameObject canvasObject = new GameObject("GameHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(GameHudView));
        try
        {
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = Rect("Root", canvasObject.transform);
            Stretch(root);
            Image background = root.gameObject.AddComponent<Image>();
            background.color = Color.white;

            RectTransform title = Rect("LevelTitle", root);
            Position(title, new Vector2(0.5f, 1f), new Vector2(0, -28), new Vector2(700, 136));
            HorizontalLayoutGroup titleLayout = title.gameObject.AddComponent<HorizontalLayoutGroup>();
            ConfigureTitleLayout(titleLayout, 10f);
            RectTransform wordRect = Rect("LevelWord", title);
            Image word = wordRect.gameObject.AddComponent<Image>();
            word.sprite = Resources.Load<Sprite>("Art/Sprites/Gameplay/LevelDisplay/level_word");
            word.preserveAspect = true;
            word.raycastTarget = false;
            LayoutElement wordSize = wordRect.gameObject.AddComponent<LayoutElement>();
            wordSize.preferredHeight = 126f;
            wordSize.preferredWidth = word.sprite != null ? 126f * word.sprite.rect.width / word.sprite.rect.height : 348f;
            RectTransform digits = Rect("LevelDigits", title);
            ConfigureTitleLayout(digits.gameObject.AddComponent<HorizontalLayoutGroup>(), -6f);
            digits.gameObject.AddComponent<LayoutElement>().preferredHeight = 126f;
            RectTransform fallbackRect = Rect("FallbackTitle", title);
            Stretch(fallbackRect);
            Text fallback = fallbackRect.gameObject.AddComponent<Text>();
            fallback.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fallback.text = "level";
            fallback.fontSize = 54;
            fallback.fontStyle = FontStyle.Bold;
            fallback.alignment = TextAnchor.MiddleCenter;
            fallback.color = new Color32(43, 43, 43, 255);
            fallback.raycastTarget = false;
            fallback.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            fallback.gameObject.SetActive(false);

            RectTransform frame = Rect("BoardFrame", root);
            Position(frame, new Vector2(0.5f, 0.5f), new Vector2(0, -28), new Vector2(1040, 1680));
            RectTransform scroll = Rect("BoardScroll", frame);
            Stretch(scroll);
            Image scrollImage = scroll.gameObject.AddComponent<Image>();
            scrollImage.color = Color.clear;
            scrollImage.raycastTarget = false;
            scroll.gameObject.AddComponent<RectMask2D>();
            ScrollRect scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            RectTransform viewport = Rect("Viewport", scroll);
            Stretch(viewport);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Rect("BoardContent", viewport);
            Position(content, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            scrollRect.viewport = viewport;
            scrollRect.content = content;

            Button back = HudButton("Back", root, "Art/Sprites/Gameplay/icon_back_arrow", new Vector2(0, 1), new Vector2(26, -34), new Vector2(186, 116), new Vector2(178, 100), out Image backIcon);
            Button restart = HudButton("Restart", root, "Art/Sprites/Gameplay/icon_restart_arrow", new Vector2(1, 1), new Vector2(-34, -20), new Vector2(138, 154), new Vector2(132, 146), out Image restartIcon);
            SerializedObject bindings = new SerializedObject(canvasObject.GetComponent<GameHudView>());
            Bind(bindings, "background", background);
            Bind(bindings, "boardFrame", frame);
            Bind(bindings, "boardContent", content);
            Bind(bindings, "levelDigits", digits);
            Bind(bindings, "levelWord", word);
            Bind(bindings, "fallbackTitle", fallback);
            Bind(bindings, "backButton", back);
            Bind(bindings, "restartButton", restart);
            Bind(bindings, "backIcon", backIcon);
            Bind(bindings, "restartIcon", restartIcon);
            bindings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(canvasObject, HudPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(canvasObject); }
    }

    private static Button HudButton(string name, Transform parent, string spritePath, Vector2 anchor, Vector2 position, Vector2 size, Vector2 iconSize, out Image icon)
    {
        RectTransform rect = Rect(name, parent);
        Position(rect, anchor, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Color.clear;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Animator animator = rect.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimationDirectory + "/ButtonPress.controller");
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        rect.gameObject.AddComponent<UiPressScale>();
        RectTransform iconRect = Rect("Icon", rect);
        Position(iconRect, new Vector2(0.5f, 0.5f), Vector2.zero, iconSize);
        icon = iconRect.gameObject.AddComponent<Image>();
        icon.sprite = Resources.Load<Sprite>(spritePath);
        Require(icon.sprite != null, "HUD icon sprite is missing: " + spritePath);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return button;
    }

    private static void ConfigureTitleLayout(HorizontalLayoutGroup layout, float spacing)
    {
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = spacing;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.transform.SetParent(parent, false);
        return (RectTransform)gameObject.transform;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Position(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Bind(SerializedObject owner, string property, UnityEngine.Object value) => owner.FindProperty(property).objectReferenceValue = value;

    private static T GetOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Color BoardCellPixel(int row, int col, int x, int y)
    {
        int gx = col * ProceduralBoardCellSize + x;
        int gy = row * ProceduralBoardCellSize + y;
        float broadTone = 0.5f
            + Mathf.Sin((gx + gy * 0.47f) * 0.028f) * 0.12f
            + Mathf.Sin((gx * 0.31f - gy) * 0.041f) * 0.08f;
        float grain = Hash01(gx, gy, 17);
        Color color = Color.Lerp(Rgb(240, 234, 210), Rgb(255, 251, 233), Mathf.Clamp01(broadTone + (grain - 0.5f) * 0.12f));

        color = ApplyGlobalVein(color, gx, gy, 0.86f, 22f, 168f, Rgb(133, 134, 124), Rgb(208, 199, 169), 0);
        color = ApplyGlobalVein(color, gx, gy, -1.18f, 57f, 224f, Rgb(111, 115, 109), Rgb(201, 190, 163), 3);
        color = ApplyGlobalVein(color, gx, gy, 0.34f, 91f, 285f, Rgb(164, 155, 130), Rgb(228, 220, 192), 7);

        if (grain < 0.026f)
        {
            color = Color.Lerp(color, Rgb(143, 145, 134), 0.55f);
        }
        else if (grain > 0.966f)
        {
            color = Color.Lerp(color, Rgb(255, 253, 240), 0.75f);
        }
        else if (Hash01(gx, gy, 43) < 0.045f)
        {
            color = Color.Lerp(color, Rgb(209, 199, 169), 0.42f);
        }

        color = ApplyCellBorder(color, x, y);
        color = ApplyDiamondGroove(color, x, y);
        color.a = 1f;
        return color;
    }

    private static Color ApplyGlobalVein(Color color, int gx, int gy, float slope, float offset, float period, Color dark, Color warm, int salt)
    {
        float line = Mathf.Repeat(gx + gy * slope + offset, period);
        float distance = Mathf.Abs(line - period * 0.5f);
        float breakMask = Hash01(Mathf.FloorToInt((gx + gy * 0.7f) / 9f), Mathf.FloorToInt(line / 9f), salt);
        if (breakMask < 0.22f)
        {
            return color;
        }
        if (distance < 1.25f)
        {
            return Color.Lerp(color, dark, 0.32f);
        }
        if (distance < 4.25f)
        {
            return Color.Lerp(color, warm, 0.14f);
        }
        return color;
    }

    private static Color ApplyCellBorder(Color color, int x, int y)
    {
        bool outer = x == 0 || y == 0 || x == ProceduralBoardCellSize - 1 || y == ProceduralBoardCellSize - 1;
        bool inner = x == 1 || y == 1 || x == ProceduralBoardCellSize - 2 || y == ProceduralBoardCellSize - 2;
        if (outer)
        {
            return Color.Lerp(color, Rgb(17, 22, 25), 0.92f);
        }
        if (inner)
        {
            return Color.Lerp(color, Rgb(83, 87, 80), 0.72f);
        }
        return color;
    }

    private static Color ApplyDiamondGroove(Color color, int x, int y)
    {
        float center = (ProceduralBoardCellSize - 1) * 0.5f;
        float dx = x - center;
        float dy = y - center;
        float radius = ProceduralBoardCellSize * 0.42f;
        float distance = Mathf.Abs(dx) + Mathf.Abs(dy);
        float edgeDistance = Mathf.Abs(distance - radius);
        bool inside = distance < radius;

        if (inside)
        {
            float depth = Mathf.Clamp01((radius - distance) / radius);
            float lowerRight = Mathf.Clamp01((dx - dy) / ProceduralBoardCellSize + 0.5f);
            color = Color.Lerp(color, Rgb(214, 204, 174), 0.16f + depth * 0.10f);
            color = Color.Lerp(color, Rgb(125, 128, 119), lowerRight * 0.14f);
        }

        if (edgeDistance <= 3.0f)
        {
            float edge = 1f - Mathf.Clamp01(edgeDistance / 3.0f);
            bool litEdge = dy > 0f || dx < 0f;
            bool shadowEdge = dy < 0f || dx > 0f;
            if (shadowEdge)
            {
                color = Color.Lerp(color, Rgb(70, 74, 70), edge * 0.46f);
            }
            if (litEdge)
            {
                color = Color.Lerp(color, Rgb(255, 253, 239), edge * 0.72f);
            }
            if (edgeDistance < 0.85f)
            {
                color = Color.Lerp(color, Rgb(78, 82, 78), 0.34f);
            }
        }
        return color;
    }

    private static Color Rgb(int red, int green, int blue)
    {
        return new Color32((byte)red, (byte)green, (byte)blue, 255);
    }

    private static float Hash01(int x, int y, int salt)
    {
        unchecked
        {
            int hash = x * 374761393 + y * 668265263 + salt * 1442695041;
            hash = (hash ^ (hash >> 13)) * 1274126177;
            hash ^= hash >> 16;
            return (hash & 0x7fffffff) / 2147483647f;
        }
    }
}
