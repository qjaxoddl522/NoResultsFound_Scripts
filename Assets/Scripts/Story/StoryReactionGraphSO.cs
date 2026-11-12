using System;
using System.Collections.Generic;
using UnityEngine;

public enum StoryReactionRepeatPolicy
{
    Always,
    Once,
    OncePerDay,
    MaxCount,
    Cooldown
}

public enum StoryConditionKind
{
    [InspectorName("플래그")]
    Flag,
    [InspectorName("대상 일치")]
    SubjectEquals
}

public enum StoryActionKind
{
    [InspectorName("혼잣말 표시")]
    ShowMonologue,
    [InspectorName("택배 생성")]
    SpawnPackage,
    [InspectorName("플래그 설정")]
    SetFlag,
    [InspectorName("스토리 이벤트 발생")]
    RaiseStoryEvent,
    [InspectorName("시스템 알림 표시")]
    ShowAlert,
    [InspectorName("대기")]
    Delay,
    [InspectorName("채팅 시나리오 시작")]
    StartChatScenario,
    [InspectorName("배송 시작")]
    StartDelivery,
    [InspectorName("방문자 시작")]
    StartVisitor,
    [InspectorName("조직도 정리 잠금 해제")]
    UnlockBoardReorganization,
    [InspectorName("엔딩 실행")]
    TriggerEnding
}

public static class StoryEndingActionIds
{
    public const string EndingTestScene = "ending_test_scene";
    public const string EndingChoiceScene = "ending_choice_scene";
    public const string DebugLog = "ending_test_log";
    public const string EndingTestSceneName = "EndingTest";
    public const string EndingChoiceSceneName = "EndingChoiceScene";
}

[CreateAssetMenu(menuName = "Story/Reaction Graph")]
public sealed class StoryReactionGraphSO : ScriptableObject
{
    [SerializeField] private List<StoryReactionRule> rules = new List<StoryReactionRule>();

    public IReadOnlyList<StoryReactionRule> Rules => rules;

    public IEnumerable<string> ValidateGraph()
    {
        for (int i = 0; i < rules.Count; i++)
        {
            StoryReactionRule rule = rules[i];
            if (rule == null)
            {
                yield return $"Rule {i} is missing.";
                continue;
            }

            string label = string.IsNullOrWhiteSpace(rule.DisplayName) ? $"Rule {i}" : rule.DisplayName;
            if (rule.TriggerEvent == null)
                yield return $"{label}: trigger event is missing.";

            if (rule.Actions.Count == 0)
                yield return $"{label}: action list is empty.";
        }
    }

#if UNITY_EDITOR
    public List<StoryReactionRule> Editor_Rules => rules;

    public StoryReactionRule Editor_AddRule(Vector2 editorPosition)
    {
        StoryReactionRule rule = new StoryReactionRule();
        rule.Editor_SetRuleId(Guid.NewGuid().ToString("N"));
        rule.Editor_SetEditorPosition(editorPosition);
        rules.Add(rule);
        return rule;
    }

    public void Editor_RemoveRule(StoryReactionRule rule)
    {
        if (rule != null)
            rules.Remove(rule);
    }

    public StoryReactionRule Editor_DuplicateRule(StoryReactionRule source, Vector2 editorPosition)
    {
        if (source == null)
            return null;

        StoryReactionRule clone = source.Editor_Clone();
        clone.Editor_SetEditorPosition(editorPosition);
        int sourceIndex = rules.IndexOf(source);
        if (sourceIndex >= 0)
            rules.Insert(sourceIndex + 1, clone);
        else
            rules.Add(clone);

        return clone;
    }
#endif
}

[Serializable]
public sealed class StoryReactionRule
{
    [SerializeField, HideInInspector] private string ruleId;
    [SerializeField, HideInInspector] private Vector2 editorPosition;
    [SerializeField] private string displayName = "Reaction Rule";
    [SerializeField] private StoryEventSO triggerEvent;
    [SerializeField] private string subjectFilter;
    [SerializeField] private int priority;
    [SerializeField] private StoryReactionRepeatPolicy repeatPolicy = StoryReactionRepeatPolicy.Always;
    [SerializeField, Min(1)] private int maxCount = 1;
    [SerializeField, Min(0f)] private float cooldownSeconds = 1f;
    [SerializeField] private List<StoryCondition> conditions = new List<StoryCondition>();
    [SerializeField] private List<StoryAction> actions = new List<StoryAction>();

    public string RuleId => ruleId;
    public Vector2 EditorPosition => editorPosition;
    public string DisplayName => displayName;
    public StoryEventSO TriggerEvent => triggerEvent;
    public string SubjectFilter => subjectFilter;
    public int Priority => priority;
    public StoryReactionRepeatPolicy RepeatPolicy => repeatPolicy;
    public int MaxCount => Mathf.Max(1, maxCount);
    public float CooldownSeconds => Mathf.Max(0f, cooldownSeconds);
    public IReadOnlyList<StoryCondition> Conditions => conditions;
    public IReadOnlyList<StoryAction> Actions => actions;

    public bool Matches(StoryEvent storyEvent)
    {
        if (triggerEvent == null || storyEvent.Event == null || triggerEvent != storyEvent.Event)
            return false;

        string normalizedSubjectFilter = StoryEventBus.NormalizeKey(subjectFilter);
        return string.IsNullOrEmpty(normalizedSubjectFilter)
            || string.Equals(normalizedSubjectFilter, storyEvent.SubjectKey, StringComparison.Ordinal);
    }

    public bool AreConditionsMet(StoryEvent storyEvent, StoryFlagStore flagStore)
    {
        for (int i = 0; i < conditions.Count; i++)
        {
            if (conditions[i] != null && !conditions[i].IsMet(storyEvent, flagStore))
                return false;
        }

        return true;
    }

#if UNITY_EDITOR
    public void Editor_SetRuleId(string id) => ruleId = id;
    public void Editor_SetEditorPosition(Vector2 position) => editorPosition = position;
    public void Editor_SetDisplayName(string value) => displayName = value;
    public void Editor_SetTriggerEvent(StoryEventSO value) => triggerEvent = value;
    public void Editor_SetPriority(int value) => priority = value;
    public void Editor_SetRepeatPolicy(StoryReactionRepeatPolicy value) => repeatPolicy = value;

    public StoryReactionRule Editor_Clone()
    {
        StoryReactionRule clone = new StoryReactionRule();
        clone.ruleId = Guid.NewGuid().ToString("N");
        clone.editorPosition = editorPosition + new Vector2(0f, 24f);
        clone.displayName = string.IsNullOrWhiteSpace(displayName) ? "Reaction Rule Copy" : $"{displayName} Copy";
        clone.triggerEvent = triggerEvent;
        clone.subjectFilter = subjectFilter;
        clone.priority = priority;
        clone.repeatPolicy = repeatPolicy;
        clone.maxCount = maxCount;
        clone.cooldownSeconds = cooldownSeconds;

        clone.conditions = new List<StoryCondition>();
        for (int i = 0; i < conditions.Count; i++)
            clone.conditions.Add(conditions[i] != null ? conditions[i].Editor_Clone() : null);

        clone.actions = new List<StoryAction>();
        for (int i = 0; i < actions.Count; i++)
            clone.actions.Add(actions[i] != null ? actions[i].Editor_Clone() : null);

        return clone;
    }

    public StoryCondition Editor_AddCondition(StoryConditionKind kind)
    {
        StoryCondition condition = StoryCondition.Editor_Create(kind);
        conditions.Add(condition);
        return condition;
    }

    public void Editor_RemoveConditionAt(int index)
    {
        if (index >= 0 && index < conditions.Count)
            conditions.RemoveAt(index);
    }

    public bool Editor_MoveCondition(int index, int offset)
    {
        return Editor_MoveListItem(conditions, index, offset);
    }

    public StoryAction Editor_AddAction(StoryActionKind kind)
    {
        StoryAction action = StoryAction.Editor_Create(kind);
        actions.Add(action);
        return action;
    }

    public StoryAction Editor_InsertAction(int index, StoryActionKind kind)
    {
        StoryAction action = StoryAction.Editor_Create(kind);
        Editor_InsertActionObject(index, action);
        return action;
    }

    public void Editor_InsertActionObject(int index, StoryAction action)
    {
        if (action == null)
            return;

        index = Mathf.Clamp(index, 0, actions.Count);
        actions.Insert(index, action);
    }

    public StoryAction Editor_DuplicateActionAt(int index)
    {
        if (index < 0 || index >= actions.Count || actions[index] == null)
            return null;

        StoryAction clone = actions[index].Editor_Clone();
        actions.Insert(index + 1, clone);
        return clone;
    }

    public void Editor_RemoveActionAt(int index)
    {
        if (index >= 0 && index < actions.Count)
            actions.RemoveAt(index);
    }

    public StoryAction Editor_ExtractActionAt(int index)
    {
        if (index < 0 || index >= actions.Count)
            return null;

        StoryAction action = actions[index];
        actions.RemoveAt(index);
        return action;
    }

    public int Editor_IndexOfAction(StoryAction action)
    {
        return actions.IndexOf(action);
    }

    public bool Editor_MoveAction(int index, int offset)
    {
        return Editor_MoveListItem(actions, index, offset);
    }

    private static bool Editor_MoveListItem<T>(List<T> list, int index, int offset)
    {
        if (list == null || index < 0 || index >= list.Count || offset == 0)
            return false;

        int targetIndex = Mathf.Clamp(index + offset, 0, list.Count - 1);
        if (targetIndex == index)
            return false;

        T item = list[index];
        list.RemoveAt(index);
        list.Insert(targetIndex, item);
        return true;
    }
#endif
}

[Serializable]
public sealed class StoryCondition
{
    [SerializeField] private StoryConditionKind kind;
    [SerializeField] private StoryFlagSO flag;
    [SerializeField] private bool expectedValue = true;
    [SerializeField] private string subjectKey;

    public StoryConditionKind Kind => kind;
    public StoryFlagSO Flag => flag;
    public bool ExpectedValue => expectedValue;
    public string SubjectKey => subjectKey;

    public bool IsMet(StoryEvent storyEvent, StoryFlagStore flagStore)
    {
        switch (kind)
        {
            case StoryConditionKind.Flag:
                return flagStore != null && flagStore.IsFlagSet(flag) == expectedValue;

            case StoryConditionKind.SubjectEquals:
                bool subjectMatches = string.Equals(
                    StoryEventBus.NormalizeKey(subjectKey),
                    storyEvent.SubjectKey,
                    StringComparison.Ordinal);
                return subjectMatches == expectedValue;

            default:
                return false;
        }
    }

#if UNITY_EDITOR
    public static StoryCondition Editor_Create(StoryConditionKind conditionKind)
    {
        return new StoryCondition
        {
            kind = conditionKind
        };
    }

    public StoryCondition Editor_Clone()
    {
        return new StoryCondition
        {
            kind = kind,
            flag = flag,
            expectedValue = expectedValue,
            subjectKey = subjectKey
        };
    }

    public void Editor_SetKind(StoryConditionKind conditionKind)
    {
        kind = conditionKind;
    }
#endif
}

[Serializable]
public sealed class StoryAction
{
    [SerializeField] private StoryActionKind kind;
    [SerializeField, Min(0f)] private float delayBefore;

    [Header("Monologue")]
    [TextArea(2, 4)]
    [SerializeField] private string monologueText;
    [SerializeField, Min(0f)] private float monologueVisibleSeconds = 3f;

    [Header("Package")]
    [SerializeField] private PackageDefinitionSO package;
    [SerializeField] private string spawnPointId;

    [Header("Flag")]
    [SerializeField] private StoryFlagSO flag;
    [SerializeField] private bool flagValue = true;

    [Header("Story Event")]
    [SerializeField] private string storyEventId;
    [SerializeField] private StoryEventSO storyEvent;
    [SerializeField] private string subjectKey;

    [Header("Alert")]
    [SerializeField] private Sprite alertIcon;
    [TextArea(2, 4)]
    [SerializeField] private string alertText;
    [SerializeField, Min(0f)] private float alertVisibleSeconds;

    [Header("Delay")]
    [SerializeField, Min(0f)] private float delaySeconds = 1f;

    [Header("Chat")]
    [SerializeField] private ChatScenarioSO chatScenario;

    [Header("Delivery")]
    [SerializeField] private DeliveryItemDefinitionSO deliveryItem;

    [Header("Visitor")]
    [SerializeField] private VisitorVisitDefinitionSO visitorVisit;
    [SerializeField] private string visitorCodename;
    [SerializeField] private VisitorDialogueSequenceSO visitorDialogueSequence;

    [Header("Ending")]
    [SerializeField] private string endingSignalId;
    [TextArea(2, 5)]
    [SerializeField] private string endingLogMessage;

    public StoryActionKind Kind => kind;
    public float DelayBefore => Mathf.Max(0f, delayBefore);
    public string MonologueText => monologueText;
    public float MonologueVisibleSeconds => Mathf.Max(0f, monologueVisibleSeconds);
    public PackageDefinitionSO Package => package;
    public string SpawnPointId => spawnPointId;
    public StoryFlagSO Flag => flag;
    public bool FlagValue => flagValue;
    public bool HasExplicitStoryEventId => !string.IsNullOrWhiteSpace(storyEventId);
    public string StoryEventId => !string.IsNullOrWhiteSpace(storyEventId)
        ? storyEventId.Trim()
        : storyEvent != null ? storyEvent.Id : string.Empty;
    public StoryEventSO StoryEvent => storyEvent;
    public string SubjectKey => subjectKey;
    public Sprite AlertIcon => alertIcon;
    public string AlertText => alertText;
    public float AlertVisibleSeconds => Mathf.Max(0f, alertVisibleSeconds);
    public float DelaySeconds => Mathf.Max(0f, delaySeconds);
    public ChatScenarioSO ChatScenario => chatScenario;
    public DeliveryItemDefinitionSO DeliveryItem => deliveryItem;
    public VisitorVisitDefinitionSO VisitorVisit => visitorVisit;
    public string VisitorCodename => visitorCodename;
    public VisitorDialogueSequenceSO VisitorDialogueSequence => visitorDialogueSequence;
    public string EndingSignalId => endingSignalId?.Trim() ?? string.Empty;
    public string EndingLogMessage => endingLogMessage ?? string.Empty;

#if UNITY_EDITOR
    public static StoryAction Editor_Create(StoryActionKind actionKind)
    {
        StoryAction action = new StoryAction
        {
            kind = actionKind
        };

        if (actionKind == StoryActionKind.ShowMonologue)
            action.monologueVisibleSeconds = 3f;

        if (actionKind == StoryActionKind.ShowAlert)
            action.alertVisibleSeconds = 3f;

        return action;
    }

    public StoryAction Editor_Clone()
    {
        return new StoryAction
        {
            kind = kind,
            delayBefore = delayBefore,
            monologueText = monologueText,
            monologueVisibleSeconds = monologueVisibleSeconds,
            package = package,
            spawnPointId = spawnPointId,
            flag = flag,
            flagValue = flagValue,
            storyEventId = storyEventId,
            storyEvent = storyEvent,
            subjectKey = subjectKey,
            alertIcon = alertIcon,
            alertText = alertText,
            alertVisibleSeconds = alertVisibleSeconds,
            delaySeconds = delaySeconds,
            chatScenario = chatScenario,
            deliveryItem = deliveryItem,
            visitorVisit = visitorVisit,
            visitorCodename = visitorCodename,
            visitorDialogueSequence = visitorDialogueSequence,
            endingSignalId = endingSignalId,
            endingLogMessage = endingLogMessage
        };
    }

    public void Editor_SetKind(StoryActionKind actionKind)
    {
        kind = actionKind;
    }

    public void Editor_SetStoryEvent(StoryEventSO value)
    {
        storyEvent = value;
    }

    public void Editor_SetStoryEventId(string value)
    {
        storyEventId = value;
    }

    public void Editor_SetFlag(StoryFlagSO value, bool nextFlagValue = true)
    {
        flag = value;
        flagValue = nextFlagValue;
    }

    public void Editor_SetChatScenario(ChatScenarioSO value)
    {
        chatScenario = value;
    }

    public void Editor_SetEnding(string signalId, string logMessage = null)
    {
        endingSignalId = signalId ?? string.Empty;
        endingLogMessage = logMessage ?? string.Empty;
    }
#endif
}
