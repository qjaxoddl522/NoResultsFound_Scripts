using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
[DefaultExecutionOrder(1100)]
public class NineOctoPageController : MonoBehaviour, IProgramBrowserHistoryPage
{
    private const int MaxBookmarkCount = 20;
    private const float BookmarkVerticalSpacing = 10f;
    private const float SearchOptionsInputWidth = 520f;
    private static readonly bool DeletionHistoryEnabled = false;
    private const bool SearchOptionsEnabled = false;

    [SerializeField] private WebSearchDatabase database;
    [SerializeField] private WebSearchDatabase deletionHistoryDatabase;
    [SerializeField] private WebLoginConfig loginConfig;
    [SerializeField] private ProgramBrowserSiteData siteData;
    [SerializeField] private GameObject loginView;
    [SerializeField] private TMP_InputField usernameInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private Button loginButton;
    [SerializeField] private TMP_Text loginErrorText;
    [SerializeField] private Button deletionHistoryButton;
    [SerializeField] private GameObject deletionHistoryView;
    [SerializeField] private GameObject deletionHistoryItemPrefab;
    [SerializeField] private GameObject searchModule;
    [SerializeField] private Button titleButton;
    [SerializeField] private TMP_InputField searchInput;
    [SerializeField] private OSDropdown searchOptionDropdown;
    [SerializeField] private Button searchButton;
    [SerializeField] private Button scrollToTopButton;
    [SerializeField] private Transform resultsRoot;
    [SerializeField] private RectTransform resultsBorder;
    [SerializeField] private GameObject resultHeaderText;
    [SerializeField] private GameObject resultHeaderLine;
    [SerializeField] private GameObject resultPrefab;
    [SerializeField] private GameObject noResultTextPrefab;
    [Header("Search Result Performance")]
    [UnityEngine.Serialization.FormerlySerializedAs("resultSpawnFrameBudgetMs")]
    [SerializeField, Min(0.25f)] private float resultBindFrameBudgetMs = 4f;
    [SerializeField, Min(0f)] private float resultOverscan = 320f;
    [SerializeField] private Transform bookmarkListRoot;
    [SerializeField] private GameObject bookmarkItemPrefab;
    [SerializeField] private GameObject detailView;
    [SerializeField] private Transform detailContentRoot;
    [SerializeField] private Button backButton;
    [SerializeField] private Color detailBackgroundColor = new Color(0.915f, 0.915f, 0.915f, 1f);
    [SerializeField] private float detailViewExtraHeight = 96f;
    [Header("Community Login")]
    [SerializeField] private string communitySiteAddress = "selcatnetenin.com";

    private string SiteAddress => siteData != null ? siteData.Address : string.Empty;

    public event Action<float> ContentHeightChanged;
    public event Action BrowserHistoryStateChanged;
    public event Action<RectTransform> BrowserRevealRequested;
    public event Action BrowserScrollToTopRequested;
    public float CurrentDocumentHeight { get; private set; }

    private enum BrowserView
    {
        LoggedOut,
        Home,
        SearchResults,
        ArticleDetail,
        CommunityPost,
        DeletionHistory
    }

    private sealed class BrowserState
    {
        public bool IsLoggedIn;
        public BrowserView View;
        public string Query;
        public WebSearchField SearchField;
        public WebSearchEntry Entry;
        public PostDataSO CommunityPost;
    }

    [Serializable]
    private sealed class BrowserSaveState
    {
        public bool IsLoggedIn;
        public BrowserView View;
        public string Query;
        public WebSearchField SearchField;
        public string CommunityPostId;
        public int CommunityPostNumber;
    }

    private readonly Dictionary<int, SearchResultItem> visibleResults = new Dictionary<int, SearchResultItem>();
    private readonly List<int> resultReleaseBuffer = new List<int>();
    private readonly Vector3[] viewportCorners = new Vector3[4];
    private readonly SearchResultListLayout resultLayout = new SearchResultListLayout();
    private readonly Stack<GameObject> pooledResults = new Stack<GameObject>();
    private readonly List<GameObject> spawnedDeletionHistoryItems = new List<GameObject>();
    private readonly List<BookmarkRecord> bookmarks = new List<BookmarkRecord>();
    private GameObject resultTemplate;
    private GameObject noResultTemplate;
    private GameObject bookmarkItemTemplate;
    private GameObject spawnedNoResultText;
    private GameObject spawnedDetail;
    private Transform resultPoolRoot;
    private RectTransform resultsRootRect;
    private VerticalLayoutGroup resultsLayoutGroup;
    private ContentSizeFitter resultsSizeFitter;
    private bool resultsLayoutGroupWasEnabled;
    private bool resultsSizeFitterWasEnabled;
    private bool usesResultLayout;
    private ScrollRect resultsScrollRect;
    private Vector2 pendingResultScrollOffset;
    private bool resultsRefreshPending;
    private bool refreshingResults;
    private bool hasPinnedResults;
    private bool wasSelectingResults;
    private int selectionFirstResult;
    private int selectionEndResult;
    private float previousViewportTop = float.NaN;
    private float previousViewportBottom = float.NaN;
    private float resultCardWidth = -1f;
    private RectTransform searchInputRect;
    private float defaultSearchInputWidth;
    private bool hasDefaultSearchInputWidth;
    private Transform deletionHistoryListRoot;
    private RectTransform deletionHistoryListRect;
    private Vector2 defaultDeletionHistoryListAnchoredPosition;
    private bool hasDefaultDeletionHistoryListAnchoredPosition;
    private RectTransform bookmarkListRect;
    private RectTransform secondBookmarkListRect;
    private HorizontalLayoutGroup bookmarkHorizontalLayout;
    private HorizontalLayoutGroup secondBookmarkHorizontalLayout;
    private float defaultBookmarkListHeight;
    private RectTransform detailViewRect;
    private float defaultDetailViewHeight;
    private bool hasDefaultDetailViewHeight;
    private bool isLoggedIn;
    private string currentAccountId = string.Empty;
    private int lastLoginAttemptFrame = -1;
    private float defaultDocumentHeight;
    private bool heightRefreshQueued;
    private bool scrollToTopRefreshQueued;
    private BrowserView currentBrowserView;
    private string currentQuery = string.Empty;
    private WebSearchField currentSearchField = WebSearchField.Content;
    private WebSearchEntry currentDetailEntry;
    private PostDataSO currentCommunityPost;
    private string currentLoginErrorLocalizationKey = string.Empty;
    private string currentLoginErrorFallback = string.Empty;
    private object[] currentLoginErrorArguments = Array.Empty<object>();
    private bool suppressNextEmptyPasswordSubmit;
    private void Awake()
    {
        RecordCommunitySiteFirstVisitIfNeeded();
        AchievementProgressService.RegisterCommunityPosts(database != null ? database.Posts : null);
        CacheReferences();
        RegisterSavedPhotoSourcesFromDatabases();
        CaptureDefaultDocumentHeight();
        PrepareNoResultTemplate();
        PrepareResultTemplate();
        PrepareBookmarkItemTemplate();
        EnsureDetailViewSetup();
        BindControls();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        RefreshSearchOptionDropdown();
        WebRuntime.Changed += HandleWebRuntimeChanged;
        RestoreLoginStateFromCookies();
        ReconcileAchievementReadState();
    }

    private void OnDestroy()
    {
        resultLayout.ItemHeightChanged -= HandleResultHeightChanged;
        resultLayout.Clear();
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        WebRuntime.Changed -= HandleWebRuntimeChanged;

        if (searchButton != null)
            searchButton.onClick.RemoveListener(Search);

        if (scrollToTopButton != null)
            scrollToTopButton.onClick.RemoveListener(RequestBrowserScrollToTop);

        if (searchInput != null)
            searchInput.onSubmit.RemoveListener(HandleSubmit);

        if (loginButton != null)
        {
            loginButton.onClick.RemoveListener(Login);
            loginButton.onClick.RemoveListener(TryLoginFromControls);
        }

        if (usernameInput != null)
            usernameInput.onSubmit.RemoveListener(HandleUsernameLoginSubmit);

        if (passwordInput != null)
            passwordInput.onSubmit.RemoveListener(HandlePasswordLoginSubmit);

        if (deletionHistoryButton != null)
            deletionHistoryButton.onClick.RemoveListener(ShowDeletionHistory);

        if (titleButton != null)
            titleButton.onClick.RemoveListener(ReturnToCommunityHome);

        if (backButton != null)
            backButton.onClick.RemoveListener(ReturnToPostList);
    }

    private void Update()
    {
        HandleLoginKeyboardNavigation();
    }

    private void LateUpdate()
    {
        if (!usesResultLayout || resultsRoot == null || !resultsRoot.gameObject.activeInHierarchy)
            return;

        GetResultViewportRange(out float top, out float bottom);
        float width = GetResultCardWidth();
        if (resultsRefreshPending || hasPinnedResults
            || OSGlobalTextSelectionController.IsDraggingWithin(resultsRoot) != wasSelectingResults
            || !Mathf.Approximately(top, previousViewportTop)
            || !Mathf.Approximately(bottom, previousViewportBottom)
            || !Mathf.Approximately(width, resultCardWidth))
        {
            RefreshVisibleResults(top, bottom, width);
        }
    }

    public void Login()
    {
        if (lastLoginAttemptFrame == Time.frameCount)
            return;

        lastLoginAttemptFrame = Time.frameCount;

        string enteredUsername = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
        string enteredPassword = passwordInput != null ? passwordInput.text.Trim() : string.Empty;

        WebLoginAccount account = null;
        bool authenticated = loginConfig != null
            && loginConfig.TryAuthenticate(enteredUsername, enteredPassword, out account);

        if (authenticated)
        {
            ApplyAccount(account, enteredUsername);
            CompleteSuccessfulLogin();
            return;
        }

        SetLocalizedLoginError("error.login.invalid", "아이디 또는 비밀번호가 맞지 않습니다.");
        SuppressNextEmptyPasswordSubmit();
        ClearLoginPassword();
        FocusPasswordInput();
    }

    public bool TryDebugAutoLogin(string accountId, out string loggedInAccountId)
    {
        loggedInAccountId = string.Empty;

        if (!IsCommunitySite() || loginConfig == null || loginConfig.Accounts == null)
            return false;

        WebLoginAccount account = !string.IsNullOrWhiteSpace(accountId)
            ? loginConfig.FindAccount(accountId)
            : null;
        if (account == null)
        {
            for (int i = 0; i < loginConfig.Accounts.Count; i++)
            {
                if (loginConfig.Accounts[i] == null)
                    continue;

                account = loginConfig.Accounts[i];
                break;
            }
        }

        if (account == null || string.IsNullOrEmpty(account.NormalizedId))
            return false;

        loggedInAccountId = account.NormalizedId;
        if (isLoggedIn && string.Equals(currentAccountId, loggedInAccountId, StringComparison.Ordinal))
            return true;

        ApplyAccount(account, account.Username);
        CompleteSuccessfulLogin();
        return isLoggedIn;
    }

    private void CompleteSuccessfulLogin()
    {
        WebRuntime.Cookies.SetLoginSession(SiteAddress, currentAccountId, true);
        isLoggedIn = true;
        ClearLoginError();
        ClearLoginPassword();
        ShowLoggedInHomeState();
        GetComponentInParent<ProgramBrowserController>(true)?.ReplaceCurrentHistoryState();
        InvestigationEventBus.Raise("site.login_success", this, SiteAddress);
        TruthProgressRuntime.Complete(TruthProgressRuntime.CommunityLoginSuccessProgressId);
        ReconcileAchievementReadState();
        RequestReveal(searchModule);
    }

    public void Search()
    {
        Search(true);
    }

    private void Search(bool notifyBrowserHistory, bool preserveResultState = false)
    {
        if (!isLoggedIn)
            return;

        Dictionary<PostDataSO, float> expandedPosts = null;
        SearchResultState scrollAnchor = null;
        float anchorOffset = 0f;
        if (preserveResultState && usesResultLayout)
        {
            expandedPosts = new Dictionary<PostDataSO, float>();
            GetResultViewportRange(out float top, out _);
            int anchorIndex = resultLayout.FindFirstIntersecting(top);
            if (anchorIndex < resultLayout.Count)
            {
                scrollAnchor = resultLayout[anchorIndex];
                anchorOffset = top - scrollAnchor.Top;
            }
            for (int i = 0; i < resultLayout.Count; i++)
                if (resultLayout[i].IsExpanded && resultLayout[i].Hit.CommunityPost != null)
                    expandedPosts[resultLayout[i].Hit.CommunityPost] = resultLayout[i].Height;
        }

        string query = searchInput != null ? searchInput.text.Trim() : string.Empty;
        WebSearchField searchField = GetSelectedSearchField();
        currentSearchField = searchField;
        HideDeletionHistoryView();
        SetSearchModuleVisible(true);
        SetBookmarkListVisible(true);
        ClearDetail();
        HideDetailView();
        ClearResults();

        if (string.IsNullOrWhiteSpace(query))
        {
            SetResultsVisible(false);
            SetBackButtonVisible(false);
            RefreshResultsLayout();
            SetBrowserView(BrowserView.Home, query, null, null, notifyBrowserHistory);
            RequestReveal(searchModule);
            return;
        }

        List<WebSearchHit> hits = WebSearchService.Search(database, query, searchField);
        if (notifyBrowserHistory)
        {
            string locale = GetCurrentLocaleCode();
            AchievementProgressService.ReportSearchPerformed(query);
            InvestigationEventBus.Raise(
                "search.performed",
                this,
                query,
                new Dictionary<string, string>
                {
                    ["siteAddress"] = SiteAddress,
                    ["query"] = query,
                    ["searchField"] = searchField.ToString(),
                    ["locale"] = locale,
                    ["resultCount"] = hits.Count.ToString()
                });

            RaiseCommunityPostImpressions(hits, query, locale);
        }

        SetResultsVisible(true);
        SetResults(hits, expandedPosts);
        SetBrowserView(BrowserView.SearchResults, query, null, null, notifyBrowserHistory);
        if (!preserveResultState || !RestoreResultScrollAnchor(scrollAnchor, anchorOffset))
            RequestReveal(resultsRoot);
    }

    private void HandleSubmit(string _)
    {
        Search();
    }

    private void HandleUsernameLoginSubmit(string _)
    {
        ShowMissingLoginFieldMessageOnly();
    }

    private void HandlePasswordLoginSubmit(string _)
    {
        TryLoginFromControls();
    }

    private void TryLoginFromControls()
    {
        if (!ValidateLoginFields(focusMissingField: true))
            return;

        Login();
    }

    private void ShowMissingLoginFieldMessageOnly()
    {
        ValidateLoginFields(focusMissingField: false);
    }

    private bool ValidateLoginFields(bool focusMissingField)
    {
        string enteredUsername = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
        string enteredPassword = passwordInput != null ? passwordInput.text.Trim() : string.Empty;

        if (!string.IsNullOrEmpty(enteredPassword))
            suppressNextEmptyPasswordSubmit = false;

        if (string.IsNullOrEmpty(enteredUsername))
        {
            suppressNextEmptyPasswordSubmit = false;
            SetLocalizedLoginError("error.login.id_required", "ID를 입력하세요");
            if (focusMissingField)
                FocusInputAtEnd(usernameInput);
            return false;
        }

        if (string.IsNullOrEmpty(enteredPassword))
        {
            if (suppressNextEmptyPasswordSubmit)
            {
                suppressNextEmptyPasswordSubmit = false;
                return false;
            }

            SetLocalizedLoginError("error.login.password_required", "PW를 입력하세요");
            if (focusMissingField)
                FocusInputAtEnd(passwordInput);
            return false;
        }

        return true;
    }

    private void SuppressNextEmptyPasswordSubmit()
    {
        suppressNextEmptyPasswordSubmit = true;
    }

    private void HandleLoginKeyboardNavigation()
    {
        if (isLoggedIn || loginView == null || !loginView.activeInHierarchy)
            return;

        if (!Input.GetKeyDown(KeyCode.Tab))
            return;

        TMPInputFieldImeSupport.CommitActiveComposition();

        bool backwards = IsShiftPressed();

        if (!backwards && usernameInput != null && usernameInput.isFocused)
        {
            FocusInputAtEnd(passwordInput);
            return;
        }

        if (backwards && passwordInput != null && passwordInput.isFocused)
        {
            FocusInputAtEnd(usernameInput);
            return;
        }
    }

    private void ShowDetail(WebSearchEntry entry)
    {
        ShowDetail(entry, true);
    }

    private void ShowDetail(WebSearchEntry entry, bool notifyBrowserHistory)
    {
        if (entry == null || detailView == null)
            return;

        ClearDetail();
        SetResultsVisible(false);
        detailView.SetActive(true);
        EnsureDetailViewSetup();
        SetBackButtonVisible(true);

        if (entry.DetailPrefab != null)
        {
            spawnedDetail = Instantiate(entry.DetailPrefab, detailContentRoot, false);
            SavedPhotoRuntime.RegisterSourcesInHierarchy(spawnedDetail);
            RefreshArticleHeight(spawnedDetail);
            ApplyDetailHeight();
        }

        SetBrowserView(BrowserView.ArticleDetail, currentQuery, entry, null, notifyBrowserHistory);
        RequestReveal(spawnedDetail);
    }

    private void ReturnToPostList()
    {
        ProgramBrowserController browser = GetComponentInParent<ProgramBrowserController>(true);
        if (browser != null && browser.NavigateBack())
            return;

        Search(false);
    }

    private void ReturnToCommunityHome()
    {
        if (!isLoggedIn)
            return;

        ClearSearchInput();
        if (currentBrowserView == BrowserView.Home)
        {
            RequestReveal(searchModule);
            return;
        }

        Search(true);
    }

    private void ShowInitialState()
    {
        ClearResults();
        ClearDetail();
        SetResultsVisible(false);
        HideDetailView();
        HideDeletionHistoryView();
        SetBookmarkListVisible(true);
        SetBackButtonVisible(false);
    }

    private void ShowLoggedOutState()
    {
        isLoggedIn = false;
        currentAccountId = string.Empty;
        ClearBookmarkItems();
        ShowInitialState();
        ClearLoginFields();
        ClearLoginError();
        SetSearchModuleVisible(false);
        SetBookmarkListVisible(false);
        RefreshAccountControls();
        SetLoginVisible(true);
        SetBrowserView(BrowserView.LoggedOut, string.Empty, null, null, false);
    }

    private void ShowLoggedInHomeState()
    {
        ShowInitialState();
        SetLoginVisible(false);
        SetSearchModuleVisible(true);
        RefreshAccountControls();
        RebuildBookmarkListFromServer();
        ClearSearchInput();
        SetBrowserView(BrowserView.Home, string.Empty, null, null, false);
    }

    private void SetResults(IReadOnlyList<WebSearchHit> hits, Dictionary<PostDataSO, float> expandedPosts = null)
    {
        if (resultsRoot == null)
            return;

        if (hits == null || hits.Count <= 0)
        {
            SetResultsBorderVisible(false);
            SpawnNoResultText();
            RefreshResultsLayout();
            return;
        }

        if (resultTemplate == null)
        {
            SetResultsBorderVisible(false);
            return;
        }

        PrepareResultLayout(hits);
        if (expandedPosts != null)
        {
            for (int i = 0; i < resultLayout.Count; i++)
            {
                PostDataSO post = resultLayout[i].Hit.CommunityPost;
                if (post != null && expandedPosts.TryGetValue(post, out float estimatedHeight))
                    resultLayout[i].RestoreExpansion(estimatedHeight);
            }
            pendingResultScrollOffset = Vector2.zero;
        }
        SetResultsBorderVisible(true);
        RefreshResultsLayout();
    }

    private void RefreshVisibleResults(float top, float bottom, float width)
    {
        if (refreshingResults)
            return;
        refreshingResults = true;
        resultsRefreshPending = false;
        bool membershipChanged = false;
        try
        {
            if (!Mathf.Approximately(resultCardWidth, width))
            {
                resultCardWidth = width;
                foreach (SearchResultItem item in visibleResults.Values)
                {
                    ((RectTransform)item.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                    item.RefreshContentLayout();
                }
                membershipChanged = true;
            }

            resultLayout.GetVisibleRange(top - resultOverscan, bottom + resultOverscan, out int first, out int end);
            bool selecting = OSGlobalTextSelectionController.IsDraggingWithin(resultsRoot);
            if (selecting)
            {
                if (!wasSelectingResults)
                {
                    selectionFirstResult = first;
                    selectionEndResult = end;
                    foreach (int index in visibleResults.Keys)
                    {
                        selectionFirstResult = Mathf.Min(selectionFirstResult, index);
                        selectionEndResult = Mathf.Max(selectionEndResult, index + 1);
                    }
                }
                selectionFirstResult = Mathf.Min(selectionFirstResult, first);
                selectionEndResult = Mathf.Max(selectionEndResult, end);
                first = selectionFirstResult;
                end = selectionEndResult;
            }
            wasSelectingResults = selecting;
            hasPinnedResults = selecting;
            resultReleaseBuffer.Clear();
            foreach (var pair in visibleResults)
            {
                if (pair.Key >= first && pair.Key < end)
                    continue;
                if (pair.Value.HasActiveTextSelection)
                    hasPinnedResults = true;
                else
                    resultReleaseBuffer.Add(pair.Key);
            }
            foreach (int index in resultReleaseBuffer)
            {
                ReturnResultToPool(visibleResults[index].gameObject);
                visibleResults.Remove(index);
                membershipChanged = true;
            }

            float startedAt = Time.realtimeSinceStartup;
            bool boundAny = false;
            for (int index = first; index < end; index++)
            {
                if (visibleResults.ContainsKey(index))
                    continue;
                if (boundAny && (Time.realtimeSinceStartup - startedAt) * 1000f >= resultBindFrameBudgetMs)
                {
                    resultsRefreshPending = true;
                    break;
                }
                BindResult(index);
                membershipChanged = true;
                boundAny = true;
            }
            ApplyResultPositions();
            NotifyContentHeightChanged();
            ApplyPendingResultScrollOffset();
            previousViewportTop = top;
            previousViewportBottom = bottom;
            if (membershipChanged)
                OSGlobalTextSelectionController.RefreshVirtualizedContent(resultsRoot);
        }
        finally
        {
            refreshingResults = false;
        }
    }

    private SearchResultItem BindResult(int index)
    {
        GameObject resultObject = AcquireResultObject();
        resultObject.SetActive(false);
        resultObject.transform.SetParent(resultsRoot, false);
        SetIgnoreLayout(resultObject, true);
        RectTransform rect = (RectTransform)resultObject.transform;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, GetResultCardWidth());
        SearchResultItem item = resultObject.GetComponent<SearchResultItem>();
        if (item == null)
            item = resultObject.AddComponent<SearchResultItem>();
        // 비활성 계층은 LayoutGroup/ContentSizeFitter 계산에서 제외되므로 먼저 활성화한다.
        // 펼친 카드의 측정과 데이터 연결은 화면에 그려지기 전에 완료된다.
        resultObject.SetActive(true);
        item.Configure(resultLayout[index].Hit, ShowHit, RefreshResultsLayout, ShowImagePreview,
            ToggleBookmark, IsBookmarked, IsRead, MarkRead, SiteAddress, resultLayout[index]);
        item.SetSeparatorVisible(index < resultLayout.Count - 1);
        visibleResults.Add(index, item);
        PositionResult(item, resultLayout[index]);
        return item;
    }

    private GameObject AcquireResultObject()
    {
        while (pooledResults.Count > 0)
        {
            GameObject pooled = pooledResults.Pop();
            if (pooled != null)
                return pooled;
        }

        return resultTemplate != null
            ? Instantiate(resultTemplate, resultsRoot, false)
            : null;
    }

    private void ReturnResultToPool(GameObject resultObject)
    {
        if (resultObject == null)
            return;

        resultObject.SetActive(false);
        SearchResultItem item = resultObject.GetComponent<SearchResultItem>();
        item?.ResetForReuse();

        SetIgnoreLayout(resultObject, true);
        resultObject.transform.SetParent(GetResultPoolRoot(), false);
        pooledResults.Push(resultObject);
    }

    private Transform GetResultPoolRoot()
    {
        if (resultPoolRoot != null)
            return resultPoolRoot;

        GameObject poolObject = new GameObject("SearchResultPool", typeof(RectTransform));
        RectTransform poolRect = poolObject.GetComponent<RectTransform>();
        poolRect.SetParent(transform, false);
        poolObject.SetActive(false);
        resultPoolRoot = poolRect;
        return resultPoolRoot;
    }

    private void SpawnNoResultText()
    {
        if (resultsRoot == null)
            return;

        GameObject template = noResultTextPrefab != null ? noResultTextPrefab : noResultTemplate;
        if (template == null)
            return;

        spawnedNoResultText = Instantiate(template, resultsRoot, false);
        SetIgnoreLayout(spawnedNoResultText, false);
        spawnedNoResultText.SetActive(true);
    }

    private void ShowHit(WebSearchHit hit)
    {
        if (hit.Entry != null)
            ShowDetail(hit.Entry);

        if (hit.CommunityPost != null && CommunityPostLocalization.IsAvailable(hit.CommunityPost))
            ShowSingleExpandedHit(hit);
    }

    private void ShowSingleExpandedHit(WebSearchHit hit)
    {
        ShowSingleExpandedHit(hit, true);
    }

    private void ShowSingleExpandedHit(WebSearchHit hit, bool notifyBrowserHistory)
    {
        if (hit.CommunityPost != null && !CommunityPostLocalization.IsAvailable(hit.CommunityPost))
            return;

        if (resultsRoot == null || resultTemplate == null)
            return;

        ClearDetail();
        HideDetailView();
        ClearResults();
        SetResultsVisible(true);

        PrepareResultLayout(new[] { hit });
        SearchResultItem item = BindResult(0);
        item.ShowExpanded();

        SetResultsBorderVisible(true);
        SetBackButtonVisible(true);
        RefreshResultsLayout();
        SetBrowserView(BrowserView.CommunityPost, currentQuery, null, hit.CommunityPost, notifyBrowserHistory);
        if (notifyBrowserHistory)
        {
            AchievementProgressService.ReportCommunityPostViewed(
                ResolveCommunityPostLogId(hit.CommunityPost));
            InvestigationEventBus.Raise(
                "community_post.opened",
                this,
                ResolveCommunityPostSubjectKey(hit.CommunityPost),
                BuildCommunityPostLogMetadata(hit.CommunityPost, currentQuery, GetCurrentLocaleCode()));
        }
        RequestReveal(item.transform);
    }

    private void RaiseCommunityPostImpressions(
        IReadOnlyList<WebSearchHit> hits,
        string query,
        string locale)
    {
        if (hits == null)
            return;

        for (int i = 0; i < hits.Count; i++)
        {
            PostDataSO post = hits[i].CommunityPost;
            if (post == null)
                continue;

            InvestigationEventBus.Raise(
                "community_post.impression",
                this,
                ResolveCommunityPostSubjectKey(post),
                BuildCommunityPostLogMetadata(post, query, locale));
        }
    }

    private Dictionary<string, string> BuildCommunityPostLogMetadata(
        PostDataSO post,
        string query,
        string locale)
    {
        return new Dictionary<string, string>
        {
            ["siteAddress"] = SiteAddress,
            ["postId"] = ResolveCommunityPostLogId(post),
            ["query"] = query ?? string.Empty,
            ["locale"] = locale ?? string.Empty
        };
    }

    private static string ResolveCommunityPostLogId(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(post.PostId)
            ? ResolveCommunityPostSubjectKey(post)
            : post.PostId;
    }

    private static string GetCurrentLocaleCode()
    {
        Locale locale = LocalizationSettings.SelectedLocale;
        return locale != null ? locale.Identifier.Code : string.Empty;
    }

    public object CaptureBrowserHistoryState()
    {
        return new BrowserState
        {
            IsLoggedIn = isLoggedIn,
            View = currentBrowserView,
            Query = currentQuery,
            SearchField = currentSearchField,
            Entry = currentDetailEntry,
            CommunityPost = currentCommunityPost
        };
    }

    public string BrowserHistoryStateKey => "browser.nineocto";

    public string CaptureBrowserHistoryStateJson()
    {
        return JsonUtility.ToJson(new BrowserSaveState
        {
            IsLoggedIn = isLoggedIn,
            View = currentBrowserView,
            Query = currentQuery ?? string.Empty,
            SearchField = currentSearchField,
            CommunityPostId = currentCommunityPost != null ? currentCommunityPost.PostId : string.Empty,
            CommunityPostNumber = currentCommunityPost != null ? currentCommunityPost.PostNumber : 0
        });
    }

    public bool RestoreBrowserHistoryStateJson(string json)
    {
        BrowserSaveState saved = JsonUtility.FromJson<BrowserSaveState>(json);
        if (saved == null)
            return false;

        PostDataSO post = FindCommunityPost(saved.CommunityPostId, saved.CommunityPostNumber);
        BrowserView view = (saved.View == BrowserView.ArticleDetail
                || saved.View == BrowserView.CommunityPost)
            && post == null
            ? BrowserView.SearchResults
            : saved.View;
        return RestoreBrowserHistoryState(new BrowserState
        {
            IsLoggedIn = saved.IsLoggedIn,
            View = view,
            Query = saved.Query,
            SearchField = saved.SearchField,
            CommunityPost = post
        });
    }

    private PostDataSO FindCommunityPost(string postId, int postNumber)
    {
        if (database == null || database.Posts == null)
            return null;

        for (int i = 0; i < database.Posts.Length; i++)
        {
            PostDataSO post = database.Posts[i];
            if (post == null)
                continue;

            if (!CommunityPostLocalization.IsAvailable(post))
                continue;

            if (!string.IsNullOrWhiteSpace(postId)
                && string.Equals(post.PostId, postId.Trim(), StringComparison.OrdinalIgnoreCase))
                return post;
            if (postNumber > 0 && post.PostNumber == postNumber)
                return post;
        }

        return null;
    }

    public bool RestoreBrowserHistoryState(object state)
    {
        if (!(state is BrowserState browserState))
            return false;

        if (!WebRuntime.Cookies.IsLoggedIn(SiteAddress))
        {
            ShowLoggedOutState();
            return true;
        }

        isLoggedIn = true;
        currentAccountId = ResolveLoginAccountId(WebRuntime.Cookies.GetLoginAccount(SiteAddress));

        if (!browserState.IsLoggedIn)
        {
            ShowLoggedInHomeState();
            return true;
        }

        ShowInitialState();
        SetLoginVisible(false);
        SetSearchModuleVisible(true);
        RefreshAccountControls();
        RebuildBookmarkListFromServer();
        SetSelectedSearchField(browserState.SearchField);
        SetSearchInput(browserState.Query);

        switch (browserState.View)
        {
            case BrowserView.Home:
                Search(false);
                return true;

            case BrowserView.SearchResults:
                Search(false);
                return true;

            case BrowserView.ArticleDetail:
                currentQuery = browserState.Query ?? string.Empty;
                ShowDetail(browserState.Entry, false);
                return browserState.Entry != null;

            case BrowserView.CommunityPost:
                currentQuery = browserState.Query ?? string.Empty;
                if (browserState.CommunityPost == null
                    || !CommunityPostLocalization.IsAvailable(browserState.CommunityPost))
                    return false;

                ShowSingleExpandedHit(
                    WebSearchHit.FromCommunityPost(browserState.CommunityPost, 0, 0, string.Empty),
                    false);
                return true;

            case BrowserView.DeletionHistory:
                if (!DeletionHistoryEnabled)
                {
                    Search(false);
                    return true;
                }

                currentQuery = browserState.Query ?? string.Empty;
                ShowDeletionHistory(false);
                return true;

            default:
                ShowLoggedOutState();
                return true;
        }
    }

    private void SetBrowserView(
        BrowserView view,
        string query,
        WebSearchEntry entry,
        PostDataSO communityPost,
        bool notifyBrowserHistory)
    {
        currentBrowserView = view;
        currentQuery = query ?? string.Empty;
        currentDetailEntry = entry;
        currentCommunityPost = communityPost;
        RefreshAccountControls();

        if (notifyBrowserHistory)
            BrowserHistoryStateChanged?.Invoke();
    }

    private void RestoreLoginStateFromCookies()
    {
        if (WebRuntime.Cookies.IsLoggedIn(SiteAddress))
        {
            isLoggedIn = true;
            currentAccountId = ResolveLoginAccountId(WebRuntime.Cookies.GetLoginAccount(SiteAddress));
            ShowLoggedInHomeState();
        }
        else
        {
            ShowLoggedOutState();
        }
    }

    private void RegisterSavedPhotoSourcesFromDatabases()
    {
        if (database != null)
            SavedPhotoRuntime.RegisterSourcesFromPosts(database.Posts, SiteAddress);

        if (deletionHistoryDatabase != null)
            SavedPhotoRuntime.RegisterSourcesFromPosts(deletionHistoryDatabase.Posts, SiteAddress);
    }

    private void RecordCommunitySiteFirstVisitIfNeeded()
    {
        if (GameSaveService.IsApplyingSave)
            return;

        float elapsedSeconds = GamePlaytimeRuntime.ElapsedSeconds;
        if (!PlayerProgressMetaSaveService.TryRecordCommunitySiteFirstVisit(elapsedSeconds))
            return;

        int roundedElapsedSeconds = Mathf.Max(0, Mathf.RoundToInt(elapsedSeconds));
        GameLogEventBus.Publish(new CommunitySiteFirstVisitLog(roundedElapsedSeconds));

        Debug.Log(
            $"{nameof(NineOctoPageController)} recorded first community site visit at " +
            $"{PlayerProgressMetaSaveService.Data.communitySiteFirstVisitPlaytimeSeconds:0.##} playtime seconds.",
            this);
    }

    private void HandleWebRuntimeChanged(WebRuntimeChange change)
    {
        if (change == null)
            return;

        string normalizedSite = WebRuntime.NormalizeSiteKey(SiteAddress);
        bool affectsAll = change.Store == WebRuntimeStore.All;
        bool affectsThisSite = string.IsNullOrEmpty(change.SiteKey)
            || string.Equals(change.SiteKey, normalizedSite, StringComparison.Ordinal);

        if (!affectsAll && !affectsThisSite)
            return;

        if (change.Store == WebRuntimeStore.All || change.Store == WebRuntimeStore.Cookie)
        {
            bool cookieLoggedIn = WebRuntime.Cookies.IsLoggedIn(SiteAddress);
            if (cookieLoggedIn)
                currentAccountId = ResolveLoginAccountId(WebRuntime.Cookies.GetLoginAccount(SiteAddress));

            if (cookieLoggedIn != isLoggedIn)
                RestoreLoginStateFromCookies();
        }

        if (change.Store == WebRuntimeStore.All
            || (change.Store == WebRuntimeStore.Server && (string.IsNullOrEmpty(change.StateKey) || change.StateKey == "bookmarks")))
        {
            RebuildBookmarkListFromServer();
        }

        if (change.Store == WebRuntimeStore.All
            || (change.Store == WebRuntimeStore.Server && (string.IsNullOrEmpty(change.StateKey) || change.StateKey == "readItems")))
        {
            RefreshVisibleReadStates();
            ReconcileAchievementReadState();
        }
    }

    private void RequestReveal(GameObject target)
    {
        RequestReveal(target != null ? target.transform as RectTransform : null);
    }

    private void RequestReveal(Transform target)
    {
        RequestReveal(target as RectTransform);
    }

    private void RequestReveal(RectTransform target)
    {
        if (target != null)
            BrowserRevealRequested?.Invoke(target);
    }

    private void ShowImagePreview(Image source, Sprite fullSprite)
    {
        if (fullSprite == null)
            return;

        OSFileNodeOpener.OpenImageViewer(this, fullSprite, source);
    }

    private void ClearResults()
    {
        foreach (SearchResultItem item in visibleResults.Values)
            if (item != null)
                ReturnResultToPool(item.gameObject);
        visibleResults.Clear();
        RestoreResultLayout();
        resultLayout.Clear();

        if (resultsRoot != null)
        {
            for (int i = resultsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = resultsRoot.GetChild(i).gameObject;
                if (child == resultTemplate
                    || child == noResultTemplate
                    || child == spawnedNoResultText
                    || (resultsBorder != null && child == resultsBorder.gameObject))
                    continue;

                Destroy(child);
            }
        }

        SetResultsBorderVisible(false);
        ClearNoResultText();
    }

    private void ClearNoResultText()
    {
        if (spawnedNoResultText != null)
            Destroy(spawnedNoResultText);

        spawnedNoResultText = null;
    }

    private void ClearDetail()
    {
        if (detailContentRoot == null)
        {
            spawnedDetail = null;
            ResetDetailHeight();
            return;
        }

        for (int i = detailContentRoot.childCount - 1; i >= 0; i--)
            Destroy(detailContentRoot.GetChild(i).gameObject);

        spawnedDetail = null;
        ResetDetailHeight();
    }

    private void CacheReferences()
    {
        if (searchModule == null)
            searchModule = FindChild(transform, "SearchModule")?.gameObject;

        if (titleButton == null)
        {
            titleButton = FindComponentInChild<Button>("TitleButton")
                ?? FindComponentInChild<Button>("Title");
        }

        if (loginView == null)
            loginView = FindChild(transform, "LoginView")?.gameObject;

        if (searchInput == null && searchModule != null)
            searchInput = searchModule.GetComponentInChildren<TMP_InputField>(true);

        if (searchInput == null)
            searchInput = GetComponentInChildren<TMP_InputField>(true);

        TMPInputFieldImeSupport.Ensure(searchInput);

        if (searchOptionDropdown == null && searchModule != null)
        {
            Transform dropdownTransform = FindChild(searchModule.transform, "SearchOptionDropdown");
            if (dropdownTransform != null)
                searchOptionDropdown = dropdownTransform.GetComponent<OSDropdown>();
        }

        if (searchInput != null)
        {
            searchInputRect = searchInput.transform as RectTransform;
            if (searchInputRect != null)
            {
                defaultSearchInputWidth = searchInputRect.rect.width;
                hasDefaultSearchInputWidth = defaultSearchInputWidth > 0f;
            }
        }

        if (searchButton == null)
            searchButton = FindComponentInChild<Button>("Btn_Search");

        if (usernameInput == null)
            usernameInput = FindLoginInput("UsernameInput", "Input_Username");

        if (passwordInput == null)
            passwordInput = FindLoginInput("PasswordInput", "Input_Password");

        if (loginButton == null)
            loginButton = FindComponentInChild<Button>("Btn_Login") ?? FindComponentInChild<Button>("LoginButton");

        if (loginErrorText == null)
            loginErrorText = FindText("LoginErrorText") ?? FindText("Text_Error");

        ConfigurePasswordInput();

        if (resultsRoot == null)
            resultsRoot = FindChild(transform, "ResultsList");

        if (resultsRootRect == null && resultsRoot != null)
            resultsRootRect = resultsRoot as RectTransform;

        if (resultsBorder == null && resultsRoot != null)
            resultsBorder = FindDirectChild(resultsRoot, "Border") as RectTransform;

        if (deletionHistoryListRoot == null)
            deletionHistoryListRoot = FindChild(transform, "DeleteList");

        if (deletionHistoryListRect == null && deletionHistoryListRoot != null)
            deletionHistoryListRect = deletionHistoryListRoot as RectTransform;

        CaptureDefaultDeletionHistoryListPosition();

        if (bookmarkListRoot == null)
            bookmarkListRoot = FindChild(transform, "BookmarkGroup");

        if (bookmarkListRect == null && bookmarkListRoot != null)
        {
            bookmarkListRect = bookmarkListRoot as RectTransform;
            if (bookmarkListRect != null)
                defaultBookmarkListHeight = bookmarkListRect.rect.height;
        }

        if (bookmarkHorizontalLayout == null && bookmarkListRoot != null)
            bookmarkHorizontalLayout = bookmarkListRoot.GetComponent<HorizontalLayoutGroup>();

        EnsureSecondBookmarkRow();

        if (resultHeaderText == null)
            resultHeaderText = FindResultHeaderText()?.gameObject;

        if (resultHeaderLine == null && searchModule != null)
            resultHeaderLine = FindDirectChild(searchModule.transform, "Line")?.gameObject;

        if (detailView == null)
            detailView = FindChild(transform, "DetailView")?.gameObject;

        if (detailViewRect == null && detailView != null)
            detailViewRect = detailView.GetComponent<RectTransform>();

        CaptureDefaultDetailViewHeight();
    }

    private void PrepareResultTemplate()
    {
        if (resultTemplate != null)
            return;

        if (resultPrefab != null)
        {
            resultTemplate = resultPrefab;
            return;
        }

        if (resultsRoot == null || resultsRoot.childCount <= 0)
            return;

        for (int i = 0; i < resultsRoot.childCount; i++)
        {
            GameObject child = resultsRoot.GetChild(i).gameObject;
            if (child == noResultTemplate)
                continue;

            resultTemplate = child;
            break;
        }

        if (resultTemplate == null)
            return;

        resultTemplate.SetActive(false);
        SetIgnoreLayout(resultTemplate, true);
    }

    private void PrepareNoResultTemplate()
    {
        if (noResultTemplate != null)
            return;

        if (noResultTextPrefab != null)
        {
            noResultTemplate = noResultTextPrefab;
            return;
        }

        if (resultsRoot == null)
            return;

        Transform found = FindDirectChild(resultsRoot, "NoResultText") ?? FindChild(resultsRoot, "NoResultText");
        if (found == null)
            return;

        noResultTemplate = found.gameObject;
        noResultTemplate.SetActive(false);
        SetIgnoreLayout(noResultTemplate, true);
    }

    private void PrepareBookmarkItemTemplate()
    {
        if (bookmarkItemTemplate != null)
            return;

        if (bookmarkItemPrefab != null)
        {
            bookmarkItemTemplate = bookmarkItemPrefab;
            return;
        }

        if (bookmarkListRoot == null)
            return;

        Transform found = FindDirectChild(bookmarkListRoot, "BookmarkItem")
            ?? FindChild(bookmarkListRoot, "BookmarkItem");
        if (found == null)
            return;

        bookmarkItemTemplate = found.gameObject;
        bookmarkItemTemplate.SetActive(false);
        SetIgnoreLayout(bookmarkItemTemplate, true);
    }

    private void EnsureSecondBookmarkRow()
    {
        if (secondBookmarkListRect != null || bookmarkListRect == null)
            return;

        Transform existing = FindDirectChild(bookmarkListRect.parent, "BookmarkGroupRow2");
        if (existing != null)
        {
            secondBookmarkListRect = existing as RectTransform;
            secondBookmarkHorizontalLayout = existing.GetComponent<HorizontalLayoutGroup>();
            if (existing.GetComponent<BrowserOverlayElement>() == null)
                existing.gameObject.AddComponent<BrowserOverlayElement>();
            return;
        }

        GameObject rowObject = new GameObject(
            "BookmarkGroupRow2",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(BrowserOverlayElement));
        secondBookmarkListRect = rowObject.GetComponent<RectTransform>();
        secondBookmarkListRect.SetParent(bookmarkListRect.parent, false);
        secondBookmarkListRect.SetSiblingIndex(bookmarkListRect.GetSiblingIndex() + 1);
        secondBookmarkListRect.anchorMin = bookmarkListRect.anchorMin;
        secondBookmarkListRect.anchorMax = bookmarkListRect.anchorMax;
        secondBookmarkListRect.pivot = bookmarkListRect.pivot;
        secondBookmarkListRect.anchoredPosition = bookmarkListRect.anchoredPosition
            + new Vector2(0f, -(defaultBookmarkListHeight + BookmarkVerticalSpacing));
        secondBookmarkListRect.sizeDelta = bookmarkListRect.sizeDelta;

        secondBookmarkHorizontalLayout = rowObject.GetComponent<HorizontalLayoutGroup>();
        CopyHorizontalLayout(bookmarkHorizontalLayout, secondBookmarkHorizontalLayout);
        rowObject.SetActive(false);
    }

    private static void CopyHorizontalLayout(HorizontalLayoutGroup source, HorizontalLayoutGroup destination)
    {
        if (destination == null)
            return;

        if (source == null)
        {
            destination.spacing = 10f;
            destination.childForceExpandWidth = false;
            destination.childForceExpandHeight = true;
            destination.childControlWidth = true;
            destination.childControlHeight = false;
            return;
        }

        destination.padding = new RectOffset(
            source.padding.left,
            source.padding.right,
            source.padding.top,
            source.padding.bottom);
        destination.childAlignment = source.childAlignment;
        destination.spacing = source.spacing;
        destination.childForceExpandWidth = source.childForceExpandWidth;
        destination.childForceExpandHeight = source.childForceExpandHeight;
        destination.childControlWidth = source.childControlWidth;
        destination.childControlHeight = source.childControlHeight;
        destination.childScaleWidth = source.childScaleWidth;
        destination.childScaleHeight = source.childScaleHeight;
        destination.reverseArrangement = source.reverseArrangement;
    }

    private void EnsureDetailViewSetup()
    {
        if (detailView == null)
            return;

        Image background = detailView.GetComponent<Image>();
        if (background != null)
            background.color = detailBackgroundColor;

        if (detailViewRect == null)
            detailViewRect = detailView.GetComponent<RectTransform>();

        if (detailContentRoot == null)
            detailContentRoot = EnsureDetailContentRoot(detailView.transform);

        if (backButton == null)
            backButton = FindDetailBackButton();

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(ReturnToPostList);
            backButton.onClick.AddListener(ReturnToPostList);
        }
    }

    private Transform EnsureDetailContentRoot(Transform parent)
    {
        Transform existing = FindDirectChild(parent, "DetailContentRoot");
        if (existing != null)
            return existing;

        GameObject root = new GameObject("DetailContentRoot", typeof(RectTransform));
        root.transform.SetParent(parent, false);

        RectTransform rectTransform = root.GetComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(0f, 0f);
        rectTransform.anchorMax = new Vector2(1f, 1f);
        rectTransform.offsetMin = new Vector2(20f, 20f);
        rectTransform.offsetMax = new Vector2(-20f, -76f);
        rectTransform.pivot = new Vector2(0.5f, 1f);

        return root.transform;
    }

    private Button FindDetailBackButton()
    {
        if (detailView == null)
            return null;

        Transform found = FindChild(detailView.transform, "BackButton") ?? FindChild(detailView.transform, "Btn_Back");
        return found != null ? found.GetComponent<Button>() : null;
    }

    private void CaptureDefaultDetailViewHeight()
    {
        if (hasDefaultDetailViewHeight || detailViewRect == null)
            return;

        defaultDetailViewHeight = detailViewRect.rect.height;
        hasDefaultDetailViewHeight = true;
    }

    private void ApplyDetailHeight()
    {
        CaptureDefaultDetailViewHeight();

        if (spawnedDetail == null || detailViewRect == null)
            return;

        float detailHeight = GetPreferredRectHeight(spawnedDetail);
        if (detailHeight <= 0f)
            return;

        float detailViewHeight = Mathf.Max(defaultDetailViewHeight, detailHeight + detailViewExtraHeight);
        SetRectHeight(detailViewRect, detailViewHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(detailViewRect);
    }

    private void ResetDetailHeight()
    {
        if (!hasDefaultDetailViewHeight || detailViewRect == null)
            return;

        SetRectHeight(detailViewRect, defaultDetailViewHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(detailViewRect);
    }

    private void BindControls()
    {
        if (searchButton != null)
        {
            searchButton.onClick.RemoveListener(Search);
            searchButton.onClick.AddListener(Search);
        }

        if (scrollToTopButton != null)
        {
            scrollToTopButton.onClick.RemoveListener(RequestBrowserScrollToTop);
            scrollToTopButton.onClick.AddListener(RequestBrowserScrollToTop);
        }

        if (searchInput != null)
        {
            searchInput.onSubmit.RemoveListener(HandleSubmit);
            searchInput.onSubmit.AddListener(HandleSubmit);
        }

        if (loginButton != null)
        {
            loginButton.onClick.RemoveListener(Login);
            loginButton.onClick.RemoveListener(TryLoginFromControls);
            loginButton.onClick.AddListener(TryLoginFromControls);
        }

        if (usernameInput != null)
        {
            usernameInput.onSubmit.RemoveListener(HandleUsernameLoginSubmit);
            usernameInput.onSubmit.AddListener(HandleUsernameLoginSubmit);
        }

        if (passwordInput != null)
        {
            passwordInput.onSubmit.RemoveListener(HandlePasswordLoginSubmit);
            passwordInput.onSubmit.AddListener(HandlePasswordLoginSubmit);
        }

        if (deletionHistoryButton != null)
        {
            deletionHistoryButton.onClick.RemoveListener(ShowDeletionHistory);
            if (DeletionHistoryEnabled)
                deletionHistoryButton.onClick.AddListener(ShowDeletionHistory);
        }

        if (titleButton != null)
        {
            titleButton.onClick.RemoveListener(ReturnToCommunityHome);
            titleButton.onClick.AddListener(ReturnToCommunityHome);
        }
    }

    private void SetLoginVisible(bool visible)
    {
        if (loginView != null)
            loginView.SetActive(visible);
    }

    private void SetSearchModuleVisible(bool visible)
    {
        if (searchModule != null)
            searchModule.SetActive(visible);
    }

    private void RefreshAccountControls()
    {
        bool showDeletionHistoryButton = DeletionHistoryEnabled
            && isLoggedIn
            && currentBrowserView != BrowserView.DeletionHistory;
        bool showSearchOptions = SearchOptionsEnabled && isLoggedIn;

        if (deletionHistoryButton != null)
        {
            deletionHistoryButton.gameObject.SetActive(showDeletionHistoryButton);
            deletionHistoryButton.interactable = showDeletionHistoryButton;
        }

        if (deletionHistoryView != null && !isLoggedIn)
            deletionHistoryView.SetActive(false);

        if (searchOptionDropdown != null)
        {
            searchOptionDropdown.gameObject.SetActive(showSearchOptions);
            searchOptionDropdown.Interactable = showSearchOptions;

            if (!showSearchOptions)
                searchOptionDropdown.SetValueWithoutNotify((int)WebSearchField.Content);
        }

        if (!showSearchOptions)
            currentSearchField = WebSearchField.Content;

        if (searchInputRect != null && hasDefaultSearchInputWidth)
        {
            float width = showSearchOptions ? SearchOptionsInputWidth : defaultSearchInputWidth;
            searchInputRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }
    }

    private void ShowDeletionHistory()
    {
        ShowDeletionHistory(true);
    }

    private void ShowDeletionHistory(bool notifyBrowserHistory)
    {
        if (!DeletionHistoryEnabled || !isLoggedIn)
            return;

        ClearResults();
        ClearDeletionHistoryItems();
        ClearDetail();
        SetSearchModuleVisible(false);
        SetResultsVisible(false);
        SetBookmarkListVisible(false);
        HideDetailView();
        SetBackButtonVisible(true);

        if (deletionHistoryView != null)
        {
            deletionHistoryView.SetActive(true);
            PopulateDeletionHistoryList();
            SetBrowserView(BrowserView.DeletionHistory, currentQuery, null, null, notifyBrowserHistory);
            RequestReveal(deletionHistoryView);
            return;
        }

        SetBrowserView(BrowserView.DeletionHistory, currentQuery, null, null, notifyBrowserHistory);
    }

    private void SetResultsVisible(bool visible)
    {
        if (resultHeaderText != null)
            resultHeaderText.SetActive(visible);

        if (resultHeaderLine != null)
            resultHeaderLine.SetActive(visible);

        if (resultsRoot != null)
            resultsRoot.gameObject.SetActive(visible);
    }

    private void SetResultsBorderVisible(bool visible)
    {
        if (resultsBorder == null && resultsRoot != null)
            resultsBorder = FindDirectChild(resultsRoot, "Border") as RectTransform;

        if (resultsBorder == null)
            return;

        resultsBorder.gameObject.SetActive(visible);
        if (visible)
            resultsBorder.SetAsLastSibling();
    }

    private void SetBackButtonVisible(bool visible)
    {
        if (backButton != null)
            backButton.gameObject.SetActive(visible);
    }

    private void HideDetailView()
    {
        if (detailView != null)
            detailView.SetActive(false);
    }

    private void HideDeletionHistoryView()
    {
        if (deletionHistoryView != null)
            deletionHistoryView.SetActive(false);

        ClearDeletionHistoryItems();
    }

    private void SetBookmarkListVisible(bool visible)
    {
        if (bookmarkListRoot != null)
            bookmarkListRoot.gameObject.SetActive(visible);

        if (secondBookmarkListRect != null)
            secondBookmarkListRect.gameObject.SetActive(visible && secondBookmarkListRect.childCount > 0);
    }

    private void PopulateDeletionHistoryList()
    {
        ClearDeletionHistoryItems();

        GameObject deletionHistoryTemplate = deletionHistoryItemPrefab != null ? deletionHistoryItemPrefab : resultTemplate;
        if (deletionHistoryListRoot == null || deletionHistoryTemplate == null)
            return;

        PostDataSO[] posts = deletionHistoryDatabase != null ? deletionHistoryDatabase.Posts : null;
        if (posts == null || posts.Length <= 0)
        {
            RebuildDeletionHistoryLayout();
            return;
        }

        for (int i = 0; i < posts.Length; i++)
        {
            PostDataSO post = posts[i];
            if (post == null || !CommunityPostLocalization.IsAvailable(post))
                continue;

            GameObject itemObject = Instantiate(deletionHistoryTemplate, deletionHistoryListRoot, false);
            SetIgnoreLayout(itemObject, false);
            itemObject.SetActive(true);

            SearchResultItem item = itemObject.GetComponent<SearchResultItem>();
            if (item == null)
                item = itemObject.AddComponent<SearchResultItem>();

            WebSearchHit hit = WebSearchHit.FromCommunityPost(post, 0, i, CreateDeletionHistoryPreview(post));
            item.Configure(hit, ShowHit, RebuildDeletionHistoryLayout, ShowImagePreview, null, null, null, null, SiteAddress);
            item.SetModerationInfo(post.ModeratedBy, post.ModerationReason);
            spawnedDeletionHistoryItems.Add(itemObject);
        }

        RebuildDeletionHistoryLayout();
    }

    private void ClearDeletionHistoryItems()
    {
        for (int i = 0; i < spawnedDeletionHistoryItems.Count; i++)
        {
            if (spawnedDeletionHistoryItems[i] != null)
                Destroy(spawnedDeletionHistoryItems[i]);
        }

        spawnedDeletionHistoryItems.Clear();
    }

    private void RebuildDeletionHistoryLayout()
    {
        if (deletionHistoryListRect == null && deletionHistoryListRoot != null)
            deletionHistoryListRect = deletionHistoryListRoot as RectTransform;

        CaptureDefaultDeletionHistoryListPosition();

        if (deletionHistoryListRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(deletionHistoryListRect);
            Canvas.ForceUpdateCanvases();

            float preferredHeight = LayoutUtility.GetPreferredHeight(deletionHistoryListRect);
            if (preferredHeight > 0f)
                SetRectHeight(deletionHistoryListRect, preferredHeight);

            RestoreDeletionHistoryListPosition();

            LayoutRebuilder.ForceRebuildLayoutImmediate(deletionHistoryListRect);
        }

        Canvas.ForceUpdateCanvases();
        NotifyContentHeightChanged();
        QueueNextFrameHeightRefresh();
    }

    private void CaptureDefaultDeletionHistoryListPosition()
    {
        if (hasDefaultDeletionHistoryListAnchoredPosition || deletionHistoryListRect == null)
            return;

        defaultDeletionHistoryListAnchoredPosition = deletionHistoryListRect.anchoredPosition;
        hasDefaultDeletionHistoryListAnchoredPosition = true;
    }

    private void RestoreDeletionHistoryListPosition()
    {
        if (!hasDefaultDeletionHistoryListAnchoredPosition || deletionHistoryListRect == null)
            return;

        deletionHistoryListRect.anchoredPosition = defaultDeletionHistoryListAnchoredPosition;
    }

    private bool ToggleBookmark(WebSearchHit hit)
    {
        if (!TryGetContentItemId(hit, out string bookmarkId))
            return false;

        if (WebRuntime.Server.IsAccountBookmarked(SiteAddress, currentAccountId, bookmarkId))
            WebRuntime.Server.RemoveAccountBookmark(SiteAddress, currentAccountId, bookmarkId);
        else
            WebRuntime.Server.AddAccountBookmark(SiteAddress, currentAccountId, bookmarkId, MaxBookmarkCount);

        bool bookmarked = IsBookmarked(hit);
        RefreshVisibleBookmarkStates();
        return bookmarked;
    }

    private bool IsBookmarked(WebSearchHit hit)
    {
        return TryGetContentItemId(hit, out string bookmarkId)
            && WebRuntime.Server.IsAccountBookmarked(SiteAddress, currentAccountId, bookmarkId);
    }

    private void AddBookmark(WebSearchHit hit)
    {
        if (TryGetContentItemId(hit, out string bookmarkId))
            WebRuntime.Server.AddAccountBookmark(SiteAddress, currentAccountId, bookmarkId, MaxBookmarkCount);
    }

    private void RemoveBookmark(WebSearchHit hit)
    {
        if (TryGetContentItemId(hit, out string bookmarkId))
            WebRuntime.Server.RemoveAccountBookmark(SiteAddress, currentAccountId, bookmarkId);
    }

    private void RebuildBookmarkListFromServer()
    {
        ClearBookmarkItems();

        if (bookmarkListRoot == null || bookmarkItemTemplate == null)
            return;

        IReadOnlyList<string> bookmarkIds = WebRuntime.Server.GetAccountBookmarks(SiteAddress, currentAccountId);
        for (int i = 0; i < bookmarkIds.Count; i++)
        {
            if (TryResolveBookmark(bookmarkIds[i], out WebSearchHit hit))
                AddBookmarkItem(hit);
        }

        RebuildBookmarkListLayout();
        RefreshVisibleBookmarkStates();
    }

    private void AddBookmarkItem(WebSearchHit hit)
    {
        GameObject itemObject = Instantiate(bookmarkItemTemplate, bookmarkListRoot, false);
        SetIgnoreLayout(itemObject, false);
        itemObject.SetActive(true);

        BookmarkItem item = itemObject.GetComponent<BookmarkItem>();
        if (item == null)
            item = itemObject.AddComponent<BookmarkItem>();

        item.Configure(GetBookmarkTitle(hit), () => ShowBookmarkedHit(hit), () => RemoveBookmark(hit));
        bookmarks.Add(new BookmarkRecord(hit, itemObject));
    }

    private void ShowBookmarkedHit(WebSearchHit hit)
    {
        ShowHit(hit);

        if (hit.CommunityPost != null)
        {
            RefreshResultsLayout();
            RequestBrowserScrollToTop();
        }
    }

    private void RequestBrowserScrollToTop()
    {
        BrowserScrollToTopRequested?.Invoke();

        if (!isActiveAndEnabled || scrollToTopRefreshQueued)
            return;

        StartCoroutine(RequestBrowserScrollToTopNextFrame());
    }

    private IEnumerator RequestBrowserScrollToTopNextFrame()
    {
        scrollToTopRefreshQueued = true;
        yield return null;
        scrollToTopRefreshQueued = false;

        if (resultsRootRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(resultsRootRect);

        Canvas.ForceUpdateCanvases();
        NotifyContentHeightChanged();
        BrowserScrollToTopRequested?.Invoke();
    }

    private void ClearBookmarkItems()
    {
        for (int i = bookmarks.Count - 1; i >= 0; i--)
        {
            BookmarkRecord bookmark = bookmarks[i];
            if (bookmark.ItemObject != null)
            {
                bookmark.ItemObject.SetActive(false);
                Destroy(bookmark.ItemObject);
            }

            bookmarks.RemoveAt(i);
        }
    }

    private void RefreshVisibleBookmarkStates()
    {
        foreach (SearchResultItem item in visibleResults.Values)
        {
            if (item != null)
                item.SetBookmarked(item.State != null && IsBookmarked(item.State.Hit));
        }
    }

    private bool IsRead(WebSearchHit hit)
    {
        return TryGetContentItemId(hit, out string itemId)
            && WebRuntime.Server.IsAccountItemRead(SiteAddress, currentAccountId, itemId);
    }

    private void MarkRead(WebSearchHit hit)
    {
        if (TryGetContentItemId(hit, out string itemId))
            WebRuntime.Server.MarkAccountItemRead(SiteAddress, currentAccountId, itemId);
    }

    private void ReconcileAchievementReadState()
    {
        if (!isLoggedIn || database == null)
            return;

        AchievementProgressService.ReconcileCommunityReadState(
            database.Posts,
            SiteAddress,
            currentAccountId);
    }

    private void RefreshVisibleReadStates()
    {
        foreach (SearchResultItem item in visibleResults.Values)
        {
            if (item != null)
                item.SetRead(item.State != null && IsRead(item.State.Hit));
        }
    }

    private void RebuildBookmarkListLayout()
    {
        if (bookmarkListRect == null && bookmarkListRoot != null)
            bookmarkListRect = bookmarkListRoot as RectTransform;

        if (bookmarkListRect == null)
            return;

        EnsureSecondBookmarkRow();
        Canvas.ForceUpdateCanvases();

        int firstRowCount = 0;
        int secondRowCount = 0;

        for (int i = 0; i < bookmarks.Count; i++)
        {
            RectTransform itemRect = bookmarks[i].ItemObject != null
                ? bookmarks[i].ItemObject.transform as RectTransform
                : null;
            if (itemRect == null || !itemRect.gameObject.activeSelf)
                continue;

            bool placeOnFirstRow = firstRowCount < 10;
            RectTransform targetRow = placeOnFirstRow || secondBookmarkListRect == null
                ? bookmarkListRect
                : secondBookmarkListRect;

            if (itemRect.parent != targetRow)
                itemRect.SetParent(targetRow, false);

            if (placeOnFirstRow)
            {
                firstRowCount++;
            }
            else
            {
                secondRowCount++;
            }
        }

        if (secondBookmarkListRect != null)
            secondBookmarkListRect.gameObject.SetActive(secondRowCount > 0);

        LayoutRebuilder.ForceRebuildLayoutImmediate(bookmarkListRect);
        if (secondBookmarkListRect != null && secondRowCount > 0)
            LayoutRebuilder.ForceRebuildLayoutImmediate(secondBookmarkListRect);

        NotifyContentHeightChanged();
    }

    private bool TryGetContentItemId(WebSearchHit hit, out string itemId)
    {
        itemId = string.Empty;

        if (hit.CommunityPost != null && hit.CommunityPost.PostNumber > 0)
        {
            itemId = $"post:{hit.CommunityPost.PostNumber:000}";
            return true;
        }

        return false;
    }

    private bool TryResolveBookmark(string bookmarkId, out WebSearchHit hit)
    {
        hit = default;
        if (string.IsNullOrWhiteSpace(bookmarkId))
            return false;

        if (bookmarkId.StartsWith("post:", StringComparison.Ordinal))
        {
            string numberText = bookmarkId.Substring("post:".Length);
            if (!int.TryParse(numberText, out int postNumber))
                return false;

            PostDataSO post = FindCommunityPost(postNumber);
            if (post == null)
                return false;

            hit = WebSearchHit.FromCommunityPost(post, 0, postNumber, string.Empty);
            return true;
        }

        return false;
    }

    private PostDataSO FindCommunityPost(int postNumber)
    {
        if (database == null || database.Posts == null)
            return null;

        for (int i = 0; i < database.Posts.Length; i++)
        {
            PostDataSO post = database.Posts[i];
            if (post != null
                && post.PostNumber == postNumber
                && CommunityPostLocalization.IsAvailable(post))
                return post;
        }

        return null;
    }

    private static string ResolveCommunityPostSubjectKey(PostDataSO communityPost)
    {
        if (communityPost == null)
            return string.Empty;

        if (communityPost.PostNumber > 0)
            return $"post-{communityPost.PostNumber:000}";

        return communityPost.name;
    }

    private static bool IsSameHit(WebSearchHit a, WebSearchHit b)
    {
        if (a.Entry != null || b.Entry != null)
            return ReferenceEquals(a.Entry, b.Entry);

        if (a.CommunityPost != null || b.CommunityPost != null)
            return ReferenceEquals(a.CommunityPost, b.CommunityPost);

        return a.Title == b.Title && a.Category == b.Category;
    }

    private static string GetBookmarkTitle(WebSearchHit hit)
    {
        if (hit.CommunityPost != null)
        {
            string title = CommunityPostLocalization.GetTitle(hit.CommunityPost).Trim();
            if (!string.IsNullOrEmpty(title))
                return title;
        }

        return hit.Title ?? string.Empty;
    }

    private static string CreateDeletionHistoryPreview(PostDataSO post)
    {
        if (post == null)
            return string.Empty;

        string content = WebSearchEntryTextReader.NormalizePreviewText(
            CommunityPostLocalization.GetPlainContent(post));
        return !string.IsNullOrWhiteSpace(content)
            ? WebSearchEntryTextReader.Shorten(content, 96)
            : string.Empty;
    }

    private bool IsCommunitySite()
    {
        string currentSite = ProgramBrowserController.NormalizeAddress(SiteAddress);
        string communitySite = ProgramBrowserController.NormalizeAddress(communitySiteAddress);
        return !string.IsNullOrEmpty(currentSite)
            && !string.IsNullOrEmpty(communitySite)
            && string.Equals(currentSite, communitySite, StringComparison.Ordinal);
    }

    private string ResolveLoginAccountId(string accountId)
    {
        string normalizedId = WebLoginConfig.NormalizeAccountId(accountId);
        if (!string.IsNullOrEmpty(normalizedId))
            return normalizedId;

        return loginConfig != null
            && loginConfig.Accounts != null
            && loginConfig.Accounts.Count > 0
            ? loginConfig.Accounts[0].NormalizedId
            : string.Empty;
    }

    private void ApplyAccount(WebLoginAccount account, string fallbackAccountId)
    {
        currentAccountId = account != null && !string.IsNullOrEmpty(account.NormalizedId)
            ? account.NormalizedId
            : ResolveLoginAccountId(fallbackAccountId);
    }

    private WebSearchField GetSelectedSearchField()
    {
        if (!SearchOptionsEnabled || !isLoggedIn || searchOptionDropdown == null)
            return WebSearchField.Content;

        return searchOptionDropdown.Value == (int)WebSearchField.Author
            ? WebSearchField.Author
            : WebSearchField.Content;
    }

    private void SetSelectedSearchField(WebSearchField searchField)
    {
        WebSearchField allowedField = SearchOptionsEnabled
            && isLoggedIn
            && searchField == WebSearchField.Author
            ? WebSearchField.Author
            : WebSearchField.Content;

        currentSearchField = allowedField;
        if (searchOptionDropdown != null)
            searchOptionDropdown.SetValueWithoutNotify((int)allowedField);
    }

    private void SetLocalizedLoginError(string key, string fallback, params object[] arguments)
    {
        currentLoginErrorLocalizationKey = key ?? string.Empty;
        currentLoginErrorFallback = fallback ?? string.Empty;
        currentLoginErrorArguments = arguments ?? Array.Empty<object>();
        RefreshCurrentLoginError();
    }

    private void ClearLoginError()
    {
        currentLoginErrorLocalizationKey = string.Empty;
        currentLoginErrorFallback = string.Empty;
        currentLoginErrorArguments = Array.Empty<object>();

        if (loginErrorText != null)
            loginErrorText.text = string.Empty;
    }

    private void RefreshCurrentLoginError()
    {
        if (loginErrorText == null || string.IsNullOrEmpty(currentLoginErrorLocalizationKey))
            return;

        loginErrorText.text = NineOctoCommunityText.Get(
            currentLoginErrorLocalizationKey,
            currentLoginErrorFallback,
            currentLoginErrorArguments);
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshSearchOptionDropdown();
        RefreshCurrentLoginError();
        RefreshLocalizedCommunityContent();
    }

    private void RefreshLocalizedCommunityContent()
    {
        if (!isLoggedIn)
            return;

        RebuildBookmarkListFromServer();

        switch (currentBrowserView)
        {
            case BrowserView.SearchResults:
                Search(false, true);
                break;

            case BrowserView.CommunityPost:
                if (currentCommunityPost != null
                    && CommunityPostLocalization.IsAvailable(currentCommunityPost))
                {
                    ShowSingleExpandedHit(
                        WebSearchHit.FromCommunityPost(
                            currentCommunityPost,
                            0,
                            0,
                            CommunityPostLocalization.GetPreview(currentCommunityPost)),
                        false);
                }
                else
                {
                    Search(false);
                }
                break;

            case BrowserView.DeletionHistory:
                PopulateDeletionHistoryList();
                break;
        }
    }

    private void RefreshSearchOptionDropdown()
    {
        if (searchOptionDropdown == null)
            return;

        int selectedValue = searchOptionDropdown.Value;
        searchOptionDropdown.SetOptions(new[]
        {
            NineOctoCommunityText.Get("ui.search.option.content", "글내용 검색"),
            NineOctoCommunityText.Get("ui.search.option.author", "작성자 검색")
        });
        searchOptionDropdown.SetValueWithoutNotify(Mathf.Clamp(selectedValue, 0, searchOptionDropdown.Options.Count - 1));
    }

    private void ClearLoginFields()
    {
        if (usernameInput != null)
            usernameInput.SetTextWithoutNotify(string.Empty);

        ClearLoginPassword();
    }

    private void ClearLoginPassword()
    {
        if (passwordInput != null)
        {
            passwordInput.SetTextWithoutNotify(string.Empty);
            passwordInput.ForceLabelUpdate();
        }
    }

    private void ClearSearchInput()
    {
        if (searchInput != null)
            searchInput.SetTextWithoutNotify(string.Empty);
    }

    private void SetSearchInput(string value)
    {
        if (searchInput != null)
            searchInput.SetTextWithoutNotify(value ?? string.Empty);
    }

    private void FocusPasswordInput()
    {
        FocusInputAtEnd(passwordInput);
    }

    private void ConfigurePasswordInput()
    {
        if (usernameInput != null)
            usernameInput.lineType = TMP_InputField.LineType.SingleLine;

        if (passwordInput == null)
            return;

        passwordInput.contentType = TMP_InputField.ContentType.Password;
        passwordInput.lineType = TMP_InputField.LineType.SingleLine;
        passwordInput.richText = false;
        passwordInput.ForceLabelUpdate();
    }

    private void PrepareResultLayout(IReadOnlyList<WebSearchHit> hits)
    {
        resultsRootRect = resultsRoot as RectTransform;
        if (!usesResultLayout)
        {
            resultsLayoutGroup = resultsRoot.GetComponent<VerticalLayoutGroup>();
            resultsSizeFitter = resultsRoot.GetComponent<ContentSizeFitter>();
            resultsLayoutGroupWasEnabled = resultsLayoutGroup != null && resultsLayoutGroup.enabled;
            resultsSizeFitterWasEnabled = resultsSizeFitter != null && resultsSizeFitter.enabled;
        }

        // Preserve the authored spacing/alignment, but let result data own the list height.
        if (resultsLayoutGroup != null)
            resultsLayoutGroup.enabled = false;
        if (resultsSizeFitter != null)
            resultsSizeFitter.enabled = false;
        usesResultLayout = true;
        resultsScrollRect = resultsRoot.GetComponentInParent<ScrollRect>();
        pendingResultScrollOffset = Vector2.zero;
        resultsRefreshPending = true;
        hasPinnedResults = false;
        wasSelectingResults = false;
        previousViewportTop = previousViewportBottom = float.NaN;
        resultCardWidth = -1f;

        LayoutElement templateLayout = resultTemplate.GetComponent<LayoutElement>();
        RectTransform templateRect = resultTemplate.transform as RectTransform;
        float collapsedHeight = templateLayout != null && templateLayout.preferredHeight > 0f
            ? templateLayout.preferredHeight
            : templateRect != null ? templateRect.rect.height : 1f;
        resultLayout.ItemHeightChanged -= HandleResultHeightChanged;
        resultLayout.Reset(hits, collapsedHeight,
            resultsLayoutGroup != null ? resultsLayoutGroup.spacing : 0f,
            resultsLayoutGroup != null ? resultsLayoutGroup.padding.top : 0f,
            resultsLayoutGroup != null ? resultsLayoutGroup.padding.bottom : 0f);
        resultLayout.ItemHeightChanged += HandleResultHeightChanged;
    }

    private void RestoreResultLayout()
    {
        resultLayout.ItemHeightChanged -= HandleResultHeightChanged;
        if (!usesResultLayout)
            return;

        if (resultsLayoutGroup != null)
            resultsLayoutGroup.enabled = resultsLayoutGroupWasEnabled;
        if (resultsSizeFitter != null)
            resultsSizeFitter.enabled = resultsSizeFitterWasEnabled;
        usesResultLayout = false;
        resultsRefreshPending = false;
        pendingResultScrollOffset = Vector2.zero;
    }

    private void HandleResultHeightChanged(SearchResultState state, float previousHeight)
    {
        resultsRefreshPending = true;
        if (resultsScrollRect == null || resultsScrollRect.content == null || resultsRootRect == null)
            return;

        RectTransform viewport = resultsScrollRect.viewport != null
            ? resultsScrollRect.viewport : resultsScrollRect.transform as RectTransform;
        if (viewport == null || resultsScrollRect.content.parent == null)
            return;

        Vector3 viewportTop = resultsRootRect.InverseTransformPoint(
            viewport.TransformPoint(new Vector3(0f, viewport.rect.yMax, 0f)));
        if (state.Top + previousHeight > -viewportTop.y)
            return;

        // A row wholly above the viewport changed: keep the visible content at its screen position.
        Vector3 worldOffset = resultsRootRect.TransformVector(Vector3.up * (state.Height - previousHeight));
        Vector3 contentOffset = resultsScrollRect.content.parent.InverseTransformVector(worldOffset);
        pendingResultScrollOffset += new Vector2(contentOffset.x, contentOffset.y);
    }

    private void ApplyResultPositions()
    {
        resultsRootRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, resultLayout.TotalHeight);
        foreach (var pair in visibleResults)
            if (pair.Value != null && pair.Key < resultLayout.Count)
                PositionResult(pair.Value, resultLayout[pair.Key]);
    }

    private float GetResultCardWidth()
    {
        float padding = resultsLayoutGroup != null ? resultsLayoutGroup.padding.horizontal : 0f;
        return Mathf.Max(1f, resultsRootRect.rect.width - padding);
    }

    private void PositionResult(SearchResultItem item, SearchResultState state)
    {
        float left = resultsLayoutGroup != null ? resultsLayoutGroup.padding.left : 0f;
        float right = resultsLayoutGroup != null ? resultsLayoutGroup.padding.right : 0f;
        float alignment = resultsLayoutGroup != null ? ((int)resultsLayoutGroup.childAlignment % 3) * 0.5f : 0.5f;
        float availableWidth = resultsRootRect.rect.width - left - right;
        RectTransform rect = (RectTransform)item.transform;
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.up;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, state.Height);
        rect.anchoredPosition = new Vector2(
            left + (availableWidth - rect.rect.width) * alignment + rect.rect.width * rect.pivot.x,
            -state.Top - state.Height * (1f - rect.pivot.y));
    }

    private void GetResultViewportRange(out float top, out float bottom)
    {
        RectTransform viewport = resultsScrollRect != null
            ? resultsScrollRect.viewport != null ? resultsScrollRect.viewport : resultsScrollRect.transform as RectTransform
            : null;
        if (viewport == null)
        {
            top = 0f;
            bottom = 600f;
            return;
        }
        viewport.GetWorldCorners(viewportCorners);
        top = float.PositiveInfinity;
        bottom = float.NegativeInfinity;
        for (int i = 0; i < viewportCorners.Length; i++)
        {
            float offset = -resultsRootRect.InverseTransformPoint(viewportCorners[i]).y;
            top = Mathf.Min(top, offset);
            bottom = Mathf.Max(bottom, offset);
        }
    }

    private void ApplyPendingResultScrollOffset()
    {
        if (resultsScrollRect != null && resultsScrollRect.content != null)
            resultsScrollRect.content.anchoredPosition += pendingResultScrollOffset;
        pendingResultScrollOffset = Vector2.zero;
    }

    private bool RestoreResultScrollAnchor(SearchResultState anchor, float offset)
    {
        if (anchor == null || resultsScrollRect == null || resultsScrollRect.content == null)
            return false;
        for (int i = 0; i < resultLayout.Count; i++)
        {
            SearchResultState state = resultLayout[i];
            bool samePost = anchor.Hit.CommunityPost != null && anchor.Hit.CommunityPost == state.Hit.CommunityPost;
            bool sameArticle = anchor.Hit.Entry != null && anchor.Hit.Entry == state.Hit.Entry;
            if (!samePost && !sameArticle)
                continue;
            GetResultViewportRange(out float top, out _);
            Vector3 delta = resultsRootRect.TransformVector(Vector3.up * (state.Top + offset - top));
            Vector3 localDelta = resultsScrollRect.content.parent.InverseTransformVector(delta);
            resultsScrollRect.content.anchoredPosition += new Vector2(localDelta.x, localDelta.y);
            resultsRefreshPending = true;
            return true;
        }
        return false;
    }

    private void RefreshResultsLayout()
    {
        if (resultsRootRect == null && resultsRoot != null)
            resultsRootRect = resultsRoot as RectTransform;

        if (resultsRootRect == null)
            return;

        if (usesResultLayout)
        {
            resultsRefreshPending = true;
            if (refreshingResults)
                return;
            ApplyResultPositions();
            NotifyContentHeightChanged();
            ApplyPendingResultScrollOffset();
            return;
        }

        // Empty-result and home views still use their authored automatic layout.
        LayoutRebuilder.ForceRebuildLayoutImmediate(resultsRootRect);
        Canvas.ForceUpdateCanvases();
        NotifyContentHeightChanged();
        QueueNextFrameHeightRefresh();
    }

    private void NotifyContentHeightChanged()
    {
        float documentHeight = MeasureDocumentHeight();
        if (Mathf.Approximately(CurrentDocumentHeight, documentHeight))
            return;

        CurrentDocumentHeight = documentHeight;
        ContentHeightChanged?.Invoke(CurrentDocumentHeight);
    }

    private void QueueNextFrameHeightRefresh()
    {
        if (!isActiveAndEnabled || heightRefreshQueued)
            return;

        StartCoroutine(RefreshHeightNextFrame());
    }

    private IEnumerator RefreshHeightNextFrame()
    {
        heightRefreshQueued = true;
        yield return null;
        heightRefreshQueued = false;

        Canvas.ForceUpdateCanvases();
        RestoreDeletionHistoryListPosition();
        NotifyContentHeightChanged();
    }

    private void CaptureDefaultDocumentHeight()
    {
        RectTransform rectTransform = transform as RectTransform;
        defaultDocumentHeight = rectTransform != null ? Mathf.Max(0f, rectTransform.rect.height, rectTransform.sizeDelta.y) : 0f;
        CurrentDocumentHeight = defaultDocumentHeight;
    }

    private float MeasureDocumentHeight()
    {
        float height = defaultDocumentHeight;
        RectTransform root = transform as RectTransform;
        if (root == null)
            return height;

        height = Mathf.Max(height, GetActiveElementBottom(root, loginView != null ? loginView.transform as RectTransform : null));
        height = Mathf.Max(height, GetActiveElementBottom(root, searchModule != null ? searchModule.transform as RectTransform : null));
        height = Mathf.Max(height, GetActiveElementBottom(root, bookmarkListRect));
        height = Mathf.Max(height, GetActiveElementBottom(root, secondBookmarkListRect));
        height = Mathf.Max(height, GetActiveElementBottom(root, resultsRootRect));
        height = Mathf.Max(height, GetActiveElementBottom(root, deletionHistoryListRect));
        height = Mathf.Max(height, GetActiveElementBottom(root, detailViewRect));
        return height;
    }

    private static float GetActiveElementBottom(RectTransform root, RectTransform target)
    {
        if (root == null || target == null || !target.gameObject.activeInHierarchy)
            return 0f;

        Vector3[] rootCorners = new Vector3[4];
        Vector3[] targetCorners = new Vector3[4];
        root.GetWorldCorners(rootCorners);
        target.GetWorldCorners(targetCorners);

        float scaleY = Mathf.Abs(root.lossyScale.y);
        if (scaleY <= 0f)
            scaleY = 1f;

        return Mathf.Max(0f, (rootCorners[1].y - targetCorners[0].y) / scaleY);
    }

    private TMP_InputField FindLoginInput(params string[] childNames)
    {
        if (loginView == null)
            return null;

        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(loginView.transform, childNames[i]);
            TMP_InputField input = child != null ? child.GetComponent<TMP_InputField>() : null;
            if (input != null)
                return input;
        }

        return null;
    }

    private TMP_Text FindText(string childName)
    {
        Transform child = FindChild(transform, childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private TMP_Text FindResultHeaderText()
    {
        Transform root = searchModule != null ? searchModule.transform : transform;
        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].text == "검색 결과")
                return texts[i];
        }

        return null;
    }

    private T FindComponentInChild<T>(string childName) where T : Component
    {
        Transform child = FindChild(transform, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static float GetPreferredRectHeight(GameObject target)
    {
        if (target == null)
            return 0f;

        RefreshArticleHeight(target);

        LayoutElement layoutElement = target.GetComponent<LayoutElement>();
        if (layoutElement != null && layoutElement.preferredHeight > 0f)
            return layoutElement.preferredHeight;

        RectTransform rectTransform = target.GetComponent<RectTransform>();
        return rectTransform != null ? rectTransform.rect.height : 0f;
    }

    private static void RefreshArticleHeight(GameObject target)
    {
        if (target == null)
            return;

        WebArticlePage page = target.GetComponent<WebArticlePage>();
        if (page != null)
            page.RefreshLayoutHeight();
    }

    private static void SetIgnoreLayout(GameObject target, bool ignoreLayout)
    {
        if (target == null)
            return;

        LayoutElement layoutElement = target.GetComponent<LayoutElement>();
        if (layoutElement != null)
            layoutElement.ignoreLayout = ignoreLayout;
    }

    private static void SetRectHeight(RectTransform rectTransform, float height)
    {
        if (rectTransform != null && height > 0f)
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private static bool IsShiftPressed()
    {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }

    private static void FocusInputAtEnd(TMP_InputField input)
    {
        if (input == null)
            return;

        input.ActivateInputField();
        int textLength = input.text != null ? input.text.Length : 0;
        input.caretPosition = textLength;
        input.selectionAnchorPosition = textLength;
        input.selectionFocusPosition = textLength;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }

    private static Transform FindDirectChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
                return child;
        }

        return null;
    }

    private sealed class BookmarkRecord
    {
        public BookmarkRecord(WebSearchHit hit, GameObject itemObject)
        {
            Hit = hit;
            ItemObject = itemObject;
        }

        public WebSearchHit Hit { get; }
        public GameObject ItemObject { get; }
    }
}

internal static class NineOctoCommunityText
{
    public const string TableName = "NineoctoCommunity";

    public static string Get(string key, string fallback, params object[] arguments)
    {
        string localized = string.Empty;

        try
        {
            if (LocalizationSettings.HasSettings && LocalizationSettings.StringDatabase != null)
            {
                localized = arguments != null && arguments.Length > 0
                    ? LocalizationSettings.StringDatabase.GetLocalizedString(TableName, key, arguments)
                    : LocalizationSettings.StringDatabase.GetLocalizedString(TableName, key);
            }
        }
        catch (Exception)
        {
            localized = string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(localized))
            return localized;

        if (arguments == null || arguments.Length == 0)
            return fallback ?? string.Empty;

        try
        {
            return string.Format(fallback ?? string.Empty, arguments);
        }
        catch (FormatException)
        {
            return fallback ?? string.Empty;
        }
    }
}
