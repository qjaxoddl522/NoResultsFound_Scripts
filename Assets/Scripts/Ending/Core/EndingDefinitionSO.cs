using UnityEngine;

[CreateAssetMenu(menuName = "Ending/Ending Definition")]
public sealed class EndingDefinitionSO : ScriptableObject
{
    [SerializeField] private int endingNumber;
    [SerializeField] private string triggerSignalId;
    [SerializeField] private string spawnRootId;
    [SerializeField] private GameObject endingPrefab;
    [SerializeField] private bool allowRepeat;

    public int EndingNumber => endingNumber;
    public string TriggerSignalId => triggerSignalId;
    public string SpawnRootId => spawnRootId;
    public GameObject EndingPrefab => endingPrefab;
    public bool AllowRepeat => allowRepeat;

    public bool MatchesSignal(string signalId)
    {
        return !string.IsNullOrWhiteSpace(triggerSignalId)
            && string.Equals(triggerSignalId.Trim(), signalId?.Trim(), System.StringComparison.Ordinal);
    }
}
