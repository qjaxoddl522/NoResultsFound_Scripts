using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class FileExplorerController : MonoBehaviour, IOSProgramWindowSaveState
{
    [SerializeField] private OSFolderSO rootFolder;
    [SerializeField] private Transform itemRoot;
    [SerializeField] private FileExplorerItemView itemPrefab;
    [SerializeField] private TMP_Text pathText;
    [SerializeField] private TMP_Text emptyText;
    [FormerlySerializedAs("upButton")]
    [SerializeField] private Button backButton;
    [FormerlySerializedAs("frontButton")]
    [SerializeField] private Button fowardButton;
    [SerializeField] private OSFileNodeOpener nodeOpener;
    [SerializeField] private OSFolderPasswordPrompt passwordPrompt;
    [SerializeField] private OSFolderUnlockState unlockState;
    [SerializeField] private bool enableMouseHistoryButtons = true;
    [SerializeField] private float fileListRevealDelay = 0.18f;
    [Header("Root Sections")]
    [SerializeField] private bool useRootSections;
    [SerializeField] private FileExplorerRootSectionsView rootSectionsView;

    private readonly List<FileExplorerItemView> spawnedItems = new List<FileExplorerItemView>();
    private readonly List<OSFileNodeSO> runtimeDisplayNodes = new List<OSFileNodeSO>();
    private readonly List<OSFileNodeSO> resolvedDisplayNodes = new List<OSFileNodeSO>();
    private readonly List<OSFileNodeSO> resolvedRootInternalNodes = new List<OSFileNodeSO>();
    private readonly List<OSFileNodeSO> resolvedUsbMountNodes = new List<OSFileNodeSO>();
    private readonly List<OSFolderSO> currentPath = new List<OSFolderSO>();
    private readonly List<OSFileNodeSO> displayNameSubscriptions = new List<OSFileNodeSO>();
    private readonly Dictionary<OSFileNodeSO, string> displayNamesByNode = new Dictionary<OSFileNodeSO, string>();
    private readonly Dictionary<OSFileNodeSO, LocalizedString.ChangeHandler> displayNameHandlersByNode =
        new Dictionary<OSFileNodeSO, LocalizedString.ChangeHandler>();
    private readonly List<List<OSFolderSO>> backHistory = new List<List<OSFolderSO>>();
    private readonly List<List<OSFolderSO>> frontHistory = new List<List<OSFolderSO>>();
    private FileExplorerItemView selectedItem;
    private OSFolderSO currentFolder;
    private OSProgramWindow programWindow;
    private OSProgramManager programManager;
    private OSFileNodeSO windowTitleSource;
    private Coroutine localeRefreshRoutine;
    private Coroutine itemRevealRoutine;
    public string SaveStateKey => "program.file-explorer";

    private void Awake()
    {
        CacheReferences();
        BindButtons();
        OpenRoot();
    }

    private void OnEnable()
    {
        CacheReferences();
        BindButtons();
        SavedPhotoRuntime.Changed -= HandleSavedPhotoRuntimeChanged;
        SavedPhotoRuntime.Changed += HandleSavedPhotoRuntimeChanged;
        OSDownloadRuntime.Changed -= HandleDownloadRuntimeChanged;
        OSDownloadRuntime.Changed += HandleDownloadRuntimeChanged;
        UsbMountRuntime.Changed -= HandleUsbMountRuntimeChanged;
        UsbMountRuntime.Changed += HandleUsbMountRuntimeChanged;
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

        if (currentFolder == null)
            OpenRoot();
        else
            Refresh();
    }

    private void OnDisable()
    {
        SavedPhotoRuntime.Changed -= HandleSavedPhotoRuntimeChanged;
        OSDownloadRuntime.Changed -= HandleDownloadRuntimeChanged;
        UsbMountRuntime.Changed -= HandleUsbMountRuntimeChanged;
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

        if (localeRefreshRoutine != null)
        {
            StopCoroutine(localeRefreshRoutine);
            localeRefreshRoutine = null;
        }

        StopItemRevealRoutine();
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        SavedPhotoRuntime.Changed -= HandleSavedPhotoRuntimeChanged;
        OSDownloadRuntime.Changed -= HandleDownloadRuntimeChanged;
        UsbMountRuntime.Changed -= HandleUsbMountRuntimeChanged;
        ReleaseDisplayNameSubscriptions();
        ReleaseWindowTitleSource();

        if (backButton != null)
            backButton.onClick.RemoveListener(GoBack);

        if (fowardButton != null)
            fowardButton.onClick.RemoveListener(GoForward);

        StopItemRevealRoutine();
    }

    private void Update()
    {
        if (!enableMouseHistoryButtons || !IsFocusedFileExplorer())
            return;

        if (Input.GetKeyDown(KeyCode.Mouse3))
            GoBack();
        else if (Input.GetKeyDown(KeyCode.Mouse4))
            GoForward();
    }

    public void OpenRoot()
    {
        backHistory.Clear();
        frontHistory.Clear();
        currentPath.Clear();

        if (rootFolder != null)
            currentPath.Add(rootFolder);

        currentFolder = rootFolder;
        Refresh();
    }

    public void OpenFolderAsRoot(OSFolderSO folder)
    {
        backHistory.Clear();
        frontHistory.Clear();
        currentPath.Clear();

        rootFolder = folder;

        if (rootFolder != null)
            currentPath.Add(rootFolder);

        currentFolder = rootFolder;
        Refresh();
    }

    public void SetWindowTitleSource(OSFileNodeSO source)
    {
        if (windowTitleSource == source)
        {
            UpdateWindowTitle();
            return;
        }

        ReleaseWindowTitleSource();
        windowTitleSource = source;

        if (windowTitleSource != null)
            windowTitleSource.RegisterDisplayNameChanged(HandleWindowTitleSourceChanged);

        UpdateWindowTitle();
    }

    public void GoUp()
    {
        GoBack();
    }

    public void GoBack()
    {
        if (backHistory.Count == 0)
            return;

        PushCurrentPath(frontHistory);
        RestoreLastPath(backHistory);
        Refresh();
    }

    public void GoForward()
    {
        if (frontHistory.Count == 0)
            return;

        PushCurrentPath(backHistory);
        RestoreLastPath(frontHistory);
        Refresh();
    }

    public string CaptureWindowStateJson()
    {
        OSFileExplorerWindowSnapshot snapshot = new OSFileExplorerWindowSnapshot
        {
            current = ExportPath(currentPath)
        };

        for (int i = 0; i < backHistory.Count; i++)
            snapshot.backHistory.Add(ExportPath(backHistory[i]));
        for (int i = 0; i < frontHistory.Count; i++)
            snapshot.forwardHistory.Add(ExportPath(frontHistory[i]));
        return JsonUtility.ToJson(snapshot);
    }

    public void RestoreWindowStateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        OSFileExplorerWindowSnapshot snapshot = JsonUtility.FromJson<OSFileExplorerWindowSnapshot>(json);
        if (snapshot == null)
            return;

        List<OSFolderSO> restoredCurrent = ImportPath(snapshot.current);
        if (restoredCurrent.Count == 0)
        {
            OpenRoot();
            return;
        }

        currentPath.Clear();
        currentPath.AddRange(restoredCurrent);
        rootFolder = currentPath[0];
        currentFolder = currentPath[currentPath.Count - 1];
        backHistory.Clear();
        frontHistory.Clear();
        ImportHistory(snapshot.backHistory, backHistory);
        ImportHistory(snapshot.forwardHistory, frontHistory);
        Refresh();
    }

    private static OSFolderPathSnapshot ExportPath(IReadOnlyList<OSFolderSO> path)
    {
        OSFolderPathSnapshot snapshot = new OSFolderPathSnapshot();
        if (path == null)
            return snapshot;

        for (int i = 0; i < path.Count; i++)
        {
            OSFolderSO folder = path[i];
            if (folder != null && !string.IsNullOrWhiteSpace(folder.SaveId))
                snapshot.folderIds.Add(folder.SaveId);
        }
        return snapshot;
    }

    private static List<OSFolderSO> ImportPath(OSFolderPathSnapshot snapshot)
    {
        List<OSFolderSO> path = new List<OSFolderSO>();
        if (snapshot == null || snapshot.folderIds == null)
            return path;

        for (int i = 0; i < snapshot.folderIds.Count; i++)
        {
            OSFolderSO folder = OSFileNodeSO.FindBySaveId(snapshot.folderIds[i]) as OSFolderSO;
            if (folder == null)
                return new List<OSFolderSO>();
            path.Add(folder);
        }
        return path;
    }

    private static void ImportHistory(
        List<OSFolderPathSnapshot> snapshots,
        List<List<OSFolderSO>> history)
    {
        if (snapshots == null)
            return;

        for (int i = 0; i < snapshots.Count; i++)
        {
            List<OSFolderSO> path = ImportPath(snapshots[i]);
            if (path.Count > 0)
                history.Add(path);
        }
    }

    private void OpenFolder(OSFolderSO folder)
    {
        if (folder == null)
            return;

        PushCurrentPath(backHistory);
        frontHistory.Clear();
        currentPath.Add(folder);

        currentFolder = folder;
        Refresh();
    }

    private void TryOpenFolder(OSFolderSO folder)
    {
        if (folder == null)
            return;

        if (RansomwareRuntime.IsInfected)
        {
            RansomwareController.ShowBlockedFileAlert(OSFileIconCatalog.ResolveDefaultFolderIcon(folder.Icon));
            return;
        }

        OSFolderLockSO lockDefinition = folder.LockDefinition;
        if (lockDefinition == null || IsFolderUnlocked(lockDefinition))
        {
            OpenFolder(folder);
            return;
        }

        ResolvePasswordPrompt();

        if (passwordPrompt == null)
        {
            Debug.LogWarning($"Could not open locked folder '{folder.DisplayName}' because OSFolderPasswordPrompt is missing.", this);
            return;
        }

        bool promptOpened = passwordPrompt.Open(
            lockDefinition,
            () =>
            {
                MarkFolderUnlocked(lockDefinition);
                OpenFolder(folder);
            });

        if (!promptOpened)
            Debug.LogWarning($"Could not open locked folder '{folder.DisplayName}' because the password prompt is not configured.", this);
    }

    private void Refresh()
    {
        ClearItems();

        bool hasFolder = currentFolder != null;
        bool useSectionLayout = ShouldUseRootSections();
        IReadOnlyList<OSFileNodeSO> children = hasFolder && !useSectionLayout ? ResolveCurrentChildren() : null;
        if (hasFolder && useSectionLayout)
            ResolveCurrentRootSections();

        bool hasChildren = useSectionLayout
            ? HasAnyNodes(resolvedRootInternalNodes) || HasAnyNodes(resolvedUsbMountNodes)
            : children != null && children.Count > 0;

        RefreshDisplayNameSubscriptions();
        UpdatePathText();
        ApplyRootSectionVisibility(useSectionLayout);

        if (emptyText != null)
            emptyText.gameObject.SetActive(!hasChildren);

        if (backButton != null)
            backButton.interactable = backHistory.Count > 0;

        if (fowardButton != null)
            fowardButton.interactable = frontHistory.Count > 0;

        if (useSectionLayout)
        {
            ScheduleRootSectionsRender(
                new List<OSFileNodeSO>(resolvedRootInternalNodes),
                new List<OSFileNodeSO>(resolvedUsbMountNodes));

            return;
        }

        if (!hasChildren || itemRoot == null || itemPrefab == null)
            return;

        ScheduleItemRender(new List<OSFileNodeSO>(children), itemRoot);
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (!isActiveAndEnabled)
            return;

        RefreshLocalizedText();

        RefreshLocalizedTextDeferred();
    }

    private void HandleSavedPhotoRuntimeChanged()
    {
        if (currentFolder != null && currentFolder.UseSavedPhotoRuntimeChildren)
            Refresh();
    }

    private void HandleDownloadRuntimeChanged()
    {
        if (currentFolder != null && currentFolder.UseDownloadedRuntimeChildren)
            Refresh();
    }

    private void HandleUsbMountRuntimeChanged()
    {
        if (currentFolder != null)
            Refresh();
    }

    public void RefreshLocalizedText()
    {
        CachePathDisplayNames();
        UpdatePathText();

        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
                spawnedItems[i].RefreshDisplayName();
        }
    }

    private IEnumerator RefreshLocalizedTextNextFrame()
    {
        yield return null;
        localeRefreshRoutine = null;
        RefreshLocalizedText();
    }

    private void RefreshLocalizedTextDeferred()
    {
        if (!isActiveAndEnabled)
            return;

        if (localeRefreshRoutine != null)
            StopCoroutine(localeRefreshRoutine);

        localeRefreshRoutine = StartCoroutine(RefreshLocalizedTextNextFrame());
    }

    private void SelectNode(FileExplorerItemView item, OSFileNodeSO node)
    {
        if (selectedItem != null && selectedItem != item)
            selectedItem.SetSelected(false);

        selectedItem = item;

        if (selectedItem != null)
            selectedItem.SetSelected(true);
    }

    private void OpenNode(OSFileNodeSO node)
    {
        if (node == null)
            return;

        switch (node.Kind)
        {
            case OSFileNodeKind.Folder:
                TryOpenFolder(node as OSFolderSO);
                break;
            case OSFileNodeKind.Program:
            case OSFileNodeKind.Document:
            case OSFileNodeKind.Photo:
                OpenFileNode(node);
                break;
        }
    }

    private void OpenFileNode(OSFileNodeSO node)
    {
        ResolveNodeOpener();

        if (nodeOpener == null)
        {
            Debug.LogWarning("File Explorer could not find OSFileNodeOpener.", this);
            return;
        }

        nodeOpener.OpenNode(node);
    }

    private string BuildPath()
    {
        if (currentFolder == null)
            return string.Empty;

        List<string> parts = new List<string>();
        for (int i = 0; i < currentPath.Count; i++)
        {
            OSFolderSO folder = currentPath[i];
            if (folder == null)
                continue;

            if (ShouldUseWindowTitleForPathSegment(i, folder))
            {
                parts.Add(GetWindowTitleSourceDisplayName());
                continue;
            }

            parts.Add(displayNamesByNode.TryGetValue(folder, out string displayName)
                ? displayName
                : folder.DisplayName);
        }

        return string.Join(" / ", parts);
    }

    private bool ShouldUseWindowTitleForPathSegment(int pathIndex, OSFolderSO folder)
    {
        return pathIndex == 0
            && windowTitleSource != null
            && folder == rootFolder;
    }

    private string GetWindowTitleSourceDisplayName()
    {
        return windowTitleSource != null ? windowTitleSource.DisplayName : string.Empty;
    }

    private string GetCurrentFolderName()
    {
        return currentFolder != null ? currentFolder.DisplayName : string.Empty;
    }

    private void RefreshDisplayNameSubscriptions()
    {
        ReleaseDisplayNameSubscriptions();

        for (int i = 0; i < currentPath.Count; i++)
        {
            OSFolderSO folder = currentPath[i];
            if (folder == null)
                continue;

            displayNamesByNode[folder] = folder.DisplayName;
            LocalizedString.ChangeHandler handler = displayName => OnPathDisplayNameChanged(folder, displayName);
            displayNameHandlersByNode[folder] = handler;
            folder.RegisterDisplayNameChanged(handler);
            displayNameSubscriptions.Add(folder);
        }
    }

    private void ReleaseDisplayNameSubscriptions()
    {
        for (int i = 0; i < displayNameSubscriptions.Count; i++)
        {
            OSFileNodeSO node = displayNameSubscriptions[i];
            if (node != null && displayNameHandlersByNode.TryGetValue(node, out LocalizedString.ChangeHandler handler))
                node.UnregisterDisplayNameChanged(handler);
        }

        displayNameSubscriptions.Clear();
        displayNameHandlersByNode.Clear();
        displayNamesByNode.Clear();
    }

    private void OnPathDisplayNameChanged(OSFileNodeSO node, string displayName)
    {
        if (node != null)
            displayNamesByNode[node] = displayName ?? string.Empty;

        UpdatePathText();
        RefreshLocalizedTextDeferred();
    }

    private void UpdatePathText()
    {
        if (pathText != null)
            pathText.text = BuildPath();

        UpdateWindowTitle();
    }

    private void CachePathDisplayNames()
    {
        for (int i = 0; i < currentPath.Count; i++)
        {
            OSFolderSO folder = currentPath[i];
            if (folder != null)
                displayNamesByNode[folder] = folder.DisplayName;
        }
    }

    private void HandleWindowTitleSourceChanged(string displayName)
    {
        UpdatePathText();
    }

    private void UpdateWindowTitle()
    {
        if (programWindow == null)
            return;

        programWindow.SetStateTextOverride(GetCurrentFolderName());
    }

    private void ReleaseWindowTitleSource()
    {
        if (windowTitleSource == null)
            return;

        windowTitleSource.UnregisterDisplayNameChanged(HandleWindowTitleSourceChanged);
        windowTitleSource = null;
    }

    private void ClearItems()
    {
        StopItemRevealRoutine();

        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
                Destroy(spawnedItems[i].gameObject);
        }

        if (rootSectionsView != null)
            rootSectionsView.Clear();

        spawnedItems.Clear();
        selectedItem = null;
        resolvedDisplayNodes.Clear();
        resolvedRootInternalNodes.Clear();
        resolvedUsbMountNodes.Clear();
        ClearRuntimeDisplayNodes();
    }

    private void ScheduleItemRender(IReadOnlyList<OSFileNodeSO> nodes, Transform parent)
    {
        if (ShouldDelayItemReveal())
        {
            itemRevealRoutine = StartCoroutine(RenderItemsAfterDelay(nodes, parent));
            return;
        }

        RenderItems(nodes, parent);
    }

    private void ScheduleRootSectionsRender(
        IReadOnlyList<OSFileNodeSO> internalNodes,
        IReadOnlyList<OSFileNodeSO> usbDriveNodes)
    {
        if (rootSectionsView == null)
            return;

        if (ShouldDelayItemReveal())
        {
            itemRevealRoutine = StartCoroutine(RenderRootSectionsAfterDelay(internalNodes, usbDriveNodes));
            return;
        }

        RenderRootSections(internalNodes, usbDriveNodes);
    }

    private IEnumerator RenderItemsAfterDelay(IReadOnlyList<OSFileNodeSO> nodes, Transform parent)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, fileListRevealDelay));
        itemRevealRoutine = null;
        RenderItems(nodes, parent);
    }

    private IEnumerator RenderRootSectionsAfterDelay(
        IReadOnlyList<OSFileNodeSO> internalNodes,
        IReadOnlyList<OSFileNodeSO> usbDriveNodes)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, fileListRevealDelay));
        itemRevealRoutine = null;
        RenderRootSections(internalNodes, usbDriveNodes);
    }

    private void RenderItems(IReadOnlyList<OSFileNodeSO> nodes, Transform parent)
    {
        if (nodes == null || parent == null || itemPrefab == null)
            return;

        for (int i = 0; i < nodes.Count; i++)
        {
            OSFileNodeSO child = nodes[i];
            if (child == null)
                continue;

            FileExplorerItemView item = Instantiate(itemPrefab, parent, false);
            item.Configure(child, SelectNode, OpenNode, ResolveNodeIconOverride);
            spawnedItems.Add(item);
        }
    }

    private void RenderRootSections(
        IReadOnlyList<OSFileNodeSO> internalNodes,
        IReadOnlyList<OSFileNodeSO> usbDriveNodes)
    {
        if (rootSectionsView == null)
            return;

        rootSectionsView.Render(
            internalNodes,
            usbDriveNodes,
            itemPrefab,
            SelectNode,
            OpenNode,
            ResolveNodeIconOverride,
            spawnedItems);
    }

    private bool ShouldDelayItemReveal()
    {
        return Application.isPlaying && isActiveAndEnabled && fileListRevealDelay > 0f;
    }

    private void StopItemRevealRoutine()
    {
        if (itemRevealRoutine == null)
            return;

        StopCoroutine(itemRevealRoutine);
        itemRevealRoutine = null;
    }

    private IReadOnlyList<OSFileNodeSO> ResolveCurrentChildren()
    {
        if (currentFolder == null)
            return null;

        resolvedDisplayNodes.Clear();

        bool usesRuntimeChildren = currentFolder.UseSavedPhotoRuntimeChildren
            || currentFolder.UseDownloadedRuntimeChildren;

        if (currentFolder.UseSavedPhotoRuntimeChildren)
        {
            ClearRuntimeDisplayNodes();
            runtimeDisplayNodes.AddRange(SavedPhotoRuntime.CreateSavedPhotoNodes());
            AddUniqueDisplayNodes(runtimeDisplayNodes);
        }

        if (currentFolder.UseDownloadedRuntimeChildren)
        {
            AddUniqueDisplayNodes(OSDownloadRuntime.DownloadedNodes);
        }

        if (!usesRuntimeChildren)
        {
            AddUniqueDisplayNodes(currentFolder.Children);
        }

        UsbMountRuntime.GetVisibleNodes(currentFolder, resolvedDisplayNodes);
        return resolvedDisplayNodes;
    }

    private void ResolveCurrentRootSections()
    {
        resolvedRootInternalNodes.Clear();
        resolvedUsbMountNodes.Clear();

        if (currentFolder == null || rootSectionsView == null)
            return;

        AddUniqueNodes(resolvedRootInternalNodes, currentFolder.Children);
        UsbMountRuntime.GetVisibleNodes(currentFolder, resolvedUsbMountNodes);
    }

    private void ClearRuntimeDisplayNodes()
    {
        for (int i = 0; i < runtimeDisplayNodes.Count; i++)
        {
            OSFileNodeSO node = runtimeDisplayNodes[i];
            if (node == null)
                continue;

            if (Application.isPlaying)
                Destroy(node);
            else
                DestroyImmediate(node);
        }

        runtimeDisplayNodes.Clear();
    }

    private void AddUniqueDisplayNodes(IReadOnlyList<OSFileNodeSO> nodes)
    {
        if (nodes == null)
            return;

        for (int i = 0; i < nodes.Count; i++)
        {
            OSFileNodeSO node = nodes[i];
            if (node != null && !resolvedDisplayNodes.Contains(node))
                resolvedDisplayNodes.Add(node);
        }
    }

    private bool ShouldUseRootSections()
    {
        return useRootSections
            && rootSectionsView != null
            && currentFolder != null
            && currentFolder == rootFolder;
    }

    private void ApplyRootSectionVisibility(bool useSectionLayout)
    {
        if (itemRoot != null)
            itemRoot.gameObject.SetActive(!useSectionLayout);

        if (rootSectionsView != null)
            rootSectionsView.SetLayoutActive(useSectionLayout);
    }

    private static void AddUniqueNodes(List<OSFileNodeSO> target, IReadOnlyList<OSFileNodeSO> nodes)
    {
        if (target == null || nodes == null)
            return;

        for (int i = 0; i < nodes.Count; i++)
        {
            OSFileNodeSO node = nodes[i];
            if (node != null && !target.Contains(node))
                target.Add(node);
        }
    }

    private static bool HasAnyNodes(IReadOnlyList<OSFileNodeSO> nodes)
    {
        if (nodes == null)
            return false;

        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] != null)
                return true;
        }

        return false;
    }

    private void BindButtons()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(GoBack);
            backButton.onClick.AddListener(GoBack);
        }

        if (fowardButton != null)
        {
            fowardButton.onClick.RemoveListener(GoForward);
            fowardButton.onClick.AddListener(GoForward);
        }
    }

    private void CacheReferences()
    {
        if (itemRoot == null)
            itemRoot = FindChildByName(transform, "ItemRoot");

        if (pathText == null)
            pathText = FindChildByName(transform, "PathText")?.GetComponent<TMP_Text>();

        if (emptyText == null)
            emptyText = FindChildByName(transform, "EmptyText")?.GetComponent<TMP_Text>();

        if (rootSectionsView == null)
            rootSectionsView = FindChildByName(transform, "RootSectionsView")?.GetComponent<FileExplorerRootSectionsView>();

        if (backButton == null)
            backButton = FindChildByName(transform, "BackButton")?.GetComponent<Button>();

        if (fowardButton == null)
            fowardButton = FindChildByName(transform, "FowardButton")?.GetComponent<Button>();

        if (fowardButton == null)
            fowardButton = FindChildByName(transform, "ForwardButton")?.GetComponent<Button>();

        if (fowardButton == null)
            fowardButton = FindChildByName(transform, "FrontButton")?.GetComponent<Button>();

        ResolvePasswordPrompt();
        ResolveNodeOpener();

        if (programWindow == null)
            programWindow = GetComponentInParent<OSProgramWindow>(true);
    }

    private bool IsFocusedFileExplorer()
    {
        if (programWindow == null)
            programWindow = GetComponentInParent<OSProgramWindow>(true);

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        return programWindow == null || programManager == null || programManager.FocusedWindow == programWindow;
    }

    private bool IsFolderUnlocked(OSFolderLockSO lockDefinition)
    {
        if (lockDefinition == null)
            return true;

        return unlockState != null
            ? unlockState.IsUnlocked(lockDefinition.LockId)
            : OSFolderUnlockState.IsFolderUnlocked(lockDefinition.LockId);
    }

    private Sprite ResolveNodeIconOverride(OSFileNodeSO node)
    {
        OSFolderSO folder = node as OSFolderSO;
        if (folder == null)
            return null;

        Sprite defaultFolderIcon = folder.Icon != null
            ? folder.Icon
            : OSFileIconCatalog.ResolveDefaultFolderIcon();
        if (!folder.HasLock || IsFolderUnlocked(folder.LockDefinition))
            return defaultFolderIcon;

        return OSFileIconCatalog.ResolveLockedFolderIcon(defaultFolderIcon);
    }

    private void MarkFolderUnlocked(OSFolderLockSO lockDefinition)
    {
        if (lockDefinition == null)
            return;

        if (unlockState != null)
        {
            unlockState.MarkUnlocked(lockDefinition.LockId);
            return;
        }

        OSFolderUnlockState.MarkFolderUnlocked(lockDefinition.LockId);
    }

    private void PushCurrentPath(List<List<OSFolderSO>> targetHistory)
    {
        if (currentPath.Count == 0)
            return;

        targetHistory.Add(new List<OSFolderSO>(currentPath));
    }

    private void RestoreLastPath(List<List<OSFolderSO>> sourceHistory)
    {
        if (sourceHistory.Count == 0)
            return;

        List<OSFolderSO> restoredPath = sourceHistory[sourceHistory.Count - 1];
        sourceHistory.RemoveAt(sourceHistory.Count - 1);

        currentPath.Clear();
        currentPath.AddRange(restoredPath);
        currentFolder = currentPath.Count > 0 ? currentPath[currentPath.Count - 1] : null;
    }

    private void ResolveNodeOpener()
    {
        if (nodeOpener == null)
            nodeOpener = GetComponentInParent<OSFileNodeOpener>();

        if (nodeOpener == null)
            nodeOpener = FindFirstObjectByType<OSFileNodeOpener>();
    }

    private void ResolvePasswordPrompt()
    {
        if (passwordPrompt == null)
            passwordPrompt = GetComponentInChildren<OSFolderPasswordPrompt>(true);

        if (passwordPrompt == null)
            passwordPrompt = GetComponentInParent<OSFolderPasswordPrompt>(true);

        if (unlockState == null)
            unlockState = GetComponentInParent<OSFolderUnlockState>(true);

        if (unlockState == null)
            unlockState = FindFirstObjectByType<OSFolderUnlockState>();
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
