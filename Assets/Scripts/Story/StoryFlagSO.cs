using UnityEngine;

[CreateAssetMenu(menuName = "Story/Flag")]
public sealed class StoryFlagSO : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [TextArea(2, 4)]
    [SerializeField] private string description;

    public string Id => string.IsNullOrWhiteSpace(id) ? name : id.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName.Trim();
    public string Description => description;

#if UNITY_EDITOR
    public void Editor_Configure(string flagId, string flagDisplayName, string flagDescription)
    {
        id = flagId?.Trim() ?? string.Empty;
        displayName = flagDisplayName ?? string.Empty;
        description = flagDescription ?? string.Empty;
    }
#endif
}
