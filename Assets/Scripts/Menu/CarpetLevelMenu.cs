using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public interface ICarpetMenuBackgroundAnimation
{
    void BuildAnimation(RectTransform layer, CarpetLevelMenu.MenuAnimationConfig config);
}

public sealed partial class CarpetLevelMenu : MonoBehaviour
{
    private const string ConfigPath = "Menu/menu_config.json";
    private const string SettingsButtonIconPath = "Art/Sprites/Menu/icon_settings_gear.png";
    private const string ProgressKeyPrefix = "carpet-menu-progress-";
    private const string ChapterStateKeyPrefix = "carpet-menu-chapter-state-";
    private const string ChapterTransitionKeyPrefix = "carpet-menu-chapter-transition-";
    private const string FirstChapterUnlockedKey = "carpet-menu-first-chapter-unlocked";
    private const string ChapterFiveStatuePendingKey = "carpet-menu-chapter-five-statue-pending";
    private const string ChapterFiveStatueCompletedKey = "carpet-menu-chapter-five-statue-completed";
    private const string SwallowsEndingPendingKey = "carpet-menu-swallows-ending-pending";
    private const string SwallowsEndingCompletedKey = "carpet-menu-swallows-ending-completed";
    private const string SoundKey = "carpet-setting-sound";
    private const string SfxKey = "carpet-setting-sfx";
    private const string VibrationKey = "carpet-setting-vibration";
    private const int ChapterButtonCount = 5;
    private const int ChapterFourIndex = 3;
    private const int ChapterFiveIndex = 4;
    private const int ChapterStateLocked = 0;
    private const int ChapterStateUnlocked = 1;
    private const int ChapterStateFinished = 2;
    private const int ChapterTransitionNone = 0;
    private const int ChapterTransitionLockToUnlock = 1;
    private const int ChapterTransitionUnlockToFinish = 2;
    private static readonly int[] buttonProgress = new int[ChapterButtonCount];
    private static readonly int[] chapterUnlockStates = new int[ChapterButtonCount];
    private static CarpetLevelMenu instance;

    [Header("Background")]
    public Sprite backgroundSprite;
    public Color backgroundColor = new Color(0.92f, 0.88f, 0.78f, 1f);
    public MonoBehaviour[] backgroundAnimationHooks = Array.Empty<MonoBehaviour>();
    private Sprite settingsButtonSprite;

    [Header("Buttons")]
    [SerializeField] private Button[] chapterButtons = Array.Empty<Button>();
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button sfxButton;
    [SerializeField] private Button soundButton;
    [SerializeField] private Button vibrationButton;
    [SerializeField] private Button resetButton;

    public MenuButtonConfig[] buttonConfigs =
    {
        new MenuButtonConfig { label = "\u7ae0\u8282\u4e00", levels = new[] { 1, 2, 3 } },
        new MenuButtonConfig { label = "\u7ae0\u8282\u4e8c", levels = new[] { 4, 5, 6 } },
        new MenuButtonConfig { label = "\u7ae0\u8282\u4e09", levels = new[] { 7, 8, 9 } },
        new MenuButtonConfig { label = "\u7ae0\u8282\u56db", levels = new[] { 10, 11, 12 } },
        new MenuButtonConfig { label = "\u7ae0\u8282\u4e94", levels = new[] { 13 } }
    };

    [Header("Existing Scene Bindings")]
    [SerializeField] private RectTransform root;
    [SerializeField] private RectTransform buttonLayer;
    [SerializeField] private RectTransform decorationLayer;
    [SerializeField] private RectTransform animationLayer;
    [SerializeField] private RectTransform settingsPanel;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image coverBackgroundImage;
    [SerializeField] private Image mainCharacterImage;
    [SerializeField] private Image workbenchImage;
    [SerializeField] private GameObject statueNewObject;
    [SerializeField] private GameObject swallowsObject;

    private Font uiFont;
    private MenuDecorationConfig[] decorationConfigs = Array.Empty<MenuDecorationConfig>();
    private MenuAnimationConfig[] animationConfigs = Array.Empty<MenuAnimationConfig>();
    private bool chapterFiveStatuePlaying;
    private bool chapterFiveUnlockDialoguePlaying;
    private bool swallowsEndingPlaying;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == CarpetLevelFlow.MenuSceneName)
        {
            EnsureMenuExists();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (SceneManager.GetActiveScene().name != CarpetLevelFlow.MenuSceneName)
        {
            return;
        }
        EnsureMenuExists();
    }

    private static void EnsureMenuExists()
    {
        if (FindObjectOfType<CarpetLevelMenu>() != null)
        {
            return;
        }
        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(eventSystem);
        }

        GameObject prefab = Resources.Load<GameObject>("Prefabs/Menu/CarpetLevelMenu");
        if (prefab != null)
        {
            Instantiate(prefab);
            return;
        }

        Debug.LogWarning("CarpetLevelMenu scene object is missing. Add Resources/Prefabs/CarpetLevelMenu to the menu scene.");
    }

    public static void RefreshMenuState()
    {
        if (instance == null)
        {
            return;
        }

        LoadProgress();
        if (instance.TryStartSwallowsEndingGate())
        {
            return;
        }

        instance.BindChapterButtons();
        instance.TryStartSwallowsEndingGate();
        instance.TryStartChapterFiveStatueGate();
    }

    private void Awake()
    {
        instance = this;
        CarpetBgmPlayer.EnsurePlaying();
        uiFont = LoadUiFont();
        ApplyJsonConfig();
        settingsButtonSprite = LoadSpriteResource(SettingsButtonIconPath);
        LoadProgress();
        ApplySoundSetting();
        BindExistingUi();
    }

    private void Start()
    {
        if (!CarpetLevelFlow.TryConsumePendingMenuGuide(out GuideTextType guideType))
        {
            TryStartSwallowsEndingGate();
            TryStartChapterFiveStatueGate();
            return;
        }

        GuideLayerController guideLayer = GetComponentInChildren<GuideLayerController>(true);
        if (guideLayer == null)
        {
            Debug.LogWarning("CarpetLevelMenu guide layer is missing.");
            return;
        }

        guideLayer.GuideCompleted -= HandleGuideCompleted;
        guideLayer.GuideCompleted += HandleGuideCompleted;
        guideLayer.StartGuide(guideType);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }

        GuideLayerController guideLayer = GetComponentInChildren<GuideLayerController>(true);
        if (guideLayer != null)
        {
            guideLayer.GuideCompleted -= HandleGuideCompleted;
        }
    }

    private void ApplyJsonConfig()
    {
        string path = Path.Combine(Application.streamingAssetsPath, ConfigPath);
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            MenuConfig config = JsonUtility.FromJson<MenuConfig>(File.ReadAllText(path));
            if (config == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(config.backgroundColor) && ColorUtility.TryParseHtmlString(config.backgroundColor, out Color parsed))
            {
                backgroundColor = parsed;
            }
            if (!string.IsNullOrEmpty(config.backgroundImage))
            {
                LoadBackgroundSprite(config.backgroundImage);
            }
            if (config.buttons != null && config.buttons.Length > 0)
            {
                buttonConfigs = config.buttons.Take(ChapterButtonCount).ToArray();
            }
            decorationConfigs = config.decorations ?? Array.Empty<MenuDecorationConfig>();
            animationConfigs = config.animations ?? Array.Empty<MenuAnimationConfig>();
        }
        catch (Exception error)
        {
            Debug.LogWarning("Failed to read menu config: " + error.Message);
        }
    }

    private void HandleGuideCompleted(GuideTextType guideType)
    {
        if (guideType == GuideTextType.LevelFourEndDialogue)
        {
            chapterFiveUnlockDialoguePlaying = false;
            TryStartSwallowsEndingGate();
            return;
        }

        if (guideType != GuideTextType.StartGame)
        {
            TryStartSwallowsEndingGate();
            TryStartChapterFiveStatueGate();
            return;
        }

        UnlockFirstChapter();
        BindChapterButtons();
        TryStartSwallowsEndingGate();
        TryStartChapterFiveStatueGate();
    }

    private void TryStartChapterFiveStatueGate()
    {
        if (chapterFiveStatuePlaying || !IsChapterFiveStatuePending())
        {
            return;
        }
        if (IsSwallowsEndingPending() || HasChapterFiveProgress())
        {
            ClearChapterFiveStatueGate();
            return;
        }

        if (statueNewObject == null)
        {
            statueNewObject = FindChildRecursive(transform, "Statue_new", "StatueNew")?.gameObject;
        }
        if (statueNewObject == null)
        {
            Debug.LogWarning("CarpetLevelMenu Statue_new object is missing; unlocking chapter five without statue animation.");
            CompleteChapterFiveStatueGate();
            return;
        }

        chapterFiveStatuePlaying = true;
        statueNewObject.SetActive(true);

        Image statueImage = statueNewObject.GetComponent<Image>();
        if (statueImage != null)
        {
            statueImage.fillAmount = 0f;
        }

        GuideLayerController guideLayer = GetComponentInChildren<GuideLayerController>(true);
        if (guideLayer != null)
        {
            guideLayer.ShowMaskOnly();
        }

        StatueNewAnimationCallback callback = statueNewObject.GetComponent<StatueNewAnimationCallback>();
        if (callback == null)
        {
            callback = statueNewObject.AddComponent<StatueNewAnimationCallback>();
        }
        callback.Bind(this);

        Animator animator = statueNewObject.GetComponent<Animator>();
        if (animator == null)
        {
            Debug.LogWarning("CarpetLevelMenu Statue_new animator is missing; unlocking chapter five without statue animation.");
            CompleteChapterFiveStatueGate();
            return;
        }

        animator.Play("StatueNew", 0, 0f);
    }

    public void CompleteChapterFiveStatueGate()
    {
        chapterFiveStatuePlaying = false;
        UnlockChapterFiveAfterStatueGate();
        StartChapterFiveUnlockDialogue();
    }

    private void StartChapterFiveUnlockDialogue()
    {
        if (chapterFiveUnlockDialoguePlaying)
        {
            return;
        }

        GuideLayerController guideLayer = GetComponentInChildren<GuideLayerController>(true);
        if (guideLayer == null)
        {
            Debug.LogWarning("CarpetLevelMenu guide layer is missing; unlocking chapter five without level four end dialogue.");
            UnlockChapterFiveAfterStatueGate();
            return;
        }

        chapterFiveUnlockDialoguePlaying = true;
        guideLayer.GuideCompleted -= HandleGuideCompleted;
        guideLayer.GuideCompleted += HandleGuideCompleted;
        if (!guideLayer.StartGuide(GuideTextType.LevelFourEndDialogue))
        {
            chapterFiveUnlockDialoguePlaying = false;
            UnlockChapterFiveAfterStatueGate();
        }
    }

    private void UnlockChapterFiveAfterStatueGate()
    {
        if (!IsChapterFiveStatuePending() && IsChapterFiveStatueCompleted())
        {
            return;
        }

        PlayerPrefs.SetInt(ChapterFiveStatuePendingKey, 0);
        PlayerPrefs.SetInt(ChapterFiveStatueCompletedKey, 1);
        PlayerPrefs.Save();

        GuideLayerController guideLayer = GetComponentInChildren<GuideLayerController>(true);
        if (guideLayer != null)
        {
            guideLayer.HideMaskOnly();
        }

        RefreshChapterUnlockStates(true);
        BindChapterButtons();
    }

    private bool TryStartSwallowsEndingGate()
    {
        if (swallowsEndingPlaying || !IsSwallowsEndingPending())
        {
            return false;
        }

        if (swallowsObject == null)
        {
            swallowsObject = FindChildRecursive(transform, "Swallows", "Swallow")?.gameObject;
        }
        if (swallowsObject == null)
        {
            Debug.LogWarning("CarpetLevelMenu Swallows object is missing; entering ending without swallows animation.");
            CompleteSwallowsEndingGate();
            return true;
        }

        StopNonSwallowsMenuAnimations();
        swallowsEndingPlaying = true;
        swallowsObject.SetActive(true);

        GuideLayerController guideLayer = GetComponentInChildren<GuideLayerController>(true);
        if (guideLayer != null)
        {
            guideLayer.ShowMaskOnly();
        }

        SwallowsAnimationCallback callback = swallowsObject.GetComponent<SwallowsAnimationCallback>();
        if (callback == null)
        {
            callback = swallowsObject.AddComponent<SwallowsAnimationCallback>();
        }
        callback.Bind(this);

        Animator animator = swallowsObject.GetComponent<Animator>();
        if (animator == null)
        {
            Debug.LogWarning("CarpetLevelMenu Swallows animator is missing; entering ending without swallows animation.");
            CompleteSwallowsEndingGate();
            return true;
        }

        animator.Play("Swallows", 0, 0f);
        return true;
    }

    private void StopNonSwallowsMenuAnimations()
    {
        Transform swallowsTransform = swallowsObject != null ? swallowsObject.transform : null;

        foreach (Animator animator in GetComponentsInChildren<Animator>(true))
        {
            if (animator == null || IsTransformUnder(animator.transform, swallowsTransform))
            {
                continue;
            }

            animator.enabled = false;
        }

        foreach (CarpetMenuBackgroundTween tween in GetComponentsInChildren<CarpetMenuBackgroundTween>(true))
        {
            if (tween != null)
            {
                tween.enabled = false;
            }
        }

        foreach (MenuDecorationFrameAnimator frameAnimator in GetComponentsInChildren<MenuDecorationFrameAnimator>(true))
        {
            if (frameAnimator != null)
            {
                frameAnimator.enabled = false;
            }
        }

        foreach (MenuDecorationTriggeredFrameAnimator triggeredAnimator in GetComponentsInChildren<MenuDecorationTriggeredFrameAnimator>(true))
        {
            if (triggeredAnimator != null)
            {
                triggeredAnimator.enabled = false;
            }
        }

        foreach (UnlockArrowPointerMotion pointerMotion in GetComponentsInChildren<UnlockArrowPointerMotion>(true))
        {
            if (pointerMotion != null)
            {
                pointerMotion.enabled = false;
            }
        }
    }

    private static bool IsTransformUnder(Transform candidate, Transform rootTransform)
    {
        if (candidate == null || rootTransform == null)
        {
            return false;
        }

        return candidate == rootTransform || candidate.IsChildOf(rootTransform);
    }

    public void CompleteSwallowsEndingGate()
    {
        if (!IsSwallowsEndingPending() && IsSwallowsEndingCompleted())
        {
            return;
        }

        swallowsEndingPlaying = false;
        PlayerPrefs.SetInt(SwallowsEndingPendingKey, 0);
        PlayerPrefs.SetInt(SwallowsEndingCompletedKey, 1);
        PlayerPrefs.Save();

        CarpetLevelFlow.EnterEnding();
    }

    private MenuButtonConfig GetButtonConfig(int index)
    {
        if (buttonConfigs != null && index >= 0 && index < buttonConfigs.Length && buttonConfigs[index] != null)
        {
            return buttonConfigs[index];
        }
        if (index >= 0 && index < ChapterButtonCount)
        {
            return CreateDefaultButtonConfig(index);
        }
        return new MenuButtonConfig { label = "按钮 " + (index + 1), levels = new[] { index + 1 } };
    }

    private void StartConfiguredLevel(int buttonIndex)
    {
        if (CarpetLevelFlow.IsTransitioning)
        {
            return;
        }
        if (GetChapterState(buttonIndex) != ChapterState.Open)
        {
            return;
        }

        MenuButtonConfig config = GetButtonConfig(buttonIndex);
        int[] levels = config.levels == null ? Array.Empty<int>() : config.levels.Where(level => level > 0).ToArray();
        if (levels.Length == 0)
        {
            Debug.LogWarning("Menu button has no configured levels: " + buttonIndex);
            return;
        }

        int progress = Mathf.Clamp(buttonProgress[buttonIndex], 0, levels.Length - 1);
        AudioManager.PlaySfx(AudioSfx.UI);
        CarpetLevelFlow.StartLevel(buttonIndex, levels[progress]);
    }

    private ChapterState GetChapterState(int index)
    {
        if (index < 0 || index >= buttonProgress.Length)
        {
            return ChapterState.Locked;
        }

        switch (Mathf.Clamp(chapterUnlockStates[index], ChapterStateLocked, ChapterStateFinished))
        {
            case ChapterStateUnlocked:
                return ChapterState.Open;
            case ChapterStateFinished:
                return ChapterState.Completed;
            default:
                return ChapterState.Locked;
        }
    }

    private static MenuButtonConfig CreateDefaultButtonConfig(int index)
    {
        switch (index)
        {
            case 0:
                return new MenuButtonConfig { label = "\u7ae0\u8282\u4e00", levels = new[] { 1, 2, 3 } };
            case 1:
                return new MenuButtonConfig { label = "\u7ae0\u8282\u4e8c", levels = new[] { 4, 5, 6 } };
            case 2:
                return new MenuButtonConfig { label = "\u7ae0\u8282\u4e09", levels = new[] { 7, 8, 9 } };
            case 3:
                return new MenuButtonConfig { label = "\u7ae0\u8282\u56db", levels = new[] { 10, 11, 12 } };
            case 4:
                return new MenuButtonConfig { label = "\u7ae0\u8282\u4e94", levels = new[] { 13 } };
            default:
                return new MenuButtonConfig { label = "\u6309\u94ae " + (index + 1), levels = new[] { index + 1 } };
        }
    }

    private void ResetAllProgress()
    {
        CarpetLevelFlow.ResetGameAndReturnToIntro();
    }

    [Serializable]
    public sealed class MenuConfig
    {
        public string backgroundColor = "";
        public string backgroundImage = "";
        public MenuButtonConfig[] buttons = Array.Empty<MenuButtonConfig>();
        public MenuDecorationConfig[] decorations = Array.Empty<MenuDecorationConfig>();
        public MenuAnimationConfig[] animations = Array.Empty<MenuAnimationConfig>();
    }

    [Serializable]
    public sealed class MenuButtonConfig
    {
        public string label = "";
        public int[] levels = Array.Empty<int>();
        public Vector2 position;
        public Vector2 size;
        public float rotation;
    }

    [Serializable]
    public sealed class MenuDecorationConfig
    {
        public string id = "";
        public string image = "";
        public Vector2 position;
        public Vector2 size = Vector2.zero;
        public float rotation;
        public string color = "#ffffff";
        public bool shadow;
        public Vector2 shadowOffset = Vector2.zero;
        public Vector2 shadowScale = Vector2.one;
        public string shadowColor = "#1a121466";
        public string[] animationFrames = Array.Empty<string>();
        public float[] animationDurations = Array.Empty<float>();
        public string[] triggerAnimationFolders = Array.Empty<string>();
        public float triggerIntervalSeconds = 5f;
        public float triggerFrameSeconds = 0.05f;
        public float breathAmplitude = 6f;
        public float breathScale = 0.018f;
        public float breathSeconds = 2.8f;
        public float frameFadeSeconds = 0.08f;
    }

    [Serializable]
    public sealed class MenuAnimationConfig
    {
        public string id = "";
        public string type = "";
        public string color = "#ffffff";
        public Vector2 position;
        public Vector2 size = new Vector2(120, 120);
        public float speed = 1f;
        public string payload = "";
    }

    private enum ChapterState
    {
        Locked,
        Open,
        Completed
    }
}

