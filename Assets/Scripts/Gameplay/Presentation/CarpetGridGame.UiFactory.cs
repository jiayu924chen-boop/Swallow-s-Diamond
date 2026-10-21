using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Shared UI building helpers used by legacy authoring and dynamic board content.
public sealed partial class CarpetGridGame
{
    private RectTransform CreateBoardScroll(RectTransform parent)
    {
        RectTransform scroll = AddRect("BoardScroll", parent);
        Image bg = scroll.gameObject.AddComponent<Image>();
        bg.color = Color.clear;
        bg.sprite = null;
        bg.raycastTarget = false;
        scroll.gameObject.AddComponent<RectMask2D>();
        ScrollRect scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        RectTransform viewport = AddRect("Viewport", scroll);
        Stretch(viewport);
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(1f, 1f, 1f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();

        boardContent = AddRect("BoardContent", viewport);
        boardContent.anchorMin = new Vector2(0.5f, 0.5f);
        boardContent.anchorMax = new Vector2(0.5f, 0.5f);
        boardContent.pivot = new Vector2(0.5f, 0.5f);
        boardContent.anchoredPosition = Vector2.zero;

        scrollRect.viewport = viewport;
        scrollRect.content = boardContent;
        return scroll;
    }

    private RectTransform CreatePanel(RectTransform parent, string name, float width, float height)
    {
        RectTransform panel = AddRect(name, parent);
        Image image = panel.gameObject.AddComponent<Image>();
        image.color = Hex("#fbf8f2");
        LayoutElement layout = panel.gameObject.AddComponent<LayoutElement>();
        if (width > 0) layout.preferredWidth = width;
        if (height > 0) layout.preferredHeight = height;
        return panel;
    }

    private RectTransform CreateScroll(RectTransform parent, string name, out RectTransform content, bool useVerticalContent = true)
    {
        RectTransform scroll = AddRect(name, parent);
        EnsureLayoutElement(scroll.gameObject);
        Image bg = scroll.gameObject.AddComponent<Image>();
        bg.color = Hex("#f3eee6");
        ScrollRect scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        RectTransform viewport = AddRect("Viewport", scroll);
        Stretch(viewport);
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = Hex("#f3eee6");
        Mask mask = viewport.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        content = AddRect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        if (useVerticalContent)
        {
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.spacing = 8;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        scrollRect.viewport = viewport;
        scrollRect.content = content;
        return scroll;
    }

    private static LayoutElement EnsureLayoutElement(GameObject target)
    {
        LayoutElement layout = target.GetComponent<LayoutElement>();
        return layout != null ? layout : target.AddComponent<LayoutElement>();
    }

    private InputField AddLabeledInput(RectTransform parent, string label, string value)
    {
        RectTransform box = AddRect("Field " + label, parent);
        VerticalLayoutGroup layout = box.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 3;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        AddLabel(box, label, 13, FontStyle.Bold, Hex("#5d5750"), 18);
        return AddInput(box, value);
    }

    private void AddCarpetInput(RectTransform parent, string label, int value, Action<int> onEndEdit)
    {
        InputField input = AddLabeledInput(parent, label, value.ToString());
        input.onEndEdit.AddListener(text =>
        {
            int parsed;
            if (int.TryParse(text, out parsed))
            {
                onEndEdit(parsed);
            }
            else
            {
                Render();
            }
        });
    }

    private InputField AddInput(RectTransform parent, string value)
    {
        RectTransform rect = AddRect("Input", parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        InputField input = rect.gameObject.AddComponent<InputField>();
        input.contentType = InputField.ContentType.IntegerNumber;
        Text text = AddText(rect, value, 15, FontStyle.Normal, Hex("#2f2b26"));
        text.alignment = TextAnchor.MiddleLeft;
        text.rectTransform.offsetMin = new Vector2(8, 0);
        text.rectTransform.offsetMax = new Vector2(-8, 0);
        Text placeholder = AddText(rect, "", 15, FontStyle.Normal, Hex("#a49d93"));
        input.textComponent = text;
        input.placeholder = placeholder;
        input.text = value;
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
        return input;
    }

    private Button AddButton(RectTransform parent, string label, Color color, Action onClick)
    {
        Button button = AddIconButton(parent, label, color, onClick);
        LayoutElement layout = button.gameObject.GetComponent<LayoutElement>();
        if (layout == null)
        {
            layout = button.gameObject.AddComponent<LayoutElement>();
        }
        layout.preferredHeight = 36;
        return button;
    }

    private Button AddIconOnlyButton(RectTransform parent, string name, Color color, Action onClick, int icon)
    {
        RectTransform rect = AddRect("IconButton " + name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        rect.gameObject.AddComponent<UiPressScale>();

        RectTransform iconRect = AddRect("Icon", rect);
        Center(iconRect);
        iconRect.sizeDelta = icon == 0 ? new Vector2(178, 100) : new Vector2(132, 146);
        Sprite iconSprite = icon == 0 ? backIconSprite : restartIconSprite;
        if (iconSprite != null)
        {
            Image iconImage = iconRect.gameObject.AddComponent<Image>();
            iconImage.color = Color.white;
            iconImage.sprite = iconSprite;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
        }
        else
        {
            IconButtonGraphic graphic = iconRect.gameObject.AddComponent<IconButtonGraphic>();
            graphic.icon = icon;
            graphic.color = Hex("#2b2b2b");
            graphic.raycastTarget = false;
        }

        LayoutElement layout = rect.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 32;
        return button;
    }

    private Button AddIconButton(RectTransform parent, string label, Color color, Action onClick)
    {
        RectTransform rect = AddRect("Button " + label, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        Text text = AddText(rect, label, 14, FontStyle.Bold, Color.white);
        Fill(text.rectTransform, 2);
        LayoutElement layout = rect.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 32;
        return button;
    }

    private void SetButtonColor(Button button, Color color)
    {
        if (button == null)
        {
            return;
        }
        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            image.color = color;
        }
    }

    private Text AddLabel(RectTransform parent, string text, int size, FontStyle style, Color color, float height)
    {
        Text label = AddText(parent, text, size, style, color);
        label.alignment = TextAnchor.MiddleLeft;
        LayoutElement layout = label.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = height;
        return label;
    }

    private Text AddText(RectTransform parent, string value, int size, FontStyle style, Color color)
    {
        RectTransform rect = AddRect("Text", parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = uiFont;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        Stretch(rect);
        return text;
    }

    private void ApplyPixelLevelTitleStyle(Text text)
    {
        if (text == null)
        {
            return;
        }

        text.font = pixelUiFont != null ? pixelUiFont : uiFont;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        Outline outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = Hex("#f8e7b5");
        outline.effectDistance = new Vector2(3f, -3f);

        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = Hex("#7a5530");
        shadow.effectDistance = new Vector2(5f, -5f);
    }

    private void AddColorSquare(RectTransform parent, string color, float size)
    {
        RectTransform square = AddRect("Color", parent);
        square.gameObject.AddComponent<Image>().color = Hex(color);
        LayoutElement layout = square.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = size;
        layout.preferredHeight = size;
    }

    private static RectTransform AddRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Center(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
    }

    private static void Fill(RectTransform rect, float inset = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Font LoadUiFont()
    {
        string[] candidates =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "SimHei",
            "Noto Sans CJK SC",
            "Arial"
        };

        Font font = Font.CreateDynamicFontFromOSFont(candidates, 16);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static Font LoadPixelUiFont()
    {
        string[] candidates =
        {
            "Press Start 2P",
            "Cascadia Mono",
            "Consolas",
            "Courier New",
            "Arial"
        };

        Font font = Font.CreateDynamicFontFromOSFont(candidates, 16);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null)
        {
            return;
        }

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Destroy(child, 1f);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }

    private static Color Hex(string hex)
    {
        if (string.IsNullOrEmpty(hex))
        {
            return Color.clear;
        }
        Color color;
        if (ColorUtility.TryParseHtmlString(hex, out color))
        {
            return color;
        }
        return Color.white;
    }

    private static Color Tint(Color color, float amount)
    {
        return Color.Lerp(color, Color.white, 1f - amount);
    }

    private static Color ReadablePathColor(Color baseColor)
    {
        float luminance = baseColor.r * 0.299f + baseColor.g * 0.587f + baseColor.b * 0.114f;
        return luminance > 0.58f ? Color.black : Color.white;
    }
}
