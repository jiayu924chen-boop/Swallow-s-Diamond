using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class ChapterButtonStateController : MonoBehaviour
{
    private const float UnlockArrowGap = 44f;
    private const float ChapterTwoUnlockArrowGap = 30f;
    private const float UnlockArrowFallbackSize = 144f;

    [SerializeField] private GameObject lockState;
    [SerializeField] private GameObject unlockState;
    [SerializeField] private GameObject finishState;
    [SerializeField] private ChapterButtonState currentState = ChapterButtonState.Lock;
    [SerializeField] private Animator animator;

    private RawImage unlockArrowImage;
    private GameObject unlockArrowRoot;
    private UnlockArrowPointerMotion unlockArrowMotion;

    private const string LockAnimation = "Lock";
    private const string UnlockAnimation = "Unlock";
    private const string FinishAnimation = "Finish";
    private const string LockToUnlockAnimation = "LockToUnlock";
    private const string UnlockToFinishAnimation = "UnlockToFinish";

    public ChapterButtonState CurrentState => currentState;

    private void Awake()
    {
        ResolveBindings();
        ShowState(currentState);
    }

    private void Reset()
    {
        ResolveBindings();
        ShowState(ChapterButtonState.Lock);
    }

    private void OnValidate()
    {
        ResolveBindings();
        ShowState(currentState);
    }

    public void SetLockState()
    {
        ShowState(ChapterButtonState.Lock);
    }

    public void SetUnlockState()
    {
        ShowState(ChapterButtonState.Unlock);
    }

    public void SetFinishState()
    {
        ShowState(ChapterButtonState.Finish);
    }

    public void PlayLockToUnlock()
    {
        PlayLockToUnlock(true);
    }

    public void PlayLockToUnlock(bool showUnlockArrow)
    {
        PlayTransition(ChapterButtonState.Unlock, LockToUnlockAnimation);
        if (showUnlockArrow)
        {
            ShowUnlockArrow();
        }
    }

    public void PlayUnlockToFinish()
    {
        AudioManager.PlaySfx(AudioSfx.Chapter);
        PlayTransition(ChapterButtonState.Finish, UnlockToFinishAnimation);
    }

    public void ApplyState(ChapterButtonState state)
    {
        ShowState(state);
    }

    public void ShowState(ChapterButtonState state)
    {
        currentState = state;

        SetStateObjectActive(lockState, state == ChapterButtonState.Lock);
        SetStateObjectActive(unlockState, state == ChapterButtonState.Unlock);
        SetStateObjectActive(finishState, state == ChapterButtonState.Finish);
        HideUnlockArrow();
        PlayAnimation(StateAnimationName(state));
    }

    private void PlayTransition(ChapterButtonState finalState, string animationName)
    {
        ShowState(finalState);
        PlayAnimation(animationName);
    }

    private void ResolveBindings()
    {
        lockState = lockState != null ? lockState : FindDirectChild("Lock");
        unlockState = unlockState != null ? unlockState : FindDirectChild("Unlock", "UnLock");
        finishState = finishState != null ? finishState : FindDirectChild("Finish");
        animator = animator != null ? animator : GetComponent<Animator>();
    }

    private GameObject FindDirectChild(params string[] names)
    {
        if (names == null || names.Length == 0)
        {
            return null;
        }

        foreach (Transform child in transform)
        {
            foreach (string name in names)
            {
                if (string.Equals(child.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return child.gameObject;
                }
            }
        }

        return null;
    }

    private void PlayAnimation(string animationName)
    {
        if (animator != null && animator.gameObject.activeInHierarchy && !string.IsNullOrEmpty(animationName))
        {
            animator.Play(animationName, 0, 0f);
        }
    }

    private void ShowUnlockArrow()
    {
        RawImage arrow = EnsureUnlockArrow();
        if (arrow == null)
        {
            return;
        }

        unlockArrowRoot.SetActive(true);
    }

    private void HideUnlockArrow()
    {
        if (unlockArrowImage != null)
        {
            unlockArrowRoot.SetActive(false);
        }
    }

    private RawImage EnsureUnlockArrow()
    {
        if (unlockArrowImage != null)
        {
            PositionUnlockArrow(unlockArrowRoot.transform as RectTransform);
            return unlockArrowImage;
        }

        UiAnimationConfig config = Resources.Load<UiAnimationConfig>("Config/UiAnimationConfig");
        if (config == null || config.unlockArrowPrefab == null)
        {
            Debug.LogWarning("Unlock arrow prefab is missing from Config/UiAnimationConfig.");
            return null;
        }

        unlockArrowRoot = Instantiate(config.unlockArrowPrefab, transform, false);
        unlockArrowImage = unlockArrowRoot.GetComponentInChildren<RawImage>(true);
        unlockArrowMotion = unlockArrowRoot.GetComponent<UnlockArrowPointerMotion>();
        PositionUnlockArrow(unlockArrowRoot.transform as RectTransform);
        return unlockArrowImage;
    }

    private void PositionUnlockArrow(RectTransform arrowRect)
    {
        if (arrowRect == null)
        {
            return;
        }

        RectTransform buttonRect = transform as RectTransform;
        float buttonWidth = ResolveRectSize(buttonRect, true);
        float buttonHeight = ResolveRectSize(buttonRect, false);
        float arrowSize = Mathf.Max(36f, Mathf.Min(UnlockArrowFallbackSize, buttonHeight * 1.35f));

        arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
        arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        arrowRect.pivot = new Vector2(0.5f, 0.5f);
        arrowRect.sizeDelta = new Vector2(arrowSize, arrowSize);
        float gap = IsChapterTwoButton() ? ChapterTwoUnlockArrowGap : UnlockArrowGap;
        arrowRect.anchoredPosition = new Vector2(-(buttonWidth * 0.5f + gap + arrowSize * 0.5f), 0f);
        arrowRect.localRotation = Quaternion.identity;
        arrowRect.localScale = Vector3.one;
        if (unlockArrowMotion != null)
        {
            unlockArrowMotion.Init(arrowRect, arrowRect.anchoredPosition);
        }
    }

    private bool IsChapterTwoButton()
    {
        return string.Equals(name, "ChapterButton2", StringComparison.OrdinalIgnoreCase);
    }

    private static float ResolveRectSize(RectTransform rect, bool width)
    {
        if (rect == null)
        {
            return width ? 0f : UnlockArrowFallbackSize;
        }

        float rectValue = width ? rect.rect.width : rect.rect.height;
        if (rectValue > 0f)
        {
            return rectValue;
        }

        float sizeDeltaValue = width ? Mathf.Abs(rect.sizeDelta.x) : Mathf.Abs(rect.sizeDelta.y);
        if (sizeDeltaValue > 0f)
        {
            return sizeDeltaValue;
        }

        return width ? 0f : UnlockArrowFallbackSize;
    }

    private static string StateAnimationName(ChapterButtonState state)
    {
        switch (state)
        {
            case ChapterButtonState.Unlock:
                return UnlockAnimation;
            case ChapterButtonState.Finish:
                return FinishAnimation;
            default:
                return LockAnimation;
        }
    }

    private static void SetStateObjectActive(GameObject stateObject, bool active)
    {
        if (stateObject == null)
        {
            return;
        }

        stateObject.SetActive(active);

        Graphic graphic = stateObject.GetComponent<Graphic>();
        if (graphic != null)
        {
            graphic.raycastTarget = false;
        }
    }
}

public enum ChapterButtonState
{
    Lock,
    Unlock,
    Finish
}


