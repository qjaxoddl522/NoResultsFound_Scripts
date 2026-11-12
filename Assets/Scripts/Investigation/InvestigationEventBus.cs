using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public static class InvestigationEventBus
{
    private static readonly Dictionary<string, string> EmptyMetadata = new Dictionary<string, string>();
    private static RoomDayTimeController timeContext;

    public static event Action<InvestigationEvent> Raised;

    public static InvestigationEvent Raise(
        string eventId,
        Object source = null,
        string subjectKey = null,
        IReadOnlyDictionary<string, string> metadata = null)
    {
        string normalizedEventId = NormalizeKey(eventId);
        if (string.IsNullOrEmpty(normalizedEventId))
        {
            Debug.LogWarning("Investigation event id is empty.", source);
            return default;
        }

        InvestigationEvent investigationEvent = new InvestigationEvent(
            normalizedEventId,
            source,
            NormalizeKey(subjectKey),
            metadata ?? EmptyMetadata,
            timeContext != null ? timeContext.CurrentDay : 0,
            timeContext != null ? timeContext.ClockText : string.Empty);

        Raised?.Invoke(investigationEvent);
        return investigationEvent;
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
}
