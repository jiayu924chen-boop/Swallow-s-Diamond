using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed partial class IntroSceneController
{
    private const string IntroViewPath = "Prefabs/Intro/Intro";

    private void BuildUi()
    {
        GameObject prefab = Resources.Load<GameObject>(IntroViewPath);
        IntroView template = prefab != null ? prefab.GetComponent<IntroView>() : null;
        if (template == null || !template.HasRequiredBindings)
        {
            Debug.LogWarning("Intro view is missing or incomplete. Use Tools/Swallow Diamond/Bake Missing Intro View.");
            BuildLegacyUi();
            return;
        }

        IntroView view = Instantiate(prefab, transform, false).GetComponent<IntroView>();
        foreach (Text label in view.GetComponentsInChildren<Text>(true))
            if (label.font == null) label.font = uiFont;
        videoImage = view.videoImage;
        videoRect = videoImage.rectTransform;
        titleLayer = view.titleLayer;
        overlayLayer = view.overlayLayer;
        overlayImage = view.overlayImage;
        storyList = view.storyList;
        storyHint = view.storyHint;
        transitionLayer = view.transitionLayer;
        transitionImage = view.transitionImage;
        transitionAssetImage = view.transitionAssetImage;
        transitionText = view.transitionText;
        // Runtime callbacks belong to the controller; artists may add persistent
        // UnityEvents on the prefab without the controller erasing them.
        view.startButton.onClick.AddListener(HandleStartGame);
        view.storyButton.onClick.AddListener(HandleStoryClick);
        titleLayer.gameObject.SetActive(true);
        overlayLayer.gameObject.SetActive(false);
        transitionLayer.gameObject.SetActive(false);
    }

    private void BuildLegacyUi()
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
        Image fallback = root.gameObject.AddComponent<Image>();
        fallback.color = ParseColor(config.backgroundColor, Color.black);
        fallback.raycastTarget = false;

        videoRect = AddRect("IntroVideoFrame", root);
        Center(videoRect);
        videoRect.sizeDelta = new Vector2(1080, 1920);
        videoImage = videoRect.gameObject.AddComponent<RawImage>();
        videoImage.color = Color.white;
        videoImage.raycastTarget = false;

        titleLayer = AddRect("TitleLayer", root);
        Stretch(titleLayer);
        BuildTitleLayer(titleLayer);

        overlayLayer = AddRect("StoryOverlay", root);
        Stretch(overlayLayer);
        overlayImage = overlayLayer.gameObject.AddComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(config.storyOverlayAlpha));

        Button storyButton = overlayLayer.gameObject.AddComponent<Button>();
        storyButton.targetGraphic = overlayImage;
        storyButton.transition = Selectable.Transition.None;
        storyButton.onClick.AddListener(HandleStoryClick);

        BuildStoryContent(overlayLayer);
        overlayLayer.gameObject.SetActive(false);

        transitionLayer = AddRect("TransitionLayer", root);
        Stretch(transitionLayer);
        transitionImage = transitionLayer.gameObject.AddComponent<Image>();
        transitionImage.color = new Color(0f, 0f, 0f, 0f);
        transitionImage.raycastTarget = false;
        Texture2D transitionTexture = string.IsNullOrEmpty(config.transitionImageResource)
            ? null
            : Resources.Load<Texture2D>(SafeResourcePath(config.transitionImageResource, ""));
        if (transitionTexture != null)
        {
            RectTransform transitionAssetRect = AddRect("TransitionAsset", transitionLayer);
            Center(transitionAssetRect);
            transitionAssetRect.sizeDelta = new Vector2(520f, 520f);
            transitionAssetImage = transitionAssetRect.gameObject.AddComponent<RawImage>();
            transitionAssetImage.texture = transitionTexture;
            transitionAssetImage.color = new Color(1f, 1f, 1f, 0f);
            transitionAssetImage.raycastTarget = false;
        }
        transitionText = AddText(transitionLayer, config.transitionLabel, 36, FontStyle.Bold, Color.white);
        transitionText.alignment = TextAnchor.MiddleCenter;
        transitionText.color = new Color(1f, 1f, 1f, 0f);
        Fill(transitionText.rectTransform, 32f);
        transitionLayer.gameObject.SetActive(false);
        IntroView view = canvasObject.AddComponent<IntroView>();
        view.videoImage = videoImage;
        view.titleLayer = titleLayer;
        view.startButton = titleLayer.GetComponentInChildren<Button>(true);
        view.overlayLayer = overlayLayer;
        view.overlayImage = overlayImage;
        view.storyButton = storyButton;
        view.storyList = storyList;
        view.storyHint = storyHint;
        view.transitionLayer = transitionLayer;
        view.transitionImage = transitionImage;
        view.transitionAssetImage = transitionAssetImage;
        view.transitionText = transitionText;
    }

    private void BuildTitleLayer(RectTransform root)
    {
        RectTransform logoRect = AddRect("Logo", root);
        logoRect.anchorMin = new Vector2(0.5f, 1f);
        logoRect.anchorMax = new Vector2(0.5f, 1f);
        logoRect.pivot = new Vector2(0.5f, 1f);
        logoRect.anchoredPosition = new Vector2(0f, -110f);
        logoRect.sizeDelta = new Vector2(900f, 520f);

        Texture2D logoTexture = Resources.Load<Texture2D>(SafeResourcePath(config.logoResource, DefaultLogoResourcePath));
        if (logoTexture != null)
        {
            logoRect.sizeDelta = FitInside(new Vector2(900f, 520f), logoTexture.width, logoTexture.height);
            RawImage logo = logoRect.gameObject.AddComponent<RawImage>();
            logo.texture = logoTexture;
            logo.color = Color.white;
            logo.raycastTarget = false;
        }
        else
        {
            Text logoText = AddText(logoRect, "SWALLOW'S\nDIAMOND", 72, FontStyle.Bold, Color.black);
            logoText.alignment = TextAnchor.MiddleCenter;
            Fit(logoText.rectTransform, 0f);
        }

        RectTransform buttonRect = AddRect("StartButton", root);
        buttonRect.anchorMin = new Vector2(0.5f, 0f);
        buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(0f, 640f);
        buttonRect.sizeDelta = new Vector2(570f, 188f);

        Graphic buttonGraphic;
        Texture2D startButtonTexture = Resources.Load<Texture2D>(SafeResourcePath(config.startButtonResource, DefaultStartButtonResourcePath));
        if (startButtonTexture != null)
        {
            buttonRect.sizeDelta = FitInside(new Vector2(570f, 188f), startButtonTexture.width, startButtonTexture.height);
            RawImage buttonImage = buttonRect.gameObject.AddComponent<RawImage>();
            buttonImage.texture = startButtonTexture;
            buttonImage.color = Color.white;
            buttonGraphic = buttonImage;
        }
        else
        {
            Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
            buttonImage.color = ParseColor(config.startButtonColor, new Color(0.08f, 0.08f, 0.08f, 0.88f));
            Text buttonText = AddText(buttonRect, config.startButtonText, 36, FontStyle.Bold, Color.white);
            Fill(buttonText.rectTransform, 18f);
            buttonGraphic = buttonImage;
        }

        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonGraphic;
        button.onClick.AddListener(HandleStartGame);
    }

    private void BuildStoryContent(RectTransform root)
    {
        RectTransform panel = AddRect("StoryPanel", root);
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(900f, 1500f);

        storyList = panel;
        storyHint = AddText(root, config.storyHint, 24, FontStyle.Normal, new Color(1f, 1f, 1f, 0.58f));
        storyHint.alignment = TextAnchor.LowerCenter;
        storyHint.rectTransform.anchorMin = new Vector2(0f, 0f);
        storyHint.rectTransform.anchorMax = new Vector2(1f, 0f);
        storyHint.rectTransform.pivot = new Vector2(0.5f, 0f);
        storyHint.rectTransform.anchoredPosition = new Vector2(0f, 78f);
        storyHint.rectTransform.sizeDelta = new Vector2(-120f, 58f);
    }

}
