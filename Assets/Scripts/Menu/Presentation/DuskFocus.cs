using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class DuskFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler
{
    Image fill;
    Text caption;
    Action<DuskFocus> focus;
    Button row;
    Sprite activeFace;
    int? pressedPointer;

    // Modal controls have no persistent menu selection.
    internal void BindButton(Button button,Sprite active)
    {
        row=button;
        activeFace=active;
        row.transition=Selectable.Transition.None;
    }

    internal void UsePointerOnly() => focus=null;

    void Highlight(bool on)
    {
        if(fill) Show(on,true);
        else row.image.overrideSprite=on?activeFace:null;
    }

    internal void Bind(Image bg,Text title,Action<DuskFocus> select)
    {
        fill=bg;
        caption=title;
        caption.color=Color.white;
        focus=select;
        row=GetComponent<Button>();
        Show(false,true);
    }

    internal void Show(bool selected,bool immediate=false)
    {
        if(immediate)fill.canvasRenderer.SetAlpha(selected?1:0);
        else fill.CrossFadeAlpha(selected?1:0,.17f,true);
        Color tint=selected?new Color32(255,228,156,255):new Color32(244,231,218,255);
        if(immediate)caption.canvasRenderer.SetColor(tint);
        else caption.CrossFadeColor(tint,.17f,true,false);
    }

    // StandaloneInputModule uses negative mouse IDs and nonnegative touch IDs.
    static bool Hover(PointerEventData e) => !Application.isMobilePlatform && e.pointerId<0;

    public void OnPointerEnter(PointerEventData e)
    {
        if(!row.IsInteractable())return;
        if(focus!=null)focus(this);
        else if(Hover(e) || pressedPointer==e.pointerId)Highlight(true);
    }

    public void OnPointerExit(PointerEventData e)
    {
        if(focus==null && (Hover(e) || pressedPointer==e.pointerId))Highlight(false);
    }

    public void OnPointerDown(PointerEventData e)
    {
        if(focus!=null || Hover(e) || e.button!=PointerEventData.InputButton.Left || !row.IsInteractable())return;
        pressedPointer=e.pointerId;
        Highlight(true);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if(pressedPointer!=e.pointerId)return;
        pressedPointer=null;
        Highlight(false);
    }

    void OnDisable()
    {
        pressedPointer=null;
        if(focus==null && row && row.image)Highlight(false);
    }

    public void OnSelect(BaseEventData e) { if(row.IsInteractable())focus?.Invoke(this); }
}
