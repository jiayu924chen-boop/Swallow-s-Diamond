using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Pointer input only; scale poses and blend timing are authored in the Animator.</summary>
[RequireComponent(typeof(Animator))]
public sealed class UiPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private static readonly int Pressed = Animator.StringToHash("Pressed");
    [SerializeField] private Animator animator;

    private void Awake()
    {
        animator = animator != null ? animator : GetComponent<Animator>();
        if (animator.runtimeAnimatorController == null)
        {
            UiAnimationConfig config = Resources.Load<UiAnimationConfig>("Config/UiAnimationConfig");
            if (config != null) animator.runtimeAnimatorController = config.buttonPressController;
        }
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
    }

    private void OnEnable()
    {
        SetPressed(false);
        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            animator.Play("Normal", 0, 0f);
            animator.Update(0f);
        }
    }

    private void OnDisable() => SetPressed(false);

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) SetPressed(true);
    }

    public void OnPointerUp(PointerEventData eventData) => SetPressed(false);
    public void OnPointerExit(PointerEventData eventData) => SetPressed(false);

    private void SetPressed(bool pressed)
    {
        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null) animator.SetBool(Pressed, pressed);
    }
}
