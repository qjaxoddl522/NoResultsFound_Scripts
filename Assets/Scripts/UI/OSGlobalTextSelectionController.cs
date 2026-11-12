using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
public sealed class OSGlobalTextSelectionController : MonoBehaviour
{
    private static readonly List<string> SelectedTexts = new List<string>();
    private static readonly StringBuilder CopyBuilder = new StringBuilder();
    private static readonly List<RaycastResult> RaycastResults = new List<RaycastResult>(16);
    private static readonly List<ScrollRect> ScrollRectCandidates = new List<ScrollRect>();
    private static readonly Vector3[] WorldCorners = new Vector3[4];
    private static OSGlobalTextSelectionController instance;

    [SerializeField] private float dragStartThreshold = 4f;
    [SerializeField] private float autoScrollEdgeSize = 64f;
    [SerializeField] private float autoScrollOutsideMargin = 24f;
    [SerializeField] private float autoScrollOutsideHorizontalMargin = 240f;
    [SerializeField] private float autoScrollOutsideVerticalMargin = 320f;
    [SerializeField] private float autoScrollSpeed = 900f;
    [SerializeField] private float autoScrollAcceleration = 1.35f;

    private PointerEventData pointerEventData;
    private EventSystem pointerEventSystem;
    private Vector2 dragStartPosition;
    private Vector2 dragStartLocalPosition;
    private ScrollRect activeScrollRect;
    private RectTransform activeSelectionSpace;
    private Transform activeSelectionLimitRoot;
    private readonly TextSelectionDocument activeSelectionDocument = new TextSelectionDocument();
    private TextSelectionDocument.CursorHit anchorCursorHit;
    private Vector2 lastAppliedScreenPosition;
    private Vector2 lastAppliedSelectionSpacePosition;
    private Vector2 lastAppliedSelectionSpaceSize;
    private bool pointerDown;
    private bool selecting;
    private bool suppressAutoScroll;
    private bool hasAppliedSelectionFrame;
    private OSPointerClickRules.DoubleClickState doubleClickState;

    public static bool IsDraggingWithin(Transform root)
    {
        return instance != null && instance.pointerDown && instance.activeSelectionLimitRoot != null
            && root != null && (root.IsChildOf(instance.activeSelectionLimitRoot)
                || instance.activeSelectionLimitRoot.IsChildOf(root));
    }

    public static void RefreshVirtualizedContent(Transform root)
    {
        if (!IsDraggingWithin(root) || !instance.selecting)
            return;

        // Card membership changed during auto-scroll. Preserve the anchor by text identity,
        // since inserting earlier rows changes its index in document order.
        instance.activeSelectionDocument.ClearSelection();
        RefreshSelectableTexts(instance.activeSelectionLimitRoot);
        instance.activeSelectionDocument.Rebuild(instance.activeSelectionLimitRoot);
        instance.activeSelectionDocument.BeginDragSelectionCache(instance.activeSelectionSpace);
        instance.anchorCursorHit = instance.activeSelectionDocument.RebindCursor(instance.anchorCursorHit);
        instance.hasAppliedSelectionFrame = false;
        instance.ApplySelection(Input.mousePosition);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (instance != null)
            return;

        GameObject controllerObject = new GameObject(nameof(OSGlobalTextSelectionController));
        DontDestroyOnLoad(controllerObject);
        instance = controllerObject.AddComponent<OSGlobalTextSelectionController>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Vector2 screenPosition = Input.mousePosition;
            bool isDoubleClick = OSPointerClickRules.RegisterDoubleClick(
                screenPosition,
                ref doubleClickState);
            BeginPotentialSelection(screenPosition);

            if (pointerDown && isDoubleClick)
            {
                SelectWordAt(screenPosition);
            }
            else if (!pointerDown)
            {
                OSPointerClickRules.ResetDoubleClick(ref doubleClickState);
            }
        }

        if (pointerDown && Input.GetMouseButton(0))
            UpdatePotentialSelection(Input.mousePosition);

        if (pointerDown && Input.GetMouseButtonUp(0))
            EndPotentialSelection();

        if (HasSelection() && IsControlPressed() && Input.GetKeyDown(KeyCode.C))
            CopySelectionToClipboard();

        if (HasSelection() && Input.GetKeyDown(KeyCode.Escape))
        {
            GameplayModalEscapeGate.Consume();
            ClearSelection();
        }
    }

    private void BeginPotentialSelection(Vector2 screenPosition)
    {
        pointerDown = false;
        selecting = false;

        if (!TryFindSelectionContextAt(
                screenPosition,
                out RectTransform selectionContent,
                out Transform selectionLimitRoot,
                out bool shouldSuppressAutoScroll)
            || ShouldIgnorePointerStart(screenPosition))
        {
            ClearSelection();
            return;
        }

        if (HasSelection())
            ClearSelection();

        dragStartPosition = screenPosition;
        activeScrollRect = FindScrollRectAt(screenPosition);
        ConfigureSelectionSpace(screenPosition, selectionContent);
        activeSelectionLimitRoot = selectionLimitRoot != null
            ? selectionLimitRoot
            : selectionContent;
        suppressAutoScroll = shouldSuppressAutoScroll;
        anchorCursorHit = default;
        hasAppliedSelectionFrame = false;
        pointerDown = true;
    }

    private void UpdatePotentialSelection(Vector2 screenPosition)
    {
        if (!selecting)
        {
            float threshold = Mathf.Max(0f, dragStartThreshold);
            if ((screenPosition - dragStartPosition).sqrMagnitude < threshold * threshold)
                return;

            selecting = true;
            SelectableTMPText.ClearAllSelections();
            RefreshSelectableTexts(activeSelectionLimitRoot);
            activeSelectionDocument.Rebuild(activeSelectionLimitRoot);
            activeSelectionDocument.BeginDragSelectionCache(activeSelectionSpace);
            TryFindCursorHitAt(dragStartPosition, out anchorCursorHit);
        }

        bool didAutoScroll = TryAutoScroll(screenPosition);
        if (!didAutoScroll && !HasSelectionFrameChanged(screenPosition))
            return;

        ApplySelection(screenPosition);
    }

    private void SelectWordAt(Vector2 screenPosition)
    {
        SelectableTMPText.ClearAllSelections();
        RefreshSelectableTexts(activeSelectionLimitRoot);
        activeSelectionDocument.Rebuild(activeSelectionLimitRoot);
        activeSelectionDocument.BeginDragSelectionCache(activeSelectionSpace);
        SelectedTexts.Clear();

        if (TryFindCursorHitAt(screenPosition, out TextSelectionDocument.CursorHit hit)
            && hit.Text.TrySelectWordAtCharacter(hit.CharacterIndex, out string selectedText))
        {
            SelectedTexts.Add(selectedText);
        }

        EndPotentialSelection();
    }

    private void EndPotentialSelection()
    {
        pointerDown = false;
        selecting = false;
        activeScrollRect = null;
        activeSelectionSpace = null;
        activeSelectionLimitRoot = null;
        suppressAutoScroll = false;
        anchorCursorHit = default;
        hasAppliedSelectionFrame = false;
        activeSelectionDocument.EndDragSelectionCache();

        if (!HasSelection())
            SelectableTMPText.ClearAllSelections();
    }

    private void ApplySelection(Vector2 screenPosition)
    {
        SelectedTexts.Clear();

        bool didSelect;
        if (activeSelectionSpace != null
            && TryScreenPointToSelectionSpace(screenPosition, out Vector2 focusLocalPosition))
        {
            activeSelectionDocument.TryFindCursorHit(
                screenPosition,
                activeSelectionSpace,
                focusLocalPosition,
                out TextSelectionDocument.CursorHit focusCursorHit);
            didSelect = activeSelectionDocument.ApplyLocalRect(
                activeSelectionSpace,
                GetRect(dragStartLocalPosition, focusLocalPosition),
                anchorCursorHit,
                focusCursorHit,
                IsForwardDrag(dragStartLocalPosition, focusLocalPosition));
        }
        else
        {
            activeSelectionDocument.TryFindCursorHit(
                screenPosition,
                out TextSelectionDocument.CursorHit focusCursorHit);
            didSelect = activeSelectionDocument.ApplyScreenRect(
                GetRect(dragStartPosition, screenPosition),
                anchorCursorHit,
                focusCursorHit,
                IsForwardDrag(dragStartPosition, screenPosition));
        }

        RecordAppliedSelectionFrame(screenPosition);

        if (!didSelect)
        {
            return;
        }

        IReadOnlyList<string> selectedTexts = activeSelectionDocument.SelectedTexts;
        for (int i = 0; i < selectedTexts.Count; i++)
            SelectedTexts.Add(selectedTexts[i]);
    }

    private void ConfigureSelectionSpace(Vector2 screenPosition, RectTransform fallbackSelectionSpace)
    {
        activeSelectionSpace = activeScrollRect != null && activeScrollRect.content != null
            ? activeScrollRect.content
            : fallbackSelectionSpace;

        if (activeSelectionSpace == null
            || !TryScreenPointToSelectionSpace(screenPosition, out dragStartLocalPosition))
        {
            activeSelectionSpace = null;
        }
    }

    private bool TryScreenPointToSelectionSpace(Vector2 screenPosition, out Vector2 localPosition)
    {
        localPosition = default;

        return activeSelectionSpace != null
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                activeSelectionSpace,
                screenPosition,
                GetScreenPointCamera(activeSelectionSpace),
                out localPosition);
    }

    private void CopySelectionToClipboard()
    {
        CopyBuilder.Clear();

        for (int i = 0; i < SelectedTexts.Count; i++)
        {
            string text = SelectedTexts[i];
            if (string.IsNullOrEmpty(text))
                continue;

            if (CopyBuilder.Length > 0)
                CopyBuilder.AppendLine();

            CopyBuilder.Append(text);
        }

        if (CopyBuilder.Length > 0)
            GUIUtility.systemCopyBuffer = CopyBuilder.ToString();
    }

    private void ClearSelection()
    {
        SelectedTexts.Clear();
        activeSelectionDocument.EndDragSelectionCache();
        activeSelectionDocument.ClearSelection();
        SelectableTMPText.ClearAllSelections();
        hasAppliedSelectionFrame = false;
    }

    private bool HasSelection()
    {
        return SelectedTexts.Count > 0;
    }

    private bool ShouldIgnorePointerStart(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
            return false;

        if (pointerEventData == null || pointerEventSystem != EventSystem.current)
        {
            pointerEventData = new PointerEventData(EventSystem.current);
            pointerEventSystem = EventSystem.current;
        }

        pointerEventData.Reset();
        pointerEventData.position = screenPosition;
        RaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerEventData, RaycastResults);

        for (int i = 0; i < RaycastResults.Count; i++)
        {
            GameObject target = RaycastResults[i].gameObject;
            if (target == null)
                continue;

            if (SelectableTMPText.IsTextSelectionDisabled(target.transform))
                return true;

            if (IsStickyNoteTarget(target))
                return true;

            return target.GetComponentInParent<TMP_InputField>() != null
                || target.GetComponentInParent<Selectable>() != null
                || target.GetComponentInParent<Scrollbar>() != null
                || target.GetComponentInParent<OSProgramDragHandle>() != null
                || target.GetComponentInParent<OSProgramResizeHandle>() != null;
        }

        return false;
    }

    private bool TryFindSelectionContextAt(
        Vector2 screenPosition,
        out RectTransform selectionContent,
        out Transform selectionLimitRoot,
        out bool shouldSuppressAutoScroll)
    {
        selectionContent = null;
        selectionLimitRoot = null;
        shouldSuppressAutoScroll = false;

        if (EventSystem.current == null)
            return false;

        if (pointerEventData == null || pointerEventSystem != EventSystem.current)
        {
            pointerEventData = new PointerEventData(EventSystem.current);
            pointerEventSystem = EventSystem.current;
        }

        pointerEventData.Reset();
        pointerEventData.position = screenPosition;
        RaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerEventData, RaycastResults);

        for (int i = 0; i < RaycastResults.Count; i++)
        {
            GameObject target = RaycastResults[i].gameObject;
            if (target == null)
                continue;

            if (SelectableTMPText.IsTextSelectionDisabled(target.transform))
                return false;

            if (IsStickyNoteTarget(target))
                return false;

            if (target.GetComponentInParent<Selectable>() != null)
                return false;

            ChatScenarioView chatView = target.GetComponentInParent<ChatScenarioView>();
            if (chatView != null)
            {
                MessageBubbleWidthFitter bubble = target.GetComponentInParent<MessageBubbleWidthFitter>();
                if (bubble == null)
                    return false;

                if (!SelectableTMPText.TryGetSelectableScrollContentRoot(bubble.transform, out selectionContent))
                    return false;

                selectionLimitRoot = bubble.transform;
                shouldSuppressAutoScroll = true;
                return true;
            }

            if (SelectableTMPText.TryGetSelectableScrollContentRoot(target.transform, out selectionContent))
                return true;

            ScrollRect scrollRect = target.GetComponentInParent<ScrollRect>();
            if (IsSelectableScrollRect(scrollRect)
                && IsPointerInsideScrollViewport(scrollRect, screenPosition)
                && scrollRect.content != null)
            {
                selectionContent = scrollRect.content;
                return true;
            }
        }

        ScrollRect fallbackScrollRect = FindScrollRectByViewport(screenPosition);
        if (!IsSelectableScrollRect(fallbackScrollRect) || fallbackScrollRect.content == null)
            return false;

        if (fallbackScrollRect.GetComponentInParent<ChatScenarioView>() != null)
            return false;

        selectionContent = fallbackScrollRect.content;
        return true;
    }

    private static bool IsSelectableScrollRect(ScrollRect scrollRect)
    {
        if (scrollRect == null || scrollRect.content == null)
            return false;

        if (scrollRect.GetComponentInParent<ProgramBrowserController>() == null)
            return false;

        OSProgramWindow window = scrollRect.GetComponentInParent<OSProgramWindow>();
        if (window == null)
            return false;

        Transform current = scrollRect.transform;
        while (current != null && current != window.transform)
        {
            if (current.name == "Content")
                return true;

            current = current.parent;
        }

        return false;
    }

    private static bool IsStickyNoteTarget(GameObject target)
    {
        return target != null
            && (target.GetComponentInParent<TodoStickyNoteView>() != null
                || target.GetComponentInParent<TodoStickyNoteDragHandle>() != null);
    }

    private static bool IsPointerInsideScrollViewport(ScrollRect scrollRect, Vector2 screenPosition)
    {
        if (scrollRect == null)
            return false;

        RectTransform viewport = scrollRect.viewport != null
            ? scrollRect.viewport
            : scrollRect.transform as RectTransform;

        return viewport != null
            && RectTransformUtility.RectangleContainsScreenPoint(
                viewport,
                screenPosition,
                GetScreenPointCamera(viewport));
    }

    private bool TryAutoScroll(Vector2 screenPosition)
    {
        if (suppressAutoScroll)
            return false;

        ScrollRect scrollRect = ResolveActiveScrollRect(screenPosition);
        if (scrollRect == null || !scrollRect.isActiveAndEnabled || !scrollRect.vertical || scrollRect.content == null)
            return false;

        RectTransform viewport = scrollRect.viewport != null
            ? scrollRect.viewport
            : scrollRect.transform as RectTransform;

        if (viewport == null || !TryGetScreenRect(viewport, out Rect viewportRect))
            return false;

        float horizontalMargin = Mathf.Max(Mathf.Max(0f, autoScrollOutsideMargin), autoScrollOutsideHorizontalMargin);
        if (screenPosition.x < viewportRect.xMin - horizontalMargin || screenPosition.x > viewportRect.xMax + horizontalMargin)
            return false;

        float margin = Mathf.Max(Mathf.Max(0f, autoScrollOutsideMargin), autoScrollOutsideVerticalMargin);
        if (screenPosition.y < viewportRect.yMin - margin || screenPosition.y > viewportRect.yMax + margin)
            return false;

        float edgeSize = Mathf.Max(1f, autoScrollEdgeSize);
        float direction = 0f;
        float strength = 0f;

        if (screenPosition.y >= viewportRect.yMax - edgeSize)
        {
            direction = 1f;
            strength = Mathf.InverseLerp(viewportRect.yMax - edgeSize, viewportRect.yMax + margin, screenPosition.y);
        }
        else if (screenPosition.y <= viewportRect.yMin + edgeSize)
        {
            direction = -1f;
            strength = Mathf.InverseLerp(viewportRect.yMin + edgeSize, viewportRect.yMin - margin, screenPosition.y);
        }

        if (Mathf.Approximately(direction, 0f) || strength <= 0f)
            return false;

        float hiddenHeight = GetHiddenHeight(scrollRect);
        if (hiddenHeight <= 0.01f)
            return false;

        float startPosition = scrollRect.verticalNormalizedPosition;
        float acceleratedStrength = Mathf.Pow(Mathf.Clamp01(strength), Mathf.Max(0.01f, autoScrollAcceleration));
        float pixelDelta = autoScrollSpeed * acceleratedStrength * Time.unscaledDeltaTime;
        float normalizedDelta = pixelDelta / hiddenHeight;

        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(startPosition + direction * normalizedDelta);
        scrollRect.velocity = Vector2.zero;

        if (Mathf.Approximately(startPosition, scrollRect.verticalNormalizedPosition))
            return false;

        return true;
    }

    private ScrollRect ResolveActiveScrollRect(Vector2 screenPosition)
    {
        float activeMargin = Mathf.Max(autoScrollOutsideMargin, autoScrollOutsideVerticalMargin);
        if (IsUsableScrollRectAt(activeScrollRect, screenPosition, activeMargin, autoScrollOutsideHorizontalMargin))
            return activeScrollRect;

        activeScrollRect = FindScrollRectAt(screenPosition);
        return activeScrollRect;
    }

    private ScrollRect FindScrollRectAt(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
            return null;

        if (pointerEventData == null || pointerEventSystem != EventSystem.current)
        {
            pointerEventData = new PointerEventData(EventSystem.current);
            pointerEventSystem = EventSystem.current;
        }

        pointerEventData.Reset();
        pointerEventData.position = screenPosition;
        RaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerEventData, RaycastResults);

        for (int i = 0; i < RaycastResults.Count; i++)
        {
            GameObject target = RaycastResults[i].gameObject;
            if (target == null)
                continue;

            ScrollRect scrollRect = target.GetComponentInParent<ScrollRect>();
            if (IsUsableScrollRectAt(scrollRect, screenPosition, autoScrollOutsideMargin, autoScrollOutsideMargin))
                return scrollRect;
        }

        return FindScrollRectByViewport(screenPosition);
    }

    private ScrollRect FindScrollRectByViewport(Vector2 screenPosition)
    {
        ScrollRectCandidates.Clear();

#if UNITY_2023_1_OR_NEWER
        ScrollRectCandidates.AddRange(FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
#else
        ScrollRectCandidates.AddRange(FindObjectsOfType<ScrollRect>());
#endif

        ScrollRect bestScrollRect = null;
        float bestArea = float.MaxValue;

        for (int i = 0; i < ScrollRectCandidates.Count; i++)
        {
            ScrollRect scrollRect = ScrollRectCandidates[i];
            if (!IsUsableScrollRectAt(scrollRect, screenPosition, autoScrollOutsideMargin, autoScrollOutsideMargin))
                continue;

            RectTransform viewport = scrollRect.viewport != null
                ? scrollRect.viewport
                : scrollRect.transform as RectTransform;

            if (viewport == null || !TryGetScreenRect(viewport, out Rect viewportRect))
                continue;

            float area = viewportRect.width * viewportRect.height;
            if (area >= bestArea)
                continue;

            bestArea = area;
            bestScrollRect = scrollRect;
        }

        return bestScrollRect;
    }

    private bool IsUsableScrollRectAt(
        ScrollRect scrollRect,
        Vector2 screenPosition,
        float outsideVerticalMargin,
        float outsideHorizontalMargin)
    {
        if (!IsSelectableScrollRect(scrollRect)
            || !scrollRect.isActiveAndEnabled
            || !scrollRect.vertical
            || scrollRect.content == null)
            return false;

        if (GetHiddenHeight(scrollRect) <= 0.01f)
            return false;

        RectTransform viewport = scrollRect.viewport != null
            ? scrollRect.viewport
            : scrollRect.transform as RectTransform;

        if (viewport == null || !TryGetScreenRect(viewport, out Rect viewportRect))
            return false;

        float verticalMargin = Mathf.Max(0f, outsideVerticalMargin);
        float horizontalMargin = Mathf.Max(0f, outsideHorizontalMargin);
        Rect usableRect = Rect.MinMaxRect(
            viewportRect.xMin - horizontalMargin,
            viewportRect.yMin - verticalMargin,
            viewportRect.xMax + horizontalMargin,
            viewportRect.yMax + verticalMargin);

        return usableRect.Contains(screenPosition);
    }

    private static float GetHiddenHeight(ScrollRect scrollRect)
    {
        if (scrollRect == null || scrollRect.content == null)
            return 0f;

        RectTransform viewport = scrollRect.viewport != null
            ? scrollRect.viewport
            : scrollRect.transform as RectTransform;

        if (viewport == null)
            return 0f;

        return Mathf.Max(0f, scrollRect.content.rect.height - viewport.rect.height);
    }

    private static bool TryGetScreenRect(RectTransform rectTransform, out Rect screenRect)
    {
        screenRect = default;

        if (rectTransform == null)
            return false;

        Camera camera = GetScreenPointCamera(rectTransform);

        rectTransform.GetWorldCorners(WorldCorners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, WorldCorners[0]);
        Vector2 max = min;

        for (int i = 1; i < WorldCorners.Length; i++)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, WorldCorners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        screenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return screenRect.width > 0.01f && screenRect.height > 0.01f;
    }

    private static Camera GetScreenPointCamera(RectTransform rectTransform)
    {
        Canvas canvas = rectTransform != null ? rectTransform.GetComponentInParent<Canvas>() : null;
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        if (canvas.worldCamera != null)
            return canvas.worldCamera;

        return Camera.main;
    }

    private static void RefreshSelectableTexts(Transform limitRoot)
    {
        TMP_Text[] texts;
        if (limitRoot != null)
        {
            texts = limitRoot.GetComponentsInChildren<TMP_Text>(false);
        }
        else
        {
#if UNITY_2023_1_OR_NEWER
            texts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
#else
            texts = FindObjectsOfType<TMP_Text>();
#endif
        }

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null
                || !text.gameObject.activeInHierarchy
                || text.GetComponentInParent<TMP_InputField>() != null
                || SelectableTMPText.IsTextSelectionDisabled(text.transform)
                || !SelectableTMPText.IsInSelectableTextProgram(text.transform))
            {
                continue;
            }

            SelectableTMPText.Ensure(text, true);
        }
    }

    private bool TryFindCursorHitAt(
        Vector2 screenPosition,
        out TextSelectionDocument.CursorHit hit)
    {
        if (activeSelectionSpace != null
            && TryScreenPointToSelectionSpace(screenPosition, out Vector2 localPosition))
        {
            return activeSelectionDocument.TryFindCursorHit(
                screenPosition,
                activeSelectionSpace,
                localPosition,
                out hit);
        }

        return activeSelectionDocument.TryFindCursorHit(screenPosition, out hit);
    }

    private bool HasSelectionFrameChanged(Vector2 screenPosition)
    {
        if (!hasAppliedSelectionFrame
            || (screenPosition - lastAppliedScreenPosition).sqrMagnitude > 0.01f)
        {
            return true;
        }

        if (activeSelectionSpace == null)
            return false;

        return (activeSelectionSpace.anchoredPosition - lastAppliedSelectionSpacePosition).sqrMagnitude > 0.01f
            || (activeSelectionSpace.rect.size - lastAppliedSelectionSpaceSize).sqrMagnitude > 0.01f;
    }

    private void RecordAppliedSelectionFrame(Vector2 screenPosition)
    {
        lastAppliedScreenPosition = screenPosition;
        if (activeSelectionSpace != null)
        {
            lastAppliedSelectionSpacePosition = activeSelectionSpace.anchoredPosition;
            lastAppliedSelectionSpaceSize = activeSelectionSpace.rect.size;
        }

        hasAppliedSelectionFrame = true;
    }

    private static Rect GetRect(Vector2 a, Vector2 b)
    {
        return Rect.MinMaxRect(
            Mathf.Min(a.x, b.x),
            Mathf.Min(a.y, b.y),
            Mathf.Max(a.x, b.x),
            Mathf.Max(a.y, b.y));
    }

    private static bool IsForwardDrag(Vector2 anchor, Vector2 focus)
    {
        float verticalDelta = focus.y - anchor.y;
        if (Mathf.Abs(verticalDelta) > 1f)
            return verticalDelta < 0f;

        return focus.x >= anchor.x;
    }

    private static bool IsControlPressed()
    {
        return Input.GetKey(KeyCode.LeftControl)
            || Input.GetKey(KeyCode.RightControl)
            || Input.GetKey(KeyCode.LeftCommand)
            || Input.GetKey(KeyCode.RightCommand);
    }
}
