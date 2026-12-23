using UnityEngine;
using UnityEngine.UI;

// The seed marks a free nest. Only a completed landing replaces it with the seal.
internal sealed class GardenNest : MonoBehaviour
{
    private Image closed,open,bud,seal;
    private bool initialized, filled;
    private float started,from,progress;
    internal string Key { get; private set; }

    internal static GardenNest Create(RectTransform parent,string key)
    {
        var root=FlowPanel.Rect(parent,"Flower nest",0,0,1,1);
        var nest=root.gameObject.AddComponent<GardenNest>();
        nest.Key=key;
        var color=FlowPanel.GardenTint(key);
        nest.closed=Part(root,"FlowerNest",.05f,.05f,.90f,color);
        nest.open=Part(root,"FlowerBloom",0,0,1,color);
        nest.bud=Part(root,"NestBud",.386f,.386f,.228f,Color.white);
        nest.seal=FlowPanel.Icon(root,FlowPanel.DuskSprite("Seal"),.656f,.656f,.335f,.335f,Color.white);
        nest.SetPose(0);
        nest.enabled=false;
        return nest;
    }

    static Image Part(RectTransform parent,string name,float x,float y,float width,Color tint)
    {
        return FlowPanel.Icon(parent,Resources.Load<Sprite>("Art/Sprites/Gameplay/"+name),
            x,y,width,width,tint);
    }

    internal void Sync(bool complete,float delay)
    {
        if(!initialized)
        {
            initialized=true;
            filled=complete;
            SetPose(complete?1:0);
            return;
        }
        if(filled==complete) return;
        filled=complete;
        from=progress;
        started=Time.unscaledTime+(complete?delay:0);
        enabled=true;
        if(!complete) seal.enabled=false;
    }

    private void Update()
    {
        float t=Mathf.Clamp01((Time.unscaledTime-started)/(filled?.72f:.25f));
        SetPose(Mathf.Lerp(from,filled?1:0,t));
        if(t>=1) enabled=false;
    }

    private void SetPose(float t)
    {
        progress=t;
        float bloom=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.72f));
        closed.rectTransform.localScale=Vector3.one*(1-.12f*Mathf.Sin(bloom*Mathf.PI));
        Fade(closed,1-bloom);
        Fade(bud,1-Mathf.Clamp01(t*4));
        Fade(open,bloom);
        open.rectTransform.localScale=Vector3.one*(.65f+.35f*bloom+.14f*Mathf.Sin(bloom*Mathf.PI));
        float stamp=filled?Mathf.Clamp01((t-.72f)/.28f):0;
        Fade(seal,stamp);
        seal.rectTransform.localScale=Vector3.one*(stamp+.25f*Mathf.Sin(stamp*Mathf.PI));
    }

    private static void Fade(Image image,float alpha)
    {
        image.enabled=alpha>0;
        var color=image.color;
        color.a=alpha;
        image.color=color;
    }
}
