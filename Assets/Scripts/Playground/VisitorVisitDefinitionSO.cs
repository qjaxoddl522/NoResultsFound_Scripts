using UnityEngine;

[CreateAssetMenu(menuName = "Story/Visitor Visit Definition", fileName = "VisitorVisitDefinition")]
public sealed class VisitorVisitDefinitionSO : ScriptableObject
{
    [SerializeField] private string visitId = "visitor.visit";
    [SerializeField] private string displayName = "Visitor Visit";
    [SerializeField] private VisitorDefinitionSO visitor;
    [SerializeField] private VisitorDialogueSequenceSO dialogueSequence;

    public string VisitId => string.IsNullOrWhiteSpace(visitId) ? name : visitId.Trim();
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? VisitId : displayName.Trim();
    public VisitorDefinitionSO Visitor => visitor;
    public VisitorDialogueSequenceSO DialogueSequence => dialogueSequence;
    public string VisitorId => visitor != null ? visitor.VisitorId : string.Empty;
}
