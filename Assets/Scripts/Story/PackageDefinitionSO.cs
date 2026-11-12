using UnityEngine;

[CreateAssetMenu(menuName = "Story/Package Definition")]
public sealed class PackageDefinitionSO : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [SerializeField] private GameObject packagePrefab;
    [SerializeField] private StoryEventSO openedEvent;
    [SerializeField] private string openedEventId;

    public string Id => string.IsNullOrWhiteSpace(id) ? name : id.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName.Trim();
    public GameObject PackagePrefab => packagePrefab;
    public StoryEventSO OpenedEvent => openedEvent;
    public bool HasExplicitOpenedEventId => !string.IsNullOrWhiteSpace(openedEventId);
    public string OpenedEventId => !string.IsNullOrWhiteSpace(openedEventId)
        ? openedEventId.Trim()
        : openedEvent != null ? openedEvent.Id : string.Empty;
}
