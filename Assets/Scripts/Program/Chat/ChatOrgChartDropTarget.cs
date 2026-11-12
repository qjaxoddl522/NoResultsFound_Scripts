using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class ChatOrgChartDropTarget : MonoBehaviour
{
    [SerializeField] private ChatScenarioSession session;
    [SerializeField] private ChatOrgChartSubmissionCoordinator coordinator;
    [SerializeField] private ChatAttachmentSelecterFeedback selecterFeedback;
    [SerializeField] private RectTransform dropArea;

    private OSProgramIcon activeDragSource;
    private int activePointerId = int.MinValue;
    private bool showingDragHover;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        OSProgramIcon.OrgChartDragStarted += HandleOrgChartDragStarted;
        OSProgramIcon.OrgChartDragMoved += HandleOrgChartDragMoved;
        OSProgramIcon.OrgChartDragEnded += HandleOrgChartDragEnded;
    }

    private void OnDisable()
    {
        OSProgramIcon.OrgChartDragStarted -= HandleOrgChartDragStarted;
        OSProgramIcon.OrgChartDragMoved -= HandleOrgChartDragMoved;
        OSProgramIcon.OrgChartDragEnded -= HandleOrgChartDragEnded;

        activeDragSource = null;
        activePointerId = int.MinValue;
        HideDragHover();
    }

    public void Configure(
        ChatScenarioSession nextSession,
        ChatOrgChartSubmissionCoordinator nextCoordinator,
        ChatAttachmentSelecterFeedback nextSelecterFeedback,
        RectTransform nextDropArea)
    {
        session = nextSession;
        coordinator = nextCoordinator;
        selecterFeedback = nextSelecterFeedback;
        dropArea = nextDropArea;
        ResolveReferences();
    }

    private void HandleOrgChartDragStarted(OSProgramIcon sourceIcon, PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        activeDragSource = sourceIcon;
        activePointerId = eventData.pointerId;
        RefreshDragHover(sourceIcon, eventData);
    }

    private void HandleOrgChartDragMoved(OSProgramIcon sourceIcon, PointerEventData eventData)
    {
        if (!IsActiveDrag(sourceIcon, eventData))
            return;

        RefreshDragHover(sourceIcon, eventData);
    }

    private void HandleOrgChartDragEnded(OSProgramIcon sourceIcon, PointerEventData eventData)
    {
        if (activeDragSource != sourceIcon
            || (eventData != null && eventData.pointerId != activePointerId))
        {
            return;
        }

        OSProgramDefinition submittedProgram = null;
        bool shouldSubmit = eventData != null
            && !eventData.used
            && IsPointerInsideDropArea(eventData)
            && TryResolveSubmission(sourceIcon, out submittedProgram);

        activeDragSource = null;
        activePointerId = int.MinValue;
        HideDragHover();

        if (shouldSubmit && coordinator.TrySubmitDroppedOrgChart(submittedProgram))
        {
            eventData.Use();
            FocusOwningChatWindow();
        }
    }

    private void RefreshDragHover(OSProgramIcon sourceIcon, PointerEventData eventData)
    {
        bool shouldShow = IsPointerInsideDropArea(eventData)
            && TryResolveSubmission(sourceIcon, out _);

        if (showingDragHover == shouldShow)
            return;

        showingDragHover = shouldShow;

        if (selecterFeedback == null)
            return;

        if (shouldShow)
            selecterFeedback.ShowOrgChartDragHover();
        else
            selecterFeedback.HideOrgChartDragHover();
    }

    private bool TryResolveSubmission(
        OSProgramIcon sourceIcon,
        out OSProgramDefinition submittedProgram)
    {
        ResolveReferences();
        submittedProgram = null;

        if (sourceIcon == null
            || session == null
            || coordinator == null
            || selecterFeedback == null
            || !selecterFeedback.IsFileOnDropAreaEnabled
            || !IsOwningChatWindowAvailable()
            || !session.HasOrgChartSubmissionChoice())
        {
            return false;
        }

        return sourceIcon.TryGetOrgChartSubmissionProgram(out submittedProgram)
            && submittedProgram != null;
    }

    private bool IsPointerInsideDropArea(PointerEventData eventData)
    {
        if (dropArea == null || eventData == null)
            return false;

        Canvas canvas = dropArea.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        if (eventCamera == null && canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            eventCamera = eventData.pressEventCamera;

        return RectTransformUtility.RectangleContainsScreenPoint(
            dropArea,
            eventData.position,
            eventCamera);
    }

    private bool IsActiveDrag(OSProgramIcon sourceIcon, PointerEventData eventData)
    {
        return activeDragSource == sourceIcon
            && eventData != null
            && eventData.pointerId == activePointerId;
    }

    private bool IsOwningChatWindowAvailable()
    {
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>();
        if (window == null)
            return true;

        // Beginning a drag from another program window makes that source window
        // focused. Requiring the chat window to retain focus therefore rejects a
        // visible destination before the pointer can ever reach it. The drop
        // position itself is still constrained by IsPointerInsideDropArea.
        return window.IsOpen
            && !window.IsMinimized
            && window.isActiveAndEnabled
            && window.gameObject.activeInHierarchy;
    }

    private void ResolveReferences()
    {
        if (session == null)
            session = GetComponentInParent<ChatScenarioSession>();

        if (coordinator == null)
            coordinator = GetComponentInParent<ChatOrgChartSubmissionCoordinator>();

        if (selecterFeedback == null)
            selecterFeedback = GetComponentInParent<ChatAttachmentSelecterFeedback>();
    }

    private void FocusOwningChatWindow()
    {
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>();

        if (window != null)
            window.BringToFront();
    }

    private void HideDragHover()
    {
        if (!showingDragHover)
            return;

        showingDragHover = false;

        if (selecterFeedback != null)
            selecterFeedback.HideOrgChartDragHover();
    }
}
