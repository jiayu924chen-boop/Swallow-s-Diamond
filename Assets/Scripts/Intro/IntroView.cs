using UnityEngine;
using UnityEngine.UI;

/// <summary>Serialized view contract for Intro.prefab. Layout and graphics belong to the prefab.</summary>
public sealed class IntroView : MonoBehaviour
{
    public RawImage videoImage;
    public RectTransform titleLayer;
    public Button startButton;
    public RectTransform overlayLayer;
    public Image overlayImage;
    public Button storyButton;
    public RectTransform storyList;
    public Text storyHint;
    public RectTransform transitionLayer;
    public Image transitionImage;
    public RawImage transitionAssetImage;
    public Text transitionText;

    public bool HasRequiredBindings => videoImage != null && titleLayer != null &&
        startButton != null && overlayLayer != null && overlayImage != null && storyButton != null &&
        storyList != null && storyHint != null && transitionLayer != null && transitionImage != null && transitionText != null;
}
