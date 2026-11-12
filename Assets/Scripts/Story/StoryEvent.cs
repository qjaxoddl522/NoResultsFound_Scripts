using UnityEngine;
using Object = UnityEngine.Object;

public readonly struct StoryEvent
{
    public StoryEvent(
        string eventId,
        string subjectKey,
        Object source,
        int raisedAtDay,
        string raisedAtClockText)
    {
        EventId = StoryEventBus.NormalizeKey(eventId);
        Event = null;
        SubjectKey = StoryEventBus.NormalizeKey(subjectKey);
        Source = source;
        RaisedAtDay = raisedAtDay;
        RaisedAtClockText = raisedAtClockText ?? string.Empty;
    }

    public StoryEvent(
        StoryEventSO eventAsset,
        string subjectKey,
        Object source,
        int raisedAtDay,
        string raisedAtClockText)
    {
        EventId = eventAsset != null ? StoryEventBus.NormalizeKey(eventAsset.Id) : string.Empty;
        Event = eventAsset;
        SubjectKey = StoryEventBus.NormalizeKey(subjectKey);
        Source = source;
        RaisedAtDay = raisedAtDay;
        RaisedAtClockText = raisedAtClockText ?? string.Empty;
    }

    public StoryEventSO Event { get; }
    public string EventId { get; }
    public string SubjectKey { get; }
    public Object Source { get; }
    public int RaisedAtDay { get; }
    public string RaisedAtClockText { get; }
}
