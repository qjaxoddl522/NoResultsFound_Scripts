using UnityEngine;

[CreateAssetMenu(menuName = "Story/Visitor Definition", fileName = "VisitorDefinition")]
public sealed class VisitorDefinitionSO : ScriptableObject
{
    [SerializeField] private string visitorId = "visitor";
    [SerializeField] private string displayName = "Visitor";
    [SerializeField] private GameObject actorPrefab;
    [SerializeField] private RoomInfoLabelStyleSO dialogueLabelStyle;
    [SerializeField] private string knockSoundEventId;

    public string VisitorId => string.IsNullOrWhiteSpace(visitorId) ? name : visitorId.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? VisitorId : displayName.Trim();
    public GameObject ActorPrefab => actorPrefab;
    public RoomInfoLabelStyleSO DialogueLabelStyle => dialogueLabelStyle;
    public string KnockSoundEventId => string.IsNullOrWhiteSpace(knockSoundEventId) ? string.Empty : knockSoundEventId.Trim();
}
