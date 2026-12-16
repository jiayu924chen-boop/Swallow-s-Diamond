using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CarpetGridCellView : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private CarpetGridGame game;
    private int row;
    private int col;

    public void Init(CarpetGridGame owner, int cellRow, int cellCol)
    {
        game = owner;
        row = cellRow;
        col = cellCol;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        game.OnCellPointerDown(row, col, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        CarpetGridCellView target = hit != null ? hit.GetComponentInParent<CarpetGridCellView>() : null;
        if (target != null && target.game == game)
            game.OnCellDrag(target.row, target.col, eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // Unity can deliver the final pointer position only on release.
        OnDrag(eventData);
        game.OnCellPointerUp(eventData);
    }
}
