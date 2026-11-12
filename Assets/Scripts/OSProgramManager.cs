using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using Object = UnityEngine.Object;

public class OSProgramManager : MonoBehaviour
{
    private const string StandaloneOSSceneName = "OS";

    [SerializeField] private Transform programRoot;
    [SerializeField] private bool allowMultipleInstancesOfSameProgram;
    [SerializeField] private bool bringOpenedProgramToFront = true;
    [SerializeField] private bool cascadeNewWindows = true;
    [SerializeField] private Vector2 cascadeOffset = new Vector2(36f, -36f);
    [SerializeField] private Vector2 cascadeWrapOffset = new Vector2(18f, -18f);
    [SerializeField] private OSProgramDefinition[] startupPrograms = Array.Empty<OSProgramDefinition>();

    [Header("Progress Variant Transition")]
    [SerializeField] private GameObject progressVariantLoadingPrefab;
    [SerializeField, Min(0f)] private float progressVariantLoadingDuration = 1.5f;

    private readonly List<OSProgramWindow> openedPrograms = new List<OSProgramWindow>();
    private readonly Dictionary<Object, OSProgramWindow> singleInstances = new Dictionary<Object, OSProgramWindow>();
    private readonly List<IOSProgramMinimizeTargetProvider> minimizeTargetProviders = new List<IOSProgramMinimizeTargetProvider>();
    private readonly Dictionary<OSProgramWindow, Coroutine> progressVariantTransitions =
        new Dictionary<OSProgramWindow, Coroutine>();
    private readonly Dictionary<OSProgramDefinition, OSProgramWindowSnapshot>
        suspendedProgramVariantSnapshots =
            new Dictionary<OSProgramDefinition, OSProgramWindowSnapshot>();
    private readonly Dictionary<OSProgramDefinition, Action<OSProgramWindow>>
        suspendedProgramVariantReturnConfigurations =
            new Dictionary<OSProgramDefinition, Action<OSProgramWindow>>();
    private OSProgramWindow focusedWindow;
    private StoryFlagStore subscribedFlagStore;
    private int cascadeWrapCount;
    private bool suppressStartupPrograms;

    public event Action<OSProgramWindow> ProgramOpened;
    public event Action<OSProgramWindow> ProgramFocused;
    public event Action<OSProgramWindow> ProgramClosed;
    public event Action<OSProgramWindow> ProgramMinimized;
    public event Action<OSProgramWindow> ProgramRestored;

    public IReadOnlyList<OSProgramWindow> OpenedPrograms => openedPrograms;
    public OSProgramWindow FocusedWindow => focusedWindow;

    public void SuppressStartupPrograms()
    {
        suppressStartupPrograms = true;
    }

    private void Start()
    {
        SubscribeStoryFlags();

        if (IsStandaloneOSScene() || suppressStartupPrograms)
            return;

        for (int i = 0; i < startupPrograms.Length; i++)
        {
            OSProgramDefinition program = startupPrograms[i];
            if (program != null)
                OpenProgram(program);
        }
    }

    private void OnDestroy()
    {
        UnsubscribeStoryFlags();
    }

    private bool IsStandaloneOSScene()
    {
        return gameObject.scene.IsValid()
               && string.Equals(
                   gameObject.scene.name,
                   StandaloneOSSceneName,
                   StringComparison.Ordinal);
    }

    public OSProgramWindow OpenProgram(GameObject programPrefab)
    {
        return OpenProgram(programPrefab, programPrefab, allowMultipleInstancesOfSameProgram);
    }

    public OSProgramWindow OpenProgram(GameObject programPrefab, bool allowMultipleInstances)
    {
        return OpenProgram(programPrefab, programPrefab, allowMultipleInstances);
    }

    public OSProgramWindow OpenProgram(
        GameObject programPrefab,
        bool allowMultipleInstances,
        Action<OSProgramWindow> configureBeforeOpen)
    {
        return OpenProgram(programPrefab, programPrefab, allowMultipleInstances, null, configureBeforeOpen);
    }

    public OSProgramWindow OpenProgramWithDefinition(
        GameObject programPrefab,
        Object programKey,
        bool allowMultipleInstances,
        OSProgramDefinition programDefinition,
        Action<OSProgramWindow> configureBeforeOpen)
    {
        return OpenProgram(programPrefab, programKey, allowMultipleInstances, programDefinition, configureBeforeOpen);
    }

    public OSProgramWindow OpenProgramSilently(OSProgramDefinition program)
    {
        if (program == null)
        {
            Debug.LogError("Cannot open program because the program definition is missing.", this);
            return null;
        }

        return OpenProgram(program.ProgramPrefab, program, program.AllowMultipleInstances, program, null, false);
    }

    public OSProgramWindow OpenProgramSilently(OSProgramDefinition program, bool allowMultipleInstances)
    {
        if (program == null)
        {
            Debug.LogError("Cannot open program because the program definition is missing.", this);
            return null;
        }

        return OpenProgram(program.ProgramPrefab, program, allowMultipleInstances, program, null, false);
    }

    public OSProgramWindow OpenProgramSilently(
        OSProgramDefinition program,
        bool allowMultipleInstances,
        Action<OSProgramWindow> configureBeforeOpen)
    {
        if (program == null)
        {
            Debug.LogError("Cannot open program because the program definition is missing.", this);
            return null;
        }

        return OpenProgram(program.ProgramPrefab, program, allowMultipleInstances, program, configureBeforeOpen, false);
    }

    public OSProgramWindow OpenProgram(OSProgramDefinition program)
    {
        if (program == null)
        {
            Debug.LogError("Cannot open program because the program definition is missing.", this);
            return null;
        }

        return OpenProgram(program.ProgramPrefab, program, program.AllowMultipleInstances, program);
    }

    public OSProgramWindow OpenProgram(OSProgramDefinition program, bool allowMultipleInstances)
    {
        if (program == null)
        {
            Debug.LogError("Cannot open program because the program definition is missing.", this);
            return null;
        }

        return OpenProgram(program.ProgramPrefab, program, allowMultipleInstances, program);
    }

    public OSProgramWindow OpenProgram(
        OSProgramDefinition program,
        bool allowMultipleInstances,
        Action<OSProgramWindow> configureBeforeOpen)
    {
        if (program == null)
        {
            Debug.LogError("Cannot open program because the program definition is missing.", this);
            return null;
        }

        return OpenProgram(program.ProgramPrefab, program, allowMultipleInstances, program, configureBeforeOpen);
    }

    public bool TryGetProgramWindow(OSProgramDefinition program, out OSProgramWindow window)
    {
        window = null;

        if (program == null)
            return false;

        if (!singleInstances.TryGetValue(program, out window) || window == null)
        {
            singleInstances.Remove(program);
            window = null;
            return false;
        }

        return true;
    }

    public OSProgramWindow OpenHistoricalVariantInPlace(
        OSProgramWindow currentWindow,
        GameObject historicalPrefab,
        Action<OSProgramWindow> configureHistoricalWindow = null,
        Action<OSProgramWindow> configureReturnedWindow = null)
    {
        OSProgramDefinition program = currentWindow != null
            ? currentWindow.ProgramDefinition
            : null;
        if (currentWindow == null
            || historicalPrefab == null
            || program == null
            || !openedPrograms.Contains(currentWindow))
        {
            return null;
        }

        if (currentWindow.SourcePrefab == historicalPrefab)
        {
            configureHistoricalWindow?.Invoke(currentWindow);
            Activate(currentWindow);
            return currentWindow;
        }

        suspendedProgramVariantSnapshots[program] =
            currentWindow.ExportWindowSnapshot(program.SaveId);
        if (configureReturnedWindow != null)
        {
            suspendedProgramVariantReturnConfigurations[program] =
                configureReturnedWindow;
        }
        else
        {
            suspendedProgramVariantReturnConfigurations.Remove(program);
        }

        return ReplaceOpenedProgramVariant(
            currentWindow,
            historicalPrefab,
            program,
            program,
            true,
            configureHistoricalWindow,
            true);
    }

    public OSProgramWindow ReturnToCurrentProgramVariant(OSProgramWindow historicalWindow)
    {
        OSProgramDefinition program = historicalWindow != null
            ? historicalWindow.ProgramDefinition
            : null;
        if (historicalWindow == null
            || program == null
            || program.ProgramPrefab == null
            || !openedPrograms.Contains(historicalWindow))
        {
            return null;
        }

        return ReplaceOpenedProgramVariant(
            historicalWindow,
            program.ProgramPrefab,
            program,
            program,
            true,
            null,
            true);
    }

    public OSComputerStateSnapshot ExportComputerState()
    {
        OSComputerStateSnapshot snapshot = new OSComputerStateSnapshot();
        List<OSProgramWindow> windows = GetOpenWindowsInSiblingOrder();

        for (int i = 0; i < windows.Count; i++)
        {
            OSProgramWindow window = windows[i];
            OSProgramDefinition program = window != null ? window.ProgramDefinition : null;
            string saveId = program != null ? program.SaveId : string.Empty;
            if (string.IsNullOrWhiteSpace(saveId))
                continue;

            if (IsUnsavedProgramWindow(window))
                continue;

            if (window == focusedWindow)
                snapshot.focusedWindowIndex = snapshot.windows.Count;

            OSProgramWindowSnapshot windowSnapshot = window.ExportWindowSnapshot(saveId);
            if (program != null
                && window.SourcePrefab != program.ProgramPrefab
                && suspendedProgramVariantSnapshots.TryGetValue(
                    program,
                    out OSProgramWindowSnapshot suspendedSnapshot))
            {
                CopyWindowGeometry(windowSnapshot, suspendedSnapshot);
                suspendedSnapshot.programSaveId = saveId;
                windowSnapshot = suspendedSnapshot;
            }

            snapshot.windows.Add(windowSnapshot);
        }

        snapshot.programs = ExportProgramRuntimeState();
        return snapshot;
    }

    private static bool IsUnsavedProgramWindow(OSProgramWindow window)
    {
        if (window == null)
            return true;

        // 이미지 뷰어는 런타임 이미지 목록을 표시하는 보조 창이다.
        // 목록을 별도로 직렬화하지 않으므로 빈 창으로 복원되지 않게 제외한다.
        if (window.GetComponentInChildren<ImageViewerController>(true) != null)
            return true;

        return false;
    }

    private static void CopyWindowGeometry(
        OSProgramWindowSnapshot source,
        OSProgramWindowSnapshot destination)
    {
        if (source == null || destination == null)
            return;

        destination.anchoredPosition = source.anchoredPosition;
        destination.sizeDelta = source.sizeDelta;
        destination.maximized = source.maximized;
        destination.minimized = source.minimized;
        destination.hasNormalGeometry = source.hasNormalGeometry;
        destination.normalAnchoredPosition = source.normalAnchoredPosition;
        destination.normalSizeDelta = source.normalSizeDelta;
    }

    public void ImportComputerState(OSComputerStateSnapshot snapshot)
    {
        MusicPlayerRuntime.PrepareForComputerRestore();
        ClearProgramInstancesForRestore();

        if (snapshot == null)
            return;

        List<OSProgramWindow> restoredWindows = new List<OSProgramWindow>();

        if (snapshot.windows != null)
        {
            for (int i = 0; i < snapshot.windows.Count; i++)
            {
                OSProgramWindowSnapshot windowSnapshot = snapshot.windows[i];
                OSProgramDefinition program = OSProgramDefinition.FindBySaveId(
                    windowSnapshot != null ? windowSnapshot.programSaveId : null);
                if (program == null)
                    continue;

                OSProgramWindow window = OpenProgramSilently(program, program.AllowMultipleInstances);
                if (window == null)
                    continue;

                window.ImportWindowSnapshot(windowSnapshot);
                restoredWindows.Add(window);
            }
        }

        for (int i = 0; i < restoredWindows.Count; i++)
        {
            if (restoredWindows[i] != null)
                restoredWindows[i].transform.SetSiblingIndex(i);
        }

        focusedWindow = null;
        int focusedIndex = snapshot.focusedWindowIndex;
        if (focusedIndex >= 0 && focusedIndex < restoredWindows.Count)
        {
            OSProgramWindow restoredFocus = restoredWindows[focusedIndex];
            if (restoredFocus != null && !restoredFocus.IsMinimized)
                BringToFront(restoredFocus);
        }

        if (focusedWindow == null)
            ProgramFocused?.Invoke(null);

        ImportProgramRuntimeState(snapshot.programs);
    }

    private static OSProgramRuntimeSnapshot ExportProgramRuntimeState()
    {
        OSProgramRuntimeSnapshot snapshot = new OSProgramRuntimeSnapshot();
        OSProgramIcon[] icons = FindAllProgramIcons();

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];
            if (icon == null || string.IsNullOrWhiteSpace(icon.SaveId))
                continue;

            snapshot.icons.Add(icon.ExportSnapshot());
        }

        OrgChartBoard[] orgCharts = FindAllOrgChartBoards();
        for (int i = 0; i < orgCharts.Length; i++)
        {
            OrgChartBoard orgChart = orgCharts[i];
            if (orgChart == null
                || orgChart.IsReadOnlyCompletedView
                || string.IsNullOrWhiteSpace(orgChart.SaveId))
            {
                continue;
            }

            snapshot.orgCharts.Add(orgChart.ExportSnapshot());
        }

        snapshot.music = MusicPlayerRuntime.ExportSnapshot();

        return snapshot;
    }

    private void ImportProgramRuntimeState(OSProgramRuntimeSnapshot snapshot)
    {
        if (snapshot == null)
            return;

        ApplyProgramIconSnapshots(snapshot.icons);
        ApplyOrgChartSnapshots(snapshot.orgCharts);
        MusicPlayerRuntime.ImportSnapshot(snapshot.music);
        RestoreBackgroundMusicController(snapshot.music);
    }

    private void RestoreBackgroundMusicController(MusicPlayerSnapshot snapshot)
    {
        if (snapshot == null
            || !snapshot.initialized
            || MusicPlayerRuntime.HasActiveController
            || snapshot.playlist == null
            || snapshot.playlist.Count == 0)
        {
            return;
        }

        OSProgramDefinition musicProgram = OSProgramDefinition.FindBySaveId(
            MusicPlayerRuntime.ProgramSaveId);
        if (musicProgram == null)
            return;

        OSProgramWindow window = OpenProgramSilently(musicProgram);
        if (window != null && !snapshot.windowOpen)
            window.ApplyRestoredClosedState();
    }

    private static void ApplyProgramIconSnapshots(List<OSProgramIconSnapshot> snapshots)
    {
        if (snapshots == null || snapshots.Count == 0)
            return;

        Dictionary<string, OSProgramIconSnapshot> snapshotsByPath = new Dictionary<string, OSProgramIconSnapshot>(StringComparer.Ordinal);
        Dictionary<string, OSProgramIconSnapshot> snapshotsById = new Dictionary<string, OSProgramIconSnapshot>(StringComparer.Ordinal);
        for (int i = 0; i < snapshots.Count; i++)
        {
            OSProgramIconSnapshot snapshot = snapshots[i];
            string saveId = snapshot != null ? NormalizeSaveId(snapshot.iconSaveId) : string.Empty;
            string pathKey = BuildIconSnapshotPathKey(saveId, snapshot != null ? snapshot.hierarchyPath : string.Empty);

            if (!string.IsNullOrEmpty(pathKey))
                snapshotsByPath[pathKey] = snapshot;
            if (!string.IsNullOrEmpty(saveId))
                snapshotsById[saveId] = snapshot;
        }

        OSProgramIcon[] icons = FindAllProgramIcons();
        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];
            string saveId = icon != null ? NormalizeSaveId(icon.SaveId) : string.Empty;
            string pathKey = icon != null ? BuildIconSnapshotPathKey(saveId, icon.SavePath) : string.Empty;

            if (!string.IsNullOrEmpty(pathKey) && snapshotsByPath.TryGetValue(pathKey, out OSProgramIconSnapshot snapshot))
                icon.ImportSnapshot(snapshot);
            else if (!string.IsNullOrEmpty(saveId) && snapshotsById.TryGetValue(saveId, out snapshot))
                icon.ImportSnapshot(snapshot);
        }
    }

    private static void ApplyOrgChartSnapshots(List<OrgChartBoardSnapshot> snapshots)
    {
        if (snapshots == null || snapshots.Count == 0)
            return;

        Dictionary<string, OrgChartBoardSnapshot> snapshotsById = new Dictionary<string, OrgChartBoardSnapshot>(StringComparer.Ordinal);
        for (int i = 0; i < snapshots.Count; i++)
        {
            OrgChartBoardSnapshot snapshot = snapshots[i];
            string saveId = snapshot != null ? NormalizeSaveId(snapshot.boardSaveId) : string.Empty;

            if (!string.IsNullOrEmpty(saveId))
                snapshotsById[saveId] = snapshot;
        }

        OrgChartBoard[] orgCharts = FindAllOrgChartBoards();
        for (int i = 0; i < orgCharts.Length; i++)
        {
            OrgChartBoard orgChart = orgCharts[i];
            string saveId = orgChart != null ? NormalizeSaveId(orgChart.SaveId) : string.Empty;

            if (!string.IsNullOrEmpty(saveId) && snapshotsById.TryGetValue(saveId, out OrgChartBoardSnapshot snapshot))
                orgChart.ImportSnapshot(snapshot);
        }
    }

    private static OSProgramIcon[] FindAllProgramIcons()
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindObjectsByType<OSProgramIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return Object.FindObjectsOfType<OSProgramIcon>(true);
#endif
    }

    private static OrgChartBoard[] FindAllOrgChartBoards()
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindObjectsByType<OrgChartBoard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return Object.FindObjectsOfType<OrgChartBoard>(true);
#endif
    }

    private static string NormalizeSaveId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string BuildIconSnapshotPathKey(string saveId, string hierarchyPath)
    {
        saveId = NormalizeSaveId(saveId);
        hierarchyPath = NormalizeSaveId(hierarchyPath);

        if (string.IsNullOrEmpty(saveId) || string.IsNullOrEmpty(hierarchyPath))
            return string.Empty;

        return $"{saveId}|{hierarchyPath}";
    }

    private OSProgramWindow OpenProgram(
        GameObject programPrefab,
        Object programKey,
        bool allowMultipleInstances,
        OSProgramDefinition programDefinition = null,
        Action<OSProgramWindow> configureBeforeOpen = null,
        bool bringToFront = true)
    {
        if (programPrefab == null)
        {
            Debug.LogError("Cannot open program because the prefab is missing.", this);
            return null;
        }

        if (programRoot == null)
        {
            Debug.LogError("Cannot open program because Program Root is missing.", this);
            return null;
        }

        if (!RansomwareRuntime.CanOpenProgram(programDefinition, programKey, programPrefab))
        {
            RansomwareController.ShowBlockedProgramAlert();
            return null;
        }

        Transform preservedTopWindow = bringToFront ? null : FindTopOpenProgramTransform();

        if (!allowMultipleInstances && singleInstances.TryGetValue(programKey, out OSProgramWindow openedWindow))
        {
            if (openedWindow != null)
            {
                if (progressVariantTransitions.ContainsKey(openedWindow))
                {
                    if (bringToFront)
                        Activate(openedWindow);

                    return openedWindow;
                }

                if (openedWindow.SourcePrefab != programPrefab)
                {
                    bool canRestoreSuspendedVariant = programDefinition != null
                        && programPrefab == programDefinition.ProgramPrefab
                        && suspendedProgramVariantSnapshots.ContainsKey(programDefinition);
                    if (openedWindow.IsOpen || canRestoreSuspendedVariant)
                    {
                        return ReplaceOpenedProgramVariant(
                            openedWindow,
                            programPrefab,
                            programKey,
                            programDefinition,
                            bringToFront);
                    }

                    openedPrograms.Remove(openedWindow);
                    singleInstances.Remove(programKey);
                    Destroy(openedWindow.gameObject);
                    openedWindow = null;
                }
            }

            if (openedWindow != null)
            {
                if (openedWindow.IsMinimized)
                {
                    if (bringToFront)
                        Restore(openedWindow);
                    else
                        RestoreWithoutFocus(openedWindow);
                }
                else if (!openedWindow.IsOpen)
                {
                    openedWindow.Open();
                    ProgramOpened?.Invoke(openedWindow);

                    if (bringToFront)
                        BringToFront(openedWindow);
                    else
                        PlaceBehindPreservedTopWindow(openedWindow, preservedTopWindow);
                }
                else if (bringToFront)
                {
                    BringToFront(openedWindow);
                }

                SnapBackIfNeeded(openedWindow);

                return openedWindow;
            }

            singleInstances.Remove(programKey);
        }

        OSProgramWindow programWindowPrefab = programPrefab.GetComponent<OSProgramWindow>();
        if (programWindowPrefab == null)
        {
            Debug.LogError($"{programPrefab.name} does not have an OSProgramWindow component.", programPrefab);
            return null;
        }

        UISelectableRegistryGuard.RepairIfNeeded();
        OSProgramWindow window = Instantiate(programWindowPrefab, programRoot, false);
        RemapLayerRecursively(
            window.transform,
            window.gameObject.layer,
            programRoot.gameObject.layer);
        window.Initialize(this, programDefinition, programPrefab);
        ApplyCascadePosition(window);
        configureBeforeOpen?.Invoke(window);
        LocalizedFontManager.RegisterHierarchy(window.transform);
        window.Open();

        openedPrograms.Add(window);

        if (!allowMultipleInstances)
            singleInstances[programKey] = window;

        ProgramOpened?.Invoke(window);

        if (bringToFront)
            BringToFront(window);
        else
            PlaceBehindPreservedTopWindow(window, preservedTopWindow);

        return window;
    }

    private void SubscribeStoryFlags()
    {
        StoryFlagStore flagStore = StoryFlagStore.Instance != null
            ? StoryFlagStore.Instance
            : FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);

        if (subscribedFlagStore == flagStore)
            return;

        UnsubscribeStoryFlags();
        subscribedFlagStore = flagStore;
        if (subscribedFlagStore != null)
            subscribedFlagStore.FlagChanged += HandleStoryFlagChanged;
    }

    private void UnsubscribeStoryFlags()
    {
        if (subscribedFlagStore != null)
            subscribedFlagStore.FlagChanged -= HandleStoryFlagChanged;

        subscribedFlagStore = null;
    }

    private void HandleStoryFlagChanged(StoryFlagSO flag, bool value)
    {
        List<OSProgramWindow> windowsToReplace = new List<OSProgramWindow>();
        List<OSProgramDefinition> programsToOpenForUpdate =
            new List<OSProgramDefinition>();
        HashSet<OSProgramDefinition> handledDefinitions = new HashSet<OSProgramDefinition>();
        bool refreshPresentationImmediately = false;
        for (int i = 0; i < openedPrograms.Count; i++)
        {
            OSProgramWindow window = openedPrograms[i];
            OSProgramDefinition definition = window != null ? window.ProgramDefinition : null;
            if (definition == null || !definition.UsesProgressFlag(flag))
                continue;

            handledDefinitions.Add(definition);
            GameObject desiredPrefab = definition.ProgramPrefab;
            if (window.SourcePrefab == desiredPrefab)
                continue;

            if (window.IsOpen)
            {
                windowsToReplace.Add(window);
                continue;
            }

            bool showUpdatePresentation = value
                && ShouldPlayProgressVariantTransition(window, desiredPrefab);
            openedPrograms.RemoveAt(i--);
            singleInstances.Remove(definition);
            Destroy(window.gameObject);
            refreshPresentationImmediately = true;

            if (showUpdatePresentation)
                AddUnique(programsToOpenForUpdate, definition);
        }

        for (int i = 0; i < windowsToReplace.Count; i++)
        {
            OSProgramWindow window = windowsToReplace[i];
            OSProgramDefinition definition = window != null ? window.ProgramDefinition : null;
            if (definition == null)
                continue;

            GameObject nextPrefab = definition.ProgramPrefab;
            if (ShouldPlayProgressVariantTransition(window, nextPrefab))
            {
                StartProgressVariantTransition(window, definition);
                continue;
            }

            ReplaceOpenedProgramVariant(
                window,
                nextPrefab,
                definition,
                definition,
                window == focusedWindow);
            refreshPresentationImmediately = true;
        }

        if (value)
        {
            CollectUnopenedProgressVariantPrograms(
                flag,
                handledDefinitions,
                programsToOpenForUpdate);
        }

        for (int i = 0; i < programsToOpenForUpdate.Count; i++)
        {
            if (OpenProgramForProgressUpdate(programsToOpenForUpdate[i]))
                refreshPresentationImmediately = true;
        }

        if (refreshPresentationImmediately)
            RefreshProgramIconPresentations();
    }

    private static void CollectUnopenedProgressVariantPrograms(
        StoryFlagSO flag,
        HashSet<OSProgramDefinition> handledDefinitions,
        List<OSProgramDefinition> programsToOpen)
    {
        OSProgramIcon[] icons = FindAllProgramIcons();
        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];
            OSProgramDefinition definition = icon != null ? icon.Program : null;
            if (icon == null
                || !icon.gameObject.activeSelf
                || definition == null
                || handledDefinitions.Contains(definition)
                || !definition.UsesProgressFlag(flag))
            {
                continue;
            }

            GameObject desiredPrefab = definition.ProgramPrefab;
            if (desiredPrefab == null
                || !ContainsReceivedDocument(desiredPrefab))
            {
                continue;
            }

            handledDefinitions.Add(definition);
            AddUnique(programsToOpen, definition);
        }
    }

    private static void AddUnique(
        List<OSProgramDefinition> programs,
        OSProgramDefinition definition)
    {
        if (programs != null
            && definition != null
            && !programs.Contains(definition))
        {
            programs.Add(definition);
        }
    }

    private static bool ShouldPlayProgressVariantTransition(
        OSProgramWindow currentWindow,
        GameObject nextPrefab)
    {
        if (currentWindow == null || nextPrefab == null)
            return false;

        bool currentHasOrgChart =
            currentWindow.GetComponentInChildren<OrgChartBoard>(true) != null;
        bool currentHasReceivedDocument = currentHasOrgChart
            || currentWindow.GetComponentInChildren<ProgramReportController>(true) != null;
        bool nextHasOrgChart =
            nextPrefab.GetComponentInChildren<OrgChartBoard>(true) != null;
        bool nextHasReport =
            nextPrefab.GetComponentInChildren<ProgramReportController>(true) != null;

        return (!currentHasReceivedDocument && (nextHasOrgChart || nextHasReport))
            || (currentHasOrgChart && nextHasReport);
    }

    private static bool ContainsReceivedDocument(GameObject prefab)
    {
        return prefab != null
            && (prefab.GetComponentInChildren<OrgChartBoard>(true) != null
                || prefab.GetComponentInChildren<ProgramReportController>(true) != null);
    }

    private bool OpenProgramForProgressUpdate(OSProgramDefinition program)
    {
        if (program == null)
            return false;

        GameObject desiredPrefab = program.ProgramPrefab;
        GameObject initialPrefab = program.DefaultProgramPrefab != null
            ? program.DefaultProgramPrefab
            : desiredPrefab;
        OSProgramWindow window = OpenProgram(
            initialPrefab,
            program,
            program.AllowMultipleInstances,
            program,
            candidate => candidate.SkipNextOpenTween());
        if (window == null)
            return false;

        if (window.SourcePrefab != desiredPrefab
            && ShouldPlayProgressVariantTransition(window, desiredPrefab))
        {
            StartProgressVariantTransition(window, program);
            return true;
        }

        TryStartProgramContentUpdateTransition(window, ApplyEmptyContentUpdate);
        return true;
    }

    private static void ApplyEmptyContentUpdate()
    {
    }

    private void StartProgressVariantTransition(
        OSProgramWindow window,
        OSProgramDefinition definition)
    {
        if (window == null
            || definition == null
            || progressVariantTransitions.ContainsKey(window))
        {
            return;
        }

        Activate(window);
        Coroutine transition = StartCoroutine(PlayProgressVariantTransition(window, definition));
        progressVariantTransitions.Add(window, transition);
    }

    public bool TryStartProgramContentUpdateTransition(
        OSProgramWindow window,
        Action applyUpdate)
    {
        if (window == null
            || !openedPrograms.Contains(window)
            || applyUpdate == null
            || progressVariantTransitions.ContainsKey(window))
        {
            return false;
        }

        if (!window.IsOpen)
        {
            window.Open();
            ProgramOpened?.Invoke(window);
            SnapBackIfNeeded(window);
        }

        Activate(window);
        Coroutine transition = StartCoroutine(
            PlayProgramContentUpdateTransition(window, applyUpdate));
        progressVariantTransitions.Add(window, transition);
        return true;
    }

    private IEnumerator PlayProgramContentUpdateTransition(
        OSProgramWindow window,
        Action applyUpdate)
    {
        GameObject overlay = CreateProgressVariantLoadingOverlay(window);
        yield return PlayProgressVariantLoadingOverlay(overlay);

        progressVariantTransitions.Remove(window);
        if (window != null)
            applyUpdate?.Invoke();

        if (overlay != null)
            Destroy(overlay);
    }

    private IEnumerator PlayProgressVariantTransition(
        OSProgramWindow window,
        OSProgramDefinition definition)
    {
        GameObject overlay = CreateProgressVariantLoadingOverlay(window);
        yield return PlayProgressVariantLoadingOverlay(overlay);

        progressVariantTransitions.Remove(window);

        if (window == null || definition == null)
            yield break;

        GameObject desiredPrefab = definition.ProgramPrefab;
        if (window.SourcePrefab == desiredPrefab)
        {
            if (overlay != null)
                Destroy(overlay);
            yield break;
        }

        ReplaceOpenedProgramVariant(
            window,
            desiredPrefab,
            definition,
            definition,
            true);
        RefreshProgramIconPresentations();
    }

    private GameObject CreateProgressVariantLoadingOverlay(OSProgramWindow window)
    {
        if (window == null || window.RectTransform == null)
            return null;

        if (progressVariantLoadingPrefab == null)
        {
            Debug.LogWarning(
                "Program update loading prefab is not assigned on OSProgramManager.",
                this);
            return null;
        }

        RectTransform content = window.transform.Find("Content") as RectTransform;
        RectTransform overlayParent = content != null ? content : window.RectTransform;

        GameObject overlay = Instantiate(
            progressVariantLoadingPrefab,
            overlayParent,
            false);
        overlay.name = progressVariantLoadingPrefab.name;
        overlay.transform.SetAsLastSibling();
        return overlay;
    }

    private IEnumerator PlayProgressVariantLoadingOverlay(GameObject overlay)
    {
        float duration = Mathf.Max(0f, progressVariantLoadingDuration);
        CanvasGroup canvasGroup = overlay != null
            ? overlay.GetComponent<CanvasGroup>()
            : null;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        if (duration > 0f)
            yield return new WaitForSecondsRealtime(duration);
    }

    private OSProgramWindow ReplaceOpenedProgramVariant(
        OSProgramWindow previousWindow,
        GameObject nextPrefab,
        Object programKey,
        OSProgramDefinition programDefinition,
        bool bringToFront,
        Action<OSProgramWindow> configureBeforeOpen = null,
        bool preserveWindowTopLeft = false)
    {
        if (previousWindow == null || nextPrefab == null)
            return previousWindow;

        OSProgramWindowSnapshot suspendedSnapshot = null;
        bool returningToCurrentVariant = programDefinition != null
            && nextPrefab == programDefinition.ProgramPrefab
            && suspendedProgramVariantSnapshots.TryGetValue(
                programDefinition,
                out suspendedSnapshot);
        OSProgramWindowSnapshot snapshot = returningToCurrentVariant
            ? suspendedSnapshot
            : previousWindow.ExportWindowSnapshot(
                programDefinition != null ? programDefinition.SaveId : string.Empty);
        bool shouldPreserveTopLeft = preserveWindowTopLeft || returningToCurrentVariant;
        Vector3 preservedTopLeftWorld = Vector3.zero;
        bool hasPreservedTopLeft = shouldPreserveTopLeft
            && TryGetWindowTopLeftWorld(previousWindow, out preservedTopLeftWorld);
        int siblingIndex = previousWindow.transform.GetSiblingIndex();
        bool wasFocused = focusedWindow == previousWindow;

        ProgramClosed?.Invoke(previousWindow);
        openedPrograms.Remove(previousWindow);
        singleInstances.Remove(programKey);
        previousWindow.gameObject.SetActive(false);
        Destroy(previousWindow.gameObject);

        if (wasFocused)
            focusedWindow = null;

        OSProgramWindow replacement = OpenProgram(
            nextPrefab,
            programKey,
            false,
            programDefinition,
            window =>
            {
                window.SkipNextOpenTween();
                configureBeforeOpen?.Invoke(window);
            },
            false);
        if (replacement == null)
            return null;

        replacement.ImportWindowSnapshot(snapshot);
        if (returningToCurrentVariant
            && suspendedProgramVariantReturnConfigurations.TryGetValue(
                programDefinition,
                out Action<OSProgramWindow> configureReturnedWindow))
        {
            configureReturnedWindow?.Invoke(replacement);
        }

        if (hasPreservedTopLeft)
            SetWindowTopLeftWorld(replacement, preservedTopLeftWorld);

        replacement.transform.SetSiblingIndex(
            Mathf.Clamp(siblingIndex, 0, replacement.transform.parent.childCount - 1));
        SnapBackIfNeeded(replacement);

        if (wasFocused || bringToFront)
            BringToFront(replacement);

        if (returningToCurrentVariant)
        {
            suspendedProgramVariantSnapshots.Remove(programDefinition);
            suspendedProgramVariantReturnConfigurations.Remove(programDefinition);
        }

        return replacement;
    }

    private static bool TryGetWindowTopLeftWorld(
        OSProgramWindow window,
        out Vector3 topLeftWorld)
    {
        topLeftWorld = Vector3.zero;
        if (window == null)
            return false;

        Vector3[] corners = new Vector3[4];
        window.RectTransform.GetWorldCorners(corners);
        topLeftWorld = corners[1];
        return true;
    }

    private static void SetWindowTopLeftWorld(
        OSProgramWindow window,
        Vector3 targetTopLeftWorld)
    {
        if (window == null)
            return;

        Vector3[] corners = new Vector3[4];
        window.RectTransform.GetWorldCorners(corners);
        window.RectTransform.position += targetTopLeftWorld - corners[1];
    }

    private static void RefreshProgramIconPresentations()
    {
        OSProgramIcon[] icons = FindAllProgramIcons();
        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] != null)
                icons[i].RefreshProgramPresentation();
        }
    }

    private static void RemapLayerRecursively(
        Transform root,
        int sourceLayer,
        int targetLayer)
    {
        if (root == null)
            return;

        if (root.gameObject.layer == sourceLayer)
            root.gameObject.layer = targetLayer;

        for (int i = 0; i < root.childCount; i++)
        {
            RemapLayerRecursively(
                root.GetChild(i),
                sourceLayer,
                targetLayer);
        }
    }

    private void ApplyCascadePosition(OSProgramWindow window)
    {
        if (!cascadeNewWindows || window == null)
            return;

        RectTransform rectTransform = window.RectTransform;
        int cascadeIndex = GetOpenWindowCount();
        if (cascadeIndex <= 0)
            return;

        Vector2 basePosition = rectTransform.anchoredPosition + cascadeWrapOffset * cascadeWrapCount;
        Vector2 targetPosition = basePosition + cascadeOffset * cascadeIndex;
        RectTransform parentRect = rectTransform.parent as RectTransform;

        if (parentRect != null && !IsWindowFullyInside(parentRect, rectTransform, targetPosition))
        {
            cascadeWrapCount++;
            basePosition = rectTransform.anchoredPosition + cascadeWrapOffset * cascadeWrapCount;
            targetPosition = basePosition;
        }

        rectTransform.anchoredPosition = targetPosition;
        SnapBackIfNeeded(window);
    }

    private List<OSProgramWindow> GetOpenWindowsInSiblingOrder()
    {
        List<OSProgramWindow> windows = new List<OSProgramWindow>();

        if (programRoot == null)
            return windows;

        for (int i = 0; i < programRoot.childCount; i++)
        {
            Transform child = programRoot.GetChild(i);
            OSProgramWindow window = child != null ? child.GetComponent<OSProgramWindow>() : null;
            if (window != null && window.IsOpen && openedPrograms.Contains(window))
                windows.Add(window);
        }

        return windows;
    }

    private void ClearProgramInstancesForRestore()
    {
        for (int i = openedPrograms.Count - 1; i >= 0; i--)
        {
            OSProgramWindow window = openedPrograms[i];
            if (window == null)
                continue;

            ProgramClosed?.Invoke(window);

            if (Application.isPlaying)
                Destroy(window.gameObject);
            else
                DestroyImmediate(window.gameObject);
        }

        openedPrograms.Clear();
        singleInstances.Clear();
        suspendedProgramVariantSnapshots.Clear();
        suspendedProgramVariantReturnConfigurations.Clear();
        focusedWindow = null;
        cascadeWrapCount = 0;
    }

    private int GetOpenWindowCount()
    {
        int openWindowCount = 0;
        for (int i = 0; i < openedPrograms.Count; i++)
        {
            OSProgramWindow openedWindow = openedPrograms[i];
            if (openedWindow == null || !openedWindow.IsOpen)
                continue;

            openWindowCount++;
        }

        return openWindowCount;
    }

    private static bool IsWindowFullyInside(RectTransform parentRect, RectTransform windowRect, Vector2 anchoredPosition)
    {
        if (parentRect == null || windowRect == null)
            return true;

        Rect parentLocalRect = parentRect.rect;
        Vector2 anchorReference = new Vector2(
            parentLocalRect.xMin + parentLocalRect.width * Mathf.Lerp(windowRect.anchorMin.x, windowRect.anchorMax.x, windowRect.pivot.x),
            parentLocalRect.yMin + parentLocalRect.height * Mathf.Lerp(windowRect.anchorMin.y, windowRect.anchorMax.y, windowRect.pivot.y));

        Vector2 pivotLocalPosition = anchorReference + anchoredPosition;
        Vector2 size = windowRect.rect.size;
        float left = pivotLocalPosition.x - size.x * windowRect.pivot.x;
        float right = left + size.x;
        float bottom = pivotLocalPosition.y - size.y * windowRect.pivot.y;
        float top = bottom + size.y;

        return left >= parentLocalRect.xMin
            && right <= parentLocalRect.xMax
            && bottom >= parentLocalRect.yMin
            && top <= parentLocalRect.yMax;
    }

    private static void SnapBackIfNeeded(OSProgramWindow window)
    {
        if (window == null)
            return;

        OSProgramDragHandle dragHandle = window.GetComponentInChildren<OSProgramDragHandle>(true);
        if (dragHandle != null)
            dragHandle.SnapBackIfNeeded();
    }

    public void BringToFront(OSProgramWindow window)
    {
        if (window == null || window.IsMinimized)
            return;

        if (bringOpenedProgramToFront)
            window.transform.SetAsLastSibling();

        if (focusedWindow != window)
            focusedWindow = window;

        ProgramFocused?.Invoke(window);
    }

    public void Activate(OSProgramWindow window)
    {
        if (window == null)
            return;

        if (window.IsMinimized)
        {
            Restore(window);
            return;
        }

        BringToFront(window);
    }

    public bool CanMinimize(OSProgramWindow window)
    {
        return TryGetMinimizeTarget(window, out RectTransform _);
    }

    public void Minimize(OSProgramWindow window)
    {
        if (window == null || window.IsMinimized)
            return;

        if (!TryGetMinimizeTarget(window, out RectTransform target))
            return;

        window.MinimizeTo(target);
        ProgramMinimized?.Invoke(window);

        if (focusedWindow != window)
            return;

        OSProgramWindow nextFocus = FindTopOpenProgram(window);
        if (nextFocus != null)
        {
            FocusWithoutReordering(nextFocus);
            return;
        }

        focusedWindow = null;
        ProgramFocused?.Invoke(null);
    }

    public void Restore(OSProgramWindow window)
    {
        if (window == null)
            return;

        if (window.IsMinimized)
        {
            TryGetMinimizeTarget(window, out RectTransform target);
            if (bringOpenedProgramToFront)
                window.transform.SetAsLastSibling();

            window.RestoreFrom(target);
            ProgramRestored?.Invoke(window);
        }

        BringToFront(window);
    }

    private void RestoreWithoutFocus(OSProgramWindow window)
    {
        if (window == null)
            return;

        if (!window.IsMinimized)
            return;

        TryGetMinimizeTarget(window, out RectTransform target);
        window.RestoreFrom(target);
        ProgramRestored?.Invoke(window);
    }

    public void RegisterMinimizeTargetProvider(IOSProgramMinimizeTargetProvider provider)
    {
        if (provider == null || minimizeTargetProviders.Contains(provider))
            return;

        minimizeTargetProviders.Add(provider);
    }

    public void UnregisterMinimizeTargetProvider(IOSProgramMinimizeTargetProvider provider)
    {
        if (provider == null)
            return;

        minimizeTargetProviders.Remove(provider);
    }

    public void Close(OSProgramWindow window)
    {
        if (window == null)
            return;

        window.Close();
    }

    public void CloseAll()
    {
        for (int i = openedPrograms.Count - 1; i >= 0; i--)
        {
            if (openedPrograms[i] != null)
                openedPrograms[i].Close();
        }
    }

    public void CloseAllImmediately()
    {
        ClearProgramInstancesForRestore();
        ProgramFocused?.Invoke(null);
    }

    public void NotifyProgramClosed(OSProgramWindow window)
    {
        if (window == null)
            return;

        ProgramClosed?.Invoke(window);

        if (focusedWindow != window)
            return;

        OSProgramWindow nextFocus = FindTopOpenProgram();
        if (nextFocus != null)
        {
            FocusWithoutReordering(nextFocus);
            return;
        }

        focusedWindow = null;
        ProgramFocused?.Invoke(null);
    }

    private bool TryGetMinimizeTarget(OSProgramWindow window, out RectTransform target)
    {
        target = null;

        if (window == null)
            return false;

        for (int i = minimizeTargetProviders.Count - 1; i >= 0; i--)
        {
            IOSProgramMinimizeTargetProvider provider = minimizeTargetProviders[i];
            if (provider == null)
            {
                minimizeTargetProviders.RemoveAt(i);
                continue;
            }

            if (provider.TryGetMinimizeTarget(window, out target) && target != null)
                return true;
        }

        return false;
    }

    private void FocusWithoutReordering(OSProgramWindow window)
    {
        if (window == null || window.IsMinimized)
            return;

        focusedWindow = window;
        ProgramFocused?.Invoke(window);
    }

    private OSProgramWindow FindTopOpenProgram(OSProgramWindow excludedWindow = null)
    {
        Transform topWindow = FindTopOpenProgramTransform(excludedWindow);
        return topWindow != null ? topWindow.GetComponent<OSProgramWindow>() : null;
    }

    private Transform FindTopOpenProgramTransform(OSProgramWindow excludedWindow = null)
    {
        if (programRoot == null)
            return null;

        for (int i = programRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = programRoot.GetChild(i);
            OSProgramWindow window = child != null ? child.GetComponent<OSProgramWindow>() : null;
            if (window != null && window != excludedWindow && window.IsOpen && !window.IsMinimized)
                return child;
        }

        return null;
    }

    private static void PlaceBehindPreservedTopWindow(OSProgramWindow window, Transform preservedTopWindow)
    {
        if (window == null || preservedTopWindow == null || preservedTopWindow == window.transform)
            return;

        Transform windowTransform = window.transform;
        if (windowTransform.parent != preservedTopWindow.parent)
            return;

        windowTransform.SetSiblingIndex(preservedTopWindow.GetSiblingIndex());
    }
}
