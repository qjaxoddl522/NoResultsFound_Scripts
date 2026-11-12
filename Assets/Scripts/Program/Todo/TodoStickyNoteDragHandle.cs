using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class TodoStickyNoteDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IPointerDownHandler
{
    [SerializeField] private RectTransform targetRect;
    [SerializeField] private bool keepInsideParent = false;

    private RectTransform parentRect;
    private OSProgramWindow programWindow;
    private Vector2 pointerOffset;

    public void OnPointerDown(PointerEventData eventData)
    {
        ResolveTarget();

        if (programWindow != null)
            programWindow.BringToFront();
        else if (targetRect != null)
            targetRect.SetAsLastSibling();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        ResolveTarget();

        if (targetRect == null || parentRect == null)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPointerPosition);

        pointerOffset = targetRect.anchoredPosition - localPointerPosition;
        if (programWindow != null)
            programWindow.BringToFront();
        else
            targetRect.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (targetRect == null || parentRect == null)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPointerPosition);

        Vector2 nextPosition = localPointerPosition + pointerOffset;

        if (keepInsideParent)
            nextPosition = ClampToParent(nextPosition);

        targetRect.anchoredPosition = nextPosition;
    }

    private void ResolveTarget()
    {
        if (targetRect == null)
        {
            TodoStickyNoteView stickyNote = GetComponentInParent<TodoStickyNoteView>();
            if (stickyNote != null)
                targetRect = stickyNote.GetComponent<RectTransform>();
        }

        if (targetRect == null)
            targetRect = transform as RectTransform;

        if (programWindow == null)
            programWindow = GetComponentInParent<OSProgramWindow>();

        parentRect = targetRect != null ? targetRect.parent as RectTransform : null;
    }

    private Vector2 ClampToParent(Vector2 anchoredPosition)
    {
        if (targetRect == null || parentRect == null)
            return anchoredPosition;

        Rect parent = parentRect.rect;
        Rect target = targetRect.rect;
        Vector2 pivot = targetRect.pivot;

        float minX = parent.xMin + target.width * pivot.x;
        float maxX = parent.xMax - target.width * (1f - pivot.x);
        float minY = parent.yMin + target.height * pivot.y;
        float maxY = parent.yMax - target.height * (1f - pivot.y);

        if (minX > maxX)
            anchoredPosition.x = parent.center.x;
        else
            anchoredPosition.x = Mathf.Clamp(anchoredPosition.x, minX, maxX);

        if (minY > maxY)
            anchoredPosition.y = parent.center.y;
        else
            anchoredPosition.y = Mathf.Clamp(anchoredPosition.y, minY, maxY);

        return anchoredPosition;
    }
}
