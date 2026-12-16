using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Diamond prefab binding, direction markers, and existing Animator integration.
public sealed partial class CarpetGridGame
{
    private GameObject AddDiamondPrefabVisual(RectTransform parent, Carpet carpet, float size, bool forceMainColor = false, DiamondAnimationTrigger animationTrigger = DiamondAnimationTrigger.None)
    {
        Vector2Int direction = GetCarpetDirection(carpet);
        bool showDirection = !forceMainColor;
        bool useSilver = showDirection && UsesSilverDirection(carpet);
        bool showSmallDiamond = !string.IsNullOrEmpty(carpet.passColor);
        bool showOutline = !string.IsNullOrEmpty(carpet.groupId);
        string outerColor = showSmallDiamond ? carpet.passColor : carpet.color;
        return AddDiamondPrefabVisual(
            parent,
            outerColor,
            carpet.color,
            size,
            forceMainColor || carpet.length <= 0 ? "" : carpet.length.ToString(),
            showDirection,
            useSilver,
            direction.x,
            direction.y,
            showSmallDiamond,
            showOutline,
            animationTrigger);
    }

    private GameObject AddDiamondPrefabVisual(RectTransform parent, string outerColorHex, string mainColorHex, float size, string textValue, bool showDirection, bool useSilver, int directionRow, int directionCol, bool showSmallDiamond, bool showOutline, DiamondAnimationTrigger animationTrigger = DiamondAnimationTrigger.None)
    {
        GameObject prefab = GetDiamondPrefab();
        if (prefab == null)
        {
            Image fallbackImage = parent.gameObject.AddComponent<Image>();
            fallbackImage.color = Hex(outerColorHex);
            fallbackImage.raycastTarget = false;
            ApplySprite(fallbackImage, carpetSprite);
            AddDiamondHighlight(parent, size);
            return parent.gameObject;
        }

        GameObject visual = Instantiate(prefab, parent, false);
        visual.name = string.IsNullOrEmpty(textValue) && !showDirection ? "DiamondPrefab StaticVisual" : "DiamondPrefab Visual";
        RectTransform visualRect = visual.transform as RectTransform;
        if (visualRect != null)
        {
            Center(visualRect);
            float baseSize = Mathf.Max(Mathf.Abs(visualRect.sizeDelta.x), Mathf.Abs(visualRect.sizeDelta.y));
            if (baseSize <= 0.01f)
            {
                baseSize = 64f;
            }
            visualRect.localScale = Vector3.one * (size / baseSize);
        }

        foreach (Graphic graphic in visual.GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
        }

        Color outerColor = Hex(outerColorHex);
        Color mainColor = Hex(mainColorHex);
        SetDiamondImageColor(visual.transform, "10_DiamondNormal", outerColor);
        SetDiamondImageColor(visual.transform, "20_DiamondSmall", mainColor);
        SetDiamondLayerVisible(visual.transform, "20_DiamondSmall", showSmallDiamond);
        SetDiamondLayerVisible(visual.transform, "21_DiamondSmallHighlight", showSmallDiamond);
        SetDiamondLayerVisible(visual.transform, "40_Outline", showOutline);
        UpdateDiamondText(visual.transform, textValue);
        UpdateDiamondDirectionDecorations(visual.transform, showDirection, useSilver, directionRow, directionCol);
        TriggerDiamondAnimation(visual, animationTrigger);
        return visual;
    }

    private void PlayActivePathDiamondAnimation(GameObject visual, CellData cell)
    {
        if (visual == null || cell == null || cell.owner < 0)
        {
            return;
        }

        var key = (cell.row, cell.col, cell.owner);
        if (!pendingPathAnimations.TryGetValue(key, out float startedAt))
        {
            return;
        }

        float elapsed = Time.unscaledTime - startedAt;
        if (elapsed >= DownAnimationDuration)
        {
            pendingPathAnimations.Remove(key);
            return;
        }

        Animator animator = visual.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            return;
        }

        animator.Play("down", 0, Mathf.Clamp01(elapsed / DownAnimationDuration));
        animator.Update(0f);
    }

    private static void TriggerDiamondAnimation(GameObject visual, DiamondAnimationTrigger trigger)
    {
        if (visual == null || trigger == DiamondAnimationTrigger.None)
        {
            return;
        }

        Animator animator = visual.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            return;
        }

        animator.ResetTrigger("down");
        animator.ResetTrigger("target");
        animator.SetTrigger(trigger == DiamondAnimationTrigger.Target ? "target" : "down");
    }

    private GameObject GetDiamondPrefab()
    {
        if (diamondPrefab == null)
        {
            diamondPrefab = Resources.Load<GameObject>(DiamondPrefabResourcePath);
        }

        return diamondPrefab;
    }

    private void SetDiamondImageColor(Transform root, string childName, Color color)
    {
        Transform child = FindChildRecursive(root, childName);
        if (child == null)
        {
            return;
        }

        Image image = child.GetComponent<Image>();
        if (image != null)
        {
            image.color = color;
        }
    }

    private void SetDiamondLayerVisible(Transform root, string childName, bool visible)
    {
        Transform child = FindChildRecursive(root, childName);
        if (child != null)
        {
            child.gameObject.SetActive(visible);
        }
    }

    private void UpdateDiamondText(Transform root, string textValue)
    {
        Text text = root.GetComponentInChildren<Text>(true);
        if (text == null)
        {
            return;
        }

        bool visible = !string.IsNullOrEmpty(textValue);
        text.gameObject.SetActive(visible);
        text.raycastTarget = false;
        text.text = visible ? textValue : "";
    }

    private void UpdateDiamondDirectionDecorations(Transform root, bool showDirection, bool useSilver, int directionRow, int directionCol)
    {
        Transform gold = FindChildRecursive(root, "30_DirectionGold");
        Transform silver = FindChildRecursive(root, "31_DirectionSilver");

        SetDirectionDecoration(gold, showDirection && !useSilver, directionRow, directionCol);
        SetDirectionDecoration(silver, showDirection && useSilver, directionRow, directionCol);
    }

    private void SetDirectionDecoration(Transform decoration, bool visible, int directionRow, int directionCol)
    {
        if (decoration == null)
        {
            return;
        }

        decoration.gameObject.SetActive(visible);
        if (!visible)
        {
            return;
        }

        decoration.localRotation = Quaternion.Euler(0f, 0f, DirectionAngle(directionRow, directionCol));
    }

    private bool UsesSilverDirection(Carpet carpet)
    {
        if (carpet == null || string.IsNullOrEmpty(carpet.color))
        {
            return false;
        }

        foreach (Carpet other in state.carpets)
            if (other.alive && other.color == carpet.color && other.id < carpet.id) return true;
        return false;
    }

    private Vector2Int GetCarpetDirection(Carpet carpet)
    {
        if (carpet == null)
        {
            return new Vector2Int(0, 1);
        }

        if (carpet.hasMoveDirection && (carpet.lastDirectionRow != 0 || carpet.lastDirectionCol != 0))
        {
            return new Vector2Int(carpet.lastDirectionRow, carpet.lastDirectionCol);
        }

        int rowDelta = carpet.targetRow - carpet.row;
        int colDelta = carpet.targetCol - carpet.col;
        if (colDelta != 0)
        {
            return new Vector2Int(0, Math.Sign(colDelta));
        }
        if (rowDelta != 0)
        {
            return new Vector2Int(Math.Sign(rowDelta), 0);
        }

        return new Vector2Int(0, 1);
    }

    private static float DirectionAngle(int rowDelta, int colDelta)
    {
        if (colDelta > 0) return 180f;
        if (rowDelta < 0) return 270f;
        if (colDelta < 0) return 0f;
        return 90f;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
        {
            return null;
        }
        if (root.name == childName)
        {
            return root;
        }

        foreach (Transform child in root)
        {
            Transform match = FindChildRecursive(child, childName);
            if (match != null)
            {
                return match;
            }
        }

        return null;
    }
}
