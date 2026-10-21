using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Board rendering and presentation timing; gameplay rules live in the domain service.
public sealed partial class CarpetGridGame
{
    private void QueueCarpetMotion(int carpetId, int fromRow, int fromCol, int toRow, int toCol, float duration)
    {
        if (fromRow == toRow && fromCol == toCol)
        {
            return;
        }

        pendingMotions[carpetId] = new CarpetMotion
        {
            fromRow = fromRow,
            fromCol = fromCol,
            toRow = toRow,
            toCol = toCol,
            duration = Mathf.Max(0.01f, duration)
        };
    }

    private void QueueDiamondAnimation(int carpetId, DiamondAnimationTrigger trigger)
    {
        if (trigger == DiamondAnimationTrigger.None)
        {
            pendingDiamondAnimations.Remove(carpetId);
            return;
        }

        pendingDiamondAnimations[carpetId] = trigger;
    }

    private static void SetLastMoveDirection(Carpet carpet, int rowDelta, int colDelta)
    {
        if (carpet == null || (rowDelta == 0 && colDelta == 0))
        {
            return;
        }

        carpet.hasMoveDirection = true;
        carpet.lastDirectionRow = Math.Sign(rowDelta);
        carpet.lastDirectionCol = Math.Sign(colDelta);
    }

    private void QueuePathReveal(int row, int col, int owner)
    {
        string key = PathRevealKey(row, col, owner);
        pendingPathReveals.Remove(key);
        activePathDiamondAnimations[key] = Time.unscaledTime;
    }

    private void CancelPathReveal(int row, int col, int owner)
    {
        string key = PathRevealKey(row, col, owner);
        pendingPathReveals.Remove(key);
        activePathDiamondAnimations.Remove(key);
    }

    private void UpdatePathRevealTimers()
    {
        if (pendingPathReveals.Count == 0 && activePathDiamondAnimations.Count == 0)
        {
            return;
        }

        float now = Time.unscaledTime;
        List<string> readyKeys = pendingPathReveals
            .Where(pair => now >= pair.Value)
            .Select(pair => pair.Key)
            .ToList();
        List<string> completedAnimationKeys = activePathDiamondAnimations
            .Where(pair => now - pair.Value >= DownAnimationDuration)
            .Select(pair => pair.Key)
            .ToList();
        if (readyKeys.Count == 0 && completedAnimationKeys.Count == 0)
        {
            return;
        }

        foreach (string key in readyKeys)
        {
            pendingPathReveals.Remove(key);
        }

        foreach (string key in completedAnimationKeys)
        {
            activePathDiamondAnimations.Remove(key);
        }

        if (state.victory)
        {
            return;
        }

        RequestRender();
    }

    private bool IsPathRevealPending(CellData cell)
    {
        if (cell == null || cell.owner < 0)
        {
            return false;
        }

        string key = PathRevealKey(cell.row, cell.col, cell.owner);
        if (!pendingPathReveals.TryGetValue(key, out float revealAt))
        {
            return false;
        }

        if (Time.unscaledTime < revealAt)
        {
            return true;
        }

        pendingPathReveals.Remove(key);
        return false;
    }

    private static string PathRevealKey(int row, int col, int owner)
    {
        return row + "," + col + "#" + owner;
    }

    private static Vector2 CellVisualOffset(int fromRow, int fromCol, int toRow, int toCol, float pitch)
    {
        return new Vector2((fromCol - toCol) * pitch, (toRow - fromRow) * pitch);
    }

    private void RenderBoard()
    {
        ClearChildren(boardContent);
        if (state.cells.Count == 0)
        {
            pendingMotions.Clear();
            pendingDiamondAnimations.Clear();
            pendingPathReveals.Clear();
            activePathDiamondAnimations.Clear();
            boardContent.sizeDelta = new Vector2(300, 200);
            boardContent.anchoredPosition = Vector2.zero;
            AddLabel(boardContent, "请选择数字 JSON 关卡", 22, FontStyle.Bold, Hex("#77716a"), 120);
            return;
        }

        float size = CellSize();
        float cellGap = 3f;
        float pitch = size + cellGap;
        GridLayoutGroup grid = boardContent.GetComponent<GridLayoutGroup>();
        if (grid == null)
        {
            grid = boardContent.gameObject.AddComponent<GridLayoutGroup>();
        }
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = state.cols;
        grid.cellSize = new Vector2(size, size);
        grid.spacing = new Vector2(cellGap, cellGap);
        grid.padding = new RectOffset(8, 8, 8, 8);
        boardContent.sizeDelta = new Vector2(state.cols * pitch + 20, state.rows * pitch + 20);
        boardContent.anchoredPosition = Vector2.zero;

        foreach (CellData cell in state.cells)
        {
            RectTransform cellRect = AddRect("Cell " + (cell.row + 1) + "," + (cell.col + 1), boardContent);
            Image image = cellRect.gameObject.AddComponent<Image>();
            image.color = emptyCellColor;
            ApplySprite(image, GetBoardCellSprite(cell.row, cell.col));
            CarpetGridCellView view = cellRect.gameObject.AddComponent<CarpetGridCellView>();
            view.Init(this, cell.row, cell.col);
            RenderTargetCornerTriangles(cellRect, cell.row, cell.col, size);
            RenderPathDiamond(cellRect, cell, size);

            List<Carpet> cellCarpets = CarpetsAt(cell.row, cell.col);
            for (int i = 0; i < cellCarpets.Count; i++)
            {
                Carpet carpet = cellCarpets[i];
                RectTransform piece = AddRect("Carpet #" + carpet.id, cellRect);
                piece.anchorMin = new Vector2(0.5f, 0.5f);
                piece.anchorMax = new Vector2(0.5f, 0.5f);
                piece.pivot = new Vector2(0.5f, 0.5f);
                float pieceSize = size * DiamondInsetScale;
                piece.sizeDelta = new Vector2(pieceSize, pieceSize);
                Vector2 settledPosition = new Vector2((i - (cellCarpets.Count - 1) * 0.5f) * 7, 0);
                piece.anchoredPosition = settledPosition;
                Image pieceGraphic = piece.gameObject.AddComponent<Image>();
                pieceGraphic.color = new Color(1f, 1f, 1f, 0f);
                pieceGraphic.raycastTarget = false;
                bool isActive = carpet.id == state.activeId;
                Vector2 startPosition = settledPosition;
                CarpetMotion motion;
                if (pendingMotions.TryGetValue(carpet.id, out motion))
                {
                    startPosition += CellVisualOffset(motion.fromRow, motion.fromCol, carpet.row, carpet.col, pitch);
                    pendingMotions.Remove(carpet.id);
                }
                DiamondAnimationTrigger diamondAnimation;
                if (!pendingDiamondAnimations.TryGetValue(carpet.id, out diamondAnimation))
                {
                    diamondAnimation = DiamondAnimationTrigger.None;
                }
                else
                {
                    pendingDiamondAnimations.Remove(carpet.id);
                }
                AddDiamondPrefabVisual(piece, carpet, pieceSize, false, diamondAnimation);
                float moveDuration = motion != null ? motion.duration : MoveAnimationDuration;
                piece.gameObject.AddComponent<CarpetPieceMotion>().Play(startPosition, settledPosition, moveDuration, isActive ? ActiveCarpetScale : 1f, visualConfig != null ? visualConfig.movementEase : null);

                if (state.mode == GameMode.Edit)
                {
                    Text id = AddText(piece, "#" + carpet.id, Mathf.Clamp((int)(size * 0.16f), 9, 12), FontStyle.Bold, Color.white);
                    id.raycastTarget = false;
                    id.rectTransform.anchorMin = new Vector2(0, 1);
                    id.rectTransform.anchorMax = new Vector2(0, 1);
                    id.rectTransform.pivot = new Vector2(0, 1);
                    id.rectTransform.anchoredPosition = new Vector2(3, -2);
                    id.rectTransform.sizeDelta = new Vector2(pieceSize, 14);
                    id.alignment = TextAnchor.UpperLeft;
                }
            }
        }
        pendingMotions.Clear();
        pendingDiamondAnimations.Clear();
    }

    private void RenderTargetCornerTriangles(RectTransform cellRect, int row, int col, float size)
    {
        foreach (Carpet target in state.carpets.Where(c => c.alive && c.targetRow == row && c.targetCol == col).OrderBy(c => c.id))
        {
            RectTransform corners = AddRect("TargetCornerTriangles #" + target.id, cellRect);
            Center(corners);
            corners.sizeDelta = new Vector2(size, size);
            Image image = corners.gameObject.AddComponent<Image>();
            Color targetColor = Hex(target.color);
            targetColor.a = 1f;
            image.color = targetColor;
            image.sprite = GetTargetCornerTrianglesSprite();
            image.raycastTarget = false;
        }
    }

    private Sprite GetTargetCornerTrianglesSprite()
    {
        return targetCornerTrianglesSprite;
    }

    private void RenderPathDiamond(RectTransform cellRect, CellData cell, float size)
    {
        if (cell == null || cell.owner < 0 || string.IsNullOrEmpty(cell.color))
        {
            return;
        }
        if (IsPathRevealPending(cell))
        {
            return;
        }

        RectTransform diamond = AddRect("PathDiamond #" + cell.owner, cellRect);
        Center(diamond);
        float diamondSize = size * DiamondInsetScale;
        diamond.sizeDelta = new Vector2(diamondSize, diamondSize);

        Carpet owner = state.carpets.FirstOrDefault(c => c.id == cell.owner);
        Vector2Int direction = owner != null ? GetCarpetDirection(owner) : new Vector2Int(0, 1);
        Vector2Int pathDirection;
        if (owner != null && TryGetPathDirection(owner, cell.row, cell.col, out pathDirection))
        {
            direction = pathDirection;
        }

        GameObject visual = AddDiamondPrefabVisual(diamond, cell.color, cell.color, diamondSize, "", owner != null, owner != null && UsesSilverDirection(owner), direction.x, direction.y, false, false);
        PlayActivePathDiamondAnimation(visual, cell);
    }

    private void AddDiamondHighlight(RectTransform parent, float size)
    {
        RectTransform highlight = AddRect("DiamondHighlight", parent);
        Center(highlight);
        highlight.sizeDelta = new Vector2(size, size);
        Image image = highlight.gameObject.AddComponent<Image>();
        image.sprite = GetDiamondHighlightSprite();
        image.color = Color.white;
        image.raycastTarget = false;
    }

    private Sprite GetDiamondHighlightSprite()
    {
        return diamondHighlightSprite;
    }

    private float CellSize()
    {
        if (Application.isPlaying && playBoardFrameSize.x > 0f && playBoardFrameSize.y > 0f && state.cols > 0 && state.rows > 0)
        {
            float cellGap = 3f;
            float horizontal = (playBoardFrameSize.x - 20f - Mathf.Max(0, state.cols - 1) * cellGap) / state.cols;
            float vertical = (playBoardFrameSize.y - 20f - Mathf.Max(0, state.rows - 1) * cellGap) / state.rows;
            return Mathf.Clamp(Mathf.Floor(Mathf.Min(horizontal, vertical)), 22f, 160f);
        }

        int longest = Mathf.Max(state.cols, state.rows);
        if (longest <= 12) return 58;
        if (longest <= 24) return 42;
        if (longest <= 48) return 30;
        return 22;
    }
}
