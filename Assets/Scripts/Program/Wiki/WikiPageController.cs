using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using UnityEngine.Video;

[DisallowMultipleComponent]
public sealed class WikiPageController : MonoBehaviour, IProgramBrowserHistoryPage
{
    private const string LocalizationTableName = "WikiUI";
    private const string SearchResultSource = "search_result";
    private const string RecentHistorySource = "recent_history";
    private const string RandomSource = "random";
    private const string ReferenceLinkPrefix = "wiki-reference:";

    [Header("Data")]
    [SerializeField] private WikiDatabaseSO database = null;
    [SerializeField] private WikiSearchResultItemView resultItemPrefab = null;
    [SerializeField] private WikiSearchHistoryItemView searchHistoryItemPrefab = null;
    [SerializeField, Tooltip("Entry ID, asset name, or title shown on first load and from the home button.")]
    private string initialSearchEntryKey = "Mass_Death_Incident";

    [Header("Header")]
    [SerializeField] private Button pageTitleButton = null;
    [SerializeField] private TMP_Text pageTitleText = null;
    [SerializeField] private Button randomButton = null;
    [SerializeField] private TMP_Text randomButtonText = null;
    [SerializeField] private TMP_InputField searchInput = null;
    [SerializeField] private TMP_Text searchPlaceholderText = null;
    [SerializeField] private Button searchButton = null;
    [SerializeField] private TMP_Text searchButtonText = null;
    [SerializeField] private Button helpButton = null;
    [SerializeField, Tooltip("Stable entry ID used by the help button. The localized document title becomes the search query.")]
    private string helpEntryKey = "Search_Help";
    [SerializeField] private GameObject searchRow = null;

    [Header("Recent Documents")]
    [SerializeField] private TMP_Text recentDocumentsTitleText = null;
    [SerializeField] private TMP_Text recentDocumentsEmptyText = null;
    [SerializeField] private ScrollRect searchHistoryScrollRect = null;
    [SerializeField] private RectTransform searchHistoryRoot = null;
    [SerializeField, Min(0), Tooltip("Maximum recent documents to keep. Set to 0 for unlimited history.")]
    private int maxSearchHistoryItems = 0;

    [Header("Search Results")]
    [SerializeField] private GameObject resultsSection = null;
    [SerializeField] private TMP_Text statusText = null;
    [SerializeField] private GameObject noResultsTextObject = null;
    [SerializeField] private TMP_Text noResultsText = null;
    [SerializeField] private RectTransform resultsRoot = null;

    [Header("Document Detail")]
    [SerializeField] private GameObject detailSection = null;
    [SerializeField] private Button backButton = null;
    [SerializeField] private TMP_Text backButtonText = null;
    [SerializeField] private TMP_Text detailNameText = null;
    [SerializeField] private TMP_Text detailTagsText = null;
    [SerializeField] private RectTransform detailImageContainer = null;
    [SerializeField] private Image detailImage = null;
    [SerializeField] private Button detailImageButton = null;
    [SerializeField] private RawImage detailVideo = null;
    [SerializeField] private VideoPlayer detailVideoPlayer = null;
    [SerializeField] private Button detailVideoPlayButton = null;
    [SerializeField] private GameObject detailImageCaption = null;
    [SerializeField] private TMP_Text detailImageCaptionText = null;
    [SerializeField, Min(1f)] private float detailImageMaxWidth = 620f;
    [SerializeField, Min(1f)] private float detailImageMaxHeight = 360f;
    [SerializeField, Min(0f)] private float detailImageVerticalPadding = 30f;
    [SerializeField, Min(1f)] private float detailImageCaptionMinHeight = 30f;
    [SerializeField] private RectTransform detailContentRoot = null;
    [SerializeField] private TMP_Text detailContentText = null;
    [SerializeField] private WikiCalloutBlockView detailCalloutPrefab = null;
    [SerializeField] private GameObject detailReferencesDivider = null;
    [SerializeField] private GameObject detailReferencesSection = null;
    [SerializeField] private TMP_Text detailReferencesTitleText = null;
    [SerializeField] private TMP_Text detailReferencesText = null;

    [Header("Reference Links")]
    [SerializeField] private Color unvisitedReferenceLinkColor = new Color32(32, 85, 151, 255);
    [SerializeField] private Color visitedReferenceLinkColor = new Color32(128, 128, 128, 255);

    [Header("Layout")]
    [SerializeField] private RectTransform contentWrapper = null;

    public event Action BrowserHistoryStateChanged;
    public event Action<RectTransform> BrowserRevealRequested;

    private readonly List<WikiSearchHistoryItemView> spawnedSearchHistoryItems = new List<WikiSearchHistoryItemView>();
    private readonly List<WikiSearchResultItemView> spawnedResults = new List<WikiSearchResultItemView>();
    private readonly List<WikiEntrySO> viewedEntryHistory = new List<WikiEntrySO>();
    private readonly List<GameObject> spawnedDetailContentBlocks = new List<GameObject>();
    private readonly Dictionary<string, ReferenceLinkTarget> referenceLinkTargets =
        new Dictionary<string, ReferenceLinkTarget>(StringComparer.Ordinal);

    private string currentQuery = string.Empty;
    private string currentSearchId = string.Empty;
    private WikiEntrySO currentEntry;
    private bool openedFromSearchResults;
    private bool suppressUiEvents;
    private bool suppressCookieRefresh;
    private RenderTexture detailVideoRenderTexture;
    private bool playDetailVideoWhenPrepared;
    private bool previewingDetailVideoFrame;
    private bool russianDetailHeaderLayoutApplied;
    private float originalDetailNamePreferredHeight;
    private float originalDetailTagsPreferredHeight;

    private readonly struct ReferenceLinkTarget
    {
        public ReferenceLinkTarget(string query, string visitKey)
        {
            Query = query ?? string.Empty;
            VisitKey = visitKey ?? string.Empty;
        }

        public string Query { get; }
        public string VisitKey { get; }
    }

    [Serializable]
    private sealed class BrowserState
    {
        public string Query;
        public string SelectedEntryKey;
        public bool ShowingDetail;
        public bool OpenedFromSearchResults;
    }

    public string BrowserHistoryStateKey => "browser.wiki";

    private void Awake()
    {
        ResolveOptionalMediaReferences();
        ResolveOptionalContentReferences();
        TMPInputFieldImeSupport.Ensure(searchInput);
        BindControls();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        WebRuntime.Changed -= HandleWebRuntimeChanged;
        WebRuntime.Changed += HandleWebRuntimeChanged;
        LoadViewedEntryHistoryFromCookies();

        WikiEntrySO initialEntry = ResolveInitialSearchEntry();
        currentQuery = string.Empty;
        currentSearchId = string.Empty;
        SetSearchInput(string.Empty);
        RefreshLocalizedUi();
        RebuildSearchHistory();
        if (initialEntry != null)
            ShowDetail(initialEntry, false, true);
        else
            ShowSearchPage(false);
    }

    private void Start()
    {
        ProgramBrowserPageLayout pageLayout = GetComponent<ProgramBrowserPageLayout>();
        if (pageLayout != null)
            pageLayout.ApplyLayoutNow();

        RefreshLayout();
    }

    private void LateUpdate()
    {
        RefreshSearchPlaceholderVisibility();
    }

    private void RefreshSearchPlaceholderVisibility()
    {
        if (searchInput == null || searchInput.placeholder == null)
            return;

        bool shouldShow = !searchInput.isFocused
            && string.IsNullOrEmpty(searchInput.text);
        if (searchInput.placeholder.enabled != shouldShow)
            searchInput.placeholder.enabled = shouldShow;
    }

    private void OnDestroy()
    {
        ResetDetailVideoPlayback(true);
        ReleaseDetailVideoRenderTexture();
        UnbindControls();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        WebRuntime.Changed -= HandleWebRuntimeChanged;
        ClearSearchHistoryItems();
        ClearResults();
        ClearDetailContentBlocks();
    }

    private void OnDisable()
    {
        bool hasVideo = detailVideoPlayer != null && detailVideoPlayer.clip != null;
        ResetDetailVideoPlayback(false);
        if (hasVideo)
            SetActive(detailVideoPlayButton != null ? detailVideoPlayButton.gameObject : null, true);
    }

    public object CaptureBrowserHistoryState()
    {
        return new BrowserState
        {
            Query = currentQuery,
            SelectedEntryKey = currentEntry != null && !string.IsNullOrWhiteSpace(currentEntry.EntryId)
                ? currentEntry.EntryId
                : currentEntry != null ? currentEntry.name : string.Empty,
            ShowingDetail = currentEntry != null && detailSection != null && detailSection.activeSelf,
            OpenedFromSearchResults = openedFromSearchResults
        };
    }

    public bool RestoreBrowserHistoryState(object state)
    {
        if (!(state is BrowserState browserState))
            return false;

        currentQuery = WikiEntrySO.NormalizeSearchTerm(browserState.Query);
        SetSearchInput(currentQuery);

        if (browserState.ShowingDetail
            && database != null
            && database.TryFindEntry(browserState.SelectedEntryKey, out WikiEntrySO entry))
        {
            ShowDetail(
                entry,
                false,
                false,
                string.Empty,
                browserState.OpenedFromSearchResults);
            return true;
        }

        ShowSearchPage(false);
        return true;
    }

    public string CaptureBrowserHistoryStateJson()
    {
        return JsonUtility.ToJson(CaptureBrowserHistoryState());
    }

    public bool RestoreBrowserHistoryStateJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return false;

        BrowserState state = JsonUtility.FromJson<BrowserState>(json);
        return state != null && RestoreBrowserHistoryState(state);
    }

    private void BindControls()
    {
        if (pageTitleButton != null)
            pageTitleButton.onClick.AddListener(HandleTitleClicked);
        if (randomButton != null)
            randomButton.onClick.AddListener(HandleRandomClicked);
        if (searchButton != null)
            searchButton.onClick.AddListener(SearchFromControls);
        if (helpButton != null)
            helpButton.onClick.AddListener(HandleHelpClicked);
        if (searchInput != null)
            searchInput.onSubmit.AddListener(HandleSearchSubmitted);
        if (backButton != null)
            backButton.onClick.AddListener(HandleBackClicked);
        if (detailImageButton != null)
            detailImageButton.onClick.AddListener(HandleDetailImageClicked);
        if (detailVideoPlayButton != null)
            detailVideoPlayButton.onClick.AddListener(HandleDetailVideoPlayClicked);
        if (detailVideoPlayer != null)
        {
            detailVideoPlayer.prepareCompleted += HandleDetailVideoPrepared;
            detailVideoPlayer.frameReady += HandleDetailVideoFrameReady;
            detailVideoPlayer.loopPointReached += HandleDetailVideoEnded;
        }
    }

    private void UnbindControls()
    {
        if (pageTitleButton != null)
            pageTitleButton.onClick.RemoveListener(HandleTitleClicked);
        if (randomButton != null)
            randomButton.onClick.RemoveListener(HandleRandomClicked);
        if (searchButton != null)
            searchButton.onClick.RemoveListener(SearchFromControls);
        if (helpButton != null)
            helpButton.onClick.RemoveListener(HandleHelpClicked);
        if (searchInput != null)
            searchInput.onSubmit.RemoveListener(HandleSearchSubmitted);
        if (backButton != null)
            backButton.onClick.RemoveListener(HandleBackClicked);
        if (detailImageButton != null)
            detailImageButton.onClick.RemoveListener(HandleDetailImageClicked);
        if (detailVideoPlayButton != null)
            detailVideoPlayButton.onClick.RemoveListener(HandleDetailVideoPlayClicked);
        if (detailVideoPlayer != null)
        {
            detailVideoPlayer.prepareCompleted -= HandleDetailVideoPrepared;
            detailVideoPlayer.frameReady -= HandleDetailVideoFrameReady;
            detailVideoPlayer.loopPointReached -= HandleDetailVideoEnded;
        }
    }

    private void HandleSearchSubmitted(string _)
    {
        SearchFromControls();
    }

    private WikiEntrySO ResolveInitialSearchEntry()
    {
        if (database == null
            || string.IsNullOrWhiteSpace(initialSearchEntryKey)
            || !database.TryFindEntry(initialSearchEntryKey, out WikiEntrySO entry)
            || entry == null)
        {
            return null;
        }

        return entry;
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshLocalizedUi();
        RebuildSearchHistory();

        if (currentEntry == null)
        {
            RebuildResults();
            RefreshLayout();
            return;
        }

        BindDetail(currentEntry);
        RefreshLayout();
    }

    private void RefreshLocalizedUi()
    {
        SetText(pageTitleText, Localize("wiki.title", "NIRA DATABASE"));
        SetText(randomButtonText, Localize("wiki.random", "랜덤 탐색"));
        SetText(searchPlaceholderText, Localize("wiki.search_placeholder", "문서 이름"));
        SetText(searchButtonText, Localize("wiki.search_button", "검색"));
        SetText(recentDocumentsTitleText, Localize("wiki.recent_title", "최근 열람 문서"));
        SetText(recentDocumentsEmptyText, Localize("wiki.recent_empty", "최근 열람한 문서가 없습니다"));
        SetText(backButtonText, Localize("wiki.back", "검색 결과로 돌아가기"));
        SetText(noResultsText, Localize("wiki.no_results", "검색 결과가 없습니다"));
        SetText(
            detailReferencesTitleText,
            $"<b>{Localize("wiki.references", "참고자료")}</b>");
    }

    private void HandleTitleClicked()
    {
        WikiEntrySO initialEntry = ResolveInitialSearchEntry();
        bool stateChanged = currentEntry != initialEntry
            || currentQuery.Length > 0
            || openedFromSearchResults;
        currentQuery = string.Empty;
        currentSearchId = string.Empty;
        SetSearchInput(string.Empty);

        if (initialEntry != null)
            ShowDetail(initialEntry, stateChanged, true);
        else
        {
            ShowSearchPage(stateChanged);
            BrowserRevealRequested?.Invoke(contentWrapper);
        }
    }

    private void HandleRandomClicked()
    {
        if (database != null && database.TryGetRandomEntry(out WikiEntrySO entry))
        {
            ShowDetail(entry, true, true, RandomSource);
            GameLogEventBus.Publish(new WikiRandomDocumentViewedLog(
                ResolveEntryLogId(entry),
                GetCurrentLocaleCode(),
                GetElapsedSeconds()));
            return;
        }

        bool stateChanged = currentEntry != null || currentQuery.Length > 0;
        currentQuery = string.Empty;
        currentSearchId = string.Empty;
        SetSearchInput(string.Empty);
        ShowSearchPage(stateChanged);
        SetActive(noResultsTextObject, true);
        RefreshLayout();
        BrowserRevealRequested?.Invoke(contentWrapper);
    }

    private void SearchFromControls()
    {
        if (suppressUiEvents)
            return;

        ExecuteSearch(
            searchInput != null ? searchInput.text : string.Empty,
            true);
    }

    private void HandleHelpClicked()
    {
        if (database == null
            || !database.TryFindEntry(helpEntryKey, out WikiEntrySO helpEntry)
            || helpEntry == null)
        {
            return;
        }

        ExecuteSearch(helpEntry.EntryName, false);
    }

    private void ExecuteSearch(string query, bool publishSearchLogs)
    {
        currentQuery = WikiEntrySO.NormalizeSearchTerm(query);
        currentSearchId = currentQuery.Length > 0
            ? Guid.NewGuid().ToString("N")
            : string.Empty;
        SetSearchInput(currentQuery);
        bool hasQuery = currentQuery.Length > 0;
        ShowSearchPage(
            true,
            publishSearchLogs && hasQuery,
            hasQuery);
    }

    private void HandleSearchHistorySelected(WikiEntrySO entry)
    {
        if (entry != null)
            ShowDetail(entry, true, true, RecentHistorySource);
    }

    private void HandleSearchHistoryRemoved(WikiEntrySO entry)
    {
        if (entry == null)
            return;

        for (int i = viewedEntryHistory.Count - 1; i >= 0; i--)
        {
            if (viewedEntryHistory[i] == entry)
                viewedEntryHistory.RemoveAt(i);
        }

        SaveViewedEntryHistoryToCookies();
        RebuildSearchHistory();
    }

    private void AddViewedEntryHistory(WikiEntrySO entry)
    {
        if (entry == null)
            return;

        for (int i = viewedEntryHistory.Count - 1; i >= 0; i--)
        {
            if (viewedEntryHistory[i] == null || viewedEntryHistory[i] == entry)
                viewedEntryHistory.RemoveAt(i);
        }

        viewedEntryHistory.Insert(0, entry);
        if (maxSearchHistoryItems > 0 && viewedEntryHistory.Count > maxSearchHistoryItems)
        {
            viewedEntryHistory.RemoveRange(
                maxSearchHistoryItems,
                viewedEntryHistory.Count - maxSearchHistoryItems);
        }

        SaveViewedEntryHistoryToCookies();
        RebuildSearchHistory();
    }

    private void LoadViewedEntryHistoryFromCookies()
    {
        viewedEntryHistory.Clear();
        if (database == null)
            return;

        List<string> entryKeys = WikiSearchHistoryCookie.LoadEntryKeys();
        var addedEntries = new HashSet<WikiEntrySO>();
        for (int i = 0; i < entryKeys.Count; i++)
        {
            if (maxSearchHistoryItems > 0
                && viewedEntryHistory.Count >= maxSearchHistoryItems)
            {
                break;
            }

            if (database.TryFindEntry(entryKeys[i], out WikiEntrySO entry)
                && entry != null
                && addedEntries.Add(entry))
            {
                viewedEntryHistory.Add(entry);
            }
        }
    }

    private void SaveViewedEntryHistoryToCookies()
    {
        var entryKeys = new List<string>(viewedEntryHistory.Count);
        for (int i = 0; i < viewedEntryHistory.Count; i++)
        {
            WikiEntrySO entry = viewedEntryHistory[i];
            if (entry == null)
                continue;

            entryKeys.Add(!string.IsNullOrWhiteSpace(entry.EntryId) ? entry.EntryId : entry.name);
        }

        suppressCookieRefresh = true;
        try
        {
            WikiSearchHistoryCookie.SaveEntryKeys(entryKeys);
        }
        finally
        {
            suppressCookieRefresh = false;
        }
    }

    private void HandleWebRuntimeChanged(WebRuntimeChange change)
    {
        if (suppressCookieRefresh || !IsSearchHistoryCookieChange(change))
            return;

        LoadViewedEntryHistoryFromCookies();
        RebuildSearchHistory();
    }

    private static bool IsSearchHistoryCookieChange(WebRuntimeChange change)
    {
        if (change == null || change.Store == WebRuntimeStore.Server)
            return false;

        if (change.Store == WebRuntimeStore.All)
            return true;

        string changedSite = WebRuntime.NormalizeSiteKey(change.SiteKey);
        return (changedSite.Length == 0
                || string.Equals(changedSite, WikiSearchHistoryCookie.SiteKey, StringComparison.Ordinal))
            && (string.IsNullOrEmpty(change.StateKey)
                || string.Equals(
                    change.StateKey,
                    WikiSearchHistoryCookie.StateKey,
                    StringComparison.Ordinal));
    }

    private void RebuildSearchHistory()
    {
        ClearSearchHistoryItems();

        for (int i = viewedEntryHistory.Count - 1; i >= 0; i--)
        {
            if (viewedEntryHistory[i] == null)
                viewedEntryHistory.RemoveAt(i);
        }

        bool hasHistory = searchHistoryRoot != null
            && searchHistoryItemPrefab != null
            && viewedEntryHistory.Count > 0;

        SetActive(searchHistoryScrollRect != null ? searchHistoryScrollRect.gameObject : null, hasHistory);
        if (searchHistoryScrollRect == null)
            SetActive(searchHistoryRoot != null ? searchHistoryRoot.gameObject : null, true);
        SetActive(recentDocumentsEmptyText != null ? recentDocumentsEmptyText.gameObject : null, !hasHistory);

        if (hasHistory)
        {
            for (int i = 0; i < viewedEntryHistory.Count; i++)
            {
                WikiEntrySO entry = viewedEntryHistory[i];
                WikiSearchHistoryItemView item = Instantiate(searchHistoryItemPrefab, searchHistoryRoot, false);
                item.gameObject.SetActive(true);
                item.Bind(entry, HandleSearchHistorySelected, HandleSearchHistoryRemoved);
                spawnedSearchHistoryItems.Add(item);
            }
        }

        RefreshLayout();
        ScrollSearchHistoryToTop();
    }

    private void ScrollSearchHistoryToTop()
    {
        if (searchHistoryScrollRect == null)
            return;

        Canvas.ForceUpdateCanvases();
        if (searchHistoryRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(searchHistoryRoot);
        searchHistoryScrollRect.StopMovement();
        searchHistoryScrollRect.verticalNormalizedPosition = 1f;
    }

    private void ClearSearchHistoryItems()
    {
        for (int i = 0; i < spawnedSearchHistoryItems.Count; i++)
        {
            WikiSearchHistoryItemView item = spawnedSearchHistoryItems[i];
            if (item == null)
                continue;

            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        spawnedSearchHistoryItems.Clear();
    }

    private void ShowSearchPage(
        bool notifyHistory,
        bool publishSearchLogs = false,
        bool openSingleResult = false)
    {
        ResetDetailVideoPlayback(true);
        currentEntry = null;
        openedFromSearchResults = false;
        SetActive(backButton != null ? backButton.gameObject : null, false);
        SetActive(searchRow, true);
        SetActive(resultsSection, true);
        SetActive(detailSection, false);
        RebuildResults(publishSearchLogs, openSingleResult);
        RefreshLayout();

        if (notifyHistory)
            BrowserHistoryStateChanged?.Invoke();
    }

    private void ShowDetail(
        WikiEntrySO entry,
        bool notifyHistory,
        bool recordView = true,
        string logSource = "",
        bool fromSearchResults = false)
    {
        if (entry == null)
            return;

        if (recordView)
            AddViewedEntryHistory(entry);

        currentEntry = entry;
        openedFromSearchResults = fromSearchResults;
        SetActive(backButton != null ? backButton.gameObject : null, openedFromSearchResults);
        SetActive(searchRow, true);
        SetActive(resultsSection, false);
        SetActive(detailSection, true);
        BindDetail(entry);
        RefreshLayout();

        BrowserRevealRequested?.Invoke(detailSection != null ? detailSection.transform as RectTransform : null);
        if (notifyHistory)
            BrowserHistoryStateChanged?.Invoke();

        if (!string.IsNullOrEmpty(logSource))
        {
            GameLogEventBus.Publish(new WikiDocumentDetailViewedLog(
                ResolveEntryLogId(entry),
                logSource,
                string.Equals(logSource, SearchResultSource, StringComparison.Ordinal)
                    ? currentSearchId
                    : string.Empty,
                GetCurrentLocaleCode(),
                GetElapsedSeconds()));
        }
    }

    private void HandleBackClicked()
    {
        if (!openedFromSearchResults)
            return;

        ShowSearchPage(true);
        BrowserRevealRequested?.Invoke(resultsSection != null ? resultsSection.transform as RectTransform : null);
    }

    private void RebuildResults(
        bool publishSearchLogs = false,
        bool openSingleResult = false)
    {
        ClearResults();

        bool hasQuery = currentQuery.Length > 0;
        if (!hasQuery)
        {
            SetText(statusText, string.Empty);
            SetActive(statusText != null ? statusText.gameObject : null, false);
            SetActive(noResultsTextObject, false);
            SetActive(resultsRoot != null ? resultsRoot.gameObject : null, false);
            return;
        }

        List<WikiEntrySO> results = database != null
            ? database.SearchExact(currentQuery)
            : new List<WikiEntrySO>();

        string locale = GetCurrentLocaleCode();
        if (publishSearchLogs)
        {
            AchievementProgressService.ReportSearchPerformed(currentQuery);
            GameLogEventBus.Publish(new WikiSearchPerformedLog(
                currentSearchId,
                currentQuery,
                results.Count,
                locale,
                GetElapsedSeconds()));
        }

        if (openSingleResult && results.Count == 1 && results[0] != null)
        {
            ShowDetail(results[0], false, true, SearchResultSource, true);
            return;
        }

        SetText(statusText, FormatResultCount(results.Count));
        SetActive(statusText != null ? statusText.gameObject : null, true);
        SetActive(noResultsTextObject, results.Count == 0);

        bool canShowResults = results.Count > 0 && resultItemPrefab != null && resultsRoot != null;
        SetActive(resultsRoot != null ? resultsRoot.gameObject : null, canShowResults);
        if (!canShowResults)
            return;

        for (int i = 0; i < results.Count; i++)
        {
            WikiEntrySO entry = results[i];
            if (entry == null)
                continue;

            WikiSearchResultItemView item = Instantiate(resultItemPrefab, resultsRoot, false);
            item.gameObject.SetActive(true);
            item.Bind(entry, HandleResultSelected);
            spawnedResults.Add(item);

            if (publishSearchLogs)
            {
                GameLogEventBus.Publish(new WikiSearchResultImpressionLog(
                    currentSearchId,
                    ResolveEntryLogId(entry),
                    locale));
            }
        }
    }

    private string FormatResultCount(int count)
    {
        string format = Localize("wiki.result_count", "검색 결과 {0}개");
        try
        {
            return string.Format(format, count);
        }
        catch (FormatException)
        {
            return $"{format} {count}";
        }
    }

    private void HandleResultSelected(WikiEntrySO entry)
    {
        ShowDetail(entry, true, true, SearchResultSource, true);
    }

    private void ClearResults()
    {
        for (int i = 0; i < spawnedResults.Count; i++)
        {
            WikiSearchResultItemView item = spawnedResults[i];
            if (item == null)
                continue;

            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        spawnedResults.Clear();
    }

    private void SetSearchInput(string value)
    {
        if (searchInput == null)
            return;

        suppressUiEvents = true;
        searchInput.SetTextWithoutNotify(value ?? string.Empty);
        suppressUiEvents = false;
    }

    private void BindDetail(WikiEntrySO entry)
    {
        SetText(detailNameText, entry != null ? entry.EntryName : string.Empty);
        string formattedTags = WikiSearchResultItemView.FormatTags(entry);
        SetText(detailTagsText, formattedTags);
        SetActive(
            detailTagsText != null ? detailTagsText.gameObject : null,
            !string.IsNullOrEmpty(formattedTags));
        IReadOnlyList<string> references = entry != null ? entry.References : null;
        BindDetailContent(entry != null ? entry.Content : string.Empty, references);

        string formattedReferences = FormatReferences(references);
        bool hasReferences = !string.IsNullOrEmpty(formattedReferences);
        SetText(detailReferencesText, formattedReferences);
        BindReferenceLinkHandler();
        SetActive(detailReferencesDivider, hasReferences);
        SetActive(detailReferencesSection, hasReferences);

        VideoClip videoClip = entry != null ? entry.EntryVideo : null;
        bool hasVideo = videoClip != null
            && detailVideo != null
            && detailVideoPlayer != null
            && detailImageContainer != null;
        Sprite sprite = !hasVideo && entry != null ? entry.EntryImage : null;
        bool hasImage = sprite != null && detailImage != null && detailImageContainer != null;
        bool hasMedia = hasImage || hasVideo;
        string caption = entry != null ? entry.ImageCaption.Trim() : string.Empty;
        bool hasCaption = hasMedia
            && detailImageCaption != null
            && detailImageCaptionText != null
            && !string.IsNullOrEmpty(caption);

        SetText(detailImageCaptionText, caption);
        SetActive(detailImageCaption, hasCaption);
        SetActive(detailImageContainer != null ? detailImageContainer.gameObject : null, hasMedia);

        if (detailImage != null)
        {
            detailImage.sprite = sprite;
            detailImage.enabled = hasImage;
            detailImage.raycastTarget = hasImage;
        }
        if (detailImageButton != null)
            detailImageButton.interactable = hasImage;

        BindDetailVideo(videoClip, hasVideo);

        if (!hasMedia)
            return;

        if (hasImage)
        {
            detailImage.preserveAspect = true;
        }

        float width = Mathf.Max(1f, detailImageMaxWidth);
        float mediaWidth = hasVideo
            ? videoClip.width > 0 ? (float)videoClip.width : 1280f
            : sprite.rect.width;
        float mediaHeight = hasVideo
            ? videoClip.height > 0 ? (float)videoClip.height : 720f
            : sprite.rect.height;
        float height = width * mediaHeight / Mathf.Max(1f, mediaWidth);
        float maxHeight = Mathf.Max(1f, detailImageMaxHeight);
        if (height > maxHeight)
        {
            float scale = maxHeight / height;
            width *= scale;
            height = maxHeight;
        }

        float captionHeight = 0f;
        if (hasCaption)
        {
            detailImageCaptionText.ForceMeshUpdate();
            captionHeight = Mathf.Max(
                detailImageCaptionMinHeight,
                detailImageCaptionText.preferredHeight + 8f);

            RectTransform captionRect = detailImageCaption.transform as RectTransform;
            if (captionRect != null)
            {
                captionRect.anchorMin = new Vector2(0.5f, 0f);
                captionRect.anchorMax = new Vector2(0.5f, 0f);
                captionRect.pivot = new Vector2(0.5f, 0f);
                captionRect.anchoredPosition = new Vector2(0f, detailImageVerticalPadding);
                captionRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                captionRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, captionHeight);
            }
        }

        RectTransform imageRect = detailImage.rectTransform;
        imageRect.anchorMin = new Vector2(0.5f, 0f);
        imageRect.anchorMax = new Vector2(0.5f, 0f);
        imageRect.pivot = new Vector2(0.5f, 0f);
        imageRect.anchoredPosition = new Vector2(
            0f,
            detailImageVerticalPadding + captionHeight);
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        LayoutElement containerLayout = detailImageContainer.GetComponent<LayoutElement>();
        if (containerLayout != null)
        {
            float containerHeight = height
                + captionHeight
                + Mathf.Max(0f, detailImageVerticalPadding) * 2f;
            containerLayout.minHeight = containerHeight;
            containerLayout.preferredHeight = containerHeight;
        }
    }

    private void HandleDetailImageClicked()
    {
        if (detailImage == null || !detailImage.enabled || detailImage.sprite == null)
            return;

        OSFileNodeOpener.OpenImageViewer(this, detailImage.sprite, detailImage);
    }

    private void BindDetailContent(string content, IReadOnlyList<string> references)
    {
        ClearDetailContentBlocks();

        string normalizedContent = content ?? string.Empty;
        if (detailContentRoot == null || detailContentText == null)
        {
            SetText(detailContentText, WikiReferenceHighlighter.Apply(normalizedContent, references));
            SetActive(detailContentText != null ? detailContentText.gameObject : null, true);
            return;
        }

        IReadOnlyList<WikiContentBlock> blocks = WikiContentParser.Parse(normalizedContent);
        bool requiresCalloutPrefab = false;
        for (int i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].Type == WikiContentBlockType.Callout)
            {
                requiresCalloutPrefab = true;
                break;
            }
        }

        if (requiresCalloutPrefab && detailCalloutPrefab == null)
        {
            SetText(detailContentText, WikiReferenceHighlighter.Apply(normalizedContent, references));
            SetActive(detailContentText.gameObject, true);
            return;
        }

        SetActive(detailContentText.gameObject, false);
        for (int i = 0; i < blocks.Count; i++)
        {
            WikiContentBlock block = blocks[i];
            string highlightedContent = WikiReferenceHighlighter.Apply(block.Content, references);
            if (block.Type == WikiContentBlockType.Callout)
            {
                WikiCalloutBlockView callout = Instantiate(detailCalloutPrefab, detailContentRoot);
                callout.name = "DetailCalloutBlock";
                callout.Bind(highlightedContent);
                spawnedDetailContentBlocks.Add(callout.gameObject);
                continue;
            }

            TMP_Text textBlock = Instantiate(detailContentText, detailContentRoot);
            textBlock.name = "DetailTextBlock";
            SetText(textBlock, highlightedContent);

            LayoutElement textLayout = textBlock.GetComponent<LayoutElement>();
            if (textLayout != null)
            {
                textLayout.minHeight = -1f;
                textLayout.preferredHeight = -1f;
            }

            SetActive(textBlock.gameObject, true);
            spawnedDetailContentBlocks.Add(textBlock.gameObject);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(detailContentRoot);
    }

    private void ClearDetailContentBlocks()
    {
        for (int i = 0; i < spawnedDetailContentBlocks.Count; i++)
        {
            GameObject block = spawnedDetailContentBlocks[i];
            if (block == null)
                continue;

            block.SetActive(false);
            Destroy(block);
        }

        spawnedDetailContentBlocks.Clear();
        SetActive(detailContentText != null ? detailContentText.gameObject : null, false);
    }

    private void ResolveOptionalContentReferences()
    {
        if (detailContentRoot == null && detailContentText != null)
            detailContentRoot = detailContentText.transform.parent as RectTransform;
    }

    private void ResolveOptionalMediaReferences()
    {
        if (detailImageContainer == null)
            return;

        Transform mediaRoot = detailImage != null ? detailImage.transform : detailImageContainer;
        Transform videoTransform = mediaRoot != null ? mediaRoot.Find("DetailVideo") : null;
        if (detailVideo == null && videoTransform != null)
            detailVideo = videoTransform.GetComponent<RawImage>();
        if (detailVideoPlayer == null && videoTransform != null)
            detailVideoPlayer = videoTransform.GetComponent<VideoPlayer>();
        if (detailVideoPlayButton == null && videoTransform != null)
            detailVideoPlayButton = videoTransform.GetComponentInChildren<Button>(true);

        if (detailImageCaption == null)
        {
            Transform captionTransform = detailImageContainer.Find("Caption");
            if (captionTransform == null && mediaRoot != null)
                captionTransform = mediaRoot.Find("Caption");
            if (captionTransform != null)
                detailImageCaption = captionTransform.gameObject;
        }

        if (detailImageCaptionText == null && detailImageCaption != null)
            detailImageCaptionText = detailImageCaption.GetComponentInChildren<TMP_Text>(true);

        if (detailImageCaption != null
            && detailImageCaption.TryGetComponent(out Graphic captionGraphic))
        {
            captionGraphic.raycastTarget = false;
        }
    }

    private void BindDetailVideo(VideoClip videoClip, bool active)
    {
        ResetDetailVideoPlayback(false);
        SetActive(detailVideo != null ? detailVideo.gameObject : null, active);
        SetActive(detailVideoPlayButton != null ? detailVideoPlayButton.gameObject : null, active);

        if (!active || detailVideoPlayer == null)
        {
            if (detailVideoPlayer != null)
                detailVideoPlayer.clip = null;
            return;
        }

        EnsureDetailVideoRenderTexture(videoClip);
        detailVideoPlayer.playOnAwake = false;
        detailVideoPlayer.isLooping = false;
        detailVideoPlayer.source = VideoSource.VideoClip;
        detailVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
        detailVideoPlayer.clip = videoClip;
        if (detailVideoPlayer.isActiveAndEnabled)
            detailVideoPlayer.Prepare();
    }

    private void HandleDetailVideoPlayClicked()
    {
        if (detailVideoPlayer == null || detailVideoPlayer.clip == null)
            return;

        SetActive(detailVideoPlayButton != null ? detailVideoPlayButton.gameObject : null, false);
        if (detailVideoPlayer.isPrepared)
        {
            StopDetailVideoFramePreview();
            detailVideoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            detailVideoPlayer.time = 0d;
            detailVideoPlayer.Play();
            return;
        }

        playDetailVideoWhenPrepared = true;
        detailVideoPlayer.Prepare();
    }

    private void HandleDetailVideoPrepared(VideoPlayer source)
    {
        if (source != detailVideoPlayer)
            return;

        if (playDetailVideoWhenPrepared)
        {
            playDetailVideoWhenPrepared = false;
            source.audioOutputMode = VideoAudioOutputMode.Direct;
            source.time = 0d;
            source.Play();
            return;
        }

        previewingDetailVideoFrame = true;
        source.audioOutputMode = VideoAudioOutputMode.None;
        source.sendFrameReadyEvents = true;
        source.frame = 0;
        source.Play();
    }

    private void HandleDetailVideoFrameReady(VideoPlayer source, long frameIndex)
    {
        if (source != detailVideoPlayer || !previewingDetailVideoFrame)
            return;

        source.Pause();
        source.sendFrameReadyEvents = false;
        previewingDetailVideoFrame = false;
        SetActive(detailVideoPlayButton != null ? detailVideoPlayButton.gameObject : null, true);
    }

    private void HandleDetailVideoEnded(VideoPlayer source)
    {
        if (source != detailVideoPlayer)
            return;

        playDetailVideoWhenPrepared = false;
        source.Stop();
        SetActive(detailVideoPlayButton != null ? detailVideoPlayButton.gameObject : null, true);
    }

    private void ResetDetailVideoPlayback(bool clearClip)
    {
        playDetailVideoWhenPrepared = false;
        StopDetailVideoFramePreview();
        if (detailVideoPlayer != null)
        {
            if (detailVideoPlayer.isPlaying || detailVideoPlayer.isPaused)
                detailVideoPlayer.Stop();
            if (clearClip)
                detailVideoPlayer.clip = null;
        }

        SetActive(detailVideoPlayButton != null ? detailVideoPlayButton.gameObject : null, false);
        if (clearClip)
            SetActive(detailVideo != null ? detailVideo.gameObject : null, false);
    }

    private void StopDetailVideoFramePreview()
    {
        previewingDetailVideoFrame = false;
        if (detailVideoPlayer != null)
            detailVideoPlayer.sendFrameReadyEvents = false;
    }

    private void EnsureDetailVideoRenderTexture(VideoClip videoClip)
    {
        if (detailVideoPlayer == null || detailVideo == null || videoClip == null)
            return;

        float sourceWidth = videoClip.width > 0 ? (float)videoClip.width : 1280f;
        float sourceHeight = videoClip.height > 0 ? (float)videoClip.height : 720f;
        float scale = Mathf.Min(1f, 1920f / sourceWidth, 1080f / sourceHeight);
        int width = Mathf.Max(16, Mathf.RoundToInt(sourceWidth * scale));
        int height = Mathf.Max(16, Mathf.RoundToInt(sourceHeight * scale));

        if (detailVideoRenderTexture == null
            || detailVideoRenderTexture.width != width
            || detailVideoRenderTexture.height != height)
        {
            ReleaseDetailVideoRenderTexture();
            detailVideoRenderTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = $"Wiki Detail Video ({GetInstanceID()})",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            detailVideoRenderTexture.Create();
        }

        detailVideoPlayer.targetTexture = detailVideoRenderTexture;
        detailVideo.texture = detailVideoRenderTexture;
        detailVideo.color = Color.white;
        detailVideo.raycastTarget = false;
    }

    private void ReleaseDetailVideoRenderTexture()
    {
        if (detailVideoPlayer != null)
            detailVideoPlayer.targetTexture = null;
        if (detailVideo != null)
            detailVideo.texture = null;
        if (detailVideoRenderTexture == null)
            return;

        detailVideoRenderTexture.Release();
        Destroy(detailVideoRenderTexture);
        detailVideoRenderTexture = null;
    }

    private static string Localize(string key, string fallback)
    {
        try
        {
            if (LocalizationSettings.HasSettings && LocalizationSettings.StringDatabase != null)
            {
                string localized = LocalizationSettings.StringDatabase.GetLocalizedString(
                    LocalizationTableName,
                    key);
                if (!string.IsNullOrWhiteSpace(localized))
                    return localized;
            }
        }
        catch (Exception)
        {
            // The fallback keeps the Wiki usable while localization initializes.
        }

        return fallback;
    }

    private static string ResolveEntryLogId(WikiEntrySO entry)
    {
        if (entry == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(entry.EntryId)
            ? entry.name
            : entry.EntryId.Trim();
    }

    private static string GetCurrentLocaleCode()
    {
        return LocalizationSettings.HasSettings && LocalizationSettings.SelectedLocale != null
            ? LocalizationSettings.SelectedLocale.Identifier.Code
            : string.Empty;
    }

    private static int GetElapsedSeconds()
    {
        return Mathf.Max(0, Mathf.RoundToInt(GamePlaytimeRuntime.ElapsedSeconds));
    }

    private void RefreshLayout()
    {
        RefreshDetailHeaderLayout();
        Canvas.ForceUpdateCanvases();

        if (searchHistoryRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(searchHistoryRoot);
        if (resultsRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(resultsRoot);
        if (detailSection != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(detailSection.transform as RectTransform);
        if (contentWrapper != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentWrapper);
    }

    private void RefreshDetailHeaderLayout()
    {
        string localeCode = GetCurrentLocaleCode();
        bool russian = string.Equals(localeCode, "ru", StringComparison.OrdinalIgnoreCase)
            || localeCode.StartsWith("ru-", StringComparison.OrdinalIgnoreCase);
        if (!russian && !russianDetailHeaderLayoutApplied)
            return;

        LayoutElement nameLayout = detailNameText != null
            ? detailNameText.GetComponent<LayoutElement>() : null;
        LayoutElement tagsLayout = detailTagsText != null
            ? detailTagsText.GetComponent<LayoutElement>() : null;

        if (!russianDetailHeaderLayoutApplied)
        {
            originalDetailNamePreferredHeight = nameLayout != null ? nameLayout.preferredHeight : -1f;
            originalDetailTagsPreferredHeight = tagsLayout != null ? tagsLayout.preferredHeight : -1f;
        }

        // Keep the prefab's minimum heights. Let TMP supply the preferred height
        // in Russian so wrapping, font refreshes and width changes reflow the
        // existing vertical layout, including the divider, media and body.
        if (nameLayout != null)
            nameLayout.preferredHeight = russian ? -1f : originalDetailNamePreferredHeight;
        if (tagsLayout != null)
            tagsLayout.preferredHeight = russian ? -1f : originalDetailTagsPreferredHeight;

        russianDetailHeaderLayoutApplied = russian;
    }

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value ?? string.Empty;
    }

    private string FormatReferences(IReadOnlyList<string> references)
    {
        referenceLinkTargets.Clear();
        if (references == null || references.Count == 0)
            return string.Empty;

        List<string> separatedReferences = WikiReferenceParser.Split(references);
        var formatted = new List<string>(separatedReferences.Count);
        for (int i = 0; i < separatedReferences.Count; i++)
        {
            string value = separatedReferences[i];
            if (value.Length == 0)
                continue;

            string referenceName = TrimReferenceBrackets(value);
            bool hasLinkedEntry = TryResolveReferenceEntry(referenceName, out WikiEntrySO linkedEntry);
            string query = hasLinkedEntry ? linkedEntry.EntryName : referenceName;
            string visitKey = hasLinkedEntry
                ? ResolveEntryLogId(linkedEntry)
                : "query:" + WikiEntrySO.NormalizeTitleSearchKey(referenceName);
            string linkToken = formatted.Count.ToString();
            referenceLinkTargets[linkToken] = new ReferenceLinkTarget(query, visitKey);

            Color color = WikiReferenceLinkVisitCookie.HasVisited(visitKey)
                ? visitedReferenceLinkColor
                : unvisitedReferenceLinkColor;
            string colorHex = ColorUtility.ToHtmlStringRGBA(color);
            formatted.Add(
                $"<link=\"{ReferenceLinkPrefix}{linkToken}\">"
                + $"<color=#{colorHex}><noparse><</noparse><u><b>{referenceName}</b></u><noparse>></noparse></color></link>");
        }

        return string.Join("\n", formatted);
    }

    private bool TryResolveReferenceEntry(string referenceName, out WikiEntrySO entry)
    {
        entry = null;
        if (database == null
            || string.IsNullOrWhiteSpace(referenceName))
        {
            return false;
        }

        return database.TryFindEntry(referenceName, out entry)
            && entry != null;
    }

    private static string TrimReferenceBrackets(string value)
    {
        string trimmed = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        if (trimmed.Length < 2)
            return trimmed;

        char first = trimmed[0];
        char last = trimmed[trimmed.Length - 1];
        bool wrapped = (first == '<' && last == '>')
            || (first == '〈' && last == '〉')
            || (first == '《' && last == '》')
            || (first == '[' && last == ']');
        return wrapped ? trimmed.Substring(1, trimmed.Length - 2).Trim() : trimmed;
    }

    private void BindReferenceLinkHandler()
    {
        if (detailReferencesText == null)
            return;

        WikiReferenceLinkHandler handler =
            detailReferencesText.GetComponent<WikiReferenceLinkHandler>();
        if (handler == null)
            handler = detailReferencesText.gameObject.AddComponent<WikiReferenceLinkHandler>();

        handler.Setup(detailReferencesText, HandleReferenceLinkClicked);
    }

    private void HandleReferenceLinkClicked(string linkId)
    {
        if (string.IsNullOrWhiteSpace(linkId)
            || !linkId.StartsWith(ReferenceLinkPrefix, StringComparison.Ordinal))
        {
            return;
        }

        string linkToken = linkId.Substring(ReferenceLinkPrefix.Length).Trim();
        if (!referenceLinkTargets.TryGetValue(linkToken, out ReferenceLinkTarget target)
            || string.IsNullOrWhiteSpace(target.Query))
        {
            return;
        }

        WikiReferenceLinkVisitCookie.MarkVisited(target.VisitKey);
        ExecuteSearch(target.Query, true);
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
}

public static class WikiReferenceParser
{
    private static readonly char[] LineBreaks = { '\r', '\n' };

    public static List<string> Split(IReadOnlyList<string> referenceValues)
    {
        var result = new List<string>();
        if (referenceValues == null)
            return result;

        for (int i = 0; i < referenceValues.Count; i++)
            AppendValue(referenceValues[i], result);

        return result;
    }

    public static List<string> Split(string referenceValue)
    {
        var result = new List<string>();
        AppendValue(referenceValue, result);
        return result;
    }

    private static void AppendValue(string referenceValue, List<string> result)
    {
        if (result == null || string.IsNullOrWhiteSpace(referenceValue))
            return;

        string[] lines = referenceValue
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = TrimBullet(lines[i]);
            if (line.Length == 0)
                continue;

            if (TrySplitBracketedSequence(line, out List<string> bracketedReferences))
                result.AddRange(bracketedReferences);
            else
                result.Add(line);
        }
    }

    private static bool TrySplitBracketedSequence(
        string value,
        out List<string> references)
    {
        references = new List<string>();
        int cursor = 0;
        while (cursor < value.Length)
        {
            while (cursor < value.Length && IsSeparator(value[cursor]))
                cursor++;
            if (cursor >= value.Length)
                break;

            char opening = value[cursor];
            char closing = GetClosingBracket(opening);
            if (closing == '\0')
                return false;

            int closingIndex = value.IndexOf(closing, cursor + 1);
            if (closingIndex < 0)
                return false;

            string reference = value.Substring(cursor, closingIndex - cursor + 1).Trim();
            if (reference.Length == 0)
                return false;

            references.Add(reference);
            cursor = closingIndex + 1;
        }

        return references.Count > 0;
    }

    private static string TrimBullet(string value)
    {
        string trimmed = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        if (trimmed.StartsWith("•", StringComparison.Ordinal))
            trimmed = trimmed.Substring(1).TrimStart();
        return trimmed;
    }

    private static bool IsSeparator(char value)
    {
        return char.IsWhiteSpace(value)
            || value == ','
            || value == ';'
            || value == '·'
            || value == '•';
    }

    private static char GetClosingBracket(char opening)
    {
        switch (opening)
        {
            case '<': return '>';
            case '〈': return '〉';
            case '《': return '》';
            case '[': return ']';
            default: return '\0';
        }
    }
}

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class WikiReferenceLinkHandler : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
{
    [SerializeField] private TMP_Text linkText;

    private Action<string> linkClicked;

    public void Setup(TMP_Text targetText, Action<string> onLinkClicked)
    {
        linkText = targetText != null ? targetText : GetComponent<TMP_Text>();
        linkClicked = onLinkClicked;

        if (linkText != null)
            linkText.raycastTarget = true;
    }

    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (eventData == null
            || eventData.button != UnityEngine.EventSystems.PointerEventData.InputButton.Left)
        {
            return;
        }

        int linkIndex = FindLinkIndex(eventData.position, ResolveEventCamera(eventData));
        if (linkIndex < 0 || linkClicked == null)
            return;

        linkClicked(linkText.textInfo.linkInfo[linkIndex].GetLinkID());
    }

    public bool IsPointerOverLink(Vector2 screenPosition, Camera eventCamera)
    {
        return FindLinkIndex(screenPosition, eventCamera) >= 0;
    }

    private int FindLinkIndex(Vector2 screenPosition, Camera eventCamera)
    {
        if (linkText == null)
            linkText = GetComponent<TMP_Text>();
        if (linkText == null)
            return -1;

        linkText.ForceMeshUpdate();
        int linkIndex = TMP_TextUtilities.FindIntersectingLink(
            linkText,
            screenPosition,
            eventCamera);
        return linkIndex >= 0 && linkIndex < linkText.textInfo.linkCount
            ? linkIndex
            : -1;
    }

    private Camera ResolveEventCamera(UnityEngine.EventSystems.PointerEventData eventData)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return eventData != null ? eventData.pressEventCamera : null;
    }
}

public static class WikiSearchHistoryCookie
{
    public const string SiteKey = "wiki.com";
    public const string StateKey = "wiki.search_history";

    [Serializable]
    private sealed class CookieState
    {
        public List<string> entryKeys = new List<string>();
    }

    public static List<string> LoadEntryKeys()
    {
        string json = WebRuntime.Cookies.GetSetting(SiteKey, StateKey);
        if (string.IsNullOrWhiteSpace(json))
            return new List<string>();

        CookieState state;
        try
        {
            state = JsonUtility.FromJson<CookieState>(json);
        }
        catch (ArgumentException)
        {
            return new List<string>();
        }

        return BuildOrderedUniqueKeys(state != null ? state.entryKeys : null);
    }

    public static void SaveEntryKeys(IEnumerable<string> entryKeys)
    {
        var state = new CookieState
        {
            entryKeys = BuildOrderedUniqueKeys(entryKeys)
        };
        WebRuntime.Cookies.SetSetting(SiteKey, StateKey, JsonUtility.ToJson(state));
    }

    private static List<string> BuildOrderedUniqueKeys(IEnumerable<string> entryKeys)
    {
        var result = new List<string>();
        if (entryKeys == null)
            return result;

        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string entryKey in entryKeys)
        {
            string normalized = string.IsNullOrWhiteSpace(entryKey)
                ? string.Empty
                : entryKey.Trim();
            if (normalized.Length > 0 && added.Add(normalized))
                result.Add(normalized);
        }

        return result;
    }
}

public static class WikiReferenceLinkVisitCookie
{
    public const string SiteKey = WikiSearchHistoryCookie.SiteKey;
    public const string StateKey = "wiki.visited_reference_links";

    [Serializable]
    private sealed class CookieState
    {
        public List<string> entryKeys = new List<string>();
    }

    public static bool HasVisited(string entryKey)
    {
        string normalized = NormalizeEntryKey(entryKey);
        if (normalized.Length == 0)
            return false;

        List<string> visited = LoadEntryKeys();
        for (int i = 0; i < visited.Count; i++)
        {
            if (string.Equals(visited[i], normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static void MarkVisited(string entryKey)
    {
        string normalized = NormalizeEntryKey(entryKey);
        if (normalized.Length == 0)
            return;

        List<string> visited = LoadEntryKeys();
        for (int i = 0; i < visited.Count; i++)
        {
            if (string.Equals(visited[i], normalized, StringComparison.OrdinalIgnoreCase))
                return;
        }

        visited.Add(normalized);
        SaveEntryKeys(visited);
    }

    public static List<string> LoadEntryKeys()
    {
        string json = WebRuntime.Cookies.GetSetting(SiteKey, StateKey);
        if (string.IsNullOrWhiteSpace(json))
            return new List<string>();

        try
        {
            CookieState state = JsonUtility.FromJson<CookieState>(json);
            return BuildOrderedUniqueKeys(state != null ? state.entryKeys : null);
        }
        catch (ArgumentException)
        {
            return new List<string>();
        }
    }

    private static void SaveEntryKeys(IEnumerable<string> entryKeys)
    {
        var state = new CookieState
        {
            entryKeys = BuildOrderedUniqueKeys(entryKeys)
        };
        WebRuntime.Cookies.SetSetting(SiteKey, StateKey, JsonUtility.ToJson(state));
    }

    private static List<string> BuildOrderedUniqueKeys(IEnumerable<string> entryKeys)
    {
        var result = new List<string>();
        if (entryKeys == null)
            return result;

        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string entryKey in entryKeys)
        {
            string normalized = NormalizeEntryKey(entryKey);
            if (normalized.Length > 0 && added.Add(normalized))
                result.Add(normalized);
        }

        return result;
    }

    private static string NormalizeEntryKey(string entryKey)
    {
        return string.IsNullOrWhiteSpace(entryKey) ? string.Empty : entryKey.Trim();
    }
}
