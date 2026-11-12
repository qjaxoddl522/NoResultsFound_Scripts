using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class DesktopDragSelectionRect : MonoBehaviour
{
    [SerializeField] private RectTransform top;
    [SerializeField] private RectTransform bottom;
    [SerializeField] private RectTransform left;
    [SerializeField] private RectTransform right;
    [SerializeField, Min(1f)] private float lineThickness = 1f;
    [SerializeField, Min(0f)] private float minimumDragDistance = 2f;
    [SerializeField] private bool clampToParent = true;

    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
    private RectTransform selectionRect;
    private RectTransform drawingArea;
    private Canvas canvas;
    private Vector2 dragStart;
    private bool isDragging;

    private void Awake()
    {
        CacheReferences();
        ConfigureLines();
        SetLinesVisible(false);
    }

    private void OnDisable()
    {
        isDragging = false;
        SetLinesVisible(false);
    }

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
            BeginDrag(Input.mousePosition);

        if (isDragging && Input.GetMouseButton(0))
            UpdateDrag(Input.mousePosition);

        if (isDragging && Input.GetMouseButtonUp(0))
            EndDrag();
    }

    private void BeginDrag(Vector2 screenPosition)
    {
        if (IsPointerOverBlockingUi(screenPosition))
            return;

        OSProgramIcon.ClearSelection();

        if (!TryGetLocalPoint(screenPosition, out dragStart))
            return;

        isDragging = true;
        SetLinesVisible(false);
        UpdateRect(dragStart);
    }

    private void UpdateDrag(Vector2 screenPosition)
    {
        if (!TryGetLocalPoint(screenPosition, out Vector2 current))
            return;

        UpdateRect(current);
        SetLinesVisible(Vector2.Distance(dragStart, current) >= minimumDragDistance);
    }

    private void EndDrag()
    {
        isDragging = false;
        SetLinesVisible(false);
    }

    private void UpdateRect(Vector2 current)
    {
        Vector2 min = Vector2.Min(dragStart, current);
        Vector2 max = Vector2.Max(dragStart, current);

        // ScreenPointToLocalPointInRectangle의 결과는 drawingArea 피벗 기준 좌표다.
        // 선택 사각형의 앵커도 같은 피벗에 두어야 마우스 위치와 정확히 일치한다.
        Vector2 parentPivot = drawingArea != null ? drawingArea.pivot : new Vector2(0.5f, 0.5f);
        selectionRect.anchorMin = parentPivot;
        selectionRect.anchorMax = parentPivot;
        selectionRect.pivot = new Vector2(0.5f, 0.5f);
        selectionRect.anchoredPosition = (min + max) * 0.5f;
        selectionRect.sizeDelta = max - min;

        float width = selectionRect.sizeDelta.x;
        float height = selectionRect.sizeDelta.y;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;

        SetLine(top, new Vector2(0f, halfHeight), new Vector2(width, lineThickness), 0f);
        SetLine(bottom, new Vector2(0f, -halfHeight), new Vector2(width, lineThickness), 0f);
        SetLine(left, new Vector2(-halfWidth, 0f), new Vector2(height, lineThickness), 90f);
        SetLine(right, new Vector2(halfWidth, 0f), new Vector2(height, lineThickness), 90f);
    }

    private bool TryGetLocalPoint(Vector2 screenPosition, out Vector2 localPoint)
    {
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                drawingArea,
                screenPosition,
                eventCamera,
                out localPoint))
        {
            return false;
        }

        if (clampToParent)
        {
            Rect rect = drawingArea.rect;
            localPoint.x = Mathf.Clamp(localPoint.x, rect.xMin, rect.xMax);
            localPoint.y = Mathf.Clamp(localPoint.y, rect.yMin, rect.yMax);
        }

        return true;
    }

    private bool IsPointerOverBlockingUi(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData pointer = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        raycastResults.Clear();
        EventSystem.current.RaycastAll(pointer, raycastResults);

        for (int i = 0; i < raycastResults.Count; i++)
        {
            GameObject target = raycastResults[i].gameObject;
            if (target == null || target.transform.IsChildOf(transform))
                continue;

            if (target.GetComponentInParent<Selectable>() != null
                || target.GetComponentInParent<OSProgramWindow>() != null
                || target.GetComponentInParent<OSProgramIcon>() != null
                || target.GetComponentInParent<TodoStickyNoteView>() != null
                || target.GetComponentInParent<TodoStickyNoteDragHandle>() != null)
            {
                return true;
            }
        }

        return false;
    }

    private void CacheReferences()
    {
        selectionRect = transform as RectTransform;
        drawingArea = selectionRect != null ? selectionRect.parent as RectTransform : null;
        canvas = GetComponentInParent<Canvas>();

        if (top == null)
            top = FindChild("Top");
        if (bottom == null)
            bottom = FindChild("Bottom");
        if (left == null)
            left = FindChild("Left");
        if (right == null)
            right = FindChild("Right");
    }

    private void ConfigureLines()
    {
        ConfigureLine(top);
        ConfigureLine(bottom);
        ConfigureLine(left);
        ConfigureLine(right);
    }

    private static void ConfigureLine(RectTransform line)
    {
        if (line == null)
            return;

        line.anchorMin = new Vector2(0.5f, 0.5f);
        line.anchorMax = new Vector2(0.5f, 0.5f);
        line.pivot = new Vector2(0.5f, 0.5f);

        Graphic graphic = line.GetComponent<Graphic>();
        if (graphic != null)
            graphic.raycastTarget = false;
    }

    private static void SetLine(
        RectTransform line,
        Vector2 anchoredPosition,
        Vector2 size,
        float rotation)
    {
        if (line == null)
            return;

        line.anchoredPosition = anchoredPosition;
        line.sizeDelta = size;
        line.localRotation = Quaternion.Euler(0f, 0f, rotation);
    }

    private void SetLinesVisible(bool visible)
    {
        SetVisible(top, visible);
        SetVisible(bottom, visible);
        SetVisible(left, visible);
        SetVisible(right, visible);
    }

    private static void SetVisible(RectTransform line, bool visible)
    {
        if (line != null)
            line.gameObject.SetActive(visible);
    }

    private RectTransform FindChild(string childName)
    {
        Transform child = transform.Find(childName);
        return child as RectTransform;
    }
}
