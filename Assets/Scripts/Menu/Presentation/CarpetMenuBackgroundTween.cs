using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CarpetMenuBackgroundTween : MonoBehaviour
{
    private RectTransform rect;
    private Graphic graphic;
    private Vector2 origin;
    private float speed = 1f;
    private float phase;

    public void Init(Vector2 start, float animationSpeed)
    {
        origin = start;
        speed = Mathf.Max(0.01f, animationSpeed);
        phase = UnityEngine.Random.Range(0f, 6.28f);
    }

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        graphic = GetComponent<Graphic>();
    }

    private void Update()
    {
        if (rect == null)
        {
            return;
        }

        float t = Time.unscaledTime * speed + phase;
        rect.anchoredPosition = origin + new Vector2(Mathf.Sin(t) * 18f, Mathf.Cos(t * 0.7f) * 12f);
        if (graphic != null)
        {
            Color color = graphic.color;
            color.a = Mathf.Lerp(0.08f, 0.22f, (Mathf.Sin(t * 0.9f) + 1f) * 0.5f);
            graphic.color = color;
        }
    }
}
