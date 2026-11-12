using System.Collections.Generic;
using UnityEngine;

public readonly struct InvestigationEvent
{
    public InvestigationEvent(
        string eventId,
        Object source,
        string subjectKey,
        IReadOnlyDictionary<string, string> metadata,
        int raisedAtDay,
        string raisedAtClockText)
    {
        EventId = eventId ?? string.Empty;
        Source = source;
        SubjectKey = subjectKey ?? string.Empty;
        Metadata = metadata;
        RaisedAtDay = raisedAtDay;
        RaisedAtClockText = raisedAtClockText ?? string.Empty;
    }

    public string EventId { get; }
    public Object Source { get; }
    public string SubjectKey { get; }
    public IReadOnlyDictionary<string, string> Metadata { get; }
    public int RaisedAtDay { get; }
    public string RaisedAtClockText { get; }
}

public readonly struct InvestigationTimeAdvancedEvent
{
    public InvestigationTimeAdvancedEvent(
        InvestigationEvent triggerEvent,
        int minutesAdvanced,
        int day,
        string clockText)
    {
        TriggerEvent = triggerEvent;
        MinutesAdvanced = minutesAdvanced;
        Day = day;
        ClockText = clockText ?? string.Empty;
    }

    public InvestigationEvent TriggerEvent { get; }
    public int MinutesAdvanced { get; }
    public int Day { get; }
    public string ClockText { get; }
}
