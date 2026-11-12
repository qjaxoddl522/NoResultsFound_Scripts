using UnityEngine;

[DisallowMultipleComponent]
public sealed class VisitorActor : MonoBehaviour
{
    [SerializeField] private VisitorDefinitionSO visitorDefinition;
    [SerializeField] private string codename = "visitor";
    [SerializeField] private GameObject visualRoot;
    [SerializeField] private Transform dialogueAnchor;

    private VisitorDefinitionSO runtimeVisitorDefinition;

    public VisitorDefinitionSO VisitorDefinition => runtimeVisitorDefinition != null ? runtimeVisitorDefinition : visitorDefinition;
    public string Codename => ResolveCodename();
    public string NormalizedCodename => StoryEventBus.NormalizeKey(Codename);
    public Transform DialogueAnchor => dialogueAnchor != null ? dialogueAnchor : transform;

    private void Awake()
    {
        if (visualRoot == null)
            visualRoot = gameObject;
    }

    public void SetVisible(bool visible)
    {
        GameObject target = visualRoot != null ? visualRoot : gameObject;
        if (target.activeSelf != visible)
            target.SetActive(visible);
    }

    public void ConfigureRuntimeDefinition(VisitorDefinitionSO definition)
    {
        runtimeVisitorDefinition = definition;

        if (visualRoot == null)
            visualRoot = gameObject;
    }

    private string ResolveCodename()
    {
        VisitorDefinitionSO definition = VisitorDefinition;
        if (definition != null)
            return definition.VisitorId;

        return string.IsNullOrWhiteSpace(codename) ? name : codename.Trim();
    }
}
