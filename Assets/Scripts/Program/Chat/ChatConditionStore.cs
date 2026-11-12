using System;
using System.Collections.Generic;
using UnityEngine;

public class ChatConditionStore : MonoBehaviour, IChatConditionProvider
{
    [SerializeField] private List<ChatConditionValue> initialConditions = new List<ChatConditionValue>();
    [SerializeField] private bool queryStoryFlags = true;
    [SerializeField] private StoryFlagStore storyFlagStore;

    private readonly Dictionary<string, bool> conditions = new Dictionary<string, bool>();

    private void Awake()
    {
        conditions.Clear();

        for (int i = 0; i < initialConditions.Count; i++)
            SetCondition(initialConditions[i].Key, initialConditions[i].Value);

        ResolveStoryFlagStore();
    }

    public bool IsConditionMet(string conditionKey)
    {
        if (string.IsNullOrWhiteSpace(conditionKey))
            return false;

        if (RansomwareRuntime.IsConditionMet(conditionKey))
            return true;

        if (conditions.TryGetValue(conditionKey, out bool value) && value)
            return true;

        ResolveStoryFlagStore();
        return queryStoryFlags && storyFlagStore != null && storyFlagStore.IsFlagSet(conditionKey);
    }

    public void SetCondition(string conditionKey, bool value)
    {
        if (string.IsNullOrWhiteSpace(conditionKey))
            return;

        conditions[conditionKey] = value;
    }

    private void ResolveStoryFlagStore()
    {
        if (!queryStoryFlags || storyFlagStore != null)
            return;

        storyFlagStore = StoryFlagStore.Instance != null
            ? StoryFlagStore.Instance
            : FindFirstObjectByType<StoryFlagStore>(FindObjectsInactive.Include);
    }
}

[Serializable]
public class ChatConditionValue
{
    [SerializeField] private string key;
    [SerializeField] private bool value = true;

    public string Key => key;
    public bool Value => value;
}
