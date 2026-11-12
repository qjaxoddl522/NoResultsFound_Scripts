using System;
using UnityEngine;
using Object = UnityEngine.Object;

public static class StoryEventBus
{
    private static RoomDayTimeController timeContext;

    public static event Action<StoryEvent> Raised;

    public static StoryEvent Raise(string eventId, string subjectKey = null, Object source = null)
    {
        string normalizedEventId = NormalizeKey(eventId);
        if (string.IsNullOrEmpty(normalizedEventId))
        {
            Debug.LogWarning("StoryEventBus.Raise was called without an event id.", source);
            return default;
        }

        StoryEvent storyEvent = new StoryEvent(
            normalizedEventId,
            subjectKey,
            source,
            timeContext != null ? timeContext.CurrentDay : 0,
            timeContext != null ? timeContext.ClockText : string.Empty);

        Raised?.Invoke(storyEvent);
        return storyEvent;
    }

    public static StoryEvent Raise(StoryEventSO eventAsset, string subjectKey = null, Object source = null)
    {
        if (eventAsset == null)
        {
            Debug.LogWarning("StoryEventBus.Raise was called without a StoryEvent asset.", source);
            return default;
        }

        StoryEvent storyEvent = new StoryEvent(
            eventAsset,
            subjectKey,
            source,
            timeContext != null ? timeContext.CurrentDay : 0,
            timeContext != null ? timeContext.ClockText : string.Empty);

        Raised?.Invoke(storyEvent);
        return storyEvent;
    }

    public static void RegisterTimeContext(RoomDayTimeController controller)
    {
        if (controller != null)
            timeContext = controller;
    }

    public static void UnregisterTimeContext(RoomDayTimeController controller)
    {
        if (timeContext == controller)
            timeContext = null;
    }

    public static string NormalizeKey(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToLowerInvariant();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Raised = null;
        timeContext = null;
    }
}
