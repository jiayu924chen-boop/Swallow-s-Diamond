using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MenuDecorationTriggeredFrameAnimator : MonoBehaviour
{
    private RectTransform rect;
    private Image image;
    private Image overlayImage;
    private Sprite idleFrame;
    private Sprite[][] sequences = Array.Empty<Sprite[]>();
    private Vector2 origin;
    private Vector3 baseScale = Vector3.one;
    private float triggerIntervalSeconds = 5f;
    private float triggerFrameSeconds = 0.05f;
    private float breathAmplitude = 6f;
    private float breathScale = 0.018f;
    private float breathSeconds = 2.8f;
    private float frameFadeSeconds = 0.08f;
    private float idleElapsed;
    private float animationElapsed;
    private float fadeElapsed = 99f;
    private int nextSequenceIndex;
    private int activeSequenceIndex = -1;
    private int currentFrame = -1;

    public void Init(RectTransform target, Image targetImage, Sprite idleSprite, Sprite[][] animationSequences, Vector2 basePosition, float intervalSeconds, float frameSeconds, float amplitude, float scale, float seconds, float fadeSeconds)
    {
        rect = target;
        image = targetImage;
        idleFrame = idleSprite;
        sequences = (animationSequences ?? Array.Empty<Sprite[]>())
            .Where(sequence => sequence != null && sequence.Length > 0)
            .ToArray();
        origin = basePosition;
        baseScale = target != null ? target.localScale : Vector3.one;
        triggerIntervalSeconds = Mathf.Max(0.1f, intervalSeconds);
        triggerFrameSeconds = Mathf.Max(0.01f, frameSeconds);
        breathAmplitude = Mathf.Max(0f, amplitude);
        breathScale = Mathf.Max(0f, scale);
        breathSeconds = Mathf.Max(0.1f, seconds);
        frameFadeSeconds = Mathf.Max(0f, fadeSeconds);
        EnsureOverlayImage();
        SetSprite(idleFrame);
    }

    private void Awake()
    {
        if (rect == null)
        {
            rect = transform as RectTransform;
        }
        if (image == null)
        {
            image = GetComponent<Image>();
        }
    }

    private void Update()
    {
        if (rect == null || image == null || sequences.Length == 0)
        {
            return;
        }

        if (activeSequenceIndex >= 0)
        {
            animationElapsed += Time.unscaledDeltaTime;
            UpdateActiveSequence();
        }
        else
        {
            idleElapsed += Time.unscaledDeltaTime;
            if (idleElapsed >= triggerIntervalSeconds)
            {
                StartNextSequence();
            }
        }

        UpdateFrameFade();
        ApplyBreath();
    }

    private void StartNextSequence()
    {
        for (int attempt = 0; attempt < sequences.Length; attempt++)
        {
            int index = nextSequenceIndex % sequences.Length;
            nextSequenceIndex = (nextSequenceIndex + 1) % sequences.Length;
            if (sequences[index] == null || sequences[index].Length == 0)
            {
                continue;
            }

            activeSequenceIndex = index;
            animationElapsed = 0f;
            currentFrame = -1;
            SetSequenceFrame(0);
            return;
        }
    }

    private void UpdateActiveSequence()
    {
        if (activeSequenceIndex < 0 || activeSequenceIndex >= sequences.Length)
        {
            FinishSequence();
            return;
        }

        Sprite[] sequence = sequences[activeSequenceIndex];
        if (sequence == null || sequence.Length == 0)
        {
            FinishSequence();
            return;
        }

        int frameIndex = Mathf.Clamp(Mathf.FloorToInt(animationElapsed / triggerFrameSeconds), 0, sequence.Length - 1);
        SetSequenceFrame(frameIndex);
        if (animationElapsed >= triggerFrameSeconds * sequence.Length)
        {
            FinishSequence();
        }
    }

    private void SetSequenceFrame(int index)
    {
        if (activeSequenceIndex < 0 || activeSequenceIndex >= sequences.Length)
        {
            return;
        }
        if (index == currentFrame)
        {
            return;
        }

        Sprite[] sequence = sequences[activeSequenceIndex];
        if (sequence == null || index < 0 || index >= sequence.Length)
        {
            return;
        }

        currentFrame = index;
        SetSprite(sequence[index]);
    }

    private void FinishSequence()
    {
        activeSequenceIndex = -1;
        currentFrame = -1;
        animationElapsed = 0f;
        idleElapsed = 0f;
        SetSprite(idleFrame);
    }

    private void SetSprite(Sprite sprite)
    {
        if (image == null || image.sprite == sprite)
        {
            return;
        }

        if (overlayImage != null && image.sprite != null && frameFadeSeconds > 0f)
        {
            overlayImage.sprite = image.sprite;
            overlayImage.color = image.color;
            fadeElapsed = 0f;
        }
        image.sprite = sprite;
    }

    private void ApplyBreath()
    {
        float breath = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / breathSeconds);
        rect.anchoredPosition = origin + new Vector2(0f, breath * breathAmplitude);
        float yScale = 1f + breath * breathScale;
        float xScale = 1f - breath * breathScale * 0.25f;
        rect.localScale = new Vector3(baseScale.x * xScale, baseScale.y * yScale, baseScale.z);
    }

    private void EnsureOverlayImage()
    {
        if (image == null || overlayImage != null || frameFadeSeconds <= 0f)
        {
            return;
        }

        GameObject overlayObject = new GameObject("TriggeredFrameCrossfade", typeof(RectTransform), typeof(Image));
        overlayObject.transform.SetParent(image.transform, false);
        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        overlayImage = overlayObject.GetComponent<Image>();
        overlayImage.preserveAspect = image.preserveAspect;
        overlayImage.raycastTarget = false;
        Color color = image.color;
        color.a = 0f;
        overlayImage.color = color;
    }

    private void UpdateFrameFade()
    {
        if (overlayImage == null || frameFadeSeconds <= 0f)
        {
            return;
        }

        fadeElapsed += Time.unscaledDeltaTime;
        float alpha = 1f - Mathf.Clamp01(fadeElapsed / frameFadeSeconds);
        Color color = image != null ? image.color : Color.white;
        color.a *= alpha;
        overlayImage.color = color;
    }
}
