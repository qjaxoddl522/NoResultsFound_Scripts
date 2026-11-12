using UnityEngine;
using UnityEngine.EventSystems;

[System.Flags]
public enum OSProgramResizeEdges
{
    Left = 1,
    Right = 2,
    Top = 4,
    Bottom = 8
}

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class OSProgramResizeHandle : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private OSProgramWindow window;
    [SerializeField] private OSProgramResizeEdges resizeEdges = OSProgramResizeEdges.Right | OSProgramResizeEdges.Bottom;

    private RectTransform parentRectTransform;
    private Vector2 startPointerLocalPosition;
    private Vector2 startSizeDelta;
    private Vector2 startAnchoredPosition;
    private bool isDragging;

    public Vector2 StartPointerLocalPosition => startPointerLocalPosition;
    public Vector2 StartSizeDelta => startSizeDelta;
    public Vector2 StartAnchoredPosition => startAnchoredPosition;
    public OSProgramResizeEdges ResizeEdges => resizeEdges;
    public bool CanShowResizeCursor => CanResize();

    private void Awake()
    {
        CacheReferences();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CacheReferences();
    }
#endif

    public void OnPointerDown(PointerEventData eventData)
    {
        CacheReferences();

        if (!IsPointerPressOnThisHandle(eventData))
            return;

        if (window != null)
            window.BringToFront();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        CacheReferences();
        isDragging = false;

        if (!IsPointerPressOnThisHandle(eventData) || !CanResize())
            return;

        if (window != null)
            window.BringToFront();

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPointerPosition))
        {
            return;
        }

        startPointerLocalPosition = localPointerPosition;
        startSizeDelta = window.RectTransform.sizeDelta;
        startAnchoredPosition = window.RectTransform.anchoredPosition;
        isDragging = true;
        OSCursorController.BeginDragCursor(OSCursorController.GetResizeCursorType(resizeEdges));
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || !CanResize())
            return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPointerPosition))
        {
            return;
        }

        Vector2 localPointerDelta = localPointerPosition - startPointerLocalPosition;
        window.ResizeFromEdges(startAnchoredPosition, startSizeDelta, localPointerDelta, resizeEdges);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (isDragging)
            OSCursorController.EndDragCursor();

        isDragging = false;
    }

    private void OnDisable()
    {
        if (!isDragging)
            return;

        OSCursorController.EndDragCursor();
        isDragging = false;
    }

    private bool CanResize()
    {
        return window != null
            && parentRectTransform != null
            && window.AllowResize
            && !window.IsMinimized
            && !window.IsMaximized;
    }

    private bool IsPointerPressOnThisHandle(PointerEventData eventData)
    {
        if (eventData == null)
            return false;

        GameObject pressedTarget = eventData.pointerPressRaycast.gameObject;
        if (pressedTarget == null)
            return false;

        return pressedTarget.GetComponentInParent<OSProgramResizeHandle>() == this;
    }

    private void CacheReferences()
    {
        if (window == null)
            window = GetComponentInParent<OSProgramWindow>();

        if (window != null)
            parentRectTransform = window.RectTransform.parent as RectTransform;
    }
}
