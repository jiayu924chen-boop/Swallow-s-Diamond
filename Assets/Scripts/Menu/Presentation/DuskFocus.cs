using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class DuskFocus : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    Image fill;
    Text caption;
    Action<DuskFocus> focus;
    Button row;

    internal void Bind(Image bg,Text title,Action<DuskFocus> select)
    {
        fill=bg;
        caption=title;
        focus=select;
        row=GetComponent<Button>();
        fill.canvasRenderer.SetAlpha(0);
    }

    internal void Show(bool selected,bool immediate=false)
    {
        if(immediate)fill.canvasRenderer.SetAlpha(1);
        else fill.CrossFadeAlpha(selected?1:0,.17f,true);
        caption.color=selected?new Color32(255,228,156,255):new Color32(244,231,218,255);
    }

    public void OnPointerEnter(PointerEventData e) { if(row.IsInteractable())focus(this); }
    public void OnSelect(BaseEventData e) { if(row.IsInteractable())focus(this); }
}
