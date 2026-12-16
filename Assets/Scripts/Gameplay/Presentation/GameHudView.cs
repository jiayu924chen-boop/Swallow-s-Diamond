using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Direct bindings for the artist-editable gameplay HUD prefab.</summary>
public sealed class GameHudView : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private RectTransform boardFrame;
    [SerializeField] private RectTransform boardContent;
    [SerializeField] private RectTransform levelDigits;
    [SerializeField] private Image levelWord;
    [SerializeField] private Text fallbackTitle;
    [SerializeField] private Button backButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Image backIcon;
    [SerializeField] private Image restartIcon;

    private UnityAction backAction;
    private UnityAction restartAction;

    public void UseJourneyLayout()
    {
        backButton.gameObject.SetActive(false);
        restartButton.gameObject.SetActive(false);
        levelWord.gameObject.SetActive(false);
        levelDigits.gameObject.SetActive(false);
        if(fallbackTitle) fallbackTitle.gameObject.SetActive(false);
    }
    public Image Background => background;
    public RectTransform BoardFrame => boardFrame;
    public RectTransform BoardContent => boardContent;
    public RectTransform LevelDigits => levelDigits;
    public Text FallbackTitle => fallbackTitle;
    public bool HasRequiredBindings => background != null && boardFrame != null && boardContent != null
        && levelDigits != null && levelWord != null && backButton != null && restartButton != null;

    public void Bind(Action onBack, Action onRestart, Sprite word, Sprite back, Sprite restart)
    {
        Unbind();
        backAction = () => onBack?.Invoke();
        restartAction = () => onRestart?.Invoke();
        backButton.onClick.AddListener(backAction);
        restartButton.onClick.AddListener(restartAction);
        if (word != null) levelWord.sprite = word;
        if (back != null && backIcon != null) backIcon.sprite = back;
        if (restart != null && restartIcon != null) restartIcon.sprite = restart;
        bool useArt = levelWord.sprite != null;
        levelWord.gameObject.SetActive(useArt);
        levelDigits.gameObject.SetActive(useArt);
        if (fallbackTitle != null) fallbackTitle.gameObject.SetActive(!useArt);
    }

    private void OnDestroy() => Unbind();

    private void Unbind()
    {
        if (backButton != null && backAction != null) backButton.onClick.RemoveListener(backAction);
        if (restartButton != null && restartAction != null) restartButton.onClick.RemoveListener(restartAction);
        backAction = null;
        restartAction = null;
    }
}
