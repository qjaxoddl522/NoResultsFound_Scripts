using System;
using System.Threading.Tasks;
using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;

public sealed class UgsLogSystemManager : MonoBehaviour
{
    private const string CommunitySiteAddress = "selcatnetenin.com";

    private static UgsLogSystemManager instance;
    private static Task initializationTask;
    private IDisposable communitySearchSubscription;
    private IDisposable communityPostImpressionSubscription;
    private IDisposable communityPostDetailViewedSubscription;
    private IDisposable wikiSearchPerformedSubscription;
    private IDisposable wikiSearchResultImpressionSubscription;
    private IDisposable wikiDocumentDetailViewedSubscription;
    private IDisposable wikiRandomDocumentViewedSubscription;
    private IDisposable officialPageFirstVisitSubscription;
    private IDisposable communitySiteFirstVisitSubscription;
    private IDisposable chatRequestDeliveryUsbSubscription;
    private IDisposable orgChartItemResultSubscription;
    private IDisposable orgChartCompletedSubscription;
    private IDisposable reportBlankResultSubscription;
    private int communitySearchIndex;
    private int wikiSearchIndex;

    [Header("Startup")]
    [SerializeField] private bool initializeOnAwake = true;
    [SerializeField] private bool dontDestroyOnLoad = true;

    [Header("Analytics")]
    [SerializeField] private bool startDataCollectionForTest = false;
    [SerializeField] private bool verboseLogging = true;
    [SerializeField] private bool sendAnalyticsAfterDebugAutofill = false;

    public static bool IsInitialized => UnityServices.State == ServicesInitializationState.Initialized;
    public static bool SendAnalyticsAfterDebugAutofill =>
        instance != null && instance.sendAnalyticsAfterDebugAutofill;

    private async void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        if (dontDestroyOnLoad)
            DontDestroyOnLoad(gameObject);

        if (initializeOnAwake)
            await InitializeAsync();
    }

    private void OnEnable()
    {
        InvestigationEventBus.Raised -= HandleInvestigationEvent;
        InvestigationEventBus.Raised += HandleInvestigationEvent;
        communitySearchSubscription ??= GameLogEventBus.Subscribe<CommunitySearchPerformedLog>(HandleCommunitySearchPerformed);
        communityPostImpressionSubscription ??= GameLogEventBus.Subscribe<CommunityPostImpressionLog>(HandleCommunityPostImpression);
        communityPostDetailViewedSubscription ??= GameLogEventBus.Subscribe<CommunityPostDetailViewedLog>(HandleCommunityPostDetailViewed);
        wikiSearchPerformedSubscription ??= GameLogEventBus.Subscribe<WikiSearchPerformedLog>(HandleWikiSearchPerformed);
        wikiSearchResultImpressionSubscription ??= GameLogEventBus.Subscribe<WikiSearchResultImpressionLog>(HandleWikiSearchResultImpression);
        wikiDocumentDetailViewedSubscription ??= GameLogEventBus.Subscribe<WikiDocumentDetailViewedLog>(HandleWikiDocumentDetailViewed);
        wikiRandomDocumentViewedSubscription ??= GameLogEventBus.Subscribe<WikiRandomDocumentViewedLog>(HandleWikiRandomDocumentViewed);
        officialPageFirstVisitSubscription ??= GameLogEventBus.Subscribe<OfficialPageFirstVisitLog>(HandleOfficialPageFirstVisit);
        communitySiteFirstVisitSubscription ??= GameLogEventBus.Subscribe<CommunitySiteFirstVisitLog>(HandleCommunitySiteFirstVisit);
        chatRequestDeliveryUsbSubscription ??= GameLogEventBus.Subscribe<ChatRequestDeliveryUsbLog>(HandleChatRequestDeliveryUsb);
        orgChartItemResultSubscription ??= GameLogEventBus.Subscribe<OrgChartItemResultLog>(HandleOrgChartItemResult);
        orgChartCompletedSubscription ??= GameLogEventBus.Subscribe<OrgChartCompletedLog>(HandleOrgChartCompleted);
        reportBlankResultSubscription ??= GameLogEventBus.Subscribe<ReportBlankResultLog>(HandleReportBlankResult);
    }

    private void OnDisable()
    {
        InvestigationEventBus.Raised -= HandleInvestigationEvent;
        communitySearchSubscription?.Dispose();
        communitySearchSubscription = null;
        communityPostImpressionSubscription?.Dispose();
        communityPostImpressionSubscription = null;
        communityPostDetailViewedSubscription?.Dispose();
        communityPostDetailViewedSubscription = null;
        wikiSearchPerformedSubscription?.Dispose();
        wikiSearchPerformedSubscription = null;
        wikiSearchResultImpressionSubscription?.Dispose();
        wikiSearchResultImpressionSubscription = null;
        wikiDocumentDetailViewedSubscription?.Dispose();
        wikiDocumentDetailViewedSubscription = null;
        wikiRandomDocumentViewedSubscription?.Dispose();
        wikiRandomDocumentViewedSubscription = null;
        officialPageFirstVisitSubscription?.Dispose();
        officialPageFirstVisitSubscription = null;
        communitySiteFirstVisitSubscription?.Dispose();
        communitySiteFirstVisitSubscription = null;
        chatRequestDeliveryUsbSubscription?.Dispose();
        chatRequestDeliveryUsbSubscription = null;
        orgChartItemResultSubscription?.Dispose();
        orgChartItemResultSubscription = null;
        orgChartCompletedSubscription?.Dispose();
        orgChartCompletedSubscription = null;
        reportBlankResultSubscription?.Dispose();
        reportBlankResultSubscription = null;
    }

    private void HandleInvestigationEvent(InvestigationEvent investigationEvent)
    {
        switch (investigationEvent.EventId)
        {
            case "search.performed":
                if (!IsCommunitySiteEvent(investigationEvent))
                    return;

                GameLogEventBus.Publish(new CommunitySearchPerformedLog(
                    GetMetadata(investigationEvent, "query", investigationEvent.SubjectKey),
                    GetMetadata(investigationEvent, "locale")));
                break;

            case "community_post.impression":
                if (!IsCommunitySiteEvent(investigationEvent))
                    return;

                GameLogEventBus.Publish(new CommunityPostImpressionLog(
                    GetMetadata(investigationEvent, "postId", investigationEvent.SubjectKey),
                    GetMetadata(investigationEvent, "query"),
                    GetMetadata(investigationEvent, "locale")));
                break;

            case "community_post.opened":
                if (!IsCommunitySiteEvent(investigationEvent))
                    return;

                GameLogEventBus.Publish(new CommunityPostDetailViewedLog(
                    GetMetadata(investigationEvent, "postId", investigationEvent.SubjectKey),
                    GetMetadata(investigationEvent, "query"),
                    GetMetadata(investigationEvent, "locale")));
                break;
        }
    }

    private static bool IsCommunitySiteEvent(InvestigationEvent investigationEvent)
    {
        return string.Equals(
            WebRuntime.NormalizeSiteKey(GetMetadata(investigationEvent, "siteAddress")),
            CommunitySiteAddress,
            StringComparison.Ordinal);
    }

    private static string GetMetadata(
        InvestigationEvent investigationEvent,
        string key,
        string fallback = "")
    {
        if (investigationEvent.Metadata != null
            && investigationEvent.Metadata.TryGetValue(key, out string value)
            && !string.IsNullOrEmpty(value))
        {
            return value;
        }

        return fallback ?? string.Empty;
    }

    public async void Initialize()
    {
        await InitializeAsync();
    }

    public async Task InitializeAsync()
    {
        try
        {
            await EnsureInitializedAsync();
        }
        catch (Exception exception)
        {
            Debug.LogError($"{nameof(UgsLogSystemManager)} failed to initialize UGS: {exception}", this);
            return;
        }

        if (startDataCollectionForTest)
            StartAnalyticsDataCollectionForTest();

        if (verboseLogging)
            LogInitializationState();
    }

    public static async Task EnsureInitializedAsync()
    {
        if (UnityServices.State == ServicesInitializationState.Initialized)
            return;

        if (initializationTask == null)
            initializationTask = UnityServices.InitializeAsync();

        try
        {
            await initializationTask;
        }
        catch
        {
            initializationTask = null;
            throw;
        }
    }

    private void StartAnalyticsDataCollectionForTest()
    {
        try
        {
#pragma warning disable CS0618
            AnalyticsService.Instance.StartDataCollection();
#pragma warning restore CS0618

            if (verboseLogging)
                Debug.Log($"{nameof(UgsLogSystemManager)} started Analytics data collection for test.", this);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not start Analytics data collection: {exception.Message}", this);
        }
    }

    private void LogInitializationState()
    {
        if (TryGetAnalyticsDebugInfo(out string analyticsInfo))
            Debug.Log($"{nameof(UgsLogSystemManager)} initialized. {analyticsInfo}", this);
        else
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} initialized UGS, but Analytics is unavailable. {analyticsInfo}", this);
    }

    private async void HandleCommunitySearchPerformed(CommunitySearchPerformedLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();
            communitySearchIndex++;

            CustomEvent analyticsEvent = new CustomEvent("community_search_performed")
            {
                ["query"] = logEvent.Query,
                ["locale"] = logEvent.Locale,
                ["searchIndex"] = communitySearchIndex
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded community_search_performed. " +
                    $"query=\"{logEvent.Query}\", locale={logEvent.Locale}, " +
                    $"searchIndex={communitySearchIndex}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record community_search_performed: {exception.Message}", this);
        }
    }

    private async void HandleCommunityPostImpression(CommunityPostImpressionLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("community_post_impression")
            {
                ["postId"] = logEvent.PostId,
                ["query"] = logEvent.Query,
                ["locale"] = logEvent.Locale
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded community_post_impression. " +
                    $"postId={logEvent.PostId}, query=\"{logEvent.Query}\", locale={logEvent.Locale}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record community_post_impression: {exception.Message}", this);
        }
    }

    private async void HandleCommunityPostDetailViewed(CommunityPostDetailViewedLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("community_post_detail_viewed")
            {
                ["postId"] = logEvent.PostId,
                ["query"] = logEvent.Query,
                ["locale"] = logEvent.Locale
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded community_post_detail_viewed. " +
                    $"postId={logEvent.PostId}, query=\"{logEvent.Query}\", locale={logEvent.Locale}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record community_post_detail_viewed: {exception.Message}", this);
        }
    }

    private async void HandleWikiSearchPerformed(WikiSearchPerformedLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();
            wikiSearchIndex++;

            CustomEvent analyticsEvent = new CustomEvent("wiki_search_performed")
            {
                ["searchId"] = logEvent.SearchId,
                ["searchIndex"] = wikiSearchIndex,
                ["query"] = logEvent.Query,
                ["resultCount"] = logEvent.ResultCount,
                ["locale"] = logEvent.Locale,
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded wiki_search_performed. " +
                    $"searchId={logEvent.SearchId}, searchIndex={wikiSearchIndex}, " +
                    $"query=\"{logEvent.Query}\", resultCount={logEvent.ResultCount}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record wiki_search_performed: {exception.Message}", this);
        }
    }

    private async void HandleWikiSearchResultImpression(WikiSearchResultImpressionLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("wiki_search_result_impression")
            {
                ["searchId"] = logEvent.SearchId,
                ["entryId"] = logEvent.EntryId,
                ["locale"] = logEvent.Locale
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded wiki_search_result_impression. " +
                    $"searchId={logEvent.SearchId}, entryId={logEvent.EntryId}, locale={logEvent.Locale}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record wiki_search_result_impression: {exception.Message}", this);
        }
    }

    private async void HandleWikiDocumentDetailViewed(WikiDocumentDetailViewedLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("wiki_document_detail_viewed")
            {
                ["entryId"] = logEvent.EntryId,
                ["source"] = logEvent.Source,
                ["searchId"] = logEvent.SearchId,
                ["locale"] = logEvent.Locale,
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded wiki_document_detail_viewed. " +
                    $"entryId={logEvent.EntryId}, source={logEvent.Source}, searchId={logEvent.SearchId}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record wiki_document_detail_viewed: {exception.Message}", this);
        }
    }

    private async void HandleWikiRandomDocumentViewed(WikiRandomDocumentViewedLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("wiki_random_document_viewed")
            {
                ["entryId"] = logEvent.EntryId,
                ["locale"] = logEvent.Locale,
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded wiki_random_document_viewed. " +
                    $"entryId={logEvent.EntryId}, locale={logEvent.Locale}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record wiki_random_document_viewed: {exception.Message}", this);
        }
    }

    private async void HandleOfficialPageFirstVisit(OfficialPageFirstVisitLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("official_page_first_visit")
            {
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded official_page_first_visit. " +
                    $"elapsedSeconds={logEvent.ElapsedSeconds}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record official_page_first_visit: {exception.Message}", this);
        }
    }

    private async void HandleCommunitySiteFirstVisit(CommunitySiteFirstVisitLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("community_site_first_visit")
            {
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded community_site_first_visit. " +
                    $"elapsedSeconds={logEvent.ElapsedSeconds}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record community_site_first_visit: {exception.Message}", this);
        }
    }

    private async void HandleChatRequestDeliveryUsb(ChatRequestDeliveryUsbLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("chat_request_delivery_usb")
            {
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded chat_request_delivery_usb. " +
                    $"elapsedSeconds={logEvent.ElapsedSeconds}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record chat_request_delivery_usb: {exception.Message}", this);
        }
    }

    private async void HandleOrgChartItemResult(OrgChartItemResultLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("orgchart_item_result")
            {
                ["attemptId"] = logEvent.AttemptId,
                ["submitIndex"] = logEvent.SubmitIndex,
                ["elapsedSeconds"] = logEvent.ElapsedSeconds,
                ["itemId"] = logEvent.ItemId,
                ["fieldId"] = logEvent.FieldId,
                ["isCorrect"] = logEvent.IsCorrect
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded orgchart_item_result. " +
                    $"attemptId={logEvent.AttemptId}, submitIndex={logEvent.SubmitIndex}, " +
                    $"itemId={logEvent.ItemId}, fieldId={logEvent.FieldId}, isCorrect={logEvent.IsCorrect}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record orgchart_item_result: {exception.Message}", this);
        }
    }

    private async void HandleOrgChartCompleted(OrgChartCompletedLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("orgchart_completed")
            {
                ["attemptId"] = logEvent.AttemptId,
                ["elapsedSeconds"] = logEvent.ElapsedSeconds,
                ["submitCount"] = logEvent.SubmitCount
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded orgchart_completed. " +
                    $"attemptId={logEvent.AttemptId}, elapsedSeconds={logEvent.ElapsedSeconds}, " +
                    $"submitCount={logEvent.SubmitCount}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(UgsLogSystemManager)} could not record orgchart_completed: {exception.Message}", this);
        }
    }

    private async void HandleReportBlankResult(ReportBlankResultLog logEvent)
    {
        try
        {
            await EnsureInitializedAsync();

            CustomEvent analyticsEvent = new CustomEvent("report_blank_result")
            {
                ["attemptId"] = logEvent.AttemptId,
                ["submitIndex"] = logEvent.SubmitIndex,
                ["reportId"] = logEvent.ReportId,
                ["blankId"] = logEvent.BlankId,
                ["enteredAnswer"] = logEvent.EnteredAnswer,
                ["isCorrect"] = logEvent.IsCorrect,
                ["elapsedSeconds"] = logEvent.ElapsedSeconds
            };

            AnalyticsService.Instance.RecordEvent(analyticsEvent);

            if (verboseLogging)
            {
                Debug.Log(
                    $"{nameof(UgsLogSystemManager)} recorded report_blank_result. " +
                    $"attemptId={logEvent.AttemptId}, submitIndex={logEvent.SubmitIndex}, " +
                    $"reportId={logEvent.ReportId}, blankId={logEvent.BlankId}, " +
                    $"enteredAnswer={logEvent.EnteredAnswer}, isCorrect={logEvent.IsCorrect}, " +
                    $"elapsedSeconds={logEvent.ElapsedSeconds}",
                    this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"{nameof(UgsLogSystemManager)} could not record report_blank_result: {exception.Message}",
                this);
        }
    }

    private static bool TryGetAnalyticsDebugInfo(out string analyticsInfo)
    {
        try
        {
            IAnalyticsService analytics = AnalyticsService.Instance;
            analyticsInfo = $"AnalyticsUserId={analytics.GetAnalyticsUserID()}, SessionId={analytics.SessionID}";
            return true;
        }
        catch (Exception exception)
        {
            analyticsInfo = $"{exception.GetType().Name}: {exception.Message}";
            return false;
        }
    }
}
