using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CarpetGridCellView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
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

    public void OnPointerEnter(PointerEventData eventData)
    {
        game.OnCellPointerEnter(row, col, eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        game.OnCellPointerUp();
    }
}
