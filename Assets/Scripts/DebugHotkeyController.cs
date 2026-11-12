using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class DebugHotkeyController : MonoBehaviour
{
    private const string OsSceneName = "OS";
    private static DebugHotkeyController instance;
    private static DebugHotkeySettings settings;
    private static bool missingSettingsLogged;

    private bool reloadInProgress;
    private MonitorVisualTransitionController osCrtPreviewPresenter;
    private bool osCrtPreviewEnabled;
    private string noticeText;
    private float noticeExpiresAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (!CanUseDebugHotkeys() || instance != null)
            return;

        GameObject runner = new GameObject(nameof(DebugHotkeyController));
        instance = runner.AddComponent<DebugHotkeyController>();
        DontDestroyOnLoad(runner);
    }

    private void Awake()
    {
        if (!CanUseDebugHotkeys())
        {
            Destroy(gameObject);
            return;
        }

        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Update()
    {
        DebugHotkeySettings currentSettings = GetSettings();
        if (currentSettings == null
            || !currentSettings.IsEnabledForCurrentBuild()
            || reloadInProgress)
        {
            return;
        }

        if (WasPressed(currentSettings.OsCrtPreviewToggleKey))
            TriggerOsCrtPreviewToggle(currentSettings);
        else if (WasPressed(currentSettings.CommunitySiteKey))
            TriggerCommunitySiteAndLogin(currentSettings);
        else if (WasPressed(currentSettings.ReportAdvanceKey))
            TriggerReportAdvance(currentSettings);
        else if (WasPressed(currentSettings.TaskAutoFillKey))
            TriggerFocusedTaskAutoFill(currentSettings.TaskAutoFillKey);
        else if (WasPressed(currentSettings.ChatAutoAdvanceKey))
            ToggleChatAutoAdvance(currentSettings.ChatAutoAdvanceKey);
        else if (WasPressed(currentSettings.SubtitlePreviewKey))
            TriggerSubtitlePreview(currentSettings);
#if DEVELOPMENT_BUILD
        else if (WasPressed(currentSettings.AchievementResetKey))
            TriggerAchievementReset(currentSettings.AchievementResetKey);
#endif
        else if (WasPressed(currentSettings.ReloadAndLoadKey))
            ReloadSceneThenLoad(currentSettings.ReloadAndLoadKey);
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(noticeText) || Time.unscaledTime >= noticeExpiresAt)
            return;

        float width = Mathf.Min(720f, Mathf.Max(240f, Screen.width - 32f));
        GUI.Box(new Rect(16f, 16f, width, 38f), noticeText);
    }

    private static bool CanUseDebugHotkeys()
    {
        DebugHotkeySettings currentSettings = GetSettings();
        return currentSettings != null && currentSettings.IsEnabledForCurrentBuild();
    }

    private static DebugHotkeySettings GetSettings()
    {
        if (settings != null)
            return settings;

        settings = Resources.Load<DebugHotkeySettings>(DebugHotkeySettings.ResourceName);
        if (settings == null && !missingSettingsLogged)
        {
            missingSettingsLogged = true;
            Debug.LogWarning(
                $"Debug hotkeys are disabled because Resources/{DebugHotkeySettings.ResourceName}.asset is missing.");
        }

        return settings;
    }

    private static bool WasPressed(KeyCode key)
    {
        return key != KeyCode.None && Input.GetKeyDown(key);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void TriggerAchievementReset(KeyCode key)
    {
        string keyName = GetKeyName(key);
        bool completed = SteamAchievementService.TryResetAllForDevelopment(out string result);
        ShowNotice($"{keyName}: {result}", 6f);
        if (completed)
            Debug.Log($"[DebugHotkeyController] {keyName} {result}");
        else
            Debug.LogWarning($"[DebugHotkeyController] {keyName} {result}");
    }
#endif

    private static void ToggleChatAutoAdvance(KeyCode key)
    {
        string keyName = GetKeyName(key);
        bool enabled = ChatScenarioSession.ToggleDebugAutoAdvance();
        ShowNotice(
            enabled
                ? $"{keyName}: Chat/report fast forward ON"
                : $"{keyName}: Chat/report fast forward OFF");
        Debug.Log(
            enabled
                ? "[Debug] Chat auto advance and report typing fast forward enabled. Timed dialogue and valid choices advance automatically; report typing delays are skipped; direct player submissions still wait."
                : "[Debug] Chat auto advance and report typing fast forward disabled.");
    }

    private static void TriggerSubtitlePreview(DebugHotkeySettings currentSettings)
    {
        string keyName = GetKeyName(currentSettings.SubtitlePreviewKey);
        StoryMonologuePresenter presenter = StoryMonologuePresenter.Instance;
        if (presenter == null || !presenter.isActiveAndEnabled)
        {
            presenter = FindFirstObjectByType<StoryMonologuePresenter>(
                FindObjectsInactive.Exclude);
        }

        if (presenter == null || !presenter.isActiveAndEnabled)
        {
            ShowNotice($"{keyName} failed: No active subtitle presenter was found.");
            Debug.LogWarning(
                $"[DebugHotkeyController] {keyName} could not find an active {nameof(StoryMonologuePresenter)}.");
            return;
        }

        string previewText = string.IsNullOrWhiteSpace(currentSettings.SubtitlePreviewText)
            ? "[DEBUG] Subtitle preview."
            : currentSettings.SubtitlePreviewText.Trim();
        float duration = currentSettings.SubtitlePreviewDuration;

        presenter.Show(previewText, duration);
        ShowNotice($"{keyName}: Subtitle preview shown for {duration:0.##} seconds.");
        Debug.Log(
            $"[DebugHotkeyController] {keyName} displayed a subtitle preview for {duration:0.##} seconds.",
            presenter);
    }

    private static void TriggerOsCrtPreviewToggle(DebugHotkeySettings currentSettings)
    {
        string keyName = GetKeyName(currentSettings.OsCrtPreviewToggleKey);
        Scene activeScene = SceneManager.GetActiveScene();
        if (!string.Equals(activeScene.name, OsSceneName, System.StringComparison.Ordinal))
        {
            ShowNotice($"{keyName}: CRT preview is available only in the OS scene.");
            return;
        }

        StandaloneOSCrtPresentation defaultPresentation =
            FindFirstObjectByType<StandaloneOSCrtPresentation>(
                FindObjectsInactive.Include);
        if (defaultPresentation != null)
        {
            bool toggled = defaultPresentation.ToggleEffect();
            if (!toggled)
            {
                ShowNotice($"{keyName} failed: OS CRT presentation could not be initialized.");
                return;
            }

            string defaultState = defaultPresentation.IsEffectEnabled ? "ON" : "OFF";
            ShowNotice($"{keyName}: Playground CRT shader {defaultState}.");
            Debug.Log(
                $"[DebugHotkeyController] {keyName} set the Playground CRT shader to {defaultState} in the OS scene.",
                defaultPresentation);
            return;
        }

        if (instance.osCrtPreviewPresenter == null)
        {
            Canvas targetCanvas = FindOsCanvas();
            Camera targetCamera = targetCanvas != null ? targetCanvas.worldCamera : null;
            if (targetCamera == null)
                targetCamera = Camera.main;

            if (targetCanvas == null
                || targetCamera == null
                || currentSettings.OsCrtPreviewProfile == null
                || currentSettings.OsCrtPreviewMaterial == null)
            {
                ShowNotice($"{keyName} failed: OS CRT preview references are incomplete.");
                Debug.LogWarning(
                    $"[DebugHotkeyController] {keyName} needs the OS Canvas, its Camera, the Playground CRT profile, and the CRT material.");
                return;
            }

            GameObject presenterObject = new GameObject("OS CRT Preview Presentation");
            presenterObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(presenterObject, activeScene);

            MonitorVisualTransitionController presenter =
                presenterObject.AddComponent<MonitorVisualTransitionController>();
            bool configured = presenter.ConfigureFullscreenCrtPresentation(
                targetCanvas,
                targetCamera,
                currentSettings.OsCrtPreviewProfile,
                currentSettings.OsCrtPreviewMaterial,
                0,
                forceScreenEffects: true);

            presenterObject.SetActive(true);
            if (!configured || !presenter.TryUseFullscreenCameraPresentation(targetCanvas))
            {
                Destroy(presenterObject);
                ShowNotice($"{keyName} failed: OS CRT presentation could not be initialized.");
                Debug.LogWarning(
                    $"[DebugHotkeyController] {keyName} could not initialize the Playground CRT presentation path.",
                    targetCanvas);
                return;
            }

            instance.osCrtPreviewPresenter = presenter;
            instance.osCrtPreviewEnabled = true;
        }
        else
        {
            instance.osCrtPreviewEnabled = !instance.osCrtPreviewEnabled;
            instance.osCrtPreviewPresenter.SetRuntimeCrtBypass(
                !instance.osCrtPreviewEnabled);
        }

        string state = instance.osCrtPreviewEnabled ? "ON" : "OFF";
        ShowNotice($"{keyName}: Playground CRT shader {state}.");
        Debug.Log(
            $"[DebugHotkeyController] {keyName} set the Playground CRT shader to {state} in the OS scene.",
            instance.osCrtPreviewPresenter);
    }

    private static Canvas FindOsCanvas()
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas candidate = canvases[i];
            if (candidate != null
                && candidate.GetComponentInChildren<OSProgramManager>(true) != null)
                return candidate;
        }

        return null;
    }

    private static void TriggerCommunitySiteAndLogin(DebugHotkeySettings currentSettings)
    {
        string keyName = GetKeyName(currentSettings.CommunitySiteKey);
        OSProgramDefinition browserProgram = currentSettings.CommunityBrowserProgram;
        string address = currentSettings.CommunitySiteAddress;
        OSProgramManager programManager =
            FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);

        if (programManager == null
            || browserProgram == null
            || string.IsNullOrWhiteSpace(address))
        {
            ShowNotice($"{keyName} failed: DebugHotkeySettings references are incomplete.");
            Debug.LogWarning(
                $"{keyName} community navigation needs an OS program manager, Browser program, and community address.");
            return;
        }

        OSProgramWindow browserWindow = FindExistingProgramWindow(programManager, browserProgram);
        if (browserWindow == null)
            browserWindow = programManager.OpenProgram(browserProgram, true);
        else
            programManager.Activate(browserWindow);

        ProgramBrowserController browser = browserWindow != null
            ? browserWindow.GetComponentInChildren<ProgramBrowserController>(true)
            : null;
        if (browser == null || !browser.NavigateTo(address))
        {
            ShowNotice($"{keyName} failed: Could not open {address}.");
            Debug.LogWarning(
                $"{keyName} could not navigate Browser to '{address}'.",
                browserWindow != null ? browserWindow : programManager);
            return;
        }

        if (!TryCommunityAutoLogin(
                currentSettings,
                browserWindow,
                out string accountId,
                out NineOctoPageController page))
        {
            ShowNotice($"{keyName}: Opened {address}, but auto login failed.");
            Debug.LogWarning(
                $"{keyName} opened the community site, but no valid configured account could be logged in.",
                browser);
            return;
        }

        ShowNotice($"{keyName}: Opened {address} and logged in ({accountId}).");
        Debug.Log(
            $"[DebugHotkeyController] {keyName} opened the community site '{address}' and logged in as '{accountId}'.",
            page);
    }

    private static void TriggerReportAdvance(DebugHotkeySettings currentSettings)
    {
        string keyName = GetKeyName(currentSettings.ReportAdvanceKey);
        OSProgramManager programManager =
            FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);
        OSProgramWindow focusedWindow = programManager != null
            ? programManager.FocusedWindow
            : null;
        if (focusedWindow == null || !focusedWindow.IsOpen || focusedWindow.IsMinimized)
        {
            ShowNotice($"{keyName}: Focus a Diagram or Report window first.");
            Debug.Log($"[DebugHotkeyController] {keyName} ignored because no task window is focused.");
            return;
        }

        ProgramReportController report = focusedWindow != null
            ? focusedWindow.GetComponentInChildren<ProgramReportController>(true)
            : null;
        if (report != null)
        {
            string currentReportId = report.ReportData != null
                ? report.ReportData.ReportId
                : string.Empty;
            if (report.TryAdvanceToNextReportForDebug(out string nextReportId))
            {
                ShowNotice($"{keyName}: Advanced from {currentReportId} to {nextReportId}.");
                return;
            }

            ShowNotice($"{keyName}: Report {currentReportId} has no next report.");
            return;
        }

        OSProgramDefinition focusedProgram = focusedWindow.ProgramDefinition;
        StoryFlagSO reportUnlockedFlag = currentSettings.ReportUnlockedFlag;
        bool isEmptyDocumentStage = focusedProgram != null
            && focusedProgram.UsesAttachmentReceivedFlag
            && !focusedProgram.IsAttachmentReceived
            && reportUnlockedFlag != null
            && focusedProgram.UsesProgressFlag(reportUnlockedFlag);
        if (isEmptyDocumentStage)
        {
            if (StoryFlagStore.Instance == null)
            {
                ShowNotice($"{keyName} failed: Story flag store is unavailable.");
                Debug.LogWarning(
                    $"{keyName} Empty-to-Diagram transition needs an active StoryFlagStore.",
                    focusedProgram);
                return;
            }

            focusedProgram.MarkAttachmentReceived();
            ShowNotice($"{keyName}: Empty-to-Diagram transition started.");
            Debug.Log(
                $"[DebugHotkeyController] {keyName} started the Empty-to-Diagram transition.",
                focusedProgram);
            return;
        }

        OrgChartBoard board = focusedWindow.GetComponentInChildren<OrgChartBoard>(true);
        if (board == null)
        {
            ShowNotice($"{keyName}: Focused window is not Diagram or Report.");
            Debug.Log($"[DebugHotkeyController] {keyName} focused window has no supported task.");
            return;
        }

        StoryFlagStore flagStore = StoryFlagStore.Instance != null
            ? StoryFlagStore.Instance
            : FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);
        if (flagStore == null || reportUnlockedFlag == null)
        {
            ShowNotice($"{keyName} failed: Report transition settings are incomplete.");
            Debug.LogWarning(
                $"{keyName} Diagram-to-Report transition needs a StoryFlagStore and Report Unlocked flag.",
                board);
            return;
        }

        flagStore.SetFlag(reportUnlockedFlag, true);
        ShowNotice($"{keyName}: Diagram-to-Report transition started.");
        Debug.Log($"[DebugHotkeyController] {keyName} started the Diagram-to-Report transition.", board);
    }

    private static void TriggerFocusedTaskAutoFill(KeyCode key)
    {
        string keyName = GetKeyName(key);
        OSProgramManager programManager =
            FindFirstObjectByType<OSProgramManager>(FindObjectsInactive.Include);
        OSProgramWindow focusedWindow = programManager != null
            ? programManager.FocusedWindow
            : null;
        if (focusedWindow == null || !focusedWindow.IsOpen || focusedWindow.IsMinimized)
        {
            ShowNotice($"{keyName}: Focus a Diagram or Report window first.");
            Debug.Log($"[DebugHotkeyController] {keyName} ignored because no task window is focused.");
            return;
        }

        ProgramReportController report =
            focusedWindow.GetComponentInChildren<ProgramReportController>(true);
        if (report != null)
        {
            int filledCount = report.FillCorrectAnswersForDebug();
            ShowNotice(
                filledCount > 0
                    ? $"{keyName}: Filled {filledCount} report answers."
                    : $"{keyName}: Report is already complete.");
            Debug.Log(
                $"[ProgramReport] {keyName} auto-filled {filledCount} report answers.",
                report);
            return;
        }

        OrgChartBoard board = focusedWindow.GetComponentInChildren<OrgChartBoard>(true);
        if (board != null)
        {
            int filledCount = board.FillCorrectAnswersForDebug();
            bool answerDataUnavailable =
                filledCount == 0 && board.HasUnavailableCorrectAnswersForDebug();
            ShowNotice(
                filledCount > 0
                    ? $"{keyName}: Filled {filledCount} organization chart fields."
                    : answerDataUnavailable
                        ? $"{keyName}: Organization chart answer data is unavailable."
                    : $"{keyName}: Organization chart is already complete.");
            if (answerDataUnavailable)
            {
                Debug.LogError(
                    $"[ProgramDiagram] {keyName} could not auto-fill because answer data is unavailable.",
                    board);
            }
            else
            {
                Debug.Log(
                    $"[ProgramDiagram] {keyName} auto-filled {filledCount} organization chart fields.",
                    board);
            }
            return;
        }

        ShowNotice($"{keyName}: Focused window is not Diagram or Report.");
        Debug.Log($"[DebugHotkeyController] {keyName} focused window has no supported task.");
    }

    private static OSProgramWindow FindExistingProgramWindow(
        OSProgramManager programManager,
        OSProgramDefinition program)
    {
        OSProgramWindow focusedWindow = programManager.FocusedWindow;
        if (IsMatchingOpenProgramWindow(focusedWindow, program))
            return focusedWindow;

        ProgramBrowserController[] browsers =
            FindObjectsByType<ProgramBrowserController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        OSProgramWindow topmostWindow = null;
        int topmostSiblingIndex = int.MinValue;
        for (int i = 0; i < browsers.Length; i++)
        {
            OSProgramWindow window = browsers[i] != null
                ? browsers[i].GetComponentInParent<OSProgramWindow>(true)
                : null;
            if (!IsMatchingOpenProgramWindow(window, program))
                continue;

            int siblingIndex = window.transform.GetSiblingIndex();
            if (topmostWindow != null && siblingIndex <= topmostSiblingIndex)
                continue;

            topmostWindow = window;
            topmostSiblingIndex = siblingIndex;
        }

        return topmostWindow;
    }

    private static bool IsMatchingOpenProgramWindow(
        OSProgramWindow window,
        OSProgramDefinition program)
    {
        return window != null
            && window.IsOpen
            && window.ProgramDefinition == program
            && window.GetComponentInChildren<ProgramBrowserController>(true) != null;
    }

    private static bool TryCommunityAutoLogin(
        DebugHotkeySettings currentSettings,
        OSProgramWindow preferredWindow,
        out string accountId,
        out NineOctoPageController page)
    {
        accountId = string.Empty;
        page = null;
        if (preferredWindow != null)
        {
            NineOctoPageController[] focusedPages =
                preferredWindow.GetComponentsInChildren<NineOctoPageController>(false);
            for (int i = 0; i < focusedPages.Length; i++)
            {
                if (focusedPages[i] != null && focusedPages[i].isActiveAndEnabled)
                {
                    page = focusedPages[i];
                    break;
                }
            }
        }

        if (page == null)
        {
            NineOctoPageController[] activePages =
                FindObjectsByType<NineOctoPageController>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
            for (int i = 0; i < activePages.Length; i++)
            {
                if (activePages[i] != null && activePages[i].isActiveAndEnabled)
                {
                    page = activePages[i];
                    break;
                }
            }
        }

        return page != null
            && page.TryDebugAutoLogin(
                currentSettings.CommunityAutoLoginAccountId,
                out accountId);
    }

    private void ReloadSceneThenLoad(KeyCode key)
    {
        string keyName = GetKeyName(key);
        reloadInProgress = true;
        ShowNotice($"{keyName}: Saving current state and restarting scene...");

        if (!GameSaveService.SaveAutosave())
        {
            reloadInProgress = false;
            ShowNotice($"{keyName} failed: Current state could not be saved.");
            Debug.LogWarning($"{keyName} scene restart was cancelled because the current state could not be autosaved.");
            return;
        }

        string savedPath = GameSaveService.AutosavePath;
        PlaygroundStartupRequest.RequestLoadSaveData(savedPath);
        Scene activeScene = SceneManager.GetActiveScene();

        Debug.Log(
            $"[DebugHotkeyController] {keyName} saved the current state to '{savedPath}' and is restarting scene '{activeScene.name}'.");

        if (activeScene.buildIndex >= 0)
            SceneManager.LoadScene(activeScene.buildIndex);
        else
            SceneManager.LoadScene(activeScene.name);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!string.Equals(scene.name, OsSceneName, System.StringComparison.Ordinal))
        {
            osCrtPreviewPresenter = null;
            osCrtPreviewEnabled = false;
        }

        if (!reloadInProgress)
            return;

        reloadInProgress = false;
        DebugHotkeySettings currentSettings = GetSettings();
        string keyName = GetKeyName(
            currentSettings != null
                ? currentSettings.ReloadAndLoadKey
                : KeyCode.None);
        ShowNotice($"{keyName}: Scene restarted. Restoring the saved state...");
    }

    private static string GetKeyName(KeyCode key)
    {
        return key == KeyCode.None ? "Unbound" : key.ToString();
    }

    private static void ShowNotice(string message, float duration = 3.5f)
    {
        if (instance == null)
            return;

        instance.noticeText = message;
        instance.noticeExpiresAt = Time.unscaledTime + Mathf.Max(0.25f, duration);
    }
}
