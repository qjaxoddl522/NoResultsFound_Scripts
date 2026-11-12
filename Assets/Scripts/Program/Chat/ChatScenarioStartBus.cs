using System;
using System.Collections.Generic;
using UnityEngine;

public static class ChatScenarioStartBus
{
    private static readonly List<ChatScenarioSO> pendingRequests = new List<ChatScenarioSO>();
    private static readonly List<ChatScenarioSO> pendingInputGateRequests = new List<ChatScenarioSO>();

    public static event Action<ChatScenarioSO> ScenarioStartRequested;
    public static event Action<ChatScenarioSO> ScenarioInputGateStartRequested;
    public static event Action<IReadOnlyList<ChatScenarioSO>> ScenarioBatchStartRequested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        ScenarioStartRequested = null;
        ScenarioInputGateStartRequested = null;
        ScenarioBatchStartRequested = null;
        pendingRequests.Clear();
        pendingInputGateRequests.Clear();
    }

    public static void RequestStart(ChatScenarioSO scenario)
    {
        if (scenario == null)
            return;

        if (!HasListeners())
        {
            pendingRequests.Add(scenario);
            return;
        }

        ScenarioStartRequested?.Invoke(scenario);
    }

    public static void RequestStartAtNextInput(ChatScenarioSO scenario)
    {
        if (scenario == null)
            return;

        if (!HasListeners())
        {
            pendingInputGateRequests.Add(scenario);
            return;
        }

        ScenarioInputGateStartRequested?.Invoke(scenario);
    }

    public static void RequestStartMany(IEnumerable<ChatScenarioSO> scenarios)
    {
        if (scenarios == null)
            return;

        List<ChatScenarioSO> validScenarios = new List<ChatScenarioSO>();
        foreach (ChatScenarioSO scenario in scenarios)
        {
            if (scenario != null)
                validScenarios.Add(scenario);
        }

        if (validScenarios.Count <= 0)
            return;

        if (!HasListeners())
        {
            pendingRequests.AddRange(validScenarios);
            return;
        }

        ScenarioBatchStartRequested?.Invoke(validScenarios);
    }

    public static IReadOnlyList<ChatScenarioSO> ConsumePendingRequests()
    {
        if (pendingRequests.Count <= 0)
            return Array.Empty<ChatScenarioSO>();

        List<ChatScenarioSO> requests = new List<ChatScenarioSO>(pendingRequests);
        pendingRequests.Clear();
        return requests;
    }

    public static IReadOnlyList<ChatScenarioSO> ConsumePendingInputGateRequests()
    {
        if (pendingInputGateRequests.Count <= 0)
            return Array.Empty<ChatScenarioSO>();

        List<ChatScenarioSO> requests = new List<ChatScenarioSO>(pendingInputGateRequests);
        pendingInputGateRequests.Clear();
        return requests;
    }

    public static ChatScenarioStartQueueSnapshot ExportSnapshot()
    {
        ChatScenarioStartQueueSnapshot snapshot = new ChatScenarioStartQueueSnapshot();
        AppendIds(pendingRequests, snapshot.pendingScenarioIds);
        AppendIds(pendingInputGateRequests, snapshot.pendingInputGateScenarioIds);
        return snapshot;
    }

    public static void ImportSnapshot(ChatScenarioStartQueueSnapshot snapshot)
    {
        pendingRequests.Clear();
        pendingInputGateRequests.Clear();

        if (snapshot == null)
            return;

        AppendScenarios(snapshot.pendingScenarioIds, pendingRequests);
        AppendScenarios(snapshot.pendingInputGateScenarioIds, pendingInputGateRequests);
    }

    public static void ClearPendingRequests()
    {
        pendingRequests.Clear();
        pendingInputGateRequests.Clear();
    }

    private static void AppendIds(List<ChatScenarioSO> scenarios, List<string> ids)
    {
        for (int i = 0; i < scenarios.Count; i++)
        {
            ChatScenarioSO scenario = scenarios[i];
            if (scenario != null && !string.IsNullOrEmpty(scenario.SaveId))
                ids.Add(scenario.SaveId);
        }
    }

    private static void AppendScenarios(List<string> ids, List<ChatScenarioSO> scenarios)
    {
        if (ids == null)
            return;

        for (int i = 0; i < ids.Count; i++)
        {
            ChatScenarioSO scenario = ChatScenarioSO.FindBySaveId(ids[i]);
            if (scenario != null)
                scenarios.Add(scenario);
            else if (!string.IsNullOrWhiteSpace(ids[i]))
                Debug.LogWarning($"Pending chat scenario '{ids[i]}' could not be resolved while loading.");
        }
    }

    private static bool HasListeners()
    {
        return ScenarioStartRequested != null
            || ScenarioInputGateStartRequested != null
            || ScenarioBatchStartRequested != null;
    }
}
