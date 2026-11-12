using UnityEngine;

[CreateAssetMenu(menuName = "Story/Event")]
public sealed class StoryEventSO : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [TextArea(2, 4)]
    [SerializeField] private string description;

    public string Id => string.IsNullOrWhiteSpace(id) ? name : id.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName.Trim();
    public string Description => description;

#if UNITY_EDITOR
    public void Editor_Initialize(string eventId, string eventDisplayName, string eventDescription = "")
    {
        id = eventId;
        displayName = eventDisplayName;
        description = eventDescription;
    }
#endif
}
