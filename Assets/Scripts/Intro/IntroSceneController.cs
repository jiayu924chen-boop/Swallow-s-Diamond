using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed partial class IntroSceneController : MonoBehaviour
{
    private const string ConfigPath = "Intro/intro_story_config.json";
    private const string DefaultVideoPath = "Intro/intro_video.mp4";
    private const string DefaultLogoResourcePath = "Art/Sprites/Intro/swallows_diamond_logo";
    private const string DefaultStartButtonResourcePath = "Art/Sprites/Intro/start_button";

    private IntroConfig config;
    private Font uiFont;
    private VideoPlayer videoPlayer;
    private RenderTexture videoTexture;
    private RawImage videoImage;
    private RectTransform videoRect;
    private RectTransform titleLayer;
    private RectTransform overlayLayer;
    private RectTransform storyList;
    private Text storyHint;
    private Image overlayImage;
    private RectTransform transitionLayer;
    private Image transitionImage;
    private RawImage transitionAssetImage;
    private Text transitionText;
    private Coroutine revealRoutine;

    private int pageIndex;
    private int lineIndex;
    private Text activeLine;
    private string activeLineValue = "";
    private IntroState state = IntroState.Landing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneLoaded()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == CarpetLevelFlow.IntroSceneName)
        {
            EnsureIntroExists();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (SceneManager.GetActiveScene().name == CarpetLevelFlow.IntroSceneName)
        {
            EnsureIntroExists();
        }
    }

    private static void EnsureIntroExists()
    {
        if (FindObjectOfType<IntroSceneController>() != null)
        {
            return;
        }

        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(eventSystem);
        }

        GameObject host = new GameObject("Intro Scene Controller");
        host.AddComponent<IntroSceneController>();
    }

    private void Awake()
    {
        AudioManager.EnsureExists();
        CarpetBgmPlayer.EnsurePlaying();
        uiFont = LoadUiFont();
        if(!Journey.Story) { StartCoroutine(Splash()); return; }
        Journey.Story=false;
        config = LoadConfig();
        if(JourneyText.English)
        {
            config.storyPages=new[]{
                new IntroStoryPage{lines=new[]{
                    "The Happy Prince once stood above the city.","Gold covered him. A ruby and two sapphires sparkled in the light.",
                    "He saw a sick boy, a cold writer and a little match seller.","He gave them his jewels, one by one.",
                    "In the long winter his lead heart broke.","The city forgot him. Only a bare statue remained."}},
                new IntroStoryPage{lines=new[]{
                    "One day a travelling craftswoman named Remedios arrived.","She knew the story of the Happy Prince.",
                    "People still remembered his kindness.","She believed a generous heart could beat again.",
                    "In the spring sunshine she opened her toolbox.","She would help the prince greet the dawn again."}}
            };
        }
        BuildUi();
        BuildVideoPlayer();
        JourneyEvents.Tutorial("comic","intro");
        titleLayer.gameObject.SetActive(false);
        overlayLayer.gameObject.SetActive(false);
        skipPanel=new FlowPanel(transform,uiFont,500);
        comic=new FlowPanel(transform,uiFont,450);
        ShowComic();
        skipPanel.Key("跳过",()=>{JourneyEvents.EndTutorial("tutorial_skip",pageIndex);FinishStory();},.025f,.76f,.21f,.054f);
    }

    FlowPanel comic;
    void ShowComic()
    {
        comic.Clear();
        comic.Backdrop();
        comic.Shade(.025f,NextPanel);
        var story=GetCurrentPage();
        if(story?.lines==null || story.lines.Length==0)
        {
            JourneyEvents.LoadFailure("comic","missing_story");
            comic.Key("剧情加载失败，重试",()=>{config=LoadConfig();ShowComic();},.44f);
            return;
        }
        int count=Mathf.CeilToInt(story.lines.Length/2f);
        float pitch=.78f/count;
        for(int i=0;i<=lineIndex && i<count;i++)
        {
            float top=.095f+i*pitch;
            bool flip=(i+pageIndex)%2!=0;
            comic.Card(.04f,top,.92f,pitch-.014f);
            float x=flip?.64f:.078f;
            float center=top+(pitch-.014f)*.5f;
            if(pageIndex==0 && i==0)
            {
                var sapphire=new Color32(65,110,212,255);
                comic.Box(x+.075f,center-.082f,.15f,.09f,FlowPanel.Ruby,FlowPanel.Gem);
                comic.Box(x+.012f,center,.13f,.08f,sapphire,FlowPanel.Gem);
                comic.Box(x+.158f,center,.13f,.08f,sapphire,FlowPanel.Gem);
            }
            else
            {
                bool gem=pageIndex==0 || i>1;
                string art=gem?FlowPanel.Gem:i==0?"Menu/menu_character_chibi_static_final":"Menu/workbench_pixel";
                Color tint=!gem?Color.white:pageIndex>0?FlowPanel.Gold:i==1?FlowPanel.Ruby:Color.gray;
                comic.Box(x+.018f,top+.024f,.264f,pitch-.062f,tint,art);
            }
            string line=story.lines[i*2];
            if(i*2+1<story.lines.Length)line+=(JourneyText.English?" ":"")+story.lines[i*2+1];
            if(!JourneyText.English)
            {
                // Keep long unspaced Chinese sentences readable with legacy uGUI Best Fit.
                for(int pos=13;pos<line.Length;pos+=14)
                {
                    if("，。！？、；".Contains(line[pos].ToString()))pos++;
                    if(pos<line.Length)line=line.Insert(pos,"\n");
                }
            }
            var caption=comic.Label(line,flip?.09f:.375f,top+.018f,.53f,pitch-.06f,FlowPanel.Ink);
            caption.alignment=TextAnchor.MiddleLeft;
            caption.resizeTextMaxSize=Mathf.Max(22,Mathf.RoundToInt(Screen.width*.036f));
        }
        if(lineIndex+1==count && pageIndex+1>=StoryPageCount())
            comic.Key("点击继续  ·  Tap to continue",NextPanel,.896f,primary:true);
        else comic.Label("点击展开下一格",.1f,.90f,.8f,.055f,FlowPanel.Paper);
    }
    void NextPanel()
    {
        var story=GetCurrentPage();
        if(story?.lines==null)return;
        if(++lineIndex*2>=story.lines.Length)
        {
            lineIndex=0;
            if(++pageIndex>=StoryPageCount()) {comic.Clear();StartVideo();return;}
        }
        ShowComic();
    }

    FlowPanel skipPanel;
    IEnumerator Splash()
    {
        var splash=new FlowPanel(transform,uiFont,500);
        splash.Shade(1);
        splash.Box(.33f,.38f,.34f,.21f,FlowPanel.Gold,FlowPanel.Gem);
        splash.Label("SWALLOW’S DIAMOND",.08f,.60f,.84f,.07f,FlowPanel.Paper);
        yield return new WaitForSecondsRealtime(.65f);
        splash.Clear(); splash.Backdrop(true);
        splash.Logo(.28f);
        if(!Application.CanStreamedLevelBeLoaded(CarpetLevelFlow.MenuSceneName))
        {
            JourneyEvents.LoadFailure("startup","missing_scene");
            splash.Note("加载失败，请重试");
            splash.Key("重试",()=>{Destroy(splash.root.parent.gameObject);StartCoroutine(Splash());},.67f); yield break;
        }
        var op=SceneManager.LoadSceneAsync(CarpetLevelFlow.MenuSceneName);
        op.allowSceneActivation=false;
        splash.Frame(OzTheme.Current.Night,.15f,.659f,.70f,.062f);
        var bar=splash.Box(.18f,.68f,0,.016f,FlowPanel.Gold).rectTransform;
        float t=0;
        while(t<1)
        {
            t=Mathf.MoveTowards(t,Mathf.Clamp01(op.progress/.9f),Time.unscaledDeltaTime*2);
            bar.anchorMax=new Vector2(.18f+.64f*t,bar.anchorMax.y);
            yield return null;
        }
        op.allowSceneActivation=true;
    }

    void FinishStory()
    {
        if(CarpetLevelFlow.IsTransitioning)return;
        StopAllCoroutines();
        if(videoPlayer) videoPlayer.Stop();
        skipPanel.Clear();
        skipPanel.Shade(1);
        if(!Journey.Save(0,0))
        {
            skipPanel.Key("保存失败，重试",FinishStory,.44f);
            skipPanel.Key("返回主页",CarpetLevelFlow.EnterMenuFromIntro,.56f);
            return;
        }
        JourneyEvents.EndTutorial();
        Journey.AutoStart=true;
        CarpetLevelFlow.EnterMenuFromIntro();
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= HandleVideoPrepared;
            videoPlayer.loopPointReached -= HandleVideoEnded;
        }
        if (videoTexture != null)
        {
            videoTexture.Release();
            Destroy(videoTexture);
        }
    }

    private void BuildVideoPlayer()
    {
        GameObject host = new GameObject("IntroVideoPlayer", typeof(VideoPlayer));
        host.transform.SetParent(transform, false);
        videoPlayer = host.GetComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.waitForFirstFrame = true;
        videoPlayer.isLooping = false;
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = Path.Combine(Application.streamingAssetsPath, string.IsNullOrEmpty(config.videoPath) ? DefaultVideoPath : config.videoPath).Replace("\\", "/");
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        videoPlayer.prepareCompleted += HandleVideoPrepared;
        videoPlayer.loopPointReached += HandleVideoEnded;

        CreateVideoTexture(1080, 1920);
        videoPlayer.Prepare();
    }

    private void HandleVideoPrepared(VideoPlayer player)
    {
        int width = player.width > 0 ? (int)player.width : 1080;
        int height = player.height > 0 ? (int)player.height : 1920;
        CreateVideoTexture(width, height);
        ApplyCoverSize(width, height);
        player.frame = 0;
        StartCoroutine(ShowPreparedFirstFrame(player));
    }

    private IEnumerator ShowPreparedFirstFrame(VideoPlayer player)
    {
        player.Play();
        yield return null;
        if (state != IntroState.Video && player != null)
        {
            player.Pause();
            player.frame = 0;
        }
    }

    private void HandleStartGame()
    {
        if (state != IntroState.Landing)
        {
            return;
        }

        AudioManager.PlaySfx(AudioSfx.Start);

        if (CarpetLevelMenu.HasStartedGameProgress())
        {
            CarpetLevelFlow.EnterMenuFromIntro();
            return;
        }

        StartStory();
    }

    private void StartStory()
    {
        titleLayer.gameObject.SetActive(false);
        overlayLayer.gameObject.SetActive(true);
        pageIndex = 0;
        lineIndex = 0;
        state = IntroState.Story;
        StartCurrentPage();
    }

    private void StartCurrentPage()
    {
        ClearChildren(storyList);
        lineIndex = 0;
        activeLine = null;
        activeLineValue = "";
        RevealNextLine();
    }

    private void HandleStoryClick()
    {
        if (state == IntroState.Story)
        {
            AudioManager.PlaySfx(AudioSfx.UI);

            if (revealRoutine != null)
            {
                StopCoroutine(revealRoutine);
                revealRoutine = null;
                if (activeLine != null)
                {
                    activeLine.text = activeLineValue;
                }
                return;
            }

            if (pageIndex + 1 < StoryPageCount())
            {
                pageIndex++;
                StartCurrentPage();
                return;
            }

            state = IntroState.AwaitingVideoClick;
            storyHint.text = config.finalStoryHint;
            return;
        }

        if (state == IntroState.AwaitingVideoClick)
        {
            AudioManager.PlaySfx(AudioSfx.UI);
            StartVideo();
        }
    }

    private void RevealNextLine()
    {
        IntroStoryPage page = GetCurrentPage();
        if (page == null || page.lines == null || page.lines.Length == 0)
        {
            return;
        }

        string value = string.Join("\n\n", page.lines);
        lineIndex = page.lines.Length;

        activeLineValue = value;
        activeLine = AddText(storyList, "", Mathf.Max(16, config.storyFontSize), FontStyle.Normal, Color.white);
        activeLine.alignment = TextAnchor.MiddleLeft;
        activeLine.horizontalOverflow = HorizontalWrapMode.Wrap;
        activeLine.verticalOverflow = VerticalWrapMode.Overflow;
        activeLine.lineSpacing = 1.18f;
        revealRoutine = StartCoroutine(RevealLineRoutine(activeLine, value));
    }

    private IEnumerator RevealLineRoutine(Text label, string value)
    {
        float charDelay = Mathf.Max(0.001f, config.lineRevealSeconds / Mathf.Max(1, value.Length));
        for (int i = 0; i <= value.Length; i++)
        {
            label.text = value.Substring(0, i);
            yield return new WaitForSecondsRealtime(charDelay);
        }

        revealRoutine = null;
    }

    private void StartVideo()
    {
        state = IntroState.Video;
        overlayLayer.gameObject.SetActive(false);

        if (videoPlayer == null)
        {
            StartCoroutine(PlayTransitionThenMenu());
            return;
        }

        if (videoPlayer.isPrepared)
        {
            videoPlayer.frame = 0;
            videoPlayer.Play();
        }
        else
        {
            StartCoroutine(PlayWhenPrepared());
        }
    }

    private IEnumerator PlayWhenPrepared()
    {
        float deadline = Time.realtimeSinceStartup + 8f;
        while (videoPlayer != null && !videoPlayer.isPrepared && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        if (videoPlayer != null && videoPlayer.isPrepared)
        {
            videoPlayer.frame = 0;
            videoPlayer.Play();
        }
        else
        {
            StartCoroutine(PlayTransitionThenMenu());
        }
    }

    private void HandleVideoEnded(VideoPlayer player)
    {
        if (state != IntroState.Video)
        {
            return;
        }

        player.Pause();
        StartCoroutine(PlayTransitionThenMenu());
    }

    private IEnumerator PlayTransitionThenMenu()
    {
        state = IntroState.Transition;
        transitionLayer.gameObject.SetActive(true);
        float seconds = Mathf.Max(0.1f, config.transitionSeconds);
        float elapsed = 0f;

        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            float eased = t * t * (3f - 2f * t);
            transitionImage.color = new Color(0f, 0f, 0f, eased);
            transitionText.color = new Color(1f, 1f, 1f, Mathf.Clamp01((eased - 0.25f) / 0.75f));
            transitionText.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1.04f, Mathf.Sin(t * Mathf.PI));
            if (transitionAssetImage != null)
            {
                transitionAssetImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01((eased - 0.15f) / 0.85f));
                transitionAssetImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.86f, 1.08f, eased);
            }
            yield return null;
        }

        FinishStory();
    }

    private IntroStoryPage GetCurrentPage()
    {
        if (config.storyPages == null || pageIndex < 0 || pageIndex >= config.storyPages.Length)
        {
            return null;
        }
        return config.storyPages[pageIndex];
    }

    private int StoryPageCount()
    {
        return config.storyPages == null ? 0 : config.storyPages.Length;
    }

    private void CreateVideoTexture(int width, int height)
    {
        width = Mathf.Clamp(width, 16, 4096);
        height = Mathf.Clamp(height, 16, 4096);

        if (videoTexture != null && videoTexture.width == width && videoTexture.height == height)
        {
            return;
        }

        if (videoTexture != null)
        {
            videoTexture.Release();
            Destroy(videoTexture);
        }

        videoTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
        videoTexture.Create();
        videoImage.texture = videoTexture;
        if (videoPlayer != null)
        {
            videoPlayer.targetTexture = videoTexture;
        }
    }

    private void ApplyCoverSize(int width, int height)
    {
        float contentAspect = width / Mathf.Max(1f, (float)height);
        float referenceAspect = 1080f / 1920f;
        float coverWidth = 1080f;
        float coverHeight = 1920f;

        if (contentAspect > referenceAspect)
        {
            coverWidth = coverHeight * contentAspect;
        }
        else
        {
            coverHeight = coverWidth / Mathf.Max(0.01f, contentAspect);
        }

        videoRect.sizeDelta = new Vector2(coverWidth, coverHeight);
    }

    private IntroConfig LoadConfig()
    {
        string path = Path.Combine(Application.streamingAssetsPath, ConfigPath);
        if (File.Exists(path))
        {
            try
            {
                IntroConfig loaded = JsonUtility.FromJson<IntroConfig>(File.ReadAllText(path));
                if (loaded != null)
                {
                    return loaded.WithDefaults();
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("Failed to read intro config: " + error.Message);
            }
        }

        return IntroConfig.Default();
    }

    private static string SafeResourcePath(string value, string fallback)
    {
        string path = string.IsNullOrEmpty(value) ? fallback : value;
        return Path.ChangeExtension(path.Replace("\\", "/"), null);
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

    private static void Center(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
    }

    private static void Fill(RectTransform rect, float inset = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Vector2 FitInside(Vector2 maxSize, float width, float height)
    {
        float aspect = Mathf.Max(0.01f, width) / Mathf.Max(0.01f, height);
        float fittedWidth = maxSize.x;
        float fittedHeight = fittedWidth / aspect;
        if (fittedHeight > maxSize.y)
        {
            fittedHeight = maxSize.y;
            fittedWidth = fittedHeight * aspect;
        }
        return new Vector2(fittedWidth, fittedHeight);
    }

    private static void Fit(RectTransform rect, float inset = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }

    private static Color ParseColor(string value, Color fallback)
    {
        if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out Color parsed))
        {
            return parsed;
        }
        return fallback;
    }

    [Serializable]
    private sealed class IntroConfig
    {
        public string videoPath = DefaultVideoPath;
        public string logoResource = DefaultLogoResourcePath;
        public string backgroundColor = "#000000";
        public string startButtonResource = DefaultStartButtonResourcePath;
        public string startButtonText = "\u5f00\u59cb\u6e38\u620f";
        public string startButtonColor = "#111111dd";
        public float storyOverlayAlpha = 0.78f;
        public int storyFontSize = 34;
        public float storyLineHeight = 92f;
        public float lineRevealSeconds = 1.15f;
        public string storyHint = "\u70b9\u51fb\u7ee7\u7eed";
        public string finalStoryHint = "\u518d\u6b21\u70b9\u51fb\u5f00\u59cb";
        public string transitionLabel = "LOADING";
        public string transitionImageResource = "";
        public float transitionSeconds = 1.4f;
        public IntroStoryPage[] storyPages = Array.Empty<IntroStoryPage>();

        public static IntroConfig Default()
        {
            return new IntroConfig
            {
                storyPages = CreateDefaultStoryPages()
            }.WithDefaults();
        }

        private static IntroStoryPage[] CreateDefaultStoryPages()
        {
            return new[]
            {
                new IntroStoryPage
                {
                    lines = new[]
                    {
                        "AX7-19 QV0L 7M2T",
                        "K4N-88 LUMEN / NODE / TRACE",
                        "RZQ-314 00FF AWAKE",
                        "THIS PAGE IS A PLACEHOLDER FOR STORY COPY."
                    }
                }
            };
        }

        public IntroConfig WithDefaults()
        {
            if (string.IsNullOrEmpty(videoPath))
            {
                videoPath = DefaultVideoPath;
            }
            if (string.IsNullOrEmpty(logoResource))
            {
                logoResource = DefaultLogoResourcePath;
            }
            if (string.IsNullOrEmpty(startButtonResource))
            {
                startButtonResource = DefaultStartButtonResourcePath;
            }
            if (string.IsNullOrEmpty(startButtonText))
            {
                startButtonText = "\u5f00\u59cb\u6e38\u620f";
            }
            if (string.IsNullOrEmpty(storyHint))
            {
                storyHint = "\u70b9\u51fb\u7ee7\u7eed";
            }
            if (string.IsNullOrEmpty(finalStoryHint))
            {
                finalStoryHint = "\u518d\u6b21\u70b9\u51fb\u5f00\u59cb";
            }
            if (string.IsNullOrEmpty(transitionLabel))
            {
                transitionLabel = "LOADING";
            }
            if (storyPages == null || storyPages.Length == 0)
            {
                storyPages = CreateDefaultStoryPages();
            }
            storyOverlayAlpha = Mathf.Clamp01(storyOverlayAlpha <= 0f ? 0.78f : storyOverlayAlpha);
            storyFontSize = storyFontSize <= 0 ? 34 : storyFontSize;
            storyLineHeight = storyLineHeight <= 0f ? 92f : storyLineHeight;
            lineRevealSeconds = lineRevealSeconds <= 0f ? 1.15f : lineRevealSeconds;
            transitionSeconds = transitionSeconds <= 0f ? 1.4f : transitionSeconds;
            return this;
        }
    }

    [Serializable]
    private sealed class IntroStoryPage
    {
        public string[] lines = Array.Empty<string>();
    }

    private enum IntroState
    {
        Landing,
        Story,
        AwaitingVideoClick,
        Video,
        Transition
    }
}
