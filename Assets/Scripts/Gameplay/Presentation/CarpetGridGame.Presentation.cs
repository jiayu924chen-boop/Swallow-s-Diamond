using System;
using Diamond.Gameplay;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Unity-authored visuals and UI bindings live separately from gameplay rules.
public sealed partial class CarpetGridGame
{
    private const string GameArtConfigPath = "Art/game_art_config.json";
    private const string BoardVisualConfigResourcePath = "Config/BoardVisualConfig";
    private const string GuildPopupResourceFolder = "Prefabs/Gameplay/Guide";
    private BoardVisualConfig visualConfig;
    private float MoveAnimationDuration => visualConfig != null ? visualConfig.moveSeconds : 0.18f;
    private float UndoMoveAnimationDuration => visualConfig != null ? visualConfig.undoSeconds : 0.09f;
    private float DownAnimationDuration => visualConfig != null ? visualConfig.downSeconds : 0.55f;
    private float TargetAnimationDuration => visualConfig != null ? visualConfig.targetSeconds : 2f;
    private float ActiveCarpetScale => visualConfig != null ? visualConfig.activePieceScale : 1.08f;
    private const float DiamondInsetScale = 0.82f;
    private const string DiamondPrefabResourcePath = "Prefabs/Gameplay/Diamond";
    private const string LevelTitleLabel = "level";
    private const float LevelTitleArtHeight = 126f;
    private Font uiFont;
    private Font pixelUiFont;
    private RectTransform leftListContent;
    private RectTransform boardContent;
    private RectTransform levelListContent;
    private Text modeTitle;
    private Text activeHint;
    private Text boardInfo;
    private Text paintedText;
    private Text carpetText;
    private Text toastText;
    private Text currentLevelText;
    private Image rootBackgroundImage;
    private RectTransform levelTitleDigits;
    private InputField colsInput;
    private InputField rowsInput;
    private InputField carpetCountInput;
    private InputField lengthInput;
    private InputField levelInput;
    private Button carpetToolButton;
    private Button targetToolButton;
    private Button editModeButton;
    private Button playModeButton;
    private Sprite levelWordSprite;
    private readonly Sprite[] levelDigitSprites = new Sprite[10];
    private int renderedLevelTitle = int.MinValue;

    [Header("Art Resources")]
    public Sprite sceneBackgroundSprite;
    public Sprite boardBackgroundSprite;
    public Sprite boardCellSprite;
    public Sprite carpetSprite;
    public Sprite targetSprite;
    private Sprite targetCornerTrianglesSprite;
    private Sprite diamondHighlightSprite;
    private Sprite backIconSprite;
    private Sprite restartIconSprite;
    private GameObject diamondPrefab;
    private Vector2 playBoardFrameSize = Vector2.zero;
    public Color sceneBackgroundColor = new Color(0.96f, 0.94f, 0.90f, 1f);
    public Color boardBackgroundColor = new Color(0.93f, 0.90f, 0.86f, 1f);
    public Color emptyCellColor = new Color(1f, 0.99f, 0.97f, 1f);
    private readonly Dictionary<int, CarpetMotion> pendingMotions = new Dictionary<int, CarpetMotion>();
    private readonly Dictionary<int, DiamondAnimationTrigger> pendingDiamondAnimations = new Dictionary<int, DiamondAnimationTrigger>();
    private readonly Dictionary<string, float> pendingPathReveals = new Dictionary<string, float>();
    private readonly Dictionary<string, float> activePathDiamondAnimations = new Dictionary<string, float>();
    private bool renderQueued;
    private void BuildUi()
    {
        if (Application.isPlaying && TryBindGameHudPrefab()) return;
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
        rootBackgroundImage = root.gameObject.AddComponent<Image>();
        ApplyRootBackground();
        if (Application.isPlaying)
        {
            BuildMinimalGameUi(root);
            return;
        }
        VerticalLayoutGroup rootLayout = root.gameObject.AddComponent<VerticalLayoutGroup>();
        rootLayout.padding = new RectOffset(18, 18, 18, 18);
        rootLayout.spacing = 12;
        rootLayout.childControlWidth = true;
        rootLayout.childControlHeight = true;
        rootLayout.childForceExpandWidth = true;
        rootLayout.childForceExpandHeight = false;

        RectTransform center = CreatePanel(root, "棋盘区", -1, -1);
        EnsureLayoutElement(center.gameObject).flexibleHeight = 1;
        EnsureLayoutElement(center.gameObject).preferredHeight = 1240;
        BuildCenterPanel(center);

        RectTransform bottomRow = AddRect("BottomPanels", root);
        HorizontalLayoutGroup bottomLayout = bottomRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        bottomLayout.spacing = 12;
        bottomLayout.childControlWidth = true;
        bottomLayout.childControlHeight = true;
        bottomLayout.childForceExpandWidth = true;
        bottomLayout.childForceExpandHeight = true;
        LayoutElement bottomLayoutElement = bottomRow.gameObject.AddComponent<LayoutElement>();
        bottomLayoutElement.preferredHeight = 600;
        bottomLayoutElement.flexibleHeight = 0;

        RectTransform left = CreatePanel(bottomRow, "编辑栏", -1, -1);
        EnsureLayoutElement(left.gameObject).flexibleWidth = 1;
        BuildLevelInfoPanel(left);

        RectTransform right = CreatePanel(bottomRow, "模式栏", -1, -1);
        EnsureLayoutElement(right.gameObject).flexibleWidth = 1;
        BuildLevelListPanel(right);
    }

    private bool TryBindGameHudPrefab()
    {
        GameHudView prefab = Resources.Load<GameObject>("Prefabs/Gameplay/GameHud")?.GetComponent<GameHudView>();
        if (prefab == null || !prefab.HasRequiredBindings)
        {
            Debug.LogError("GameHud prefab is missing required view bindings. Run Swallow Diamond/Presentation/Bake Missing Native Assets.");
            return false;
        }

        GameHudView view = Instantiate(prefab, transform, false);
        view.Bind(ReturnToMenuFromUi, RestartCurrentLevel, levelWordSprite, backIconSprite, restartIconSprite);
        rootBackgroundImage = view.Background;
        boardContent = view.BoardContent;
        levelTitleDigits = view.LevelDigits;
        currentLevelText = view.FallbackTitle;
        playBoardFrameSize = view.BoardFrame.sizeDelta;
        ApplyRootBackground();
        return true;
    }

    private void Render()
    {
        RenderHeader();
        RenderBoard();
    }

    private void RequestRender()
    {
        if (boardContent == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            renderQueued = true;
            return;
        }

        Render();
    }

    private sealed class CarpetMotion
    {
        public int fromRow;
        public int fromCol;
        public int toRow;
        public int toCol;
        public float duration;
    }
    private enum DiamondAnimationTrigger
    {
        None,
        Down,
        Target
    }
}
