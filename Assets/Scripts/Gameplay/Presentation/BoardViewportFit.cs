using UnityEngine;

// Fit the existing grid to its viewport without rebuilding cells during canvas resizes.
[RequireComponent(typeof(RectTransform))]
public sealed class BoardViewportFit : MonoBehaviour
{
    void OnRectTransformDimensionsChange() => Fit();

    public void Fit()
    {
        var content=(RectTransform)transform;
        var viewport=content.parent as RectTransform;
        if(!viewport || content.rect.width<=0 || content.rect.height<=0)return;
        float scale=Mathf.Min(viewport.rect.width/content.rect.width,viewport.rect.height/content.rect.height);
        if(scale>0 && !Mathf.Approximately(content.localScale.x,scale))
            content.localScale=Vector3.one*scale;
    }
}
