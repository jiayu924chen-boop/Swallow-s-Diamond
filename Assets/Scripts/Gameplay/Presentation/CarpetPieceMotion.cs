using UnityEngine;

public sealed class CarpetPieceMotion : MonoBehaviour
{
    private RectTransform rect;
    private Vector2 from;
    private Vector2 to;
    private float duration = 0.12f;
    private float elapsed;
    private float startScale;
    private float targetScale = 1f;
    private AnimationCurve movementEase;

    public void Play(Vector2 startPosition, Vector2 endPosition, float seconds, float scale, AnimationCurve ease = null)
    {
        rect = transform as RectTransform;
        enabled = true;
        from = startPosition;
        to = endPosition;
        duration = Mathf.Max(0.01f, seconds);
        targetScale = Mathf.Max(0.01f, scale);
        movementEase = ease;
        elapsed = 0f;

        if (rect != null)
        {
            rect.anchoredPosition = from;
            startScale = rect.localScale.x;
        }
    }

    // Keep the selection scale animation, but never tween behind a held pointer.
    public void Follow(Vector2 position)
    {
        from = to = position;
        rect.anchoredPosition = position;
    }

    private void Update()
    {
        if (rect == null)
        {
            rect = transform as RectTransform;
            if (rect == null)
            {
                enabled = false;
                return;
            }
        }

        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float eased = movementEase != null && movementEase.length > 0 ? movementEase.Evaluate(t) : t * t * (3f - 2f * t);
        rect.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
        rect.localScale = Vector3.one * Mathf.Lerp(startScale, targetScale, eased);

        if (t >= 1f)
        {
            rect.anchoredPosition = to;
            rect.localScale = Vector3.one * targetScale;
            enabled = false;
        }
    }
}
