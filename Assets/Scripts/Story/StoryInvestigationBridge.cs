using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryInvestigationBridge : MonoBehaviour
{
    [SerializeField] private List<StoryInvestigationEventMapping> mappings = new List<StoryInvestigationEventMapping>();

    private void OnEnable()
    {
        InvestigationEventBus.Raised += HandleInvestigationEvent;
    }

    private void OnDisable()
    {
        InvestigationEventBus.Raised -= HandleInvestigationEvent;
    }

    private void HandleInvestigationEvent(InvestigationEvent investigationEvent)
    {
        for (int i = 0; i < mappings.Count; i++)
        {
            StoryInvestigationEventMapping mapping = mappings[i];
            if (mapping != null && mapping.Matches(investigationEvent))
                mapping.Raise(investigationEvent, this);
        }
    }

#if UNITY_EDITOR
    public void Editor_AddMapping(
        string investigationEventId,
        string subjectFilter,
        StoryEventSO storyEvent,
        bool useInvestigationSubject,
        string subjectOverride,
        string metadataKey = "",
        string metadataExpectedValue = "")
    {
        Editor_AddMapping(
            investigationEventId,
            subjectFilter,
            storyEvent,
            string.Empty,
            useInvestigationSubject,
            subjectOverride,
            metadataKey,
            metadataExpectedValue);
    }

    public void Editor_AddMapping(
        string investigationEventId,
        string subjectFilter,
        StoryEventSO storyEvent,
        string storyEventId,
        bool useInvestigationSubject,
        string subjectOverride,
        string metadataKey = "",
        string metadataExpectedValue = "")
    {
        mappings.Add(StoryInvestigationEventMapping.Editor_Create(
            investigationEventId,
            subjectFilter,
            storyEvent,
            storyEventId,
            useInvestigationSubject,
            subjectOverride,
            metadataKey,
            metadataExpectedValue));
    }
#endif
}

[Serializable]
public sealed class StoryInvestigationEventMapping
{
    [SerializeField] private string investigationEventId;
    [SerializeField] private string subjectFilter;
    [SerializeField] private List<StoryInvestigationMetadataFilter> metadataFilters = new List<StoryInvestigationMetadataFilter>();
    [SerializeField] private StoryEventSO storyEvent;
    [SerializeField] private string storyEventId;
    [SerializeField] private bool useInvestigationSubject = true;
    [SerializeField] private string subjectOverride;

    public StoryEventSO StoryEvent => storyEvent;
    public string StoryEventId => !string.IsNullOrWhiteSpace(storyEventId)
        ? storyEventId.Trim()
        : storyEvent != null ? storyEvent.Id : string.Empty;
    public IReadOnlyList<StoryInvestigationMetadataFilter> MetadataFilters => metadataFilters;

    public bool Matches(InvestigationEvent investigationEvent)
    {
        string normalizedEventId = InvestigationEventBus.NormalizeKey(investigationEventId);
        if (string.IsNullOrEmpty(normalizedEventId)
            || !string.Equals(normalizedEventId, investigationEvent.EventId, StringComparison.Ordinal))
        {
            return false;
        }

        string normalizedSubjectFilter = InvestigationEventBus.NormalizeKey(subjectFilter);
        if (!string.IsNullOrEmpty(normalizedSubjectFilter)
            && !string.Equals(normalizedSubjectFilter, investigationEvent.SubjectKey, StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = 0; i < metadataFilters.Count; i++)
        {
            if (metadataFilters[i] != null && !metadataFilters[i].Matches(investigationEvent.Metadata))
                return false;
        }

        return true;
    }

    public void Raise(InvestigationEvent investigationEvent, UnityEngine.Object source)
    {
        bool hasExplicitStoryEventId = !string.IsNullOrWhiteSpace(storyEventId);
        if (!hasExplicitStoryEventId && storyEvent == null)
            return;

        string subject = !string.IsNullOrWhiteSpace(subjectOverride)
            ? subjectOverride
            : useInvestigationSubject ? investigationEvent.SubjectKey : string.Empty;

        if (hasExplicitStoryEventId)
            StoryEventBus.Raise(storyEventId, subject, source);
        else
            StoryEventBus.Raise(storyEvent, subject, source);
    }

#if UNITY_EDITOR
    public static StoryInvestigationEventMapping Editor_Create(
        string investigationEventId,
        string subjectFilter,
        StoryEventSO storyEvent,
        string storyEventId,
        bool useInvestigationSubject,
        string subjectOverride,
        string metadataKey = "",
        string metadataExpectedValue = "")
    {
        StoryInvestigationEventMapping mapping = new StoryInvestigationEventMapping
        {
            investigationEventId = investigationEventId,
            subjectFilter = subjectFilter,
            storyEvent = storyEvent,
            storyEventId = storyEventId,
            useInvestigationSubject = useInvestigationSubject,
            subjectOverride = subjectOverride
        };

        if (!string.IsNullOrWhiteSpace(metadataKey))
            mapping.metadataFilters.Add(StoryInvestigationMetadataFilter.Editor_Create(metadataKey, metadataExpectedValue));

        return mapping;
    }
#endif
}

[Serializable]
public sealed class StoryInvestigationMetadataFilter
{
    [SerializeField] private string key;
    [SerializeField] private string expectedValue;

    public string Key => key;
    public string ExpectedValue => expectedValue;

    public bool Matches(IReadOnlyDictionary<string, string> metadata)
    {
        if (metadata == null || string.IsNullOrWhiteSpace(key))
            return false;

        if (!TryGetMetadataValue(metadata, key, out string value))
            return false;

        return string.Equals(
            InvestigationEventBus.NormalizeKey(expectedValue),
            InvestigationEventBus.NormalizeKey(value),
            StringComparison.Ordinal);
    }

    private static bool TryGetMetadataValue(IReadOnlyDictionary<string, string> metadata, string filterKey, out string value)
    {
        if (metadata.TryGetValue(filterKey, out value))
            return true;

        string normalizedFilterKey = InvestigationEventBus.NormalizeKey(filterKey);
        foreach (KeyValuePair<string, string> pair in metadata)
        {
            if (string.Equals(InvestigationEventBus.NormalizeKey(pair.Key), normalizedFilterKey, StringComparison.Ordinal))
            {
                value = pair.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

#if UNITY_EDITOR
    public static StoryInvestigationMetadataFilter Editor_Create(string key, string expectedValue)
    {
        return new StoryInvestigationMetadataFilter
        {
            key = key,
            expectedValue = expectedValue
        };
    }
#endif
}
