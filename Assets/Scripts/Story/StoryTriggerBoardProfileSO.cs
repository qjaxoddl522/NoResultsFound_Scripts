using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Story/Trigger Board Profile")]
public sealed class StoryTriggerBoardProfileSO : ScriptableObject
{
    [SerializeField] private List<StoryTriggerBoardNode> nodes = new List<StoryTriggerBoardNode>();
    [SerializeField] private List<StoryTriggerBoardEdge> edges = new List<StoryTriggerBoardEdge>();

    [Header("Legacy")]
    [SerializeField] private List<StoryEventSO> triggers = new List<StoryEventSO>();
    [SerializeField] private List<StoryReactionGraphSO> graphs = new List<StoryReactionGraphSO>();
    [SerializeField] private StoryReactionGraphSO defaultGraph;

    public IReadOnlyList<StoryTriggerBoardNode> Nodes => nodes;
    public IReadOnlyList<StoryTriggerBoardEdge> Edges => edges;
    public bool HasBoardData => nodes != null && nodes.Count > 0;

    public IReadOnlyList<StoryEventSO> Triggers => triggers;
    public IReadOnlyList<StoryReactionGraphSO> Graphs => graphs;
    public StoryReactionGraphSO DefaultGraph => defaultGraph;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!HasBoardData && HasLegacyData())
            Editor_MigrateLegacyIfNeeded();
    }
#endif

    public StoryTriggerBoardNode FindNode(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId) || nodes == null)
            return null;

        for (int i = 0; i < nodes.Count; i++)
        {
            StoryTriggerBoardNode node = nodes[i];
            if (node != null && string.Equals(node.NodeId, nodeId, StringComparison.Ordinal))
                return node;
        }

        return null;
    }

    public IEnumerable<StoryTriggerBoardEdge> GetOutgoingEdges(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId) || edges == null)
            yield break;

        for (int i = 0; i < edges.Count; i++)
        {
            StoryTriggerBoardEdge edge = edges[i];
            if (edge != null && string.Equals(edge.FromNodeId, nodeId, StringComparison.Ordinal))
                yield return edge;
        }
    }

    public IEnumerable<StoryTriggerBoardEdge> GetIncomingEdges(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId) || edges == null)
            yield break;

        for (int i = 0; i < edges.Count; i++)
        {
            StoryTriggerBoardEdge edge = edges[i];
            if (edge != null && string.Equals(edge.ToNodeId, nodeId, StringComparison.Ordinal))
                yield return edge;
        }
    }

#if UNITY_EDITOR
    public List<StoryTriggerBoardNode> Editor_Nodes => nodes;
    public List<StoryTriggerBoardEdge> Editor_Edges => edges;
    public List<StoryEventSO> Editor_Triggers => triggers;
    public List<StoryReactionGraphSO> Editor_Graphs => graphs;
    public StoryReactionGraphSO Editor_DefaultGraph
    {
        get => defaultGraph;
        set => defaultGraph = value;
    }

    private bool HasLegacyData()
    {
        return (triggers != null && triggers.Count > 0)
            || (graphs != null && graphs.Count > 0);
    }

    public StoryTriggerBoardNode Editor_AddNode(StoryTriggerBoardNodeKind kind, Vector2 position)
    {
        StoryTriggerBoardNode node = StoryTriggerBoardNode.Editor_Create(kind, position);
        nodes.Add(node);
        return node;
    }

    public void Editor_RemoveNode(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            return;

        for (int i = nodes.Count - 1; i >= 0; i--)
        {
            StoryTriggerBoardNode node = nodes[i];
            if (node != null && string.Equals(node.NodeId, nodeId, StringComparison.Ordinal))
                nodes.RemoveAt(i);
        }

        for (int i = edges.Count - 1; i >= 0; i--)
        {
            StoryTriggerBoardEdge edge = edges[i];
            if (edge == null
                || string.Equals(edge.FromNodeId, nodeId, StringComparison.Ordinal)
                || string.Equals(edge.ToNodeId, nodeId, StringComparison.Ordinal))
            {
                edges.RemoveAt(i);
            }
        }
    }

    public bool Editor_AddEdge(string fromNodeId, string toNodeId, StoryTriggerBoardEdgeKind kind)
    {
        if (string.IsNullOrWhiteSpace(fromNodeId)
            || string.IsNullOrWhiteSpace(toNodeId)
            || string.Equals(fromNodeId, toNodeId, StringComparison.Ordinal))
        {
            return false;
        }

        StoryTriggerBoardNode from = FindNode(fromNodeId);
        StoryTriggerBoardNode to = FindNode(toNodeId);
        if (!StoryTriggerBoardRules.IsConnectionAllowed(from, to, kind))
            return false;

        for (int i = edges.Count - 1; i >= 0; i--)
        {
            StoryTriggerBoardEdge edge = edges[i];
            if (edge == null)
            {
                edges.RemoveAt(i);
                continue;
            }

            bool duplicate = string.Equals(edge.FromNodeId, fromNodeId, StringComparison.Ordinal)
                && string.Equals(edge.ToNodeId, toNodeId, StringComparison.Ordinal)
                && edge.Kind == kind;

            bool replaceExecutionOutput = kind == StoryTriggerBoardEdgeKind.ActionToAction
                && edge.Kind == StoryTriggerBoardEdgeKind.ActionToAction
                && string.Equals(edge.FromNodeId, fromNodeId, StringComparison.Ordinal);

            if (duplicate || replaceExecutionOutput)
                edges.RemoveAt(i);
        }

        edges.Add(new StoryTriggerBoardEdge(fromNodeId, toNodeId, kind));
        return true;
    }

    public bool Editor_RemoveEdge(string fromNodeId, string toNodeId, StoryTriggerBoardEdgeKind kind)
    {
        bool removed = false;
        for (int i = edges.Count - 1; i >= 0; i--)
        {
            StoryTriggerBoardEdge edge = edges[i];
            if (edge != null
                && edge.Kind == kind
                && string.Equals(edge.FromNodeId, fromNodeId, StringComparison.Ordinal)
                && string.Equals(edge.ToNodeId, toNodeId, StringComparison.Ordinal))
            {
                edges.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
    }

    public void Editor_MigrateLegacyIfNeeded()
    {
        if (HasBoardData)
            return;

        Dictionary<StoryEventSO, StoryTriggerBoardNode> triggerNodesByAsset =
            new Dictionary<StoryEventSO, StoryTriggerBoardNode>();

        for (int i = 0; i < triggers.Count; i++)
        {
            StoryEventSO trigger = triggers[i];
            if (trigger == null || triggerNodesByAsset.ContainsKey(trigger))
                continue;

            StoryTriggerBoardNode triggerNode = Editor_AddNode(
                StoryTriggerBoardNodeKind.Trigger,
                new Vector2(i * 380f, 0f));
            triggerNode.Editor_SetTriggerData(trigger.Id, trigger.DisplayName, trigger.Description);
            triggerNodesByAsset.Add(trigger, triggerNode);
        }

        int detachedRuleIndex = 0;
        for (int graphIndex = 0; graphIndex < graphs.Count; graphIndex++)
        {
            StoryReactionGraphSO graph = graphs[graphIndex];
            if (graph == null)
                continue;

            IReadOnlyList<StoryReactionRule> rules = graph.Rules;
            for (int ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
            {
                StoryReactionRule legacyRule = rules[ruleIndex];
                if (legacyRule == null)
                    continue;

                StoryTriggerBoardNode ruleNode = Editor_AddNode(
                    StoryTriggerBoardNodeKind.Rule,
                    legacyRule.EditorPosition);
                ruleNode.Editor_CopyRuleDataFrom(legacyRule);

                if (legacyRule.TriggerEvent != null)
                {
                    if (!triggerNodesByAsset.TryGetValue(legacyRule.TriggerEvent, out StoryTriggerBoardNode triggerNode))
                    {
                        triggerNode = Editor_AddNode(
                            StoryTriggerBoardNodeKind.Trigger,
                            legacyRule.EditorPosition + new Vector2(-360f, 0f));
                        triggerNode.Editor_SetTriggerData(
                            legacyRule.TriggerEvent.Id,
                            legacyRule.TriggerEvent.DisplayName,
                            legacyRule.TriggerEvent.Description);
                        triggerNodesByAsset.Add(legacyRule.TriggerEvent, triggerNode);
                    }

                    Editor_AddEdge(triggerNode.NodeId, ruleNode.NodeId, StoryTriggerBoardEdgeKind.TriggerToRule);
                }
                else
                {
                    ruleNode.EditorPosition += new Vector2(0f, detachedRuleIndex * 80f);
                    detachedRuleIndex++;
                }

                for (int conditionIndex = 0; conditionIndex < legacyRule.Conditions.Count; conditionIndex++)
                {
                    StoryCondition condition = legacyRule.Conditions[conditionIndex];
                    StoryTriggerBoardNode conditionNode = Editor_AddNode(
                        StoryTriggerBoardNodeKind.Condition,
                        ruleNode.EditorPosition + new Vector2(320f, conditionIndex * 120f));
                    conditionNode.Editor_SetCondition(
                        condition != null ? condition.Editor_Clone() : StoryCondition.Editor_Create(StoryConditionKind.Flag));
                    Editor_AddEdge(ruleNode.NodeId, conditionNode.NodeId, StoryTriggerBoardEdgeKind.RuleToCondition);
                }

                StoryTriggerBoardNode previousActionNode = null;
                for (int actionIndex = 0; actionIndex < legacyRule.Actions.Count; actionIndex++)
                {
                    StoryAction action = legacyRule.Actions[actionIndex];
                    StoryTriggerBoardNode actionNode = Editor_AddNode(
                        StoryTriggerBoardNodeKind.Action,
                        ruleNode.EditorPosition + new Vector2(0f, 180f + actionIndex * 150f));
                    actionNode.Editor_SetAction(
                        action != null ? action.Editor_Clone() : StoryAction.Editor_Create(StoryActionKind.ShowMonologue));

                    if (actionIndex == 0)
                        Editor_AddEdge(ruleNode.NodeId, actionNode.NodeId, StoryTriggerBoardEdgeKind.RuleToAction);
                    else if (previousActionNode != null)
                        Editor_AddEdge(previousActionNode.NodeId, actionNode.NodeId, StoryTriggerBoardEdgeKind.ActionToAction);

                    previousActionNode = actionNode;
                }
            }
        }
    }

    public void Editor_AddTrigger(StoryEventSO trigger)
    {
        if (trigger == null || triggers.Contains(trigger))
            return;

        triggers.Add(trigger);
    }

    public void Editor_RemoveTrigger(StoryEventSO trigger)
    {
        if (trigger != null)
            triggers.Remove(trigger);
    }

    public bool Editor_MoveTrigger(StoryEventSO trigger, int offset) => false;
    public bool Editor_MoveTriggerAfter(StoryEventSO movingTrigger, StoryEventSO previousTrigger) => false;

    public void Editor_AddGraph(StoryReactionGraphSO graph)
    {
        if (graph == null || graphs.Contains(graph))
            return;

        graphs.Add(graph);
        if (defaultGraph == null)
            defaultGraph = graph;
    }

    public void Editor_RemoveGraph(StoryReactionGraphSO graph)
    {
        if (graph == null)
            return;

        graphs.Remove(graph);
        if (defaultGraph == graph)
            defaultGraph = graphs.Count > 0 ? graphs[0] : null;
    }

    public void Editor_SetDefaultGraph(StoryReactionGraphSO graph)
    {
        defaultGraph = graph;
        if (graph != null && !graphs.Contains(graph))
            graphs.Add(graph);
    }
#endif
}

public enum StoryTriggerBoardNodeKind
{
    Trigger = 0,
    Rule = 1,
    Condition = 2,
    Action = 3
}

public enum StoryTriggerBoardEdgeKind
{
    TriggerToRule = 0,
    RuleToCondition = 1,
    RuleToAction = 2,
    ActionToAction = 3
}

[Serializable]
public sealed class StoryTriggerBoardNode
{
    [SerializeField] private string nodeId;
    [SerializeField] private StoryTriggerBoardNodeKind kind;
    [SerializeField] private string displayName;
    [SerializeField] private Vector2 editorPosition;

    [Header("Trigger")]
    [SerializeField] private string eventId;
    [TextArea(2, 4)]
    [SerializeField] private string description;

    [Header("Rule")]
    [SerializeField] private string subjectFilter;
    [SerializeField] private int priority;
    [SerializeField] private StoryReactionRepeatPolicy repeatPolicy = StoryReactionRepeatPolicy.Always;
    [SerializeField, Min(1)] private int maxCount = 1;
    [SerializeField, Min(0f)] private float cooldownSeconds = 1f;

    [Header("Condition")]
    [SerializeField] private StoryCondition condition = new StoryCondition();

    [Header("Action")]
    [SerializeField] private StoryAction action = new StoryAction();

    public string NodeId => nodeId;
    public StoryTriggerBoardNodeKind Kind => kind;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? GetDefaultDisplayName() : displayName.Trim();
    public Vector2 EditorPosition
    {
        get => editorPosition;
#if UNITY_EDITOR
        set => editorPosition = value;
#endif
    }
    public string EventId => eventId;
    public string Description => description;
    public string SubjectFilter => subjectFilter;
    public int Priority => priority;
    public StoryReactionRepeatPolicy RepeatPolicy => repeatPolicy;
    public int MaxCount => Mathf.Max(1, maxCount);
    public float CooldownSeconds => Mathf.Max(0f, cooldownSeconds);
    public StoryCondition Condition => condition;
    public StoryAction Action => action;

    public bool MatchesEvent(StoryEvent storyEvent)
    {
        if (kind != StoryTriggerBoardNodeKind.Trigger)
            return false;

        return string.Equals(
            StoryEventBus.NormalizeKey(eventId),
            storyEvent.EventId,
            StringComparison.Ordinal);
    }

    public bool MatchesSubject(StoryEvent storyEvent)
    {
        string normalizedSubjectFilter = StoryEventBus.NormalizeKey(subjectFilter);
        return string.IsNullOrEmpty(normalizedSubjectFilter)
            || string.Equals(normalizedSubjectFilter, storyEvent.SubjectKey, StringComparison.Ordinal);
    }

    private string GetDefaultDisplayName()
    {
        switch (kind)
        {
            case StoryTriggerBoardNodeKind.Trigger:
                return string.IsNullOrWhiteSpace(eventId) ? "Trigger" : eventId;
            case StoryTriggerBoardNodeKind.Rule:
                return "Reaction Rule";
            case StoryTriggerBoardNodeKind.Condition:
                return "Condition";
            case StoryTriggerBoardNodeKind.Action:
                return "Action";
            default:
                return "Node";
        }
    }

#if UNITY_EDITOR
    public static StoryTriggerBoardNode Editor_Create(StoryTriggerBoardNodeKind nodeKind, Vector2 position)
    {
        StoryTriggerBoardNode node = new StoryTriggerBoardNode
        {
            nodeId = Guid.NewGuid().ToString("N"),
            kind = nodeKind,
            editorPosition = position,
            maxCount = 1,
            cooldownSeconds = 1f,
            condition = StoryCondition.Editor_Create(StoryConditionKind.Flag),
            action = StoryAction.Editor_Create(StoryActionKind.ShowMonologue)
        };

        switch (nodeKind)
        {
            case StoryTriggerBoardNodeKind.Trigger:
                node.eventId = "story.event";
                node.displayName = "Story Event";
                break;
            case StoryTriggerBoardNodeKind.Rule:
                node.displayName = "Reaction Rule";
                break;
            case StoryTriggerBoardNodeKind.Condition:
                node.displayName = "Condition";
                break;
            case StoryTriggerBoardNodeKind.Action:
                node.displayName = "Action";
                break;
        }

        return node;
    }

    public StoryTriggerBoardNode Editor_CloneForClipboard(Vector2 relativePosition)
    {
        return Editor_Clone(nodeId, relativePosition);
    }

    public StoryTriggerBoardNode Editor_CloneWithNewId(Vector2 position)
    {
        return Editor_Clone(Guid.NewGuid().ToString("N"), position);
    }

    private StoryTriggerBoardNode Editor_Clone(string nextNodeId, Vector2 position)
    {
        return new StoryTriggerBoardNode
        {
            nodeId = nextNodeId,
            kind = kind,
            displayName = displayName,
            editorPosition = position,
            eventId = eventId,
            description = description,
            subjectFilter = subjectFilter,
            priority = priority,
            repeatPolicy = repeatPolicy,
            maxCount = maxCount,
            cooldownSeconds = cooldownSeconds,
            condition = condition != null ? condition.Editor_Clone() : StoryCondition.Editor_Create(StoryConditionKind.Flag),
            action = action != null ? action.Editor_Clone() : StoryAction.Editor_Create(StoryActionKind.ShowMonologue)
        };
    }

    public void Editor_SetTriggerData(string nextEventId, string nextDisplayName, string nextDescription)
    {
        eventId = nextEventId;
        displayName = nextDisplayName;
        description = nextDescription;
    }

    public void Editor_CopyRuleDataFrom(StoryReactionRule rule)
    {
        if (rule == null)
            return;

        displayName = rule.DisplayName;
        subjectFilter = rule.SubjectFilter;
        priority = rule.Priority;
        repeatPolicy = rule.RepeatPolicy;
        maxCount = rule.MaxCount;
        cooldownSeconds = rule.CooldownSeconds;
    }

    public void Editor_SetRuleData(
        string nextDisplayName,
        string nextSubjectFilter,
        int nextPriority,
        StoryReactionRepeatPolicy nextRepeatPolicy,
        int nextMaxCount = 1,
        float nextCooldownSeconds = 1f)
    {
        displayName = nextDisplayName ?? string.Empty;
        subjectFilter = nextSubjectFilter ?? string.Empty;
        priority = nextPriority;
        repeatPolicy = nextRepeatPolicy;
        maxCount = Mathf.Max(1, nextMaxCount);
        cooldownSeconds = Mathf.Max(0f, nextCooldownSeconds);
    }

    public void Editor_SetCondition(StoryCondition nextCondition)
    {
        condition = nextCondition ?? StoryCondition.Editor_Create(StoryConditionKind.Flag);
    }

    public void Editor_SetAction(StoryAction nextAction)
    {
        action = nextAction ?? StoryAction.Editor_Create(StoryActionKind.ShowMonologue);
    }
#endif
}

[Serializable]
public sealed class StoryTriggerBoardEdge
{
    [SerializeField] private string fromNodeId;
    [SerializeField] private string toNodeId;
    [SerializeField] private StoryTriggerBoardEdgeKind kind;

    public StoryTriggerBoardEdge(string fromNodeId, string toNodeId, StoryTriggerBoardEdgeKind kind)
    {
        this.fromNodeId = fromNodeId;
        this.toNodeId = toNodeId;
        this.kind = kind;
    }

    public string FromNodeId => fromNodeId;
    public string ToNodeId => toNodeId;
    public StoryTriggerBoardEdgeKind Kind => kind;
}

public static class StoryTriggerBoardRules
{
    public static bool IsExecutionEdge(StoryTriggerBoardEdgeKind kind)
    {
        return kind == StoryTriggerBoardEdgeKind.RuleToAction
            || kind == StoryTriggerBoardEdgeKind.ActionToAction;
    }

    public static bool IsConnectionAllowed(
        StoryTriggerBoardNode from,
        StoryTriggerBoardNode to,
        StoryTriggerBoardEdgeKind kind)
    {
        if (from == null || to == null || from == to)
            return false;

        switch (kind)
        {
            case StoryTriggerBoardEdgeKind.TriggerToRule:
                return from.Kind == StoryTriggerBoardNodeKind.Trigger
                    && to.Kind == StoryTriggerBoardNodeKind.Rule;

            case StoryTriggerBoardEdgeKind.RuleToCondition:
                return from.Kind == StoryTriggerBoardNodeKind.Rule
                    && to.Kind == StoryTriggerBoardNodeKind.Condition;

            case StoryTriggerBoardEdgeKind.RuleToAction:
                return from.Kind == StoryTriggerBoardNodeKind.Rule
                    && to.Kind == StoryTriggerBoardNodeKind.Action;

            case StoryTriggerBoardEdgeKind.ActionToAction:
                return from.Kind == StoryTriggerBoardNodeKind.Action
                    && to.Kind == StoryTriggerBoardNodeKind.Action;

            default:
                return false;
        }
    }
}
