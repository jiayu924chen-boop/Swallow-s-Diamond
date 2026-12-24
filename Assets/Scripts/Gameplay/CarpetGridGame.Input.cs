using System;
using Diamond.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed partial class CarpetGridGame
{
    private const float DragStartThresholdPixels = 10f;
    private int activePointerId;
    private Vector2 pressPosition;
    private Vector2Int? blockedStep;
    private Vector2 spiritOffset;

    // The pressed cell keeps receiving drag events even between raycast targets.
    public bool TryDragSpirit(int originRow, int originCol, PointerEventData data)
    {
        if (!gardenBoard) return false;
        if (!state.pointerDown || data.pointerId != activePointerId || state.victory ||
            CarpetLevelFlow.IsTransitioning) return true;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boardContent, pressPosition,
                data.pressEventCamera, out var start) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(boardContent, data.position,
                data.pressEventCamera, out var current)) return true;

        var grid = boardContent.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        float pitch = grid.cellSize.x + grid.spacing.x;
        if (pitch <= 0f) return true;
        Vector2 delta = current - start;
        if (showingGuide && Journey.Step == 3) delta.x = 0f;
        int row = Mathf.Clamp(originRow - Mathf.RoundToInt(delta.y / pitch), 0, state.rows - 1);
        int col = Mathf.Clamp(originCol + Mathf.RoundToInt(delta.x / pitch), 0, state.cols - 1);
        OnCellDrag(row, col, data);
        if (!state.pointerDown || state.victory) return true;
        var carpet = GetActiveCarpet();
        if (carpet == null) return true;

        // Only preview movement inside the legal cell. Blocked moves cannot cross its edge.
        Vector2 residual = delta + CellVisualOffset(originRow, originCol, carpet.row, carpet.col, pitch);
        float limit = pitch * .5f;
        spiritOffset = new Vector2(Mathf.Clamp(residual.x, -limit, limit), Mathf.Clamp(residual.y, -limit, limit));
        if (pieceVisuals.TryGetValue(carpet.id, out var view) && view.selected &&
            view.row == carpet.row && view.col == carpet.col)
            view.motion.Follow(view.position + spiritOffset);
        return true;
    }

    public void OnCellPointerDown(int row, int col, PointerEventData eventData)
    {
        if (blocked || state.victory || state.pointerDown || CarpetLevelFlow.IsTransitioning ||
            eventData.button != PointerEventData.InputButton.Left) return;

        if(showingGuide && Journey.Step==3 && (row!=state.carpets[0].row || col!=state.carpets[0].col))return;
        Carpet carpet = Rules.CarpetAt(row, col, 0);
        progressPanel?.Collapse();
        if (carpet == null)
        {
            SetToast(JourneyText.T("请按住精灵，沿相邻格拖动。"));
            return;
        }

        AudioManager.PlaySfx(AudioSfx.Pickup);
        selected=carpet;
        activePointerId = eventData.pointerId;
        pressPosition = eventData.position;
        state.activeId = carpet.id;
        state.pointerDown = true;
        SetToast("");
        RequestRender();
    }

    public void OnCellDrag(int row, int col, PointerEventData eventData)
    {
        if (!state.pointerDown || eventData.pointerId != activePointerId || state.victory ||
            CarpetLevelFlow.IsTransitioning || row < 0 || col < 0 || row >= state.rows || col >= state.cols) return;

        if(CanceledTouch()) {CancelGesture();return;}
        if(showingGuide && Journey.Step==3 && col!=state.carpets[0].targetCol)return;
        Carpet carpet = GetActiveCarpet();
        if (carpet == null) return;
        if (row == carpet.row && col == carpet.col)
        {
            blockedStep = null;
            return;
        }
        if (!state.dragging && (eventData.position - pressPosition).sqrMagnitude <
            DragStartThresholdPixels * DragStartThresholdPixels) return;
        state.dragging = true;

        // A pointer sample can cross multiple cells. Every intermediate step must
        // pass the same group, borrowing and undo checks as a slow drag.
        while (!state.victory && (row != carpet.row || col != carpet.col))
        {
            int dr = row - carpet.row;
            int dc = col - carpet.col;
            Vector2Int next = new Vector2Int(carpet.row, carpet.col);
            if (Math.Abs(dc) > Math.Abs(dr)) next.y += Math.Sign(dc);
            else next.x += Math.Sign(dr);

            if (blockedStep == next) break;
            MoveActiveTo(next.x, next.y);
            if (carpet.row != next.x || carpet.col != next.y)
            {
                // Other members may have moved. Holding this direction must not
                // advance them again until the player changes direction.
                blockedStep = next;
                break;
            }
            blockedStep = null;
        }
    }

    public void OnCellPointerUp(PointerEventData eventData)
    {
        if (!state.pointerDown || eventData.pointerId!=activePointerId) return;
        if(CanceledTouch()) {CancelGesture();return;}
        EndPointerGesture();
    }

    private bool CanceledTouch()
    {
        if(activePointerId<0)return false;
        for(int i=0;i<Input.touchCount;i++)
        {
            var touch=Input.GetTouch(i);
            if(touch.fingerId==activePointerId && touch.phase==TouchPhase.Canceled)return true;
        }
        return false;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelGesture();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) CancelGesture();
    }

    private void EndPointerGesture()
    {
        CommitGesture();
        ResetDrag();
        if (!state.victory) RequestRender();
    }

    private void ResetDrag()
    {
        spiritOffset = Vector2.zero;
        state.activeId = 0;
        state.pointerDown = false;
        state.dragging = false;
        blockedStep = null;
    }
}
