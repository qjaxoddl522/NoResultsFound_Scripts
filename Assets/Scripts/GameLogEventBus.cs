using System;
using System.Collections.Generic;

public static class GameLogEventBus
{
    private static readonly Dictionary<Type, List<Delegate>> handlersByType = new Dictionary<Type, List<Delegate>>();

    public static IDisposable Subscribe<T>(Action<T> handler)
    {
        if (handler == null)
            throw new ArgumentNullException(nameof(handler));

        Type eventType = typeof(T);
        if (!handlersByType.TryGetValue(eventType, out List<Delegate> handlers))
        {
            handlers = new List<Delegate>();
            handlersByType[eventType] = handlers;
        }

        handlers.Add(handler);
        return new Subscription<T>(handler);
    }

    public static void Publish<T>(T logEvent)
    {
        Type eventType = typeof(T);
        if (!handlersByType.TryGetValue(eventType, out List<Delegate> handlers) || handlers.Count <= 0)
            return;

        Delegate[] snapshot = handlers.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i] is Action<T> handler)
                handler(logEvent);
        }
    }

    private static void Unsubscribe<T>(Action<T> handler)
    {
        Type eventType = typeof(T);
        if (!handlersByType.TryGetValue(eventType, out List<Delegate> handlers))
            return;

        handlers.Remove(handler);
        if (handlers.Count <= 0)
            handlersByType.Remove(eventType);
    }

    private sealed class Subscription<T> : IDisposable
    {
        private Action<T> handler;

        public Subscription(Action<T> handler)
        {
            this.handler = handler;
        }

        public void Dispose()
        {
            if (handler == null)
                return;

            Unsubscribe(handler);
            handler = null;
        }
    }
}

public readonly struct CommunitySearchPerformedLog
{
    public CommunitySearchPerformedLog(string query, string locale)
    {
        Query = query ?? string.Empty;
        Locale = locale ?? string.Empty;
    }

    public string Query { get; }
    public string Locale { get; }
}

public readonly struct CommunityPostImpressionLog
{
    public CommunityPostImpressionLog(string postId, string query, string locale)
    {
        PostId = postId ?? string.Empty;
        Query = query ?? string.Empty;
        Locale = locale ?? string.Empty;
    }

    public string PostId { get; }
    public string Query { get; }
    public string Locale { get; }
}

public readonly struct CommunityPostDetailViewedLog
{
    public CommunityPostDetailViewedLog(string postId, string query, string locale)
    {
        PostId = postId ?? string.Empty;
        Query = query ?? string.Empty;
        Locale = locale ?? string.Empty;
    }

    public string PostId { get; }
    public string Query { get; }
    public string Locale { get; }
}

public readonly struct WikiSearchPerformedLog
{
    public WikiSearchPerformedLog(
        string searchId,
        string query,
        int resultCount,
        string locale,
        int elapsedSeconds)
    {
        SearchId = searchId ?? string.Empty;
        Query = query ?? string.Empty;
        ResultCount = resultCount;
        Locale = locale ?? string.Empty;
        ElapsedSeconds = elapsedSeconds;
    }

    public string SearchId { get; }
    public string Query { get; }
    public int ResultCount { get; }
    public string Locale { get; }
    public int ElapsedSeconds { get; }
}

public readonly struct WikiSearchResultImpressionLog
{
    public WikiSearchResultImpressionLog(string searchId, string entryId, string locale)
    {
        SearchId = searchId ?? string.Empty;
        EntryId = entryId ?? string.Empty;
        Locale = locale ?? string.Empty;
    }

    public string SearchId { get; }
    public string EntryId { get; }
    public string Locale { get; }
}

public readonly struct WikiDocumentDetailViewedLog
{
    public WikiDocumentDetailViewedLog(
        string entryId,
        string source,
        string searchId,
        string locale,
        int elapsedSeconds)
    {
        EntryId = entryId ?? string.Empty;
        Source = source ?? string.Empty;
        SearchId = searchId ?? string.Empty;
        Locale = locale ?? string.Empty;
        ElapsedSeconds = elapsedSeconds;
    }

    public string EntryId { get; }
    public string Source { get; }
    public string SearchId { get; }
    public string Locale { get; }
    public int ElapsedSeconds { get; }
}

public readonly struct WikiRandomDocumentViewedLog
{
    public WikiRandomDocumentViewedLog(string entryId, string locale, int elapsedSeconds)
    {
        EntryId = entryId ?? string.Empty;
        Locale = locale ?? string.Empty;
        ElapsedSeconds = elapsedSeconds;
    }

    public string EntryId { get; }
    public string Locale { get; }
    public int ElapsedSeconds { get; }
}

public readonly struct OfficialPageFirstVisitLog
{
    public OfficialPageFirstVisitLog(int elapsedSeconds)
    {
        ElapsedSeconds = elapsedSeconds;
    }

    public int ElapsedSeconds { get; }
}

public readonly struct CommunitySiteFirstVisitLog
{
    public CommunitySiteFirstVisitLog(int elapsedSeconds)
    {
        ElapsedSeconds = elapsedSeconds;
    }

    public int ElapsedSeconds { get; }
}

public readonly struct ChatRequestDeliveryUsbLog
{
    public ChatRequestDeliveryUsbLog(int elapsedSeconds)
    {
        ElapsedSeconds = elapsedSeconds;
    }

    public int ElapsedSeconds { get; }
}

public readonly struct OrgChartItemResultLog
{
    public OrgChartItemResultLog(
        string attemptId,
        int submitIndex,
        int elapsedSeconds,
        string itemId,
        string fieldId,
        bool isCorrect)
    {
        AttemptId = attemptId ?? string.Empty;
        SubmitIndex = submitIndex;
        ElapsedSeconds = elapsedSeconds;
        ItemId = itemId ?? string.Empty;
        FieldId = fieldId ?? string.Empty;
        IsCorrect = isCorrect;
    }

    public string AttemptId { get; }
    public int SubmitIndex { get; }
    public int ElapsedSeconds { get; }
    public string ItemId { get; }
    public string FieldId { get; }
    public bool IsCorrect { get; }
}

public readonly struct OrgChartCompletedLog
{
    public OrgChartCompletedLog(
        string attemptId,
        int elapsedSeconds,
        int submitCount)
    {
        AttemptId = attemptId ?? string.Empty;
        ElapsedSeconds = elapsedSeconds;
        SubmitCount = submitCount;
    }

    public string AttemptId { get; }
    public int ElapsedSeconds { get; }
    public int SubmitCount { get; }
}

public readonly struct ReportBlankResultLog
{
    public ReportBlankResultLog(
        string attemptId,
        int submitIndex,
        string reportId,
        string blankId,
        string enteredAnswer,
        bool isCorrect,
        int elapsedSeconds)
    {
        AttemptId = attemptId ?? string.Empty;
        SubmitIndex = submitIndex;
        ReportId = reportId ?? string.Empty;
        BlankId = blankId ?? string.Empty;
        EnteredAnswer = enteredAnswer ?? string.Empty;
        IsCorrect = isCorrect;
        ElapsedSeconds = elapsedSeconds;
    }

    public string AttemptId { get; }
    public int SubmitIndex { get; }
    public string ReportId { get; }
    public string BlankId { get; }
    public string EnteredAnswer { get; }
    public bool IsCorrect { get; }
    public int ElapsedSeconds { get; }
}
