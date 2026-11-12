using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Programbar : MonoBehaviour, IOSProgramMinimizeTargetProvider
{
    [SerializeField] private OSProgramManager programManager;
    [SerializeField] private Transform itemRoot;
    [SerializeField] private ProgrambarItem itemPrefab;
    [SerializeField, Tooltip("아이템 드래그 순서 변경 허용")]
    private bool allowDragReorder = true;
    [SerializeField, Tooltip("드래그 중 아이템 알파")]
    private float draggedItemAlpha = 0.9f;
    [SerializeField, Tooltip("드래그 중 아이템 스케일")]
    private float draggedItemScale = 1.04f;
    [SerializeField, Range(0.1f, 1f), Tooltip("드래그 중 다른 아이템 위로 순서를 바꾸는 중앙 판정 폭 비율")]
    private float dragHoverSwapWidthRatio = 0.7f;
    [SerializeField, Tooltip("드래그로 자리가 바뀔 때 주변 아이템이 이동하는 시간")]
    private float reorderTweenDuration = 0.12f;

    private readonly Dictionary<OSProgramWindow, ProgrambarItem> itemsByWindow = new Dictionary<OSProgramWindow, ProgrambarItem>();
    private OSProgramManager subscribedManager;
    private RectTransform itemRootRect;
    private Canvas rootCanvas;
    private ProgrambarItem draggedItem;
    private RectTransform draggedRect;
    private RectTransform dragPlaceholder;
    private LayoutElement draggedLayoutElement;
    private bool draggedOriginalIgnoreLayout;
    private CanvasGroup draggedCanvasGroup;
    private Vector3 draggedOriginalScale;
    private float draggedOriginalAlpha = 1f;
    private Vector2 dragPointerOffset;
    private float draggedLockedLocalY;
    private float draggedMinLocalX;
    private float draggedMaxLocalX;

    private void OnEnable()
    {
        CacheReferences();
        Subscribe();
        RegisterMinimizeTargetProvider();
        RebuildItems();
    }

    private void OnDisable()
    {
        UnregisterMinimizeTargetProvider();
        Unsubscribe();
        CancelDrag(false);
        ClearItems();
    }

    private void CacheReferences()
    {
        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        if (itemRoot == null)
            itemRoot = transform;

        if (itemRootRect == null && itemRoot != null)
            itemRootRect = itemRoot as RectTransform;

        if (rootCanvas == null)
            rootCanvas = GetComponentInParent<Canvas>();
    }

    private void Subscribe()
    {
        if (programManager == null || subscribedManager == programManager)
            return;

        Unsubscribe();

        subscribedManager = programManager;
        subscribedManager.ProgramOpened += HandleProgramOpened;
        subscribedManager.ProgramFocused += HandleProgramFocused;
        subscribedManager.ProgramClosed += HandleProgramClosed;
    }

    private void Unsubscribe()
    {
        if (subscribedManager == null)
            return;

        subscribedManager.ProgramOpened -= HandleProgramOpened;
        subscribedManager.ProgramFocused -= HandleProgramFocused;
        subscribedManager.ProgramClosed -= HandleProgramClosed;
        subscribedManager = null;
    }

    private void RebuildItems()
    {
        ClearItems();

        if (programManager == null)
            return;

        IReadOnlyList<OSProgramWindow> windows = programManager.OpenedPrograms;
        for (int i = 0; i < windows.Count; i++)
        {
            OSProgramWindow window = windows[i];
            if (window != null && window.IsOpen)
                CreateItem(window);
        }

        HandleProgramFocused(programManager.FocusedWindow);
    }

    private void HandleProgramOpened(OSProgramWindow window)
    {
        CreateItem(window);
        HandleProgramFocused(programManager != null ? programManager.FocusedWindow : null);
    }

    private void HandleProgramFocused(OSProgramWindow focusedWindow)
    {
        foreach (KeyValuePair<OSProgramWindow, ProgrambarItem> pair in itemsByWindow)
        {
            if (pair.Value != null)
                pair.Value.SetFocused(pair.Key == focusedWindow);
        }
    }

    private void HandleProgramClosed(OSProgramWindow window)
    {
        RemoveItem(window);
    }

    private void CreateItem(OSProgramWindow window)
    {
        if (window == null || itemRoot == null || itemPrefab == null || itemsByWindow.ContainsKey(window))
            return;

        ProgrambarItem item = Instantiate(itemPrefab, itemRoot, false);
        item.gameObject.SetActive(true);
        item.Configure(window, window.ProgramDefinition, FocusWindow, this);
        itemsByWindow.Add(window, item);
        item.PlayEnter();
    }

    private void RemoveItem(OSProgramWindow window)
    {
        if (window == null || !itemsByWindow.TryGetValue(window, out ProgrambarItem item))
            return;

        itemsByWindow.Remove(window);

        if (item != null)
        {
            if (item == draggedItem)
                CancelDrag(false);

            Dictionary<ProgrambarItem, Vector3> layoutPositions = CaptureLayoutPositions(item);
            SetIgnoreLayout(item, true);
            AnimateLayoutChange(layoutPositions);
            item.PlayExitThenDestroy();
        }
    }

    private void ClearItems()
    {
        foreach (KeyValuePair<OSProgramWindow, ProgrambarItem> pair in itemsByWindow)
        {
            if (pair.Value != null)
                Destroy(pair.Value.gameObject);
        }

        itemsByWindow.Clear();
    }

    private void FocusWindow(OSProgramWindow window)
    {
        if (programManager == null || window == null)
            return;

        if (programManager.FocusedWindow == window && !window.IsMinimized)
        {
            programManager.Minimize(window);
            return;
        }

        programManager.Activate(window);
    }

    public bool TryGetMinimizeTarget(OSProgramWindow window, out RectTransform target)
    {
        target = null;

        if (window == null || !itemsByWindow.TryGetValue(window, out ProgrambarItem item) || item == null)
            return false;

        target = item.transform as RectTransform;
        return target != null;
    }

    private void RegisterMinimizeTargetProvider()
    {
        if (programManager != null)
            programManager.RegisterMinimizeTargetProvider(this);
    }

    private void UnregisterMinimizeTargetProvider()
    {
        if (programManager != null)
            programManager.UnregisterMinimizeTargetProvider(this);
    }

    public bool BeginItemDrag(ProgrambarItem item, PointerEventData eventData)
    {
        if (!allowDragReorder || item == null || itemRoot == null || itemRootRect == null)
            return false;

        if (!itemsByWindow.ContainsValue(item))
            return false;

        CancelDrag(true);

        draggedItem = item;
        draggedRect = item.transform as RectTransform;

        if (draggedRect == null)
        {
            CancelDrag(false);
            return false;
        }

        draggedOriginalScale = draggedRect.localScale;
        draggedLockedLocalY = draggedRect.localPosition.y;
        draggedCanvasGroup = EnsureCanvasGroup(draggedItem.gameObject);
        draggedOriginalAlpha = draggedCanvasGroup.alpha;
        draggedCanvasGroup.alpha = draggedItemAlpha;
        draggedCanvasGroup.blocksRaycasts = false;

        draggedLayoutElement = draggedItem.GetComponent<LayoutElement>();
        if (draggedLayoutElement == null)
            draggedLayoutElement = draggedItem.gameObject.AddComponent<LayoutElement>();

        draggedOriginalIgnoreLayout = draggedLayoutElement.ignoreLayout;
        draggedLayoutElement.ignoreLayout = true;

        dragPlaceholder = CreatePlaceholder(draggedRect);
        dragPlaceholder.SetSiblingIndex(draggedRect.GetSiblingIndex());
        draggedRect.SetAsLastSibling();
        draggedRect.localScale = draggedOriginalScale * draggedItemScale;
        CalculateDragBounds();

        if (TryGetPointerLocalPosition(eventData, out Vector2 localPointer))
            dragPointerOffset = (Vector2)draggedRect.localPosition - localPointer;
        else
            dragPointerOffset = Vector2.zero;

        DragItem(item, eventData);
        return true;
    }

    public void DragItem(ProgrambarItem item, PointerEventData eventData)
    {
        if (item == null || item != draggedItem || draggedRect == null)
            return;

        if (!TryGetPointerLocalPosition(eventData, out Vector2 localPointer))
            return;

        float targetLocalX = Mathf.Clamp(localPointer.x + dragPointerOffset.x, draggedMinLocalX, draggedMaxLocalX);
        draggedRect.localPosition = new Vector3(targetLocalX, draggedLockedLocalY, draggedRect.localPosition.z);
        UpdatePlaceholderIndex(localPointer.x);
    }

    public void EndItemDrag(ProgrambarItem item, PointerEventData eventData)
    {
        if (item == null || item != draggedItem)
            return;

        int targetIndex = dragPlaceholder != null ? dragPlaceholder.GetSiblingIndex() : draggedRect.GetSiblingIndex();

        if (draggedRect != null)
            draggedRect.SetSiblingIndex(targetIndex);

        CancelDrag(true);
        RebuildItemRootLayout();
    }

    private RectTransform CreatePlaceholder(RectTransform source)
    {
        GameObject placeholder = new GameObject("ProgrambarItemPlaceholder", typeof(RectTransform), typeof(LayoutElement));
        placeholder.transform.SetParent(itemRoot, false);

        RectTransform placeholderRect = placeholder.GetComponent<RectTransform>();
        placeholderRect.sizeDelta = source.rect.size;

        LayoutElement layoutElement = placeholder.GetComponent<LayoutElement>();
        layoutElement.minWidth = source.rect.width;
        layoutElement.preferredWidth = source.rect.width;
        layoutElement.minHeight = source.rect.height;
        layoutElement.preferredHeight = source.rect.height;

        return placeholderRect;
    }

    private void UpdatePlaceholderIndex(float pointerLocalX)
    {
        if (dragPlaceholder == null || itemRoot == null)
            return;

        for (int i = 0; i < itemRoot.childCount; i++)
        {
            Transform child = itemRoot.GetChild(i);
            if (child == draggedRect || child == dragPlaceholder)
                continue;

            RectTransform childRect = child as RectTransform;
            if (childRect == null)
                continue;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(itemRootRect, childRect);
            float hitWidth = bounds.size.x * Mathf.Clamp01(dragHoverSwapWidthRatio);
            float hitMinX = bounds.center.x - hitWidth * 0.5f;
            float hitMaxX = bounds.center.x + hitWidth * 0.5f;

            if (pointerLocalX < hitMinX || pointerLocalX > hitMaxX)
                continue;

            int targetIndex = child.GetSiblingIndex();
            if (dragPlaceholder.GetSiblingIndex() == targetIndex)
                return;

            Dictionary<ProgrambarItem, Vector3> layoutPositions = CaptureLayoutPositions();
            dragPlaceholder.SetSiblingIndex(targetIndex);
            if (draggedRect.GetSiblingIndex() != itemRoot.childCount - 1)
                draggedRect.SetAsLastSibling();

            AnimateLayoutChange(layoutPositions);
            return;
        }
    }

    private Dictionary<ProgrambarItem, Vector3> CaptureLayoutPositions(ProgrambarItem excludedItem = null)
    {
        Dictionary<ProgrambarItem, Vector3> positions = new Dictionary<ProgrambarItem, Vector3>();

        if (itemRoot == null)
            return positions;

        for (int i = 0; i < itemRoot.childCount; i++)
        {
            RectTransform rect = itemRoot.GetChild(i) as RectTransform;
            if (rect == null || rect == draggedRect || rect == dragPlaceholder)
                continue;

            ProgrambarItem item = rect.GetComponent<ProgrambarItem>();
            if (item != null && item != excludedItem)
                positions[item] = rect.localPosition;
        }

        return positions;
    }

    private static void SetIgnoreLayout(ProgrambarItem item, bool ignoreLayout)
    {
        if (item == null)
            return;

        LayoutElement layoutElement = item.GetComponent<LayoutElement>();
        if (layoutElement == null)
            layoutElement = item.gameObject.AddComponent<LayoutElement>();

        layoutElement.ignoreLayout = ignoreLayout;
    }

    private void AnimateLayoutChange(Dictionary<ProgrambarItem, Vector3> startPositions)
    {
        RebuildItemRootLayout();

        if (startPositions == null || startPositions.Count == 0 || reorderTweenDuration <= 0f)
            return;

        foreach (KeyValuePair<ProgrambarItem, Vector3> pair in startPositions)
        {
            ProgrambarItem item = pair.Key;
            if (item == null)
                continue;

            RectTransform rect = item.transform as RectTransform;
            if (rect == null)
                continue;

            Vector3 startPosition = pair.Value;
            Vector3 targetPosition = rect.localPosition;
            Vector2 rootDelta = new Vector2(startPosition.x - targetPosition.x, startPosition.y - targetPosition.y);
            if (rootDelta.sqrMagnitude < 0.01f)
                continue;

            item.PlayReorderOffset(rootDelta, reorderTweenDuration);
        }
    }

    private void CancelDrag(bool restoreDraggedItem)
    {
        if (dragPlaceholder != null)
        {
            Destroy(dragPlaceholder.gameObject);
            dragPlaceholder = null;
        }

        if (restoreDraggedItem && draggedItem != null)
        {
            if (draggedLayoutElement != null)
                draggedLayoutElement.ignoreLayout = draggedOriginalIgnoreLayout;

            if (draggedCanvasGroup != null)
            {
                draggedCanvasGroup.alpha = draggedOriginalAlpha;
                draggedCanvasGroup.blocksRaycasts = true;
            }

            if (draggedRect != null)
                draggedRect.localScale = draggedOriginalScale;
        }

        draggedItem = null;
        draggedRect = null;
        draggedLayoutElement = null;
        draggedCanvasGroup = null;
        RebuildItemRootLayout();
    }

    private void CalculateDragBounds()
    {
        if (draggedRect == null || itemRootRect == null)
        {
            draggedMinLocalX = float.NegativeInfinity;
            draggedMaxLocalX = float.PositiveInfinity;
            return;
        }

        Rect rootRect = itemRootRect.rect;
        float width = draggedRect.rect.width * draggedRect.localScale.x;
        draggedMinLocalX = rootRect.xMin + width * draggedRect.pivot.x;
        draggedMaxLocalX = rootRect.xMax - width * (1f - draggedRect.pivot.x);

        if (draggedMinLocalX > draggedMaxLocalX)
        {
            float center = (rootRect.xMin + rootRect.xMax) * 0.5f;
            draggedMinLocalX = center;
            draggedMaxLocalX = center;
        }
    }

    private bool TryGetPointerLocalPosition(PointerEventData eventData, out Vector2 localPointer)
    {
        localPointer = Vector2.zero;

        if (eventData == null || itemRootRect == null)
            return false;

        Camera eventCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera
            : null;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            itemRootRect,
            eventData.position,
            eventCamera,
            out localPointer);
    }

    private void RebuildItemRootLayout()
    {
        if (itemRootRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemRootRect);
    }

    private static CanvasGroup EnsureCanvasGroup(GameObject target)
    {
        CanvasGroup canvasGroup = target.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = target.AddComponent<CanvasGroup>();

        return canvasGroup;
    }
}
