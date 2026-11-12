using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ProgramTodoController : MonoBehaviour
{
    private const string DefaultStickyNoteRootName = "StickyNoteRoot";

    [Header("List")]
    [SerializeField] private Transform listRoot;
    [SerializeField] private TodoListItemView itemPrefab;
    [SerializeField] private bool showFreeMemoItem = true;
    [InspectorName("Save Todo State")]
    [SerializeField] private bool saveTodoState;
    [SerializeField] private List<TodoTaskDefinitionSO> initialTasks = new List<TodoTaskDefinitionSO>();
    [SerializeField] private float delayBeforeOpeningTodo;
    [SerializeField] private float actionStartDelayAfterOpen = 0.35f;
    [SerializeField] private float delayAfterCompleteBeforeAdd = 0.15f;
    [SerializeField] private float scrollbarOverflowTolerance = 2f;

    [Header("Sticky Notes")]
    [SerializeField] private RectTransform stickyNoteRoot;
    [SerializeField] private TodoStickyNoteView stickyNotePrefab;
    [SerializeField] private OSProgramDefinition stickyNoteProgramDefinition;
    [SerializeField] private Vector2 stickySpawnOffset = new Vector2(32f, -32f);

    [Header("Story Presentation")]
    [SerializeField, Min(0f)] private float storyEraseSecondsPerCharacter = 0.05f;
    [SerializeField, Min(0f)] private float storyTypeSecondsPerCharacter = 0.08f;
    [SerializeField, Min(0f)] private float storyCompletionPresentationDuration = 0.6f;
    [SerializeField, Min(0f)] private float storyCompletionHoldDuration = 0.35f;

    private readonly List<TodoListItemView> spawnedItems = new List<TodoListItemView>();
    private readonly List<PendingItemAnimation> pendingItemAnimations = new List<PendingItemAnimation>();
    private readonly Dictionary<string, TodoListItemView> spawnedItemsByTaskId = new Dictionary<string, TodoListItemView>();
    private readonly HashSet<string> activeTaskIds = new HashSet<string>();
    private readonly Dictionary<string, TodoStickyNoteView> stickyNotes = new Dictionary<string, TodoStickyNoteView>();
    private readonly Dictionary<OSProgramWindow, string> stickyTaskIdsByWindow = new Dictionary<OSProgramWindow, string>();
    private TodoStickyNoteView storyStickyNote;
    private OSProgramWindow storyStickyWindow;
    private bool initializedInitialTasks;
    private bool rebuildingList;
    private int stickySpawnCount;
    private OSProgramManager programManager;
    private OSProgramManager subscribedProgramManager;
    private Coroutine rebuildCoroutine;
    private Coroutine itemAnimationCoroutine;
    private bool pinnedFirstSpawnedStickyNote;
    private ScrollRect listScrollRect;
    private Scrollbar listVerticalScrollbar;
    private RectTransform listViewport;
    private RectTransform listContent;
    private RectTransform listRootRect;
    private VerticalLayoutGroup listLayoutGroup;
    private bool configuredScrollRectVisibility;
    private float lastRequiredContentHeight = float.NaN;
    private float lastViewportHeight = float.NaN;
    private bool lastScrollbarVisible;

    public float DelayBeforeOpeningTodo => delayBeforeOpeningTodo;
    public float ActionStartDelayAfterOpen => actionStartDelayAfterOpen;
    public float DelayAfterCompleteBeforeAdd => delayAfterCompleteBeforeAdd;
    public float CompletedAnimationDuration => itemPrefab != null ? itemPrefab.CompletedAnimationDuration : 0.6f;

    private void OnEnable()
    {
        TodoRuntime.Changed -= RequestRebuild;
        TodoRuntime.ConfigureSaveTodoState(saveTodoState, initialTasks);
        AddInitialTasksOnce();
        TodoRuntime.Changed += RequestRebuild;
        RebuildList();
    }

    private void LateUpdate()
    {
        RefreshScrollbarVisibilityIfSizeChanged();
    }

    private void OnDisable()
    {
        TodoRuntime.Changed -= RequestRebuild;
        StopScheduledRebuild();
        StopPendingItemAnimations();
        UnsubscribeProgramManager();
    }

    private void AddInitialTasksOnce()
    {
        if (initializedInitialTasks)
            return;

        initializedInitialTasks = true;

        for (int i = 0; i < initialTasks.Count; i++)
        {
            if (initialTasks[i] != null)
                TodoRuntime.AddTask(initialTasks[i], false);
        }
    }

    public void RebuildList()
    {
        if (rebuildingList)
            return;

        rebuildingList = true;
        StopPendingItemAnimations();
        pendingItemAnimations.Clear();

        if (listRoot == null || itemPrefab == null)
        {
            ClearSpawnedItems();
            rebuildingList = false;
            return;
        }

        activeTaskIds.Clear();
        ClearUntrackedListItems();

        int siblingIndex = 0;
        if (showFreeMemoItem)
            UpsertItem(TodoRuntime.FreeMemo, siblingIndex++);

        IReadOnlyList<TodoTaskState> tasks = TodoRuntime.Tasks;
        for (int i = 0; i < tasks.Count; i++)
            UpsertItem(tasks[i], siblingIndex++);

        RemoveInactiveItems();
        RefreshOpenStickyNotes(tasks);
        activeTaskIds.Clear();
        rebuildingList = false;
        RefreshScrollbarVisibility();
        SchedulePendingItemAnimations();
    }

    private void RefreshOpenStickyNotes(IReadOnlyList<TodoTaskState> tasks)
    {
        if (tasks == null || stickyNotes.Count == 0)
            return;

        for (int i = 0; i < tasks.Count; i++)
        {
            TodoTaskState task = tasks[i];
            if (task == null || string.IsNullOrWhiteSpace(task.TaskId))
                continue;

            if (stickyNotes.TryGetValue(task.TaskId, out TodoStickyNoteView sticky) && sticky != null)
                sticky.Refresh(task);
        }
    }

    private void UpsertItem(TodoTaskState task, int siblingIndex)
    {
        if (task == null || itemPrefab == null || listRoot == null)
            return;

        if (string.IsNullOrWhiteSpace(task.TaskId))
            return;

        activeTaskIds.Add(task.TaskId);

        bool created = false;
        if (!spawnedItemsByTaskId.TryGetValue(task.TaskId, out TodoListItemView item) || item == null)
        {
            item = Instantiate(itemPrefab, listRoot, false);
            item.gameObject.SetActive(true);
            item.Configure(task, OpenStickyNote, RemoveTask, UpdateEditableTask);
            spawnedItems.Add(item);
            spawnedItemsByTaskId[task.TaskId] = item;
            created = true;
        }

        bool playAddedAnimation = TodoRuntime.ConsumeTaskAddedAnimation(task.TaskId);

        if (!created && (!item.IsPlayingVisualAnimation || playAddedAnimation))
            item.Refresh();

        item.gameObject.SetActive(true);
        item.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, listRoot.childCount - 1));

        if (playAddedAnimation)
            pendingItemAnimations.Add(new PendingItemAnimation(item, playAddedAnimation));
    }

    public IEnumerator CompleteTasksAfterAnimation(
        TodoTaskDefinitionSO taskToComplete,
        string taskIdToComplete,
        Action<bool> completed)
    {
        bool completedAny = false;
        string completedDefinitionTaskId = taskToComplete != null ? taskToComplete.TaskId : string.Empty;

        if (taskToComplete != null)
        {
            bool completedTask = false;
            yield return CompleteTaskAfterAnimation(taskToComplete.TaskId, taskToComplete, result => completedTask = result);
            completedAny |= completedTask;
        }

        if (!string.IsNullOrWhiteSpace(taskIdToComplete) && taskIdToComplete != completedDefinitionTaskId)
        {
            bool completedTask = false;
            yield return CompleteTaskAfterAnimation(taskIdToComplete, null, result => completedTask = result);
            completedAny |= completedTask;
        }

        completed?.Invoke(completedAny);
    }

    private IEnumerator CompleteTaskAfterAnimation(
        string taskId,
        TodoTaskDefinitionSO fallbackDefinition,
        Action<bool> completed)
    {
        completed?.Invoke(false);

        if (string.IsNullOrWhiteSpace(taskId))
            yield break;

        TodoTaskState task = TodoRuntime.FindTask(taskId);
        if (task == null && fallbackDefinition != null)
        {
            task = TodoRuntime.AddTask(fallbackDefinition, false);
            RebuildList();
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        if (task == null || task.IsCompleted)
            yield break;

        TodoListItemView item = FindSpawnedItem(taskId);
        if (item == null)
        {
            RebuildList();
            yield return null;
            Canvas.ForceUpdateCanvases();
            item = FindSpawnedItem(taskId);
        }

        if (item != null)
            yield return item.PlayCompletedAnimationAndWait();

        bool completedTask = TodoRuntime.CompleteTaskWithoutAnimation(taskId);
        completed?.Invoke(completedTask);
    }

    private TodoListItemView FindSpawnedItem(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId))
            return null;

        if (spawnedItemsByTaskId.TryGetValue(taskId, out TodoListItemView item) && item != null)
            return item;

        spawnedItemsByTaskId.Remove(taskId);
        return null;
    }

    private void RemoveInactiveItems()
    {
        for (int i = spawnedItems.Count - 1; i >= 0; i--)
        {
            TodoListItemView item = spawnedItems[i];
            if (item == null)
            {
                spawnedItems.RemoveAt(i);
                continue;
            }

            string taskId = item.TaskId;
            if (activeTaskIds.Contains(taskId))
                continue;

            spawnedItems.RemoveAt(i);
            if (!string.IsNullOrWhiteSpace(taskId))
                spawnedItemsByTaskId.Remove(taskId);

            Destroy(item.gameObject);
        }
    }

    private void ClearUntrackedListItems()
    {
        if (listRoot == null)
            return;

        for (int i = listRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = listRoot.GetChild(i);
            TodoListItemView item = child != null ? child.GetComponent<TodoListItemView>() : null;

            if (item == null || spawnedItems.Contains(item))
                continue;

            Destroy(child.gameObject);
        }
    }

    private void ClearSpawnedItems()
    {
        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
                Destroy(spawnedItems[i].gameObject);
        }

        spawnedItems.Clear();
        spawnedItemsByTaskId.Clear();

        if (listRoot == null)
            return;

        for (int i = listRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = listRoot.GetChild(i);
            TodoListItemView item = child != null ? child.GetComponent<TodoListItemView>() : null;

            if (item == null)
                continue;

            Destroy(child.gameObject);
        }
    }

    private void OpenStickyNote(TodoTaskState task)
    {
        if (task == null)
            return;

        PruneClosedStickyNoteRegistrations();

        if (!string.IsNullOrWhiteSpace(task.TaskId)
            && stickyNotes.TryGetValue(task.TaskId, out TodoStickyNoteView existing)
            && existing != null)
        {
            existing.Refresh(task);
            BringStickyNoteToFront(existing);
            return;
        }

        TodoStickyNoteView reusableSticky = FindAnyOpenStickyNote();
        if (reusableSticky != null)
        {
            ConfigureManualStickyNote(reusableSticky, task);
            return;
        }

        if (stickyNotePrefab == null)
        {
            Debug.LogWarning("Todo sticky note prefab is missing.", this);
            return;
        }

        if (TryOpenStickyNoteAsProgram(task))
            return;

        OpenStickyNoteWithoutProgramWindow(task);
    }

    public void OpenStickyNoteForTask(TodoTaskState task)
    {
        OpenStickyNote(task);
    }

    public IEnumerator PlayStoryTodoActionSequence(
        TodoTaskDefinitionSO taskToComplete,
        string taskIdToComplete,
        TodoTaskDefinitionSO taskToAdd,
        Action<bool> completed)
    {
        bool changedAny = false;
        bool hadOpenSticky = FindAnyOpenStickyNote() != null;
        TodoStickyNoteView sticky = OpenOrReuseStoryStickyNote();
        if (sticky == null)
        {
            changedAny = ExecuteStoryTodoActionWithoutPresentation(taskToComplete, taskIdToComplete, taskToAdd);
            completed?.Invoke(changedAny);
            yield break;
        }

        PrimeStoryStickyBeforeFocus(sticky, hadOpenSticky, taskToComplete, taskIdToComplete, taskToAdd);
        PinStoryStickyForPopup(sticky);

        IEnumerator presentation = PlayStoryTodoPresentation(
            sticky,
            taskToComplete,
            taskIdToComplete,
            taskToAdd,
            result => changedAny = result);

        MonitorOSInteractionController monitorFocus = ResolveMonitorFocusController();
        RectTransform stickyRect = sticky.RectTransform;
        if (monitorFocus != null && stickyRect != null)
            yield return monitorFocus.PlayPopupFocusRoutine(stickyRect, presentation);
        else
            yield return presentation;

        completed?.Invoke(changedAny);
    }

    private void RemoveTask(TodoTaskState task)
    {
        if (task == null)
            return;

        TodoRuntime.RemoveTask(task.TaskId);
    }

    private void UpdateEditableTask(TodoTaskState task, string title, string description)
    {
        if (task == null || !task.IsEditable)
            return;

        if (task.IsFreeMemo)
        {
            TodoRuntime.SetFreeMemo(title, description);
            return;
        }

        task.SetText(title, description);
        RebuildList();
    }

    private void RequestRebuild()
    {
        if (!isActiveAndEnabled)
            return;

        if (rebuildCoroutine != null)
            return;

        rebuildCoroutine = StartCoroutine(RebuildAfterFrame());
    }

    private IEnumerator RebuildAfterFrame()
    {
        yield return null;
        rebuildCoroutine = null;
        RebuildList();
    }

    private void StopScheduledRebuild()
    {
        if (rebuildCoroutine == null)
            return;

        StopCoroutine(rebuildCoroutine);
        rebuildCoroutine = null;
    }

    private void SchedulePendingItemAnimations()
    {
        if (pendingItemAnimations.Count == 0)
            return;

        itemAnimationCoroutine = StartCoroutine(PlayPendingItemAnimationsAfterLayout());
    }

    private IEnumerator PlayPendingItemAnimationsAfterLayout()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();

        for (int i = 0; i < pendingItemAnimations.Count; i++)
        {
            PendingItemAnimation pendingAnimation = pendingItemAnimations[i];
            TodoListItemView item = pendingAnimation.Item;
            if (item == null)
                continue;

            if (pendingAnimation.PlayAdded)
                item.PlayAddedAnimation();
        }

        pendingItemAnimations.Clear();
        itemAnimationCoroutine = null;
        RefreshScrollbarVisibility();
    }

    private void RefreshScrollbarVisibilityIfSizeChanged()
    {
        if (!ResolveListScrollReferences())
            return;

        float viewportHeight = Mathf.Max(0f, listViewport.rect.height);
        float requiredContentHeight = CalculateRequiredContentHeight(viewportHeight);
        bool scrollbarVisible = IsScrollbarVisible();

        if (Mathf.Approximately(requiredContentHeight, lastRequiredContentHeight)
            && Mathf.Approximately(viewportHeight, lastViewportHeight)
            && scrollbarVisible == lastScrollbarVisible)
        {
            return;
        }

        RefreshScrollbarVisibility();
    }

    private void RefreshScrollbarVisibility()
    {
        if (!ResolveListScrollReferences())
            return;

        ApplyViewportRect(false);
        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
        Canvas.ForceUpdateCanvases();

        float viewportHeight = Mathf.Max(0f, listViewport.rect.height);
        float requiredContentHeight = CalculateRequiredContentHeight(viewportHeight);
        ApplyContentHeight(requiredContentHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
        Canvas.ForceUpdateCanvases();

        viewportHeight = Mathf.Max(0f, listViewport.rect.height);
        requiredContentHeight = CalculateRequiredContentHeight(viewportHeight);
        ApplyContentHeight(requiredContentHeight);

        float tolerance = Mathf.Max(0f, scrollbarOverflowTolerance);
        bool shouldShow = HasVisibleListItems()
            && requiredContentHeight > viewportHeight + tolerance;
        SetScrollbarVisible(shouldShow);

        if (listScrollRect != null)
        {
            listScrollRect.vertical = shouldShow;
            if (!shouldShow)
            {
                listScrollRect.verticalNormalizedPosition = 1f;
                listScrollRect.velocity = Vector2.zero;
            }
        }

        ApplyViewportRect(shouldShow);
        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
        Canvas.ForceUpdateCanvases();

        viewportHeight = Mathf.Max(0f, listViewport.rect.height);
        requiredContentHeight = CalculateRequiredContentHeight(viewportHeight);
        ApplyContentHeight(requiredContentHeight);
        lastRequiredContentHeight = requiredContentHeight;
        lastViewportHeight = viewportHeight;
        lastScrollbarVisible = shouldShow;
    }

    private float CalculateRequiredContentHeight(float viewportHeight)
    {
        float listHeight = CalculateListRootPreferredHeight();
        return Mathf.Max(0f, viewportHeight, listHeight);
    }

    private float CalculateListRootPreferredHeight()
    {
        if (listRoot == null)
            return 0f;

        float height = 0f;
        int visibleChildCount = 0;

        if (listLayoutGroup != null)
            height += listLayoutGroup.padding.top + listLayoutGroup.padding.bottom;

        for (int i = 0; i < listRoot.childCount; i++)
        {
            RectTransform child = listRoot.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeInHierarchy)
                continue;

            if (visibleChildCount > 0 && listLayoutGroup != null)
                height += listLayoutGroup.spacing;

            float childHeight = LayoutUtility.GetPreferredHeight(child);
            if (childHeight <= 0f)
                childHeight = LayoutUtility.GetMinHeight(child);
            if (childHeight <= 0f)
                childHeight = child.rect.height;

            height += Mathf.Max(0f, childHeight);
            visibleChildCount++;
        }

        return height;
    }

    private void ApplyContentHeight(float requiredHeight)
    {
        if (listContent == null)
            return;

        float height = Mathf.Max(0f, requiredHeight);
        if (Mathf.Approximately(listContent.rect.height, height))
            return;

        listContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        ApplyListRootRect();
    }

    private bool HasVisibleListItems()
    {
        if (listRoot == null)
            return false;

        for (int i = 0; i < listRoot.childCount; i++)
        {
            if (listRoot.GetChild(i).gameObject.activeInHierarchy)
                return true;
        }

        return false;
    }

    private bool ResolveListScrollReferences()
    {
        if (listScrollRect == null && listRoot != null)
            listScrollRect = listRoot.GetComponentInParent<ScrollRect>();

        if (listScrollRect == null)
            return false;

        ConfigureScrollRectVisibility();

        if (listContent == null)
            listContent = listScrollRect.content;

        if (listRootRect == null && listRoot != null)
            listRootRect = listRoot as RectTransform;

        if (listLayoutGroup == null && listRoot != null)
            listLayoutGroup = listRoot.GetComponent<VerticalLayoutGroup>();

        if (listViewport == null)
        {
            listViewport = listScrollRect.viewport != null
                ? listScrollRect.viewport
                : listScrollRect.transform as RectTransform;
        }

        if (listVerticalScrollbar == null)
            listVerticalScrollbar = listScrollRect.verticalScrollbar;

        ApplyViewportRect(IsScrollbarVisible());
        ApplyListRootRect();
        ReconnectScrollRectReferences();
        return listContent != null && listViewport != null;
    }

    private void ConfigureScrollRectVisibility()
    {
        if (configuredScrollRectVisibility || listScrollRect == null)
            return;

        listScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        configuredScrollRectVisibility = true;
    }

    private void ApplyListRootRect()
    {
        if (listRootRect == null)
            return;

        listRootRect.anchorMin = Vector2.zero;
        listRootRect.anchorMax = Vector2.one;
        listRootRect.pivot = new Vector2(0.5f, 0.5f);
        listRootRect.offsetMin = Vector2.zero;
        listRootRect.offsetMax = Vector2.zero;
    }

    private void ApplyViewportRect(bool reserveScrollbarSpace)
    {
        if (listScrollRect == null || listViewport == null || listScrollRect.viewport == null)
            return;

        float rightInset = reserveScrollbarSpace ? GetVerticalScrollbarWidth() : 0f;
        listViewport.anchorMin = Vector2.zero;
        listViewport.anchorMax = Vector2.one;
        listViewport.pivot = new Vector2(0f, 1f);
        listViewport.offsetMin = Vector2.zero;
        listViewport.offsetMax = new Vector2(-rightInset, 0f);
    }

    private float GetVerticalScrollbarWidth()
    {
        RectTransform scrollbarRect = listVerticalScrollbar != null
            ? listVerticalScrollbar.transform as RectTransform
            : null;

        return scrollbarRect != null
            ? Mathf.Max(0f, scrollbarRect.rect.width)
            : 0f;
    }

    private bool IsScrollbarVisible()
    {
        return listVerticalScrollbar != null && listVerticalScrollbar.gameObject.activeSelf;
    }

    private void SetScrollbarVisible(bool visible)
    {
        if (listVerticalScrollbar == null)
            return;

        if (listVerticalScrollbar.gameObject.activeSelf != visible)
            listVerticalScrollbar.gameObject.SetActive(visible);

        ReconnectScrollRectReferences();
    }

    private void ReconnectScrollRectReferences()
    {
        if (listScrollRect == null)
            return;

        if (listContent != null)
            listScrollRect.content = listContent;

        if (listViewport != null)
            listScrollRect.viewport = listViewport;

        Scrollbar verticalScrollbar = listVerticalScrollbar;
        listScrollRect.verticalScrollbar = null;
        listScrollRect.verticalScrollbar = verticalScrollbar;
    }

    private void StopPendingItemAnimations()
    {
        if (itemAnimationCoroutine != null)
        {
            StopCoroutine(itemAnimationCoroutine);
            itemAnimationCoroutine = null;
        }

        pendingItemAnimations.Clear();
    }

    private void HandleStickyClosed(TodoStickyNoteView sticky)
    {
        if (sticky == null)
            return;

        UnregisterStoryStickyNote(sticky);
        UnregisterManualStickyNote(sticky);

        Destroy(sticky.gameObject);
    }

    private void HandleStoryStickyClosed(TodoStickyNoteView sticky)
    {
        if (sticky == null || sticky != storyStickyNote)
            return;

        UnregisterManualStickyNote(sticky);
        storyStickyNote = null;
        storyStickyWindow = null;
        Destroy(sticky.gameObject);
    }

    private TodoStickyNoteView OpenOrReuseStoryStickyNote()
    {
        PruneClosedStickyNoteRegistrations();

        if (storyStickyNote != null)
        {
            ConfigureStoryStickyNote(storyStickyNote);
            return storyStickyNote;
        }

        TodoStickyNoteView reusableSticky = FindAnyOpenStickyNote();
        if (reusableSticky != null)
        {
            ConfigureStoryStickyNote(reusableSticky);
            return reusableSticky;
        }

        if (stickyNotePrefab == null)
        {
            Debug.LogWarning("Todo sticky note prefab is missing.", this);
            return null;
        }

        if (TryOpenStoryStickyNoteAsProgram(out TodoStickyNoteView storySticky))
            return storySticky;

        RectTransform root = ResolveStickyNoteRoot();
        storySticky = Instantiate(stickyNotePrefab, root, false);
        storySticky.gameObject.SetActive(true);
        storySticky.ConfigurePresentation(HandleStoryStickyClosed);
        ApplyStoryPresentationTiming(storySticky);
        PinFirstSpawnedStickyNoteIfNeeded(storySticky);
        storyStickyNote = storySticky;
        BringStickyNoteToFront(storyStickyNote);
        return storyStickyNote;
    }

    private TodoStickyNoteView FindAnyOpenStickyNote()
    {
        PruneClosedStickyNoteRegistrations();

        if (storyStickyNote != null)
            return storyStickyNote;

        foreach (KeyValuePair<string, TodoStickyNoteView> pair in stickyNotes)
        {
            if (pair.Value != null)
                return pair.Value;
        }

        return null;
    }

    private void ConfigureManualStickyNote(TodoStickyNoteView sticky, TodoTaskState task)
    {
        if (sticky == null || task == null)
            return;

        UnregisterStoryStickyNote(sticky);
        UnregisterManualStickyNote(sticky);

        OSProgramWindow window = FindStickyWindow(sticky);
        sticky.Configure(task, window == null ? HandleStickyClosed : null, UpdateEditableTask);

        if (!string.IsNullOrWhiteSpace(task.TaskId))
            stickyNotes[task.TaskId] = sticky;

        if (window != null && !string.IsNullOrWhiteSpace(task.TaskId))
        {
            stickyTaskIdsByWindow[window] = task.TaskId;
            SubscribeProgramManager(ResolveProgramManager());
        }

        BringStickyNoteToFront(sticky);
    }

    private void ConfigureStoryStickyNote(TodoStickyNoteView sticky)
    {
        if (sticky == null)
            return;

        UnregisterManualStickyNote(sticky);

        OSProgramWindow window = FindStickyWindow(sticky);
        storyStickyNote = sticky;
        storyStickyWindow = window;

        sticky.ConfigurePresentation(window == null ? HandleStoryStickyClosed : null);
        ApplyStoryPresentationTiming(sticky);
        BringStickyNoteToFront(sticky);
    }

    private void UnregisterStoryStickyNote(TodoStickyNoteView sticky)
    {
        if (sticky == null || sticky != storyStickyNote)
            return;

        storyStickyNote = null;
        storyStickyWindow = null;
    }

    private void UnregisterManualStickyNote(TodoStickyNoteView sticky)
    {
        if (sticky == null)
            return;

        if (stickyNotes.Count > 0)
        {
            List<string> taskIdsToRemove = null;
            foreach (KeyValuePair<string, TodoStickyNoteView> pair in stickyNotes)
            {
                if (pair.Value != null && pair.Value != sticky)
                    continue;

                if (taskIdsToRemove == null)
                    taskIdsToRemove = new List<string>();

                taskIdsToRemove.Add(pair.Key);
            }

            if (taskIdsToRemove != null)
            {
                for (int i = 0; i < taskIdsToRemove.Count; i++)
                    stickyNotes.Remove(taskIdsToRemove[i]);
            }
        }

        OSProgramWindow window = FindStickyWindow(sticky);
        if (window != null)
            stickyTaskIdsByWindow.Remove(window);
    }

    private void PruneClosedStickyNoteRegistrations()
    {
        if (storyStickyNote == null)
            storyStickyWindow = null;

        if (stickyNotes.Count > 0)
        {
            List<string> taskIdsToRemove = null;
            foreach (KeyValuePair<string, TodoStickyNoteView> pair in stickyNotes)
            {
                if (pair.Value != null)
                    continue;

                if (taskIdsToRemove == null)
                    taskIdsToRemove = new List<string>();

                taskIdsToRemove.Add(pair.Key);
            }

            if (taskIdsToRemove != null)
            {
                for (int i = 0; i < taskIdsToRemove.Count; i++)
                    stickyNotes.Remove(taskIdsToRemove[i]);
            }
        }

        if (stickyTaskIdsByWindow.Count == 0)
            return;

        List<OSProgramWindow> windowsToRemove = null;
        foreach (KeyValuePair<OSProgramWindow, string> pair in stickyTaskIdsByWindow)
        {
            if (pair.Key != null)
                continue;

            if (windowsToRemove == null)
                windowsToRemove = new List<OSProgramWindow>();

            windowsToRemove.Add(pair.Key);
        }

        if (windowsToRemove == null)
            return;

        for (int i = 0; i < windowsToRemove.Count; i++)
            stickyTaskIdsByWindow.Remove(windowsToRemove[i]);
    }

    private static OSProgramWindow FindStickyWindow(TodoStickyNoteView sticky)
    {
        if (sticky == null)
            return null;

        OSProgramWindow window = sticky.GetComponent<OSProgramWindow>();
        if (window != null)
            return window;

        return sticky.GetComponentInParent<OSProgramWindow>();
    }

    private bool TryOpenStoryStickyNoteAsProgram(out TodoStickyNoteView sticky)
    {
        sticky = null;
        if (stickyNotePrefab == null || stickyNotePrefab.GetComponent<OSProgramWindow>() == null)
            return false;

        OSProgramManager manager = ResolveProgramManager();
        if (manager == null)
            return false;

        TodoStickyNoteView openedSticky = null;
        OSProgramWindow window = manager.OpenProgramWithDefinition(
            stickyNotePrefab.gameObject,
            stickyNotePrefab.gameObject,
            true,
            stickyNoteProgramDefinition,
            openedWindow =>
            {
                if (openedWindow == null)
                    return;

                openedWindow.name = GetStickyWindowName();
                openedSticky = openedWindow.GetComponent<TodoStickyNoteView>();
                if (openedSticky == null)
                    openedSticky = openedWindow.GetComponentInChildren<TodoStickyNoteView>(true);

                if (openedSticky == null)
                    return;

                openedSticky.ConfigurePresentation(null);
                ApplyStoryPresentationTiming(openedSticky);
                PinFirstSpawnedStickyNoteIfNeeded(openedSticky);
            });

        if (window == null || openedSticky == null)
            return false;

        storyStickyWindow = window;
        storyStickyNote = openedSticky;
        sticky = openedSticky;
        SubscribeProgramManager(manager);
        return true;
    }

    private void ApplyStoryPresentationTiming(TodoStickyNoteView sticky)
    {
        if (sticky == null)
            return;

        sticky.ConfigurePresentationTiming(
            storyEraseSecondsPerCharacter,
            storyTypeSecondsPerCharacter,
            storyCompletionPresentationDuration,
            storyCompletionHoldDuration);
    }

    private void PrimeStoryStickyBeforeFocus(
        TodoStickyNoteView sticky,
        bool hadStorySticky,
        TodoTaskDefinitionSO taskToComplete,
        string taskIdToComplete,
        TodoTaskDefinitionSO taskToAdd)
    {
        if (sticky == null)
            return;

        if (TryResolveStoryPresentationSeed(
            taskToComplete,
            taskIdToComplete,
            out string title,
            out string description,
            out Color noteColor,
            out bool completed))
        {
            sticky.SetPresentation(title, description, noteColor, completed);
            return;
        }

        if (!hadStorySticky && taskToAdd != null)
            sticky.SetPresentation(string.Empty, string.Empty, taskToAdd.NoteColor, false);
    }

    private static bool TryResolveStoryPresentationSeed(
        TodoTaskDefinitionSO taskToComplete,
        string taskIdToComplete,
        out string title,
        out string description,
        out Color noteColor,
        out bool completed)
    {
        title = string.Empty;
        description = string.Empty;
        noteColor = Color.white;
        completed = false;

        if (TryResolveTaskPresentation(taskToComplete, out title, out description, out noteColor, out completed))
            return true;

        return TryResolveTaskPresentation(taskIdToComplete, null, out title, out description, out noteColor, out completed);
    }

    private static bool TryResolveTaskPresentation(
        TodoTaskDefinitionSO fallbackDefinition,
        out string title,
        out string description,
        out Color noteColor,
        out bool completed)
    {
        string taskId = fallbackDefinition != null ? fallbackDefinition.TaskId : string.Empty;
        return TryResolveTaskPresentation(taskId, fallbackDefinition, out title, out description, out noteColor, out completed);
    }

    private static bool TryResolveTaskPresentation(
        string taskId,
        TodoTaskDefinitionSO fallbackDefinition,
        out string title,
        out string description,
        out Color noteColor,
        out bool completed)
    {
        title = string.Empty;
        description = string.Empty;
        noteColor = Color.white;
        completed = false;

        TodoTaskState runtimeTask = TodoRuntime.FindTask(taskId);
        if (runtimeTask != null)
        {
            title = runtimeTask.Title;
            description = runtimeTask.Description;
            noteColor = runtimeTask.NoteColor;
            completed = runtimeTask.IsCompleted;
            return true;
        }

        if (fallbackDefinition == null)
            return false;

        title = fallbackDefinition.Title;
        description = fallbackDefinition.Description;
        noteColor = fallbackDefinition.NoteColor;
        completed = false;
        return true;
    }

    private IEnumerator PlayStoryTodoPresentation(
        TodoStickyNoteView sticky,
        TodoTaskDefinitionSO taskToComplete,
        string taskIdToComplete,
        TodoTaskDefinitionSO taskToAdd,
        Action<bool> completed)
    {
        bool changedAny = false;
        string completedDefinitionTaskId = taskToComplete != null ? taskToComplete.TaskId : string.Empty;

        if (taskToComplete != null)
        {
            bool completedTask = false;
            yield return PlayStoryCompletion(sticky, taskToComplete.TaskId, taskToComplete, result => completedTask = result);
            changedAny |= completedTask;
        }

        if (!string.IsNullOrWhiteSpace(taskIdToComplete) && taskIdToComplete != completedDefinitionTaskId)
        {
            bool completedTask = false;
            yield return PlayStoryCompletion(sticky, taskIdToComplete, null, result => completedTask = result);
            changedAny |= completedTask;
        }

        if (taskToAdd != null && ShouldAddStoryTask(taskToAdd))
        {
            TodoTaskState addedTask = null;
            using (TodoProgramAutoLauncher.SuppressAutoLaunch())
                addedTask = TodoRuntime.AddTask(taskToAdd);

            changedAny |= addedTask != null;

            if (addedTask != null)
            {
                RebuildList();
                yield return null;
                Canvas.ForceUpdateCanvases();
                yield return sticky.PlayEraseAndTypePresentation(
                    addedTask.Title,
                    addedTask.Description,
                    addedTask.NoteColor);
            }
        }

        completed?.Invoke(changedAny);
    }

    private IEnumerator PlayStoryCompletion(
        TodoStickyNoteView sticky,
        string taskId,
        TodoTaskDefinitionSO fallbackDefinition,
        Action<bool> completed)
    {
        completed?.Invoke(false);

        if (sticky == null || string.IsNullOrWhiteSpace(taskId))
            yield break;

        TodoTaskState task = TodoRuntime.FindTask(taskId);
        if (task == null && fallbackDefinition != null)
        {
            task = TodoRuntime.AddTask(fallbackDefinition, false);
            RebuildList();
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        if (task == null || task.IsCompleted)
            yield break;

        yield return sticky.PlayCompletedPresentation(task.Title, task.Description, task.NoteColor);

        bool completedTask = TodoRuntime.CompleteTaskWithoutAnimation(taskId);
        if (completedTask)
        {
            RebuildList();
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        completed?.Invoke(completedTask);
    }

    private bool TryOpenStickyNoteAsProgram(TodoTaskState task)
    {
        if (task == null || stickyNotePrefab == null || stickyNotePrefab.GetComponent<OSProgramWindow>() == null)
            return false;

        OSProgramManager manager = ResolveProgramManager();
        if (manager == null)
            return false;

        TodoStickyNoteView sticky = null;
        OSProgramWindow window = manager.OpenProgramWithDefinition(
            stickyNotePrefab.gameObject,
            stickyNotePrefab.gameObject,
            true,
            stickyNoteProgramDefinition,
            openedWindow =>
            {
                if (openedWindow == null)
                    return;

                openedWindow.name = GetStickyWindowName();
                sticky = openedWindow.GetComponent<TodoStickyNoteView>();
                if (sticky == null)
                    sticky = openedWindow.GetComponentInChildren<TodoStickyNoteView>(true);

                if (sticky == null)
                    return;

                sticky.Configure(task, null, UpdateEditableTask);
                ApplyStickySpawnPosition(sticky);
                PinFirstSpawnedStickyNoteIfNeeded(sticky);
            });

        if (window == null || sticky == null)
            return false;

        stickyNotes[task.TaskId] = sticky;
        stickyTaskIdsByWindow[window] = task.TaskId;
        SubscribeProgramManager(manager);
        return true;
    }

    private void OpenStickyNoteWithoutProgramWindow(TodoTaskState task)
    {
        RectTransform root = ResolveStickyNoteRoot();
        TodoStickyNoteView sticky = Instantiate(stickyNotePrefab, root, false);
        sticky.gameObject.SetActive(true);
        sticky.Configure(task, HandleStickyClosed, UpdateEditableTask);
        ApplyStickySpawnPosition(sticky);
        PinFirstSpawnedStickyNoteIfNeeded(sticky);
        stickyNotes[task.TaskId] = sticky;
    }

    private void PinFirstSpawnedStickyNoteIfNeeded(TodoStickyNoteView sticky)
    {
        if (pinnedFirstSpawnedStickyNote || sticky == null)
            return;

        pinnedFirstSpawnedStickyNote = true;

        SetStickyPinned(sticky, true);
    }

    private static void PinStoryStickyForPopup(TodoStickyNoteView sticky)
    {
        // A focused story popup must stay above windows that may open while the
        // Todo action is playing, such as a chat notification/window.
        SetStickyPinned(sticky, true);
    }

    private static void SetStickyPinned(TodoStickyNoteView sticky, bool pinned)
    {
        if (sticky == null)
            return;

        TodoStickyNotePin pin = sticky.GetComponent<TodoStickyNotePin>();
        if (pin == null)
            pin = sticky.GetComponentInParent<TodoStickyNotePin>(true);
        if (pin == null)
            pin = sticky.GetComponentInChildren<TodoStickyNotePin>(true);

        if (pin != null)
            pin.SetPinned(pinned);
    }

    private void BringStickyNoteToFront(TodoStickyNoteView sticky)
    {
        if (sticky == null)
            return;

        OSProgramWindow window = sticky.GetComponent<OSProgramWindow>();
        if (window == null)
            window = sticky.GetComponentInParent<OSProgramWindow>();

        if (window != null)
        {
            OSProgramManager manager = ResolveProgramManager();
            if (manager != null)
            {
                if (!window.IsOpen || !window.gameObject.activeInHierarchy)
                    window.Open();

                manager.Activate(window);
                return;
            }

            window.BringToFront();
            return;
        }

        sticky.transform.SetAsLastSibling();
        sticky.gameObject.SetActive(true);
    }

    private void HandleProgramClosed(OSProgramWindow window)
    {
        if (window != null && window == storyStickyWindow)
        {
            storyStickyWindow = null;
            storyStickyNote = null;
        }

        if (window == null || !stickyTaskIdsByWindow.TryGetValue(window, out string taskId))
            return;

        stickyTaskIdsByWindow.Remove(window);

        if (!string.IsNullOrWhiteSpace(taskId) && stickyNotes.TryGetValue(taskId, out TodoStickyNoteView sticky))
        {
            OSProgramWindow stickyWindow = FindStickyWindow(sticky);
            if (sticky == null || stickyWindow == window)
                stickyNotes.Remove(taskId);
        }
    }

    private OSProgramManager ResolveProgramManager()
    {
        if (programManager != null)
            return programManager;

        programManager = GetComponentInParent<OSProgramManager>();

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        return programManager;
    }

    private void SubscribeProgramManager(OSProgramManager manager)
    {
        if (manager == null || subscribedProgramManager == manager)
            return;

        UnsubscribeProgramManager();
        subscribedProgramManager = manager;
        subscribedProgramManager.ProgramClosed += HandleProgramClosed;
    }

    private void UnsubscribeProgramManager()
    {
        if (subscribedProgramManager == null)
            return;

        subscribedProgramManager.ProgramClosed -= HandleProgramClosed;
        subscribedProgramManager = null;
    }

    private string GetStickyWindowName()
    {
        return stickyNoteProgramDefinition != null && !string.IsNullOrWhiteSpace(stickyNoteProgramDefinition.name)
            ? stickyNoteProgramDefinition.name
            : "Todo";
    }

    private RectTransform ResolveStickyNoteRoot()
    {
        if (stickyNoteRoot != null)
            return stickyNoteRoot;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            RectTransform foundRoot = FindChildRectTransform(canvas.transform, DefaultStickyNoteRootName);
            if (foundRoot != null)
                return foundRoot;

            return canvas.transform as RectTransform;
        }

        return transform.parent as RectTransform;
    }

    private static RectTransform FindChildRectTransform(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        if (root.name == targetName)
            return root as RectTransform;

        for (int i = 0; i < root.childCount; i++)
        {
            RectTransform result = FindChildRectTransform(root.GetChild(i), targetName);
            if (result != null)
                return result;
        }

        return null;
    }

    private void ApplyStickySpawnPosition(TodoStickyNoteView sticky)
    {
        RectTransform rectTransform = sticky != null ? sticky.GetComponent<RectTransform>() : null;
        if (rectTransform == null)
            return;

        rectTransform.anchoredPosition += stickySpawnOffset * stickySpawnCount;
        stickySpawnCount++;
    }

    private static bool ShouldAddStoryTask(TodoTaskDefinitionSO taskToAdd)
    {
        if (taskToAdd == null)
            return false;

        string taskId = taskToAdd.TaskId;
        if (string.IsNullOrWhiteSpace(taskId))
            return true;

        return TodoRuntime.FindTask(taskId) == null;
    }

    private static bool ExecuteStoryTodoActionWithoutPresentation(
        TodoTaskDefinitionSO taskToComplete,
        string taskIdToComplete,
        TodoTaskDefinitionSO taskToAdd)
    {
        bool changedAny = false;
        string completedDefinitionTaskId = taskToComplete != null ? taskToComplete.TaskId : string.Empty;

        if (taskToComplete != null)
        {
            TodoTaskState task = TodoRuntime.FindTask(taskToComplete.TaskId);
            if (task == null)
                task = TodoRuntime.AddTask(taskToComplete, false);

            if (task != null)
                changedAny |= TodoRuntime.CompleteTaskWithoutAnimation(taskToComplete.TaskId);
        }

        if (!string.IsNullOrWhiteSpace(taskIdToComplete) && taskIdToComplete != completedDefinitionTaskId)
            changedAny |= TodoRuntime.CompleteTaskWithoutAnimation(taskIdToComplete);

        if (taskToAdd != null && ShouldAddStoryTask(taskToAdd))
        {
            using (TodoProgramAutoLauncher.SuppressAutoLaunch())
                changedAny |= TodoRuntime.AddTask(taskToAdd) != null;
        }

        return changedAny;
    }

    private MonitorOSInteractionController ResolveMonitorFocusController()
    {
        MonitorOSInteractionController controller = GetComponentInParent<MonitorOSInteractionController>();
        if (controller != null && controller.IsInOSMode)
            return controller;

        MonitorOSInteractionController[] controllers = FindObjectsByType<MonitorOSInteractionController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null && controllers[i].IsInOSMode)
                return controllers[i];
        }

        return null;
    }

    private readonly struct PendingItemAnimation
    {
        public PendingItemAnimation(TodoListItemView item, bool playAdded)
        {
            Item = item;
            PlayAdded = playAdded;
        }

        public TodoListItemView Item { get; }
        public bool PlayAdded { get; }
    }
}
