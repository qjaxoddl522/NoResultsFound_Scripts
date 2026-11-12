using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryFlagStore : MonoBehaviour
{
    [SerializeField] private List<StoryFlagInitialValue> initialFlags = new List<StoryFlagInitialValue>();
    [SerializeField] private bool logChanges;

    private readonly Dictionary<string, bool> valuesById = new Dictionary<string, bool>(StringComparer.Ordinal);

    public static StoryFlagStore Instance { get; private set; }
    public event Action<StoryFlagSO, bool> FlagChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
            Debug.LogWarning("Multiple StoryFlagStore instances exist. The latest instance will be used.", this);

        Instance = this;
        ResetToInitialFlags();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void ResetToInitialFlags()
    {
        valuesById.Clear();

        for (int i = 0; i < initialFlags.Count; i++)
        {
            StoryFlagInitialValue initialFlag = initialFlags[i];
            if (initialFlag != null && initialFlag.Flag != null)
                SetFlag(initialFlag.Flag, initialFlag.Value, false);
        }
    }

    public bool IsFlagSet(StoryFlagSO flag)
    {
        return flag != null && IsFlagSet(flag.Id);
    }

    public bool IsFlagSet(string flagId)
    {
        string normalizedId = StoryEventBus.NormalizeKey(flagId);
        return !string.IsNullOrEmpty(normalizedId)
            && valuesById.TryGetValue(normalizedId, out bool value)
            && value;
    }

    public void SetFlag(StoryFlagSO flag, bool value)
    {
        SetFlag(flag, value, true);
    }

    public void SetFlag(StoryFlagSO flag, bool value, bool notify)
    {
        if (flag == null)
            return;

        string normalizedId = StoryEventBus.NormalizeKey(flag.Id);
        if (string.IsNullOrEmpty(normalizedId))
            return;

        bool changed = !valuesById.TryGetValue(normalizedId, out bool previousValue) || previousValue != value;
        valuesById[normalizedId] = value;

        if (logChanges && changed)
            Debug.Log($"Story flag '{flag.Id}' set to {value}.", this);

        if (notify && changed)
            FlagChanged?.Invoke(flag, value);
    }

    public IReadOnlyDictionary<string, bool> Snapshot()
    {
        return valuesById;
    }

    public StoryFlagStoreSnapshot ExportSnapshot()
    {
        StoryFlagStoreSnapshot snapshot = new StoryFlagStoreSnapshot();
        foreach (KeyValuePair<string, bool> pair in valuesById)
        {
            snapshot.flags.Add(new StoryFlagValueSnapshot
            {
                flagId = pair.Key,
                value = pair.Value
            });
        }

        return snapshot;
    }

    public void ImportSnapshot(StoryFlagStoreSnapshot snapshot)
    {
        valuesById.Clear();

        if (snapshot == null || snapshot.flags == null)
            return;

        for (int i = 0; i < snapshot.flags.Count; i++)
        {
            StoryFlagValueSnapshot flag = snapshot.flags[i];
            string normalizedId = StoryEventBus.NormalizeKey(flag != null ? flag.flagId : null);
            if (!string.IsNullOrEmpty(normalizedId))
                valuesById[normalizedId] = flag.value;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }
}

[Serializable]
public sealed class StoryFlagInitialValue
{
    [SerializeField] private StoryFlagSO flag;
    [SerializeField] private bool value = true;

    public StoryFlagSO Flag => flag;
    public bool Value => value;
}
