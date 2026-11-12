using System;
using System.Collections.Generic;
using UnityEngine;

public enum InvestigationTriggerMode
{
    OnceEver,
    OncePerDay,
    EveryTime,
    EveryNth
}

[Serializable]
public sealed class InvestigationTimeRule
{
    [SerializeField] private string eventId;
    [SerializeField] private string subjectFilter;
    [SerializeField] private int minutes;
    [SerializeField] private InvestigationTriggerMode triggerMode;
    [SerializeField] private bool includeSubjectInKey = true;
    [SerializeField] private int nthCount = 1;

    public InvestigationTimeRule(
        string eventId,
        int minutes,
        InvestigationTriggerMode triggerMode,
        bool includeSubjectInKey = true,
        int nthCount = 1,
        string subjectFilter = null)
    {
        this.eventId = eventId;
        this.minutes = minutes;
        this.triggerMode = triggerMode;
        this.includeSubjectInKey = includeSubjectInKey;
        this.nthCount = nthCount;
        this.subjectFilter = subjectFilter;
    }

    public int Minutes => Mathf.Max(0, minutes);
    public InvestigationTriggerMode TriggerMode => triggerMode;
    public int NthCount => Mathf.Max(1, nthCount);

    public bool Matches(InvestigationEvent investigationEvent)
    {
        if (!string.Equals(
            InvestigationEventBus.NormalizeKey(eventId),
            investigationEvent.EventId,
            StringComparison.Ordinal))
        {
            return false;
        }

        string normalizedSubjectFilter = InvestigationEventBus.NormalizeKey(subjectFilter);
        return string.IsNullOrEmpty(normalizedSubjectFilter)
            || string.Equals(normalizedSubjectFilter, investigationEvent.SubjectKey, StringComparison.Ordinal);
    }

    public string BuildKey(InvestigationEvent investigationEvent)
    {
        if (!includeSubjectInKey || string.IsNullOrEmpty(investigationEvent.SubjectKey))
            return investigationEvent.EventId;

        return $"{investigationEvent.EventId}:{investigationEvent.SubjectKey}";
    }
}

[DisallowMultipleComponent]
public sealed class InvestigationClockController : MonoBehaviour
{
    [SerializeField] private RoomDayTimeController timeController;
    [SerializeField] private bool installDefaultRulesIfEmpty = true;
    [SerializeField] private List<InvestigationTimeRule> rules = new List<InvestigationTimeRule>();

    private readonly HashSet<string> onceEverKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> oncePerDayKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, int> everyNthCounts = new Dictionary<string, int>(StringComparer.Ordinal);
    private int observedDay;
    private bool warnedMissingTimeController;

    public static event Action<InvestigationTimeAdvancedEvent> AnyTimeAdvanced;
    public event Action<InvestigationTimeAdvancedEvent> TimeAdvanced;

    private void Awake()
    {
        ResolveTimeController();
        EnsureDefaultRules();
        observedDay = timeController != null ? timeController.CurrentDay : 0;
    }

    private void OnEnable()
    {
        ResolveTimeController();
        EnsureDefaultRules();

        InvestigationEventBus.Raised += HandleInvestigationEvent;

        if (timeController != null)
        {
            InvestigationEventBus.RegisterTimeContext(timeController);
            timeController.NewDayStarted += HandleNewDayStarted;
            observedDay = timeController.CurrentDay;
        }
    }

    private void OnDisable()
    {
        InvestigationEventBus.Raised -= HandleInvestigationEvent;

        if (timeController != null)
        {
            timeController.NewDayStarted -= HandleNewDayStarted;
            InvestigationEventBus.UnregisterTimeContext(timeController);
        }
    }

    private void Reset()
    {
        timeController = GetComponent<RoomDayTimeController>();
        rules = BuildDefaultRules();
    }

    private void HandleNewDayStarted(RoomDayTimeController controller)
    {
        if (controller == null)
            return;

        observedDay = controller.CurrentDay;
        oncePerDayKeys.Clear();
    }

    private void HandleInvestigationEvent(InvestigationEvent investigationEvent)
    {
        ResolveTimeController();

        if (timeController == null)
        {
            WarnMissingTimeController();
            return;
        }

        if (timeController.AdvanceMode != TimeAdvanceMode.EventDriven)
            return;

        if (observedDay != timeController.CurrentDay)
        {
            observedDay = timeController.CurrentDay;
            oncePerDayKeys.Clear();
        }

        for (int i = 0; i < rules.Count; i++)
        {
            InvestigationTimeRule rule = rules[i];
            if (rule == null || !rule.Matches(investigationEvent) || rule.Minutes <= 0)
                continue;

            if (!ShouldApply(rule, investigationEvent))
                continue;

            int beforeDay = timeController.CurrentDay;
            string beforeClockText = timeController.ClockText;
            timeController.AdvanceMinutes(rule.Minutes);
            if (beforeDay != timeController.CurrentDay || beforeClockText != timeController.ClockText)
            {
                InvestigationTimeAdvancedEvent advancedEvent = new InvestigationTimeAdvancedEvent(
                    investigationEvent,
                    rule.Minutes,
                    timeController.CurrentDay,
                    timeController.ClockText);

                TimeAdvanced?.Invoke(advancedEvent);
                AnyTimeAdvanced?.Invoke(advancedEvent);
            }

            return;
        }
    }

    private bool ShouldApply(InvestigationTimeRule rule, InvestigationEvent investigationEvent)
    {
        string key = rule.BuildKey(investigationEvent);

        switch (rule.TriggerMode)
        {
            case InvestigationTriggerMode.OnceEver:
                return onceEverKeys.Add(key);

            case InvestigationTriggerMode.OncePerDay:
                return oncePerDayKeys.Add($"{timeController.CurrentDay}:{key}");

            case InvestigationTriggerMode.EveryTime:
                return true;

            case InvestigationTriggerMode.EveryNth:
                everyNthCounts.TryGetValue(key, out int count);
                count++;
                everyNthCounts[key] = count;
                return count % rule.NthCount == 0;

            default:
                return false;
        }
    }

    private void ResolveTimeController()
    {
        if (timeController != null)
            return;

        timeController = GetComponent<RoomDayTimeController>();
        if (timeController == null)
            timeController = FindFirstObjectByType<RoomDayTimeController>(FindObjectsInactive.Include);
    }

    private void EnsureDefaultRules()
    {
        if (!installDefaultRulesIfEmpty || rules.Count > 0)
            return;

        rules = BuildDefaultRules();
    }

    private static List<InvestigationTimeRule> BuildDefaultRules()
    {
        return new List<InvestigationTimeRule>
        {
            new InvestigationTimeRule("computer.entered", 10, InvestigationTriggerMode.OncePerDay, false),
            new InvestigationTimeRule("program.browser.opened", 5, InvestigationTriggerMode.OnceEver, false),
            new InvestigationTimeRule("program.chat.opened", 5, InvestigationTriggerMode.OnceEver, false),
            new InvestigationTimeRule("site.visited.important", 5, InvestigationTriggerMode.OnceEver),
            new InvestigationTimeRule("site.login_success", 15, InvestigationTriggerMode.OnceEver),
            new InvestigationTimeRule("search.performed", 10, InvestigationTriggerMode.EveryNth, false, 3),
            new InvestigationTimeRule("community_post.opened", 10, InvestigationTriggerMode.OnceEver),
            new InvestigationTimeRule("note.read", 10, InvestigationTriggerMode.OnceEver),
            new InvestigationTimeRule("orgchart.submitted", 20, InvestigationTriggerMode.OncePerDay, false)
        };
    }

    private void WarnMissingTimeController()
    {
        if (warnedMissingTimeController)
            return;

        warnedMissingTimeController = true;
        Debug.LogWarning($"{nameof(InvestigationClockController)} could not find a {nameof(RoomDayTimeController)}.", this);
    }
}
