using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public sealed class ChatChoiceEndingSignalEmitter : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ChatScenarioSession chatSession;
    [SerializeField] private bool includeChildSessions = true;

    [Header("Routes")]
    [SerializeField] private ChatChoiceEndingRoute[] routes = Array.Empty<ChatChoiceEndingRoute>();
    [SerializeField] private bool fireOnce = true;

    [Header("Events")]
    [SerializeField] private UnityEvent signalRaised = new UnityEvent();

    private readonly List<ChatScenarioSession> subscribedSessions = new List<ChatScenarioSession>();
    private readonly HashSet<string> firedSignalIds = new HashSet<string>();

    public bool HasFired => firedSignalIds.Count > 0;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        RefreshSubscriptions();
    }

    private void OnDisable()
    {
        UnsubscribeAll();
    }

    private void Update()
    {
        if (includeChildSessions)
        {
            RefreshSubscriptions();
        }
    }

    public void ResetProgress()
    {
        firedSignalIds.Clear();
    }

    private void HandleChoiceSelected(ChatChoice choice)
    {
        ChatChoiceEndingRoute route = FindRoute(choice);
        if (route == null)
        {
            return;
        }

        RaiseSignal(route.SignalId);
    }

    private ChatChoiceEndingRoute FindRoute(ChatChoice choice)
    {
        if (choice == null || string.IsNullOrWhiteSpace(choice.ChoiceId))
        {
            return null;
        }

        for (int i = 0; i < routes.Length; i++)
        {
            ChatChoiceEndingRoute route = routes[i];
            if (route != null && route.MatchesChoiceId(choice.ChoiceId))
            {
                return route;
            }
        }

        return null;
    }

    private void RaiseSignal(string signalId)
    {
        string normalizedSignalId = Normalize(signalId);
        if (string.IsNullOrEmpty(normalizedSignalId))
        {
            return;
        }

        if (fireOnce && firedSignalIds.Contains(normalizedSignalId))
        {
            return;
        }

        firedSignalIds.Add(normalizedSignalId);
        EndingSignalBus.Raise(normalizedSignalId);
        signalRaised.Invoke();
    }

    private void ResolveReferences()
    {
        if (chatSession == null)
        {
            chatSession = GetComponent<ChatScenarioSession>();
        }

        if (chatSession == null)
        {
            chatSession = GetComponentInParent<ChatScenarioSession>();
        }
    }

    private void RefreshSubscriptions()
    {
        ResolveReferences();

        if (chatSession != null)
        {
            Subscribe(chatSession);
        }

        if (!includeChildSessions)
        {
            return;
        }

        ChatScenarioSession[] childSessions = GetComponentsInChildren<ChatScenarioSession>(true);
        for (int i = 0; i < childSessions.Length; i++)
        {
            Subscribe(childSessions[i]);
        }
    }

    private void Subscribe(ChatScenarioSession session)
    {
        if (session == null || subscribedSessions.Contains(session))
        {
            return;
        }

        session.ChoiceSelected -= HandleChoiceSelected;
        session.ChoiceSelected += HandleChoiceSelected;
        subscribedSessions.Add(session);
    }

    private void UnsubscribeAll()
    {
        for (int i = 0; i < subscribedSessions.Count; i++)
        {
            if (subscribedSessions[i] != null)
            {
                subscribedSessions[i].ChoiceSelected -= HandleChoiceSelected;
            }
        }

        subscribedSessions.Clear();
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}

[Serializable]
public sealed class ChatChoiceEndingRoute
{
    [SerializeField] private string choiceId;
    [SerializeField] private string signalId;

    public string ChoiceId => choiceId;
    public string SignalId => signalId;

    public bool MatchesChoiceId(string targetChoiceId)
    {
        return !string.IsNullOrWhiteSpace(choiceId)
            && string.Equals(choiceId.Trim(), targetChoiceId?.Trim(), StringComparison.Ordinal);
    }
}
