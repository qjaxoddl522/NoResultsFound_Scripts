using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryChatBridge : MonoBehaviour
{
    private const string ScenarioStartedEventId = "chat.scenario.started";
    private const string ChoiceSelectedEventId = "chat.choice.selected";
    private const string ChoiceResponseCompletedEventId = "chat.choice.response_completed";
    private const string BranchResponseCompletedEventId = "chat.branch.response_completed";
    private const string EndNodeReachedEventId = "chat.end_node.reached";
    private const string ScenarioCompletedEventId = "chat.scenario.completed";

    [SerializeField] private List<ChatScenarioSession> sessions = new List<ChatScenarioSession>();
    [SerializeField] private bool autoFindSessions = true;
    [SerializeField] private bool raiseEndNodeActionIdAsEvent = true;

    private readonly List<ChatScenarioSession> subscribedSessions = new List<ChatScenarioSession>();

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    public void Subscribe()
    {
        Unsubscribe();
        ResolveLocalSessions();

        if (autoFindSessions)
        {
            ChatScenarioSession[] foundSessions = FindObjectsByType<ChatScenarioSession>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            for (int i = 0; i < foundSessions.Length; i++)
                AddSessionIfMissing(foundSessions[i]);
        }

        for (int i = 0; i < sessions.Count; i++)
            SubscribeSession(sessions[i]);
    }

    public void RegisterSession(ChatScenarioSession session)
    {
        AddSessionIfMissing(session);
        SubscribeSession(session);
    }

    private void Unsubscribe()
    {
        for (int i = 0; i < subscribedSessions.Count; i++)
        {
            ChatScenarioSession session = subscribedSessions[i];
            if (session == null)
                continue;

            session.ScenarioStarted -= HandleScenarioStarted;
            session.ChoiceSelected -= HandleChoiceSelected;
            session.ChoiceResponseCompleted -= HandleChoiceResponseCompleted;
            session.BranchResponseCompleted -= HandleBranchResponseCompleted;
            session.EndNodeReached -= HandleEndNodeReached;
            session.ScenarioCompleted -= HandleScenarioCompleted;
        }

        subscribedSessions.Clear();
    }

    private void AddSessionIfMissing(ChatScenarioSession session)
    {
        if (session != null && !sessions.Contains(session))
            sessions.Add(session);
    }

    private void SubscribeSession(ChatScenarioSession session)
    {
        if (session == null || subscribedSessions.Contains(session))
            return;

        session.ScenarioStarted += HandleScenarioStarted;
        session.ChoiceSelected += HandleChoiceSelected;
        session.ChoiceResponseCompleted += HandleChoiceResponseCompleted;
        session.BranchResponseCompleted += HandleBranchResponseCompleted;
        session.EndNodeReached += HandleEndNodeReached;
        session.ScenarioCompleted += HandleScenarioCompleted;
        subscribedSessions.Add(session);
    }

    private void OnTransformChildrenChanged()
    {
        if (!isActiveAndEnabled)
            return;

        ResolveLocalSessions();

        for (int i = 0; i < sessions.Count; i++)
            SubscribeSession(sessions[i]);
    }

    private void ResolveLocalSessions()
    {
        AddSessionIfMissing(GetComponent<ChatScenarioSession>());
        AddSessionIfMissing(GetComponentInParent<ChatScenarioSession>());

        ChatScenarioSession[] childSessions = GetComponentsInChildren<ChatScenarioSession>(true);
        for (int i = 0; i < childSessions.Length; i++)
            AddSessionIfMissing(childSessions[i]);
    }

    private void HandleScenarioStarted(ChatScenarioSO scenario)
    {
        StoryEventBus.Raise(ScenarioStartedEventId, scenario != null ? scenario.ScenarioId : string.Empty, this);
    }

    private void HandleChoiceSelected(ChatChoice choice)
    {
        StoryEventBus.Raise(ChoiceSelectedEventId, choice != null ? choice.ChoiceId : string.Empty, this);
    }

    private void HandleChoiceResponseCompleted(ChatChoice choice, bool passed)
    {
        string choiceId = choice != null ? choice.ChoiceId : string.Empty;
        string subject = string.IsNullOrEmpty(choiceId)
            ? (passed ? "passed" : "failed")
            : $"{choiceId}:{(passed ? "passed" : "failed")}";
        StoryEventBus.Raise(ChoiceResponseCompletedEventId, subject, this);
    }

    private void HandleBranchResponseCompleted(ChatBranch branch, bool passed)
    {
        StoryEventBus.Raise(BranchResponseCompletedEventId, passed ? "passed" : "failed", this);
    }

    private void HandleEndNodeReached(ChatEndNode endNode)
    {
        string actionId = endNode != null ? endNode.ActionId : string.Empty;
        StoryEventBus.Raise(EndNodeReachedEventId, actionId, this);

        if (raiseEndNodeActionIdAsEvent
            && !string.IsNullOrWhiteSpace(actionId)
            && !string.Equals(
                StoryEventBus.NormalizeKey(actionId),
                StoryEventBus.NormalizeKey(EndNodeReachedEventId),
                System.StringComparison.Ordinal))
        {
            StoryEventBus.Raise(actionId, actionId, this);
        }
    }

    private void HandleScenarioCompleted(ChatScenarioSO scenario)
    {
        StoryEventBus.Raise(ScenarioCompletedEventId, scenario != null ? scenario.ScenarioId : string.Empty, this);
    }
}
