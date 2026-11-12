using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

// Pages with dynamic content can report their document height without measuring
// fixed overlays or feeding the previous root height back into the next layout.
public interface IProgramBrowserDocumentPage
{
    float DocumentHeight { get; }
}

public interface IProgramBrowserHistoryPage
{
    event Action BrowserHistoryStateChanged;
    event Action<RectTransform> BrowserRevealRequested;

    object CaptureBrowserHistoryState();
    bool RestoreBrowserHistoryState(object state);
    string BrowserHistoryStateKey { get; }
    string CaptureBrowserHistoryStateJson();
    bool RestoreBrowserHistoryStateJson(string json);
}

[DisallowMultipleComponent]
public class ProgramBrowserController : MonoBehaviour, IOSProgramWindowSaveState
{
    private const string NineOctoAddress = "nineocto.com";
    private const string PandoraEndingAddress = "curiositykilledthecat.com";
    private const string PandoraEndingSignalId = "ending_pandora";
    private const string EmailHistoryStateKey = "browser.email";
    private const string ExperimentalRecordsHistoryStateKey = "browser.experimental-records";

    [SerializeField] private TMP_InputField addressInput = null;
    [SerializeField] private Button backButton = null;
    [SerializeField] private Button forwardButton = null;
    [SerializeField] private Sprite backButtonEnabledSprite = null;
    [SerializeField] private Sprite forwardButtonEnabledSprite = null;
    [SerializeField] private Button searchButton = null;
    [SerializeField] private RectTransform favoriteGroup = null;
    [SerializeField] private ProgramBrowserFavoriteItem favoriteItemPrefab = null;
    [SerializeField] private RectTransform pageRoot = null;
    [SerializeField] private ScrollRect scrollRect = null;
    [SerializeField] private RectTransform scrollContent = null;
    [SerializeField] private RectTransform overlayRoot = null;
    [SerializeField] private bool enableMouseHistoryButtons = true;
    [SerializeField] private bool playPageReveal = true;
    [SerializeField] private ProgramBrowserPageReveal pageReveal = null;
    [SerializeField] private GameObject fallbackPagePrefab = null;
    [SerializeField] private GameObject initialEmptyPagePrefab = null;
    [SerializeField] private ProgramBrowserSiteData initialPage = null;
    [SerializeField] private ProgramBrowserSiteCatalog siteCatalog = null;
    [SerializeField] private ProgramBrowserPathRouteSO[] pathRoutes = Array.Empty<ProgramBrowserPathRouteSO>();
    [SerializeField, HideInInspector] private ProgramBrowserSiteData[] sites = Array.Empty<ProgramBrowserSiteData>();
    [SerializeField] private bool emitInvestigationEvents = true;
    [SerializeField] private ProgramBrowserSiteData[] importantInvestigationSites = Array.Empty<ProgramBrowserSiteData>();

    private GameObject currentPageInstance;
    private RectTransform currentPageRect;
    private ProgramBrowserPageLayout currentPageLayout;
    private ProgramOfficialController currentOfficialController;
    private NineOctoPageController currentNineOctoController;
    private ExperimentalRecordsPageController currentExperimentalRecordsController;
    private IProgramBrowserHistoryPage currentHistoryPage;
    private float currentReportedDocumentHeight;
    private Vector2 currentMinimumDocumentSize;
    private Vector2 lastViewportSize;
    private Vector2 lastContentSize;
    private OSProgramWindow owningWindow;
    private OSProgramManager programManager;
    private ProgramBrowserSiteData currentSite;
    private string currentAddress = string.Empty;
    private Image backButtonImage;
    private Image forwardButtonImage;
    private Sprite backButtonDisabledSprite;
    private Sprite forwardButtonDisabledSprite;
    private bool hasCachedHistoryButtonSprites;
    private readonly List<GameObject> favoriteItemInstances = new List<GameObject>();
    private readonly List<GameObject> mountedOverlayObjects = new List<GameObject>();
    private readonly Stack<BrowserHistoryEntry> backHistory = new Stack<BrowserHistoryEntry>();
    private readonly Stack<BrowserHistoryEntry> forwardHistory = new Stack<BrowserHistoryEntry>();
    private BrowserHistoryEntry currentHistoryEntry;
    private bool hasLoadedPage;
    private bool showingFallbackPage;
    private bool isRestoringHistory;
    private string routingStatus = string.Empty;
    private static bool pandoraEndingStarted;

    private sealed class BrowserHistoryEntry
    {
        public ProgramBrowserSiteData Site;
        public string Address;
        public object PageState;
        public string RouteKey;
        public string PageStateKey;
        public string PageStateJson;
    }

    public ProgramBrowserSiteData CurrentSite => currentSite;
    public string CurrentPageDisplayName => currentSite != null
        ? currentSite.SiteName
        : string.Empty;
    public virtual bool IsDarkWebBrowser => false;
    public string RoutingStatus => routingStatus;
    public virtual string SaveStateKey => "program.browser";
    public event Action<ProgramBrowserSiteData> CurrentSiteChanged;
    public event Action<ProgramBrowserSiteData, string> SiteVisited;
    public event Action<string> RoutingStatusChanged;
    protected virtual bool DisableFavoriteFeatures => false;

    protected virtual void Awake()
    {
        CacheReferences();
        RegisterSavedPhotoSourcesFromKnownSites();
        EnsureButtons();
        EnsurePageReveal();
        EnsureScrollStructure();
        BindControls();
        CacheHistoryButtonSprites();
        WebRuntime.Changed += HandleWebRuntimeChanged;
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        if (DisableFavoriteFeatures)
            DisableFavorites();
        else
        {
            RefreshFavoriteList();
        }

        RefreshHistoryButtons();

        if (initialPage != null)
            NavigateTo(initialPage.Address, false);
        else
            LoadInitialEmptyPage();
    }

    private void Update()
    {
        if (!IsFocusedBrowser())
            return;

        if (Input.GetKeyDown(KeyCode.D)
            && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            ToggleCurrentFavorite();

        if (!enableMouseHistoryButtons) return;

        if (Input.GetKeyDown(KeyCode.Mouse3))
            NavigateBack();
        else if (Input.GetKeyDown(KeyCode.Mouse4))
            NavigateForward();
    }

    private void LateUpdate()
    {
        RefreshAddressPlaceholderVisibility();

        if (!hasLoadedPage)
            return;

        SyncOverlayRootToContentWrapper();

        if (showingFallbackPage)
        {
            ApplyFallbackContentSizeIfViewportChanged();
            return;
        }

        RectTransform viewport = GetViewport();
        if (viewport == null)
            return;

        Vector2 viewportSize = viewport.rect.size;
        Vector2 contentSize = CalculateContentSize(currentMinimumDocumentSize);
        if (Approximately(viewportSize, lastViewportSize) && Approximately(contentSize, lastContentSize))
            return;

        ApplyContentSize(currentMinimumDocumentSize);
    }

    // Fixed page UI can call this after the canvas/ScrollRects finish laying out.
    // Use one current document width for both the feed and its mounted overlays.
    public void SynchronizeDocumentLayout()
    {
        if (!hasLoadedPage || showingFallbackPage) return;
        RectTransform viewport = GetViewport();
        if (viewport == null) return;
        Vector2 contentSize = CalculateContentSize(currentMinimumDocumentSize);
        if (!Approximately(viewport.rect.size, lastViewportSize) || !Approximately(contentSize, lastContentSize))
            ApplyContentSize(currentMinimumDocumentSize);
        SyncOverlayRootToContentWrapper();
    }

    private void RefreshAddressPlaceholderVisibility()
    {
        if (addressInput == null || addressInput.placeholder == null)
            return;

        bool shouldShow = !addressInput.isFocused
            && string.IsNullOrEmpty(addressInput.text);
        if (addressInput.placeholder.enabled != shouldShow)
            addressInput.placeholder.enabled = shouldShow;
    }

    private void OnDestroy()
    {
        WebRuntime.Changed -= HandleWebRuntimeChanged;
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnsubscribeCurrentPageEvents();
        UnbindControls();
    }

    public void NavigateFromInput()
    {
        NavigateTo(addressInput != null ? addressInput.text : string.Empty);
    }

    public bool NavigateBack()
    {
        if (backHistory.Count <= 0)
            return false;

        BrowserHistoryEntry target = backHistory.Pop();
        BrowserHistoryEntry current = CaptureCurrentHistoryEntry();
        if (current != null)
            forwardHistory.Push(current);

        if (RestoreHistoryEntry(target))
        {
            RefreshHistoryButtons();
            return true;
        }

        if (current != null && forwardHistory.Count > 0)
            forwardHistory.Pop();

        backHistory.Push(target);
        RefreshHistoryButtons();
        return false;
    }

    public bool NavigateForward()
    {
        if (forwardHistory.Count <= 0)
            return false;

        BrowserHistoryEntry target = forwardHistory.Pop();
        BrowserHistoryEntry current = CaptureCurrentHistoryEntry();
        if (current != null)
            backHistory.Push(current);

        if (RestoreHistoryEntry(target))
        {
            RefreshHistoryButtons();
            return true;
        }

        if (current != null && backHistory.Count > 0)
            backHistory.Pop();

        forwardHistory.Push(target);
        RefreshHistoryButtons();
        return false;
    }

    public bool NavigateTo(string rawAddress)
    {
        return NavigateTo(rawAddress, true);
    }

    public string CaptureWindowStateJson()
    {
        BrowserHistoryEntry current = CaptureCurrentHistoryEntry();
        ProgramBrowserWindowSnapshot snapshot = new ProgramBrowserWindowSnapshot
        {
            address = currentAddress ?? string.Empty,
            routeKey = GetCurrentRouteKeyForSave(),
            current = ExportHistoryEntry(current)
        };

        AppendHistorySnapshots(backHistory, snapshot.backHistory);
        AppendHistorySnapshots(forwardHistory, snapshot.forwardHistory);

        return JsonUtility.ToJson(snapshot);
    }

    public void RestoreWindowStateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        ProgramBrowserWindowSnapshot snapshot = JsonUtility.FromJson<ProgramBrowserWindowSnapshot>(json);
        if (snapshot == null)
            return;

        backHistory.Clear();
        forwardHistory.Clear();

        ProgramBrowserHistoryEntrySnapshot currentSnapshot = snapshot.current;
        if (currentSnapshot == null || string.IsNullOrWhiteSpace(currentSnapshot.address))
        {
            currentSnapshot = new ProgramBrowserHistoryEntrySnapshot
            {
                address = snapshot.address,
                routeKey = snapshot.routeKey
            };
        }

        BrowserHistoryEntry current = ImportHistoryEntry(currentSnapshot);
        if (current != null)
            RestoreHistoryEntry(current);

        RestoreHistoryStack(snapshot.backHistory, backHistory);
        RestoreHistoryStack(snapshot.forwardHistory, forwardHistory);
        RefreshHistoryButtons();
    }

    protected bool NavigateTo(string rawAddress, bool emitInvestigationEvent)
    {
        return NavigateTo(rawAddress, emitInvestigationEvent, null);
    }

    protected bool NavigateToWithRouteKey(string rawAddress, string routeKey)
    {
        return NavigateTo(rawAddress, true, routeKey);
    }

    protected bool RestoreSavedAddress(string rawAddress, string routeKey)
    {
        return NavigateTo(rawAddress, false, routeKey);
    }

    protected virtual string GetCurrentRouteKeyForSave()
    {
        return string.Empty;
    }

    private bool NavigateTo(string rawAddress, bool emitInvestigationEvent, string routeKey)
    {
        string normalizedAddress = NormalizeAddress(rawAddress);
        string pathRouteAddress = NormalizePathRouteAddress(rawAddress);
        ProgramBrowserSiteData site = FindSite(pathRouteAddress, out bool matchedPathRoute);

        if (!matchedPathRoute
            && site == null
            && !string.Equals(pathRouteAddress, normalizedAddress, StringComparison.Ordinal))
        {
            site = FindSite(normalizedAddress);
        }

        if (matchedPathRoute)
            normalizedAddress = pathRouteAddress;

        if (!isRestoringHistory)
        {
            BrowserHistoryEntry current = CaptureCurrentHistoryEntry();
            if (current != null)
                backHistory.Push(current);

            forwardHistory.Clear();
        }

        if (site == null)
            return FailNavigation(normalizedAddress, GetHostNotFoundStatus(normalizedAddress));

        if (!CanNavigateToSite(site, normalizedAddress, routeKey, out string failureStatus))
            return FailNavigation(normalizedAddress, failureStatus);

        GameObject pagePrefab = site.PagePrefab;
        if (pagePrefab == null)
        {
            FailNavigation(normalizedAddress, "HOST HAS NO PAGE");
            RefreshHistoryButtons();
            Debug.LogWarning($"Browser site has no page prefab: {site.Address}", this);
            return false;
        }

        LoadSite(site, pagePrefab);
        SetCurrentSite(site);
        currentAddress = normalizedAddress;
        currentHistoryEntry = CreateHistoryEntry(site, normalizedAddress);
        RecordVisitAndAutoFavorite(site, normalizedAddress);
        SiteVisited?.Invoke(site, normalizedAddress);
        RansomwareController.TryHandleBrowserSiteVisited(normalizedAddress);
        TryHandlePandoraEndingSiteVisited(normalizedAddress);
        SetRoutingStatus(GetRoutingStatusForSite(site, routeKey));
        RaiseNineOctoEnteredIfNeeded(normalizedAddress, emitInvestigationEvent);
        RaiseInvestigationSiteVisitedIfNeeded(site, normalizedAddress, emitInvestigationEvent);

        if (addressInput != null)
            addressInput.SetTextWithoutNotify(normalizedAddress);

        RefreshHistoryButtons();
        return true;
    }

    private void TryHandlePandoraEndingSiteVisited(string normalizedAddress)
    {
        if (pandoraEndingStarted)
            return;

        if (!string.Equals(normalizedAddress, PandoraEndingAddress, StringComparison.Ordinal))
            return;

        pandoraEndingStarted = true;
        EndingSignalBus.Raise(PandoraEndingSignalId);
    }

    private void RecordVisitAndAutoFavorite(ProgramBrowserSiteData site, string normalizedAddress)
    {
        bool isFirstVisit = !WebsiteSessionState.HasVisited(normalizedAddress);
        WebsiteSessionState.MarkVisited(normalizedAddress);

        if (isFirstVisit
            && !DisableFavoriteFeatures
            && site != null
            && site.AddToFavoritesOnFirstVisit)
        {
            WebRuntime.Cookies.AddBrowserFavorite(normalizedAddress);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPandoraEndingRuntime()
    {
        pandoraEndingStarted = false;
    }

    private bool FailNavigation(string normalizedAddress, string status)
    {
        LoadFallbackPage(normalizedAddress);
        SetCurrentSite(null);
        currentAddress = normalizedAddress;
        currentHistoryEntry = CreateHistoryEntry(null, normalizedAddress);
        SetRoutingStatus(status);

        if (addressInput != null)
            addressInput.SetTextWithoutNotify(normalizedAddress);

        RefreshHistoryButtons();
        return false;
    }

    protected void SetRoutingStatus(string status)
    {
        status = status ?? string.Empty;
        if (string.Equals(routingStatus, status, StringComparison.Ordinal))
            return;

        routingStatus = status;
        RoutingStatusChanged?.Invoke(routingStatus);
    }

    protected virtual bool CanNavigateToSite(
        ProgramBrowserSiteData site,
        string normalizedAddress,
        string routeKey,
        out string failureStatus)
    {
        if (!IsDarkWebBrowser
            && normalizedAddress.EndsWith(".mos", StringComparison.OrdinalIgnoreCase))
        {
            failureStatus = "DARK BROWSER REQUIRED";
            return false;
        }

        failureStatus = string.Empty;
        return true;
    }

    protected virtual string GetHostNotFoundStatus(string normalizedAddress)
    {
        return "HOST NOT FOUND";
    }

    protected virtual string GetRoutingStatusForSite(ProgramBrowserSiteData site, string routeKey)
    {
        return string.Empty;
    }

    private void RaiseInvestigationSiteVisitedIfNeeded(
        ProgramBrowserSiteData site,
        string normalizedAddress,
        bool emitInvestigationEvent)
    {
        if (!emitInvestigationEvents || !emitInvestigationEvent || !IsImportantInvestigationSite(site))
            return;

        InvestigationEventBus.Raise("site.visited.important", this, normalizedAddress);
    }

    private void RaiseNineOctoEnteredIfNeeded(string normalizedAddress, bool emitInvestigationEvent)
    {
        if (!emitInvestigationEvents || !emitInvestigationEvent)
            return;

        if (string.Equals(normalizedAddress, NineOctoAddress, StringComparison.Ordinal))
            InvestigationEventBus.Raise("site.entered", this, NineOctoAddress);
    }

    private bool IsImportantInvestigationSite(ProgramBrowserSiteData site)
    {
        if (site == null)
            return false;

        if (importantInvestigationSites != null && importantInvestigationSites.Length > 0)
        {
            for (int i = 0; i < importantInvestigationSites.Length; i++)
            {
                if (importantInvestigationSites[i] == site)
                    return true;
            }

            return false;
        }

        string normalizedAddress = NormalizeAddress(site.Address);
        return string.Equals(normalizedAddress, "mysteric.com", StringComparison.Ordinal)
            || string.Equals(normalizedAddress, "nineocto.com", StringComparison.Ordinal)
            || string.Equals(normalizedAddress, "selcatnetenin.com", StringComparison.Ordinal);
    }

    private BrowserHistoryEntry CaptureCurrentHistoryEntry()
    {
        if (!hasLoadedPage || currentHistoryEntry == null)
            return null;

        return CreateHistoryEntry(
            currentHistoryEntry.Site,
            currentHistoryEntry.Address);
    }

    private BrowserHistoryEntry CreateHistoryEntry(ProgramBrowserSiteData site, string address)
    {
        return new BrowserHistoryEntry
        {
            Site = site,
            Address = address ?? string.Empty,
            RouteKey = GetCurrentRouteKeyForSave(),
            PageState = currentHistoryPage != null
                ? currentHistoryPage.CaptureBrowserHistoryState()
                : null,
            PageStateKey = currentHistoryPage != null
                ? currentHistoryPage.BrowserHistoryStateKey
                : string.Empty,
            PageStateJson = currentHistoryPage != null
                ? currentHistoryPage.CaptureBrowserHistoryStateJson()
                : string.Empty
        };
    }

    private bool RestoreHistoryEntry(BrowserHistoryEntry entry)
    {
        if (entry == null)
            return false;

        isRestoringHistory = true;

        try
        {
            bool sameSite = entry.Site != null
                && entry.Site == currentSite
                && currentPageInstance != null;

            if (!sameSite)
            {
                if (entry.Site != null && entry.Site.PagePrefab != null)
                {
                    LoadSite(entry.Site, entry.Site.PagePrefab);
                    SetCurrentSite(entry.Site);
                }
                else
                {
                    LoadFallbackPage(entry.Address);
                    SetCurrentSite(null);
                }
            }

            currentAddress = entry.Address ?? string.Empty;
            SetRoutingStatus(GetRoutingStatusForSite(entry.Site, entry.RouteKey));

            if (addressInput != null)
                addressInput.SetTextWithoutNotify(currentAddress);

            if (entry.PageState != null
                && currentHistoryPage != null
                && !currentHistoryPage.RestoreBrowserHistoryState(entry.PageState))
            {
                return false;
            }

            if (entry.PageState == null
                && currentHistoryPage != null
                && !string.IsNullOrWhiteSpace(entry.PageStateKey)
                && string.Equals(currentHistoryPage.BrowserHistoryStateKey, entry.PageStateKey, StringComparison.Ordinal)
                && !currentHistoryPage.RestoreBrowserHistoryStateJson(entry.PageStateJson ?? string.Empty))
            {
                return false;
            }

            currentHistoryEntry = CreateHistoryEntry(entry.Site, currentAddress);
            ResetScrollToTop();
            RefreshHistoryButtons();
            return true;
        }
        finally
        {
            isRestoringHistory = false;
        }
    }

    private ProgramBrowserHistoryEntrySnapshot ExportHistoryEntry(BrowserHistoryEntry entry)
    {
        if (entry == null)
            return new ProgramBrowserHistoryEntrySnapshot();

        bool persistPageState = ShouldPersistPageState(entry.PageStateKey);
        return new ProgramBrowserHistoryEntrySnapshot
        {
            address = entry.Address ?? string.Empty,
            routeKey = entry.RouteKey ?? string.Empty,
            pageStateKey = persistPageState ? entry.PageStateKey ?? string.Empty : string.Empty,
            pageStateJson = persistPageState ? entry.PageStateJson ?? string.Empty : string.Empty
        };
    }

    private void AppendHistorySnapshots(
        Stack<BrowserHistoryEntry> history,
        List<ProgramBrowserHistoryEntrySnapshot> snapshots)
    {
        foreach (BrowserHistoryEntry entry in history)
            snapshots.Add(ExportHistoryEntry(entry));
    }

    private BrowserHistoryEntry ImportHistoryEntry(ProgramBrowserHistoryEntrySnapshot snapshot)
    {
        if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.address))
            return null;

        string normalizedAddress = NormalizeAddress(snapshot.address);
        ProgramBrowserSiteData site = FindSite(snapshot.address, out _);
        if (site == null)
            site = FindSite(normalizedAddress);
        bool persistPageState = ShouldPersistPageState(snapshot.pageStateKey);

        return new BrowserHistoryEntry
        {
            Site = site,
            Address = snapshot.address,
            RouteKey = snapshot.routeKey,
            PageStateKey = persistPageState ? snapshot.pageStateKey : string.Empty,
            PageStateJson = persistPageState ? snapshot.pageStateJson : string.Empty
        };
    }

    internal static bool ShouldPersistPageState(string pageStateKey)
    {
        return !string.Equals(pageStateKey, EmailHistoryStateKey, StringComparison.Ordinal)
            && !string.Equals(pageStateKey, ExperimentalRecordsHistoryStateKey, StringComparison.Ordinal);
    }

    private void RestoreHistoryStack(
        List<ProgramBrowserHistoryEntrySnapshot> snapshots,
        Stack<BrowserHistoryEntry> history)
    {
        if (snapshots == null)
            return;

        for (int i = snapshots.Count - 1; i >= 0; i--)
        {
            BrowserHistoryEntry entry = ImportHistoryEntry(snapshots[i]);
            if (entry != null)
                history.Push(entry);
        }
    }

    private void SetCurrentSite(ProgramBrowserSiteData site)
    {
        if (currentSite == site)
            return;

        currentSite = site;
        RefreshWindowStateText();
        CurrentSiteChanged?.Invoke(currentSite);
    }

    private void RefreshWindowStateText()
    {
        if (owningWindow == null)
            owningWindow = GetComponentInParent<OSProgramWindow>(true);

        if (owningWindow == null)
            return;

        string pageName = CurrentPageDisplayName;
        if (string.IsNullOrWhiteSpace(pageName))
            owningWindow.ClearStateTextOverride();
        else
            owningWindow.SetStateTextOverride(pageName);
    }

    public static bool HasVisited(string address)
    {
        return WebsiteSessionState.HasVisited(address);
    }

    public static string NormalizeAddress(string address)
    {
        return WebsiteSessionState.NormalizeSiteKey(address);
    }

    private static string NormalizePathRouteAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return string.Empty;

        string normalized = address.Trim().ToLowerInvariant();
        if (normalized.StartsWith("https://", StringComparison.Ordinal))
            return normalized.Substring("https://".Length);

        if (normalized.StartsWith("http://", StringComparison.Ordinal))
            return normalized.Substring("http://".Length);

        return normalized;
    }

    private void BindControls()
    {
        UnbindControls();

        if (backButton != null)
            backButton.onClick.AddListener(HandleBack);

        if (forwardButton != null)
            forwardButton.onClick.AddListener(HandleForward);

        if (searchButton != null)
            searchButton.onClick.AddListener(NavigateFromInput);

        if (addressInput != null)
            addressInput.onSubmit.AddListener(HandleSubmit);
    }

    private void UnbindControls()
    {
        if (backButton != null)
            backButton.onClick.RemoveListener(HandleBack);

        if (forwardButton != null)
            forwardButton.onClick.RemoveListener(HandleForward);

        if (searchButton != null)
            searchButton.onClick.RemoveListener(NavigateFromInput);

        if (addressInput != null)
            addressInput.onSubmit.RemoveListener(HandleSubmit);
    }

    private void HandleSubmit(string _)
    {
        NavigateFromInput();
    }

    private void HandleBack()
    {
        NavigateBack();
    }

    private void HandleForward()
    {
        NavigateForward();
    }

    private void CacheReferences()
    {
        Transform searchScope = GetSearchScope();

        if (addressInput == null)
            addressInput = FindComponentInChildrenByName<TMP_InputField>(searchScope, "InputField");

        TMPInputFieldImeSupport.Ensure(addressInput);

        if (backButton == null)
            backButton = FindComponentInChildrenByName<Button>(searchScope, "Back");

        if (forwardButton == null)
            forwardButton = FindComponentInChildrenByName<Button>(searchScope, "Forward");

        if (searchButton == null)
            searchButton = FindComponentInChildrenByName<Button>(searchScope, "SearchButton");

        if (favoriteGroup == null)
            favoriteGroup = FindRectTransformByName(searchScope, "FavoriteGroup");

        if (pageRoot == null)
        {
            pageRoot = FindRectTransformByName(searchScope, "Page");

            if (pageRoot == null && string.Equals(name, "Page", StringComparison.Ordinal))
                pageRoot = transform as RectTransform;
        }

        if (scrollRect == null && pageRoot != null)
            scrollRect = pageRoot.GetComponentInChildren<BrowserScrollRect>(true);

        if (scrollRect == null && pageRoot != null)
            scrollRect = pageRoot.GetComponentInChildren<ScrollRect>(true);

        if (scrollContent == null && scrollRect != null)
            scrollContent = scrollRect.content;

        if (overlayRoot == null)
            overlayRoot = FindRectTransformByName(searchScope, "OverlayRoot");

        if (owningWindow == null)
            owningWindow = GetComponentInParent<OSProgramWindow>(true);

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();
    }

    private void EnsureButtons()
    {
        EnsureButton(ref backButton, "Back");
        EnsureButton(ref forwardButton, "Forward");
        EnsureButton(ref searchButton, "SearchButton");
    }

    private void EnsureButton(ref Button button, string objectName)
    {
        if (button != null)
            return;

        Transform searchScope = GetSearchScope();
        RectTransform buttonTransform = FindRectTransformByName(searchScope, objectName);
        if (buttonTransform == null)
            return;

        button = buttonTransform.GetComponent<Button>();
        if (button == null)
            button = buttonTransform.gameObject.AddComponent<Button>();

        if (button.targetGraphic == null)
            button.targetGraphic = buttonTransform.GetComponent<Graphic>();
    }

    private void EnsureScrollStructure()
    {
        if (pageRoot == null)
            return;

        if (scrollRect == null)
            scrollRect = pageRoot.GetComponent<BrowserScrollRect>();

        if (scrollRect == null)
            scrollRect = pageRoot.GetComponent<ScrollRect>();

        if (scrollRect == null)
            scrollRect = pageRoot.gameObject.AddComponent<BrowserScrollRect>();

        if (pageRoot.GetComponent<RectMask2D>() == null)
            pageRoot.gameObject.AddComponent<RectMask2D>();

        if (scrollContent == null)
            scrollContent = scrollRect.content;

        if (scrollContent == null)
            scrollContent = FindDirectChildRectTransform(pageRoot, "Content");

        if (scrollContent == null)
        {
            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(pageRoot, false);
            scrollContent = contentObject.GetComponent<RectTransform>();
        }

        ConfigureTopLeftRect(scrollContent);

        scrollRect.viewport = pageRoot;
        scrollRect.content = scrollContent;
        scrollRect.horizontal = true;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = true;
        scrollRect.scrollSensitivity = 24f;
    }

    private void LoadSite(ProgramBrowserSiteData site, GameObject pagePrefab)
    {
        EnsureScrollStructure();

        if (scrollContent == null)
            return;

        ClearCurrentPage();
        showingFallbackPage = false;

        currentPageInstance = Instantiate(pagePrefab, scrollContent);
        SavedPhotoRuntime.RegisterSourcesInHierarchy(currentPageInstance);
        currentMinimumDocumentSize = Vector2.zero;

        if (currentPageInstance.TryGetComponent(out RectTransform pageRect))
        {
            currentPageRect = pageRect;
            ConfigureStretchWidthTopRect(pageRect);
        }

        currentPageLayout = currentPageInstance.GetComponentInChildren<ProgramBrowserPageLayout>(true);
        if (currentPageLayout != null)
        {
            currentPageLayout.ApplyLayoutNow();
            currentMinimumDocumentSize.x = currentPageLayout.EffectiveMinimumContentWidth;
        }

        SyncOverlayRootToContentWrapper();
        MountCurrentPageOverlays();
        SubscribeCurrentPageEvents();
        ApplyContentSize(currentMinimumDocumentSize);

        if (currentOfficialController != null)
            currentOfficialController.RefreshCurrentPageHeight();

        if (scrollRect != null)
            ResetScrollToTop();

        hasLoadedPage = true;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
        PlayReveal(currentPageRect);
    }

    private void LoadFallbackPage(string normalizedAddress)
    {
        EnsureScrollStructure();

        if (scrollContent == null)
            return;

        ClearCurrentPage();
        showingFallbackPage = true;

        if (fallbackPagePrefab == null)
        {
            hasLoadedPage = false;
            Debug.LogWarning($"Unknown browser address: {normalizedAddress}", this);
            return;
        }

        currentPageInstance = Instantiate(fallbackPagePrefab, scrollContent);

        if (currentPageInstance.TryGetComponent(out RectTransform pageRect))
        {
            currentPageRect = pageRect;
            ConfigureStretchWidthTopRect(pageRect);
        }
        else
        {
            currentPageRect = null;
        }

        MountCurrentPageOverlays();
        SubscribeCurrentPageEvents();
        ApplyFallbackContentSize();

        if (scrollRect != null)
            ResetScrollToTop();

        hasLoadedPage = true;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
        PlayReveal(currentPageRect);
    }

    private void LoadInitialEmptyPage()
    {
        EnsureScrollStructure();

        if (scrollContent == null || initialEmptyPagePrefab == null)
            return;

        ClearCurrentPage();
        showingFallbackPage = true;
        currentPageInstance = Instantiate(initialEmptyPagePrefab, scrollContent);

        if (currentPageInstance.TryGetComponent(out RectTransform pageRect))
        {
            currentPageRect = pageRect;
            ConfigureStretchWidthTopRect(pageRect);
        }
        else
        {
            currentPageRect = null;
        }

        ApplyFallbackContentSize();

        if (scrollRect != null)
            ResetScrollToTop();

        hasLoadedPage = true;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);
        PlayReveal(currentPageRect);
    }

    private void RefreshFavoriteList()
    {
        if (DisableFavoriteFeatures)
        {
            DisableFavorites();
            return;
        }

        if (favoriteGroup == null)
            favoriteGroup = FindRectTransformByName(GetSearchScope(), "FavoriteGroup");

        ClearFavoriteItems();

        if (favoriteItemPrefab == null || favoriteGroup == null)
            return;

        IReadOnlyList<string> favorites = WebRuntime.Cookies.GetBrowserFavorites();
        for (int i = 0; i < favorites.Count; i++)
        {
            string address = favorites[i];
            ProgramBrowserSiteData site = FindSite(address);
            ProgramBrowserFavoriteItem favoriteItem = Instantiate(favoriteItemPrefab, favoriteGroup);
            favoriteItem.Configure(
                address,
                site != null ? site.FavoriteName : address,
                site != null ? site.Icon : null,
                address => NavigateTo(address),
                site != null ? site.FavoriteIconEffectTemplate : null);
            favoriteItemInstances.Add(favoriteItem.gameObject);
        }
    }

    public void ToggleCurrentFavorite()
    {
        if (DisableFavoriteFeatures || currentSite == null || showingFallbackPage
            || string.IsNullOrEmpty(currentAddress) || Time.timeScale <= 0f || !IsFocusedBrowser()) return;
        if (WebRuntime.Cookies.IsBrowserFavorite(currentAddress))
            WebRuntime.Cookies.RemoveBrowserFavorite(currentAddress);
        else
            WebRuntime.Cookies.AddBrowserFavorite(currentAddress);
    }

    private void ClearFavoriteItems()
    {
        for (int i = 0; i < favoriteItemInstances.Count; i++)
        {
            if (favoriteItemInstances[i] != null)
                Destroy(favoriteItemInstances[i]);
        }

        favoriteItemInstances.Clear();
    }

    private void HandleWebRuntimeChanged(WebRuntimeChange change)
    {
        if (change != null && change.Store != WebRuntimeStore.All && change.Store != WebRuntimeStore.Cookie)
            return;
        if (change != null
            && change.Store == WebRuntimeStore.Cookie
            && !string.Equals(
                change.StateKey,
                WebCookieStore.BrowserFavoriteStateKey,
                StringComparison.Ordinal))
        {
            return;
        }

        RefreshFavoriteList();
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshWindowStateText();

        if (!DisableFavoriteFeatures)
            RefreshFavoriteList();
    }

    private void DisableFavorites()
    {
        ClearFavoriteItems();

        if (favoriteGroup != null)
            favoriteGroup.gameObject.SetActive(false);
    }

    private void ClearCurrentPage()
    {
        StopReveal();
        UnsubscribeCurrentPageEvents();
        ClearMountedOverlays();

        if (currentPageInstance != null)
        {
            Destroy(currentPageInstance);
            currentPageInstance = null;
        }

        currentPageRect = null;
        currentPageLayout = null;
        currentReportedDocumentHeight = 0f;

        if (scrollContent == null)
            return;

        for (int i = scrollContent.childCount - 1; i >= 0; i--)
            Destroy(scrollContent.GetChild(i).gameObject);
    }

    private void MountCurrentPageOverlays()
    {
        if (currentPageInstance == null || overlayRoot == null)
            return;

        BrowserOverlayElement[] elements =
            currentPageInstance.GetComponentsInChildren<BrowserOverlayElement>(true);

        for (int i = 0; i < elements.Length; i++)
        {
            BrowserOverlayElement element = elements[i];
            if (element == null)
                continue;

            GameObject overlayObject = element.gameObject;
            element.Mount(overlayRoot);
            mountedOverlayObjects.Add(overlayObject);
        }
    }

    private void SyncOverlayRootToContentWrapper()
    {
        if (overlayRoot == null || currentPageLayout == null)
            return;

        RectTransform contentWrapper = currentPageLayout.ContentWrapper;
        RectTransform overlayParent = overlayRoot.parent as RectTransform;
        if (contentWrapper == null || overlayParent == null)
            return;

        Vector3[] worldCorners = new Vector3[4];
        contentWrapper.GetWorldCorners(worldCorners);

        Vector3 localBottomLeft = overlayParent.InverseTransformPoint(worldCorners[0]);
        Vector3 localTopRight = overlayParent.InverseTransformPoint(worldCorners[2]);
        float left = Mathf.Min(localBottomLeft.x, localTopRight.x);
        float right = Mathf.Max(localBottomLeft.x, localTopRight.x);

        overlayRoot.anchorMin = new Vector2(0f, 0f);
        overlayRoot.anchorMax = new Vector2(0f, 1f);
        overlayRoot.pivot = new Vector2(0f, 0.5f);
        overlayRoot.anchoredPosition = new Vector2(left - overlayParent.rect.xMin, 0f);
        overlayRoot.sizeDelta = new Vector2(Mathf.Max(0f, right - left), 0f);
    }

    private void ClearMountedOverlays()
    {
        for (int i = 0; i < mountedOverlayObjects.Count; i++)
        {
            if (mountedOverlayObjects[i] != null)
                Destroy(mountedOverlayObjects[i]);
        }

        mountedOverlayObjects.Clear();
    }

    private void ApplyContentSize(Vector2 minimumDocumentSize)
    {
        RectTransform viewport = GetViewport();
        if (scrollContent == null || viewport == null)
            return;

        Vector2 viewportSize = viewport.rect.size;
        Vector2 contentSize = CalculateContentSize(minimumDocumentSize);

        scrollContent.sizeDelta = contentSize;
        ApplyCurrentPageRectSize(contentSize);
        lastViewportSize = viewportSize;
        lastContentSize = contentSize;
    }

    private Vector2 CalculateContentSize(Vector2 minimumDocumentSize)
    {
        RectTransform viewport = GetViewport();
        if (viewport == null)
            return minimumDocumentSize;

        Vector2 viewportSize = viewport.rect.size;
        float measuredPageHeight = MeasureCurrentPageHeight();
        return new Vector2(
            Mathf.Max(viewportSize.x, minimumDocumentSize.x),
            Mathf.Max(viewportSize.y, minimumDocumentSize.y, measuredPageHeight));
    }

    private float MeasureCurrentPageHeight()
    {
        if (currentPageInstance != null
            && currentPageInstance.TryGetComponent<IProgramBrowserDocumentPage>(out var documentPage))
            return Mathf.Max(0f, documentPage.DocumentHeight);

        if (currentOfficialController != null
            || currentNineOctoController != null
            || currentExperimentalRecordsController != null)
        {
            return currentReportedDocumentHeight;
        }

        if (currentPageRect == null)
            return 0f;

        LayoutRebuilder.ForceRebuildLayoutImmediate(currentPageRect);

        float preferredHeight = LayoutUtility.GetPreferredHeight(currentPageRect);
        float boundsHeight = RectTransformUtility.CalculateRelativeRectTransformBounds(currentPageRect, currentPageRect).size.y;

        return Mathf.Max(preferredHeight, boundsHeight);
    }

    private void ApplyCurrentPageRectSize(Vector2 contentSize)
    {
        if (currentPageRect == null)
            return;

        ConfigureStretchWidthTopRect(currentPageRect);
        currentPageRect.sizeDelta = new Vector2(0f, contentSize.y);
        if (currentPageLayout != null)
            currentPageLayout.ApplyLayoutNow();
    }

    private void ApplyFallbackContentSize()
    {
        RectTransform viewport = GetViewport();
        if (scrollContent == null || viewport == null)
            return;

        Vector2 viewportSize = viewport.rect.size;
        currentMinimumDocumentSize = Vector2.zero;
        scrollContent.sizeDelta = viewportSize;
        ApplyCurrentPageRectSize(viewportSize);
        lastViewportSize = viewportSize;
        lastContentSize = viewportSize;
    }

    private void ApplyFallbackContentSizeIfViewportChanged()
    {
        RectTransform viewport = GetViewport();
        if (viewport == null)
            return;

        Vector2 viewportSize = viewport.rect.size;
        if (!Approximately(viewportSize, lastViewportSize))
            ApplyFallbackContentSize();
    }

    private void SubscribeCurrentPageEvents()
    {
        if (currentPageInstance == null)
            return;

        currentOfficialController = currentPageInstance.GetComponentInChildren<ProgramOfficialController>(true);
        if (currentOfficialController != null)
        {
            currentOfficialController.ContentHeightChanged += HandlePageContentHeightChanged;
            currentOfficialController.PageChanged += HandlePageChanged;
            currentReportedDocumentHeight = currentOfficialController.CurrentDocumentHeight;
        }

        currentNineOctoController = currentPageInstance.GetComponentInChildren<NineOctoPageController>(true);
        if (currentNineOctoController != null)
        {
            currentNineOctoController.ContentHeightChanged += HandlePageContentHeightChanged;
            currentNineOctoController.BrowserScrollToTopRequested += HandlePageScrollToTopRequested;
            currentReportedDocumentHeight = currentNineOctoController.CurrentDocumentHeight;
        }

        currentExperimentalRecordsController = currentPageInstance.GetComponentInChildren<ExperimentalRecordsPageController>(true);
        if (currentExperimentalRecordsController != null)
        {
            currentExperimentalRecordsController.ContentHeightChanged += HandlePageContentHeightChanged;
            currentExperimentalRecordsController.BrowserScrollToTopRequested += HandlePageScrollToTopRequested;
            currentReportedDocumentHeight = currentExperimentalRecordsController.CurrentDocumentHeight;
        }

        MonoBehaviour[] behaviours = currentPageInstance.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (!(behaviours[i] is IProgramBrowserHistoryPage historyPage))
                continue;

            currentHistoryPage = historyPage;
            currentHistoryPage.BrowserHistoryStateChanged += HandleBrowserHistoryStateChanged;
            currentHistoryPage.BrowserRevealRequested += HandleBrowserRevealRequested;
            break;
        }
    }

    private void UnsubscribeCurrentPageEvents()
    {
        if (currentOfficialController != null)
        {
            currentOfficialController.ContentHeightChanged -= HandlePageContentHeightChanged;
            currentOfficialController.PageChanged -= HandlePageChanged;
        }

        currentOfficialController = null;
        if (currentNineOctoController != null)
        {
            currentNineOctoController.ContentHeightChanged -= HandlePageContentHeightChanged;
            currentNineOctoController.BrowserScrollToTopRequested -= HandlePageScrollToTopRequested;
        }

        currentNineOctoController = null;
        if (currentExperimentalRecordsController != null)
        {
            currentExperimentalRecordsController.ContentHeightChanged -= HandlePageContentHeightChanged;
            currentExperimentalRecordsController.BrowserScrollToTopRequested -= HandlePageScrollToTopRequested;
        }

        currentExperimentalRecordsController = null;
        if (currentHistoryPage != null)
        {
            currentHistoryPage.BrowserHistoryStateChanged -= HandleBrowserHistoryStateChanged;
            currentHistoryPage.BrowserRevealRequested -= HandleBrowserRevealRequested;
        }

        currentHistoryPage = null;
        currentReportedDocumentHeight = 0f;
    }

    private void HandleBrowserHistoryStateChanged()
    {
        if (isRestoringHistory || currentHistoryPage == null)
            return;

        if (currentHistoryEntry != null)
            backHistory.Push(currentHistoryEntry);

        forwardHistory.Clear();
        currentHistoryEntry = CreateHistoryEntry(currentSite, currentAddress);
        RefreshHistoryButtons();
    }

    public void ReplaceCurrentHistoryState()
    {
        if (isRestoringHistory || currentHistoryPage == null)
            return;

        forwardHistory.Clear();
        currentHistoryEntry = CreateHistoryEntry(currentSite, currentAddress);
        RefreshHistoryButtons();
    }

    private void HandleBrowserRevealRequested(RectTransform revealRoot)
    {
        PlayReveal(revealRoot);
    }

    private void RefreshHistoryButtons()
    {
        CacheHistoryButtonSprites();

        bool canGoBack = backHistory.Count > 0;
        bool canGoForward = forwardHistory.Count > 0;

        if (backButton != null)
            backButton.interactable = canGoBack;

        if (forwardButton != null)
            forwardButton.interactable = canGoForward;

        if (backButtonImage != null && hasCachedHistoryButtonSprites)
        {
            backButtonImage.sprite = canGoBack && backButtonEnabledSprite != null
                ? backButtonEnabledSprite
                : backButtonDisabledSprite;
        }

        if (forwardButtonImage != null && hasCachedHistoryButtonSprites)
        {
            forwardButtonImage.sprite = canGoForward && forwardButtonEnabledSprite != null
                ? forwardButtonEnabledSprite
                : forwardButtonDisabledSprite;
        }
    }

    private void CacheHistoryButtonSprites()
    {
        if (hasCachedHistoryButtonSprites)
            return;

        if (backButton != null)
        {
            backButtonImage = backButton.targetGraphic as Image;
            if (backButtonImage == null)
                backButtonImage = backButton.GetComponent<Image>();
        }

        if (forwardButton != null)
        {
            forwardButtonImage = forwardButton.targetGraphic as Image;
            if (forwardButtonImage == null)
                forwardButtonImage = forwardButton.GetComponent<Image>();
        }

        if (backButtonImage == null && forwardButtonImage == null)
            return;

        backButtonDisabledSprite = backButtonImage != null ? backButtonImage.sprite : null;
        forwardButtonDisabledSprite = forwardButtonImage != null ? forwardButtonImage.sprite : null;
        hasCachedHistoryButtonSprites = true;
    }

    private void HandlePageContentHeightChanged(float documentHeight)
    {
        currentReportedDocumentHeight = Mathf.Max(0f, documentHeight);
        ApplyContentSize(currentMinimumDocumentSize);
    }

    private void HandlePageChanged()
    {
        ResetScrollToTop();
    }

    private void HandlePageScrollToTopRequested()
    {
        ResetScrollToTop();
    }

    private void ResetScrollToTop()
    {
        if (scrollRect == null)
            return;

        scrollRect.StopMovement();
        scrollRect.horizontalNormalizedPosition = 0f;
        scrollRect.verticalNormalizedPosition = 1f;
    }

    private RectTransform GetViewport()
    {
        if (scrollRect != null && scrollRect.viewport != null)
            return scrollRect.viewport;

        return pageRoot;
    }

    protected ProgramBrowserSiteData FindSite(string normalizedAddress)
    {
        return FindSite(normalizedAddress, out _);
    }

    private ProgramBrowserSiteData FindSite(string normalizedAddress, out bool matchedPathRoute)
    {
        matchedPathRoute = false;
        if (pathRoutes != null)
        {
            for (int i = 0; i < pathRoutes.Length; i++)
            {
                ProgramBrowserPathRouteSO route = pathRoutes[i];
                if (route != null && route.TryResolve(normalizedAddress, out ProgramBrowserSiteData routedSite))
                {
                    matchedPathRoute = true;
                    return routedSite;
                }
            }
        }

        IReadOnlyList<ProgramBrowserSiteData> sitePool = GetSitePool();
        if (sitePool == null)
            return null;

        for (int i = 0; i < sitePool.Count; i++)
        {
            ProgramBrowserSiteData site = sitePool[i];
            if (site != null && site.Matches(normalizedAddress))
                return site;
        }

        return null;
    }

    private IReadOnlyList<ProgramBrowserSiteData> GetSitePool()
    {
        IReadOnlyList<ProgramBrowserSiteData> catalogSites = siteCatalog != null ? siteCatalog.Sites : null;
        if (catalogSites != null && catalogSites.Count > 0)
            return catalogSites;

        return sites ?? Array.Empty<ProgramBrowserSiteData>();
    }

    private void RegisterSavedPhotoSourcesFromKnownSites()
    {
        HashSet<ProgramBrowserSiteData> registeredSites = new HashSet<ProgramBrowserSiteData>();
        IReadOnlyList<ProgramBrowserSiteData> sitePool = GetSitePool();
        if (sitePool != null)
        {
            for (int i = 0; i < sitePool.Count; i++)
                RegisterSavedPhotoSources(sitePool[i], registeredSites);
        }

        if (pathRoutes == null)
            return;

        for (int i = 0; i < pathRoutes.Length; i++)
        {
            ProgramBrowserPathRouteSO route = pathRoutes[i];
            if (route == null)
                continue;

            RegisterSavedPhotoSources(route.MatchingPathSite, registeredSites);
            RegisterSavedPhotoSources(route.MissingPathSite, registeredSites);
            RegisterSavedPhotoSources(route.MismatchingPathSite, registeredSites);
        }
    }

    private static void RegisterSavedPhotoSources(
        ProgramBrowserSiteData site,
        HashSet<ProgramBrowserSiteData> registeredSites)
    {
        if (site == null || site.PagePrefab == null || !registeredSites.Add(site))
            return;

        SavedPhotoRuntime.RegisterSourcesInHierarchy(site.PagePrefab);
    }

    private Transform GetSearchScope()
    {
        OSProgramWindow window = GetComponentInParent<OSProgramWindow>(true);
        return window != null ? window.transform : transform;
    }

    private bool IsFocusedBrowser()
    {
        if (owningWindow == null)
            owningWindow = GetComponentInParent<OSProgramWindow>(true);

        if (programManager == null)
            programManager = FindFirstObjectByType<OSProgramManager>();

        return owningWindow == null || programManager == null || programManager.FocusedWindow == owningWindow;
    }

    private static void ConfigureTopLeftRect(RectTransform rectTransform)
    {
        rectTransform.anchorMin = new Vector2(0f, 1f);
        rectTransform.anchorMax = new Vector2(0f, 1f);
        rectTransform.pivot = new Vector2(0f, 1f);
        rectTransform.anchoredPosition = Vector2.zero;
    }

    private static void ConfigureStretchWidthTopRect(RectTransform rectTransform)
    {
        rectTransform.anchorMin = new Vector2(0f, 1f);
        rectTransform.anchorMax = new Vector2(1f, 1f);
        rectTransform.pivot = new Vector2(0f, 1f);
        rectTransform.anchoredPosition = Vector2.zero;
    }

    private void EnsurePageReveal()
    {
        if (pageReveal == null)
            pageReveal = GetComponent<ProgramBrowserPageReveal>();

        if (pageReveal == null)
            pageReveal = gameObject.AddComponent<ProgramBrowserPageReveal>();
    }

    private void PlayReveal(RectTransform targetRoot)
    {
        if (!playPageReveal || pageReveal == null || targetRoot == null)
            return;

        pageReveal.Play(targetRoot);
    }

    private void StopReveal()
    {
        if (pageReveal != null)
            pageReveal.StopAndShowAll();
    }

    private static T FindComponentInChildrenByName<T>(Transform root, string targetName) where T : Component
    {
        RectTransform rectTransform = FindRectTransformByName(root, targetName);
        return rectTransform != null ? rectTransform.GetComponent<T>() : null;
    }

    private static RectTransform FindRectTransformByName(Transform root, string targetName)
    {
        if (root == null)
            return null;

        RectTransform[] rectTransforms = root.GetComponentsInChildren<RectTransform>(true);
        foreach (RectTransform rectTransform in rectTransforms)
        {
            if (string.Equals(rectTransform.name, targetName, StringComparison.Ordinal))
                return rectTransform;
        }

        return null;
    }

    private static RectTransform FindDirectChildRectTransform(RectTransform root, string childName)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (string.Equals(child.name, childName, StringComparison.Ordinal))
                return child as RectTransform;
        }

        return null;
    }

    private static bool Approximately(Vector2 a, Vector2 b)
    {
        return Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);
    }
}
