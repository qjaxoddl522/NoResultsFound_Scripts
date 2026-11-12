using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Routes story events to scene-authored world objective indicators.
/// A story action can use the existing RaiseStoryEvent action with one of the
/// configured event ids and the indicator id as its subject.
/// </summary>
[DisallowMultipleComponent]
public sealed class StoryObjectiveIndicatorRouter : MonoBehaviour
{
    [Header("Story Events")]
    [SerializeField] private string showEventId = "objective.indicator.show";
    [SerializeField] private string hideEventId = "objective.indicator.hide";
    [SerializeField] private string clearEventId = "objective.indicator.clear";
    [SerializeField] private bool warnForUnknownIndicator = true;

    private readonly Dictionary<string, WorldObjectiveIndicator> indicatorsById =
        new Dictionary<string, WorldObjectiveIndicator>(StringComparer.Ordinal);
    private readonly HashSet<string> warnedUnknownIds = new HashSet<string>(StringComparer.Ordinal);

    private void Awake()
    {
        RebuildRegistry();
    }

    private void OnEnable()
    {
        RebuildRegistry();
        StoryEventBus.Raised += HandleStoryEvent;
    }

    private void OnDisable()
    {
        StoryEventBus.Raised -= HandleStoryEvent;
        ClearAllImmediate();
    }

    private void OnValidate()
    {
        showEventId = StoryEventBus.NormalizeKey(showEventId);
        hideEventId = StoryEventBus.NormalizeKey(hideEventId);
        clearEventId = StoryEventBus.NormalizeKey(clearEventId);
    }

    public void Show(string indicatorId)
    {
        if (TryGetIndicator(indicatorId, out WorldObjectiveIndicator indicator))
            indicator.Show();
    }

    public void Hide(string indicatorId)
    {
        if (TryGetIndicator(indicatorId, out WorldObjectiveIndicator indicator))
            indicator.Hide();
    }

    public void ClearAll()
    {
        foreach (WorldObjectiveIndicator indicator in indicatorsById.Values)
        {
            if (indicator != null)
                indicator.Hide();
        }
    }

    public void RebuildRegistry()
    {
        indicatorsById.Clear();
        warnedUnknownIds.Clear();

        WorldObjectiveIndicator[] indicators = FindObjectsByType<WorldObjectiveIndicator>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < indicators.Length; i++)
        {
            WorldObjectiveIndicator indicator = indicators[i];
            if (indicator == null)
                continue;

            string id = indicator.IndicatorId;
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning(
                    $"{nameof(WorldObjectiveIndicator)} on '{indicator.name}' has no Indicator Id and was not registered.",
                    indicator);
                continue;
            }

            if (indicatorsById.TryGetValue(id, out WorldObjectiveIndicator existing))
            {
                Debug.LogWarning(
                    $"Duplicate objective indicator id '{id}' on '{indicator.name}'. Keeping '{existing.name}'.",
                    indicator);
                continue;
            }

            indicatorsById.Add(id, indicator);
        }
    }

    private void HandleStoryEvent(StoryEvent storyEvent)
    {
        if (string.Equals(storyEvent.EventId, showEventId, StringComparison.Ordinal))
        {
            Show(storyEvent.SubjectKey);
            return;
        }

        if (string.Equals(storyEvent.EventId, hideEventId, StringComparison.Ordinal))
        {
            Hide(storyEvent.SubjectKey);
            return;
        }

        if (string.Equals(storyEvent.EventId, clearEventId, StringComparison.Ordinal))
            ClearAll();
    }

    private bool TryGetIndicator(string indicatorId, out WorldObjectiveIndicator indicator)
    {
        string normalizedId = StoryEventBus.NormalizeKey(indicatorId);
        if (!string.IsNullOrEmpty(normalizedId)
            && indicatorsById.TryGetValue(normalizedId, out indicator)
            && indicator != null)
        {
            return true;
        }

        indicator = null;
        if (warnForUnknownIndicator && !string.IsNullOrEmpty(normalizedId) && warnedUnknownIds.Add(normalizedId))
        {
            Debug.LogWarning(
                $"{nameof(StoryObjectiveIndicatorRouter)} could not find an indicator with id '{normalizedId}'.",
                this);
        }

        return false;
    }

    private void ClearAllImmediate()
    {
        foreach (WorldObjectiveIndicator indicator in indicatorsById.Values)
        {
            if (indicator != null)
                indicator.HideImmediate();
        }
    }
}
