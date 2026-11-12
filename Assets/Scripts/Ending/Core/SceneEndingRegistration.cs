using System;
using UnityEngine;

[Serializable]
public sealed class SceneEndingRegistration
{
    [SerializeField] private int endingNumber;
    [SerializeField] private string triggerSignalId;
    [SerializeField] private EndingSequenceBehaviour sequence;
    [SerializeField] private bool allowRepeat;

    public int EndingNumber => endingNumber;
    public string TriggerSignalId => triggerSignalId;
    public EndingSequenceBehaviour Sequence => sequence;
    public bool AllowRepeat => allowRepeat;

    public bool MatchesSignal(string signalId)
    {
        return !string.IsNullOrWhiteSpace(triggerSignalId)
            && string.Equals(triggerSignalId.Trim(), signalId?.Trim(), StringComparison.Ordinal);
    }
}
