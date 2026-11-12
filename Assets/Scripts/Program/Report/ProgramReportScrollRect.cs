using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ProgramReportScrollRect : ScrollRect
{
    public bool InputLocked { get; private set; }

    public void SetInputLocked(bool locked)
    {
        InputLocked = locked;
        if (locked)
        {
            // Keep scrollbar layout and position updates running during typing,
            // while ending any drag that started before the playback lock.
            base.OnEndDrag(new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left
            });
            StopMovement();
        }

        if (verticalScrollbar != null)
            verticalScrollbar.interactable = !locked;
    }

    public override void OnInitializePotentialDrag(PointerEventData eventData)
    {
        if (!InputLocked)
            base.OnInitializePotentialDrag(eventData);
    }

    public override void OnBeginDrag(PointerEventData eventData)
    {
        if (!InputLocked)
            base.OnBeginDrag(eventData);
    }

    public override void OnDrag(PointerEventData eventData)
    {
        if (!InputLocked)
            base.OnDrag(eventData);
    }

    public override void OnScroll(PointerEventData eventData)
    {
        if (!InputLocked)
            base.OnScroll(eventData);
    }
}
