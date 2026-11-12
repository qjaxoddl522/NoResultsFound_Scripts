using System.Collections.Generic;
using UnityEngine;

public sealed class ChatScenarioStartEmitter : MonoBehaviour
{
    [SerializeField] private List<ChatScenarioSO> scenarios = new List<ChatScenarioSO>();
    [SerializeField] private bool requestOnStart;

    private void Start()
    {
        if (requestOnStart)
            RequestStartAll();
    }

    public void RequestStart(ChatScenarioSO scenario)
    {
        ChatScenarioStartBus.RequestStart(scenario);
    }

    public void RequestStartAll()
    {
        ChatScenarioStartBus.RequestStartMany(scenarios);
    }
}
