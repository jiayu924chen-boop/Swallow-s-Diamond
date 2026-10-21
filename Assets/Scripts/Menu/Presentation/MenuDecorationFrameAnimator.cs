using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MenuDecorationFrameAnimator : MonoBehaviour
{
    private RectTransform rect;
    private Image image;
    private Image overlayImage;
    private Sprite[] frames = Array.Empty<Sprite>();
    private float[] durations = Array.Empty<float>();
    private Vector2 origin;
    private Vector3 baseScale = Vector3.one;
    private float elapsed;
    private float fadeElapsed = 99f;
    private float totalDuration = 1f;
    private float breathAmplitude = 6f;
    private float breathScale = 0.018f;
    private float breathSeconds = 2.8f;
    private float frameFadeSeconds = 0.08f;
    private int currentFrame = -1;

    public void Init(RectTransform target, Image targetImage, Sprite[] sprites, float[] frameDurations, Vector2 basePosition, float amplitude, float scale, float seconds, float fadeSeconds)
    {
        rect = target;
        image = targetImage;
        frames = sprites ?? Array.Empty<Sprite>();
        durations = NormalizeDurations(frames.Length, frameDurations);
        origin = basePosition;
        baseScale = target != null ? target.localScale : Vector3.one;
        breathAmplitude = Mathf.Max(0f, amplitude);
        breathScale = Mathf.Max(0f, scale);
        breathSeconds = Mathf.Max(0.1f, seconds);
        frameFadeSeconds = Mathf.Max(0f, fadeSeconds);
        totalDuration = Mathf.Max(0.01f, durations.Sum());
        EnsureOverlayImage();
        SetFrame(0);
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
        if (rect == null || image == null || frames.Length == 0)
        {
            return;
        }

        elapsed = (elapsed + Time.unscaledDeltaTime) % Mathf.Max(0.01f, totalDuration);
        SetFrame(FrameIndexAt(elapsed));
        UpdateFrameFade();

        float breath = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / breathSeconds);
        rect.anchoredPosition = origin + new Vector2(0f, breath * breathAmplitude);
        float yScale = 1f + breath * breathScale;
        float xScale = 1f - breath * breathScale * 0.25f;
        rect.localScale = new Vector3(baseScale.x * xScale, baseScale.y * yScale, baseScale.z);
    }

    private void SetFrame(int index)
    {
        if (index == currentFrame || index < 0 || index >= frames.Length)
        {
            return;
        }
        if (currentFrame >= 0 && overlayImage != null && image != null && image.sprite != null && frameFadeSeconds > 0f)
        {
            overlayImage.sprite = image.sprite;
            overlayImage.color = image.color;
            fadeElapsed = 0f;
        }
        currentFrame = index;
        image.sprite = frames[index];
    }

    private void EnsureOverlayImage()
    {
        if (image == null || overlayImage != null || frameFadeSeconds <= 0f)
        {
            return;
        }

        GameObject overlayObject = new GameObject("FrameCrossfade", typeof(RectTransform), typeof(Image));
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

    private int FrameIndexAt(float time)
    {
        float cursor = 0f;
        for (int i = 0; i < durations.Length; i++)
        {
            cursor += durations[i];
            if (time <= cursor)
            {
                return i;
            }
        }
        return durations.Length - 1;
    }

    private static float[] NormalizeDurations(int count, float[] input)
    {
        if (count <= 0)
        {
            return Array.Empty<float>();
        }

        float[] result = new float[count];
        for (int i = 0; i < count; i++)
        {
            float value = input != null && i < input.Length ? input[i] : 0.8f;
            result[i] = Mathf.Max(0.05f, value);
        }
        return result;
    }
}
