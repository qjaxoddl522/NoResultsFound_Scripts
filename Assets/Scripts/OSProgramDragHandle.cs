using UnityEngine;
using UnityEngine.EventSystems;

public class OSProgramDragHandle : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private OSProgramWindow window;
    [SerializeField] private RectTransform dragTarget;
    [SerializeField] private RectTransform visibleHandle;
    [SerializeField] private float minimumVisibleWidth = 96f;
    [SerializeField] private float minimumVisibleHeight = 24f;
    [SerializeField] private float edgePadding = 8f;

    private RectTransform parentRectTransform;
    private Vector2 pointerOffset;
    private readonly Vector3[] visibleHandleWorldCorners = new Vector3[4];
    private OSPointerClickRules.DoubleClickState doubleClickState;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnDisable()
    {
        ResetDoubleClickState();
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

        if (window != null)
            window.BringToFront();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!OSPointerClickRules.IsPrimaryClick(eventData))
            return;

        bool isDoubleClick = OSPointerClickRules.RegisterDoubleClick(
            eventData.position,
            ref doubleClickState);
        if (!isDoubleClick)
            return;

        CacheReferences();

        if (window == null || window.IsMinimized)
            return;

        if (window.IsMaximized)
        {
            window.RestoreMaximized();
            return;
        }

        window.Maximize();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        CacheReferences();

        if (window != null)
            window.BringToFront();

        if (!CanDragWindow())
            return;

        // Only a drag that can actually move the window cancels the click sequence.
        ResetDoubleClickState();

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPointerPosition))
        {
            pointerOffset = dragTarget.anchoredPosition - localPointerPosition;
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanDragWindow())
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPointerPosition))
        {
            dragTarget.anchoredPosition = localPointerPosition + pointerOffset;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!CanDragWindow())
            return;

        SnapBackIfNeeded();
    }

    private void ResetDoubleClickState()
    {
        OSPointerClickRules.ResetDoubleClick(ref doubleClickState);
    }

    public void SnapBackIfNeeded()
    {
        CacheReferences();

        if (dragTarget == null || parentRectTransform == null || visibleHandle == null)
            return;

        Vector2 targetPosition = CalculateSnapBackPosition(dragTarget.anchoredPosition);
        if ((targetPosition - dragTarget.anchoredPosition).sqrMagnitude <= 0.01f)
            return;

        dragTarget.anchoredPosition = targetPosition;
    }

    private void CacheReferences()
    {
        if (window == null)
            window = GetComponentInParent<OSProgramWindow>();

        if (dragTarget == null && window != null)
            dragTarget = window.RectTransform;

        if (visibleHandle == null)
            visibleHandle = GetComponent<RectTransform>();

        if (dragTarget != null)
            parentRectTransform = dragTarget.parent as RectTransform;
    }

    private bool CanDragWindow()
    {
        return window != null
            && !window.IsMinimized
            && !window.IsMaximized
            && dragTarget != null
            && parentRectTransform != null;
    }

    private Vector2 CalculateSnapBackPosition(Vector2 candidatePosition)
    {
        if (!TryGetVisibleHandleBounds(candidatePosition, out Bounds handleBounds))
            return candidatePosition;

        Rect safeRect = GetSafeParentRect();
        Vector2 correction = Vector2.zero;

        correction.x = CalculateAxisCorrection(
            handleBounds.min.x,
            handleBounds.max.x,
            handleBounds.center.x,
            safeRect.xMin,
            safeRect.xMax,
            minimumVisibleWidth);

        correction.y = CalculateAxisCorrection(
            handleBounds.min.y,
            handleBounds.max.y,
            handleBounds.center.y,
            safeRect.yMin,
            safeRect.yMax,
            minimumVisibleHeight);

        return candidatePosition + correction;
    }

    private bool TryGetVisibleHandleBounds(Vector2 candidatePosition, out Bounds handleBounds)
    {
        handleBounds = default;

        if (dragTarget == null || parentRectTransform == null || visibleHandle == null)
            return false;

        Vector2 originalPosition = dragTarget.anchoredPosition;
        bool movedForCalculation = (originalPosition - candidatePosition).sqrMagnitude > 0.001f;

        if (movedForCalculation)
            dragTarget.anchoredPosition = candidatePosition;

        visibleHandle.GetWorldCorners(visibleHandleWorldCorners);

        Vector3 firstCorner = parentRectTransform.InverseTransformPoint(visibleHandleWorldCorners[0]);
        handleBounds = new Bounds(firstCorner, Vector3.zero);

        for (int i = 1; i < visibleHandleWorldCorners.Length; i++)
            handleBounds.Encapsulate(parentRectTransform.InverseTransformPoint(visibleHandleWorldCorners[i]));

        if (movedForCalculation)
            dragTarget.anchoredPosition = originalPosition;

        return handleBounds.size.x > 0f && handleBounds.size.y > 0f;
    }

    private Rect GetSafeParentRect()
    {
        Rect rect = parentRectTransform.rect;
        float horizontalPadding = Mathf.Min(Mathf.Max(0f, edgePadding), rect.width * 0.5f);
        float verticalPadding = Mathf.Min(Mathf.Max(0f, edgePadding), rect.height * 0.5f);

        rect.xMin += horizontalPadding;
        rect.xMax -= horizontalPadding;
        rect.yMin += verticalPadding;
        rect.yMax -= verticalPadding;

        return rect;
    }

    private static float CalculateAxisCorrection(
        float handleMin,
        float handleMax,
        float handleCenter,
        float safeMin,
        float safeMax,
        float minimumVisibleSize)
    {
        float handleSize = handleMax - handleMin;
        float safeSize = safeMax - safeMin;
        float requiredVisibleSize = Mathf.Min(Mathf.Min(Mathf.Max(0f, minimumVisibleSize), handleSize), safeSize);

        if (requiredVisibleSize <= 0f)
            return 0f;

        float visibleSize = Mathf.Max(0f, Mathf.Min(handleMax, safeMax) - Mathf.Max(handleMin, safeMin));
        if (visibleSize >= requiredVisibleSize)
            return 0f;

        float safeCenter = (safeMin + safeMax) * 0.5f;

        if (handleCenter < safeCenter)
            return safeMin + requiredVisibleSize - handleMax;

        return safeMax - requiredVisibleSize - handleMin;
    }
}
