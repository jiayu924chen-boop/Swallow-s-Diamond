using UnityEngine;

/// <summary>Keeps layout under controller ownership while the child visual uses an editable AnimationClip.</summary>
[RequireComponent(typeof(Animator))]
public sealed class UnlockArrowPointerMotion : MonoBehaviour
{
    private Animator animator;

    public void Init(RectTransform target, Vector2 position)
    {
        if (target != null) target.anchoredPosition = position;
        ResolveAnimator();
        if (animator != null)
        {
            // Distance and cycle are authored in UnlockArrowPulse.anim.
            animator.speed = 1f;
            animator.Play("Pulse", 0, 0f);
        }
    }

    private void OnEnable()
    {
        ResolveAnimator();
        if (animator != null) animator.enabled = true;
    }

    private void OnDisable()
    {
        if (animator != null) animator.enabled = false;
    }

    private void ResolveAnimator()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (animator != null) animator.updateMode = AnimatorUpdateMode.UnscaledTime;
    }
}
