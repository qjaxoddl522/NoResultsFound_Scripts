using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BrowserScrollRect : ScrollRect
{
    [SerializeField] private bool allowContentDrag = false;

    public bool AllowContentDrag
    {
        get => allowContentDrag;
        set => allowContentDrag = value;
    }

    public override void OnInitializePotentialDrag(PointerEventData eventData)
    {
        if (allowContentDrag)
            base.OnInitializePotentialDrag(eventData);
    }

    public override void OnBeginDrag(PointerEventData eventData)
    {
        if (allowContentDrag)
            base.OnBeginDrag(eventData);
    }

    public override void OnDrag(PointerEventData eventData)
    {
        if (allowContentDrag)
            base.OnDrag(eventData);
    }

    public override void OnEndDrag(PointerEventData eventData)
    {
        if (allowContentDrag)
            base.OnEndDrag(eventData);
    }
}
