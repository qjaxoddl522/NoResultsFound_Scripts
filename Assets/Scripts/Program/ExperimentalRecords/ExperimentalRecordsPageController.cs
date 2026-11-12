using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ExperimentalRecordsPageController : MonoBehaviour, IProgramBrowserHistoryPage
{
    private const int ResultsPerPage = 12;
    private const float MinimumPageHeight = 860f;
    private const float PagePadding = 40f;
    private const float ResultListTopPadding = 12f;
    private const float ResultItemSpacing = 0f;
    private const float TableHeaderHeight = 34f;
    private const float TableRowHeight = 31f;
    private const float EmptyResultsHeight = 260f;

    [SerializeField] private ExperimentalRecordDatabaseSO database = null;
    [SerializeField] private ExperimentalRecordSearchResultItemView resultItemPrefab = null;
    [FormerlySerializedAs("detailTemplatePrefab")]
    [SerializeField] private GameObject form1TemplatePrefab = null;
    [SerializeField] private GameObject form2TemplatePrefab = null;
    [SerializeField] private RectTransform contentWrapper = null;
    [SerializeField] private RectTransform bottomSection = null;
    [SerializeField] private RectTransform layoutRoot = null;
    [SerializeField] private TMP_InputField searchInput = null;
    [SerializeField] private Button searchButton = null;
    [SerializeField] private OSDropdown ageDropdown = null;
    [SerializeField] private Toggle genderAllToggle = null;
    [SerializeField] private Toggle genderMaleToggle = null;
    [SerializeField] private Toggle genderFemaleToggle = null;
    [SerializeField] private GameObject searchToolbar = null;
    [SerializeField] private TMP_Text statusText = null;
    [SerializeField] private RectTransform resultsRoot = null;
    [SerializeField] private GameObject noResultTextObject = null;
    [SerializeField] private GameObject resultsSection = null;
    [SerializeField] private GameObject detailSection = null;
    [SerializeField] private RectTransform tableHeaderRoot = null;
    [SerializeField] private RectTransform paginationRoot = null;
    [SerializeField] private Button paginationButtonTemplate = null;
    [Header("Pagination Layout")]
    [SerializeField] private bool useTemplateButtonSize = true;
    [SerializeField] private float paginationTopPadding = 14f;
    [SerializeField] private float paginationHeight = 34f;
    [SerializeField] private float paginationButtonHeight = 28f;
    [SerializeField] private float paginationButtonWidth = 34f;
    [SerializeField] private float paginationNavButtonWidth = 70f;
    [SerializeField] private float paginationButtonSpacing = 8f;
    [SerializeField] private RectTransform detailContentRoot = null;
    [SerializeField] private Button backToResultsButton = null;
    [SerializeField] private Button pageTitleButton = null;
    [SerializeField] private float resultRevealDelay = 0.04f;

    public event Action BrowserHistoryStateChanged;
    public event Action<RectTransform> BrowserRevealRequested;
    public event Action BrowserScrollToTopRequested;
    public event Action<float> ContentHeightChanged;
    public float CurrentDocumentHeight { get; private set; }

    private readonly List<GameObject> spawnedResults = new List<GameObject>();
    private readonly List<GameObject> spawnedPaginationButtons = new List<GameObject>();
    private readonly List<ExperimentalRecordSearchHit> currentHits = new List<ExperimentalRecordSearchHit>();
    private ExperimentalRecordAgeBandFilter currentAgeFilter = ExperimentalRecordAgeBandFilter.All;
    private ExperimentalRecordGenderFilter currentGenderFilter = ExperimentalRecordGenderFilter.All;
    private string currentQuery = string.Empty;
    private ExperimentalRecordSO currentDetailRecord;
    private int currentPageIndex;
    private bool suppressUiEvents;
    private Coroutine resultRevealRoutine;

    [Serializable]
    private sealed class BrowserState
    {
        public string Query;
        public ExperimentalRecordAgeBandFilter AgeFilter;
        public ExperimentalRecordGenderFilter GenderFilter;
        public string DetailRecordId;
        public int PageIndex;
    }

    public string BrowserHistoryStateKey => "browser.experimental-records";

    private void Awake()
    {
        CacheReferences();
        EnsureAgeDropdownOptions();
        BindControls();
        ApplyFiltersToControls();
        ShowResults(false);
    }

    private void OnDestroy()
    {
        StopResultReveal();
        UnbindControls();
    }

    public object CaptureBrowserHistoryState()
    {
        return new BrowserState
        {
            Query = currentQuery,
            AgeFilter = currentAgeFilter,
            GenderFilter = currentGenderFilter,
            DetailRecordId = currentDetailRecord != null ? currentDetailRecord.StableId : string.Empty,
            PageIndex = currentPageIndex
        };
    }

    public bool RestoreBrowserHistoryState(object state)
    {
        if (!(state is BrowserState browserState))
            return false;

        currentQuery = browserState.Query ?? string.Empty;
        currentAgeFilter = browserState.AgeFilter;
        currentGenderFilter = browserState.GenderFilter;
        currentPageIndex = Mathf.Max(0, browserState.PageIndex);
        ApplyFiltersToControls();
        SetSearchInput(currentQuery);

        if (!string.IsNullOrWhiteSpace(browserState.DetailRecordId)
            && TryFindRecord(browserState.DetailRecordId, out ExperimentalRecordSO detailRecord))
        {
            ShowDetail(detailRecord, false);
            return true;
        }

        ShowResults(false);
        return true;
    }

    public string CaptureBrowserHistoryStateJson()
    {
        return JsonUtility.ToJson(CaptureBrowserHistoryState());
    }

    public bool RestoreBrowserHistoryStateJson(string json)
    {
        return RestoreBrowserHistoryState(JsonUtility.FromJson<BrowserState>(json));
    }

    private void SearchFromControls()
    {
        if (suppressUiEvents)
            return;

        currentQuery = searchInput != null ? searchInput.text.Trim() : string.Empty;
        currentAgeFilter = ReadAgeFilter();
        currentGenderFilter = ReadGenderFilter();
        currentPageIndex = 0;
        ShowResults(true);
    }

    private void ShowResults(bool notifyHistory)
    {
        currentDetailRecord = null;
        SetActive(searchToolbar, true);
        SetActive(resultsSection, true);
        SetActive(detailSection, false);
        RebuildResults();
        RefreshPageHeight();

        if (notifyHistory)
            BrowserHistoryStateChanged?.Invoke();
    }

    private void ShowDetail(ExperimentalRecordSO record, bool notifyHistory)
    {
        if (record == null)
            return;

        currentDetailRecord = record;
        StopResultReveal();
        SetActive(searchToolbar, true);
        SetStatusVisible(false);
        SetActive(resultsSection, false);
        SetActive(detailSection, true);
        ClearChildren(detailContentRoot);
        SetRectHeight(detailContentRoot, 0f);

        GameObject detailTemplate = ResolveDetailTemplate(record);
        if (detailTemplate != null)
        {
            GameObject detailObject = Instantiate(detailTemplate, detailContentRoot, false);
            detailObject.SetActive(true);
            BindDetailRecordData(detailObject, record);
            ConfigureDetailInstance(detailObject);
            RefreshDetailContentHeight(detailObject);
        }
        else
        {
            RefreshDetailSectionHeight();
        }

        RefreshPageHeight();
        BrowserRevealRequested?.Invoke(detailSection.transform as RectTransform);

        if (notifyHistory)
            BrowserHistoryStateChanged?.Invoke();
    }

    private GameObject ResolveDetailTemplate(ExperimentalRecordSO record)
    {
        if (record != null && record.RecordFormat == ExperimentalRecordFormat.Form2 && form2TemplatePrefab != null)
            return form2TemplatePrefab;

        return form1TemplatePrefab;
    }

    private void RebuildResults()
    {
        ClearSpawnedResults();
        ClearSpawnedPaginationButtons();
        currentHits.Clear();
        EnsureResultsTableChrome();

        if (string.IsNullOrWhiteSpace(currentQuery))
        {
            if (statusText != null)
                statusText.text = string.Empty;

            SetStatusVisible(false);
            SetActive(noResultTextObject, false);
            SetActive(tableHeaderRoot != null ? tableHeaderRoot.gameObject : null, false);
            SetActive(paginationRoot != null ? paginationRoot.gameObject : null, false);
            LayoutSpawnedResults(false);
            return;
        }

        List<ExperimentalRecordSearchHit> hits = ExperimentalRecordSearchService.Search(
            database,
            currentQuery,
            currentAgeFilter,
            currentGenderFilter);
        currentHits.AddRange(hits);
        currentPageIndex = ClampPageIndex(currentPageIndex);

        if (statusText != null)
            statusText.text = BuildStatusText(hits.Count);

        SetStatusVisible(true);
        SetActive(noResultTextObject, hits.Count <= 0);

        SpawnCurrentPageResults();
        RebuildPaginationControls();

        LayoutSpawnedResults(hits.Count <= 0);
        RevealSpawnedResults();
    }

    private void SpawnResult(ExperimentalRecordSearchHit hit)
    {
        ExperimentalRecordSO record = hit.Record;
        if (record == null || resultItemPrefab == null || resultsRoot == null)
            return;

        ExperimentalRecordSearchResultItemView item = Instantiate(resultItemPrefab, resultsRoot, false);
        item.gameObject.SetActive(true);
        item.Bind(
            record,
            record.DisplayTitle,
            BuildResearcherText(record),
            BuildSubjectTableText(record),
            BuildRegisteredAtText(record),
            BuildViewCountText(record),
            HandleResultSelected);
        spawnedResults.Add(item.gameObject);
    }

    private void LayoutSpawnedResults(bool showNoResult)
    {
        if (resultsRoot == null)
            return;

        EnsureResultsTableChrome();

        float y = ResultListTopPadding;
        bool hasQuery = !string.IsNullOrWhiteSpace(currentQuery);
        bool hasRows = spawnedResults.Count > 0;

        SetActive(tableHeaderRoot != null ? tableHeaderRoot.gameObject : null, hasRows);

        if (hasRows)
        {
            SetTopStretchedRect(tableHeaderRoot, 24f, y, 24f, TableHeaderHeight);
            y += TableHeaderHeight;
        }

        if (showNoResult)
        {
            RectTransform noResultRect = noResultTextObject != null
                ? noResultTextObject.transform as RectTransform
                : null;
            SetTopStretchedRect(noResultRect, 24f, y + 42f, 24f, 40f);
            y += EmptyResultsHeight;
        }
        else
        {
            for (int i = 0; i < spawnedResults.Count; i++)
            {
                RectTransform itemRect = spawnedResults[i] != null
                    ? spawnedResults[i].transform as RectTransform
                    : null;
                if (itemRect == null)
                    continue;

                SetRectHeight(itemRect, TableRowHeight);
                SetTopStretchedRect(itemRect, 24f, y, 24f, TableRowHeight);
                y += TableRowHeight + ResultItemSpacing;
            }
        }

        bool showPagination = hasQuery && paginationRoot != null && spawnedPaginationButtons.Count > 0;
        SetActive(paginationRoot != null ? paginationRoot.gameObject : null, showPagination);
        if (showPagination)
        {
            float paginationWidth = CalculatePaginationWidth();
            float height = GetPaginationHeight();
            SetTopCenteredRect(paginationRoot, y + paginationTopPadding, paginationWidth, height);
            y += paginationTopPadding + height;
        }

        SetRectHeight(resultsRoot, Mathf.Max(EmptyResultsHeight, y + ResultListTopPadding));
    }

    private void SpawnCurrentPageResults()
    {
        if (currentHits.Count <= 0)
            return;

        int startIndex = currentPageIndex * ResultsPerPage;
        int endIndex = Mathf.Min(startIndex + ResultsPerPage, currentHits.Count);
        for (int i = startIndex; i < endIndex; i++)
            SpawnResult(currentHits[i]);
    }

    private void RebuildPaginationControls()
    {
        EnsureResultsTableChrome();
        ClearSpawnedPaginationButtons();

        if (paginationRoot == null || paginationButtonTemplate == null)
            return;

        paginationButtonTemplate.gameObject.SetActive(false);

        if (string.IsNullOrWhiteSpace(currentQuery))
            return;

        int pageCount = GetPageCount();
        if (pageCount > 1)
            CreatePaginationButton("PreviousPageButton", "\u00AB \uC774\uC804", currentPageIndex - 1, currentPageIndex > 0, false, GetPaginationNavButtonWidth());

        for (int i = 0; i < pageCount; i++)
            CreatePaginationButton($"Page{i + 1}Button", (i + 1).ToString(), i, i != currentPageIndex, i == currentPageIndex, GetPaginationPageButtonWidth());

        if (pageCount > 1)
            CreatePaginationButton("NextPageButton", "\uB2E4\uC74C \u00BB", currentPageIndex + 1, currentPageIndex < pageCount - 1, false, GetPaginationNavButtonWidth());

        LayoutPaginationButtons();
    }

    private void CreatePaginationButton(
        string objectName,
        string label,
        int targetPageIndex,
        bool interactable,
        bool selected,
        float width)
    {
        if (paginationRoot == null || paginationButtonTemplate == null)
            return;

        Button button = Instantiate(paginationButtonTemplate, paginationRoot, false);
        button.name = objectName;
        button.gameObject.SetActive(true);
        button.onClick.RemoveAllListeners();

        ExperimentalRecordPaginationButtonView buttonView = button.GetComponent<ExperimentalRecordPaginationButtonView>();
        if (buttonView != null)
        {
            buttonView.Bind(label, selected, interactable);
            button = buttonView.Button;
        }
        else
        {
            button.interactable = interactable && !selected;
            TMP_Text labelText = FindChildComponent<TMP_Text>(button.transform, "Label");
            if (labelText == null)
                labelText = button.GetComponentInChildren<TMP_Text>(true);
            if (labelText != null)
                labelText.text = label;
        }

        if (interactable)
            button.onClick.AddListener(() => HandlePaginationButtonClicked(targetPageIndex));

        RectTransform rectTransform = button.transform as RectTransform;
        if (rectTransform != null)
            rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, width), GetPaginationButtonHeight());

        spawnedPaginationButtons.Add(button.gameObject);
    }

    private void HandlePaginationButtonClicked(int targetPageIndex)
    {
        int pageIndex = ClampPageIndex(targetPageIndex);
        if (pageIndex == currentPageIndex)
            return;

        ClearSpawnedResults();
        currentPageIndex = pageIndex;
        SpawnCurrentPageResults();
        RebuildPaginationControls();
        LayoutSpawnedResults(currentHits.Count <= 0);
        RevealSpawnedResults();
        RefreshPageHeight();
        BrowserHistoryStateChanged?.Invoke();
    }

    private void LayoutPaginationButtons()
    {
        if (paginationRoot == null)
            return;

        float totalWidth = CalculatePaginationWidth();
        float x = -totalWidth * 0.5f;
        for (int i = 0; i < spawnedPaginationButtons.Count; i++)
        {
            RectTransform child = spawnedPaginationButtons[i] != null
                ? spawnedPaginationButtons[i].transform as RectTransform
                : null;
            if (child == null || !child.gameObject.activeSelf)
                continue;

            float width = child.name.Contains("Previous") || child.name.Contains("Next")
                ? GetPaginationNavButtonWidth()
                : GetPaginationPageButtonWidth();
            child.anchorMin = new Vector2(0.5f, 0.5f);
            child.anchorMax = new Vector2(0.5f, 0.5f);
            child.pivot = new Vector2(0f, 0.5f);
            child.anchoredPosition = new Vector2(x, 0f);
            child.sizeDelta = new Vector2(Mathf.Max(0f, width), GetPaginationButtonHeight());
            x += width + paginationButtonSpacing;
        }
    }

    private float CalculatePaginationWidth()
    {
        if (string.IsNullOrWhiteSpace(currentQuery))
            return 0f;

        int pageCount = GetPageCount();
        int buttonCount = pageCount + (pageCount > 1 ? 2 : 0);
        float pageWidth = GetPaginationPageButtonWidth();
        float navWidth = GetPaginationNavButtonWidth();
        float pageButtonWidth = pageCount * pageWidth;
        float navButtonWidth = pageCount > 1 ? navWidth * 2f : 0f;
        float spacing = Mathf.Max(0, buttonCount - 1) * paginationButtonSpacing;
        return Mathf.Max(pageWidth, pageButtonWidth + navButtonWidth + spacing);
    }

    private float GetPaginationPageButtonWidth()
    {
        if (useTemplateButtonSize && paginationButtonTemplate != null)
        {
            RectTransform templateRect = paginationButtonTemplate.transform as RectTransform;
            if (templateRect != null)
                return Mathf.Max(0f, templateRect.rect.width, templateRect.sizeDelta.x);
        }

        return Mathf.Max(0f, paginationButtonWidth);
    }

    private float GetPaginationNavButtonWidth()
    {
        return Mathf.Max(GetPaginationPageButtonWidth(), paginationNavButtonWidth);
    }

    private float GetPaginationButtonHeight()
    {
        if (useTemplateButtonSize && paginationButtonTemplate != null)
        {
            RectTransform templateRect = paginationButtonTemplate.transform as RectTransform;
            if (templateRect != null)
                return Mathf.Max(0f, templateRect.rect.height, templateRect.sizeDelta.y);
        }

        return Mathf.Max(0f, paginationButtonHeight);
    }

    private float GetPaginationHeight()
    {
        return Mathf.Max(0f, paginationHeight, GetPaginationButtonHeight());
    }

    private int GetPageCount()
    {
        return Mathf.Max(1, Mathf.CeilToInt(currentHits.Count / (float)ResultsPerPage));
    }

    private int ClampPageIndex(int pageIndex)
    {
        return Mathf.Clamp(pageIndex, 0, GetPageCount() - 1);
    }

    private string BuildStatusText(int hitCount)
    {
        if (database == null)
            return "데이터베이스가 연결되지 않았습니다.";

        string filterLabel = $"{GetAgeFilterLabel(currentAgeFilter)} / {GetGenderFilterLabel(currentGenderFilter)}";
        if (string.IsNullOrWhiteSpace(currentQuery))
            return $"검색 결과 {hitCount}건  |  {filterLabel}";

        return $"검색 결과 {hitCount}건  |  \"{currentQuery}\"  |  {filterLabel}";
    }

    private string BuildResearcherText(ExperimentalRecordSO record)
    {
        string value = record != null ? record.ResearcherName : string.Empty;
        return !string.IsNullOrWhiteSpace(value) ? value : "\uBBF8\uC0C1";
    }

    private string BuildSubjectTableText(ExperimentalRecordSO record)
    {
        ExperimentalSubjectSO subject = record != null ? record.Subject : null;
        string subjectText = subject != null && !string.IsNullOrEmpty(subject.DisplayName)
            ? subject.DisplayName
            : "\uB300\uC0C1 \uBBF8\uC0C1";
        string ageText = subject != null && subject.Age > 0 ? $"{subject.Age}\uC138" : "\uB098\uC774 \uBBF8\uC0C1";
        string genderText = subject != null ? ExperimentalSubjectSO.GetGenderLabel(subject.Gender) : "\uBBF8\uC0C1";
        return $"{subjectText} ({ageText}/{genderText})";
    }

    private string BuildRegisteredAtText(ExperimentalRecordSO record)
    {
        string value = record != null ? record.RegisteredAtText : string.Empty;
        return !string.IsNullOrWhiteSpace(value) ? value : "-";
    }

    private string BuildViewCountText(ExperimentalRecordSO record)
    {
        return record != null ? record.ViewCount.ToString() : "0";
    }

    private void EnsureResultsTableChrome()
    {
        if (resultsRoot == null)
            return;

        if (tableHeaderRoot == null)
            tableHeaderRoot = FindChildRect(resultsRoot, "TableHeader");

        if (paginationRoot == null)
            paginationRoot = FindChildRect(resultsRoot, "PaginationRoot");

        if (paginationButtonTemplate == null && paginationRoot != null)
        {
            paginationButtonTemplate = FindChildComponent<Button>(paginationRoot, "PaginationButtonTemplate");
            if (paginationButtonTemplate != null)
                paginationButtonTemplate.gameObject.SetActive(false);
        }
    }

    private void CacheReferences()
    {
        if (contentWrapper == null)
            contentWrapper = FindChildRect(transform, "ContentWrapper");

        if (contentWrapper == null)
            contentWrapper = transform as RectTransform;

        if (bottomSection == null)
            bottomSection = FindChildRect(transform, "Bottom");

        if (layoutRoot == null)
            layoutRoot = FindChildRect(contentWrapper, "ExperimentalRecordsLayout");

        Transform searchRoot = layoutRoot != null ? layoutRoot : contentWrapper;

        if (searchInput == null)
            searchInput = FindChildComponent<TMP_InputField>(searchRoot, "SearchInput");

        TMPInputFieldImeSupport.Ensure(searchInput);

        if (searchButton == null)
            searchButton = FindChildComponent<Button>(searchRoot, "SearchButton");

        if (ageDropdown == null)
            ageDropdown = FindChildComponent<OSDropdown>(searchRoot, "AgeDropdown");

        if (genderAllToggle == null)
            genderAllToggle = FindChildComponent<Toggle>(searchRoot, "GenderAllToggle");

        if (genderMaleToggle == null)
            genderMaleToggle = FindChildComponent<Toggle>(searchRoot, "GenderMaleToggle");

        if (genderFemaleToggle == null)
            genderFemaleToggle = FindChildComponent<Toggle>(searchRoot, "GenderFemaleToggle");

        if (searchToolbar == null)
            searchToolbar = FindChild(searchRoot, "SearchToolbar")?.gameObject;

        if (statusText == null)
            statusText = FindChildComponent<TMP_Text>(searchRoot, "ResultStatus");

        if (resultsRoot == null)
            resultsRoot = FindChildRect(searchRoot, "ResultsSection");

        if (noResultTextObject == null)
            noResultTextObject = FindChild(searchRoot, "NoResultText")?.gameObject;

        if (resultsSection == null)
            resultsSection = FindChild(searchRoot, "ResultsSection")?.gameObject;

        if (detailSection == null)
            detailSection = FindChild(searchRoot, "DetailSection")?.gameObject;

        if (tableHeaderRoot == null)
            tableHeaderRoot = FindChildRect(searchRoot, "TableHeader");

        if (paginationRoot == null)
            paginationRoot = FindChildRect(searchRoot, "PaginationRoot");

        if (paginationButtonTemplate == null && paginationRoot != null)
            paginationButtonTemplate = FindChildComponent<Button>(paginationRoot, "PaginationButtonTemplate");

        if (paginationButtonTemplate != null)
            paginationButtonTemplate.gameObject.SetActive(false);

        if (detailContentRoot == null)
            detailContentRoot = FindChildRect(searchRoot, "DetailContentRoot");

        if (backToResultsButton == null)
            backToResultsButton = FindChildComponent<Button>(searchRoot, "BackToResultsButton");

        if (pageTitleButton == null)
        {
            Transform pageTitle = FindChild(searchRoot, "PageTitle");
            if (pageTitle != null)
            {
                pageTitleButton = pageTitle.GetComponent<Button>();
                if (pageTitleButton == null)
                    pageTitleButton = pageTitle.gameObject.AddComponent<Button>();

                pageTitleButton.targetGraphic = pageTitle.GetComponent<Graphic>();
                pageTitleButton.transition = Selectable.Transition.None;
                Navigation navigation = pageTitleButton.navigation;
                navigation.mode = Navigation.Mode.None;
                pageTitleButton.navigation = navigation;
            }
        }
    }

    private void EnsureAgeDropdownOptions()
    {
        if (ageDropdown == null)
            return;

        List<string> options = new List<string>();
        foreach (ExperimentalRecordAgeBandFilter value in Enum.GetValues(typeof(ExperimentalRecordAgeBandFilter)))
            options.Add(GetAgeFilterLabel(value));

        ageDropdown.SetOptions(options);
    }

    private void BindControls()
    {
        UnbindControls();

        if (searchButton != null)
            searchButton.onClick.AddListener(SearchFromControls);

        if (searchInput != null)
            searchInput.onSubmit.AddListener(HandleSearchSubmitted);

        if (backToResultsButton != null)
            backToResultsButton.onClick.AddListener(HandleBackToResultsClicked);

        if (pageTitleButton != null)
            pageTitleButton.onClick.AddListener(HandlePageTitleClicked);
    }

    private void UnbindControls()
    {
        if (searchButton != null)
            searchButton.onClick.RemoveListener(SearchFromControls);

        if (searchInput != null)
            searchInput.onSubmit.RemoveListener(HandleSearchSubmitted);

        if (backToResultsButton != null)
            backToResultsButton.onClick.RemoveListener(HandleBackToResultsClicked);

        if (pageTitleButton != null)
            pageTitleButton.onClick.RemoveListener(HandlePageTitleClicked);
    }

    private void HandleSearchSubmitted(string _)
    {
        SearchFromControls();
    }

    private void HandleBackToResultsClicked()
    {
        ShowResults(true);
    }

    private void HandlePageTitleClicked()
    {
        currentQuery = string.Empty;
        currentAgeFilter = ExperimentalRecordAgeBandFilter.All;
        currentGenderFilter = ExperimentalRecordGenderFilter.All;
        currentPageIndex = 0;
        ApplyFiltersToControls();
        SetSearchInput(string.Empty);
        ShowResults(true);
        BrowserScrollToTopRequested?.Invoke();
    }

    private void HandleResultSelected(ExperimentalRecordSO record)
    {
        ShowDetail(record, true);
    }

    private ExperimentalRecordAgeBandFilter ReadAgeFilter()
    {
        if (ageDropdown == null)
            return ExperimentalRecordAgeBandFilter.All;

        int value = Mathf.Clamp(ageDropdown.Value, 0, Enum.GetValues(typeof(ExperimentalRecordAgeBandFilter)).Length - 1);
        return (ExperimentalRecordAgeBandFilter)value;
    }

    private ExperimentalRecordGenderFilter ReadGenderFilter()
    {
        if (genderMaleToggle != null && genderMaleToggle.isOn)
            return ExperimentalRecordGenderFilter.Male;

        if (genderFemaleToggle != null && genderFemaleToggle.isOn)
            return ExperimentalRecordGenderFilter.Female;

        return ExperimentalRecordGenderFilter.All;
    }

    private void ApplyFiltersToControls()
    {
        suppressUiEvents = true;

        if (ageDropdown != null)
            ageDropdown.SetValueWithoutNotify((int)currentAgeFilter);

        if (genderAllToggle != null)
            genderAllToggle.SetIsOnWithoutNotify(currentGenderFilter == ExperimentalRecordGenderFilter.All);

        if (genderMaleToggle != null)
            genderMaleToggle.SetIsOnWithoutNotify(currentGenderFilter == ExperimentalRecordGenderFilter.Male);

        if (genderFemaleToggle != null)
            genderFemaleToggle.SetIsOnWithoutNotify(currentGenderFilter == ExperimentalRecordGenderFilter.Female);

        suppressUiEvents = false;
    }

    private void SetSearchInput(string value)
    {
        if (searchInput != null)
            searchInput.SetTextWithoutNotify(value ?? string.Empty);
    }

    private bool TryFindRecord(string stableId, out ExperimentalRecordSO record)
    {
        record = null;
        if (database == null || string.IsNullOrWhiteSpace(stableId))
            return false;

        ExperimentalRecordSO[] records = database.Records;
        for (int i = 0; i < records.Length; i++)
        {
            ExperimentalRecordSO candidate = records[i];
            if (candidate != null && string.Equals(candidate.StableId, stableId, StringComparison.Ordinal))
            {
                record = candidate;
                return true;
            }
        }

        return false;
    }

    private void ConfigureDetailInstance(GameObject detailObject)
    {
        if (detailObject == null)
            return;

        RectTransform rectTransform = detailObject.transform as RectTransform;
        if (rectTransform != null)
        {
            rectTransform.anchorMin = new Vector2(0.5f, 1f);
            rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rectTransform.pivot = new Vector2(0.5f, 1f);
            rectTransform.anchoredPosition = Vector2.zero;
        }

        WebArticlePage articlePage = detailObject.GetComponent<WebArticlePage>();
        if (articlePage != null)
            articlePage.RefreshLayoutHeight();
    }

    private void BindDetailRecordData(GameObject detailObject, ExperimentalRecordSO record)
    {
        if (detailObject == null || record == null)
            return;

        ExperimentalRecordDetailView[] views = detailObject.GetComponentsInChildren<ExperimentalRecordDetailView>(true);
        if (views.Length > 0)
        {
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                    views[i].Bind(record);
            }

            return;
        }

        TMP_Text titleText = FindChildComponent<TMP_Text>(detailObject.transform, "TitleText");
        if (titleText != null)
            titleText.text = record.DisplayTitle;
    }

    private void RefreshDetailContentHeight(GameObject detailObject)
    {
        float detailHeight = GetMountedDetailHeight(detailObject);
        SetRectHeight(detailContentRoot, detailHeight);
        RefreshDetailSectionHeight();
    }

    private void RefreshDetailSectionHeight()
    {
        RectTransform sectionRect = detailSection != null ? detailSection.transform as RectTransform : null;
        if (sectionRect == null)
            return;

        float height = CalculateDirectChildrenHeight(sectionRect);
        SetRectHeight(sectionRect, height);
        LayoutRebuilder.ForceRebuildLayoutImmediate(sectionRect);
    }

    private static float GetMountedDetailHeight(GameObject detailObject)
    {
        if (detailObject == null)
            return 0f;

        WebArticlePage articlePage = detailObject.GetComponent<WebArticlePage>();
        if (articlePage != null)
            articlePage.RefreshLayoutHeight();

        RectTransform rectTransform = detailObject.transform as RectTransform;
        if (rectTransform != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);

        Canvas.ForceUpdateCanvases();

        float height = GetRectHeight(rectTransform);
        LayoutElement layoutElement = detailObject.GetComponent<LayoutElement>();
        if (layoutElement != null && layoutElement.preferredHeight > 0f)
            height = Mathf.Max(height, layoutElement.preferredHeight);

        return height;
    }

    private static float CalculateDirectChildrenHeight(RectTransform parent)
    {
        if (parent == null)
            return 0f;

        float parentTop = parent.rect.yMax;
        float height = 0f;
        for (int i = 0; i < parent.childCount; i++)
        {
            RectTransform child = parent.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf)
                continue;

            LayoutElement layoutElement = child.GetComponent<LayoutElement>();
            if (layoutElement != null && layoutElement.ignoreLayout)
                continue;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, child);
            height = Mathf.Max(height, parentTop - bounds.min.y);
        }

        return height;
    }

    private static void SetTopStretchedRect(RectTransform rectTransform, float left, float top, float right, float height)
    {
        if (rectTransform == null)
            return;

        rectTransform.anchorMin = new Vector2(0f, 1f);
        rectTransform.anchorMax = new Vector2(1f, 1f);
        rectTransform.pivot = new Vector2(0.5f, 1f);
        rectTransform.offsetMin = new Vector2(left, -top - height);
        rectTransform.offsetMax = new Vector2(-right, -top);
    }

    private static void SetTopCenteredRect(RectTransform rectTransform, float top, float width, float height)
    {
        if (rectTransform == null)
            return;

        rectTransform.anchorMin = new Vector2(0.5f, 1f);
        rectTransform.anchorMax = new Vector2(0.5f, 1f);
        rectTransform.pivot = new Vector2(0.5f, 1f);
        rectTransform.anchoredPosition = new Vector2(0f, -top);
        rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
    }

    private void ClearSpawnedResults()
    {
        StopResultReveal();

        for (int i = 0; i < spawnedResults.Count; i++)
        {
            if (spawnedResults[i] != null)
            {
                spawnedResults[i].SetActive(false);
                Destroy(spawnedResults[i]);
            }
        }

        spawnedResults.Clear();
    }

    private void ClearSpawnedPaginationButtons()
    {
        for (int i = 0; i < spawnedPaginationButtons.Count; i++)
        {
            if (spawnedPaginationButtons[i] != null)
            {
                spawnedPaginationButtons[i].SetActive(false);
                Destroy(spawnedPaginationButtons[i]);
            }
        }

        spawnedPaginationButtons.Clear();
    }

    private void SetStatusVisible(bool visible)
    {
        if (statusText != null)
            SetActive(statusText.gameObject, visible);
    }

    private void RevealSpawnedResults()
    {
        StopResultReveal();

        if (spawnedResults.Count <= 0)
            return;

        for (int i = 0; i < spawnedResults.Count; i++)
        {
            ExperimentalRecordSearchResultItemView item = spawnedResults[i] != null
                ? spawnedResults[i].GetComponent<ExperimentalRecordSearchResultItemView>()
                : null;
            if (item != null)
                item.SetRevealVisible(false);
        }

        if (isActiveAndEnabled)
            resultRevealRoutine = StartCoroutine(RevealSpawnedResultsRoutine());
        else
            ShowAllSpawnedResults();
    }

    private IEnumerator RevealSpawnedResultsRoutine()
    {
        for (int i = 0; i < spawnedResults.Count; i++)
        {
            ExperimentalRecordSearchResultItemView item = spawnedResults[i] != null
                ? spawnedResults[i].GetComponent<ExperimentalRecordSearchResultItemView>()
                : null;

            if (item != null)
                item.SetRevealVisible(true);

            if (resultRevealDelay > 0f && i < spawnedResults.Count - 1)
                yield return new WaitForSeconds(resultRevealDelay);
        }

        resultRevealRoutine = null;
    }

    private void StopResultReveal()
    {
        if (resultRevealRoutine == null)
            return;

        StopCoroutine(resultRevealRoutine);
        resultRevealRoutine = null;
        ShowAllSpawnedResults();
    }

    private void ShowAllSpawnedResults()
    {
        for (int i = 0; i < spawnedResults.Count; i++)
        {
            ExperimentalRecordSearchResultItemView item = spawnedResults[i] != null
                ? spawnedResults[i].GetComponent<ExperimentalRecordSearchResultItemView>()
                : null;
            if (item != null)
                item.SetRevealVisible(true);
        }
    }

    private void RefreshPageHeight()
    {
        if (layoutRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);

        Canvas.ForceUpdateCanvases();

        // Bottom lives outside ContentWrapper so it can stay pinned to the page bottom.
        float bottomHeight = bottomSection != null && bottomSection.gameObject.activeSelf
            ? GetRectHeight(bottomSection)
            : 0f;
        float minBodyHeight = Mathf.Max(0f, MinimumPageHeight - bottomHeight);
        float bodyHeight = layoutRoot != null
            ? Mathf.Max(minBodyHeight, CalculateDirectChildrenHeight(layoutRoot) + PagePadding)
            : minBodyHeight;
        float height = Mathf.Max(MinimumPageHeight, bodyHeight + bottomHeight);

        SetRectHeight(layoutRoot, bodyHeight);
        SetRectHeight(contentWrapper, Mathf.Max(0f, height - bottomHeight));
        SetRectHeight(transform as RectTransform, height);
        NotifyContentHeightChanged(height);
    }

    private void NotifyContentHeightChanged(float documentHeight)
    {
        documentHeight = Mathf.Max(0f, documentHeight);
        CurrentDocumentHeight = documentHeight;

        // RefreshPageHeight also writes the page root height. Even when the measured
        // document height is unchanged, ProgramBrowser must reapply its viewport
        // minimum so a shorter page does not expose the ScrollRect background.
        ContentHeightChanged?.Invoke(CurrentDocumentHeight);
    }

    private static string GetAgeFilterLabel(ExperimentalRecordAgeBandFilter value)
    {
        switch (value)
        {
            case ExperimentalRecordAgeBandFilter.TeenOrYounger:
                return "10\uB300 \uC774\uD558";
            case ExperimentalRecordAgeBandFilter.Twenties:
                return "20\uB300";
            case ExperimentalRecordAgeBandFilter.Thirties:
                return "30\uB300";
            case ExperimentalRecordAgeBandFilter.Forties:
                return "40\uB300";
            case ExperimentalRecordAgeBandFilter.Fifties:
                return "50\uB300";
            case ExperimentalRecordAgeBandFilter.SixtiesOrOlder:
                return "60\uB300 \uC774\uC0C1";
            default:
                return "\uC804\uCCB4";
        }
    }

    private static string GetGenderFilterLabel(ExperimentalRecordGenderFilter value)
    {
        switch (value)
        {
            case ExperimentalRecordGenderFilter.Male:
                return "남자";
            case ExperimentalRecordGenderFilter.Female:
                return "여자";
            default:
                return "전체";
        }
    }

    private static void ClearChildren(Transform root)
    {
        if (root == null)
            return;

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            GameObject child = root.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }

    private static void SetRectHeight(RectTransform rectTransform, float height)
    {
        if (rectTransform != null && height >= 0f)
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private static float GetRectHeight(RectTransform rectTransform)
    {
        return rectTransform != null
            ? Mathf.Max(0f, rectTransform.rect.height, rectTransform.sizeDelta.y)
            : 0f;
    }

    private static RectTransform FindChildRect(Transform root, string childName)
    {
        Transform child = FindChild(root, childName);
        return child as RectTransform;
    }

    private static T FindChildComponent<T>(Transform root, string childName) where T : Component
    {
        Transform child = FindChild(root, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (string.Equals(root.name, childName, StringComparison.Ordinal))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }

}
