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
        state.activeId = 0;
        state.pointerDown = false;
        state.dragging = false;
        blockedStep = null;
    }
}
